// Decksplash Revived 1.9 - the custom maps get loading pictures of their own (their name and a picture of the map,
// in the layout of the game's arena loading pictures) instead of the picture of the arena they are built in.
// Also the picture on the "game found" screen after matchmaking.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public static class LoadingArt
    {
        // map name -> embedded picture (res/loading_<key>.jpg)
        static readonly Dictionary<string, string> Pictures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Coral Lagoon", "lagoon" }, { "Sandcastle", "sandcastle" }, { "Pool Courtyard", "courtyard" }, { "Orrery", "orrery" },
            { "Gearworks", "gearworks" }, { "Painter's Bedroom", "bedroom" }, { "Lunar Bowls", "moon" },
            // 1.9.21: the developers' unfinished maps (their pictures said "under construction")
            { "The Strip", "strip" }, { "Prism", "prism" }, { "Trinity", "trinity" },
        };

        static string _pending;                 // the custom map whose loading screen is about to be shown
        static string _loadedKey;
        static Sprite _sprite;
        static Texture2D _tex;

        public static bool Has(string mapName) { return mapName != null && Pictures.ContainsKey(mapName); }

        /// <summary>A state is about to ask for its loading screen: remember which map it loads (null: not one of ours).</summary>
        public static void Note(string mapName) { _pending = Has(mapName) ? mapName : null; }

        /// <summary>UI.LoadingScreen.Show has set the arena's picture: put the custom map's own picture in its place.</summary>
        public static void OnShow(object loadingScreen, object screenType)
        {
            try
            {
                if (_pending == null) return;
                int screen = Convert.ToInt32(screenType);
                if (screen < 1 || screen > 5) return;                 // generic / start-up screens stay as they are
                Image img = R.Get<Image>(loadingScreen, "_image");
                Sprite s = SpriteFor(_pending);
                if (img != null && s != null) img.sprite = s;
            }
            catch (Exception e) { Log.Exception("custom map loading picture", e); }
        }

        /// <summary>The "game found" screen after matchmaking shows the next map's picture: ours for a custom map.</summary>
        public static object MatchFound(object definition)
        {
            try
            {
                string map = null;
                try { map = Networking.Setup.PhotonRoomCustomPropertiesExtensions.GetMap(); } catch { }
                if (!Has(map) || definition == null) return definition;
                Sprite s = SpriteFor(map);
                if (s == null) return definition;
                Data.LoadingScreenDefinition src = definition as Data.LoadingScreenDefinition;
                Data.LoadingScreenDefinition d = new Data.LoadingScreenDefinition();
                R.Set(d, "_screen", src != null ? (object)src.Screen : R.Get<object>(definition, "_screen"));
                R.Set(d, "_asset", s);
                return d;
            }
            catch (Exception e) { Log.Exception("custom map game-found picture", e); return definition; }
        }

        /// <summary>A new map's loading picture as a new texture (with mipmaps; the caller destroys it), or null.</summary>
        public static Texture2D LoadTexture(string mapName)
        {
            string key;
            if (mapName == null || !Pictures.TryGetValue(mapName, out key)) return null;
            Texture2D t = Embedded.Texture("DSR.loading_" + key + ".jpg", true);
            if (t != null) t.name = "DSR loading " + key;
            return t;
        }

        static Sprite SpriteFor(string mapName)
        {
            string key;
            if (!Pictures.TryGetValue(mapName, out key)) return null;
            if (_sprite != null && _loadedKey == key) return _sprite;
            // one picture at a time (1920 x 1080): the previous one goes
            if (_sprite != null) UnityEngine.Object.Destroy(_sprite);
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
            _sprite = null; _tex = null; _loadedKey = null;
            Texture2D t = Embedded.Texture("DSR.loading_" + key + ".jpg", false);
            if (t == null) { Log.Warn("missing loading picture for " + mapName); return null; }
            t.name = "DSR loading " + key;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = "DSR loading " + key;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _tex = t; _sprite = s; _loadedKey = key;
            return s;
        }

        /// <summary>The Free Skate level being loaded (PreSinglePlayerState: _context.Logic.Data).</summary>
        public static string FreeSkateLevel(object state)
        {
            try
            {
                object ctx = R.Get<object>(state, "_context");
                object logic = ctx != null ? R.Get<object>(ctx, "Logic") : null;
                SinglePlayer.Challenges.SingleLevelData data = logic != null ? R.Get<SinglePlayer.Challenges.SingleLevelData>(logic, "Data") : null;
                return data != null ? data.ReadableName : null;
            }
            catch (Exception e) { Log.Exception("free skate loading picture", e); return null; }
        }
    }
}
