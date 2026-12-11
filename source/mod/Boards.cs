// Decksplash Revived - 25 extra decks with matching trucks and wheels.
// The pieces are built at run time: a copy of a stock piece (same mesh, same shader and maps) with the mod's
// colour texture. The item list (BoardVisualisationDataLookup) gets "dsr:" paths that only this class resolves,
// so the game's own loading, equipping, previews and online sync handle them like any other item.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using WellFired.Promise;
using Framework.Extensions;
using Data.Customisation;

namespace DeckSplashRevival
{
    public static class Boards
    {
        public const int Count = 25;

        public static readonly string[] Slugs =
        {
            "skatewindows", "microoof", "pearpromax", "mckickflips", "kfkickflips", "starbails", "tacobail",
            "wheelywonka", "mountainoof", "mobsterenergy", "redbullfrog", "pizzahurt", "skatestation5",
            "xbrickseriesx", "nintendont", "grandtheft", "callofollie", "reddeck", "skaterim", "walkingdeck",
            "tonypork", "breakingboard", "jurassicskate", "fastflurrious", "lordbearings",
        };

        public static readonly string[] Names =
        {
            "Skate Windows", "MicroOof", "Pear Pro Max", "McKickflip's", "Kentucky Fried Kickflips", "Starbails Coffee",
            "Taco Bail", "Wheely Wonka", "Mountain Oof", "Mobster Energy", "Red Bullfrog", "Pizza Hurt", "SkateStation 5",
            "XBrick Series X", "Nintendon't", "Grand Theft Skateboard", "Call of Ollie", "Red Deck Redemption",
            "The Elder Skates: Skaterim", "The Walking Deck", "Tony Pork's Pro Skater", "Breaking Board", "Jurassic Skate",
            "Fast & Flurrious", "Lord of the Bearings",
        };

        static readonly string[] Kinds = { "deck", "truck", "wheel" };

        // stock pieces the new ones are copied from (standard board mesh, plain common truck and wheel)
        const string DeckBase = "Data/Customisation/Inventory/deck/common/arrows";
        const string TruckBase = "Data/Customisation/Inventory/truck/common/commontruck001";
        const string WheelBase = "Data/Customisation/Inventory/wheel/common/comwheel001a";

        /// <summary>Item id, e.g. deck_dsr_skatewindows / truck_dsr_skatewindows / wheel_dsr_skatewindows.</summary>
        public static string Id(string kind, int i) { return kind + "_dsr_" + Slugs[i]; }

        static Dictionary<string, int> _index;

        public static int IndexOf(string id)
        {
            if (id == null) return -1;
            if (_index == null)
            {
                Dictionary<string, int> d = new Dictionary<string, int>();
                foreach (string k in Kinds) for (int i = 0; i < Count; i++) d[Id(k, i)] = i;
                _index = d;
            }
            int r;
            return _index.TryGetValue(id, out r) ? r : -1;
        }

        public static bool IsOurs(string id) { return IndexOf(id) >= 0; }

        public static string DisplayName(string id)
        {
            int i = IndexOf(id);
            return i < 0 ? null : Names[i];
        }

        /// <summary>Rarity shown in Customise Deck: the decks are epic, their trucks and wheels rare.</summary>
        public static string Rarity(string id)
        {
            if (IndexOf(id) < 0) return null;
            return id.StartsWith("deck_", StringComparison.Ordinal) ? "epic" : "rare";
        }

        // ---------------- the item list ----------------

        public static object Augment(object lookupObject)
        {
            BoardVisualisationDataLookup lookup = lookupObject as BoardVisualisationDataLookup;
            if (lookup == null) return lookupObject;
            try
            {
                Add(lookup.Decks, "deck");
                Add(lookup.Trucks, "truck");
                Add(lookup.Wheels, "wheel");
            }
            catch (Exception e) { Log.Exception("board item list", e); }
            return lookupObject;
        }

        static void Add(Dictionary<string, BoardVisualisationData> items, string kind)
        {
            if (items == null) return;
            for (int i = 0; i < Count; i++)
            {
                string id = Id(kind, i);
                if (items.ContainsKey(id)) continue;
                BoardVisualisationData d = new BoardVisualisationData();
                d.AssetPath = "dsr:" + kind + ":" + i;
                d.ThumbnailPath = "dsr:thumb:" + kind + ":" + i;
                items[id] = d;
            }
        }

