// Decksplash Revived 1.9.24 - SMAA anti-aliasing and render scale (both keep the game's own picture: its deferred
// rendering, HDR, lighting, fog and post-processing are untouched; MSAA, which needed forward rendering, is gone)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace DeckSplashRevival
{
    // ---------------- SMAA ----------------
    // The game ships only FXAA and TAA, and a Unity 5.5 player can't compile shaders, so SMAA runs in a small native plugin
    // (Decksplash_Data/Plugins/dsr_smaa.dll, source/smaa): the SMAA reference (Jimenez et al., MIT licence) on Direct3D
    // 11. The mod's image effect (CameraFinish, after the game's post-processing) copies the finished picture into a
    // texture of its own, hands it and an output texture to the plugin, and Unity runs the plugin on its render thread in
    // order with its own drawing (GL.IssuePluginEvent). SMAA only smooths edges: the picture's colours stay the game's.
    public static class Smaa
    {
        const string Lib = "dsr_smaa";
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_version();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_event_base();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr dsr_smaa_event_func();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern void dsr_smaa_set(int slot, IntPtr input, IntPtr output, int quality);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_quality_state(int quality);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_runs();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_copies();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_smaa_status(StringBuilder buf, int cap);

        public const int Slots = 8;
        public static readonly string[] Names = { "Off", "Low", "Medium", "High", "Ultra" };

        static int _available = -1;          // -1 not looked yet, 0 no, 1 yes
        static string _why = "";
        static IntPtr _event;
        static int _eventBase;
        static string _lastStatus;
        static float _next;

        /// <summary>Self-test: SMAA's level to use in place of the setting (-1 = the setting).</summary>
        public static int TestLevel = -1;

        /// <summary>The level asked for: 0 off, 1 Low .. 4 Ultra.</summary>
        public static int Level { get { return Mathf.Clamp(TestLevel >= 0 ? TestLevel : Config.Smaa, 0, 4); } }
        /// <summary>SMAA is asked for and can run (the plugin is there and on Direct3D 11).</summary>
        public static bool On { get { return Level > 0 && Available; } }
        public static string Unavailable { get { return Available ? "" : _why; } }

        public static bool Available
        {
            get
            {
                if (_available < 0)
                {
                    _available = 0;
                    try
                    {
                        if (!SystemInfo.graphicsDeviceVersion.StartsWith("Direct3D 11", StringComparison.OrdinalIgnoreCase))
                            _why = "SMAA needs Direct3D 11 (the game runs on " + SystemInfo.graphicsDeviceVersion + ")";
                        else
                        {
                            int v = dsr_smaa_version();
                            _event = dsr_smaa_event_func();
                            _eventBase = dsr_smaa_event_base();
                            if (_event == IntPtr.Zero) _why = "dsr_smaa.dll gave no render event";
                            else { _available = 1; Log.Info("SMAA: dsr_smaa.dll version " + v + " ready (" + SystemInfo.graphicsDeviceVersion + ")"); }
                        }
                    }
                    catch (DllNotFoundException) { _why = "Decksplash_Data/Plugins/dsr_smaa.dll is missing (run the installer again)"; }
                    catch (EntryPointNotFoundException) { _why = "dsr_smaa.dll is an old or wrong version"; }
                    catch (Exception e) { _why = "dsr_smaa.dll couldn't be loaded: " + e.Message; }
                    if (_available == 0) Log.Warn("SMAA unavailable: " + _why);
                }
                return _available == 1;
            }
        }

        /// <summary>The plugin's own words (shaders compiling, running, or what went wrong).</summary>
        public static string Status
        {
            get
            {
                if (!Available) return _why;
                try { var sb = new StringBuilder(1024); dsr_smaa_status(sb, sb.Capacity); return sb.ToString(); }
                catch (Exception e) { return e.Message; }
            }
        }
        public static int Runs { get { try { return Available ? dsr_smaa_runs() : 0; } catch { return 0; } } }
        public static int Copies { get { try { return Available ? dsr_smaa_copies() : 0; } catch { return 0; } } }
        /// <summary>0 not asked for, 1 compiling, 2 compiled, 3 failed, 4 in use.</summary>
        public static int QualityState(int level) { try { return Available && level > 0 ? dsr_smaa_quality_state(level - 1) : 0; } catch { return 0; } }

        /// <summary>Once a second: the plugin's news into the log.</summary>
        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            if (_available != 1) return;
            string s = Status;
            if (s != _lastStatus) { _lastStatus = s; Log.Info("SMAA: " + s); }
        }

        /// <summary>The picture with SMAA, from the camera's own pair of textures (null: SMAA isn't on - use the picture).</summary>
        public static RenderTexture Run(CameraFinish f, RenderTexture src)
        {
            if (!On || src == null) return null;
            if (!f.SmaaTextures(src)) return null;
            Graphics.Blit(src, f.SmaaIn);
            dsr_smaa_set(f.Slot, f.SmaaInPtr, f.SmaaOutPtr, Level - 1);
            GL.IssuePluginEvent(_event, _eventBase + f.Slot);
            return f.SmaaOut;
        }

        public static void Forget(int slot)
        {
            if (_available != 1 || slot < 0) return;
            try { dsr_smaa_set(slot, IntPtr.Zero, IntPtr.Zero, 0); } catch { }
        }
    }

    // ---------------- render scale ----------------
    // 100% - 200%: the world cameras (those with the game's post-processing) draw at that size, then their finished picture
    // is drawn onto the screen at its normal size, before the UI cameras draw on top. Only while the cameras draw: the
    // world cameras get the bigger texture as their target when drawing starts (Canvas.willRenderCanvases, which comes
    // after LateUpdate, and each camera's OnPreCull as a fallback) and lose it at the end of the frame (WaitForEndOfFrame),
    // so the game's code in Update / LateUpdate (mouse rays, screen positions) still sees the screen's size.
    public static class RenderScale
    {
        public const int Min = 100, Max = 200, Step = 10;
        /// <summary>Self-test: the scale to use in place of the setting (0 = the setting).</summary>
        public static int TestPercent;

        static readonly List<Camera> _cams = new List<Camera>();
        static readonly List<Camera> _targeted = new List<Camera>();
        static RenderTexture _rt, _rtHdr;
        static Material _copy;
        static bool _hooked;
        static float _next;
        static bool _needed;
        static int _logged = -1;
        public static int Presented, Fallbacks;   // self-test: pictures drawn onto the screen / drawn the simple way
        public static string LastSize;            // self-test

        public static int Percent { get { return Clamp(TestPercent > 0 ? TestPercent : Config.RenderScale); } }
        public static int Clamp(int p) { return Mathf.Clamp(Mathf.RoundToInt(p / (float)Step) * Step, Min, Max); }
        public static bool Scaled { get { return Percent != 100; } }

        public static void Tick()
        {
            if (!_hooked)
            {
                _hooked = true;
                Canvas.willRenderCanvases += BeforeDrawing;
                Camera.onPreCull += OnPreCull;
                GameObject go = new GameObject("DSR_RenderScale");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.AddComponent<RenderScaleClock>();
            }
            bool need = Needed;
            if (Time.unscaledTime < _next && need == _needed) return;
            _next = Time.unscaledTime + 1f;
            _needed = need;
            Refresh();
            if (_logged != Percent)
            {
                _logged = Percent;
                Log.Info("Render scale: " + Percent + "%" + (Scaled ? " (" + Size(Screen.width) + "x" + Size(Screen.height) + " for a " + Screen.width + "x" + Screen.height + " screen)" : ""));
            }
            if (!Scaled) DropTextures();
        }

        /// <summary>The mod's last image effect is needed (SMAA or render scale on); off, the cameras draw exactly as made.</summary>
        public static bool Needed { get { return Smaa.On || Scaled || PostFx.FxaaOnTaa > 0; } }

        /// <summary>The world cameras (the game's post-processing on them), each with the mod's last image effect, switched
        /// on only while it's needed.</summary>
        public static void Refresh()
        {
            _cams.Clear();
            try
            {
                foreach (var beh in UnityEngine.Object.FindObjectsOfType<UnityEngine.PostProcessing.PostProcessingBehaviour>())
                {
                    Camera cam = beh != null ? beh.GetComponent<Camera>() : null;
                    if (cam == null) continue;
                    _cams.Add(cam);
                    CameraFinish f = cam.GetComponent<CameraFinish>();
                    if (f == null && _needed) f = cam.gameObject.AddComponent<CameraFinish>();
                    if (f != null && f.enabled != _needed) f.enabled = _needed;
                }
            }
            catch (Exception e) { Log.Exception("render scale cameras", e); }
        }

        public static int Size(int screen) { return Mathf.Max(1, Mathf.RoundToInt(screen * Percent / 100f)); }

        static RenderTexture Target(bool hdr)
        {
            int w = Size(Screen.width), h = Size(Screen.height);
            RenderTexture rt = hdr ? _rtHdr : _rt;
            if (rt != null && (rt.width != w || rt.height != h || !rt.IsCreated()))
            {
                rt.Release(); UnityEngine.Object.Destroy(rt); rt = null;
            }
            if (rt == null)
            {
                rt = new RenderTexture(w, h, 24, hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default, RenderTextureReadWrite.Default);
                rt.name = "DSR render scale " + Percent + "%" + (hdr ? " HDR" : "");
                rt.hideFlags = HideFlags.DontSave;
                rt.Create();
                if (hdr) _rtHdr = rt; else _rt = rt;
                LastSize = w + "x" + h;
            }
            return rt;
        }

        static void DropTextures()
        {
            if (_targeted.Count > 0) return;
            DropPartTextures();
            if (_rt != null) { _rt.Release(); UnityEngine.Object.Destroy(_rt); _rt = null; }
            if (_rtHdr != null) { _rtHdr.Release(); UnityEngine.Object.Destroy(_rtHdr); _rtHdr = null; }
        }

        static void BeforeDrawing()
        {
            if (!Scaled) return;
            for (int i = 0; i < _cams.Count; i++) Take(_cams[i]);
        }

        static void OnPreCull(Camera cam)
        {
            if (!Scaled || cam == null || cam.targetTexture != null || !_cams.Contains(cam)) return;
            Take(cam);
        }

        // ---- 1.9.26: split-screen parts. Their pictures were drawn onto the screen from inside each part's own drawing
        // (as a full screen's is), and came out black: a part of the screen drawn into from a camera that draws on a
        // texture lands in the wrong place. Each part's finished picture is kept instead, and a camera of the mod's own
        // that draws on the screen (after split-screen's black backdrop, before the HUDs) puts them all in their parts.
        sealed class Kept { public RenderTexture Tex; public Rect Rect; public int Frame; }
        static readonly Dictionary<Camera, Kept> _kept = new Dictionary<Camera, Kept>();
        static Camera _presenter;
        /// <summary>Self-test: split-screen parts put on the screen by the mod's camera.</summary>
        public static int PartsShown;

        public static bool IsPart(Camera cam) { return cam != null && _parts.ContainsKey(cam); }

        /// <summary>A part's finished picture (its own drawing, CameraFinish), for the mod's camera to put on the screen.</summary>
        public static void Keep(Camera cam, RenderTexture picture)
        {
            Kept k;
            if (!_kept.TryGetValue(cam, out k)) _kept[cam] = k = new Kept();
            if (k.Tex == null || k.Tex.width != picture.width || k.Tex.height != picture.height || k.Tex.format != picture.format || !k.Tex.IsCreated())
            {
                if (k.Tex != null) { k.Tex.Release(); UnityEngine.Object.Destroy(k.Tex); }
                k.Tex = new RenderTexture(picture.width, picture.height, 0, picture.format, RenderTextureReadWrite.Default);
                k.Tex.name = "DSR render scale part picture";
                k.Tex.hideFlags = HideFlags.DontSave;
                k.Tex.filterMode = FilterMode.Bilinear;
                k.Tex.Create();
            }
            Graphics.Blit(picture, k.Tex);
            PartsDrawn++;
            k.Rect = _parts[cam];
            k.Frame = Time.frameCount;
            Presenter();
        }

        static void Presenter()
        {
            if (_presenter != null) { if (!_presenter.enabled) _presenter.enabled = true; return; }
            GameObject go = new GameObject("DSR_RenderScaleParts");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            _presenter = go.AddComponent<Camera>();
            _presenter.clearFlags = CameraClearFlags.Nothing;
            _presenter.cullingMask = 0;
            _presenter.depth = -49f;          // after split-screen's black backdrop (-50), before the HUD cameras
            _presenter.useOcclusionCulling = false;
            _presenter.hdr = false;
            go.AddComponent<RenderScaleParts>();
        }

        /// <summary>The mod's camera (on the screen): every part's picture into its part, shrunk to fit.</summary>
        public static void DrawParts()
        {
            int f = Time.frameCount;
            bool any = false;
            foreach (var kv in _kept)
            {
                Kept k = kv.Value;
                if (kv.Key == null || k.Tex == null || !k.Tex.IsCreated() || k.Frame < f - 1) continue;
                Rect r = k.Rect;
                GL.Viewport(new Rect(r.xMin * Screen.width, r.yMin * Screen.height, r.width * Screen.width, r.height * Screen.height));
                DrawQuad(k.Tex);
                PartsShown++;
                any = true;
            }
            if (!any && _presenter != null && _kept.Count > 0 && _kept.Values.All(k => k.Frame < f - 30)) { DropKept(); _presenter.enabled = false; }
        }

        static void DropKept()
        {
            foreach (Kept k in _kept.Values) if (k.Tex != null) { k.Tex.Release(); UnityEngine.Object.Destroy(k.Tex); }
            _kept.Clear();
        }

        static Material Copy()
        {
            if (_copy == null)
            {
                Shader s = Shader.Find("Hidden/BlitCopy");
                if (s != null) { _copy = new Material(s); _copy.hideFlags = HideFlags.HideAndDontSave; }
            }
            return _copy;
        }

        /// <summary>The texture over the whole viewport.</summary>
        static void DrawQuad(Texture picture)
        {
            Material m = Copy();
            if (m == null) return;
            GL.PushMatrix();
            GL.LoadOrtho();
            m.mainTexture = picture;
            m.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.End();
            GL.PopMatrix();
            m.mainTexture = null;
        }

        static void Take(Camera cam)
        {
            try
            {
                if (cam == null || !cam.isActiveAndEnabled || cam.targetTexture != null) return;   // drawing elsewhere already
                CameraFinish f = cam.GetComponent<CameraFinish>();
                if (f == null) return;                                  // nothing would put its picture on the screen
                if (!f.enabled) f.enabled = true;
                Rect r = cam.rect;
                if (IsFull(r)) cam.targetTexture = Target(cam.hdr);
                else
                {
                    // 1.9.26: a part of the screen (split-screen) draws on its own whole texture, its part's size times the
                    // scale, and goes back to its part when its picture is put on the screen. Drawing into a part of the
                    // big texture came out black.
                    r = Clamped(r);
                    cam.targetTexture = PartTarget(Size(Mathf.RoundToInt(r.width * Screen.width)), Size(Mathf.RoundToInt(r.height * Screen.height)), cam.hdr);
                    _parts[cam] = r;
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                }
                _targeted.Add(cam);
            }
            catch (Exception e) { Log.Exception("render scale target", e); }
        }

        static bool IsFull(Rect r) { return r.xMin <= 0.001f && r.yMin <= 0.001f && r.xMax >= 0.999f && r.yMax >= 0.999f; }
        static Rect Clamped(Rect r) { return Rect.MinMaxRect(Mathf.Clamp01(r.xMin), Mathf.Clamp01(r.yMin), Mathf.Clamp01(r.xMax), Mathf.Clamp01(r.yMax)); }

        // split-screen: the part each camera really has (while it draws on a texture of its own), and those textures
        static readonly Dictionary<Camera, Rect> _parts = new Dictionary<Camera, Rect>();
        static readonly Dictionary<string, RenderTexture> _partTargets = new Dictionary<string, RenderTexture>();
        /// <summary>Self-test: split-screen parts drawn through their own texture.</summary>
        public static int PartsDrawn;

        static RenderTexture PartTarget(int w, int h, bool hdr)
        {
            string key = w + "x" + h + (hdr ? "h" : "");
            RenderTexture rt;
            if (_partTargets.TryGetValue(key, out rt) && rt != null && rt.IsCreated()) return rt;
            if (_partTargets.Count > 6) DropPartTextures();
            rt = new RenderTexture(w, h, 24, hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default, RenderTextureReadWrite.Default);
            rt.name = "DSR render scale part " + key;
            rt.hideFlags = HideFlags.DontSave;
            rt.Create();
            _partTargets[key] = rt;
            return rt;
        }

        static void DropPartTextures()
        {
            foreach (RenderTexture rt in _partTargets.Values) if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            _partTargets.Clear();
        }

        /// <summary>The end of the frame: the world cameras draw to the screen again (for the game's code).</summary>
        public static void EndOfFrame()
        {
            for (int i = 0; i < _targeted.Count; i++)
            {
                Camera cam = _targeted[i];
                try
                {
                    if (cam != null && Owns(cam)) cam.targetTexture = null;
                    Rect part;
                    if (cam != null && _parts.TryGetValue(cam, out part)) cam.rect = part;
                }
                catch (Exception e) { Log.Exception("render scale end of frame", e); }
            }
            _targeted.Clear();
            _parts.Clear();
        }

        /// <summary>The camera draws into a render scale texture this frame.</summary>
        public static bool Owns(Camera cam)
        {
            if (cam == null || cam.targetTexture == null) return false;
            RenderTexture t = cam.targetTexture;
            if (t == _rt || t == _rtHdr) return true;
            foreach (RenderTexture p in _partTargets.Values) if (t == p) return true;
            return false;
        }

        /// <summary>The finished picture onto the screen, into the camera's part of it (split screen: its part), shrunk to
        /// fit. Drawn with an explicit viewport: Graphics.Blit to the screen from here kept the bigger texture's viewport and
        /// showed only a corner of the picture at its own size (test 8, 1.9.24).</summary>
        public static void Present(Camera cam, RenderTexture picture)
        {
            Rect r = Clamped(cam.rect);
            picture.filterMode = FilterMode.Bilinear;
            RenderTexture.active = null;
            GL.Viewport(new Rect(r.xMin * Screen.width, r.yMin * Screen.height, r.width * Screen.width, r.height * Screen.height));
            if (Copy() == null)
            {
                Graphics.Blit(picture, (RenderTexture)null);     // no copy shader (never seen): the simple way
                Fallbacks++;
            }
            else DrawQuad(picture);
            Presented++;
        }

        /// <summary>For the self-test: the world cameras and whether they have the mod's last image effect.</summary>
        public static string Describe()
        {
            return string.Join(", ", _cams.Where(c => c != null).Select(c => c.name + (c.GetComponent<CameraFinish>() != null ? "" : " (no finish)")).ToArray());
        }
    }

    // ---------------- FXAA on top of TAA ----------------
    // 1.9.24: the game's post-processing runs TAA or FXAA, never both. With both chosen it runs TAA, and the mod runs the
    // game's own FXAA shader (Hidden/Post FX/FXAA, the chosen level's settings) on its finished picture, as the game does
    // when FXAA is on its own.
    public static class FxaaOnTaa
    {
        static Material _mat;
        static int _preset = -1;
        public static int Runs;                  // self-test

        static Material Material(int level)
        {
            if (_mat == null)
            {
                Shader s = Shader.Find("Hidden/Post FX/FXAA");
                if (s == null) return null;
                _mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            }
            int preset = Mathf.Clamp(level - 1, 0, 4);
            if (preset != _preset)
            {
                _preset = preset;
                var q = UnityEngine.PostProcessing.AntialiasingModel.FxaaQualitySettings.presets[preset];
                var c = UnityEngine.PostProcessing.AntialiasingModel.FxaaConsoleSettings.presets[preset];
                _mat.SetVector("_QualitySettings", new Vector3(q.subpixelAliasingRemovalAmount, q.edgeDetectionThreshold, q.minimumRequiredLuminance));
                _mat.SetVector("_ConsoleSettings", new Vector4(c.subpixelSpreadAmount, c.edgeSharpnessAmount, c.edgeDetectionThreshold, c.minimumRequiredLuminance));
            }
            return _mat;
        }

        /// <summary>The picture with FXAA on top (null: not wanted - use the picture).</summary>
        public static RenderTexture Run(CameraFinish f, RenderTexture src)
        {
            int level = PostFx.FxaaOnTaa;
            if (level <= 0 || src == null) return null;
            Material m = Material(level);
            if (m == null) return null;
            RenderTexture to = f.FxaaTexture(src);
            CameraFinish.Draw(m, 0, src, to);
            Runs++;
            return to;
        }
    }

    /// <summary>The mod's camera that puts the split-screen parts' pictures on the screen.</summary>
    public class RenderScaleParts : MonoBehaviour
    {
        void OnPostRender()
        {
            try { RenderScale.DrawParts(); }
            catch (Exception e) { Log.Exception("render scale parts", e); }
        }
    }

    /// <summary>Hands the end of each frame to RenderScale.</summary>
    public class RenderScaleClock : MonoBehaviour
    {
        void OnEnable() { StartCoroutine(Loop()); }
        IEnumerator Loop()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                RenderScale.EndOfFrame();
            }
        }
    }

    /// <summary>The mod's last image effect on a world camera (added after the game's post-processing, so it gets the
    /// finished picture): SMAA if on, then the picture to its target - or, with render scale, onto the screen at its
    /// normal size.</summary>
    public class CameraFinish : MonoBehaviour
    {
        static int _nextSlot;
        Camera _cam;
        public int Slot = -1;
        public RenderTexture SmaaIn, SmaaOut, FxaaOut;
        public IntPtr SmaaInPtr, SmaaOutPtr;
        public static int Frames;           // self-test: pictures that went through
        public static string LastProblem;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            Slot = _nextSlot++ % Smaa.Slots;
        }

        void OnDestroy()
        {
            Smaa.Forget(Slot);
            DropSmaa();
            if (FxaaOut != null) { FxaaOut.Release(); Destroy(FxaaOut); FxaaOut = null; }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            RenderTexture picture = src;
            try
            {
                RenderTexture x = FxaaOnTaa.Run(this, picture);
                if (x != null) picture = x;
                else if (FxaaOut != null && PostFx.FxaaOnTaa <= 0) { FxaaOut.Release(); Destroy(FxaaOut); FxaaOut = null; }
            }
            catch (Exception e) { LastProblem = "FXAA on TAA: " + e.Message; picture = src; }
            try
            {
                RenderTexture s = Smaa.Run(this, picture);
                if (s != null) picture = s;
                else if (SmaaIn != null && !Smaa.On) DropSmaa();
            }
            catch (Exception e) { LastProblem = "SMAA: " + e.Message; }
            try
            {
                Frames++;
                if (RenderScale.Owns(_cam))
                {
                    if (RenderScale.IsPart(_cam)) RenderScale.Keep(_cam, picture);     // split-screen: the mod's camera shows it
                    else RenderScale.Present(_cam, picture);
                    return;
                }
            }
            catch (Exception e) { LastProblem = "render scale: " + e.Message; }
            Graphics.Blit(picture, dst);
        }

        /// <summary>The pair of textures SMAA reads and writes, the picture's size (made again when it changes).</summary>
        public bool SmaaTextures(RenderTexture src)
        {
            bool srgb = QualitySettings.activeColorSpace == ColorSpace.Linear;
            if (SmaaIn != null && (SmaaIn.width != src.width || SmaaIn.height != src.height || !SmaaIn.IsCreated() || !SmaaOut.IsCreated()))
            {
                Smaa.Forget(Slot);
                DropSmaa();
            }
            if (SmaaIn == null)
            {
                SmaaIn = Make(src.width, src.height, srgb, "in");
                SmaaOut = Make(src.width, src.height, srgb, "out");
                SmaaInPtr = SmaaIn.GetNativeTexturePtr();     // once per texture: this waits for the render thread
                SmaaOutPtr = SmaaOut.GetNativeTexturePtr();
            }
            return SmaaInPtr != IntPtr.Zero && SmaaOutPtr != IntPtr.Zero;
        }

        /// <summary>The texture the FXAA on top of TAA goes into, the picture's size.</summary>
        public RenderTexture FxaaTexture(RenderTexture src)
        {
            if (FxaaOut != null && (FxaaOut.width != src.width || FxaaOut.height != src.height || !FxaaOut.IsCreated())) { FxaaOut.Release(); Destroy(FxaaOut); FxaaOut = null; }
            if (FxaaOut == null) FxaaOut = Make(src.width, src.height, QualitySettings.activeColorSpace == ColorSpace.Linear, "FXAA");
            return FxaaOut;
        }

        /// <summary>from through material's pass into to, drawn the way the game's TAA draws (target, pass, a quad):
        /// Graphics.Blit with a material drew nothing at all in some places while the mod had MSAA (1.9.24).</summary>
        public static void Draw(Material m, int pass, Texture from, RenderTexture to)
        {
            m.mainTexture = from;
            Graphics.SetRenderTarget(to);
            GL.PushMatrix();
            GL.LoadOrtho();
            m.SetPass(pass);
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.End();
            GL.PopMatrix();
            m.mainTexture = null;
        }

        static RenderTexture Make(int w, int h, bool srgb, string what)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            rt.name = "DSR SMAA " + what;
            rt.hideFlags = HideFlags.DontSave;
            rt.filterMode = FilterMode.Bilinear;
            rt.Create();
            return rt;
        }

        void DropSmaa()
        {
            if (SmaaIn != null) { SmaaIn.Release(); Destroy(SmaaIn); SmaaIn = null; }
            if (SmaaOut != null) { SmaaOut.Release(); Destroy(SmaaOut); SmaaOut = null; }
            SmaaInPtr = SmaaOutPtr = IntPtr.Zero;
        }
    }
}
