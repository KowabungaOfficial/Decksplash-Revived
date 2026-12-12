// Decksplash Revived 1.1 - DualSense support, camera effect toggles, profile pictures, local loot boxes
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using Newtonsoft.Json;
using Networking;
using Playfab.Data;
using PlayFab.ClientModels;

namespace DeckSplashRevival
{
    // ---------------- controllers ----------------
    // DualSense reports the same DirectInput layout as a DualShock 4, only under a different name / product id.
    public class DualSenseWinProfile : InControl.PlayStation4WinProfile
    {
        public DualSenseWinProfile()
        {
            Name = "DualSense Controller";
            Meta = "DualSense / DualSense Edge on Windows (Decksplash Revived)";
            JoystickNames = new[]
            {
                "DualSense Wireless Controller", "DualSense Edge Wireless Controller",
                "Sony Interactive Entertainment DualSense Wireless Controller",
                "Sony Interactive Entertainment DualSense Edge Wireless Controller"
            };
            JoystickRegex = new[] { "dualsense" };
        }
    }

    public class DualSenseWindowsNativeProfile : InControl.NativeProfile.PlayStation4WindowsNativeProfile
    {
        public DualSenseWindowsNativeProfile()
        {
            Name = "DualSense Controller";
            Meta = "DualSense / DualSense Edge on Windows (Decksplash Revived)";
            Matchers = new[]
            {
                new InControl.NativeInputDeviceMatcher { VendorID = 1356, ProductID = 3302 },
                new InControl.NativeInputDeviceMatcher { VendorID = 1356, ProductID = 3570 }
            };
        }
    }

    public static class Controllers
    {
        static bool _done;

        public static void Register()
        {
            if (_done) return;
            _done = true;
            try
            {
                Add(ref InControl.UnityInputDeviceProfileList.Profiles, typeof(DualSenseWinProfile).AssemblyQualifiedName);
                Add(ref InControl.NativeInputDeviceProfileList.Profiles, typeof(DualSenseWindowsNativeProfile).AssemblyQualifiedName);
                Log.Info("Controller support: DualSense and DualSense Edge added (DualShock 4 and Xbox controllers were already supported)");
            }
            catch (Exception e) { Log.Exception("Controllers.Register", e); }
        }

        // 1.9.19: the game's menu buttons were set up for Xbox 360 pads only. Its Start (which pauses a match and Free
        // Skate, and closes the pause menu) was the 360's Start; Xbox One / Series pads call that button Menu,
        // PlayStation pads (DualShock 4, DualSense) Options - so pressing it did nothing. Back had the 360's Back and
        // PlayStation's Share, but not the Xbox One's View. Now each also takes the other pads' button in the same place.
        public static readonly InControl.InputControlType[] StartButtons =
            { InControl.InputControlType.Menu, InControl.InputControlType.Options, InControl.InputControlType.Pause, InControl.InputControlType.Command };
        public static readonly InControl.InputControlType[] BackButtons = { InControl.InputControlType.View, InControl.InputControlType.Select };

        /// <summary>MainMenuInputBindings' constructor (postfix): every pad's start and back buttons.</summary>
        public static void AddMenuButtons(object bindingsObj)
        {
            try
            {
                MainMenuInputBindings b = bindingsObj as MainMenuInputBindings;
                if (b == null || b.MenuInput == null) return;
                foreach (InControl.InputControlType t in StartButtons) b.MenuInput.Start.AddDefaultBinding(t);
                foreach (InControl.InputControlType t in BackButtons) b.MenuInput.Back.AddDefaultBinding(t);
                if (!_menuLogged) { _menuLogged = true; Log.Info("Controllers: Start also on Menu / Options / Pause, Back also on View / Select (Xbox One, Series and PlayStation pads)"); }
            }
            catch (Exception e) { Log.Exception("controller menu buttons", e); }
        }

        static bool _menuLogged;

        static void Add(ref string[] list, string typeName)
        {
            if (list == null || Array.IndexOf(list, typeName) >= 0) return;
            List<string> l = new List<string>(list);
            l.Insert(0, typeName);
            list = l.ToArray();
        }
    }

    // ---------------- post-processing effects ----------------
    // What the game draws on top of its picture (checked in 1.9.13 against every camera, profile and scene in the game):
    //   the match and main menu cameras use Unity's post-processing stack with one of two profiles ("Default",
    //   "Level_Observatory"): Anti-Aliasing (FXAA or TAA), Ambient Occlusion, Bloom, Color Grading and Vignette are on in
    //   both; Depth of Field, Motion Blur, Chromatic Aberration, Grain, Eye Adaptation and Screen Space Reflections are off,
    //   and the User LUT is on with no LUT (it changes nothing). The match screen also has painted vignette edges (HUD
    //   images), and the board outline (Options > General) is the game's own outline effect.
    //   Nothing else is used: the Standard Assets depth of field cameras sit under menu anchors that are never switched on,
    //   the fisheye and fog are on a camera prefab no code loads, and the many other effect scripts are never attached.
    // The game applied its own three (Anti-Aliasing, Ambient Occlusion, Bloom) only when one was changed on the Video tab,
    // and only to the camera it found first; here every profile in use gets all of them, whenever it shows up.
    public static class PostFx
    {
        /// <summary>The model settings for one profile (pure, so it can be tested). Anti-aliasing uses the game's own
        /// numbering: 0 off, 1-5 FXAA (very low ... very high), 6 TAA.</summary>
        public struct Wanted
        {
            public bool AntiAliasing, Taa, AmbientOcclusion, Bloom, ColorGrading, Vignette;
            public int FxaaPreset;
            public float Sharpen;
        }