        public static bool Parse(string path, out string kind, out int index)
        {
            kind = null; index = -1;
            if (path == null || !path.StartsWith("dsr:", StringComparison.Ordinal)) return false;
            string[] p = path.Split(':');
            if (p.Length < 3) return false;
            kind = p[p.Length - 2];
            if (!int.TryParse(p[p.Length - 1], out index) || index < 0 || index >= Count) return false;
            return Array.IndexOf(Kinds, kind) >= 0;
        }

        // ---------------- pieces ----------------

        static readonly Dictionary<string, ScriptableObject> _made = new Dictionary<string, ScriptableObject>();
        static readonly HashSet<int> _ours = new HashSet<int>();
        static readonly List<UnityEngine.Object> _keep = new List<UnityEngine.Object>();   // keeps pieces alive through UnloadUnusedAssets

        public static IPromise<CustomisationOptionScriptableObject> LoadOption(string path)
        {
            string kind; int i;
            if (Parse(path, out kind, out i))
            {
                CustomisationOptionScriptableObject made = null;
                try { made = MakeOption(path, kind, i); }
                catch (Exception e) { Log.Exception("board piece " + path, e); }
                if (made != null) return Promise<CustomisationOptionScriptableObject>.Resolved(made);
                path = kind == "wheel" ? WheelBase : DeckBase;      // something always shows
            }
            return ResourcesExtensions.Load<CustomisationOptionScriptableObject>(path);
        }

        public static IPromise<TrucksCustomisationOptionScriptableObject> LoadTrucks(string path)
        {
            string kind; int i;
            if (Parse(path, out kind, out i))
            {
                TrucksCustomisationOptionScriptableObject made = null;
                try { made = MakeTrucks(path, i); }
                catch (Exception e) { Log.Exception("board piece " + path, e); }
                if (made != null) return Promise<TrucksCustomisationOptionScriptableObject>.Resolved(made);
                path = TruckBase;
            }
            return ResourcesExtensions.Load<TrucksCustomisationOptionScriptableObject>(path);
        }

        static CustomisationOptionScriptableObject MakeOption(string path, string kind, int i)
        {
            ScriptableObject cached;
            if (_made.TryGetValue(path, out cached) && cached != null) return cached as CustomisationOptionScriptableObject;
            if (kind != "deck" && kind != "wheel") return null;
            CustomisationOptionScriptableObject src = Resources.Load<CustomisationOptionScriptableObject>(kind == "deck" ? DeckBase : WheelBase);
            if (src == null) { Log.Warn("stock " + kind + " for the new board items is missing"); return null; }
            Texture2D tex = Texture(kind, i);
            if (tex == null) return null;
            CustomisationOptionScriptableObject so = UnityEngine.Object.Instantiate(src);
            so.name = Id(kind, i);
            SetField(so, "_materials", CopyMaterials(src.Materials, tex, so.name));
            Remember(path, so);
            Keep(so.Mesh);
            return so;
        }

        static TrucksCustomisationOptionScriptableObject MakeTrucks(string path, int i)
        {
            ScriptableObject cached;
            if (_made.TryGetValue(path, out cached) && cached != null) return cached as TrucksCustomisationOptionScriptableObject;
            TrucksCustomisationOptionScriptableObject src = Resources.Load<TrucksCustomisationOptionScriptableObject>(TruckBase);
            if (src == null) { Log.Warn("stock truck for the new board items is missing"); return null; }
            Texture2D tex = Texture("truck", i);
            if (tex == null) return null;
            TrucksCustomisationOptionScriptableObject so = UnityEngine.Object.Instantiate(src);
            so.name = Id("truck", i);
            SetField(so, "_materials", CopyMaterials(src.Materials, tex, so.name));
            Remember(path, so);
            Keep(so.CustomFrontTopMesh); Keep(so.CustomFrontBottomMesh); Keep(so.CustomRearTopMesh); Keep(so.CustomRearBottomMesh);
            return so;
        }

        static void Remember(string path, ScriptableObject so)
        {
            so.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _made[path] = so;
            _ours.Add(so.GetInstanceID());
            Keep(so);
        }

