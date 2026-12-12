// Decksplash Revived 1.9.17 - the included songs as their own download.
// Each GitHub release has two files: the mod (Decksplash-Revived-x.y.z.zip, no songs) and addedmusic.zip (the songs that
// come with the mod, and their credits). The songs are fetched:
//   * by UPDATE NOW, when the new version lists songs the player doesn't have (it skips the download when they're all
//     there; songs the player deleted on purpose stay deleted);
//   * by Options > Audio > Included Music: DOWNLOAD (greyed out as INSTALLED when every song is in the Music folder).
// Songs go into the Music folder the game plays from; ones already there are never replaced.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeckSplashRevival
{
    public static class MusicPack
    {
        public const string ZipName = "addedmusic.zip";
        public const string LatestUrl = "https://github.com/" + Updater.Repo + "/releases/latest/download/" + ZipName;
        /// <summary>The release's list of its songs (in the mod's zip, files\Music): one file name per line.</summary>
        public const string ListName = "Included songs.txt";
        /// <summary>Songs added to the Music folder, kept there so a song the player deletes isn't added again by updates.</summary>
        public const string AddedListName = "Songs added by Decksplash Revived.txt";
        public const string DownloadFolderName = "Decksplash Revived Music Download";

        /// <summary>This version's songs (the ones credited in Options > Credits), as their file names.</summary>
        public static List<string> SongFiles
        {
            get { return ModCredits.HomeRecordings.Concat(ModCredits.StartSomewhere).Select(t => ModCredits.Artist + " - " + t + ".mp3").ToList(); }
        }

        /// <summary>The release's song list file's text for these songs.</summary>
        public static string ListText(IEnumerable<string> songs) { return string.Join("\r\n", songs.ToArray()) + "\r\n"; }

        public static List<string> ReadList(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                return File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception e) { Log.Warn("Music: couldn't read " + file + ": " + e.Message); return null; }
        }

        /// <summary>The MP3 file names in a folder and its sub-folders (where the game finds songs).</summary>
        public static HashSet<string> Present(string folder)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Directory.Exists(folder))
                    foreach (string f in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
                        if (f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) names.Add(Path.GetFileName(f));
            }
            catch (Exception e) { Log.Warn("Music: couldn't look in " + folder + ": " + e.Message); }
            return names;
        }

        /// <summary>Songs added before (by an installer or a download) - the ones missing now were deleted on purpose.</summary>
        public static HashSet<string> AddedBefore(string folder)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> l = ReadList(Path.Combine(folder, AddedListName));
            if (l != null) foreach (string n in l) names.Add(n);
            return names;
        }

        /// <summary>Songs of `songs` that aren't in the folder. With keepDeleted, songs added before and deleted since don't count.</summary>
        public static List<string> Missing(string folder, IEnumerable<string> songs, bool keepDeleted)
        {
            HashSet<string> have = Present(folder);
            if (keepDeleted) have.UnionWith(AddedBefore(folder));
            return songs.Where(s => !have.Contains(s)).ToList();
        }

        /// <summary>The folder the game plays music from (the self-test uses its own).</summary>
        public static string Folder { get { return !Util.Blank(TestFolder) ? TestFolder : MusicLibrary.Folder; } }
        public static string TestFolder;

        /// <summary>Every included song is in the Music folder.</summary>
        public static bool Installed { get { return Missing(Folder, SongFiles, false).Count == 0; } }

        /// <summary>Moves the songs found in an unpacked addedmusic.zip into the Music folder (only those not there yet; with
        /// keepDeleted also not those deleted on purpose), with the credits file; notes them as added. Returns how many.</summary>
        public static int AddSongs(string unpacked, string folder, bool keepDeleted)
        {
            Directory.CreateDirectory(folder);
            HashSet<string> have = Present(folder);
            if (keepDeleted) have.UnionWith(AddedBefore(folder));
            List<string> added = new List<string>();
            foreach (string f in Directory.GetFiles(unpacked, "*.*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(f);
                if (name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    if (have.Contains(name)) continue;
                    string to = Path.Combine(folder, name);
                    if (File.Exists(to)) continue;
                    File.Move(f, to);
                    have.Add(name);
                    added.Add(name);
                }
                else if (string.Equals(name, "Music credits.txt", StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(f, Path.Combine(folder, name), true);
                }
            }
            if (added.Count > 0)
            {
                string list = Path.Combine(folder, AddedListName);
                HashSet<string> before = AddedBefore(folder);
                List<string> lines = new List<string>();
                if (!File.Exists(list)) lines.Add("Songs Decksplash Revived has added to this folder. A song you delete is not added again by updates.");
                lines.AddRange(added.Where(a => !before.Contains(a)));
                File.AppendAllText(list, string.Join("\r\n", lines.ToArray()) + "\r\n");
            }
            return added.Count;
        }

        // ---------------- Options > Audio > Included Music ----------------
        public enum State { Idle, Downloading, Adding, Done, Failed }
        static State _state = State.Idle;
        static int _job;
        static long _received, _total = -1;
        static string _error = "";
        static float _nextPoll, _cleanAt = -1f;
        static bool _cleaned;
        static volatile bool _adding;
        static int _addedCount;
        static string _addError;

        public static State Current { get { return _state; } }
        public static string Error { get { return _error; } }
        public static int LastAdded { get { return _addedCount; } }
        /// <summary>Where the zip is downloaded and unpacked: in the game folder (the self-test's next to its own Music folder).</summary>
        public static string DownloadFolder
        {
            get { return Path.Combine(Util.Blank(TestFolder) ? Updater.GameFolder : (Path.GetDirectoryName(TestFolder.TrimEnd('\\', '/')) ?? TestFolder), DownloadFolderName); }
        }
        public static string Url = LatestUrl;

        /// <summary>What the Included Music button says, and whether it can be pressed.</summary>
        public static string Label(State state, bool installed, long received, long total)
        {
            switch (state)
            {
                case State.Downloading:
                    return total > 0 ? "Downloading " + Mathf.Clamp(Mathf.FloorToInt(received * 100f / total), 0, 100) + "%" : "Downloading " + (received / 1048576) + " MB";
                case State.Adding: return "Adding songs...";
                case State.Failed: return installed ? "Installed" : "Failed - Try Again";
                default: return installed ? "Installed" : "Download";
            }
        }

        public static bool CanPress(State state, bool installed) { return !installed && (state == State.Idle || state == State.Failed || state == State.Done); }

        public static void Download()
        {
            if (_state == State.Downloading || _state == State.Adding) return;
            string dir = DownloadFolder;
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception e) { Log.Warn("Music: old download not removed: " + e.Message); }
            _received = 0; _total = -1; _error = "";
            // 1.9.19: the newest release that has addedmusic.zip (found by the update check), else the one marked Latest
            string url = Url == LatestUrl && !Util.Blank(Updater.NewestMusicZip) ? Updater.NewestMusicZip : Url;
            _job = Updater.Fetch(new JObject { { "url", url }, { "file", Path.Combine(dir, ZipName) }, { "unzip", Path.Combine(dir, "songs") } });
            if (_job == 0) { _state = State.Failed; _error = "the network library can't download"; return; }
            _state = State.Downloading;
            Log.Info("Music: downloading " + url);
        }

        public static void Tick()
        {
            if (!_cleaned)
            {
                if (_cleanAt < 0f) _cleanAt = Time.realtimeSinceStartup + 10f;
                else if (Time.realtimeSinceStartup >= _cleanAt)
                {
                    _cleaned = true;
                    if (_state == State.Idle && !TestDriver.Active)
                        try { if (Directory.Exists(DownloadFolder)) Directory.Delete(DownloadFolder, true); } catch { }
                }
            }
            if (_state == State.Downloading && _job > 0 && Time.realtimeSinceStartup >= _nextPoll)
            {
                _nextPoll = Time.realtimeSinceStartup + 0.25f;
                JObject st = Updater.Status(_job);
                if (st == null) { _job = 0; _state = State.Failed; _error = "the download was lost"; return; }
                string s = (string)st["state"];
                _received = (long)st["received"]; _total = (long)st["total"];
                if (s == "running") return;
                Updater.Forget(_job);
                _job = 0;
                if (s != "done") { _state = State.Failed; _error = (string)st["error"] ?? "download failed"; Log.Warn("Music: " + _error); return; }
                // moving the songs (and a copy across drives, if the Music folder is elsewhere) happens off the main thread
                _state = State.Adding;
                string from = Path.Combine(DownloadFolder, "songs"), to = Folder, dl = DownloadFolder;
                _adding = true; _addError = null;
                new Thread(() =>
                {
                    try { _addedCount = AddSongs(from, to, false); try { Directory.Delete(dl, true); } catch { } }
                    catch (Exception e) { _addError = e.Message; }
                    finally { _adding = false; }
                }) { IsBackground = true, Name = "DSR music add" }.Start();
            }
            if (_state == State.Adding && !_adding)
            {
                if (_addError != null) { _state = State.Failed; _error = _addError; Log.Warn("Music: couldn't add the songs: " + _addError); return; }
                _state = State.Done;
                MusicLibrary.Scan(true);
                Log.Info("Music: " + _addedCount + " song(s) added to " + Folder + (Installed ? " - all included songs installed" : ""));
            }
        }

        public static long Received { get { return _received; } }
        public static long Total { get { return _total; } }

        /// <summary>Self-test: back to the start (its own folder).</summary>
        public static void TestReset(string folder, string url) { TestFolder = folder; Url = url ?? LatestUrl; _state = State.Idle; _job = 0; _error = ""; }
    }
}
