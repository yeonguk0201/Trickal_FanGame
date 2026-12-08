using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Beta-0 (docs/38 §4.4): the game's version label and the links into the 던전 앤 볼 site. The game only opens
    // the site; feedback is written there (G4), never sent from the game.
    public static class BetaSiteLinks
    {
        public const string SiteUrl = "https://trickal-fan-game.vercel.app";
        public const string FeedbackPath = "/feedback";
        public const string VersionPrefix = "Beta ";

        // The feedback write form keeps at most these lengths (web/src/app/feedback/page.tsx).
        public const int NicknameLimit = 20;
        public const int VersionLimit = 32;

        public static string VersionLabel => VersionPrefix + Application.version;

        // The site fills the write form from ?nickname=…&version=…; an empty nickname is left out.
        public static string FeedbackUrl(string nickname, string versionLabel)
        {
            var query = new List<string>();
            string name = Trim(nickname, NicknameLimit);
            if (name != null) query.Add("nickname=" + Uri.EscapeDataString(name));
            string version = Trim(versionLabel, VersionLimit);
            if (version != null) query.Add("version=" + Uri.EscapeDataString(version));
            string url = SiteUrl + FeedbackPath;
            return query.Count == 0 ? url : url + "?" + string.Join("&", query);
        }

        public static void OpenFeedback(string nickname) => Application.OpenURL(FeedbackUrl(nickname, VersionLabel));

        private static string Trim(string value, int limit)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string trimmed = value.Trim();
            return trimmed.Length > limit ? trimmed.Substring(0, limit) : trimmed;
        }
    }
}