        static void Keep(UnityEngine.Object o) { if (o != null) _keep.Add(o); }

        static Material[] CopyMaterials(Material[] src, Texture2D tex, string name)
        {
            if (src == null || src.Length == 0) throw new Exception("stock piece has no material");
            Texture original = src[0].mainTexture;
            Material[] mats = new Material[src.Length];
            for (int k = 0; k < src.Length; k++)
            {
                if (src[k] == null) continue;
                Material m = new Material(src[k]);
                m.name = k == 0 ? name : name + "_" + k;
                if (k == 0 || src[k].mainTexture == original) m.mainTexture = tex;
                m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                mats[k] = m;
                Keep(m);
            }
            return mats;
        }

        static void SetField(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) { f.SetValue(target, value); return; }
            }
            throw new Exception("field " + field + " not found on " + target.GetType().Name);
        }

        /// <summary>The game unloads a piece's asset after putting it on the board; the mod's pieces are not assets.</summary>
        public static void Unload(UnityEngine.Object asset)
        {
            if (asset != null && _ours.Contains(asset.GetInstanceID())) return;
            Resources.UnloadAsset(asset);
        }

        // ---------------- textures ----------------

        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        static Texture2D Texture(string kind, int i)
        {
            string file = "board_" + kind + "_" + i.ToString("00") + ".jpg";
            Texture2D t;
            if (_tex.TryGetValue(file, out t) && t != null) return t;
            byte[] b = Embedded.Bytes("DSR." + file);
            if (b == null) { Log.Warn("missing board texture " + file); return null; }
            t = new Texture2D(4, 4, TextureFormat.RGB24, true);
            if (!t.LoadImage(b)) { Log.Warn("could not read board texture " + file); return null; }
            t.name = file;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            try { t.Compress(false); t.Apply(false, true); }      // DXT1, a quarter of the memory
            catch (Exception e) { Log.Exception("compress " + file, e); }
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _tex[file] = t;
            Keep(t);
            return t;
        }

        // ---------------- thumbnails (one atlas: a row per item, columns deck / truck / wheel, 128x64 each) ----------------

        const int ThumbW = 128, ThumbH = 64;
        static Texture2D _atlas;
        static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

        public static Sprite Thumbnail(string path)
        {
            string kind; int i;
            if (!Parse(path, out kind, out i)) return Resources.Load<Sprite>(path);
            Sprite s;
            if (_sprites.TryGetValue(path, out s) && s != null) return s;
            try
            {
                if (_atlas == null)
                {
                    _atlas = Atlas();
                    if (_atlas == null) return null;
                    Keep(_atlas);
                }
                int col = Array.IndexOf(Kinds, kind);
                Rect r = new Rect(col * ThumbW, _atlas.height - (i + 1) * ThumbH, ThumbW, ThumbH);
                s = Sprite.Create(_atlas, r, new Vector2(0.5f, 0.5f), 100f);
                s.name = Id(kind, i);
                s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _sprites[path] = s;
                Keep(s);
                return s;
            }
            catch (Exception e) { Log.Exception("board thumbnail " + path, e); return null; }
        }

        /// <summary>The atlas ships as a JPG (colour) plus a greyscale PNG (alpha): a fraction of one RGBA PNG.</summary>
        static Texture2D Atlas()
        {
            Texture2D rgb = Embedded.Texture("DSR.board_thumbs.jpg", false);
            Texture2D alpha = Embedded.Texture("DSR.board_thumbs_a.png", false);
            if (rgb == null || alpha == null) return null;
            if (rgb.width != alpha.width || rgb.height != alpha.height) { Log.Warn("board thumbnail atlas: size mismatch"); return null; }
            Color32[] c = rgb.GetPixels32();
            Color32[] a = alpha.GetPixels32();
            for (int k = 0; k < c.Length; k++) c[k].a = a[k].r;
            Texture2D t = new Texture2D(rgb.width, rgb.height, TextureFormat.ARGB32, false);
            t.SetPixels32(c);
            t.Apply(false, true);
            t.name = "board_thumbs";
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.Destroy(rgb);
            UnityEngine.Object.Destroy(alpha);
            return t;
        }
    }
}
