// Decksplash Revived - asks the home router (UPnP) to forward the match port so players outside your network can join.
// Plain sockets, no XML library: a router that doesn't do UPnP simply means "forward the port yourself".
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace DeckSplashRevival.Net
{
    public sealed class UpnpResult
    {
        public bool Mapped;
        public string ExternalIp;     // the router's internet address, if it said
        public string Problem;        // why it didn't work, for the menu
        public string ControlUrl, ServiceType;
        public int UdpPort;           // also forwarded (match finding), 0 if not
    }

    public static class Upnp
    {
        public static IPEndPoint SsdpTarget = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);   // tests point this at a fake router
        const string Description = "Decksplash Revived";

        /// <summary>Finds the router and forwards TCP 'port' to this PC. Blocks for up to ~4 seconds; call it off the main thread.</summary>
        public static UpnpResult Open(int port, IPAddress lanAddress, int searchMillis = 2500, int udpPort = 0)
        {
            UpnpResult r = new UpnpResult();
            try
            {
                string location = Discover(searchMillis);
                if (location == null) { r.Problem = "No UPnP router answered (UPnP may be off on your router)."; return r; }
                string ctrl, type;
                if (!FindService(location, out ctrl, out type)) { r.Problem = "Your router doesn't offer port forwarding over UPnP."; return r; }
                r.ControlUrl = ctrl; r.ServiceType = type;

                string ext;
                if (Soap(ctrl, type, "GetExternalIPAddress", "", out ext) && ext != null)
                {
                    Match m = Regex.Match(ext, "<NewExternalIPAddress>\\s*([^<\\s]*)\\s*</NewExternalIPAddress>");
                    if (m.Success && m.Groups[1].Value.Length > 0) r.ExternalIp = m.Groups[1].Value;
                }
                string reply;
                if (!Map(ctrl, type, port, "TCP", lanAddress, out reply)) { r.Problem = "The router refused to forward port " + port + FaultText(reply) + "."; return r; }
                r.Mapped = true;
                if (udpPort > 0 && Map(ctrl, type, udpPort, "UDP", lanAddress, out reply)) r.UdpPort = udpPort;
            }
            catch (Exception e) { r.Problem = "UPnP failed: " + e.Message; }
            return r;
        }

        static bool Map(string ctrl, string type, int port, string protocol, IPAddress lanAddress, out string reply)
        {
            string args = "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>" + protocol + "</NewProtocol>" +
                          "<NewInternalPort>" + port + "</NewInternalPort><NewInternalClient>" + lanAddress + "</NewInternalClient>" +
                          "<NewEnabled>1</NewEnabled><NewPortMappingDescription>" + Description + "</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>";
            if (Soap(ctrl, type, "AddPortMapping", args, out reply)) return true;
            // some routers refuse permanent leases: try one of two hours
            return Soap(ctrl, type, "AddPortMapping", args.Replace("<NewLeaseDuration>0</NewLeaseDuration>", "<NewLeaseDuration>7200</NewLeaseDuration>"), out reply);
        }

        public static void Close(UpnpResult r, int port)
        {
            if (r == null || !r.Mapped || r.ControlUrl == null) return;
            string reply;
            try { Soap(r.ControlUrl, r.ServiceType, "DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>", out reply); } catch { }
            if (r.UdpPort > 0)
                try { Soap(r.ControlUrl, r.ServiceType, "DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + r.UdpPort + "</NewExternalPort><NewProtocol>UDP</NewProtocol>", out reply); } catch { }
            r.Mapped = false;
        }

        static string FaultText(string reply)
        {
            if (reply == null) return "";
            Match m = Regex.Match(reply, "<errorDescription>([^<]*)</errorDescription>");
            return m.Success ? " (" + m.Groups[1].Value + ")" : "";
        }

        static string Discover(int millis)
        {
            using (UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)))
            {
                string[] targets = { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2" };
                foreach (string st in targets)
                {
                    byte[] q = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nST: " + st + "\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\n\r\n");
                    try { udp.Send(q, q.Length, SsdpTarget); } catch { }
                }
                DateTime end = DateTime.UtcNow.AddMilliseconds(millis);
                while (DateTime.UtcNow < end)
                {
                    udp.Client.ReceiveTimeout = Math.Max(1, (int)(end - DateTime.UtcNow).TotalMilliseconds);
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] b;
                    try { b = udp.Receive(ref from); } catch (SocketException) { break; }
                    string text = Encoding.ASCII.GetString(b);
                    Match m = Regex.Match(text, "^LOCATION:\\s*(\\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
                    if (m.Success) return m.Groups[1].Value.Trim();
                }
            }
            return null;
        }

        static bool FindService(string location, out string controlUrl, out string serviceType)
        {
            controlUrl = serviceType = null;
            string status, body;
            if (!Http(location, "GET", null, null, out status, out body) || body == null) return false;
            string baseUrl = location;
            Match ub = Regex.Match(body, "<URLBase>\\s*([^<\\s]+)\\s*</URLBase>");
            if (ub.Success) baseUrl = ub.Groups[1].Value;
            foreach (Match s in Regex.Matches(body, "<service>(.*?)</service>", RegexOptions.Singleline))
            {
                string svc = s.Groups[1].Value;
                Match t = Regex.Match(svc, "<serviceType>\\s*(urn:schemas-upnp-org:service:WAN(?:IP|PPP)Connection:\\d)\\s*</serviceType>");
                Match c = Regex.Match(svc, "<controlURL>\\s*([^<\\s]+)\\s*</controlURL>");
                if (!t.Success || !c.Success) continue;
                serviceType = t.Groups[1].Value;
                controlUrl = new Uri(new Uri(baseUrl), c.Groups[1].Value).ToString();
                return true;
            }
            return false;
        }

        static bool Soap(string url, string serviceType, string action, string args, out string body)
        {
            string xml = "<?xml version=\"1.0\"?>\r\n<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                         "<s:Body><u:" + action + " xmlns:u=\"" + serviceType + "\">" + args + "</u:" + action + "></s:Body></s:Envelope>\r\n";
            string status;
            bool ok = Http(url, "POST", "SOAPAction: \"" + serviceType + "#" + action + "\"\r\nContent-Type: text/xml; charset=\"utf-8\"\r\n", xml, out status, out body);
            return ok && status != null && status.Contains(" 200");
        }

        /// <summary>Minimal HTTP/1.0 over a socket (routers' web servers are often too quirky for anything fancier).</summary>
        static bool Http(string url, string method, string extraHeaders, string content, out string status, out string body)
        {
            status = body = null;
            Uri u = new Uri(url);
            if (u.Scheme != "http") return false;
            using (TcpClient tcp = new TcpClient())
            {
                IAsyncResult ar = tcp.BeginConnect(u.Host, u.Port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(2000)) return false;
                tcp.EndConnect(ar);
                tcp.ReceiveTimeout = 3000; tcp.SendTimeout = 3000;
                NetworkStream ns = tcp.GetStream();
                byte[] payload = content == null ? new byte[0] : Encoding.UTF8.GetBytes(content);
                string head = method + " " + u.PathAndQuery + " HTTP/1.0\r\nHost: " + u.Host + ":" + u.Port + "\r\nConnection: close\r\n" + (extraHeaders ?? "") +
                              "Content-Length: " + payload.Length + "\r\n\r\n";
                byte[] hb = Encoding.ASCII.GetBytes(head);
                ns.Write(hb, 0, hb.Length);
                if (payload.Length > 0) ns.Write(payload, 0, payload.Length);
                List<byte> all = new List<byte>();
                byte[] buf = new byte[4096];
                try
                {
                    int n;
                    while ((n = ns.Read(buf, 0, buf.Length)) > 0) { for (int i = 0; i < n; i++) all.Add(buf[i]); if (all.Count > 1 << 20) break; }
                }
                catch (System.IO.IOException) { if (all.Count == 0) return false; }
                string text = Encoding.UTF8.GetString(all.ToArray());
                int split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                int lineEnd = text.IndexOf("\r\n", StringComparison.Ordinal);
                status = lineEnd > 0 ? text.Substring(0, lineEnd) : text;
                body = split >= 0 ? text.Substring(split + 4) : "";
                return true;
            }
        }
    }
}
