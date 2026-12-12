// Decksplash Revived 1.9.14 - self-test 8: anti-aliasing in the game (one copy, no network).
// In the main menu: draws a white triangle on black with a test camera set up like the game's camera, at MSAA off / 2x /
// 4x / 8x, and counts the grey steps along its edges (MSAA with n samples gives up to n-1 steps; none without it), also in
// the game's own deferred rendering and through the post-processing. Then in an offline match on Plaza, with the game
// paused (ambient occlusion on throughout; 1.9.20: with MSAA it used to whiten everything): the same picture with no anti-aliasing, FXAA, TAA at three sharpness settings, forward rendering alone, and MSAA
// 2x / 4x / 8x - how much fine edge detail each leaves (jagged edges are fine detail), the frame rate, and a picture of each.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _gfxRunning, _gfxDone;

        static void GraphicsTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        _gfxDone = false;
                        TestRunner.Run(MsaaProbe());
                        Next("MSAA sample test in the main menu");
                    }
                    break;
                case 1:
                    if (_gfxDone)
                    {
                        Config.Maps = "Plaza";
                        CallMenu("OnOfflineChoice", 0);
                        Next("started an offline match on Plaza");
                    }
                    else if (InStep > 120f) { Fail("the MSAA test didn't finish"); Finish(); }
                    break;
                case 2:
                    if (_playing && InStep > 10f && Camera.allCameras.Any(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null))
                    {
                        _gfxDone = false;
                        TestRunner.Run(MapTests());
                        Next("anti-aliasing in the match (the game is paused meanwhile)");
                    }
                    else if (InStep > 150f) { Fail("the match didn't start in 150 s"); Finish(); }
                    break;
                case 3:
                    if (_gfxDone) { Next("done"); Finish(); }
                    else if (InStep > 400f) { Fail("the match tests didn't finish"); Finish(); }
                    break;
            }
        }

        // ---------------- MSAA in the main menu ----------------
        const int ProbeLayer = 31;

        static IEnumerator MsaaProbe()
        {
            int savedMsaa = Config.Msaa;
            Camera game = Camera.allCameras.FirstOrDefault(c => c.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>() != null) ?? Camera.main;
            if (game == null) { Fail("no menu camera to copy"); _gfxDone = true; yield break; }
            Say("menu camera as the game made it: " + Msaa.Describe(game));
            GameObject tri = ProbeTriangle();
            GameObject camGo = new GameObject("DSR_ProbeCamera");
            Camera probe = camGo.AddComponent<Camera>();
            Dictionary<int, int> levels = new Dictionary<int, int>();
            foreach (int n in new[] { 0, 2, 4, 8 })
            {
                Config.Msaa = n;
                Msaa.Apply();
                for (int i = 0; i < 4; i++) yield return null;
                SetUpProbe(probe, game);
                Texture2D tex = null;
                yield return Grab(ProbeRect(), t => tex = t);
                levels[n] = GreySteps(tex);
                SavePng(tex, "graphics msaa " + (n == 0 ? "off" : n + "x"));
                Say("MSAA " + (n == 0 ? "off" : n + "x") + ": " + levels[n] + " grey steps on the edges; " + Msaa.Describe(game) + "; test camera " + probe.actualRenderingPath);
            }
            Check(levels[0] == 0, "MSAA off: the edges are hard (no grey steps: " + levels[0] + ")");
            Check(levels[2] >= 1, "MSAA 2x smooths the edges (" + levels[2] + " grey step" + (levels[2] == 1 ? "" : "s") + ", 1 expected)");
            Check(levels[4] >= 2 && levels[4] > levels[2], "MSAA 4x smooths them more (" + levels[4] + " grey steps, 3 expected)");
            Check(levels[8] >= 4 && levels[8] > levels[4], "MSAA 8x smooths them most (" + levels[8] + " grey steps, 7 expected)"
                  + (levels[8] <= levels[4] ? " - this graphics card may not do 8x" : ""));
            Check(game.actualRenderingPath == RenderingPath.Forward && !game.hdr, "with MSAA on, the menu camera draws in forward rendering without HDR (" + Msaa.Describe(game) + ")");

            // the game's own deferred rendering, MSAA 8x on: nothing (why forward rendering is needed)
            SetUpProbe(probe, game);
            probe.renderingPath = RenderingPath.DeferredShading;
            Texture2D def = null;
            yield return Grab(ProbeRect(), t => def = t);
            int deferredSteps = GreySteps(def);
            Say("MSAA 8x with the game's deferred rendering: " + deferredSteps + " grey steps (Unity can't multisample deferred rendering)");

            // through the post-processing (as every game camera draws), with its own effects off
            SetUpProbe(probe, game);
            var beh = game.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>();
            UnityEngine.PostProcessing.PostProcessingProfile plainProfile = null;
            Texture2D plainMsaa = null;
            if (beh != null && beh.Profile != null && beh.Profile.UnityProfile() != null)
            {
                plainProfile = UnityEngine.Object.Instantiate(beh.Profile.UnityProfile());
                plainProfile.antialiasing.enabled = false; plainProfile.ambientOcclusion.enabled = false; plainProfile.bloom.enabled = false;
                plainProfile.colorGrading.enabled = false; plainProfile.vignette.enabled = false; plainProfile.userLut.enabled = false;
                var pb = camGo.AddComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>();
                pb.Profile = new Game.Multiplayer.Camera.PostProcessProfileDefinition(plainProfile);
                for (int i = 0; i < 3; i++) yield return null;
                Texture2D post = null;
                yield return Grab(ProbeRect(), t => post = t);
                plainMsaa = post;
                int postSteps = GreySteps(post);
                Check(postSteps >= 4, "MSAA 8x still smooths the edges after the game's post-processing (" + postSteps + " grey steps)");
            }
            else Say("note: the menu camera has no post-processing profile; the post-processing pass was not tried");

            // 1.9.20: ambient occlusion on with MSAA 8x used to turn the whole picture white (its copy of the multisampled
            // picture came back white). The probe's background is black: it must stay black.
            if (plainProfile != null)
            {
                PostFx.TestPlain = true; PostFx.TestAo = 1;
                plainProfile.ambientOcclusion.enabled = true;
                SetUpProbe(probe, game);
                int before = MsaaAo.Composited;
                for (int i = 0; i < 4; i++) yield return null;
                Texture2D aoPic = null;
                yield return Grab(ProbeRect(), t => aoPic = t);
                SavePng(aoPic, "graphics msaa 8x ambient occlusion");
                Color32[] px = aoPic.GetPixels32();
                int w = aoPic.width, h = aoPic.height, bright = 0, n = 0;
                for (int y = 0; y < h; y += 4)
                    for (int x = 0; x < w; x += 4)
                    {
                        if (x > w / 5 && x < w * 4 / 5 && y > h / 6 && y < h * 5 / 6) continue;   // around the triangle only
                        n++;
                        if (px[y * w + x].r > 40) bright++;
                    }
                Check(n > 0 && bright * 20 < n, "ambient occlusion with MSAA 8x keeps the picture: the black background stays black ("
                      + bright + " of " + n + " background points bright; it used to come out white)");
                // 1.9.22: ...and the white triangle stays white (1.9.20's way came out black)
                int lit = 0, litPlain = 0, m = 0;
                Color32[] plainPx = plainMsaa != null ? plainMsaa.GetPixels32() : null;
                for (int y = h / 6; y < h * 5 / 6; y += 3)
                    for (int x = w / 5; x < w * 4 / 5; x += 3)
                    {
                        m++;
                        if (px[y * w + x].r > 200) lit++;
                        if (plainPx != null && plainPx.Length == px.Length && plainPx[y * w + x].r > 200) litPlain++;
                    }
                Check(lit > 0 && (plainPx == null || lit * 10 >= litPlain * 8), "...and the white triangle stays white (" + lit + " white points with the shading on, "
                      + (plainPx != null ? litPlain + " without" : "no picture without") + "; 1.9.20's way came out black)");
                Check(MsaaAo.Composited > before, "...the shading is multiplied into the finished picture (" + (MsaaAo.Composited - before) + " frames"
                      + (MsaaAo.LastProblem != null ? "; problem: " + MsaaAo.LastProblem : "") + ")");
                PostFx.TestPlain = false; PostFx.TestAo = -1;
            }

            UnityEngine.Object.Destroy(camGo);
            UnityEngine.Object.Destroy(tri);
            if (plainProfile != null) UnityEngine.Object.Destroy(plainProfile);
            Config.Msaa = savedMsaa;
            Msaa.Apply();
            yield return null;
            Check(game.actualRenderingPath == (savedMsaa > 0 ? RenderingPath.Forward : RenderingPath.DeferredShading),
                  "MSAA back to " + (savedMsaa > 0 ? savedMsaa + "x" : "off") + ": the menu camera is back as it was (" + Msaa.Describe(game) + ")");
            _gfxDone = true;
        }

        static Rect ProbeRect()
        {
            return new Rect(0, 0, Mathf.Floor(Screen.width * 0.4f), Mathf.Floor(Screen.height * 0.4f));
        }

        static void SetUpProbe(Camera probe, Camera like)
        {
            probe.CopyFrom(like);                       // rendering path, HDR and the rest, as the mod set the game's camera
            probe.enabled = true;
            probe.targetTexture = null;
            probe.cullingMask = 1 << ProbeLayer;
            probe.clearFlags = CameraClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            probe.depth = 100f;
            probe.rect = new Rect(0f, 0f, 0.4f, 0.4f);
            probe.orthographic = false;                 // (an orthographic camera can't draw deferred; the game's can)
            probe.fieldOfView = 40f;
            probe.nearClipPlane = 0.1f; probe.farClipPlane = 50f;
            probe.transform.position = new Vector3(0f, -5000f, 0f);
            probe.transform.rotation = Quaternion.identity;
        }

        /// <summary>A white triangle with one long, nearly flat edge and two steep ones, in front of the probe camera.</summary>
        static GameObject ProbeTriangle()
        {
            GameObject go = new GameObject("DSR_ProbeTriangle");
            go.layer = ProbeLayer;
            go.transform.position = new Vector3(0f, -5000f, 5f);
            Mesh m = new Mesh();
            m.vertices = new[] { new Vector3(-1.6f, -0.8f, 0f), new Vector3(0.1f, 0.85f, 0f), new Vector3(1.6f, -0.55f, 0f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 1 };
            m.colors = new[] { Color.white, Color.white, Color.white };
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            Shader sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(sh);
            mat.color = Color.white;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>How many different greys there are between black and white (each needs a few pixels).</summary>
        public static int GreySteps(Texture2D tex)
        {
            if (tex == null) return -1;
            Color32[] px = tex.GetPixels32();
            int[] hist = new int[256];
            foreach (Color32 c in px) hist[c.r]++;
            return GreySteps(hist);
        }

        public static int GreySteps(int[] hist)
        {
            int steps = 0, run = 0;
            for (int v = 12; v <= 243; v++)
            {
                if (hist[v] > 0) run += hist[v];
                else { if (run >= 3) steps++; run = 0; }
            }
            if (run >= 3) steps++;
            return steps;
        }

        // ---------------- in a match ----------------
        class Look { public string Name; public double Detail; public float Fps; public byte[] Grey; public int W, H; }

        static IEnumerator MapTests()
        {
            Camera game = Camera.allCameras.FirstOrDefault(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null);
            string map = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Say("map: " + map + "; game camera as made: " + Msaa.Describe(game));
            int savedMsaa = Config.Msaa, savedVsync = QualitySettings.vSyncCount, savedFps = Application.targetFrameRate;
            float savedScale = Time.timeScale;
            Time.timeScale = 0f;                         // everything holds still, so the pictures can be compared
            QualitySettings.vSyncCount = 0;
            PostFx.TestAo = 1;                           // 1.9.20: ambient occlusion on in every picture (with MSAA it used to whiten everything)
            int composited0 = MsaaAo.Composited;
            List<Look> looks = new List<Look>();
            var plan = new[]
            {
                new { Name = "no anti-aliasing", Aa = 0, Sharp = 0.3f, Msaa = 0, Forward = false },
                new { Name = "FXAA High", Aa = 4, Sharp = 0.3f, Msaa = 0, Forward = false },
                new { Name = "TAA, sharpness 0", Aa = 6, Sharp = 0f, Msaa = 0, Forward = false },
                new { Name = "TAA, sharpness 0.3", Aa = 6, Sharp = 0.3f, Msaa = 0, Forward = false },
                new { Name = "TAA, sharpness 3", Aa = 6, Sharp = 3f, Msaa = 0, Forward = false },
                new { Name = "forward rendering, no anti-aliasing", Aa = 0, Sharp = 0.3f, Msaa = 0, Forward = true },
                new { Name = "MSAA 2x", Aa = 0, Sharp = 0.3f, Msaa = 2, Forward = true },
                new { Name = "MSAA 4x", Aa = 0, Sharp = 0.3f, Msaa = 4, Forward = true },
                new { Name = "MSAA 8x", Aa = 0, Sharp = 0.3f, Msaa = 8, Forward = true },
                new { Name = "MSAA 8x + TAA", Aa = 6, Sharp = 0.3f, Msaa = 8, Forward = true },
            };
            for (int k = 0; k < plan.Length; k++)
            {
                var p = plan[k];
                PostFx.TestAntiAliasing = p.Aa; PostFx.TestSharpen = p.Sharp;
                Config.Msaa = p.Msaa; Msaa.TestForwardOnly = p.Forward;
                Application.targetFrameRate = -1;
                PostFx.ApplyAll(); Msaa.Apply();
                for (int i = 0; i < 40; i++) yield return null;          // TAA settles; a new MSAA screen is ready
                float t0 = Time.realtimeSinceStartup; int frames = 0;
                while (Time.realtimeSinceStartup - t0 < 1.5f) { frames++; yield return null; }
                float fps = frames / (Time.realtimeSinceStartup - t0);
                Texture2D tex = null;
                yield return Grab(new Rect(0, 0, Screen.width, Screen.height), t => tex = t);
                Look l = Measure(tex);
                l.Name = p.Name; l.Fps = fps;
                looks.Add(l);
                SavePng(tex, "graphics " + (k + 1) + " " + p.Name.Replace(",", "").Replace("+", "and"));
                Say(p.Name + ": fine detail " + l.Detail.ToString("0.0") + ", " + fps.ToString("0") + " FPS (" + Msaa.Describe(game) + ")");
                UnityEngine.Object.Destroy(tex);
            }
            // put everything back
            int composited = MsaaAo.Composited - composited0;
            PostFx.TestAntiAliasing = -1; PostFx.TestSharpen = -1f; PostFx.TestAo = -1;
            Config.Msaa = savedMsaa; Msaa.TestForwardOnly = false;
            PostFx.ApplyAll(); Msaa.Apply();
            QualitySettings.vSyncCount = savedVsync; Application.targetFrameRate = savedFps;
            Time.timeScale = savedScale;

            Func<string, Look> L = n => looks.First(x => x.Name == n);
            Look none = L("no anti-aliasing"), fxaa = L("FXAA High"), taa0 = L("TAA, sharpness 0"), taa = L("TAA, sharpness 0.3"), taa3 = L("TAA, sharpness 3"),
                 fwd = L("forward rendering, no anti-aliasing"), m2 = L("MSAA 2x"), m4 = L("MSAA 4x"), m8 = L("MSAA 8x");
            Func<Look, Look, string> pct = (a, b) => ((a.Detail / Math.Max(0.001, b.Detail) - 1.0) * 100.0).ToString("+0;-0") + "%";
            Check(fxaa.Detail < none.Detail * 0.97, "FXAA smooths the picture (fine detail " + pct(fxaa, none) + " against no anti-aliasing)");
            Check(taa.Detail < none.Detail * 0.97, "TAA smooths the picture (" + pct(taa, none) + ")");
            Check(taa3.Detail > taa.Detail * 1.02 && taa.Detail > taa0.Detail * 1.005, "TAA Sharpness works: 0 -> 0.3 -> 3 gives " + taa0.Detail.ToString("0.0") + " -> " + taa.Detail.ToString("0.0") + " -> " + taa3.Detail.ToString("0.0"));
            Check(m2.Detail < fwd.Detail * 0.99 && m4.Detail < m2.Detail && m8.Detail < m4.Detail,
                  "MSAA smooths the match picture, more with more samples: 2x " + pct(m2, fwd) + ", 4x " + pct(m4, fwd) + ", 8x " + pct(m8, fwd) + " against forward rendering without it");
            double diff = BlockDifference(none, fwd);
            Check(diff < 6.0, "forward rendering (needed for MSAA) lights the map like the game's deferred rendering: average difference " + diff.ToString("0.0") + " of 255 (pictures 1 and 6)");
            double msaaDiff = BlockDifference(fwd, m8);
            Check(msaaDiff < 6.0 && composited > 0, "with ambient occlusion on, MSAA 8x shows the map like forward rendering without it: average difference "
                  + msaaDiff.ToString("0.0") + " of 255 (pictures 6 and 9; it used to come out white); shading multiplied into the finished picture in " + composited + " frames");
            Say("frame rate: " + string.Join(", ", looks.Select(x => x.Name + " " + x.Fps.ToString("0")).ToArray()) + " (in this small test window)");
            _gfxDone = true;
        }

        static Look Measure(Texture2D tex)
        {
            Look l = new Look { W = tex.width, H = tex.height };
            Color32[] px = tex.GetPixels32();
            l.Grey = new byte[px.Length];
            for (int i = 0; i < px.Length; i++) l.Grey[i] = (byte)((px[i].r * 54 + px[i].g * 183 + px[i].b * 19) >> 8);
            double sum = 0;
            for (int y = 0; y < l.H - 1; y++)
                for (int x = 0; x < l.W - 1; x++)
                {
                    int i = y * l.W + x;
                    int dx = l.Grey[i + 1] - l.Grey[i], dy = l.Grey[i + l.W] - l.Grey[i];
                    sum += dx * dx + dy * dy;
                }
            l.Detail = sum / ((l.W - 1) * (l.H - 1));
            return l;
        }

        /// <summary>Average difference of 8x8 blocks (edges aside, how differently two pictures are lit).</summary>
        static double BlockDifference(Look a, Look b)
        {
            if (a.W != b.W || a.H != b.H) return 255;
            double total = 0; int blocks = 0;
            for (int by = 0; by + 8 <= a.H; by += 8)
                for (int bx = 0; bx + 8 <= a.W; bx += 8)
                {
                    int sa = 0, sb = 0;
                    for (int y = by; y < by + 8; y++)
                        for (int x = bx; x < bx + 8; x++) { sa += a.Grey[y * a.W + x]; sb += b.Grey[y * a.W + x]; }
                    total += Math.Abs(sa - sb) / 64.0; blocks++;
                }
            return blocks == 0 ? 255 : total / blocks;
        }

        static IEnumerator Grab(Rect r, Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false);
            tex.ReadPixels(r, 0, 0, false);
            tex.Apply(false);
            done(tex);
        }

        static void SavePng(Texture2D tex, string name)
        {
            try { if (tex != null) File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG()); }
            catch (Exception e) { Say("picture " + name + " not saved: " + e.Message); }
        }
    }

    /// <summary>Runs the self-test's coroutines.</summary>
    public class TestRunner : MonoBehaviour
    {
        static TestRunner _it;
        public static void Run(IEnumerator routine)
        {
            if (_it == null)
            {
                GameObject go = new GameObject("DSR_TestRunner");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _it = go.AddComponent<TestRunner>();
            }
            _it.StartCoroutine(routine);
        }
    }
}
