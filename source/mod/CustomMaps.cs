// Decksplash Revived - builds the extra maps (MapDesigns.cs) inside one of the game's own map scenes.
// The base scene supplies lighting, sky, water, sound, materials, props, boost pads and the gameplay
// managers (spawn locator, paint mesh holder, minimap holder); everything of the old arena is switched off.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using DeckSplashRevival.MapGen;
using Bossa.Skateyboard;
using Game.Extensions;
using Game.Multiplayer.Objectives;
using Game.Multiplayer.Spawn;
using FluffyUnderware.Curvy;
using SinglePlayer.Challenges;

namespace DeckSplashRevival
{
    public static class CustomMaps
    {
        public static MapDef Active;
        /// <summary>1.9.25: the map being played, as its name shows in the game (the pause menu shows it).</summary>
        public static string PlayingName;
        public static readonly List<Vector3> BotPoints = new List<Vector3>();
        // 1.9.21: The Strip is no longer the developers' whitebox scene but a finished map of ours (Designs.Strip)
        public static readonly string[] OriginalMaps = { "Beach", "Observatory", "Quadrant", "Plaza" };
        static readonly List<UnityEngine.Object> _generated = new List<UnityEngine.Object>();
        static Dictionary<string, Material> _matIndex;
        static Mesh _postMesh;
        static MapLibrary _lib;
        static List<MapInfo> _registeredList;
        static int _registeredCount = -1, _buildCount;
        public static int BuildCount { get { return _buildCount; } }
        /// <summary>Props laid on a slope in the last build (The Strip's boosts).</summary>
        public static int Tilted;

        public static List<string> Names { get { return Designs.All.Select(m => m.Name).ToList(); } }

        // ---------------- registration in the game's map library ----------------
        public static void Register(object libObj)
        {
            MapLibrary lib = libObj as MapLibrary;
            if (lib == null) return;
            if (ReferenceEquals(lib, _lib) && _registeredList != null && _registeredList.Count == _registeredCount) return;
            _lib = lib;
            try
            {
                List<MapInfo> turf = R.Get<List<MapInfo>>(lib, "_turfwarsMaps");
                if (turf == null) return;
                _registeredList = turf;
                foreach (MapDef d in Designs.All)
                {
                    MapInfo baseInfo = turf.FirstOrDefault(mi => mi != null && mi.MapName == d.Base);
                    MapInfo existing = turf.FirstOrDefault(mi => mi != null && mi.MapName == d.Name);
                    if (existing != null)
                    {
                        // a map the developers left unfinished (The Strip): it now loads the base scene and gets built there
                        if (baseInfo != null && !existing.SubScenes.SequenceEqual(baseInfo.SubScenes))
                        {
                            Log.Info("Map " + d.Name + ": the unfinished scene (" + string.Join(", ", existing.SubScenes.ToArray()) + ") is replaced by the finished map on the " + d.Base + " scene");
                            R.Set(existing, "_subScenes", new List<string>(baseInfo.SubScenes));
                            R.Set(existing, "_logicScene", baseInfo.LogicScene);
                            R.Set(existing, "_mapType", baseInfo.MapType);
                        }
                        continue;
                    }
                    if (baseInfo == null) { Log.Warn("Custom map " + d.Name + ": base map " + d.Base + " is missing"); continue; }
                    MapInfo info = new MapInfo();
                    R.Set(info, "_mapName", d.Name);
                    R.Set(info, "_mapType", baseInfo.MapType);
                    R.Set(info, "_subScenes", new List<string>(baseInfo.SubScenes));
                    R.Set(info, "_logicScene", baseInfo.LogicScene);
                    turf.Add(info);
                }
                _registeredCount = turf.Count;
            }
            catch (Exception e) { Log.Exception("register custom maps", e); }
        }

        // ---------------- called right after the map scene has loaded ----------------
        public static void OnMapLoaded()
        {
            string map = null;
            try { map = Networking.Setup.PhotonRoomCustomPropertiesExtensions.GetMap(); } catch (Exception e) { Log.Exception("read map name", e); }
            PlayingName = map;
            Active = null;
            BotPoints.Clear();
            FreeGenerated();
            MapDef d = Designs.Find(map);
            if (d == null) return;
            float t0 = Time.realtimeSinceStartup;
            try
            {
                Build(d);
                Active = d;
                _buildCount++;
                Log.Info("Built custom map '" + d.Name + "' on the " + d.Base + " scene in " + Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000) + " ms");
            }
            catch (Exception e) { Log.Exception("build custom map " + d.Name, e); }
        }

        // ---------------- Free Skate ----------------
        /// <summary>Adds the new maps to the Free Skate list (main menu > Free Skate).</summary>
        public static void AddFreeSkateLevels(object levelDataObj)
        {
            SinglePlayerLevelData data = levelDataObj as SinglePlayerLevelData;
            if (data == null) return;
            SingleLevelData[] levels = R.Get<SingleLevelData[]>(data, "_levelData");
            if (levels == null) return;
            List<SingleLevelData> free = levels.Where(l => l != null && (int)l.TutorialCategory == 2).ToList();
            if (free.Count == 0) return;                      // the challenge list has no free skate entries
            MapLibrary lib = _lib ?? Resources.Load<MapLibrary>("Data/MapLibrary");
            if (lib == null) return;
            List<SingleLevelData> added = new List<SingleLevelData>();
            foreach (MapDef d in Designs.All)
            {
                if (levels.Any(l => l != null && l.ReadableName == d.Name)) continue;
                MapInfo info = null;
                try { info = lib.GetMapInfo(d.Base); } catch { }
                string scene = info != null ? info.SubScenes.FirstOrDefault() : null;
                if (Util.Blank(scene)) continue;
                SingleLevelData tpl = free.FirstOrDefault(l => l.Scene == scene) ?? free[0];
                SingleLevelData n = new SingleLevelData();
                R.Set(n, "_readableName", d.Name);
                R.Set(n, "_scene", scene);
                R.Set(n, "_tutorialCategory", R.Get<object>(tpl, "_tutorialCategory"));
                R.Set(n, "_hints", new[] { "Practice your tricks and combos at " + d.Name + ": " + char.ToLowerInvariant(d.Blurb[0]) + d.Blurb.Substring(1) + "!" });
                R.Set(n, "_isPaintable", true);
                R.Set(n, "_objective", R.Get<object>(tpl, "_objective"));
                R.Set(n, "_respawnOnLanding", tpl.RespawnOnLanding);
                R.Set(n, "_loadingScreen", info.MapType);
                added.Add(n);
            }
            if (added.Count == 0) return;
            R.Set(data, "_levelData", levels.Concat(added).ToArray());
            Log.Info("Free Skate: added " + string.Join(", ", added.Select(a => a.ReadableName).ToArray()));
        }