        public static Wanted Want(int antiAliasing, bool ambientOcclusion, bool bloom, bool colorGrading, bool vignette, bool[] original)
        {
            return Want(antiAliasing, ambientOcclusion, bloom, colorGrading, vignette, original, 0.3f);
        }

        public static Wanted Want(int antiAliasing, bool ambientOcclusion, bool bloom, bool colorGrading, bool vignette, bool[] original, float sharpen)
        {
            Wanted w = new Wanted();
            w.AntiAliasing = antiAliasing > 0;
            w.Taa = antiAliasing >= 6;
            w.FxaaPreset = Mathf.Clamp(antiAliasing - 1, 0, 4);
            w.Sharpen = Mathf.Clamp(sharpen, 0f, 3f);
            w.AmbientOcclusion = ambientOcclusion;
            w.Bloom = bloom;
            // the mod's own two only switch off what the profile has on
            w.ColorGrading = colorGrading && (original == null || original[0]);
            w.Vignette = vignette && (original == null || original[1]);
            return w;
        }

        static readonly Dictionary<int, bool[]> _original = new Dictionary<int, bool[]>();   // per profile: color grading, vignette as made
        static readonly Dictionary<int, bool> _images = new Dictionary<int, bool>();          // HUD vignette pictures: shown as made
        static bool _haveVideo;
        static int _aa = 6;
        /// <summary>The self-test sets these to try each kind of anti-aliasing (-1 = use the settings).</summary>
        public static int TestAntiAliasing = -1;
        public static float TestSharpen = -1f;
        public static bool TestPlain;   // self-test: no other effects (ambient occlusion, bloom, colour grading, vignette)
        public static int TestAo = -1;  // self-test: ambient occlusion off (0) or on (1) whatever the settings say (-1 = the settings)
        static bool _ao = true, _bloom = true;
        static float _next, _nextImages;

        /// <summary>After the game applied its video settings (its loader has the new values).</summary>
        public static void Apply(object videoSettingsLoader)
        {
            try
            {
                var loader = videoSettingsLoader as Data.Settings.Video.VideoSettingsLoader;
                if (loader != null) UseSettings(loader.CachedSettings);
            }
            catch (Exception e) { Log.Exception("PostFx.Apply", e); }
            ApplyAll();
        }

        public static void UseSettings(Data.Settings.Video.VideoSettings vs)
        {
            if (vs == null) return;
            _aa = vs.AntiAliasing; _ao = vs.AmbientOcclusion; _bloom = vs.Bloom;
            _haveVideo = true;
        }

        static void LoadSaved()
        {
            if (_haveVideo) return;
            try
            {
                var vs = Data.Settings.Video.VideoSettingsLoader.GetSavedSettings();
                if (Config.TaaDefaultDue && !TestDriver.Active)
                {
                    Config.TaaDefaultDue = false;
                    if (vs.AntiAliasing == GameDefaultAntiAliasing)
                    {
                        vs.AntiAliasing = Taa;
                        PlayerPrefs.SetString("Skateboard.Preferences.VideoSettings", Newtonsoft.Json.JsonConvert.SerializeObject(vs));
                        PlayerPrefs.Save();
                        Log.Info("Anti-aliasing: TAA (1.9.14: the game's default again; it had FXAA Low saved)");
                    }
                }
                UseSettings(vs);
            }
            catch (Exception e) { Log.Exception("saved video settings", e); }
            _haveVideo = true;
        }

        /// <summary>The game's Anti Aliasing numbers: 0 off, 1-5 FXAA, 6 TAA. Its saved default was 2 (FXAA Low), but its
        /// cameras showed TAA (the profiles' own setting) until something on the Video tab was changed.</summary>
        public const int Taa = 6, GameDefaultAntiAliasing = 2;

        /// <summary>VideoSettings.MakeDefault (new settings, DEFAULTS on the Video tab): TAA, as the game looked.</summary>
        public static void VideoDefaults(object videoSettings)
        {
            var vs = videoSettings as Data.Settings.Video.VideoSettings;
            if (vs != null && vs.AntiAliasing != Taa) vs.AntiAliasing = Taa;
        }

        public static void ApplyAll()
        {
            LoadSaved();
            try
            {
                foreach (var beh in UnityEngine.Object.FindObjectsOfType<UnityEngine.PostProcessing.PostProcessingBehaviour>()) ApplyBehaviour(beh);
            }
            catch (Exception e) { Log.Exception("PostFx.ApplyAll", e); }
            ApplyImages();
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            ApplyAll();
        }

