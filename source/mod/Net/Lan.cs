// Decksplash Revived - finding matches on your network, invite codes, and this PC's addresses. Pure .NET 3.5.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DeckSplashRevival.Net
{
    /// <summary>A public match found on the network.</summary>
    public sealed class LanMatch
    {
        public string Address, HostName = "", Map = "", Version = "", Id = "";
        public int Port, Players, MaxPlayers;
        public bool Open;
        public int PingMs;
        public string Key { get { return Address + ":" + Port; } }
    }

    /// <summary>Host side: answers "who's hosting?" broadcasts with the match's details (public matches only).</summary>
    public sealed class LanResponder
    {
        readonly int _port;
        readonly Func<ServerSnapshot> _snapshot;
        readonly string _id = Guid.NewGuid().ToString("N").Substring(0, 10);   // tells one host apart when it answers on several addresses
        UdpClient _udp;
        Thread _thread;
        volatile bool _running;

        /// <summary>Invite-only matches answer only searches that carry this (the invite code's secret).</summary>
        public string Secret;

        public LanResponder(int udpPort, Func<ServerSnapshot> snapshot) { _port = udpPort; _snapshot = snapshot; }

        public bool Start(out string error)
        {
            error = null;
            try
            {
                _udp = new UdpClient();
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, _port));
            }
            catch (Exception e) { error = "LAN discovery port " + _port + ": " + e.Message; return false; }
            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "DSR LAN responder" };
            _thread.Start();
            return true;
        }

        public void Stop()
        {
            _running = false;
            try { _udp.Close(); } catch { }
        }

        void Loop()
        {
            while (_running)
            {
                try
                {
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] q = _udp.Receive(ref from);
                    if (q.Length < 9 || Encoding.ASCII.GetString(q, 0, 5) != "DSRQ1") continue;
                    ServerSnapshot s = _snapshot();
                    if (s == null || !s.RoomExists) continue;
                    if (s.Private)
                    {
                        string asked = q.Length > 9 ? Encoding.ASCII.GetString(q, 9, q.Length - 9) : "";
                        if (string.IsNullOrEmpty(Secret) || asked != Secret) continue;
                    }
                    string body = "v=" + s.AppVersion + "\nname=" + Clean(s.HostName) + "\nplayers=" + s.Players + "\nmax=" + s.MaxPlayers +
                                  "\nopen=" + (s.Open ? 1 : 0) + "\nmap=" + Clean(s.Map ?? "") + "\nport=" + s.Port + "\nid=" + _id;
                    byte[] head = Encoding.ASCII.GetBytes("DSRA1");
                    byte[] text = Encoding.UTF8.GetBytes(body);
                    byte[] reply = new byte[head.Length + 4 + text.Length];
                    Buffer.BlockCopy(head, 0, reply, 0, head.Length);
                    Buffer.BlockCopy(q, 5, reply, head.Length, 4);       // echo the nonce
                    Buffer.BlockCopy(text, 0, reply, head.Length + 4, text.Length);
                    _udp.Send(reply, reply.Length, from);
                }
                catch (SocketException) { if (!_running) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { Thread.Sleep(20); }
            }
        }

        static string Clean(string s) { return (s ?? "").Replace("\n", " ").Replace("\r", " "); }
    }

    /// <summary>Client side: asks the network who's hosting, collects answers for a moment.</summary>
    public static class LanSearch
    {
        /// <param name="secret">set to find one invite-only match (by its invite code's secret) instead of public ones</param>
        /// <param name="extraTargets">hosts to ask directly as well (e.g. people you played with over the internet), at their match-finding port</param>
        public static List<LanMatch> Search(int udpPort, int millis, string wantVersion, IEnumerable<IPEndPoint> extraTargets = null, string secret = null)
        {
            Dictionary<string, LanMatch> found = new Dictionary<string, LanMatch>();
            using (UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)))
            {
                udp.EnableBroadcast = true;
                byte[] nonce = BitConverter.GetBytes(new Random().Next());
                byte[] sec = Encoding.ASCII.GetBytes(secret ?? "");
                byte[] q = new byte[9 + sec.Length];
                Buffer.BlockCopy(Encoding.ASCII.GetBytes("DSRQ1"), 0, q, 0, 5);
                Buffer.BlockCopy(nonce, 0, q, 5, 4);
                Buffer.BlockCopy(sec, 0, q, 9, sec.Length);
                List<IPEndPoint> targets = new List<IPEndPoint> { new IPEndPoint(IPAddress.Broadcast, udpPort), new IPEndPoint(IPAddress.Loopback, udpPort) };
                foreach (IPAddress b in NetAddresses.DirectedBroadcasts()) targets.Add(new IPEndPoint(b, udpPort));
                if (extraTargets != null) targets.AddRange(extraTargets);
                DateTime sent = DateTime.UtcNow;
                for (int round = 0; round < 2; round++)
                {
                    foreach (IPEndPoint t in targets.Distinct())
                    {
                        try { udp.Send(q, q.Length, t); } catch { }
                    }
                    if (round == 0) Thread.Sleep(120);
                }
                DateTime end = DateTime.UtcNow.AddMilliseconds(millis);
                while (DateTime.UtcNow < end)
                {
                    int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0) break;
                    udp.Client.ReceiveTimeout = Math.Max(1, left);
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] r;
                    try { r = udp.Receive(ref from); } catch (SocketException) { break; }
                    if (r.Length < 9 || Encoding.ASCII.GetString(r, 0, 5) != "DSRA1") continue;
                    if (r[5] != nonce[0] || r[6] != nonce[1] || r[7] != nonce[2] || r[8] != nonce[3]) continue;
                    LanMatch m = Parse(Encoding.UTF8.GetString(r, 9, r.Length - 9), from.Address);
                    if (m == null) continue;
                    m.PingMs = (int)(DateTime.UtcNow - sent).TotalMilliseconds;
                    if (!string.IsNullOrEmpty(wantVersion) && m.Version != wantVersion) continue;
                    // the same host answering on several addresses: keep a LAN address over loopback
                    string key = m.Id.Length > 0 ? m.Id : m.Key;
                    LanMatch old;
                    if (found.TryGetValue(key, out old) && !IPAddress.IsLoopback(IPAddress.Parse(old.Address))) continue;
                    found[key] = m;
                }
            }
            return found.Values.OrderByDescending(m => m.Open).ThenByDescending(m => m.Players).ThenBy(m => m.PingMs).ToList();
        }

        static LanMatch Parse(string text, IPAddress from)
        {
            LanMatch m = new LanMatch { Address = from.ToString() };
            foreach (string line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                int n;
                switch (k)
                {
                    case "v": m.Version = v; break;
                    case "name": m.HostName = v; break;
                    case "players": if (int.TryParse(v, out n)) m.Players = n; break;
                    case "max": if (int.TryParse(v, out n)) m.MaxPlayers = n; break;
                    case "open": m.Open = v == "1"; break;
                    case "map": m.Map = v; break;
                    case "port": if (int.TryParse(v, out n)) m.Port = n; break;
                    case "id": m.Id = v; break;
                }
            }
            return m.Port > 0 ? m : null;
        }
    }

    public static class NetAddresses
    {
        /// <summary>This PC's address on the network (the one used to reach other machines).</summary>
        public static IPAddress LanAddress()
        {
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));   // no packet is sent: this only picks the route
                    IPAddress a = ((IPEndPoint)s.LocalEndPoint).Address;
                    if (!IPAddress.Any.Equals(a)) return a;
                }
            }
            catch { }
            foreach (IPAddress a in Unicast()) return a;
            return IPAddress.Loopback;
        }

        static IEnumerable<IPAddress> Unicast()
        {
            List<IPAddress> l = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(u.Address)) l.Add(u.Address);
                }
            }
            catch { }
            return l;
        }

        /// <summary>x.y.z.255-style broadcast addresses of every network this PC is on.</summary>
        public static IEnumerable<IPAddress> DirectedBroadcasts()
        {
            List<IPAddress> l = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(u.Address)) continue;
                        byte[] ip = u.Address.GetAddressBytes();
                        byte[] mask = null;
                        try { if (u.IPv4Mask != null) mask = u.IPv4Mask.GetAddressBytes(); } catch { }
                        if (mask == null || mask.Length != 4 || mask.All(b => b == 0)) mask = new byte[] { 255, 255, 255, 0 };
                        byte[] b4 = new byte[4];
                        for (int i = 0; i < 4; i++) b4[i] = (byte)(ip[i] | ~mask[i]);
                        l.Add(new IPAddress(b4));
                    }
                }
            }
            catch { }
            return l;
        }

        public static bool IsPrivate(IPAddress a)
        {
            byte[] b = a.GetAddressBytes();
            if (b.Length != 4) return false;
            return b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || (b[0] == 169 && b[1] == 254);
        }
    }

    /// <summary>Invite codes: the host's address, port and the match's secret in 16 easy-to-read characters
    /// (Crockford base32: no I, L, O or U; typos like O for 0 are forgiven), with a check digit for mistakes.</summary>
    public static class InviteCode
    {
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string NewSecret()
        {
            byte[] b = new byte[3];
            new System.Security.Cryptography.RNGCryptoServiceProvider().GetBytes(b);   // (not IDisposable on .NET 3.5)
            return SecretText(b);
        }

        static string SecretText(byte[] b) { return Base32(b, 5); }

        public static string Make(IPAddress address, int port, string secret)
        {
            byte[] ip = address.GetAddressBytes();
            byte[] s = FromBase32(secret, 3);
            byte[] d = new byte[10];
            Buffer.BlockCopy(ip, 0, d, 0, 4);
            d[4] = (byte)(port >> 8); d[5] = (byte)port;
            Buffer.BlockCopy(s, 0, d, 6, 3);
            d[9] = Check(d, 9);
            string c = Base32(d, 16);
            return c.Substring(0, 4) + "-" + c.Substring(4, 4) + "-" + c.Substring(8, 4) + "-" + c.Substring(12, 4);
        }

        public static string Normalize(string text)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in (text ?? "").ToUpperInvariant())
            {
                char c = ch == 'O' ? '0' : (ch == 'I' || ch == 'L') ? '1' : ch;
                if (Alphabet.IndexOf(c) >= 0) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Reads an invite code. Returns false (with a reason) for anything that isn't one.</summary>
        public static bool TryRead(string text, out IPAddress address, out int port, out string secret, out string problem)
        {
            address = null; port = 0; secret = null; problem = null;
            string n = Normalize(text);
            if (n.Length != 16) { problem = "An invite code has 16 letters and numbers (like 4K7Q-M9XA-...)."; return false; }
            byte[] d = FromBase32(n, 10);
            if (d[9] != Check(d, 9)) { problem = "That invite code has a typo in it."; return false; }
            address = new IPAddress(new[] { d[0], d[1], d[2], d[3] });
            port = (d[4] << 8) | d[5];
            secret = SecretText(new[] { d[6], d[7], d[8] });
            return true;
        }

        static byte Check(byte[] d, int n)
        {
            int c = 0x5A;
            for (int i = 0; i < n; i++) c = ((c << 1) | (c >> 7)) & 0xFF ^ d[i];
            return (byte)c;
        }

        static string Base32(byte[] data, int chars)
        {
            // big number in base 32, most significant first, padded to 'chars'
            StringBuilder sb = new StringBuilder();
            int bits = 0, acc = 0, outCount = 0;
            int totalBits = chars * 5, padBits = totalBits - data.Length * 8;
            // left-pad with zero bits so the value fills exactly 'chars' digits
            for (int i = 0; i < padBits; i++) { acc = acc << 1; bits++; if (bits == 5) { sb.Append(Alphabet[acc & 31]); acc = 0; bits = 0; outCount++; } }
            foreach (byte b in data)
                for (int i = 7; i >= 0; i--)
                {
                    acc = (acc << 1) | ((b >> i) & 1); bits++;
                    if (bits == 5) { sb.Append(Alphabet[acc & 31]); acc = 0; bits = 0; outCount++; }
                }
            return sb.ToString();
        }

        static byte[] FromBase32(string text, int bytes)
        {
            string n = Normalize(text);
            int totalBits = n.Length * 5, padBits = totalBits - bytes * 8;
            byte[] r = new byte[bytes];
            int bit = 0;
            foreach (char c in n)
            {
                int v = Alphabet.IndexOf(c);
                for (int i = 4; i >= 0; i--)
                {
                    int value = (v >> i) & 1;
                    int pos = bit - padBits;
                    if (pos >= 0 && pos < bytes * 8 && value == 1) r[pos / 8] |= (byte)(0x80 >> (pos % 8));
                    bit++;
                }
            }
            return r;
        }

        /// <summary>"1.2.3.4", "1.2.3.4:46700" or "host.name:46700" for public matches.</summary>
        public static bool TryReadAddress(string text, int defaultPort, out string host, out int port)
        {
            host = null; port = defaultPort;
            string t = (text ?? "").Trim();
            if (t.Length == 0 || t.IndexOf(' ') >= 0) return false;
            int colon = t.LastIndexOf(':');
            if (colon > 0 && t.IndexOf(':') == colon)
            {
                int p;
                if (!int.TryParse(t.Substring(colon + 1), out p) || p <= 0 || p > 65535) return false;
                port = p;
                t = t.Substring(0, colon);
            }
            IPAddress ip;
            if (IPAddress.TryParse(t, out ip)) { host = ip.ToString(); return true; }
            if (t.IndexOf('.') > 0 && t.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '-')) { host = t; return true; }
            return false;
        }
    }
}