        /// <summary>Free Skate scene loaded (and made active): build the map if a new one was picked.</summary>
        public static void OnFreeSkateLoaded(object transientData)
        {
            string name = null;
            try
            {
                object logic = R.Get<object>(transientData, "Logic");
                SingleLevelData level = logic != null ? R.Get<SingleLevelData>(logic, "Data") : null;
                name = level != null ? level.ReadableName : null;
            }
            catch (Exception e) { Log.Exception("free skate level", e); }
            PlayingName = name;
            Active = null;
            BotPoints.Clear();
            FreeGenerated();
            MapDef d = Designs.Find(name);
            if (d == null) return;
            float t0 = Time.realtimeSinceStartup;
            try
            {
                Build(d);
                Active = d;
                _buildCount++;
                Log.Info("Built custom map '" + d.Name + "' for Free Skate in " + Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000) + " ms");
            }
            catch (Exception e) { Log.Exception("build custom map " + d.Name, e); }
        }

        /// <summary>Match countdown: show the map's name.</summary>
        public static void OnCountdown()
        {
            if (Active != null) MapBanner.Show(Active.Name, Active.Blurb);
        }

        static void FreeGenerated()
        {
            foreach (UnityEngine.Object o in _generated) if (o != null) UnityEngine.Object.Destroy(o);
            _generated.Clear();
            _matIndex = null;
            _postMesh = null;
            MapTextures.ReleaseSets();      // 1.9.22: a map's texture sets go with it (a 32-bit game should not keep them all)
        }

        // ---------------- scene helpers ----------------
        sealed class Node { public string Path; public Transform T; }

        static Scene FindBaseScene(MapDef d)
        {
            MapLibrary lib = _lib ?? Resources.Load<MapLibrary>("Data/MapLibrary");
            string sceneName = null;
            try { MapInfo info = lib != null ? lib.GetMapInfo(d.Base) : null; if (info != null) sceneName = info.SubScenes.FirstOrDefault(); } catch { }
            Scene active = SceneManager.GetActiveScene();
            if (!Util.Blank(sceneName))
            {
                if (active.IsValid() && active.name == sceneName) return active;      // LoadMap makes the map scene active
                Scene s = SceneManager.GetSceneByName(sceneName);
                if (s.IsValid() && s.isLoaded) return s;
                Log.Warn("Custom map " + d.Name + ": scene " + sceneName + " is not loaded; using " + active.name);
            }
            return active;
        }

        static List<Node> AllNodes(Scene s)
        {
            List<Node> list = new List<Node>();
            foreach (GameObject root in s.GetRootGameObjects()) Walk(root.transform, null, list);
            return list;
        }

        static void Walk(Transform t, string prefix, List<Node> list)
        {
            string p = prefix == null ? t.name : prefix + "/" + t.name;
            list.Add(new Node { Path = p, T = t });
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), p, list);
        }

        static bool Matches(string path, string entry)
        {
            if (entry.StartsWith("=")) { string e = entry.Substring(1); return path == e || path.StartsWith(e + "/"); }
            return path.StartsWith(entry);
        }

        // ---------------- build ----------------
        static void Build(MapDef d)
        {
            Geo g = d.Geometry;
            Scene scene = FindBaseScene(d);
            List<Node> nodes = AllNodes(scene);

            // templates first (some live under objects that are switched off below)
            Dictionary<string, Transform> templates = new Dictionary<string, Transform>();
            foreach (KeyValuePair<string, string> kv in d.Templates)
            {
                Node n = nodes.FirstOrDefault(x => x.Path == kv.Value);
                if (n != null) templates[kv.Key] = n.T;
                else Log.Warn("Custom map " + d.Name + ": prop template '" + kv.Value + "' not found");
            }

            // switch off the old arena
            HashSet<Transform> kept = new HashSet<Transform>();
            int hidden = 0;
            foreach (Node n in nodes)
            {
                if (d.Keep.Any(k => Matches(n.Path, k))) kept.Add(n.T);
                if (d.Hide.Any(h => Matches(n.Path, h)) && n.T.gameObject.activeSelf) { n.T.gameObject.SetActive(false); hidden++; }
            }

            GameObject root = new GameObject("DSR_" + d.Name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;

            // trees and rocks go as a whole: no leaves left floating when the clear pass removes a trunk
            HashSet<Transform> units = new HashSet<Transform>();
            foreach (Node n in nodes)
            {
                int slash = n.Path.LastIndexOf('/');
                if (slash > 0 && d.Whole.Contains(n.Path.Substring(0, slash))) units.Add(n.T);
            }
            int cleared = ClearVolume(d, scene, kept, units);
            IndexMaterials(scene);

            // geometry
            int meshes = 0;
            foreach (KeyValuePair<string, Batch> kv in g.Solid) meshes += AddBatch(d, root.transform, kv.Key, kv.Value, true);
            foreach (KeyValuePair<string, Batch> kv in g.Decor) meshes += AddBatch(d, root.transform, kv.Key, kv.Value, false);
            if (g.Blockers.T.Count > 0) AddBlockers(root.transform, g.Blockers);

            // rails, boosts, props
            Tilted = 0;
            int rails = 0;
            foreach (RailDef r in g.Rails) { try { AddRail(d, root.transform, r, rails); rails++; } catch (Exception e) { Log.Exception("rail", e); } }
            int props = 0;
            foreach (PropDef p in g.Boosts.Concat(g.Props))
            {
                Transform tpl;
                if (!templates.TryGetValue(p.Template, out tpl) || tpl == null) continue;
                try { Clone(tpl, root.transform, p); props++; } catch (Exception e) { Log.Exception("prop " + p.Template, e); }
            }

            // gameplay hookups
            PlaceSpawns(d, g);
            PlaceLandingZone(g);
            AddKillZones(root.transform, g);
            SetupPaintMesh(root.transform, g);
            SetupMinimap(g);
            ApplyLighting(d, scene);
            Log.Info("Custom map '" + d.Name + "': hid " + hidden + " objects, cleared " + cleared + " parts, " + meshes + " meshes, " + rails + " rails, " + props + " props/boosts, " + g.Spawns.Count + " spawns, " + g.Kill.Count + " out-of-bounds zones");
        }

        /// <summary>1.9: a map can change the base scene's sun, ambient light and fog (the Moon). These settings belong to
        /// the map scene, so they go when it unloads.</summary>
        static void ApplyLighting(MapDef d, Scene scene)
        {
            if (d.Ambient == null && d.SunColor == null && d.SunIntensity < 0 && !d.NoFog && !d.NoSkybox) return;
            try
            {
                if (d.NoFog) RenderSettings.fog = false;
                if (d.NoSkybox) RenderSettings.skybox = null;
                if (d.Ambient != null)
                {
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(d.Ambient[0], d.Ambient[1], d.Ambient[2]);
                    RenderSettings.ambientIntensity = 1f;
                }
                int suns = 0;
                foreach (GameObject r in scene.GetRootGameObjects())
                    foreach (Light l in r.GetComponentsInChildren<Light>(true))
                    {
                        if (l.type != LightType.Directional) continue;
                        if (l.shadows == LightShadows.None) { l.intensity *= 0.35f; continue; }      // fill lights: keep the shadows deep
                        if (d.SunColor != null) l.color = new Color(d.SunColor[0], d.SunColor[1], d.SunColor[2]);
                        if (d.SunIntensity >= 0) l.intensity = d.SunIntensity;
                        suns++;
                    }
                DynamicGI.UpdateEnvironment();
                Log.Info("Custom map '" + d.Name + "': lighting set (" + suns + " sun light(s))");
            }
            catch (Exception e) { Log.Exception("custom map lighting", e); }
        }

        static int ClearVolume(MapDef d, Scene scene, HashSet<Transform> kept, HashSet<Transform> units)
        {
            HashSet<Transform> cutUnits = new HashSet<Transform>();
            Action<Transform> noteUnit = t =>
            {
                for (Transform p = t; p != null; p = p.parent) if (units.Contains(p)) { cutUnits.Add(p); return; }
            };
            float y0 = d.ClearY0 + d.FloorY, y1 = d.ClearY1 + d.FloorY;
            Vector2 c = new Vector2(d.OffsetX, d.OffsetZ);
            int count = 0;
            Func<Bounds, bool> inside = b =>
            {
                if (b.max.y <= y0 || b.min.y >= y1) return false;
                if (d.ClearRadius > 0)
                {
                    float qx = Mathf.Clamp(c.x, b.min.x, b.max.x), qz = Mathf.Clamp(c.y, b.min.z, b.max.z);
                    return (qx - c.x) * (qx - c.x) + (qz - c.y) * (qz - c.y) < d.ClearRadius * d.ClearRadius;
                }
                return b.max.x > d.ClearX0 + d.OffsetX && b.min.x < d.ClearX1 + d.OffsetX && b.max.z > d.ClearZ0 + d.OffsetZ && b.min.z < d.ClearZ1 + d.OffsetZ;
            };
            Func<Transform, bool> isKept = t =>
            {
                for (Transform p = t; p != null; p = p.parent) if (kept.Contains(p)) return true;
                return false;
            };
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.StartsWith("DSR_")) continue;
                foreach (Renderer rend in r.GetComponentsInChildren<Renderer>(false))
                {
                    if (!rend.enabled || isKept(rend.transform)) continue;
                    if (inside(rend.bounds)) { rend.enabled = false; count++; noteUnit(rend.transform); }
                }
                foreach (Collider col in r.GetComponentsInChildren<Collider>(false))
                {
                    if (!col.enabled || isKept(col.transform)) continue;
                    if (inside(col.bounds)) { col.enabled = false; count++; noteUnit(col.transform); }
                }
            }
            foreach (Transform u in cutUnits) { u.gameObject.SetActive(false); count++; }
            return count;
        }

        // ---------------- materials ----------------
        // The base scene's own renderers come first so a same-named material from another loaded scene never wins.
        static void IndexMaterials(Scene scene)
        {
            _matIndex = new Dictionary<string, Material>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name.StartsWith("DSR_")) continue;
                foreach (Renderer rend in r.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in rend.sharedMaterials)
                        if (m != null && !Util.Blank(m.name) && !_matIndex.ContainsKey(m.name)) _matIndex[m.name] = m;
            }
        }

        static Material FindMaterial(string name)
        {
            if (_matIndex == null) _matIndex = new Dictionary<string, Material>();
            Material found;
            if (_matIndex.TryGetValue(name, out found) && found != null) return found;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                if (m != null && m.name == name) { _matIndex[name] = m; return m; }
            return null;
        }

        static Material SlotMaterial(MapDef d, string slot, out Vector2 uvScale)
        {
            SlotDef sd;
            d.Slots.TryGetValue(slot, out sd);
            Material m = sd != null && sd.Plain ? MapTextures.Plain(sd, _generated)
                       : sd != null && sd.Set != null ? MapTextures.Pbr(sd, _generated)
                       : sd != null && sd.Glass > 0 ? MapTextures.Glass(sd, _generated)
                       : sd != null ? FindMaterial(sd.Material) : null;
            if (m != null && sd != null && sd.Set == null && !sd.Plain && sd.Glass <= 0 && !Util.Blank(sd.Tex)) m = MapTextures.Retextured(m, sd, _generated);
            if (m == null)
            {
                Log.Warn("Custom map " + d.Name + ": material for slot '" + slot + "' (" + (sd != null ? sd.Material : "?") + ") not loaded, using a plain one");
                m = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
                m.color = new Color(0.75f, 0.72f, 0.66f);
                _generated.Add(m);
            }
            float mpr = sd != null && sd.Mpr > 0 ? sd.Mpr : 4f;
            Vector2 ms = Vector2.one;
            try { if (m.HasProperty("_MainTex")) ms = m.GetTextureScale("_MainTex"); } catch { }
            if (Mathf.Abs(ms.x) < 1e-4f) ms.x = 1; if (Mathf.Abs(ms.y) < 1e-4f) ms.y = 1;
            uvScale = new Vector2(1f / (mpr * ms.x), 1f / (mpr * ms.y));
            return m;
        }

        // ---------------- meshes ----------------
        static Vector3 U(V3 v) { return new Vector3(v.x, v.y, v.z); }

        static int AddBatch(MapDef d, Transform root, string slot, Batch b, bool solid)
        {
            if (b.T.Count == 0) return 0;
            Vector2 uvScale;
            Material mat = SlotMaterial(d, slot, out uvScale);
            int made = 0;
            const int maxTris = 19000;
            int triCount = b.T.Count / 3;
            for (int start = 0; start < triCount; start += maxTris)
            {
                int n = Math.Min(maxTris, triCount - start);
                Mesh mesh = MakeMesh(b, start, n, uvScale, true);
                mesh.name = "DSR_" + slot + "_" + made;
                GameObject go = new GameObject("DSR_" + slot + (solid ? "" : "_decor") + (made > 0 ? "_" + made : ""));
                go.transform.SetParent(root, false);
                go.layer = 0;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.receiveShadows = true;
                SlotDef sdef;
                bool noShadow = d.Slots.TryGetValue(slot, out sdef) && sdef != null && (sdef.NoShadow || sdef.Plain);
                mr.shadowCastingMode = (solid || d.DecorShadows) && !noShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (sdef != null && sdef.Plain) { mr.receiveShadows = false; mr.useLightProbes = false; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
                if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                made++;
            }
            return made;
        }

        static Mesh MakeMesh(Batch b, int triStart, int triCount, Vector2 uvScale, bool tangents)
        {
            int nv = triCount * 3;
            Vector3[] pos = new Vector3[nv], nrm = new Vector3[nv];
            Vector2[] uv = new Vector2[nv];
            int[] tri = new int[nv];
            for (int i = 0; i < nv; i++)
            {
                int src = b.T[triStart * 3 + i];
                pos[i] = U(b.P[src]);
                nrm[i] = U(b.N[src]);
                uv[i] = new Vector2(b.UV[src].x * uvScale.x, b.UV[src].y * uvScale.y);
                tri[i] = i;
            }
            Mesh m = new Mesh();
            m.vertices = pos;
            m.normals = nrm;
            m.uv = uv;
            if (tangents) m.tangents = Tangents(pos, nrm, uv);
            m.triangles = tri;
            m.RecalculateBounds();
            _generated.Add(m);
            return m;
        }

        static Vector4[] Tangents(Vector3[] p, Vector3[] n, Vector2[] uv)
        {
            Vector4[] t = new Vector4[p.Length];
            for (int i = 0; i + 2 < p.Length; i += 3)
            {
                Vector3 e1 = p[i + 1] - p[i], e2 = p[i + 2] - p[i];
                Vector2 d1 = uv[i + 1] - uv[i], d2 = uv[i + 2] - uv[i];
                float den = d1.x * d2.y - d2.x * d1.y;
                Vector3 tan, bit;
                if (Mathf.Abs(den) < 1e-9f) { tan = e1.normalized; bit = Vector3.Cross(n[i], tan); }
                else { float r = 1f / den; tan = (e1 * d2.y - e2 * d1.y) * r; bit = (e2 * d1.x - e1 * d2.x) * r; }
                for (int k = 0; k < 3; k++)
                {
                    Vector3 nn = n[i + k];
                    Vector3 tt = (tan - nn * Vector3.Dot(nn, tan));
                    if (tt.sqrMagnitude < 1e-12f) tt = Vector3.Cross(nn, Mathf.Abs(nn.y) < 0.9f ? Vector3.up : Vector3.right);
                    tt.Normalize();
                    float w = Vector3.Dot(Vector3.Cross(nn, tt), bit) < 0 ? -1f : 1f;
                    t[i + k] = new Vector4(tt.x, tt.y, tt.z, w);
                }
            }
            return t;
        }

        static void AddBlockers(Transform root, Batch b)
        {
            Mesh m = MakeMesh(b, 0, b.T.Count / 3, Vector2.one, false);
            GameObject go = new GameObject("DSR_blockers");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = m;
        }

        // ---------------- rails ----------------
        static void AddRail(MapDef d, Transform root, RailDef r, int index)
        {
            List<Vector3> pts = r.Pts.Select(U).ToList();
            if (pts.Count < 2) return;
            bool coping = r.Style == "coping", ledge = r.Style == "ledge";
            float visR = coping ? 0.06f : ledge ? 0.035f : 0.055f;
            float colR = coping ? 0.05f : 0.06f;
            int grindLayer = LayerMask.NameToLayer("GrindTrigger");
            if (grindLayer < 0) grindLayer = 10;
            GameObject go = new GameObject("DSR_Rail_" + index);
            go.layer = grindLayer;
            go.transform.SetParent(root, false);

            // grind collider (square tube; non-convex so curved rails stay curved) + trigger + spline
            Mesh col = Tube(pts, colR, 4, false);
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = col;
            CurvySpline spline = CurvySpline.Create();
            spline.gameObject.name = "grind spline";
            spline.gameObject.layer = grindLayer;
            spline.transform.SetParent(go.transform, false);
            spline.UsePooling = false;                                  // our control points die with the map scene
            spline.Interpolation = CurvyInterpolation.CatmullRom;      // the game's rails: Catmull-Rom, auto end tangents,
            spline.AutoEndTangents = true;                              // dynamic orientation, cache density 50
            spline.Orientation = (CurvyOrientation)1;
            spline.CacheDensity = 50;
            spline.Closed = false;
            spline.Add(pts.ToArray());
            spline.SetDirtyAll(true, true);
            spline.Refresh();
            GrindTrigger trig = go.AddComponent<GrindTrigger>();
            R.Set(trig, "_grindSpline", spline);
            R.Set(trig, "_grindColliders", new Collider[] { mc });

            // visible rail
            Vector2 uvs;
            Material mat = SlotMaterial(d, d.RailSlot, out uvs);
            GameObject vis = new GameObject("mesh");
            vis.transform.SetParent(go.transform, false);
            vis.layer = 0;
            Mesh vm = Tube(pts, visR, 10, true);
            vis.AddComponent<MeshFilter>().sharedMesh = vm;
            vis.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (r.Posts)
            {
                Material pm = SlotMaterial(d, d.PostSlot, out uvs);
                float total = 0;
                for (int i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).magnitude;
                int n = Mathf.Max(2, Mathf.RoundToInt(total / r.PostEvery) + 1);
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = Along(pts, Mathf.Min(total - 0.15f, Mathf.Max(0.15f, total * k / (n - 1))));
                    float baseY = float.IsNaN(r.PostBase) ? p.y - 0.6f : r.PostBase;
                    float h = p.y - 0.03f - baseY;
                    if (h < 0.05f) continue;
                    GameObject post = new GameObject("post");
                    post.transform.SetParent(go.transform, false);
                    post.layer = 0;
                    post.transform.position = new Vector3(p.x, baseY, p.z);
                    post.transform.localScale = new Vector3(1, h, 1);
                    post.AddComponent<MeshFilter>().sharedMesh = PostMesh();
                    post.AddComponent<MeshRenderer>().sharedMaterial = pm;
                    CapsuleCollider cc = post.AddComponent<CapsuleCollider>();
                    cc.radius = 0.045f; cc.height = 1f; cc.direction = 1; cc.center = new Vector3(0, 0.5f, 0);
                }
            }
        }

        static Vector3 Along(List<Vector3> pts, float dist)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                float l = (pts[i] - pts[i - 1]).magnitude;
                if (dist <= l || i == pts.Count - 1) return Vector3.Lerp(pts[i - 1], pts[i], l > 0 ? Mathf.Clamp01(dist / l) : 0);
                dist -= l;
            }
            return pts[0];
        }

        static Mesh PostMesh()
        {
            if (_postMesh != null) return _postMesh;
            _postMesh = Tube(new List<Vector3> { Vector3.zero, Vector3.up }, 0.045f, 6, true);
            _postMesh.name = "DSR_post";
            return _postMesh;
        }

        /// <summary>Tube along a polyline. Visual tubes get smooth normals and uvs; collider tubes are square.</summary>
        static Mesh Tube(List<Vector3> pts, float r, int sides, bool visual)
        {
            List<Vector3> v = new List<Vector3>(); List<Vector3> nr = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            float run = 0;
            Vector3 prevA = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = i == 0 ? pts[1] - pts[0] : i == pts.Count - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1];
                dir.Normalize();
                Vector3 a = Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, dir).normalized;
                if (i > 0 && Vector3.Dot(a, prevA) < 0) a = -a;
                prevA = a;
                Vector3 c = Vector3.Cross(dir, a).normalized;
                if (i > 0) run += (pts[i] - pts[i - 1]).magnitude;
                for (int k = 0; k <= sides; k++)
                {
                    float ang = 2 * Mathf.PI * k / sides + (visual ? 0 : Mathf.PI / 4);
                    Vector3 n = a * Mathf.Cos(ang) + c * Mathf.Sin(ang);
                    v.Add(pts[i] + n * r); nr.Add(n); uv.Add(new Vector2((float)k / sides, run));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int i0 = i * ring + k, i1 = i0 + 1, j0 = i0 + ring, j1 = j0 + 1;
                    Vector3 cr = Vector3.Cross(v[j0] - v[i0], v[i1] - v[i0]);
                    if (Vector3.Dot(cr, nr[i0]) >= 0) { t.Add(i0); t.Add(j0); t.Add(i1); t.Add(i1); t.Add(j0); t.Add(j1); }
                    else { t.Add(i0); t.Add(i1); t.Add(j0); t.Add(i1); t.Add(j1); t.Add(j0); }
                }
            if (!visual)
            {
                // end caps keep the collider closed
                for (int e = 0; e < 2; e++)
                {
                    int ringStart = e == 0 ? 0 : (pts.Count - 1) * ring;
                    Vector3 centre = pts[e == 0 ? 0 : pts.Count - 1];
                    int ci = v.Count; v.Add(centre); nr.Add(Vector3.up); uv.Add(Vector2.zero);
                    for (int k = 0; k < sides; k++) { t.Add(ci); t.Add(ringStart + k); t.Add(ringStart + k + 1); }
                }
            }
            Mesh m = new Mesh();
            m.vertices = v.ToArray(); m.normals = nr.ToArray(); m.uv = uv.ToArray(); m.triangles = t.ToArray();
            m.RecalculateBounds();
            _generated.Add(m);
            return m;
        }

        // ---------------- props ----------------
        static void Clone(Transform tpl, Transform root, PropDef p)
        {
            GameObject go = (GameObject)UnityEngine.Object.Instantiate(tpl.gameObject);
            go.name = "DSR_" + tpl.name;
            go.transform.SetParent(root, false);
            go.transform.position = U(p.Pos);
            Quaternion rot = Quaternion.Euler(0, p.Yaw, 0) * tpl.rotation;
            if (p.Tilted && Vector3.Angle(Vector3.up, U(p.Up)) > 1f) { rot = Quaternion.FromToRotation(Vector3.up, U(p.Up).normalized) * rot; Tilted++; }   // 1.9.21: lying on a slope
            go.transform.rotation = rot;
            go.transform.localScale = tpl.lossyScale * p.Scale;
            go.SetActive(true);
        }

        // ---------------- spawns, out of bounds, paint, minimap, bots ----------------
        static void PlaceSpawns(MapDef d, Geo g)
        {
            SpawnLocator loc = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
            if (loc == null) { Log.Warn("Custom map: no spawn locator in the scene"); return; }
            for (int team = 1; team <= 2; team++)
            {
                List<Transform> list = team == 1 ? loc.Team1SpawnPoints : loc.Team2SpawnPoints;
                List<SpawnDef> mine = g.Spawns.Where(s => s.Team == team).ToList();
                if (list == null || mine.Count == 0) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == null) continue;
                    SpawnDef s = mine[i % mine.Count];
                    list[i].position = U(s.Pos);
                    list[i].rotation = Quaternion.Euler(0, s.Yaw, 0);
                }
            }
            try
            {
                Transform start = R.Get<Transform>(loc, "_startSpawnPosition");
                if (start != null) start.position = new Vector3(d.OffsetX, d.FloorY + 6f, d.OffsetZ);
            }
            catch { }
        }

        static void PlaceLandingZone(Geo g)
        {
            if (!g.HasLanding) return;
            LandingZoneSpawn lz = UnityEngine.Object.FindObjectOfType<LandingZoneSpawn>();
            if (lz != null) lz.transform.position = U(g.Landing);
            else Log.Warn("Custom map: no landing zone spawn in the scene");
        }

        static void AddKillZones(Transform root, Geo g)
        {
            GameObject parent = new GameObject("DSR_OutOfBounds");
            parent.transform.SetParent(root, false);
            foreach (BoxDef b in g.Kill)
            {
                GameObject go = new GameObject("killzone");
                go.transform.SetParent(parent.transform, false);
                go.layer = 0;
                try { go.tag = "OutOfBounds"; } catch (Exception e) { Log.Exception("OutOfBounds tag", e); }
                Vector3 mn = U(b.Min), mx = U(b.Max);
                go.transform.position = (mn + mx) * 0.5f;
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = mx - mn;
                bc.isTrigger = true;
            }
        }

        static void SetupPaintMesh(Transform root, Geo g)
        {
            MapMeshData mmd = UnityEngine.Object.FindObjectOfType<MapMeshData>();
            if (mmd == null) { Log.Warn("Custom map: no MapMeshData in the scene"); return; }
            Batch p = g.Paint;
            Mesh m = MakeMesh(p, 0, p.T.Count / 3, Vector2.one, false);
            m.name = "DSR_paintmesh";
            // like the Plaza / Quadrant paint meshes: white vertex colours, 0..1 uvs over the paint area
            Vector3[] v = m.vertices;
            Color[] col = new Color[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) { col[i] = Color.white; uv[i] = new Vector2(v[i].x / 128f + 0.5f, v[i].z / 128f + 0.5f); }
            m.colors = col;
            m.uv = uv;
            GameObject holder = new GameObject("DSR_PaintRoot");
            holder.transform.SetParent(root, false);
            R.Set(mmd, "_rootTransform", holder.transform);
            R.Set(mmd, "_paintMesh", m);
            R.Set(mmd, "_minimapMesh", m);
        }

        static void SetupMinimap(Geo g)
        {
            try
            {
                In_Game_UI_Mini_Map_Texture_Reference holder = UnityEngine.Object.FindObjectOfType<In_Game_UI_Mini_Map_Texture_Reference>();
                if (holder == null) return;
                byte[] rgba = Minimap.Render(g.Paint);
                Texture2D tex = new Texture2D(Minimap.Size, Minimap.Size, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[Minimap.Size * Minimap.Size];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);
                tex.SetPixels32(px);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply(false, true);
                tex.name = "DSR_minimap";
                holder.MiniMapTexture = tex;
                _generated.Add(tex);
            }
            catch (Exception e) { Log.Exception("custom minimap", e); }
        }

        /// <summary>Bot targets on the new surfaces (sampled once physics has the new colliders).</summary>
        public static void EnsureBotPoints()
        {
            if (Active != null && BotPoints.Count == 0)
            {
                try { SampleBotPoints(Active); } catch (Exception e) { Log.Exception("custom map bot points", e); }
            }
        }

        static void SampleBotPoints(MapDef d)
        {
            BotPoints.Clear();
            int mask = LayerMaskExtensions.GroundedMask;
            System.Random rng = new System.Random(d.Name.GetHashCode());
            float x0 = d.PlayX0 + d.OffsetX, x1 = d.PlayX1 + d.OffsetX, z0 = d.PlayZ0 + d.OffsetZ, z1 = d.PlayZ1 + d.OffsetZ;
            float top = d.FloorY + 30f;
            for (int i = 0; i < 900 && BotPoints.Count < 180; i++)
            {
                float x = x0 + (float)rng.NextDouble() * (x1 - x0), z = z0 + (float)rng.NextDouble() * (z1 - z0);
                RaycastHit hit;
                if (Physics.Raycast(new Vector3(x, top, z), Vector3.down, out hit, 60f, mask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > 0.85f && hit.collider != null && hit.collider.name.StartsWith("DSR_"))
                    BotPoints.Add(hit.point);
            }
            // the landing zone is worth visiting
            Geo g = d.Geometry;
            if (g.HasLanding) for (int i = 0; i < 4; i++) BotPoints.Add(U(g.Landing) + Vector3.down * 0.95f);
        }
    }

    /// <summary>Shows the custom map's name for a few seconds after it loads.</summary>
    public class MapBanner : MonoBehaviour
    {
        static MapBanner _inst;
        string _title, _sub;
        float _shown;
        GUIStyle _big, _small;

        public static void Show(string title, string sub)
        {
            try
            {
                if (_inst == null)
                {
                    GameObject go = new GameObject("DSR_MapBanner");
                    DontDestroyOnLoad(go);
                    _inst = go.AddComponent<MapBanner>();
                }
                _inst._title = title; _inst._sub = sub; _inst._shown = Time.realtimeSinceStartup;
            }
            catch (Exception e) { Log.Exception("map banner", e); }
        }

        /// <summary>Takes the name off the screen now (self-test pictures).</summary>
        public static void Hide() { if (_inst != null) _inst._title = null; }

        void OnGUI()
        {
            if (_title == null) return;
            float t = Time.realtimeSinceStartup - _shown;
            if (t > 9f) { _title = null; return; }
            float a = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((9f - t) / 1.5f);
            if (_big == null)
            {
                _big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            }
            float s = Screen.height / 1080f;
            _big.fontSize = Mathf.RoundToInt(64 * s); _small.fontSize = Mathf.RoundToInt(26 * s);
            Rect r1 = new Rect(0, Screen.height * 0.16f, Screen.width, 90 * s), r2 = new Rect(0, Screen.height * 0.16f + 80 * s, Screen.width, 40 * s);
            string title = _title.ToUpperInvariant();
            Color shadow = new Color(0, 0, 0, 0.7f * a);
            _big.normal.textColor = shadow; GUI.Label(new Rect(r1.x + 3 * s, r1.y + 3 * s, r1.width, r1.height), title, _big);
            _big.normal.textColor = new Color(1f, 0.93f, 0.35f, a); GUI.Label(r1, title, _big);
            if (!Util.Blank(_sub))
            {
                _small.normal.textColor = shadow; GUI.Label(new Rect(r2.x + 2 * s, r2.y + 2 * s, r2.width, r2.height), _sub, _small);
                _small.normal.textColor = new Color(1, 1, 1, a); GUI.Label(r2, _sub, _small);
            }
        }
    }

    /// <summary>The 1.4 textures for the custom maps: a copy of the slot's game material (same shader, so the same
    /// painted look) with the new colour and normal maps.</summary>
    public static class MapTextures
    {
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        static Texture2D Tex(string res, bool linear, bool compress = false)
        {
            Texture2D t;
            string key = compress ? res + "|dxt" : res;          // a compressed copy is not readable: keep it apart
            if (_tex.TryGetValue(key, out t) && t != null) return t;
            byte[] b = Embedded.Bytes(res);
            if (b == null) { Log.Warn("missing map texture " + res); return null; }
            t = new Texture2D(4, 4, TextureFormat.ARGB32, true, linear);
            if (!t.LoadImage(b)) { Log.Warn("could not read map texture " + res); return null; }
            t.name = res;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            if (compress)
            {
                try { t.Compress(false); t.Apply(false, true); }      // the star sky is 4096 wide: DXT keeps it small
                catch (Exception e) { Log.Exception("compress " + res, e); }
            }
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _tex[key] = t;
            return t;
        }

        static Texture2D Flat(Color c)
        {
            string key = "flat:" + c;
            Texture2D t;
            if (_tex.TryGetValue(key, out t) && t != null) return t;
            t = new Texture2D(4, 4, TextureFormat.ARGB32, false, true);
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            t.SetPixels(px); t.Apply(false);
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _tex[key] = t;
            return t;
        }

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        static readonly Dictionary<Texture2D, Color> _avg = new Dictionary<Texture2D, Color>();

        static Color Average(Texture2D t)
        {
            Color c;
            if (_avg.TryGetValue(t, out c)) return c;
            Color32[] px = t.GetPixels32(Mathf.Min(4, t.mipmapCount - 1));
            float r = 0, g = 0, b = 0;
            foreach (Color32 p in px) { r += p.r; g += p.g; b += p.b; }
            float n = Mathf.Max(1, px.Length) * 255f;
            c = new Color(r / n, g / n, b / n, 1f);
            _avg[t] = c;
            return c;
        }

        public static Material Retextured(Material source, SlotDef sd, List<UnityEngine.Object> generated)
        {
            try
            {
                string key = source.GetInstanceID() + "|" + sd.Tex + "|" + sd.Smooth + "|" + sd.Metal + "|" + TintKey(sd);
                Material cached;
                if (_mats.TryGetValue(key, out cached) && cached != null) return cached;
                Texture2D albedo = Tex("DSR.tex_" + sd.Tex + ".jpg", false);
                if (albedo == null) return source;
                Texture2D normal = Tex("DSR.tex_" + sd.Tex + "_n.png", true);
                Material m = new Material(source);
                m.name = source.name + " (DSR " + sd.Tex + ")";
                SetTex(m, "_MainTex", albedo);
                if (normal != null) { SetTex(m, "_BumpMap", normal); SetTex(m, "_BumpTex", normal); }
                // the source's own surface maps would not line up with the new pattern
                if (m.HasProperty("_MetallicGlossMap")) SetTex(m, "_MetallicGlossMap", Flat(new Color(sd.Metal, 0, 0, sd.Smooth)));
                if (m.HasProperty("_OcclusionMap")) m.SetTexture("_OcclusionMap", null);
                if (m.HasProperty("_DetailAlbedoMap")) m.SetTexture("_DetailAlbedoMap", null);
                if (m.HasProperty("_DetailNormalMap")) m.SetTexture("_DetailNormalMap", null);
                Color tint = TintOf(sd);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", sd.Smooth);
                if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", sd.Metal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
                if (m.HasProperty("_BrushStrokeColor1"))
                {
                    // the painted brush-stroke pass in the texture's own colours (the source's could be black)
                    Color avg = Average(albedo) * tint;
                    m.SetColor("_BrushStrokeColor1", avg * 0.86f);
                    if (m.HasProperty("_BrushStrokeColor2")) m.SetColor("_BrushStrokeColor2", Color.Lerp(avg, Color.white, 0.12f));
                    if (m.HasProperty("_BrushStrokeColor3")) m.SetColor("_BrushStrokeColor3", avg * 0.94f);
                    if (m.HasProperty("_BrushStrokeAlpha")) m.SetFloat("_BrushStrokeAlpha", Mathf.Min(m.GetFloat("_BrushStrokeAlpha"), 0.35f));
                }
                generated.Add(m);
                _mats[key] = m;
                Log.Info("Map texture '" + sd.Tex + "' on a copy of " + source.name + " (" + source.shader.name + ")");
                return m;
            }
            catch (Exception e) { Log.Exception("map texture " + sd.Tex, e); return source; }
        }

        static string TintKey(SlotDef sd) { return sd.Tint == null ? "" : sd.Tint[0] + "," + sd.Tint[1] + "," + sd.Tint[2]; }
        static Color TintOf(SlotDef sd) { return sd.Tint == null ? Color.white : new Color(sd.Tint[0], sd.Tint[1], sd.Tint[2], 1f); }

        static Shader _standard;
        static Shader Standard()
        {
            if (_standard != null) return _standard;
            _standard = Shader.Find("Standard");
            if (_standard == null)
            {
                // the board pieces use the Standard shader: loading one brings it in
                CustomisationOptionScriptableObject piece = Resources.Load<CustomisationOptionScriptableObject>("Data/Customisation/Inventory/deck/common/arrows");
                if (piece != null && piece.Materials != null && piece.Materials.Length > 0 && piece.Materials[0] != null) _standard = piece.Materials[0].shader;
            }
            return _standard;
        }

        /// <summary>Sky objects (stars, a planet): a Standard material whose texture glows; no scene material underneath.</summary>
        public static Material Plain(SlotDef sd, List<UnityEngine.Object> generated)
        {
            try
            {
                string key = "plain|" + sd.Tex + "|" + sd.Set + "|" + sd.Glow + "|" + TintKey(sd);
                Material cached;
                if (_mats.TryGetValue(key, out cached) && cached != null) return cached;
                Shader sh = Standard();
                if (sh == null) { Log.Warn("no Standard shader for sky texture " + sd.Tex); return null; }
                // 1.9.22: a sky texture can also come from the map texture sets (Decksplash_Data/DSR/maps/SET_a.jpg)
                Texture2D tex = sd.Set != null ? SetTex(sd.Set, 'a') : Tex("DSR.tex_" + sd.Tex + ".jpg", false, true);
                if (tex == null) return null;
                tex.wrapMode = TextureWrapMode.Repeat;
                Material m = new Material(sh);
                m.name = "DSR sky " + sd.Tex;
                Color tint = TintOf(sd);
                m.SetTexture("_MainTex", tex);
                m.SetColor("_Color", sd.Glow >= 0.999f ? Color.black : tint);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (sd.Glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", tex);
                    m.SetColor("_EmissionColor", tint * Mathf.Min(1f, sd.Glow));
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                generated.Add(m);
                _mats[key] = m;
                return m;
            }
            catch (Exception e) { Log.Exception("sky texture " + sd.Tex, e); return null; }
        }

        // ---------------- 1.9.22: PBR texture sets of our own ----------------
        /// <summary>A JPG from Decksplash_Data/DSR/maps as a texture: 'kind' a = colour (sRGB), n = normal map (to Unity's
        /// DXT5nm layout: x in A, y in G), m = metallic / occlusion / smoothness (to R metallic, G occlusion, A smoothness),
        /// e = glow (sRGB). Compressed to DXT once made. Null if the file isn't there.</summary>
        /// <summary>1.9.22: frees the texture sets loaded for the last custom map (they load again with the next map that uses them).</summary>
        public static int ReleaseSets()
        {
            List<string> gone = new List<string>();
            foreach (KeyValuePair<string, Texture2D> kv in _tex)
                if (kv.Key.StartsWith("DSR.maps/", StringComparison.Ordinal)) { if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value); gone.Add(kv.Key); }
            foreach (string k in gone) _tex.Remove(k);
            SetsReleased += gone.Count;
            return gone.Count;
        }
        public static int SetsReleased;

        static Texture2D SetTex(string set, char kind)
        {
            string res = "DSR.maps/" + set + "_" + kind + ".jpg";
            Texture2D t;
            if (_tex.TryGetValue(res, out t) && t != null) return t;
            byte[] b = Embedded.Bytes(res);
            if (b == null) return null;
            bool linear = kind == 'n' || kind == 'm';
            Texture2D src = new Texture2D(4, 4, TextureFormat.RGB24, false, linear);
            if (!src.LoadImage(b)) { Log.Warn("could not read map texture " + res); UnityEngine.Object.Destroy(src); return null; }
            int w = src.width, h = src.height;
            Color32[] px = src.GetPixels32();
            UnityEngine.Object.Destroy(src);
            if (kind == 'n') for (int i = 0; i < px.Length; i++) { Color32 c = px[i]; px[i] = new Color32(c.g, c.g, c.g, c.r); }
            else if (kind == 'm') for (int i = 0; i < px.Length; i++) { Color32 c = px[i]; px[i] = new Color32(c.r, c.g, c.g, c.b); }
            bool alpha = kind == 'n' || kind == 'm';
            t = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true, linear);
            t.SetPixels32(px);
            t.Apply(true, false);
            try { t.Compress(kind == 'n'); } catch (Exception e) { Log.Exception("compress " + res, e); }
            t.Apply(false, true);
            t.name = res;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _tex[res] = t;
            return t;
        }

        public static int PbrMade;      // self-test: materials made from texture sets
        public static string PbrMissing;

        /// <summary>The Standard shader with a texture set: the keyword set every board piece in the game uses
        /// (_EMISSION _METALLICGLOSSMAP _NORMALMAP), so its shader variants are in the build.</summary>
        public static Material Pbr(SlotDef sd, List<UnityEngine.Object> generated)
        {
            try
            {
                string key = "pbr|" + sd.Set + "|" + TintKey(sd) + "|" + sd.Smooth + "|" + sd.Bump + "|" + sd.GlowStrength;
                Material cached;
                if (_mats.TryGetValue(key, out cached) && cached != null) return cached;
                Shader sh = Standard();
                if (sh == null) { Log.Warn("no Standard shader for " + sd.Set); return null; }
                Texture2D a = SetTex(sd.Set, 'a');
                if (a == null) { PbrMissing = sd.Set; Log.Warn("missing map texture set " + sd.Set + " (Decksplash_Data/DSR/maps)"); return null; }
                Texture2D n = SetTex(sd.Set, 'n'), mk = SetTex(sd.Set, 'm'), e = SetTex(sd.Set, 'e');
                Material m = new Material(sh);
                m.name = "DSR " + sd.Set;
                m.SetTexture("_MainTex", a);
                m.SetColor("_Color", TintOf(sd));
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", n != null ? n : Flat(new Color(0.5f, 0.5f, 0.5f, 0.5f)));
                m.SetFloat("_BumpScale", sd.Bump);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", mk != null ? mk : Flat(new Color(0f, 1f, 1f, 0.3f)));
                m.SetFloat("_GlossMapScale", sd.Smooth);
                m.SetFloat("_Glossiness", sd.Smooth);
                if (mk != null) { m.SetTexture("_OcclusionMap", mk); m.SetFloat("_OcclusionStrength", sd.Occlusion); }
                m.EnableKeyword("_EMISSION");
                Color glow = sd.GlowColor != null ? new Color(sd.GlowColor[0], sd.GlowColor[1], sd.GlowColor[2]) * sd.GlowStrength : Color.black;
                if (e != null) m.SetTexture("_EmissionMap", e);
                else if (sd.GlowFromAlbedo) m.SetTexture("_EmissionMap", a);
                m.SetColor("_EmissionColor", (e != null || sd.GlowFromAlbedo) && sd.GlowColor == null ? Color.white : glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                generated.Add(m);
                _mats[key] = m;
                PbrMade++;
                return m;
            }
            catch (Exception ex) { Log.Exception("map material " + sd.Set, ex); return null; }
        }

        /// <summary>1.9.21: see-through glass: the Standard shader in its Transparent mode (the variant the game's own
        /// glass and balloons use: _ALPHAPREMULTIPLY_ON with _EMISSION, so it is in the build).</summary>
        public static Material Glass(SlotDef sd, List<UnityEngine.Object> generated)
        {
            try
            {
                string key = "glass|" + sd.Glass + "|" + TintKey(sd);
                Material cached;
                if (_mats.TryGetValue(key, out cached) && cached != null) return cached;
                Shader sh = Standard();
                if (sh == null) { Log.Warn("no Standard shader for glass"); return null; }
                Material m = new Material(sh);
                m.name = "DSR glass";
                Color c = TintOf(sd); c.a = Mathf.Clamp01(sd.Glass);
                m.SetColor("_Color", c);
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.9f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                m.renderQueue = 3000;
                generated.Add(m);
                _mats[key] = m;
                return m;
            }
            catch (Exception e) { Log.Exception("glass material", e); return null; }
        }

        static void SetTex(Material m, string prop, Texture t)
        {
            if (!m.HasProperty(prop)) return;
            m.SetTexture(prop, t);
            m.SetTextureScale(prop, Vector2.one);
            m.SetTextureOffset(prop, Vector2.zero);
        }
    }
}