        static void ApplyBehaviour(UnityEngine.PostProcessing.PostProcessingBehaviour beh)
        {
            if (beh == null || beh.Profile == null) return;
            UnityEngine.PostProcessing.PostProcessingProfile p = beh.Profile.UnityProfile();
            if (p == null) return;
            bool[] o;
            if (!_original.TryGetValue(p.GetInstanceID(), out o))
            {
                o = new[] { p.colorGrading.enabled, p.vignette.enabled };
                _original[p.GetInstanceID()] = o;
                Log.Info("Post-processing profile '" + p.name + "': anti-aliasing " + On(p.antialiasing.enabled) + ", ambient occlusion " + On(p.ambientOcclusion.enabled)
                    + ", bloom " + On(p.bloom.enabled) + ", color grading " + On(o[0]) + ", vignette " + On(o[1]) + " (as made); settings applied");
            }
            bool plain = TestPlain;
            Wanted w = Want(TestAntiAliasing >= 0 ? TestAntiAliasing : _aa, TestAo >= 0 ? TestAo == 1 : _ao && !plain, _bloom && !plain, Config.ColorGrading && !plain, Config.Vignette && !plain, o,
                            TestSharpen >= 0f ? TestSharpen : Config.TaaSharpness);
            if (p.antialiasing.enabled != w.AntiAliasing) p.antialiasing.enabled = w.AntiAliasing;
            if (w.AntiAliasing)
            {
                var s = p.antialiasing.settings;
                var method = w.Taa ? UnityEngine.PostProcessing.AntialiasingModel.Method.Taa : UnityEngine.PostProcessing.AntialiasingModel.Method.Fxaa;
                var preset = (UnityEngine.PostProcessing.AntialiasingModel.FxaaPreset)w.FxaaPreset;
                if (s.method != method || (!w.Taa && s.fxaaSettings.preset != preset) || (w.Taa && Mathf.Abs(s.taaSettings.sharpen - w.Sharpen) > 0.001f))
                {
                    s.method = method;
                    if (!w.Taa) s.fxaaSettings.preset = preset;
                    else s.taaSettings.sharpen = w.Sharpen;
                    p.antialiasing.settings = s;
                }
            }
            if (p.ambientOcclusion.enabled != w.AmbientOcclusion) p.ambientOcclusion.enabled = w.AmbientOcclusion;
            if (p.bloom.enabled != w.Bloom) p.bloom.enabled = w.Bloom;
            if (p.colorGrading.enabled != w.ColorGrading) p.colorGrading.enabled = w.ColorGrading;
            if (p.vignette.enabled != w.Vignette) p.vignette.enabled = w.Vignette;
        }

        static string On(bool b) { return b ? "on" : "off"; }

        /// <summary>The match screen's painted vignette edges.</summary>
        static void ApplyImages()
        {
            if (Config.Vignette && _images.Count == 0) return;   // nothing switched off: nothing to do
            if (Time.unscaledTime < _nextImages) return;
            _nextImages = Time.unscaledTime + 2f;
            try
            {
                foreach (Image img in UnityEngine.Object.FindObjectsOfType<Image>())
                {
                    string n = img.gameObject.name;
                    if (!n.StartsWith("HUD_vignette") && n != "Vignette") continue;
                    bool orig;
                    if (!_images.TryGetValue(img.GetInstanceID(), out orig)) { orig = img.enabled; _images[img.GetInstanceID()] = orig; }
                    img.enabled = orig && Config.Vignette;
                }
            }
            catch (Exception e) { Log.Exception("vignette images", e); }
        }

        /// <summary>A setting changed: apply it now (the HUD pictures too).</summary>
        public static void Changed() { _nextImages = 0f; ApplyAll(); }

        /// <summary>TAA's sharpen on the first profile in use (for the self-test).</summary>
        public static float ProbeSharpen()
        {
            foreach (var beh in UnityEngine.Object.FindObjectsOfType<UnityEngine.PostProcessing.PostProcessingBehaviour>())
            {
                if (beh == null || beh.Profile == null || !beh.isActiveAndEnabled) continue;
                var p = beh.Profile.UnityProfile();
                if (p != null) return p.antialiasing.settings.taaSettings.sharpen;
            }
            return -1f;
        }

        /// <summary>What the first profile in use shows (for the self-test).</summary>
        public static bool Probe(out bool antiAliasing, out bool taa, out bool ambientOcclusion, out bool bloom, out bool colorGrading, out bool vignette)
        {
            antiAliasing = taa = ambientOcclusion = bloom = colorGrading = vignette = false;
            foreach (var beh in UnityEngine.Object.FindObjectsOfType<UnityEngine.PostProcessing.PostProcessingBehaviour>())
            {
                if (beh == null || beh.Profile == null || !beh.isActiveAndEnabled) continue;
                var p = beh.Profile.UnityProfile();
                if (p == null) continue;
                antiAliasing = p.antialiasing.enabled; taa = p.antialiasing.settings.method == UnityEngine.PostProcessing.AntialiasingModel.Method.Taa;
                ambientOcclusion = p.ambientOcclusion.enabled; bloom = p.bloom.enabled;
                colorGrading = p.colorGrading.enabled; vignette = p.vignette.enabled;
                return true;
            }
            return false;
        }
    }

