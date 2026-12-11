// Decksplash Revived 1.9.16 - Update Now.
// A few seconds after the game starts, the mod asks GitHub for the latest release of Decksplash Revived. Only when that is
// newer than the installed version does an UPDATE NOW button appear on the main menu (under the GitHub link). Updating is
// never required: the button simply stays there at every start until the game is up to date.
// Pressing it downloads the release's zip into "Decksplash Revived Update" in the game folder and unpacks it (the native
// library does the HTTPS download and the unzipping: the game's own .NET is too old for GitHub's HTTPS). Then the button
// reads INSTALL AND RESTART: pressing that closes the game, runs the new version's installer (the same one you run by hand,
// in a mode that doesn't wait for keys) and starts the game again.
// The check is on by default; CheckForUpdates=false in DeckSplashRevival.ini turns it off.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public static class Updater
    {
        public const string Repo = "KowabungaOfficial/Decksplash-Revived";
        public const string LatestUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";
        public const string DownloadPrefix = "https://github.com/" + Repo + "/releases/download/";
        public const string FolderName = "Decksplash Revived Update";
        public const string PackageFolder = "Decksplash Revived";
        public const string Installer = "Install Decksplash Revived.bat";

        public enum State { Off, Checking, UpToDate, Available, Downloading, DownloadingMusic, Ready, Failed }

        public class Release
        {
            public string Tag, Version, Page, Zip, ZipName;
            public long ZipSize;
            /// <summary>1.9.17: the release's addedmusic.zip (the included songs), if it has one.</summary>
            public string MusicZip;
            public long MusicZipSize = -1;
        }

        static State _state = State.Off;
        static Release _latest;
        static string _error = "";
        static int _job;
        static float _checkAt = -1f, _nextPoll, _cleanAt = -1f;
        static bool _checked, _cleaned;
        static Button _button;
        static Text _text;
        static string _shown;

        public static State Current { get { return _state; } }
        public static Release Latest { get { return _latest; } }
        public static string Error { get { return _error; } }
        public static Button UpdateButton { get { return _button; } }
        /// <summary>The self-test downloads here instead of the game folder.</summary>
        public static string TestFolder;

        public static string GameFolder { get { return Path.GetDirectoryName(Application.dataPath).Replace('/', Path.DirectorySeparatorChar); } }
        public static string Folder { get { return !Util.Blank(TestFolder) ? TestFolder : Path.Combine(GameFolder, FolderName); } }

        // ---------------- the native library ----------------
        const string Lib = "dsr_net";
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_fetch_start(byte[] json);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_fetch_status(int id, byte[] buf, int cap);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern void dsr_fetch_forget(int id);

        static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        /// <summary>Starts a download job; 0 if the library can't (an old dsr_net.dll, or none).</summary>
        public static int Fetch(JObject req)
        {
            try { int id = dsr_fetch_start(Z(req.ToString(Newtonsoft.Json.Formatting.None))); return id > 0 ? id : 0; }
            catch (Exception e) { Log.Warn("Updater: the network library can't download (" + e.GetType().Name + ": " + e.Message + ")"); return 0; }
        }

        /// <summary>The job's state as JSON, or null if there is no such job.</summary>
        public static JObject Status(int id)
        {
            try
            {
                byte[] buf = new byte[512];
                int n = dsr_fetch_status(id, buf, buf.Length);
                if (n < 0) { buf = new byte[-n]; n = dsr_fetch_status(id, buf, buf.Length); }
                if (n <= 0) return null;
                return JObject.Parse(Encoding.UTF8.GetString(buf, 0, n));
            }
            catch (Exception e) { Log.Exception("update download status", e); return null; }
        }

        public static void Forget(int id) { try { dsr_fetch_forget(id); } catch { } }

        // ---------------- pure parts (tested outside the game) ----------------
        /// <summary>GitHub's "latest release" answer: its version, page and zip (null if it isn't a release of this mod).</summary>
        public static Release Parse(string json)
        {
            JObject o;
            try { o = JObject.Parse(json); } catch { return null; }
            string tag = Str(o, "tag_name");
            string version = VersionOf(tag);
            if (version == null) return null;
            Release r = new Release { Tag = tag, Version = version, Page = Str(o, "html_url") };
            JArray assets = o["assets"] as JArray;
            if (assets != null)
            {
                foreach (JObject a in assets.OfType<JObject>().OrderByDescending(a => Str(a, "name").StartsWith("Decksplash", StringComparison.OrdinalIgnoreCase)))
                {
                    string name = Str(a, "name"), url = Str(a, "browser_download_url");
                    if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !url.StartsWith(DownloadPrefix, StringComparison.Ordinal)) continue;
                    JToken size = a["size"];
                    long bytes = size != null && size.Type == JTokenType.Integer ? (long)size : -1;
                    if (string.Equals(name, MusicPack.ZipName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (r.MusicZip == null) { r.MusicZip = url; r.MusicZipSize = bytes; }
                        continue;
                    }
                    if (r.Zip != null) continue;
                    r.Zip = url; r.ZipName = name; r.ZipSize = bytes;
                }
            }
            if (!r.Page.StartsWith("https://github.com/" + Repo + "/", StringComparison.Ordinal)) r.Page = "https://github.com/" + Repo + "/releases/latest";
            return r;
        }

        static string Str(JObject o, string k) { JToken t = o[k]; return t != null && t.Type == JTokenType.String ? (string)t : ""; }

        /// <summary>"v1.9.17" / "1.9.17" -> "1.9.17"; anything else -> null.</summary>
        public static string VersionOf(string tag)
        {
            if (Util.Blank(tag)) return null;
            string v = tag.Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v.Substring(1);
            string[] parts = v.Split('.');
            if (parts.Length < 2) return null;
            int n;
            foreach (string p in parts) if (!int.TryParse(p, out n) || n < 0) return null;
            return v;
        }

        public static bool IsNewer(string installed, string latest) { return latest != null && Config.OlderThan(installed, latest); }

        /// <summary>An unpacked release: the folder with the installer and the mod's files where the installer expects them,
        /// either "Decksplash Revived" (how the releases are packed), any other folder at the top of the zip, or the zip's top
        /// itself. Null if there is none.</summary>
        public static string PackageIn(string unpacked)
        {
            if (!Directory.Exists(unpacked)) return null;
            List<string> places = new List<string> { Path.Combine(unpacked, PackageFolder), unpacked };
            places.AddRange(Directory.GetDirectories(unpacked).OrderBy(d => d, StringComparer.OrdinalIgnoreCase));
            foreach (string dir in places)
            {
                if (!Directory.Exists(dir) || !SafeFolderName(dir == unpacked ? "" : Path.GetFileName(dir))) continue;
                bool installer = Directory.GetFiles(dir, "*.bat").Any(f => string.Equals(Path.GetFileName(f), Installer, StringComparison.OrdinalIgnoreCase));
                bool dll = File.Exists(Path.Combine(dir, Path.Combine("files", Path.Combine("Decksplash_Data", Path.Combine("Managed", "DeckSplashRevival.dll")))));
                if (installer && dll) return dir;
            }
            return null;
        }

        /// <summary>A folder name the finishing script can use as it is (plain letters, digits, spaces and . _ - ( )).</summary>
        public static bool SafeFolderName(string name)
        {
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || " ._-()".IndexOf(c) >= 0)) return false;
            return name != "." && name != "..";
        }

        /// <summary>The small script that finishes the update. It lives in "Decksplash Revived Update" in the game folder and
        /// finds everything from there (so it stays plain ASCII whatever the folders are called): it waits for the game (this
        /// process) to close, runs the new version's installer for the game folder without stopping for keys, then starts
        /// the game again. If the installer fails, the window stays open and says how to finish by hand.</summary>
        public static string FinishScript(string version, int pid, string packageFolder, bool selfTest = false)
        {
            StringBuilder s = new StringBuilder();
            Action<string> L = line => s.Append(line).Append("\r\n");
            string installer = "%~dp0" + version + "\\" + (Util.Blank(packageFolder) ? "" : packageFolder + "\\") + Installer;
            L("@echo off");
            L("rem Decksplash Revived: finishes the update to " + version + " once the game has closed, then starts it again.");
            L("title Decksplash Revived - updating to " + version);
            L("echo Updating Decksplash Revived to " + version + " - waiting for the game to close...");
            L("for /l %%i in (1,1,120) do (");
            L("  tasklist /fi \"PID eq " + pid + "\" /nh 2>nul | find \" " + pid + " \" >nul || goto closed");
            L("  ping -n 2 127.0.0.1 >nul");
            L(")");
            L(":closed");
            L("call \"" + installer + "\" /quiet \"%~dp0..\"");
            L("if errorlevel 1 goto failed");
            L("cd /d \"%~dp0..\"");
            // the self-test's stand-in game folder has no real game to start: it notes when the game would have started
            L(selfTest ? "echo started>\"%~dp0..\\started.txt\"" : "start \"\" \"%~dp0..\\Decksplash.exe\"");
            L("exit /b 0");
            L(":failed");
            L("echo.");
            L("echo The update could not be finished. Close the game if it is still open, then run:");
            L("echo \"" + installer + "\"");
            L("pause");
            L("exit /b 1");
            return s.ToString();
        }

        /// <summary>What the button says.</summary>
        public static string Label(State state, Release r, long received, long total, string error)
        {
            string v = r != null ? r.Version : "";
            switch (state)
            {
                case State.Available: return "UPDATE NOW - Decksplash Revived " + v;
                case State.Downloading:
                    return total > 0 ? "Downloading " + v + " - " + Mathf.Clamp(Mathf.FloorToInt(received * 100f / total), 0, 100) + "%"
                                     : "Downloading " + v + " - " + (received / (1024 * 1024)) + " MB";
                case State.DownloadingMusic:
                    return total > 0 ? "Downloading music - " + Mathf.Clamp(Mathf.FloorToInt(received * 100f / total), 0, 100) + "%"
                                     : "Downloading music - " + (received / (1024 * 1024)) + " MB";
                case State.Ready: return "INSTALL " + v + " AND RESTART";
                case State.Failed: return "UPDATE FAILED - PRESS TO TRY AGAIN";
                default: return "";
            }
        }

        // ---------------- in the game ----------------
        public static void Tick()
        {
            try
            {
                if (!_cleaned) CleanUp();
                if (!_checked && !TestDriver.Active)
                {
                    if (_checkAt < 0f) _checkAt = Time.realtimeSinceStartup + 4f;
                    else if (Time.realtimeSinceStartup >= _checkAt) { _checked = true; Config.EnsureLoaded(); if (Config.CheckForUpdates) Check(); else Log.Info("Updates: not checked (CheckForUpdates=false)"); }
                }
                if (_job > 0 && Time.realtimeSinceStartup >= _nextPoll) { _nextPoll = Time.realtimeSinceStartup + 0.25f; Poll(); }
                MusicPack.Tick();
                Refresh();
            }
            catch (Exception e) { Log.Exception("updater", e); }
        }

        /// <summary>Asks GitHub for the latest release.</summary>
        public static void Check()
        {
            if (_job > 0) return;
            _state = State.Checking;
            _job = Fetch(new JObject { { "url", LatestUrl }, { "accept", "application/vnd.github+json" }, { "max_bytes", 1 << 20 } });
            if (_job == 0) _state = State.Off;
        }

        static void Poll()
        {
            JObject st = Status(_job);
            if (st == null) { _job = 0; return; }
            string state = (string)st["state"];
            if (state == "running")
            {
                if (_state == State.Downloading || _state == State.DownloadingMusic) { _received = (long)st["received"]; _total = (long)st["total"]; }
                return;
            }
            int job = _job;
            _job = 0;
            Forget(job);
            if (_state == State.Checking)
            {
                if (state != "done")
                {
                    _state = State.Off;
                    _error = (string)st["error"] ?? "";
                    Log.Info("Updates: couldn't ask GitHub (" + _error + ")");
                    return;
                }
                _latest = Parse((string)st["body"]);
                if (_latest == null) { _state = State.UpToDate; Log.Info("Updates: GitHub's latest release isn't a version number"); return; }
                _state = IsNewer(Runtime.Version, _latest.Version) ? State.Available : State.UpToDate;
                Log.Info("Updates: latest release " + _latest.Tag + (_state == State.Available ? " - newer than " + Runtime.Version + " (UPDATE NOW on the main menu)" : " - up to date"));
            }
            else if (_state == State.Downloading)
            {
                if (state != "done") { Fail((string)st["error"] ?? "download failed"); return; }
                string pkg = PackageIn(UnpackedFolder);
                if (pkg == null) { Fail("the download isn't a Decksplash Revived package"); return; }
                Log.Info("Updates: " + _latest.Version + " downloaded and unpacked (" + st["files"] + " files)");
                StartMusic(pkg);
            }
            else if (_state == State.DownloadingMusic)
            {
                if (state == "done")
                {
                    try
                    {
                        MusicAdded = MusicPack.AddSongs(MusicUnpacked, MusicPack.Folder, true);
                        MusicStep = "added " + MusicAdded + " song(s)";
                        Log.Info("Updates: " + MusicAdded + " song(s) from " + MusicPack.ZipName + " added to " + MusicPack.Folder);
                        MusicLibrary.Scan(true);
                    }
                    catch (Exception e) { MusicStep = "songs not added: " + e.Message; Log.Warn("Updates: couldn't add the songs (" + e.Message + "); Options > Audio > Included Music can get them later"); }
                }
                else
                {
                    MusicStep = "music download failed: " + ((string)st["error"] ?? "");
                    Log.Warn("Updates: " + MusicStep + " - the update goes on without it (Options > Audio > Included Music can get the songs later)");
                }
                try { if (Directory.Exists(MusicUnpacked)) Directory.Delete(MusicUnpacked, true); } catch { }
                _state = State.Ready;
                Log.Info("Updates: " + _latest.Version + " ready - INSTALL AND RESTART");
            }
        }

        static long _received, _total = -1;

        /// <summary>What the update did about the included songs: "not needed", "added n song(s)", "no music zip", or why not.</summary>
        public static string MusicStep = "";
        public static int MusicAdded;
        public static List<string> MusicMissing = new List<string>();
        static string MusicUnpacked { get { return Path.Combine(Folder, (_latest != null ? _latest.Version : "new") + " music"); } }

        /// <summary>After the mod's zip: the new version's songs (its files\Music\Included songs.txt) - if the player has them
        /// all (or deleted some on purpose), nothing more is downloaded; otherwise the release's addedmusic.zip.</summary>
        static void StartMusic(string pkg)
        {
            MusicAdded = 0;
            List<string> songs = MusicPack.ReadList(Path.Combine(Path.Combine(Path.Combine(pkg, "files"), "Music"), MusicPack.ListName));
            if (songs == null) songs = _latest.MusicZip != null ? MusicPack.SongFiles : new List<string>();
            MusicMissing = MusicPack.Missing(MusicPack.Folder, songs, true);
            if (MusicMissing.Count == 0) { MusicStep = "not needed"; Log.Info("Updates: the " + songs.Count + " included song(s) are all in the Music folder - " + MusicPack.ZipName + " not downloaded"); _state = State.Ready; return; }
            if (_latest.MusicZip == null) { MusicStep = "no music zip"; Log.Info("Updates: " + MusicMissing.Count + " included song(s) missing, but the release has no " + MusicPack.ZipName); _state = State.Ready; return; }
            try { if (Directory.Exists(MusicUnpacked)) Directory.Delete(MusicUnpacked, true); } catch { }
            _received = 0; _total = _latest.MusicZipSize;
            _job = Fetch(new JObject { { "url", _latest.MusicZip }, { "file", Path.Combine(Folder, MusicPack.ZipName) }, { "unzip", MusicUnpacked } });
            if (_job == 0) { MusicStep = "music not downloaded (network library)"; _state = State.Ready; return; }
            _state = State.DownloadingMusic;
            Log.Info("Updates: " + MusicMissing.Count + " included song(s) missing - downloading " + _latest.MusicZip);
        }

        static void Fail(string why)
        {
            _state = State.Failed;
            _error = why ?? "";
            Log.Warn("Updates: " + _error);
        }

        static string UnpackedFolder { get { return Path.Combine(Folder, _latest != null ? _latest.Version : "new"); } }

        public static void Pressed()
        {
            try
            {
                switch (_state)
                {
                    case State.Available:
                    case State.Failed:
                        if (_latest == null) return;
                        if (Util.Blank(_latest.Zip)) { Log.Info("Updates: the release has no zip; opening its page"); Application.OpenURL(_latest.Page); return; }
                        StartDownload();
                        break;
                    case State.Ready:
                        InstallAndRestart();
                        break;
                }
            }
            catch (Exception e) { Fail(e.Message); Log.Exception("Update Now", e); }
        }

        static void StartDownload()
        {
            try { if (Directory.Exists(UnpackedFolder)) Directory.Delete(UnpackedFolder, true); } catch (Exception e) { Log.Warn("Updates: old download not removed: " + e.Message); }
            _received = 0; _total = _latest.ZipSize;
            _job = Fetch(new JObject { { "url", _latest.Zip }, { "file", Path.Combine(Folder, _latest.Version + ".zip") }, { "unzip", UnpackedFolder } });
            if (_job == 0) { Fail("the network library can't download"); return; }
            _state = State.Downloading;
            Log.Info("Updates: downloading " + _latest.Zip);
        }

        /// <summary>Writes the finishing script, starts it and closes the game (the self-test stops before the last two).</summary>
        public static string InstallAndRestart() { return InstallAndRestart(Process.GetCurrentProcess().Id); }

        public static string InstallAndRestart(int waitFor)
        {
            string pkg = PackageIn(UnpackedFolder);
            if (pkg == null) { Fail("the downloaded update is gone; press to download it again"); return null; }
            string script = Path.Combine(Folder, "finish update.cmd");
            string sub = string.Equals(Path.GetFullPath(pkg).TrimEnd('\\', '/'), Path.GetFullPath(UnpackedFolder).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ? "" : Path.GetFileName(pkg);
            File.WriteAllText(script, FinishScript(_latest.Version, waitFor, sub, TestDriver.Active), Encoding.ASCII);
            if (TestDriver.Active) return script;
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\"\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = false;
            psi.WorkingDirectory = Folder;
            Process.Start(psi);
            Log.Info("Updates: installing " + _latest.Version + " - the game closes and starts again");
            Application.Quit();
            return script;
        }

        /// <summary>After an update (or one that was left half way): the download folder isn't needed any more.</summary>
        static void CleanUp()
        {
            if (_cleanAt < 0f) { _cleanAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < _cleanAt) return;
            _cleaned = true;
            if (TestDriver.Active || _state == State.Downloading || _state == State.DownloadingMusic || _state == State.Ready) return;
            try
            {
                string dir = Path.Combine(GameFolder, FolderName);
                if (Directory.Exists(dir)) { Directory.Delete(dir, true); Log.Info("Updates: removed the finished update's download folder"); }
            }
            catch (Exception e) { Log.Info("Updates: download folder not removed yet (" + e.Message + ")"); }
        }

        // ---------------- the button ----------------
        public const string HolderName = "DSR Update Corner";

        /// <summary>A copy of the GitHub link (the game's news panel), in its own holder just below it.</summary>
        public static void Attach(Transform githubPanel, Vector2 holderPosition)
        {
            try
            {
                Transform corner = githubPanel.parent;
                Transform screen = corner != null ? corner.parent : null;
                if (screen == null) return;
                Transform old = screen.Find(HolderName);
                if (old != null) UnityEngine.Object.Destroy(old.gameObject);
                GameObject holder = new GameObject(HolderName, typeof(RectTransform));
                holder.layer = githubPanel.gameObject.layer;
                RectTransform h = (RectTransform)holder.transform;
                h.SetParent(screen, false);
                RectTransform c = (RectTransform)corner;
                h.anchorMin = c.anchorMin; h.anchorMax = c.anchorMax; h.pivot = c.pivot; h.sizeDelta = c.sizeDelta;
                h.anchoredPosition = holderPosition + new Vector2(0f, -(((RectTransform)githubPanel).sizeDelta.y + 10f));
                h.localScale = Vector3.one;
                GameObject copy = UnityEngine.Object.Instantiate(githubPanel.gameObject, h, false);
                copy.name = "DSR Update Now";
                _button = copy.GetComponent<Button>();
                for (int i = 0; i < _button.onClick.GetPersistentEventCount(); i++) _button.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(Pressed);
                Transform header = copy.transform.Find("HeaderText");
                _text = header != null ? header.GetComponent<Text>() : copy.GetComponentInChildren<Text>(true);
                _shown = null;
                Refresh();
            }
            catch (Exception e) { Log.Exception("Update Now button", e); }
        }

        static bool _enabled = true;

        static void Refresh()
        {
            if (_button == null || !_button) return;
            bool show = _state == State.Available || _state == State.Downloading || _state == State.DownloadingMusic || _state == State.Ready || _state == State.Failed;
            if (_button.gameObject.activeSelf != show) _button.gameObject.SetActive(show);
            if (!show) return;
            string label = Label(_state, _latest, _received, _total, _error);
            if (_text != null && label != _shown) { _text.text = label; _shown = label; }
            bool interactable = _state != State.Downloading && _state != State.DownloadingMusic && GitHubEnabled;
            if (_button.interactable != interactable) _button.interactable = interactable;
        }

        static bool GitHubEnabled { get { return _enabled; } }
        public static void FollowGitHub(bool on) { _enabled = on; Refresh(); }

        // ---------------- self-test ----------------
        /// <summary>Self-test: pretend a newer version is out (the real release's zip is downloaded, nothing is installed).</summary>
        public static void TestPretend(Release r) { _latest = r; _state = State.Available; _shown = null; MusicStep = ""; MusicAdded = 0; Refresh(); }
        public static void TestCheck() { _checked = true; Check(); }
        public static bool Busy { get { return _job > 0; } }
    }
}
