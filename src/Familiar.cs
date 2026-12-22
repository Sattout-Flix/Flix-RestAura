using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RestAura
{
    // Which programs people recognise, and which things only come along with something else.
    public static class Familiar
    {
        static readonly string[] Known = {
            "google chrome", "discord", "steam", "epic games", "whatsapp", "spotify", "obs studio", "visual studio code", "photoshop", "acrobat",
            "microsoft office", "microsoft 365", "claude", "anydesk", "firefox", "brave", "telegram", "vlc", "7-zip", "winrar", "riot",
            "ea app", "ubisoft", "battle.net", "gog galaxy", "roblox", "rustdesk", "teamviewer", "zoom", "microsoft teams", "nvidia app",
            "corsair icue", "logitech", "razer", "sunshine", "moonlight", "git", "node.js", "python" };

        // Lower is shown first: well known programs, then whatever was opened lately, then the rest.
        public static int Rank(Item i)
        {
            var name = (i.Name ?? "").ToLowerInvariant();
            var known = Array.FindIndex(Known, k => Regex.IsMatch(name, @"(^|[^a-z0-9])" + Regex.Escape(k) + @"($|[^a-z0-9])"));
            if (known >= 0) return known;
            DateTime used;
            if (DateTime.TryParse(i.Get("used"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out used))
                return 1000 + Math.Max(0, (int)(DateTime.Today - used).TotalDays);
            return 100000;
        }

        static readonly Regex Programs = new Regex(
            @"redistributable|\.net.*runtime|desktop runtime|asp\.net core|webview2|gameinput|opencl|compatibility (pack|fix)|easy ?anti-?cheat|" +
            @"battleye|epic online services|directx|physx|xbox (game )?(service|identity|tcui|speech)|windows app runtime|vclibs|update helper|prerequisites",
            RegexOptions.IgnoreCase);

        // Folders that games and launchers create by themselves and rebuild by themselves.
        static readonly Regex Folders = new Regex(
            @"^(easy ?anti-?cheat|unreal ?engine( ?launcher)?|battleye|crash ?report ?client|crash ?dumps|d3dscache|dmcache|devtodev(_remotes)?|" +
            @"riot-client-ux|claude-nativehost|squirreltemp|connecteddevicesplatform)$", RegexOptions.IgnoreCase);

        static bool ComesAlong(Item i)
        {
            if (i.Section == "programs") return Programs.IsMatch(i.Name ?? "");
            return (i.Section == "appsettings" || i.Section == "saves") && Folders.IsMatch((i.Name ?? "").Trim());
        }

        // fresh = straight from a scan, so these start unticked. A backup keeps what it saved.
        public static void Mark(IEnumerable<Item> items, bool fresh)
        {
            foreach (var i in items.Where(ComesAlong))
            {
                i.Data["auto"] = "1";
                if (fresh) i.Selected = false;
            }
        }

        public static bool Hidden(Item i) { return i.Get("auto") != null && !i.Selected; }
    }
}
