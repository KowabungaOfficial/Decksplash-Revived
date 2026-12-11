// Decksplash Revived 1.4 - your own music: MP3s from the Music folder play during matches, Free Skate and challenges
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace DeckSplashRevival
{
    public class Song
    {
        public string Path, Artist, Title;
        public string Display { get { return Util.Blank(Artist) ? Title : Artist + " - " + Title; } }

        /// <summary>"Artist - Song.mp3" (or "01 - Artist - Song.mp3": a leading track number is dropped).</summary>
        public static Song FromFile(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path) ?? "";
            name = name.Replace('_', ' ').Trim();
            string artist = "", title = name;
            int dash = name.IndexOf(" - ", StringComparison.Ordinal);
            if (dash < 0) dash = name.IndexOf(" – ", StringComparison.Ordinal);
            if (dash > 0)
            {
                artist = name.Substring(0, dash).Trim();
                title = name.Substring(dash + 3).Trim();
                // "01 - Artist - Song": the first part was only a track number
                int n;
                if (int.TryParse(artist, out n))
                {
                    int dash2 = title.IndexOf(" - ", StringComparison.Ordinal);
                    if (dash2 > 0) { artist = title.Substring(0, dash2).Trim(); title = title.Substring(dash2 + 3).Trim(); }
                    else artist = "";
                }
            }
            if (Util.Blank(title)) { title = artist; artist = ""; }
            return new Song { Path = path, Artist = artist, Title = title };
        }
    }

    public static class MusicLibrary
    {
        static List<Song> _songs = new List<Song>();
        static readonly HashSet<string> _bad = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // files that would not play
        static readonly List<int> _queue = new List<int>();
        static float _scannedAt = -1000f;
        static int _last = -1;

        public static string Folder
        {
            get
            {
                Config.EnsureLoaded();
                string root = Path.GetDirectoryName(Application.dataPath);
                if (Util.Blank(root)) root = Application.dataPath;
                string f = Config.MusicFolder;
                if (Util.Blank(f)) f = "Music";
                return Path.IsPathRooted(f) ? f : Path.Combine(root, f);
            }
        }

        public static int Count { get { Scan(false); return _songs.Count; } }

        static volatile bool _scanning;
        static List<string> _found;            // finished background scan, picked up on the main thread
        static readonly object _scanLock = new object();

        /// <summary>Looks for MP3s. The first look (or force) happens straight away; later ones run in the background
        /// every 10 seconds so a big music library never stalls the game.</summary>
        public static void Scan(bool force)
        {
            TakeResults();
            bool first = _scannedAt < 0f;
            if (!force && !first && (_scanning || Time.realtimeSinceStartup - _scannedAt < 10f)) return;
            _scannedAt = Time.realtimeSinceStartup;
            string folder = Folder;
            HashSet<string> bad = new HashSet<string>(_bad, StringComparer.OrdinalIgnoreCase);
            if (force || first)
            {
                List<string> files = Find(folder, bad);
                if (files != null) { lock (_scanLock) _found = files; TakeResults(); }
                return;
            }
            _scanning = true;
            Thread t = new Thread(() =>
            {
                try { List<string> files = Find(folder, bad); if (files != null) lock (_scanLock) _found = files; }
                finally { _scanning = false; }
            }) { IsBackground = true, Name = "DSR music scan" };
            t.Start();
        }

        static List<string> Find(string folder, HashSet<string> bad)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, "Put your MP3s here.txt"),
                        "Put MP3 files in this folder (sub-folders work too) and Decksplash Revived plays them during matches,\r\n" +
                        "Free Skate and challenges, instead of the game's own match music.\r\n\r\n" +
                        "Name the files  Artist - Song.mp3  and the game shows the artist and song when each one starts.\r\n\r\n" +
                        "Options > Audio has the My Music Volume slider, and switches for playing your music and showing song names.\r\n" +
                        "While you skate: D-pad right (or F8) skips to the next song, D-pad left (or F7) goes back a song.\r\n");
                }
                return Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(p => p.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && !bad.Contains(p))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception e) { Log.Warn("Music folder " + folder + ": " + e.Message); return null; }
        }

        static void TakeResults()
        {
            List<string> files;
            lock (_scanLock) { files = _found; _found = null; }
            if (files == null) return;
            files.RemoveAll(p => _bad.Contains(p));
            bool changed = files.Count != _songs.Count || files.Where((p, i) => _songs[i].Path != p).Any();
            if (!changed) return;
            _songs = files.Select(Song.FromFile).ToList();
            _queue.Clear();
            Log.Info("Music folder: " + _songs.Count + " song(s) in " + Folder);
        }

        /// <summary>Shuffled order: every song once before any repeats, and never the same song twice in a row.</summary>
        public static Song Next()
        {
            Scan(false);
            if (_songs.Count == 0) return null;
            if (_queue.Count == 0)
            {
                for (int i = 0; i < _songs.Count; i++) _queue.Add(i);
                if (Config.ShuffleMusic)
                    for (int i = _queue.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); int t = _queue[i]; _queue[i] = _queue[j]; _queue[j] = t; }
                if (_queue.Count > 1 && _queue[0] == _last) { int t = _queue[0]; _queue[0] = _queue[1]; _queue[1] = t; }
            }
            int idx = _queue[0];
            _queue.RemoveAt(0);
            _last = idx;
            return _songs[idx];
        }

        public static void Skip(Song bad)
        {
            if (bad == null) return;
            _bad.Add(bad.Path);
            _songs.RemoveAll(s => s.Path == bad.Path);
            _queue.Clear();
        }
    }

    /// <summary>Decodes one MP3 on a background thread into a small ring buffer (stereo floats at the file's sample rate).</summary>
    public class Mp3Stream : IDisposable
    {
        readonly string _path;
        Thread _thread;
        volatile bool _stop;
        public volatile bool Ready, Ended, Failed;
        public string Error;
        public int SampleRate = 44100;
        readonly float[] _ring;
        readonly int _frames;            // ring capacity in stereo frames
        long _written, _read;            // frames
        readonly object _lock = new object();
        long _seekMs = -1;               // a seek asked for by the main thread (milliseconds), done by the decoder thread
        long _origin, _baseFrames;       // ring position of the last seek, and the song position (frames) it stands for
        public volatile int SeekCount;   // bumped after every seek (the output drops its fractional position)
        double _duration = -1;           // seconds; -1 while unknown

        /// <summary>Song length in seconds (-1 until the decoder has worked it out).</summary>
        public double Duration { get { return Interlocked.CompareExchange(ref _duration, 0, 0); } }

        /// <summary>Where the song is now, in seconds (what has been heard, not what has been decoded).</summary>
        public double Position
        {
            get
            {
                lock (_lock) return SampleRate > 0 ? (_baseFrames + (_read - _origin)) / (double)SampleRate : 0;
            }
        }

        /// <summary>Jump to a point in the song (seconds). Safe to call from the main thread at any time.</summary>
        public void Seek(double seconds)
        {
            Interlocked.Exchange(ref _seekMs, (long)(Math.Max(0, seconds) * 1000));
        }

        public Mp3Stream(string path, int seconds = 3)
        {
            _path = path;
            _frames = 48000 * seconds;
            _ring = new float[_frames * 2];
        }

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "DSR music", Priority = System.Threading.ThreadPriority.AboveNormal };
            _thread.Start();
        }

        void Run()
        {
            NLayer.MpegFile mp3 = null;
            try
            {
                mp3 = new NLayer.MpegFile(_path);
                SampleRate = mp3.SampleRate > 0 ? mp3.SampleRate : 44100;
                int ch = Math.Max(1, mp3.Channels);
                float[] buf = new float[4096 * ch];
                Ready = true;
                try
                {
                    double d = mp3.Duration.TotalSeconds;
                    Interlocked.Exchange(ref _duration, d > 0.5 ? d : -1);
                }
                catch { }
                while (!_stop)
                {
                    long seek = Interlocked.Exchange(ref _seekMs, -1);
                    if (seek >= 0) { DoSeek(mp3, seek / 1000.0); continue; }
                    if (Ended) { Thread.Sleep(20); continue; }   // at the end: wait for a seek back (or Dispose)
                    int got = mp3.ReadSamples(buf, 0, buf.Length);
                    if (got <= 0) { Ended = true; continue; }
                    int frames = got / ch;
                    int done = 0;
                    while (done < frames && !_stop && Interlocked.Read(ref _seekMs) < 0)
                    {
                        int space;
                        lock (_lock) space = _frames - (int)(_written - _read);
                        if (space <= 0) { Thread.Sleep(15); continue; }
                        int n = Math.Min(space, frames - done);
                        lock (_lock)
                        {
                            for (int i = 0; i < n; i++)
                            {
                                int src = (done + i) * ch;
                                float l = buf[src], r = ch > 1 ? buf[src + 1] : l;
                                int dst = (int)((_written + i) % _frames) * 2;
                                _ring[dst] = l; _ring[dst + 1] = r;
                            }
                            _written += n;
                        }
                        done += n;
                    }
                }
            }
            catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; Failed = true; }
            finally
            {
                try { if (mp3 != null) mp3.Dispose(); } catch { }
                Ready = true;
                Ended = true;
            }
        }

        void DoSeek(NLayer.MpegFile mp3, double seconds)
        {
            double d = Duration;
            if (d > 0) seconds = Math.Min(seconds, Math.Max(0, d - 0.25));
            double landed = seconds;
            try
            {
                if (mp3.CanSeek) { mp3.Time = TimeSpan.FromSeconds(seconds); landed = mp3.Time.TotalSeconds; }
            }
            catch (Exception e) { Log.Warn("Music seek to " + seconds.ToString("0.0") + " s failed: " + e.Message); return; }
            lock (_lock)
            {
                _read = _written;                 // drop what was decoded before the jump
                _origin = _written;
                _baseFrames = (long)(landed * SampleRate);
            }
            Ended = false;
            SeekCount++;
        }

        public int Available { get { lock (_lock) return (int)(_written - _read); } }
        public bool Drained { get { return Ended && Available < 2; } }

        /// <summary>Stereo frame i ahead of the read position (call under the reader's own bounds checks).</summary>
        public void Peek(int i, out float l, out float r)
        {
            int idx = (int)((_read + i) % _frames) * 2;
            l = _ring[idx]; r = _ring[idx + 1];
        }

        public void Consume(int frames) { lock (_lock) _read += Math.Min(frames, (int)(_written - _read)); }

        public void Dispose()
        {
            _stop = true;
            try { if (_thread != null && !_thread.Join(500)) _thread.Abort(); } catch { }
        }
    }

    /// <summary>Plays the current Mp3Stream through an AudioSource filter (resampled to the output rate), with fades.</summary>
    public class MusicOutput : MonoBehaviour
    {
        public volatile Mp3Stream Stream;
        public volatile float Volume = 0.8f;     // set from the main thread
        volatile float _gain;                     // current fade level 0..1
        public volatile float FadeTarget;
        public volatile float FadePerSecond = 2f;
        int _outRate = 48000;
        double _pos;                              // fractional source frame
        public volatile bool Paused;
        float _pauseGain = 1f;                    // 1 playing, 0 paused (ramped over ~30 ms)
        int _seenSeek;
        AudioSource _src;

        void Awake()
        {
            _outRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = true;
            _src.spatialBlend = 0f;
            _src.priority = 0;
            _src.ignoreListenerPause = true;      // keeps playing on the pause screen
            _src.bypassReverbZones = true;
            _src.volume = 1f;
            _src.clip = AudioClip.Create("dsr_music_carrier", _outRate, 2, _outRate, false);
            _src.Play();
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            Mp3Stream s = Stream;
            float vol = Volume;
            float gain = _gain, target = FadeTarget;
            float step = FadePerSecond / Math.Max(1, _outRate);
            int frames = data.Length / Math.Max(1, channels);
            if (s == null || !s.Ready || s.Failed && s.Available < 2)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }
            if (s.SeekCount != _seenSeek) { _seenSeek = s.SeekCount; _pos = 0; }
            bool paused = Paused;
            float pg = _pauseGain, pstep = 1f / Math.Max(1, _outRate * 0.03f);
            if (paused && pg <= 0f) { Array.Clear(data, 0, data.Length); return; }
            double ratio = (double)s.SampleRate / _outRate;
            int avail = s.Available;
            double pos = _pos;
            for (int f = 0; f < frames; f++)
            {
                int i0 = (int)pos;
                float l = 0f, r = 0f;
                pg = paused ? Math.Max(0f, pg - pstep) : Math.Min(1f, pg + pstep);
                if (paused && pg <= 0f)
                {
                    for (int c = 0; c < channels; c++) data[f * channels + c] = 0f;
                    continue;
                }
                if (i0 + 1 < avail)
                {
                    float t = (float)(pos - i0), l0, r0, l1, r1;
                    s.Peek(i0, out l0, out r0);
                    s.Peek(i0 + 1, out l1, out r1);
                    l = l0 + (l1 - l0) * t;
                    r = r0 + (r1 - r0) * t;
                    pos += ratio;
                }
                if (gain < target) gain = Math.Min(target, gain + step); else if (gain > target) gain = Math.Max(target, gain - step);
                float a = vol * gain * pg;
                int o = f * channels;
                if (channels == 1) data[o] = (l + r) * 0.5f * a;
                else
                {
                    data[o] = l * a; data[o + 1] = r * a;
                    for (int c = 2; c < channels; c++) data[o + c] = 0f;
                }
            }
            int whole = (int)pos;
            if (whole > 0) s.Consume(whole);
            _pos = pos - whole;
            _gain = gain;
            _pauseGain = pg;
        }

        public float Gain { get { return _gain; } }
        public void ResetPosition() { _pos = 0; }
    }

    /// <summary>Starts and stops your music with the game modes, and moves on to the next song.</summary>
    public static class MusicDirector
    {
        static MusicOutput _out;
        static Mp3Stream _stream, _fading;
        static Song _song;
        static bool _active, _inGameplay;
        static string _mode;
        static float _nextEnforce, _fadeDoneAt, _nextRetry;
        static UnityEngine.Audio.AudioMixer _mixer;
        static bool _gameMusicMuted;
        // songs played so far, so D-pad left can go back; _pos is the one playing
        static readonly List<Song> _history = new List<Song>();
        static int _pos = -1;
        const int HistoryMax = 100;

        public static bool Playing { get { return _active && _song != null; } }
        public static Song Current { get { return _song; } }
        public static bool HasSong { get { return _active && _song != null && _stream != null; } }
        public static bool Paused { get { return _out != null && _out.Paused; } }
        public static double Position { get { Mp3Stream s = _stream; return s != null ? s.Position : 0; } }
        public static double Duration { get { Mp3Stream s = _stream; return s != null ? s.Duration : -1; } }

        // ---- the pause-menu music player
        public static void TogglePause()
        {
            if (!HasSong) return;
            Out.Paused = !Out.Paused;
            Log.Info(Out.Paused ? "My music paused" : "My music playing");
        }
        public static void Next() { if (!HasSong) return; Out.Paused = false; NextSong(); }
        public static void Previous() { if (!HasSong) return; Out.Paused = false; PreviousSong(); }
        public static void Seek(double seconds) { Mp3Stream s = _stream; if (s != null && HasSong) s.Seek(seconds); }
        /// <summary>Why there's nothing to play, for the pause-menu player.</summary>
        public static string IdleReason()
        {
            if (!Config.PlayMyMusic) return "My music is off (Options > Audio)";
            if (MusicLibrary.Count == 0) return "Put MP3 files in the Music folder";
            return "Not playing";
        }

        static MusicOutput Out
        {
            get
            {
                if (_out == null)
                {
                    GameObject go = new GameObject("DSR_Music");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _out = go.AddComponent<MusicOutput>();
                }
                return _out;
            }
        }

        /// <summary>A match, Free Skate or a challenge has started.</summary>
        public static void StartGameplay(string mode)
        {
            try
            {
                Config.EnsureLoaded();
                _inGameplay = true;
                _mode = mode;
                if (!Config.PlayMyMusic) return;
                MusicLibrary.Scan(false);
                if (MusicLibrary.Count == 0) return;
                if (_active && _stream != null && !_stream.Drained) { MuteGameMusic(true); return; }   // keep the song going (retry, next challenge)
                _active = true;
                MuteGameMusic(true);
                NextSong();
            }
            catch (Exception e) { Log.Exception("music start", e); }
        }

        /// <summary>Back to the menus, or the results screen: fade out and give the music back to the game.</summary>
        public static void StopGameplay(string why)
        {
            try
            {
                _inGameplay = false;
                if (!_active) { if (_gameMusicMuted) MuteGameMusic(false); return; }
                _active = false;
                if (_out != null) { _out.FadePerSecond = 1.6f; _out.FadeTarget = 0f; }
                _fading = _stream;
                _stream = null;
                _fadeDoneAt = Time.realtimeSinceStartup + 0.8f;
                _song = null;
                Toasts.HideNowPlaying();
                MuteGameMusic(false);
                Log.Info("My music stopped (" + why + ")");
            }
            catch (Exception e) { Log.Exception("music stop", e); }
        }

        /// <summary>The next song: forward through songs you went back past, then new ones from the shuffle.</summary>
        static void NextSong()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Song s;
                if (_pos >= 0 && _pos < _history.Count - 1) s = _history[++_pos];
                else
                {
                    s = MusicLibrary.Next();
                    if (s == null) { _active = false; MuteGameMusic(false); return; }
                    _history.Add(s);
                    if (_history.Count > HistoryMax) _history.RemoveAt(0);
                    _pos = _history.Count - 1;
                }
                if (Play(s)) return;
            }
        }

        /// <summary>Back a song (the first song of the session starts again instead).</summary>
        static void PreviousSong()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (_pos <= 0 || _pos > _history.Count - 1)
                {
                    if (_song != null && Play(_song)) return;
                    NextSong();
                    return;
                }
                if (Play(_history[--_pos])) return;
            }
        }

        static bool Play(Song s)
        {
            if (s == null) return false;
            if (!File.Exists(s.Path))
            {
                MusicLibrary.Skip(s);
                MusicLibrary.Scan(true);
                int i = _history.IndexOf(s);
                if (i >= 0) { _history.RemoveAt(i); if (_pos >= i) _pos--; }
                return false;
            }
            if (_stream != null) _stream.Dispose();
            _stream = new Mp3Stream(s.Path);
            _stream.Start();
            _song = s;
            MusicOutput o = Out;
            o.Volume = Volume();
            o.ResetPosition();
            o.Stream = _stream;
            o.FadePerSecond = 4f;
            o.FadeTarget = 1f;
            Toasts.NowPlaying(s.Title, s.Artist);
            Log.Info("Now playing (" + _mode + "): " + s.Display);
            return true;
        }

        /// <summary>D-pad left / right while skating: back a song / next song. Not while a menu (pause, options) is open.</summary>
        static int SongButtons()
        {
            int dir = 0;
            if (Input.GetKeyDown(KeyCode.F8)) dir = 1;
            else if (Input.GetKeyDown(KeyCode.F7)) dir = -1;
            else
            {
                InControl.InputDevice dev = InControl.InputManager.IsSetup ? InControl.InputManager.ActiveDevice : null;
                if (dev == null || dev == InControl.InputDevice.Null) return 0;
                if (dev.DPadRight.WasPressed) dir = 1;
                else if (dev.DPadLeft.WasPressed) dir = -1;
                if (dir != 0 && MenuOpen()) return 0;
            }
            return dir;
        }

        static bool MenuOpen()
        {
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            if (sel != null && sel.activeInHierarchy) return true;
            UI.Screens.PauseScreenData pause = UnityEngine.Object.FindObjectOfType<UI.Screens.PauseScreenData>();
            return pause != null && pause.isActiveAndEnabled;
        }

        static float Volume()
        {
            float v = Mathf.Clamp01(Config.MyMusicVolume);
            return v * v;   // closer to how loud it sounds
        }

        static void MuteGameMusic(bool mute)
        {
            try
            {
                if (_mixer == null) _mixer = Resources.Load<UnityEngine.Audio.AudioMixer>("Audio/SkateyboardAudioMixer");
                if (mute)
                {
                    if (_mixer != null) _mixer.SetFloat("MusicVol", -80f);
                    _gameMusicMuted = true;
                }
                else if (_gameMusicMuted)
                {
                    _gameMusicMuted = false;
                    new Data.Settings.Audio.AudioSettingsLoader().ApplySettings();   // the player's own Music Volume again
                }
            }
            catch (Exception e) { Log.Exception("game music volume", e); }
        }

        public static void Tick()
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                if (_fading != null && now >= _fadeDoneAt)
                {
                    if (_out != null && _out.Stream == _fading) _out.Stream = null;
                    _fading.Dispose();
                    _fading = null;
                }
                if (_out != null) _out.Volume = Volume();
                if (_inGameplay && !_active && Config.PlayMyMusic && now >= _nextRetry)
                {
                    // switched on in Options mid-game, or songs added to the folder
                    _nextRetry = now + 2f;
                    MusicLibrary.Scan(false);
                    if (MusicLibrary.Count > 0) StartGameplay(_mode);
                }
                if (!_active || _stream == null) return;
                int dir = SongButtons();
                if (dir > 0) { Log.Info("Next song"); Out.Paused = false; NextSong(); return; }
                if (dir < 0) { Log.Info("Previous song"); Out.Paused = false; PreviousSong(); return; }
                if (now >= _nextEnforce) { _nextEnforce = now + 0.5f; if (!Config.PlayMyMusic) { StopGameplay("turned off in Options"); return; } MuteGameMusic(true); }
                if (_stream.Failed && _stream.Available < 2)
                {
                    Log.Warn("Could not play " + (_song != null ? _song.Path : "?") + ": " + _stream.Error);
                    MusicLibrary.Skip(_song);
                    int i = _history.IndexOf(_song);
                    if (i >= 0) { _history.RemoveAt(i); if (_pos >= i) _pos--; }
                    NextSong();
                }
                else if (_stream.Drained) NextSong();
            }
            catch (Exception e) { Log.Exception("music", e); }
        }
    }
}
