// UPDATE NOW end to end, outside the game: the real Updater.cs / MusicPack.cs, the real network library, the real GitHub.
//   dotnet run -- full | uptodate <version> | noapi | offline | music
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using DeckSplashRevival;

static class P
{
    static int fails;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    [DllImport("libc")] static extern int setenv(string name, string value, int overwrite);
    [DllImport("libc")] static extern IntPtr getenv(string name);
    static string Env(string n) { IntPtr p = getenv(n); return p == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(p); }

    const string Game = "/tmp/stand-in";
    static Button Btn { get { return Updater.UpdateButton; } }
    static string Label { get { Text t = Btn != null ? Btn.GetComponentInChildren<Text>(true) : null; return t != null ? t.text : null; } }
    static bool Shown { get { return Btn != null && Btn.gameObject.activeSelf; } }

    /// <summary>The game's frames: the clock moves on 0.05 s a frame (and really waits a little, for the network).</summary>
    static void Frames(Func<bool> until, float maxSeconds, Action each = null)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(maxSeconds);
        while (DateTime.UtcNow < end)
        {
            Time.realtimeSinceStartup += 0.05f;
            Updater.Tick();
            if (each != null) each();
            if (until()) return;
            Thread.Sleep(20);
        }
    }

    static void MainMenu()
    {
        // what the GitHub link looks like on the main menu: screen / "DSR GitHub Corner" / "News Panel" (button + HeaderText)
        GameObject screen = new GameObject("Main Menu", typeof(RectTransform));
        GameObject corner = new GameObject("DSR GitHub Corner", typeof(RectTransform));
        corner.transform.SetParent(screen.transform, false);
        GameObject panel = new GameObject("News Panel", typeof(RectTransform));
        panel.transform.SetParent(corner.transform, false);
        ((RectTransform)panel.transform).sizeDelta = new Vector2(500, 62);
        panel.AddComponent<Button>();
        GameObject header = new GameObject("HeaderText", typeof(RectTransform));
        header.transform.SetParent(panel.transform, false);
        header.AddComponent<Text>().text = "Decksplash Revived - GitHub";
        Updater.Attach(panel.transform, new Vector2(313, -14));
    }

    static void Fresh()
    {
        if (Directory.Exists(Game)) Directory.Delete(Game, true);
        Directory.CreateDirectory(Path.Combine(Game, "Decksplash_Data"));
        Directory.CreateDirectory(Path.Combine(Game, "Music"));
        Application.dataPath = Path.Combine(Game, "Decksplash_Data");
        MusicLibrary.Folder = Path.Combine(Game, "Music");
        Updater.TestFolder = Path.Combine(Game, Updater.FolderName);
        MusicPack.TestFolder = Path.Combine(Game, "Music");
    }

    static void Forward(int port, string target)
    {
        var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
        l.Start();
        new Thread(() =>
        {
            while (true)
            {
                var c = l.AcceptTcpClient();
                new Thread(() =>
                {
                    try
                    {
                        var u = new System.Net.Sockets.TcpClient(target.Split(':')[0], int.Parse(target.Split(':')[1]));
                        var a = c.GetStream(); var b = u.GetStream();
                        var t1 = a.CopyToAsync(b); var t2 = b.CopyToAsync(a);
                        System.Threading.Tasks.Task.WaitAny(t1, t2);
                        c.Close(); u.Close();
                    }
                    catch { try { c.Close(); } catch { } }
                }) { IsBackground = true }.Start();
            }
        }) { IsBackground = true }.Start();
    }

    static void CheckOnly(string version)
    {
        Runtime.Version = version;
        MainMenu();
        Frames(() => Time.realtimeSinceStartup > 3.5f, 10);
        Check(Btn != null && !Shown, "no button in the first seconds (nothing known yet)");
        Frames(() => Time.realtimeSinceStartup > 4.5f && Updater.Current != Updater.State.Checking && Updater.Current != Updater.State.Off, 90);
    }

    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "full";
        Fresh();
        Console.WriteLine("== " + mode + " (proxy " + (Env("HTTPS_PROXY") ?? Env("https_proxy") ?? "none") + ")");
        if (mode == "full")
        {
            CheckOnly("1.9.17");
            Updater.Release r = Updater.Latest;
            Check(Updater.Current == Updater.State.Available && r != null && r.Version == "1.9.18" && r.ZipName == "Decksplash-Revived-1.9.18.zip" && Updater.CheckedVia == "api",
                  "1.9.17 asks GitHub and finds 1.9.18 (" + Updater.Current + ", " + (r != null ? r.Tag + " " + r.ZipName + " " + r.ZipSize + " bytes" : "-") + ", via " + Updater.CheckedVia + ")");
            Check(Shown && Btn.interactable && Label == "UPDATE NOW - Decksplash Revived 1.9.18", "the button appears: \"" + Label + "\"");
            // the button stays (updating isn't required): more frames, still there
            Frames(() => false, 2);
            Check(Shown && Label == "UPDATE NOW - Decksplash Revived 1.9.18", "...and stays while you don't press it");
            var labels = new List<string>();
            Btn.onClick.Invoke();
            Frames(() => Updater.Current == Updater.State.Ready || Updater.Current == Updater.State.Failed, 900,
                   () => { string l = Label; if (l != null && (labels.Count == 0 || labels[labels.Count - 1] != l)) labels.Add(l); });
            Console.WriteLine("   labels: " + string.Join(" | ", labels.Where((l, i) => i < 3 || l.Contains("100%") || !l.Contains("%")).Distinct().ToArray()) + " (" + labels.Count + " in all)");
            Check(labels.Any(l => l.StartsWith("Downloading 1.9.18 - ") && l.EndsWith("%")), "pressed: it says Downloading 1.9.18 - N%");
            Check(labels.Any(l => l.StartsWith("Downloading music - ")), "then Downloading music - N% (the stand-in game has none of the songs)");
            Check(Updater.Current == Updater.State.Ready && Label == "INSTALL 1.9.18 AND RESTART" && Shown && Btn.interactable, "then: \"" + Label + "\"" + (Updater.Current == Updater.State.Failed ? " - " + Updater.Error : ""));
            string pkg = Updater.PackageIn(Path.Combine(Updater.Folder, "1.9.18"));
            Check(pkg != null && File.Exists(Path.Combine(pkg, Updater.Installer)), "the download is the mod's package: " + pkg);
            string[] mp3 = Directory.GetFiles(MusicPack.TestFolder, "*.mp3");
            Check(mp3.Length == 13 && Updater.MusicStep == "added 13 song(s)" && MusicLibrary.Scans > 0, "the 13 songs are in the Music folder (" + Updater.MusicStep + ")");
            TestDriver.Active = true;   // the last press: write the finishing script but don't close or run anything
            Btn.onClick.Invoke();
            string script = Path.Combine(Updater.Folder, "finish update.cmd");
            string text = File.Exists(script) ? File.ReadAllText(script) : "";
            Check(text.Contains("call \"%~dp01.9.18\\Decksplash Revived\\Install Decksplash Revived.bat\" /quiet \"%~dp0..\"") && !Application.QuitCalled,
                  "INSTALL AND RESTART writes the finishing script that runs the new installer for the game folder");
            Console.WriteLine(text.Split('\n').Select(l => "   | " + l.TrimEnd()).Aggregate((a, b) => a + "\n" + b));
        }
        else if (mode == "uptodate")
        {
            CheckOnly(args[1]);
            Check(Updater.Current == Updater.State.UpToDate && !Shown, args[1] + ": up to date, no button (" + Updater.Current + ", newest " + (Updater.Latest != null ? Updater.Latest.Tag : "-") + ")");
        }
        else if (mode == "noapi")
        {
            // the API is answered "no" (as when it's over its limit): only the API's address is sent somewhere that refuses
            setenv("NO_PROXY", "api.github.com", 1); setenv("no_proxy", "api.github.com", 1);
            CheckOnly("1.9.17");
            Updater.Release r = Updater.Latest;
            Check(Updater.Current == Updater.State.Available && Updater.CheckedVia == "web" && r != null && r.ZipName == "Decksplash-Revived-1.9.18.zip"
                  && r.Zip == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.18/Decksplash-Revived-1.9.18.zip"
                  && r.MusicZip == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.18/addedmusic.zip",
                  "without the API: the latest release page gives 1.9.18 and its Decksplash-Revived zip (" + Updater.Current + " via " + Updater.CheckedVia + ")");
            Check(Shown && Label == "UPDATE NOW - Decksplash Revived 1.9.18", "the button appears: \"" + Label + "\"");
        }
        else if (mode == "offline")
        {
            // started with HTTPS_PROXY pointing at a local port nobody listens on yet = no internet; later a forwarder to
            // the real proxy starts listening there = the internet is back
            int port = int.Parse(args[1]);
            string realProxy = args[2];   // host:port
            Runtime.Version = "1.9.17";
            MainMenu();
            Frames(() => Time.realtimeSinceStartup > 4.5f && Updater.Current != Updater.State.Checking, 60);
            Check(Updater.Current == Updater.State.Off && !Shown && Log.Lines.Any(l => l.Contains("trying again in 1 min")), "no internet at start: no button, and it will ask again in 1 minute");
            Forward(port, realProxy);   // the internet comes back
            float at = Time.realtimeSinceStartup;
            Frames(() => Time.realtimeSinceStartup - at > 55f, 30);
            Check(Updater.Current == Updater.State.Off && !Shown, "...not before the minute is up");
            Frames(() => Updater.Current == Updater.State.Available || Updater.Current == Updater.State.UpToDate || (Time.realtimeSinceStartup - at > 61f && Updater.Current == Updater.State.Off && !Updater.Busy), 90);
            Check(Updater.Current == Updater.State.Available && Shown && Label == "UPDATE NOW - Decksplash Revived 1.9.18", "a minute later it asks again, finds 1.9.18 and the button appears (" + Updater.Current + ")");
        }
        else if (mode == "music")
        {
            CheckOnly("1.9.18");
            MusicPack.TestReset(MusicPack.TestFolder, null);
            MusicPack.Download();
            Check(Log.Lines.Any(l => l == "Music: downloading " + Updater.NewestMusicZip) && Updater.NewestMusicZip.EndsWith("/v1.9.18/addedmusic.zip"),
                  "Included Music downloads the newest release's addedmusic.zip: " + Updater.NewestMusicZip);
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        return fails;
    }
}