    // ---------------- MSAA ----------------
    // Multisample anti-aliasing (1.9.14). Unity 5.5 multisamples only in forward rendering and only without HDR, and the
    // game draws in deferred rendering (and its main menu camera in HDR). So with MSAA on, every camera that draws to the
    // screen switches to forward rendering without HDR, and Unity's per-pixel light limit goes up so the maps' point lights
    // (up to 34 on one map) still light everything as in deferred. MSAA off puts every camera back as the game made it.
    public static class Msaa
    {
        public const int ForwardPixelLights = 40;
        /// <summary>Self-test: forward rendering without MSAA (to see what forward rendering alone changes).</summary>
        public static bool TestForwardOnly;

        struct Made { public RenderingPath Path; public bool Hdr; }
        static readonly Dictionary<Camera, Made> _made = new Dictionary<Camera, Made>();
        static int _pixelLights = -1, _logged = -1;
        static float _next;

        public static int Samples { get { return Config.MsaaSamples(Config.Msaa); } }
        public static bool Forward { get { return Samples > 0 || TestForwardOnly; } }

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Apply();
        }

        public static void Apply()
        {
            try
            {
                int n = Samples;
                bool forward = Forward;
                if (QualitySettings.antiAliasing != n) QualitySettings.antiAliasing = n;
                if (_pixelLights < 0) _pixelLights = QualitySettings.pixelLightCount;
                int lights = forward ? Mathf.Max(_pixelLights, ForwardPixelLights) : _pixelLights;
                if (QualitySettings.pixelLightCount != lights) QualitySettings.pixelLightCount = lights;
                List<Camera> gone = null;
                foreach (var kv in _made) if (kv.Key == null) (gone ?? (gone = new List<Camera>())).Add(kv.Key);
                if (gone != null) foreach (Camera c in gone) _made.Remove(c);
                foreach (Camera cam in Camera.allCameras)
                {
                    if (cam == null || cam.targetTexture != null) continue;     // only cameras drawing to the screen
                    Made m;
                    if (!_made.TryGetValue(cam, out m)) { m = new Made { Path = cam.renderingPath, Hdr = cam.hdr }; _made[cam] = m; }
                    RenderingPath path = forward ? RenderingPath.Forward : m.Path;
                    bool hdr = forward ? false : m.Hdr;
                    if (cam.renderingPath != path) cam.renderingPath = path;
                    if (cam.hdr != hdr) cam.hdr = hdr;
                }
                if (_logged != n * 2 + (forward ? 1 : 0))
                {
                    _logged = n * 2 + (forward ? 1 : 0);
                    Log.Info("MSAA: " + (n > 0 ? n + "x (forward rendering, no HDR, up to " + lights + " per-pixel lights)" : forward ? "off, forward rendering (self-test)" : "off (the game's deferred rendering)")
                             + "; Unity reports " + QualitySettings.antiAliasing + " samples");
                }
            }
            catch (Exception e) { Log.Exception("MSAA", e); }
        }

