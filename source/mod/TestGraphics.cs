// Decksplash Revived 1.9.24 - self-test 8: anti-aliasing and render scale in the game (one copy, no network).
// 1.9.24: MSAA is gone (it needed forward rendering, which changed the game's look); SMAA (a native plugin, after the
// game's post-processing) and render scale (the world drawn bigger and shrunk to the screen) took its place. Both must
// leave the game's picture as it is - same brightness, same colours, same place for everything - and only smooth edges.
// In the main menu (held still): the game's own picture, SMAA Low / Medium / High / Ultra, render scale 150% and 200%,
// 200% with SMAA, TAA with and without render scale, and render scale on a camera that draws only the left half of the
// screen (as in split screen). Then in an offline match (the game paused): no anti-aliasing, FXAA, TAA, SMAA, render
// scale - how bright each is, how much it differs from the game's own picture, how much fine edge detail it leaves (jagged
// edges are fine detail), the frame rate, and a picture of each (Online Self-Test folder).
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
        static bool _gfxDone;

        static void GraphicsTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        _gfxDone = false;
                        TestRunner.Run(MenuLook());
                        Next("SMAA and render scale in the main menu");
                    }
                    break;
                case 1:
                    if (_gfxDone)
                    {
                        Config.Maps = "Observatory";             // 1.9.24: the game's lights (33) and its thick fog (the match may pick another map)
                        CallMenu("OnOfflineChoice", 0);
                        Next("started an offline match");
                    }
                    else if (InStep > 240f) { Fail("the main menu pictures didn't finish"); Finish(); }
                    break;
                case 2:
                    if (_playing && InStep > 10f && Camera.allCameras.Any(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null))
                    {
                        _gfxDone = false;
                        TestRunner.Run(MapTests());
                        Next("anti-aliasing and render scale in the match (the game is paused meanwhile)");
                    }
                    else if (InStep > 150f) { Fail("the match didn't start in 150 s"); Finish(); }
                    break;
                case 3:
                    if (_gfxDone) { Next("done"); Finish(); }
                    else if (InStep > 400f) { Fail("the match tests didn't finish"); Finish(); }
                    break;
            }
        }

        public static string Describe(Camera cam)
        {
            if (cam == null) return "none";
            return cam.name + ": " + cam.actualRenderingPath + (cam.hdr ? ", HDR" : "") + (cam.targetTexture != null ? ", into " + cam.targetTexture.name : "");
        }

        /// <summary>Average brightness (0-255, Rec. 709 weights) of the whole picture and of its middle third.</summary>
        public static void Brightness(Color32[] px, int w, int h, out double all, out double middle)
        {
            double sa = 0, sm = 0; int nm = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = px[y * w + x];
                    double l = 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                    sa += l;
                    if (x >= w / 3 && x < 2 * w / 3 && y >= h / 3 && y < 2 * h / 3) { sm += l; nm++; }
                }
            all = sa / Math.Max(1, w * h);
            middle = sm / Math.Max(1, nm);
        }

        /// <summary>Waits until SMAA's shaders for level are made (they compile on a worker thread the first time).</summary>
        static IEnumerator SmaaReady(int level)
        {
            Smaa.TestLevel = level;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 20f && Smaa.QualityState(level) != 4 && Smaa.QualityState(level) != 3) yield return null;
            Say("SMAA " + Smaa.Names[level] + ": " + (Smaa.QualityState(level) == 4 ? "ready" : "not ready") + " after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s - " + Smaa.Status);
        }

        // ---------------- the main menu, held still ----------------
        static IEnumerator MenuLook()
        {
            Camera game = Camera.allCameras.FirstOrDefault(c => c.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>() != null) ?? Camera.main;
            if (game == null) { Fail("menu: no menu camera"); _gfxDone = true; yield break; }
            Say("menu: " + Describe(game) + "; cameras drawing to the screen: " + string.Join(", ", Camera.allCameras.Where(c => c.targetTexture == null).Select(c => Describe(c) + " depth " + c.depth).ToArray())
                + "; screen " + Screen.width + "x" + Screen.height + "; " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceVersion);
            Check(Smaa.Available, "SMAA can run here: " + (Smaa.Available ? "dsr_smaa.dll loaded" : Smaa.Unavailable));
            RenderingPath path0 = game.actualRenderingPath; bool hdr0 = game.hdr; Rect rect0 = game.rect;
            PostFx.TestAntiAliasing = 0;                 // TAA's jitter would make the pictures differ by themselves
            float savedScale = Time.timeScale;
            Time.timeScale = 0f;                         // the menu camera circles: hold everything still
            var plan = new[]
            {
                new { Name = "the game's own picture", Smaa = 0, Scale = 100, Aa = 0, Fxaa = 0, Half = false },     // 0
                new { Name = "SMAA Low", Smaa = 1, Scale = 100, Aa = 0, Fxaa = 0, Half = false },                    // 1
                new { Name = "SMAA Medium", Smaa = 2, Scale = 100, Aa = 0, Fxaa = 0, Half = false },                 // 2
                new { Name = "SMAA High", Smaa = 3, Scale = 100, Aa = 0, Fxaa = 0, Half = false },                   // 3
                new { Name = "SMAA Ultra", Smaa = 4, Scale = 100, Aa = 0, Fxaa = 0, Half = false },                  // 4
                new { Name = "render scale 150%", Smaa = 0, Scale = 150, Aa = 0, Fxaa = 0, Half = false },           // 5
                new { Name = "render scale 200%", Smaa = 0, Scale = 200, Aa = 0, Fxaa = 0, Half = false },           // 6
                new { Name = "render scale 200% + SMAA High", Smaa = 3, Scale = 200, Aa = 0, Fxaa = 0, Half = false },// 7
                new { Name = "the game's own picture again", Smaa = 0, Scale = 100, Aa = 0, Fxaa = 0, Half = false },// 8
                new { Name = "TAA (the game's)", Smaa = 0, Scale = 100, Aa = 6, Fxaa = 0, Half = false },            // 9
                new { Name = "TAA + render scale 150%", Smaa = 0, Scale = 150, Aa = 6, Fxaa = 0, Half = false },     // 10
                new { Name = "left half of the screen", Smaa = 0, Scale = 100, Aa = 0, Fxaa = 0, Half = true },      // 11
                new { Name = "left half of the screen, render scale 200% + SMAA High", Smaa = 3, Scale = 200, Aa = 0, Fxaa = 0, Half = true }, // 12
                new { Name = "FXAA High (the game's)", Smaa = 0, Scale = 100, Aa = 4, Fxaa = 0, Half = false },         // 13
                new { Name = "TAA + FXAA High", Smaa = 0, Scale = 100, Aa = 6, Fxaa = 4, Half = false },                // 14
                new { Name = "TAA + SMAA High", Smaa = 3, Scale = 100, Aa = 6, Fxaa = 0, Half = false },                // 15
                new { Name = "FXAA High + SMAA High", Smaa = 3, Scale = 100, Aa = 4, Fxaa = 0, Half = false },          // 16
                new { Name = "TAA + FXAA High + SMAA High", Smaa = 3, Scale = 100, Aa = 6, Fxaa = 4, Half = false },    // 17
            };
            Look[] looks = new Look[plan.Length];
            bool sizeOk = true, pathOk = true;
            string sizeNote = "", pathNote = "";
            int runs0 = Smaa.Runs;
            for (int k = 0; k < plan.Length; k++)
            {
                var p = plan[k];
                if (p.Smaa > 0) yield return SmaaReady(p.Smaa);
                Smaa.TestLevel = p.Smaa;
                RenderScale.TestPercent = p.Scale;
                PostFx.TestAntiAliasing = p.Aa; PostFx.TestFxaa = p.Fxaa;
                game.rect = p.Half ? new Rect(0f, 0f, 0.5f, 1f) : rect0;
                PostFx.ApplyAll();
                for (int i = 0; i < 30; i++) yield return null;
                int presented0 = RenderScale.Presented + RenderScale.PartsShown, smaa0 = Smaa.Runs, fx0 = FxaaOnTaa.Runs;
                for (int i = 0; i < 30; i++) yield return null;
                // between frames (where the game's code runs) the camera draws to the screen at the screen's size
                if (p.Scale != 100 && (game.targetTexture != null || game.pixelWidth != Mathf.RoundToInt(Screen.width * game.rect.width)))
                { sizeOk = false; sizeNote += p.Name + ": " + game.pixelWidth + " wide, " + Describe(game) + "; "; }
                if (game.actualRenderingPath != path0 || game.hdr != hdr0) { pathOk = false; pathNote += p.Name + ": " + Describe(game) + "; "; }
                int presented = RenderScale.Presented + RenderScale.PartsShown - presented0, smaaRuns = Smaa.Runs - smaa0;
                Texture2D tex = null;
                yield return Grab(new Rect(0, 0, Screen.width, Screen.height), t => tex = t);
                Look l = Measure(tex);
                l.Name = p.Name; l.Presented = presented; l.SmaaRuns = smaaRuns; l.FxaaRuns = FxaaOnTaa.Runs - fx0;
                looks[k] = l;
                SavePng(tex, "menu " + (k + 1) + " " + p.Name.Replace("%", "").Replace("+", "and").Replace("'", ""));
                Say("menu " + (k + 1) + ", " + p.Name + ": brightness " + l.Mean.ToString("0.00") + ", fine detail " + l.Detail.ToString("0.0")
                    + (p.Scale != 100 ? ", drawn at " + RenderScale.LastSize + " and put on the screen in " + presented + " of 30 frames" : "")
                    + (p.Smaa > 0 ? ", SMAA in " + smaaRuns + " of 30 frames" : "")
                    + (p.Fxaa > 0 ? ", FXAA on top of TAA in " + l.FxaaRuns + " of 30 frames" : "")
                    + (CameraFinish.LastProblem != null ? "; problem: " + CameraFinish.LastProblem : ""));
                CameraFinish.LastProblem = null;
                UnityEngine.Object.Destroy(tex);
            }
            game.rect = rect0;
            PostFx.TestFxaa = -1;
            Smaa.TestLevel = -1; RenderScale.TestPercent = 0;
            Time.timeScale = savedScale;
            PostFx.TestAntiAliasing = -1;
            PostFx.ApplyAll();
            for (int i = 0; i < 5; i++) yield return null;

            Look own = looks[0];
            Func<int, string> vs = k => Pct(looks[k].Mean, own.Mean) + " brighter, differs by " + BlockDifference(looks[k], own).ToString("0.00") + " of 255, alike "
                                        + Alike(looks[k], own).ToString("0.000");
            Check(Math.Abs(looks[8].Mean / Math.Max(0.001, own.Mean) - 1.0) < 0.005 && BlockDifference(looks[8], own) < 0.5,
                  "menu: the menu held still for the pictures (the game's picture again: " + vs(8) + ")");
            Check(looks.Skip(1).Take(4).All(l => l.SmaaRuns >= 25), "SMAA ran in the menu pictures (" + string.Join(", ", looks.Skip(1).Take(4).Select(l => l.SmaaRuns.ToString()).ToArray()) + " of 30 frames)"
                  + "; plugin: " + Smaa.Status);
            for (int k = 1; k <= 4; k++)
                Check(Math.Abs(looks[k].Mean / Math.Max(0.001, own.Mean) - 1.0) < 0.005 && BlockDifference(looks[k], own) < 1.0 && Alike(looks[k], own) > 0.99,
                      plan[k].Name + " keeps the game's picture: " + vs(k));
            Check(looks[3].Detail < own.Detail * 0.995,
                  "SMAA smooths edges: fine detail " + string.Join(" -> ", looks.Take(5).Select(l => l.Detail.ToString("0.0")).ToArray()) + " (the game's own, Low, Medium, High, Ultra)");
            for (int k = 5; k <= 7; k++)
                Check(Math.Abs(looks[k].Mean / Math.Max(0.001, own.Mean) - 1.0) < 0.01 && BlockDifference(looks[k], own) < 2.0 && Alike(looks[k], own) > 0.97,
                      plan[k].Name + " keeps the game's picture: " + vs(k));
            Check(looks[5].Presented >= 25 && looks[6].Presented >= 25 && looks[7].Presented >= 25,
                  "render scale: the bigger picture is put on the screen every frame (" + looks[5].Presented + ", " + looks[6].Presented + ", " + looks[7].Presented + " of 30)");
            Check(sizeOk, "render scale: between frames the menu camera draws to the screen at the screen's size, so the game's mouse and screen positions are unchanged" + (sizeOk ? "" : " - " + sizeNote));
            Check(pathOk, "SMAA and render scale leave the menu camera drawing as the game made it (" + Describe(game) + ")" + (pathOk ? "" : " - " + pathNote));
            Check(Math.Abs(looks[10].Mean / Math.Max(0.001, looks[9].Mean) - 1.0) < 0.01 && BlockDifference(looks[10], looks[9]) < 2.0 && Alike(looks[10], looks[9]) > 0.97,
                  "TAA + render scale 150% keeps TAA's picture: " + Pct(looks[10].Mean, looks[9].Mean) + ", differs by " + BlockDifference(looks[10], looks[9]).ToString("0.00")
                  + ", alike " + Alike(looks[10], looks[9]).ToString("0.000"));
            double halfDiff = BlockDifference(looks[12], looks[11], looks[11].W / 2 - 8);
            double halfAlike = Alike(looks[12], looks[11], looks[11].W / 2 - 8);
            Check(halfDiff < 2.0 && halfAlike > 0.97 && looks[12].Presented >= 25,
                  "render scale on a camera drawing half the screen (as in split screen) puts its picture in that half, the right way up: differs by " + halfDiff.ToString("0.00")
                  + ", alike " + halfAlike.ToString("0.000") + (RenderScale.Fallbacks > 0 ? " (" + RenderScale.Fallbacks + " frames drawn the simple way)" : ""));
            // 1.9.24: TAA, FXAA and SMAA together - each keeps the picture of the anti-aliasing under it, and smooths more
            Func<int, int, string> on = (k, b) => Pct(looks[k].Mean, looks[b].Mean) + ", differs by " + BlockDifference(looks[k], looks[b]).ToString("0.00") + ", alike " + Alike(looks[k], looks[b]).ToString("0.000")
                                                  + ", fine detail " + looks[b].Detail.ToString("0.0") + " -> " + looks[k].Detail.ToString("0.0");
            foreach (var pair in new[] { new[] { 14, 9 }, new[] { 15, 9 }, new[] { 16, 13 }, new[] { 17, 9 } })
            {
                int k = pair[0], b = pair[1];
                Check(Math.Abs(looks[k].Mean / Math.Max(0.001, looks[b].Mean) - 1.0) < 0.005 && BlockDifference(looks[k], looks[b]) < 1.0 && Alike(looks[k], looks[b]) > 0.99
                      && looks[k].Detail < looks[b].Detail,
                      plan[k].Name + " keeps " + plan[b].Name + "'s picture and smooths it more: " + on(k, b));
            }
            Check(looks[14].FxaaRuns >= 25 && looks[17].FxaaRuns >= 25 && looks[15].FxaaRuns == 0 && looks[16].FxaaRuns == 0,
                  "FXAA on top of TAA ran when both were on (" + looks[14].FxaaRuns + ", " + looks[17].FxaaRuns + " of 30 frames) and only then");
            Check(game.rect == rect0 && game.targetTexture == null, "menu camera back as it was (" + Describe(game) + ", rect " + game.rect + ")");
            _gfxDone = true;
        }

        static string Pct(double a, double b) { return ((a / Math.Max(0.001, b) - 1.0) * 100.0).ToString("+0.0;-0.0") + "%"; }

        class Look { public string Name; public double Detail, Mean; public float Fps; public byte[] Grey; public int W, H; public int Presented, SmaaRuns, FxaaRuns; }

        // ---------------- in a match ----------------
        static IEnumerator MapTests()
        {
            Camera game = Camera.allCameras.FirstOrDefault(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null);
            string map = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Say("map: " + map + "; game camera as made: " + Describe(game) + "; its scripts in order: "
                + string.Join(", ", game.GetComponents<MonoBehaviour>().Select(m => m.GetType().Name + (m.enabled ? "" : " (off)")).ToArray()));
            int savedVsync = QualitySettings.vSyncCount, savedFps = Application.targetFrameRate;
            // 1.9.26: first let the game camera come to rest in normal time. With time stopped it still creeps (its
            // smoothing gets a tiny time step), so a camera still turning when time stops moves between the pictures.
            {
                float t0 = Time.realtimeSinceStartup, steadySince = -1f;
                Vector3 p0 = game.transform.position; Quaternion r0 = game.transform.rotation;
                while (Time.realtimeSinceStartup - t0 < 10f)
                {
                    float w = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - w < 0.25f) yield return null;
                    bool still = (game.transform.position - p0).sqrMagnitude < 1e-6f && Quaternion.Angle(game.transform.rotation, r0) < 0.01f;
                    p0 = game.transform.position; r0 = game.transform.rotation;
                    if (!still) steadySince = -1f;
                    else if (steadySince < 0f) steadySince = Time.realtimeSinceStartup;
                    else if (Time.realtimeSinceStartup - steadySince >= 1f) break;
                }
                Say("the game camera " + (steadySince >= 0f ? "came to rest" : "was still moving") + " after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
            }
            float savedScale = Time.timeScale;
            Time.timeScale = 0f;                         // everything holds still, so the pictures can be compared
            QualitySettings.vSyncCount = 0;
            List<Look> looks = new List<Look>();
            var plan = new[]
            {
                new { Name = "no anti-aliasing", Aa = 0, Sharp = 0.3f, Smaa = 0, Scale = 100, Fxaa = 0 },        // 0
                new { Name = "FXAA High", Aa = 4, Sharp = 0.3f, Smaa = 0, Scale = 100, Fxaa = 0 },               // 1
                new { Name = "TAA, sharpness 0", Aa = 6, Sharp = 0f, Smaa = 0, Scale = 100, Fxaa = 0 },          // 2
                new { Name = "TAA, sharpness 0.3", Aa = 6, Sharp = 0.3f, Smaa = 0, Scale = 100, Fxaa = 0 },      // 3
                new { Name = "TAA, sharpness 3", Aa = 6, Sharp = 3f, Smaa = 0, Scale = 100, Fxaa = 0 },          // 4
                new { Name = "SMAA Low", Aa = 0, Sharp = 0.3f, Smaa = 1, Scale = 100, Fxaa = 0 },                // 5
                new { Name = "SMAA High", Aa = 0, Sharp = 0.3f, Smaa = 3, Scale = 100, Fxaa = 0 },               // 6
                new { Name = "SMAA Ultra", Aa = 0, Sharp = 0.3f, Smaa = 4, Scale = 100, Fxaa = 0 },              // 7
                new { Name = "render scale 150%", Aa = 0, Sharp = 0.3f, Smaa = 0, Scale = 150, Fxaa = 0 },       // 8
                new { Name = "render scale 200%", Aa = 0, Sharp = 0.3f, Smaa = 0, Scale = 200, Fxaa = 0 },       // 9
                new { Name = "render scale 200% + SMAA High", Aa = 0, Sharp = 0.3f, Smaa = 3, Scale = 200, Fxaa = 0 }, // 10
                new { Name = "TAA + render scale 150%", Aa = 6, Sharp = 0.3f, Smaa = 0, Scale = 150, Fxaa = 0 }, // 11
                new { Name = "no anti-aliasing again", Aa = 0, Sharp = 0.3f, Smaa = 0, Scale = 100, Fxaa = 0 },  // 12
                new { Name = "TAA + FXAA High", Aa = 6, Sharp = 0.3f, Smaa = 0, Scale = 100, Fxaa = 4 },           // 13
                new { Name = "TAA + SMAA High", Aa = 6, Sharp = 0.3f, Smaa = 3, Scale = 100, Fxaa = 0 },           // 14
                new { Name = "FXAA High + SMAA High", Aa = 4, Sharp = 0.3f, Smaa = 3, Scale = 100, Fxaa = 0 },     // 15
                new { Name = "TAA + FXAA High + SMAA High", Aa = 6, Sharp = 0.3f, Smaa = 3, Scale = 100, Fxaa = 4 }, // 16
            };
            // the match's opening fade can still be running when it starts playing: wait until two pictures a second apart agree
            MapBanner.Hide();      // 1.9.26: a custom map's name fades out by itself 9 s in, in the middle of the pictures
            PostFx.TestAntiAliasing = 0; PostFx.TestSharpen = 0.3f; PostFx.TestFxaa = 0; Smaa.TestLevel = 0; RenderScale.TestPercent = 100;
            PostFx.ApplyAll();
            {
                Look before = null; float waited0 = Time.realtimeSinceStartup; bool settled = false;
                while (Time.realtimeSinceStartup - waited0 < 20f)
                {
                    float w0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - w0 < 1f) yield return null;
                    Texture2D t = null;
                    yield return Grab(new Rect(0, 0, Screen.width, Screen.height), x => t = x);
                    Look now = Measure(t);
                    UnityEngine.Object.Destroy(t);
                    if (before != null && Math.Abs(now.Mean / Math.Max(0.001, before.Mean) - 1.0) < 0.002 && BlockDifference(now, before) < 0.5) { settled = true; break; }
                    before = now;
                }
                Say("the match picture " + (settled ? "settled after " : "was still changing after ") + (Time.realtimeSinceStartup - waited0).ToString("0.0") + " s");
            }
            for (int k = 0; k < plan.Length; k++)
            {
                var p = plan[k];
                if (p.Smaa > 0) yield return SmaaReady(p.Smaa);
                PostFx.TestAntiAliasing = p.Aa; PostFx.TestSharpen = p.Sharp; PostFx.TestFxaa = p.Fxaa;
                Smaa.TestLevel = p.Smaa; RenderScale.TestPercent = p.Scale;
                Application.targetFrameRate = -1;
                PostFx.ApplyAll();
                for (int i = 0; i < 40; i++) yield return null;          // TAA settles
                int presented0 = RenderScale.Presented + RenderScale.PartsShown, smaa0 = Smaa.Runs;
                float t0 = Time.realtimeSinceStartup; int frames = 0;
                while (Time.realtimeSinceStartup - t0 < 1.5f) { frames++; yield return null; }
                float fps = frames / (Time.realtimeSinceStartup - t0);
                int presented = RenderScale.Presented + RenderScale.PartsShown - presented0, smaaRuns = Smaa.Runs - smaa0;
                Texture2D tex = null;
                yield return Grab(new Rect(0, 0, Screen.width, Screen.height), t => tex = t);
                Look l = Measure(tex);
                l.Name = p.Name; l.Fps = fps;
                l.Presented = frames > 0 ? presented * 100 / frames : 0; l.SmaaRuns = frames > 0 ? smaaRuns * 100 / frames : 0;   // % of frames
                looks.Add(l);
                SavePng(tex, "graphics " + (k + 1) + " " + p.Name.Replace(",", "").Replace("+", "and").Replace("%", ""));
                Say(p.Name + ": fine detail " + l.Detail.ToString("0.0") + ", brightness " + l.Mean.ToString("0.00") + ", " + fps.ToString("0") + " FPS (" + Describe(game) + ")"
                    + (p.Scale != 100 ? "; drawn at " + RenderScale.LastSize + ", on the screen in " + l.Presented + "% of frames" : "")
                    + (p.Smaa > 0 ? "; SMAA in " + l.SmaaRuns + "% of frames" : "")
                    + (CameraFinish.LastProblem != null ? "; problem: " + CameraFinish.LastProblem : ""));
                CameraFinish.LastProblem = null;
                UnityEngine.Object.Destroy(tex);
            }
            Time.timeScale = savedScale;
            QualitySettings.vSyncCount = savedVsync;
            Application.targetFrameRate = savedFps;
            PostFx.TestAntiAliasing = -1; PostFx.TestSharpen = -1f; PostFx.TestFxaa = -1;
            Smaa.TestLevel = -1; RenderScale.TestPercent = 0;
            PostFx.ApplyAll();

            Look none = looks[0], fxaa = looks[1], taa0 = looks[2], taa = looks[3], taa3 = looks[4];
            Func<Look, Look, string> pct = (a, b) => ((a.Detail / b.Detail - 1.0) * 100.0).ToString("+0;-0") + "%";
            Func<int, Look, string> vs = (k, b) => Pct(looks[k].Mean, b.Mean) + " brighter, differs by " + BlockDifference(looks[k], b).ToString("0.00") + " of 255, alike " + Alike(looks[k], b).ToString("0.000");
            Check(Math.Abs(looks[12].Mean / Math.Max(0.001, none.Mean) - 1.0) < 0.005 && BlockDifference(looks[12], none) < 1.0, "the match held still for the pictures (no anti-aliasing again: " + vs(12, none) + ")");
            Check(fxaa.Detail < none.Detail * 0.97, "FXAA smooths the picture (fine detail " + pct(fxaa, none) + " against no anti-aliasing)");
            Check(taa.Detail < none.Detail * 0.97, "TAA smooths the picture (" + pct(taa, none) + ")");
            Check(taa3.Detail > taa.Detail * 1.02 && taa.Detail > taa0.Detail * 1.005, "TAA Sharpness works: 0 -> 0.3 -> 3 gives " + taa0.Detail.ToString("0.0") + " -> " + taa.Detail.ToString("0.0") + " -> " + taa3.Detail.ToString("0.0"));
            // the paused match still moves a little (the "again" picture): each must be about as close as that
            double stillDiff = BlockDifference(looks[12], none), stillAlike = Alike(looks[12], none);
            Say("the match by itself: the picture again differs by " + stillDiff.ToString("0.00") + ", alike " + stillAlike.ToString("0.000"));
            for (int k = 5; k <= 7; k++)
                Check(looks[k].SmaaRuns >= 90 && Math.Abs(looks[k].Mean / Math.Max(0.001, none.Mean) - 1.0) < 0.005 && BlockDifference(looks[k], none) < stillDiff + 0.5 && Alike(looks[k], none) > stillAlike - 0.01,
                      plan[k].Name + " keeps the game's picture in the match: " + vs(k, none) + " (SMAA in " + looks[k].SmaaRuns + "% of frames)");
            Check(looks[6].Detail < none.Detail * 0.99, "SMAA smooths the match picture: fine detail Low " + pct(looks[5], none) + ", High " + pct(looks[6], none) + ", Ultra " + pct(looks[7], none) + " against no anti-aliasing");
            for (int k = 8; k <= 10; k++)
                Check(looks[k].Presented >= 90 && Math.Abs(looks[k].Mean / Math.Max(0.001, none.Mean) - 1.0) < 0.01 && BlockDifference(looks[k], none) < stillDiff + 2.0 && Alike(looks[k], none) > stillAlike - 0.03,
                      plan[k].Name + " keeps the game's picture in the match: " + vs(k, none) + " (on the screen in " + looks[k].Presented + "% of frames)");
            Check(Math.Abs(looks[11].Mean / Math.Max(0.001, taa.Mean) - 1.0) < 0.01 && BlockDifference(looks[11], taa) < stillDiff + 2.0 && Alike(looks[11], taa) > stillAlike - 0.03,
                  "TAA + render scale 150% keeps TAA's picture in the match: " + vs(11, taa));
            foreach (var pair in new[] { new[] { 13, 3 }, new[] { 14, 3 }, new[] { 15, 1 }, new[] { 16, 3 } })
            {
                int k = pair[0], b = pair[1];
                Check(Math.Abs(looks[k].Mean / Math.Max(0.001, looks[b].Mean) - 1.0) < 0.005 && BlockDifference(looks[k], looks[b]) < stillDiff + 0.5 && Alike(looks[k], looks[b]) > stillAlike - 0.01
                      && looks[k].Detail < looks[b].Detail,
                      plan[k].Name + " keeps " + plan[b].Name + "'s picture in the match and smooths it more: " + vs(k, looks[b]) + ", fine detail " + pct(looks[k], looks[b]));
            }
            Check(game.targetTexture == null && game.actualRenderingPath == RenderingPath.DeferredShading, "the game camera draws as the game made it again (" + Describe(game) + ")");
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
            double middle;
            Brightness(px, l.W, l.H, out l.Mean, out middle);
            return l;
        }

        /// <summary>Average difference of 8x8 blocks (edges aside, how differently two pictures are lit), left of maxX.</summary>
        static double BlockDifference(Look a, Look b, int maxX = int.MaxValue)
        {
            if (a.W != b.W || a.H != b.H) return 255;
            double total = 0; int blocks = 0;
            for (int by = 0; by + 8 <= a.H; by += 8)
                for (int bx = 0; bx + 8 <= Math.Min(a.W, maxX); bx += 8)
                {
                    int sa = 0, sb = 0;
                    for (int y = by; y < by + 8; y++)
                        for (int x = bx; x < bx + 8; x++) { sa += a.Grey[y * a.W + x]; sb += b.Grey[y * a.W + x]; }
                    total += Math.Abs(sa - sb) / 64.0; blocks++;
                }
            return blocks == 0 ? 255 : total / blocks;
        }

        /// <summary>How alike two pictures are, 4x4 block by block (correlation: 1 the same; a picture upside down, moved or
        /// in the wrong place scores far lower), left of maxX.</summary>
        static double Alike(Look a, Look b, int maxX = int.MaxValue)
        {
            if (a.W != b.W || a.H != b.H) return 0;
            double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0; int n = 0;
            for (int by = 0; by + 4 <= a.H; by += 4)
                for (int bx = 0; bx + 4 <= Math.Min(a.W, maxX); bx += 4)
                {
                    double va = 0, vb = 0;
                    for (int y = by; y < by + 4; y++)
                        for (int x = bx; x < bx + 4; x++) { va += a.Grey[y * a.W + x]; vb += b.Grey[y * a.W + x]; }
                    sa += va; sb += vb; saa += va * va; sbb += vb * vb; sab += va * vb; n++;
                }
            if (n < 2) return 0;
            double ca = saa - sa * sa / n, cb = sbb - sb * sb / n;
            return ca <= 0 || cb <= 0 ? 0 : (sab - sa * sb / n) / Math.Sqrt(ca * cb);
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
