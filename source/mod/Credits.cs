// Decksplash Revived 1.9.16 - credits for what the mod adds: the music in the Music folder (Creative Commons Attribution
// 4.0), shown at the end of Options > Credits and in "Music credits.txt" in the Music folder.
using System;
using System.Linq;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public static class ModCredits
    {
        public const string Artist = "Melodic In Fusion";
        public const string Source = "https://melodinfusion.bandcamp.com";
        public const string License = "Creative Commons Attribution 4.0 International (CC BY 4.0)";
        public const string LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
        public static readonly string[] HomeRecordings = { "Time Goes By", "See You Smile", "This Silence", "Faked Reality", "Let Go", "Isolation", "Lost & Found", "Sleep My Thoughts Away", "Point Of No Return" };
        public static readonly string[] StartSomewhere = { "EmptyV", "Don't Count On Me", "Down Again", "The Future Is The Past" };

        /// <summary>The section added under the game's own credits (same layout: a big heading, smaller headings, names).</summary>
        public static string Section()
        {
            Func<string[], string> list = a => string.Join("\n", a.Select(t => "\"" + t + "\"").ToArray());
            return "\n\n<size=26>Decksplash Revived</size>\n\n\n"
                 + "<size=24>Music</size>\n\n"
                 + "Songs by " + Artist + "\n" + Source + "\n\n"
                 + "From \"2013 Home Recordings\":\n" + list(HomeRecordings) + "\n\n"
                 + "From \"start somewhere\":\n" + list(StartSomewhere) + "\n\n"
                 + "Licensed under " + License + "\n" + LicenseUrl + "\n"
                 + "The recordings are unchanged.\n\n\n";
        }

        /// <summary>Options > Credits: the section goes at the end of the game's credits text (once).</summary>
        public static void AddTo(Text credits)
        {
            if (credits == null || credits.text.Contains(Source)) return;
            credits.text = credits.text.TrimEnd() + "\n" + Section();
        }
    }
}