        /// <summary>How a camera draws now (for the self-test).</summary>
        public static string Describe(Camera cam)
        {
            if (cam == null) return "none";
            return cam.name + ": " + cam.actualRenderingPath + (cam.hdr ? ", HDR" : "") + ", MSAA " + QualitySettings.antiAliasing;
        }
    }

    /// <summary>1.9.20: ambient occlusion with MSAA. In forward rendering the post-processing's ambient occlusion copies
    /// the camera's picture and multiplies the shading into it, before see-through things (paint, particles) are drawn.
    /// With MSAA that picture is multisampled, which Unity 5.5 can't read back: the copy came out white, so everything solid
    /// and the sky showed as white with only the shading on it. With MSAA on, the copy and the multiply are skipped there;
    /// the shading is kept and multiplied into the finished (resolved) picture as the post-processing starts.</summary>
    public static class MsaaAo
    {
        sealed class State { public RenderTexture Occlusion; public Material Ao; public int Frame = -1; public RenderTexture Temp; }
        static readonly Dictionary<int, State> _cams = new Dictionary<int, State>();
        public const string BlitShader = "Hidden/Post FX/Blit", AoShader = "Hidden/Post FX/Ambient Occlusion";
        public const int CompositeForwardPass = 6;
        static int _occId = -1;
        public static int Deferred, Composited;   // self-test counters
        public static string LastProblem;

        static int OcclusionId { get { if (_occId < 0) _occId = Shader.PropertyToID("_OcclusionTexture"); return _occId; } }

        /// <summary>Is this camera drawing with MSAA right now (forward rendering, no HDR, to the screen)?</summary>
        public static bool Multisampled(Camera cam)
        {
            return cam != null && QualitySettings.antiAliasing > 1 && cam.targetTexture == null && !cam.hdr && cam.actualRenderingPath == RenderingPath.Forward;
        }

        static State For(Camera cam)
        {
            State s;
            if (!_cams.TryGetValue(cam.GetInstanceID(), out s)) { s = new State(); _cams[cam.GetInstanceID()] = s; }
            return s;
        }

        /// <summary>AmbientOcclusionComponent.PopulateCommandBuffer's blits (camera's command buffer, every frame).</summary>
        public static void Blit(UnityEngine.Rendering.CommandBuffer cb, UnityEngine.Rendering.RenderTargetIdentifier src, UnityEngine.Rendering.RenderTargetIdentifier dst, Material mat, int pass)
        {
            try
            {
                Camera cam = Camera.current;
                if (mat != null && mat.shader != null && Multisampled(cam))
                {
                    string sh = mat.shader.name;
                    if (pass == 0 && sh == BlitShader) return;                  // the copy of the picture (unreadable with MSAA)
                    if (pass == CompositeForwardPass && sh == AoShader)         // the multiply: done on the finished picture instead
                    {
                        State s = For(cam);
                        s.Ao = mat; s.Frame = Time.frameCount;
                        Deferred++;
                        return;
                    }
                }
            }
            catch (Exception e) { LastProblem = e.Message; }
            cb.Blit(src, dst, mat, pass);
        }

        /// <summary>Its ReleaseTemporaryRT calls: the finished shading is copied out first, to multiply in later.</summary>
        public static void Release(UnityEngine.Rendering.CommandBuffer cb, int id)
        {
            try
            {
                Camera cam = Camera.current;
                if (id == OcclusionId && Multisampled(cam))
                {
                    State s = For(cam);
                    if (s.Frame == Time.frameCount)
                    {
                        int w = cam.pixelWidth, h = cam.pixelHeight;
                        if (s.Occlusion == null || s.Occlusion.width != w || s.Occlusion.height != h)
                        {
                            if (s.Occlusion != null) { s.Occlusion.Release(); UnityEngine.Object.Destroy(s.Occlusion); }
                            s.Occlusion = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                            s.Occlusion.name = "DSR MSAA ambient occlusion";
                            s.Occlusion.hideFlags = HideFlags.DontSave;
                            s.Occlusion.Create();
                        }
                        cb.Blit(new UnityEngine.Rendering.RenderTargetIdentifier(id), new UnityEngine.Rendering.RenderTargetIdentifier(s.Occlusion));
                    }
                }
            }
            catch (Exception e) { LastProblem = e.Message; }
            cb.ReleaseTemporaryRT(id);
        }

        /// <summary>PostProcessingBehaviour.OnRenderImage, before it starts: its picture with the shading multiplied in.</summary>
        public static RenderTexture Source(Component behaviour, RenderTexture source)
        {
            try
            {
                Camera cam = behaviour != null ? behaviour.GetComponent<Camera>() : null;
                State s;
                if (cam == null || source == null || !_cams.TryGetValue(cam.GetInstanceID(), out s)) return source;
                if (s.Frame != Time.frameCount || s.Ao == null || s.Occlusion == null || !s.Occlusion.IsCreated()) return source;
                s.Frame = -1;
                RenderTexture tmp = RenderTexture.GetTemporary(source.width, source.height, 0, source.format,
                                                               source.sRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                Shader.SetGlobalTexture(OcclusionId, s.Occlusion);
                Graphics.Blit(source, tmp, s.Ao, CompositeForwardPass);
                s.Temp = tmp;
                Composited++;
                return tmp;
            }
            catch (Exception e) { LastProblem = e.Message; return source; }
        }

        /// <summary>...and after it: the picture made above goes back to the pool.</summary>
        public static void After(Component behaviour)
        {
            try
            {
                Camera cam = behaviour != null ? behaviour.GetComponent<Camera>() : null;
                State s;
                if (cam == null || !_cams.TryGetValue(cam.GetInstanceID(), out s) || s.Temp == null) return;
                RenderTexture.ReleaseTemporary(s.Temp);
                s.Temp = null;
            }
            catch (Exception e) { LastProblem = e.Message; }
        }
    }

    /// <summary>1.9.21: the 3D boards of the menus (Customise Deck, the pre-match and results screens, loot boxes) are on
    /// layer 29 and drawn by the board camera(s) that see only that layer. The match and Free Skate cameras saw it too, so
    /// with Customise Deck open over a match its board also showed up huge in the level. No level has anything on layer 29,
    /// so every camera that draws the world leaves it out.</summary>
    public static class BoardLayer
    {
        public const int Layer = 29;
        static bool _hooked;
        public static int Stripped;

        public static void Ensure()
        {
            if (_hooked) return;
            _hooked = true;
            Camera.onPreCull += OnPreCull;
            Log.Info("Menu boards (layer " + Layer + ") are left out of the world cameras");
        }

        public static bool DrawsWorldAndBoards(int mask) { int bit = 1 << Layer; return (mask & bit) != 0 && mask != bit; }

        static void OnPreCull(Camera cam)
        {
            try
            {
                if (cam == null) return;
                int m = cam.cullingMask;
                if (!DrawsWorldAndBoards(m)) return;
                cam.cullingMask = m & ~(1 << Layer);
                Stripped++;
            }
            catch { }
        }
    }

    // ---------------- profile picture ----------------
    public static class Avatars
    {
        static Texture2D _tex;
        static bool _loaded;

        public static string FilePath { get { return Path.Combine(Path.GetDirectoryName(Config.FilePath), "DeckSplashRevival_avatar.png"); } }

        static Texture2D _test;

        public static Texture2D Current
        {
            get
            {
                if (TestDriver.Active) return _test ?? (_test = TestPicture(TestDriver.Role));   // never the player's own file
                if (_loaded) return _tex;
                _loaded = true;
                try
                {
                    if (File.Exists(FilePath))
                    {
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (t.LoadImage(File.ReadAllBytes(FilePath))) _tex = t;
                    }
                }
                catch (Exception e) { Log.Exception("load avatar", e); }
                return _tex;
            }
        }

        public static bool Pick()
        {
            string path = FileDialog.Open("Choose a profile picture", "Pictures (*.png, *.jpg)\0*.png;*.jpg;*.jpeg\0All files\0*.*\0\0");
            if (path == null) return false;
            try
            {
                Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(File.ReadAllBytes(path))) { Log.Warn("Could not read image " + path + " (use PNG or JPG)"); return false; }
                Texture2D sq = Square(src, 184);
                UnityEngine.Object.Destroy(src);
                File.WriteAllBytes(FilePath, sq.EncodeToPNG());
                _tex = sq;
                _loaded = true;
                ApplyToParty();
                ProfilePictures.Publish();   // others see the new one (at once, if we're in a match)
                Log.Info("Profile picture set from " + path);
                return true;
            }
            catch (Exception e) { Log.Exception("set avatar", e); return false; }
        }

        static Texture2D Square(Texture2D src, int size) { return Square(src, size, null); }

        /// <summary>The middle square of src, resized. With a background, transparent parts are filled with it.</summary>
        public static Texture2D Square(Texture2D src, int size, Color? background)
        {
            int s = Mathf.Min(src.width, src.height);
            float ox = (src.width - s) / 2f, oy = (src.height - s) / 2f;
            Texture2D dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color c = src.GetPixelBilinear((ox + (x + 0.5f) * s / size) / src.width, (oy + (y + 0.5f) * s / size) / src.height);
                    if (background.HasValue) { c = Color.Lerp(background.Value, c, c.a); c.a = 1f; }
                    px[y * size + x] = c;
                }
            dst.SetPixels(px);
            dst.Apply();
            return dst;
        }

        /// <summary>Self-test copies: a picture of their own (left half the role's colour, right half white).</summary>
        public static Color TestColor(string role)
        {
            switch (role)
            {
                case "host": return new Color(1f, 0.45f, 0f);
                case "join": return new Color(0.1f, 0.75f, 0.2f);
                case "join2": return new Color(0.55f, 0.2f, 0.9f);
                default: return new Color(0.2f, 0.4f, 0.9f);
            }
        }

        static Texture2D TestPicture(string role)
        {
            const int n = 184;
            Color left = TestColor(role);
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = x < n / 2 ? left : Color.white;
            t.SetPixels(px);
            t.Apply();
            t.name = "DSR test picture (" + role + ")";
            return t;
        }

        public static void ApplyToParty()
        {
            try
            {
                object c = Session.CurrentContainer;
                if (c == null) return;
                IPartyHandler party = R.Get<IPartyHandler>(c, "_partyHandler");
                foreach (NetPlayerData d in party.PartyDataContainer.NetPlayerData)
                    if (d.NetPlayer != null && d.NetPlayer.UniqueId == Identity.Id) d.Avatar = Current;
            }
            catch (Exception e) { Log.Exception("apply avatar", e); }
        }
    }

    public static class FileDialog
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class OpenFileName
        {
            public int structSize;
            public IntPtr dlgOwner = IntPtr.Zero;
            public IntPtr instance = IntPtr.Zero;
            public string filter;
            public string customFilter;
            public int maxCustFilter;
            public int filterIndex;
            public string file;
            public int maxFile;
            public string fileTitle;
            public int maxFileTitle;
            public string initialDir;
            public string title;
            public int flags;
            public short fileOffset;
            public short fileExtension;
            public string defExt;
            public IntPtr custData = IntPtr.Zero;
            public IntPtr hook = IntPtr.Zero;
            public string templateName;
            public IntPtr reservedPtr = IntPtr.Zero;
            public int reservedInt;
            public int flagsEx;
        }

        [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetOpenFileName([In, Out] OpenFileName ofn);

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        public static string Open(string title, string filter)
        {
            try
            {
                OpenFileName ofn = new OpenFileName();
                ofn.structSize = Marshal.SizeOf(ofn);
                ofn.dlgOwner = GetActiveWindow();
                ofn.filter = filter;
                ofn.file = new string('\0', 1024);
                ofn.maxFile = ofn.file.Length;
                ofn.fileTitle = new string('\0', 256);
                ofn.maxFileTitle = ofn.fileTitle.Length;
                ofn.initialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                ofn.title = title;
                ofn.flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008; // EXPLORER | FILEMUSTEXIST | PATHMUSTEXIST | NOCHANGEDIR
                if (!GetOpenFileName(ofn)) return null;
                string path = ofn.file;
                int z = path.IndexOf('\0');
                if (z >= 0) path = path.Substring(0, z);
                return Util.Blank(path) ? null : path;
            }
            catch (Exception e) { Log.Exception("file dialog", e); return null; }
        }
    }

    // ---------------- loot boxes and unlocks (replaces the PlayFab inventory) ----------------
    public static class Rewards
    {
        public const string LootBoxId = "lootbox_dsr";
        public const int FreeClaimAmount = 1;
        public const int ItemsPerBox = 2;
        const string OwnedKey = "DSR.Owned", BoxesKey = "DSR.LootBoxes", FreeKey = "DSR.FreeLootClaimed", RewardedKey = "DSR.LevelBoxesUpTo";
        static HashSet<string> _owned;
        /// <summary>The loot box screen has three reveal spots; with two items the middle one holds a hidden placeholder.</summary>
        public static bool HideMiddleReveal;

        public static int LootBoxes
        {
            get { return Mathf.Max(0, PlayerPrefs.GetInt(BoxesKey, 0)); }
            set { PlayerPrefs.SetInt(BoxesKey, Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static bool FreeClaimed
        {
            get { return PlayerPrefs.GetInt(FreeKey, 0) == 1; }
            set { PlayerPrefs.SetInt(FreeKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void AddLootBoxes(int n, string why)
        {
            if (n <= 0) return;
            LootBoxes = LootBoxes + n;
            Log.Info("+" + n + " loot box(es) (" + why + "). Now " + LootBoxes);
        }

        /// <summary>One loot box for every level reached. Remembers the last level paid out, so a level is never skipped or paid twice.</summary>
        public static int GrantLevelUpBoxes()
        {
            int level = Progress.Level;
            if (!PlayerPrefs.HasKey(RewardedKey))
            {
                // first run of this version: earlier versions already paid out every level up to now
                PlayerPrefs.SetInt(RewardedKey, level);
                PlayerPrefs.Save();
                return 0;
            }
            int paid = PlayerPrefs.GetInt(RewardedKey, level);
            if (paid > level) { PlayerPrefs.SetInt(RewardedKey, level); PlayerPrefs.Save(); return 0; }
            int owed = level - paid;
            if (owed <= 0) return 0;
            PlayerPrefs.SetInt(RewardedKey, level);
            AddLootBoxes(owed, owed == 1 ? "reached level " + level : "levels " + (paid + 1) + "-" + level);
            return owed;
        }

        public static bool IsOwned(string itemId) { return Config.UnlockAllCosmetics || Owned().Contains(itemId); }

        public static HashSet<string> Owned()
        {
            if (_owned != null) return _owned;
            string raw = PlayerPrefs.GetString(OwnedKey, "");
            _owned = new HashSet<string>(raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            if (_owned.Count == 0)
            {
                // first run: a starter set plus whatever is already equipped
                Catalog c = LocalBackend.BuildCatalog();
                foreach (string cls in new[] { "deck", "truck", "wheel" })
                    foreach (CatalogItem i in c.Data.Where(x => x.ItemClass == cls && !Boards.IsOurs(x.ItemId)).OrderBy(x => LocalBackend.RarityOf(x.ItemId) == "common" ? 0 : 1).ThenBy(x => x.ItemId).Take(3))
                        _owned.Add(i.ItemId);
                try
                {
                    SaveData.PlayerData pd = SaveData.PlayerData.Load();
                    foreach (string id in new[] { pd.CurrentDeck, pd.CurrentTruck, pd.CurrentWheel }) if (!Util.Blank(id) && !Boards.IsOurs(id)) _owned.Add(id);
                }
                catch { }
                Save();
            }
            if (!PlayerPrefs.HasKey(LockedKey))
            {
                // 1.9.2: the 25 new decks, trucks and wheels are won from loot boxes only. 1.9 and 1.9.1 gave all of
                // them to everyone (none could come out of a loot box then), so they are taken back once.
                int removed = LockNewBoards(_owned);
                PlayerPrefs.SetInt(LockedKey, 1);
                Save();
                if (removed > 0) Log.Info("The new boards are loot box prizes now: " + removed + " given away by 1.9 / 1.9.1 locked again");
            }
            return _owned;
        }

        const string LockedKey = "DSR.NewBoardsLocked192";

        /// <summary>Takes the new board items out of a set of owned item ids; returns how many were there.</summary>
        public static int LockNewBoards(HashSet<string> owned)
        {
            int n = 0;
            foreach (string kind in new[] { "deck", "truck", "wheel" })
                for (int i = 0; i < Boards.Count; i++) if (owned.Remove(Boards.Id(kind, i))) n++;
            return n;
        }

        public static void Own(string id) { if (Owned().Add(id)) Save(); }
        static void Save() { PlayerPrefs.SetString(OwnedKey, string.Join(",", _owned.ToArray())); PlayerPrefs.Save(); }

        static object Entry(CatalogItem item, int coins)
        {
            return new
            {
                Data = new { ItemId = item.ItemId, ItemInstanceId = "dsr-" + item.ItemId, ItemClass = item.ItemClass, CatalogVersion = item.CatalogVersion, DisplayName = item.DisplayName },
                Duplicate = coins
            };
        }

        public static string OpenLootBoxJson()
        {
            if (LootBoxes <= 0) return null;
            LootBoxes = LootBoxes - 1;
            Catalog c = LocalBackend.BuildCatalog();
            List<CatalogItem> pool = c.Data.Where(i => i.ItemClass == "deck" || i.ItemClass == "truck" || i.ItemClass == "wheel").ToList();
            HashSet<string> picked = new HashSet<string>();
            List<CatalogItem> items = new List<CatalogItem>();
            List<int> coins = new List<int>();
            for (int k = 0; k < ItemsPerBox && pool.Count > 0; k++)
            {
                float r = UnityEngine.Random.value;
                string rarity = r < 0.60f ? "common" : r < 0.87f ? "rare" : r < 0.97f ? "epic" : "legendary";
                List<CatalogItem> unowned = pool.Where(i => !IsOwned(i.ItemId) && !picked.Contains(i.ItemId)).ToList();
                List<CatalogItem> candidates = unowned.Where(i => LocalBackend.RarityOf(i.ItemId) == rarity).ToList();
                if (candidates.Count == 0) candidates = unowned;
                bool duplicate = false;
                if (candidates.Count == 0) { candidates = pool.Where(i => !picked.Contains(i.ItemId)).ToList(); duplicate = true; }
                if (candidates.Count == 0) candidates = pool;
                CatalogItem item = candidates[UnityEngine.Random.Range(0, candidates.Count)];
                picked.Add(item.ItemId);
                if (!duplicate) Own(item.ItemId);
                string ir = LocalBackend.RarityOf(item.ItemId);
                items.Add(item);
                coins.Add(!duplicate ? 0 : ir == "legendary" ? 100 : ir == "epic" ? 50 : ir == "rare" ? 25 : 10);
            }
            List<object> contents = new List<object>();
            if (items.Count == 2)
            {
                // left, (hidden) middle, right: the two items sit either side of the crate
                contents.Add(Entry(items[0], coins[0]));
                contents.Add(Entry(items[0], 0));
                contents.Add(Entry(items[1], coins[1]));
                HideMiddleReveal = true;
            }
            else
            {
                for (int i = 0; i < items.Count; i++) contents.Add(Entry(items[i], coins[i]));
                HideMiddleReveal = false;
            }
            Log.Info("Opened a loot box: " + string.Join(", ", items.Select(i => i.DisplayName + " (" + i.ItemClass + ")").ToArray()) + " - " + LootBoxes + " left");
            LocalBackend.SyncPlayerInventory();
            return JsonConvert.SerializeObject(new { Contents = contents });
        }
    }

    // ---------------- loot box screen: wording for one free box, two items per box ----------------
    public static class LootScreen
    {
        static readonly string[][] Texts =
        {
            new[] { "get free loot boxes", "GET A FREE LOOT BOX" },
            new[] { "claim your free loot boxes", "Claim your free loot box!" },
            new[] { "claim loot boxes", "Claim Loot Box" },
            new[] { "email confirmed", "Loot box awarded!" },
            new[] { "to get three free loot boxes", "Claim one free loot box - no email or sign-up needed." },
            new[] { "we've sent a confirmation email", "No email needed!" },
            new[] { "click the button below once", "Press the button below to claim your free loot box." },
            new[] { "if you did not receive a confirmation", "" },
        };

        /// <summary>Rewrites the loot box screen's texts (called when the screen opens).</summary>
        public static void Retext(object lootState)
        {
            try
            {
                Component data = R.Get<Component>(lootState, "_openLootBoxScreenData");
                if (data == null) return;
                int n = 0;
                foreach (Text t in data.GetComponentsInChildren<Text>(true))
                {
                    if (t == null || Util.Blank(t.text)) continue;
                    string low = t.text.Trim().ToLowerInvariant();
                    foreach (string[] pair in Texts)
                        if (low.StartsWith(pair[0])) { t.text = pair[1]; n++; break; }
                }
                Log.Info("Loot box screen: " + n + " texts updated, " + Rewards.LootBoxes + " loot box(es) waiting");
            }
            catch (Exception e) { Log.Exception("loot box texts", e); }
        }

        /// <summary>After the game fills the three reveal spots: hide the middle placeholder when a box holds two items.</summary>
        public static void AfterSetBoxContent(object lootState)
        {
            try
            {
                Component screenData = R.Get<Component>(lootState, "_openLootBoxScreenData");
                Component worldData = R.Get<Component>(lootState, "_inwWorldObjectsData");
                Array ui = screenData != null ? R.Get<Array>(screenData, "LootBoxContentRevealPositions") : null;
                Array world = worldData != null ? R.Get<Array>(worldData, "LootBoxContentRevealPositions") : null;
                for (int i = 0; i < 3; i++)
                {
                    bool hide = Rewards.HideMiddleReveal && i == 1;
                    Component u = ui != null && i < ui.Length ? ui.GetValue(i) as Component : null;
                    if (u != null)
                    {
                        Transform cell = u.transform.Find("Cell");
                        if (cell != null) cell.localScale = hide ? Vector3.zero : Vector3.one;
                        if (hide)
                        {
                            Button equip = R.Get<Button>(u, "EquipButton");
                            if (equip != null) { equip.interactable = false; equip.gameObject.SetActive(false); }
                        }
                    }
                    Component w = world != null && i < world.Length ? world.GetValue(i) as Component : null;
                    if (w != null)
                    {
                        Transform item = w.transform.Find("Item");
                        if (item != null) item.localScale = hide ? Vector3.zero : Vector3.one;
                        if (hide)
                            foreach (string f in new[] { "CommonParticleSystem", "RareParticleSystem", "EpicParticleSystem", "LegendaryParticleSystem" })
                            {
                                Component ps = null;
                                try { ps = R.Get<Component>(w, f); } catch { }
                                if (ps != null) ps.gameObject.SetActive(false);
                            }
                    }
                }
            }
            catch (Exception e) { Log.Exception("loot box reveal", e); }
        }
    }
}
