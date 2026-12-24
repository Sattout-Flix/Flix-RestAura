using System;
using System.Linq;

namespace RestAura
{
    // Which drawn icon and colour stand for an item.
    public static class Shapes
    {
        static readonly string[][] Devices = {
            new[] { "\uE7F4", "display", "graphics", "monitor", "nvidia geforce", "radeon" },
            new[] { "\uE767", "audio", "sound", "speaker", "realtek high", "microphone" },
            new[] { "\uE702", "bluetooth" },
            new[] { "\uE701", "wi-fi", "wifi", "wireless", "802.11" },
            new[] { "\uE839", "ethernet", "network", "lan ", "gbe" },
            new[] { "\uE765", "keyboard" },
            new[] { "\uE962", "mouse", "touchpad" },
            new[] { "\uE749", "printer", "print" },
            new[] { "\uE722", "camera", "webcam" },
            new[] { "\uE88E", "usb" },
            new[] { "\uEDA2", "storage", "nvme", "sata", "raid", "disk" },
            new[] { "\uE7FC", "game controller", "gamepad", "xbox" } };

        public static string Glyph(Item i)
        {
            if (i.Section == "drivers")
            {
                var name = (i.Name ?? "").ToLowerInvariant();
                var hit = Devices.FirstOrDefault(d => d.Skip(1).Any(word => name.Contains(word)));
                return hit == null ? "\uE950" : hit[0];
            }
            switch (i.Kind)
            {
                case "oldkey": return "\uE8D7";
                case "oldfile": return "\uE71B";
                case "wifi": return "\uE701";
                case "extension": return "\uEA86";
                case "bookmarks": return "\uE728";
                case "account": return "\uE77B";
                case "task": return "\uE787";
                case "fonts": return "\uE8D2";
                case "printer": return "\uE749";
                case "wallpaper": return "\uE771";
                case "power": return "\uE945";
                case "reg": return "\uE713";
                case "defaults": return "\uE7AC";
                case "info": return "\uE946";
                case "env": case "hosts": return "\uE943";
                case "quickaccess": return "\uE840";
                case "assoc": return "\uE7AC";
                case "gitconfig": case "pip": case "npm": case "vscode": return "\uE943";
                case "steam": case "epic": case "othergame": return "\uE7FC";
                case "winget": case "manual": return "\uE71D";
            }
            if (i.Section == "saves") return "\uE74E";
            if (i.Section == "appsettings") return "\uE9E9";
            return "\uE8B7";
        }

        // Things named after a program or a game, but without a picture.
        public static string Letter(Item i)
        {
            if (i.Section != "programs" && i.Section != "appsettings" && i.Section != "saves" && i.Section != "games") return null;
            var c = (i.Name ?? "").FirstOrDefault(char.IsLetterOrDigit);
            return c == '\0' ? null : char.ToUpper(c).ToString();
        }

        static readonly string[] Palette = { "#2F6FE4", "#8B4FE8", "#12996A", "#0E93B0", "#D45A0C", "#D12E62", "#A87008", "#5A55E0", "#C2463A", "#4F6B8A" };

        public static string Colour(string name)
        {
            var sum = 0;
            foreach (var c in name ?? "") sum = (sum * 31 + c) & 0xffffff;
            return Palette[sum % Palette.Length];
        }

        public static string Tint(string section)
        {
            switch (section)
            {
                case "programs": return "#2F6FE4";
                case "games": return "#8B4FE8";
                case "drivers": return "#12996A";
                case "windows": return "#0E93B0";
                case "appsettings": return "#E5670F";
                case "saves": return "#E0306A";
                case "files": return "#D08A06";
                case "wifi": return "#0F998C";
                case "browser": return "#5A55E0";
                case "accounts": return "#D9503F";
                default: return "#68718A";
            }
        }
    }
}
