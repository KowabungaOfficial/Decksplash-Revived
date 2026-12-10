// DeckSplash Revival 1.5 - Skip Title Screen now skips everything before the main menu:
//   the start-up logo (removed from the game's settings by the installer),
//   the "controller recommended" picture shown while the game starts (the plain Decksplash loading screen instead),
//   and the "press any button" title screen (TitleState moves straight on; see Hooks.TitleUpdate).
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public static class SkipIntro
    {
        const int StartUpScreen = 6;              // Data.LoadingScreenDefinition.ScreenType.StartUp
        const string PadPicture = "Decksplash_ControlPadRecommended";
        static bool _done;
        static Sprite _generic;

        static bool On { get { Config.EnsureLoaded(); return Config.SkipTitleScreen; } }

        /// <summary>StartupState / ConnectToNeededServersState get_Screen: the plain loading screen instead of the controller picture.</summary>
        public static object ScreenType(object result, object state)
        {
            try
            {
                if (result != null && On && Convert.ToInt32(result) == StartUpScreen) return Enum.ToObject(result.GetType(), 0);
            }
            catch (Exception e) { Log.Exception("skip start-up screen", e); }
            return result;
        }

        /// <summary>The loading screen in the first scene starts out showing the controller picture: swap it before it is drawn.</summary>
        public static void Tick()
        {
            if (_done) return;
            if (!On || Time.realtimeSinceStartup > 90f) { _done = true; return; }
            try
            {
                foreach (UI.LoadingScreen ls in UnityEngine.Object.FindObjectsOfType<UI.LoadingScreen>())
                {
                    RectTransform dyn = R.Get<RectTransform>(ls, "_dynamicLoadingScreen");
                    Image img = dyn != null ? dyn.GetComponentInChildren<Image>(true) : null;
                    if (img == null || img.sprite == null || img.sprite.name != PadPicture) continue;
                    Sprite generic = Generic(R.Get<Data.LoadingScreenData>(ls, "_data"));
                    if (generic != null) img.sprite = generic;
                }
            }
            catch (Exception e) { _done = true; Log.Exception("skip start-up screen", e); }
        }

        static Sprite Generic(Data.LoadingScreenData data)
        {
            if (_generic != null) return _generic;
            Data.LoadingScreenData[] all = data != null ? new[] { data } : Resources.FindObjectsOfTypeAll<Data.LoadingScreenData>();
            foreach (Data.LoadingScreenData d in all)
            {
                if (d == null || d.Data == null) continue;
                foreach (Data.LoadingScreenDefinition def in d.Data)
                    if (def != null && Convert.ToInt32(def.Screen) == 0 && def.Asset != null) { _generic = def.Asset; return _generic; }
            }
            return null;
        }
    }
}
