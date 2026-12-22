using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RestAura
{
    // More things worth keeping, how the programs are used, and how ready the computer is.
    public static class Plus
    {
        public static IEnumerable<Item> Find()
        {
            var map = Paths.Map();
            var sticky = Path.Combine(map["LOCALAPPDATA"], @"Packages\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe\LocalState");
            if (Directory.Exists(sticky)) yield return Folder("more", "ملاحظات Sticky Notes", "سكّر الملاحظات قبل النسخ", sticky);

            if (Variables().Count > 0) yield return new Item("more", "env", "متغيرات البيئة والـ PATH", "بدون أي متغيّر اسمه مفتاح أو كلمة سر") { Selected = true };

            var pins = Path.Combine(map["APPDATA"], @"Microsoft\Windows\Recent\AutomaticDestinations\f01b4d95cf55d32a.automaticDestinations-ms");
            if (File.Exists(pins))
            {
                var it = new Item("windows", "quickaccess", "المجلدات المثبّتة بالوصول السريع", "مع المجلدات المستعملة مؤخراً") { Selected = true };
                it.Data["path"] = Paths.Tokenize(pins);
                yield return it;
            }

            if (HostLines(SystemHosts()).Count > 0) yield return new Item("more", "hosts", "ملف hosts", "بينضاف الناقص منه بس") { Selected = true };

            var links = Associations();
            if (links.Count > 0)
            {
                var it = new Item("more", "assoc", "البرنامج الافتراضي لكل نوع ملف", links.Count + " نوع · قائمة للرجوع إلها") { Selected = true };
                it.Data["list"] = string.Join("\n", links);
                yield return it;
            }

            foreach (var e in new[] {
                new[] { "PCSX2", "DOCUMENTS", "PCSX2" }, new[] { "PPSSPP", "DOCUMENTS", "PPSSPP" }, new[] { "Dolphin", "DOCUMENTS", "Dolphin Emulator" },
                new[] { "Dolphin", "APPDATA", "Dolphin Emulator" }, new[] { "RetroArch", "APPDATA", "RetroArch" }, new[] { "Ryujinx", "APPDATA", "Ryujinx" },
                new[] { "yuzu", "APPDATA", "yuzu" }, new[] { "Cemu", "APPDATA", "Cemu" }, new[] { "DuckStation", "DOCUMENTS", "DuckStation" },
                new[] { "Xenia", "DOCUMENTS", "Xenia" }, new[] { "melonDS", "APPDATA", "melonDS" } })
            {
                var path = Path.Combine(map[e[1]], e[2]);
                if (Directory.Exists(path)) yield return Folder("saves", "محاكي " + e[0], "حفظ وإعدادات المحاكي", path);
            }
        }

        static Item Folder(string section, string name, string info, string path)
        {
            var it = new Item(section, "folder", name, info) { Selected = true };
            it.Data["path"] = Paths.Tokenize(path);
            return it;
        }

        // ---------- environment variables ----------
        static readonly Regex Secret = new Regex("key|token|secret|pass|pwd|auth|credential", RegexOptions.IgnoreCase);

        static Dictionary<string, string> Variables()
        {
            var result = new Dictionary<string, string>();
            using (var key = Registry.CurrentUser.OpenSubKey("Environment"))
            {
                if (key == null) return result;
                foreach (var name in key.GetValueNames())
                {
                    if (name.Length == 0 || Secret.IsMatch(name) || name.StartsWith("TEMP") || name == "TMP" || name.StartsWith("OneDrive")) continue;
                    result[name] = Convert.ToString(key.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames));
                }
            }
            return result;
        }

        public static void ExportVariables(string folder)
        {
            File.WriteAllText(Path.Combine(folder, "env.json"), new JavaScriptSerializer().Serialize(Variables()), Encoding.UTF8);
        }

        // Adds what is missing and never replaces what the new Windows already set.
        public static bool RestoreVariables(string folder, out string note)
        {
            var saved = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(folder, "env.json"), Encoding.UTF8));
            note = "رجعت، بتبين بعد إعادة تسجيل الدخول";
            if (Paths.TestRoot != null) return true;
            var now = Variables();
            foreach (var pair in saved.Where(p => !Secret.IsMatch(p.Key)))
            {
                string have;
                if (pair.Key.Equals("Path", StringComparison.OrdinalIgnoreCase))
                {
                    now.TryGetValue(pair.Key, out have);
                    var parts = (have ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    parts.AddRange(pair.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(p => !parts.Contains(p, StringComparer.OrdinalIgnoreCase)));
                    Environment.SetEnvironmentVariable(pair.Key, string.Join(";", parts), EnvironmentVariableTarget.User);
                }
                else if (!now.ContainsKey(pair.Key)) Environment.SetEnvironmentVariable(pair.Key, pair.Value, EnvironmentVariableTarget.User);
            }
            return true;
        }

        // ---------- hosts ----------
        public static string SystemHosts() { return Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts"); }

        static List<string> HostLines(string file)
        {
            try { return File.Exists(file) ? File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList() : new List<string>(); }
            catch (Exception) { return new List<string>(); }
        }

        public static bool RestoreHosts(string folder, out string note)
        {
            var target = Paths.TestRoot == null ? SystemHosts() : Path.Combine(Paths.TestRoot, "hosts");
            var have = HostLines(target);
            var add = HostLines(Path.Combine(folder, "hosts")).Where(l => !have.Contains(l, StringComparer.OrdinalIgnoreCase)).ToList();
            if (add.Count > 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.AppendAllText(target, "\r\n# RestAura\r\n" + string.Join("\r\n", add) + "\r\n");
            }
            note = "انضاف " + add.Count + " سطر";
            return true;
        }

        // ---------- which program opens which file ----------
        static List<string> Associations()
        {
            var result = new List<string>();
            using (var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts"))
            {
                if (root == null) return result;
                foreach (var ext in root.GetSubKeyNames())
                    using (var choice = root.OpenSubKey(ext + @"\UserChoice"))
                    {
                        var id = choice == null ? null : choice.GetValue("ProgId") as string;
                        if (id != null && !id.StartsWith("AppX")) result.Add(ext + "  →  " + id.Replace("Applications\\", ""));
                    }
            }
            return result;
        }

        // ---------- when each program was last opened, and how big it is ----------
        static string Plain(string name)
        {
            return Regex.Replace(Regex.Replace((name ?? "").ToLowerInvariant(), @"\([^)]*\)|\b(x64|x86|64-bit|32-bit|launcher|software)\b|\bv?\d+(\.\d+)+\b", " "), @"[^a-z0-9]", "");
        }

        static string Rot13(string s)
        {
            return new string(s.Select(c => c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c).ToArray());
        }

        // Windows counts program launches under UserAssist; names there are lightly scrambled.
        static Dictionary<string, DateTime> LastOpened()
        {
            var result = new Dictionary<string, DateTime>();
            foreach (var guid in new[] { "{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}", "{F4E57C4B-2036-45F0-A9AB-443BCFE33D9F}" })
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\" + guid + @"\Count"))
                {
                    if (key == null) continue;
                    foreach (var value in key.GetValueNames())
                    {
                        var data = key.GetValue(value) as byte[];
                        if (data == null || data.Length < 68) continue;
                        var ticks = BitConverter.ToInt64(data, 60);
                        if (ticks <= 0) continue;
                        var path = Rot13(value);
                        var name = Plain(Path.GetFileNameWithoutExtension(path.Split('\\').Last()));
                        if (name.Length < 3) continue;
                        DateTime when;
                        try { when = DateTime.FromFileTime(ticks); }
                        catch (ArgumentException) { continue; }
                        if (!result.ContainsKey(name) || result[name] < when) result[name] = when;
                    }
                }
            return result;
        }

        static Dictionary<string, long> Sizes()
        {
            var result = new Dictionary<string, long>();
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    using (var list = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (list == null) continue;
                        foreach (var id in list.GetSubKeyNames())
                            using (var key = list.OpenSubKey(id))
                            {
                                if (key == null) continue;
                                var name = Plain(key.GetValue("DisplayName") as string);
                                var size = key.GetValue("EstimatedSize");
                                if (name.Length >= 3 && size is int && (int)size > 0) result[name] = (long)(int)size * 1024;
                            }
                    }
            return result;
        }

        public static void Usage(List<Item> items)
        {
            Dictionary<string, DateTime> opened;
            Dictionary<string, long> sizes;
            try { opened = LastOpened(); sizes = Sizes(); }
            catch (Exception) { return; }
            foreach (var it in items.Where(i => i.Section == "programs"))
            {
                var name = Plain(it.Name);
                if (name.Length < 3) continue;
                var hit = opened.Where(p => p.Key == name || p.Key.Length >= 5 && name.Contains(p.Key) || name.Length >= 5 && p.Key.Contains(name)).Select(p => p.Value).ToList();
                if (hit.Count > 0) it.Data["used"] = hit.Max().ToString("yyyy-MM-dd");
                if (sizes.ContainsKey(name)) it.Data["disk"] = sizes[name].ToString();
            }
        }

        public static string Ago(string date)
        {
            DateTime when;
            if (!DateTime.TryParse(date, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out when)) return "";
            var days = (int)(DateTime.Today - when.Date).TotalDays;
            return days <= 0 ? "اليوم" : days < 30 ? "من " + days + " يوم" : days < 365 ? "من " + (days / 30) + " شهر" : "من أكتر من سنة";
        }

        // ---------- ready to format? ----------
        public class Check
        {
            public int Points;
            public bool Done;
            public string Text;
        }

        public static List<Check> Readiness(Prefs prefs)
        {
            var dir = prefs.LastBackup;
            Manifest m = null;
            try { if (dir != null) m = Manifest.Load(dir); }
            catch (Exception) { }
            var system = Path.GetPathRoot(Environment.SystemDirectory);
            var age = 999.0;
            DateTime made;
            if (m != null && DateTime.TryParse(m.Created, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out made))
                age = (DateTime.Now - made).TotalDays;
            return new List<Check> {
                new Check { Points = 30, Done = m != null, Text = "في نسخة وموصولة بالجهاز" },
                new Check { Points = 20, Done = m != null && !Path.GetPathRoot(dir).Equals(system, StringComparison.OrdinalIgnoreCase), Text = "النسخة مو على قرص الويندوز" },
                new Check { Points = 15, Done = m != null && age < 30, Text = "النسخة عمرها أقل من شهر" },
                new Check { Points = 15, Done = m != null && !m.Incomplete && !m.Items.Any(i => i.Get("ok") == "0"), Text = "النسخة كاملة بدون أي فشل" },
                new Check { Points = 15, Done = m != null && prefs.Verified == dir, Text = "النسخة انفحصت ونجحت" },
                new Check { Points = 5, Done = m != null && Directory.Exists(Path.Combine(Path.GetPathRoot(dir), "NetDrivers")), Text = "تعريف النت محطوط على الفلاشة (من «أدوات»)" } };
        }

        // ---------- what is still missing after the format ----------
        public static string Missing(List<Item> saved)
        {
            var now = new HashSet<string>(Scanner.ScanAll(s => { }).Select(i => i.Section + "|" + i.Name), StringComparer.OrdinalIgnoreCase);
            var b = new StringBuilder();
            var total = 0;
            foreach (var group in saved.Where(i => new[] { "programs", "games", "drivers", "wifi", "browser" }.Contains(i.Section) && !now.Contains(i.Section + "|" + i.Name)).GroupBy(i => i.Section))
            {
                b.AppendLine().AppendLine(new Dictionary<string, string> { { "programs", "برامج" }, { "games", "ألعاب" }, { "drivers", "تعريفات" }, { "wifi", "واي فاي" }, { "browser", "المتصفح" } }[group.Key] + " (" + group.Count() + ")");
                foreach (var i in group) { b.AppendLine("☐ " + i.Name); total++; }
            }
            return total == 0 ? "✓ كل البرامج والألعاب والتعريفات اللي بالنسخة موجودة على الجهاز." : "لسا ناقص " + total + ":" + b;
        }
    }
}
