using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RestAura
{
    // Settings of particular programs that people miss after a format.
    public static class Favorites
    {
        public static IEnumerable<Item> Find()
        {
            var map = Paths.Map();
            var list = new[] {
                new[] { "مشاهد وإعدادات OBS", "APPDATA", "obs-studio" },
                new[] { "إعدادات الطرفية (Terminal)", "LOCALAPPDATA", @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState" },
                new[] { "إعدادات PowerShell", "DOCUMENTS", "WindowsPowerShell" },
                new[] { "إعدادات Sunshine", "PROGRAMFILES", @"Sunshine\config" },
                new[] { "قوالب وإعدادات Photoshop", "APPDATA", @"Adobe\Adobe Photoshop 2026" },
                new[] { "قوالب Office", "APPDATA", @"Microsoft\Templates" },
                new[] { "تواقيع Outlook", "APPDATA", @"Microsoft\Signatures" },
                new[] { "اتصالات VPN (بدون كلمات سر)", "APPDATA", @"Microsoft\Network\Connections\Pbk" } };
            foreach (var f in list)
            {
                var root = f[1] == "PROGRAMFILES" ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) : map[f[1]];
                var path = Path.Combine(root, f[2]);
                if (!Directory.Exists(path)) continue;
                var it = new Item("more", "folder", f[0], "إعدادات برنامج") { Selected = true };
                it.Data["path"] = Paths.Tokenize(path);
                if (!it.Data["path"].StartsWith("%")) continue;
                yield return it;
            }

            // Git identity and SSH keys are secrets, so they are only offered unticked.
            foreach (var f in new[] { new[] { "إعدادات Git", ".gitconfig" }, new[] { "مفاتيح SSH (انسخها بنسخة مقفولة بس)", ".ssh" } })
            {
                var path = Path.Combine(map["USERPROFILE"], f[1]);
                if (f[1] == ".ssh" && Directory.Exists(path))
                {
                    var keys = new Item("more", "folder", f[0], "بدها كلمة سر على النسخة") { Selected = false };
                    keys.Data["path"] = Paths.Tokenize(path);
                    keys.Data["secret"] = "1";
                    yield return keys;
                }
                else if (File.Exists(path))
                {
                    var git = new Item("more", "gitconfig", f[0], ".gitconfig") { Selected = true };
                    git.Data["path"] = Paths.Tokenize(path);
                    yield return git;
                }
            }

            // Programs that run without being installed leave no record, so list the usual folders.
            var portable = new List<string>();
            foreach (var root in new[] { map["DESKTOP"], map["DOWNLOADS"], @"C:\Tools", @"D:\Tools", @"D:\Portable" })
                try
                {
                    if (Directory.Exists(root))
                        portable.AddRange(Directory.GetDirectories(root).Where(d => Directory.GetFiles(d, "*.exe").Length > 0));
                }
                catch (Exception) { }
            foreach (var p in portable.Take(30))
                yield return new Item("more", "info", Path.GetFileName(p), "برنامج محمول محتمل · " + p + " · للتذكير، أضفه كمجلد إذا بدك ياه") { Selected = true };
        }
    }
}
