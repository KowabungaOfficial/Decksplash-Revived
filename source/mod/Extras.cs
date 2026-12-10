// DeckSplash Revival 1.1 - DualSense support, camera effect toggles, profile pictures, local loot boxes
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
            Meta = "DualSense / DualSense Edge on Windows (DeckSplash Revival)";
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
            Meta = "DualSense / DualSense Edge on Windows (DeckSplash Revival)";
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

        static void Add(ref string[] list, string typeName)
        {
            if (list == null || Array.IndexOf(list, typeName) >= 0) return;
            List<string> l = new List<string>(list);
            l.Insert(0, typeName);
            list = l.ToArray();
        }
    }

    // ---------------- camera effects ----------------
    public static class PostFx
    {
        static readonly Dictionary<int, bool[]> _profiles = new Dictionary<int, bool[]>();
        static readonly Dictionary<int, float[]> _vac = new Dictionary<int, float[]>();
        static readonly Dictionary<int, bool> _enabled = new Dictionary<int, bool>();
        static float _next;

        public static void Apply(object videoSettingsLoader)
        {
            try
            {
                var beh = R.Get<UnityEngine.PostProcessing.PostProcessingBehaviour>(videoSettingsLoader, "_postProcessingBehaviour");
                if (beh != null) ApplyBehaviour(beh);
            }
            catch (Exception e) { Log.Exception("PostFx.Apply", e); }
            ApplyAll();
        }

        public static void ApplyAll()
        {
            try
            {
                foreach (var beh in UnityEngine.Object.FindObjectsOfType<UnityEngine.PostProcessing.PostProcessingBehaviour>()) ApplyBehaviour(beh);
                foreach (Camera cam in Camera.allCameras) ApplyCamera(cam);
                foreach (Image img in UnityEngine.Object.FindObjectsOfType<Image>())
                {
                    string n = img.gameObject.name;
                    if (n.StartsWith("HUD_vignette") || n == "Vignette") Toggle(img, Config.Vignette);
                }
            }
            catch (Exception e) { Log.Exception("PostFx.ApplyAll", e); }
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 2f;
            if (Config.DepthOfField && Config.Vignette && Config.ChromaticAberration && _enabled.Count == 0 && _vac.Count == 0) return;
            ApplyAll();
        }

        static void ApplyBehaviour(UnityEngine.PostProcessing.PostProcessingBehaviour beh)
        {
            if (beh == null || beh.Profile == null) return;
            UnityEngine.PostProcessing.PostProcessingProfile p = beh.Profile.UnityProfile();
            if (p == null) return;
            bool[] o;
            if (!_profiles.TryGetValue(p.GetInstanceID(), out o))
            {
                o = new[] { p.depthOfField.enabled, p.vignette.enabled, p.chromaticAberration.enabled };
                _profiles[p.GetInstanceID()] = o;
            }
            p.depthOfField.enabled = o[0] && Config.DepthOfField;
            p.vignette.enabled = o[1] && Config.Vignette;
            p.chromaticAberration.enabled = o[2] && Config.ChromaticAberration;
        }

        static void ApplyCamera(Camera cam)
        {
            foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                var vac = mb as UnityStandardAssets.ImageEffects.VignetteAndChromaticAberration;
                if (vac != null)
                {
                    float[] o;
                    if (!_vac.TryGetValue(vac.GetInstanceID(), out o)) { o = new[] { vac.intensity, vac.chromaticAberration }; _vac[vac.GetInstanceID()] = o; }
                    vac.intensity = Config.Vignette ? o[0] : 0f;
                    vac.chromaticAberration = Config.ChromaticAberration ? o[1] : 0f;
                    continue;
                }
                string n = mb.GetType().Name;
                if (n == "ChromaticAberration") Toggle(mb, Config.ChromaticAberration);
                else if (n == "DepthOfField" || n == "DepthOfFieldDeprecated" || n == "TiltShift") Toggle(mb, Config.DepthOfField);
            }
        }

        static void Toggle(Behaviour b, bool allowed)
        {
            bool orig;
            if (!_enabled.TryGetValue(b.GetInstanceID(), out orig)) { orig = b.enabled; _enabled[b.GetInstanceID()] = orig; }
            b.enabled = orig && allowed;
        }
    }

    // ---------------- profile picture ----------------
    public static class Avatars
    {
        static Texture2D _tex;
        static bool _loaded;

        public static string FilePath { get { return Path.Combine(Path.GetDirectoryName(Config.FilePath), "DeckSplashRevival_avatar.png"); } }

        public static Texture2D Current
        {
            get
            {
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
                Log.Info("Profile picture set from " + path);
                return true;
            }
            catch (Exception e) { Log.Exception("set avatar", e); return false; }
        }

        static Texture2D Square(Texture2D src, int size)
        {
            int s = Mathf.Min(src.width, src.height);
            float ox = (src.width - s) / 2f, oy = (src.height - s) / 2f;
            Texture2D dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = src.GetPixelBilinear((ox + (x + 0.5f) * s / size) / src.width, (oy + (y + 0.5f) * s / size) / src.height);
            dst.SetPixels(px);
            dst.Apply();
            return dst;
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
                    foreach (CatalogItem i in c.Data.Where(x => x.ItemClass == cls).OrderBy(x => LocalBackend.RarityOf(x.ItemId) == "common" ? 0 : 1).ThenBy(x => x.ItemId).Take(3))
                        _owned.Add(i.ItemId);
                try
                {
                    SaveData.PlayerData pd = SaveData.PlayerData.Load();
                    foreach (string id in new[] { pd.CurrentDeck, pd.CurrentTruck, pd.CurrentWheel }) if (!Util.Blank(id)) _owned.Add(id);
                }
                catch { }
                Save();
            }
            return _owned;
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
