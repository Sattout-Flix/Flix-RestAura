using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RestAura
{
    // What the user added by hand, remembered between runs.
    public class Prefs
    {
        public Dictionary<string, string> Setups { get; set; }
        public List<string> Folders { get; set; }

        // options
        public bool Offline { get; set; }         // install from the saved installers
        public bool Parallel { get; set; }        // several winget installs at once
        public bool RestorePoint { get; set; }
        public bool Compress { get; set; }
        public string Excludes { get; set; }      // file name patterns, separated by ;
        public string SecondCopy { get; set; }    // folder that gets a copy of each backup
        public bool Shutdown { get; set; }
        public bool Light { get; set; }
        public bool SeenGuide { get; set; }
        public int Accent { get; set; }
        public string FontName { get; set; }      // empty: the program's own font
        public string OwnAccent { get; set; }     // #RRGGBB, when Accent is the last one
        public string Language { get; set; }      // ar, en, or empty until it is chosen
        public Dictionary<string, string> Notes { get; set; }
        public List<string> Essential { get; set; }
        public List<string> Tiles { get; set; }
        public List<string> Removed { get; set; }  // keys of what was taken out of the lists
        public string Verified { get; set; }
        public Dictionary<string, List<string>> Sets { get; set; }
        public bool SameVersion { get; set; }
        public bool RestartAfter { get; set; }
        public double Zoom { get; set; }
        public List<string> Selection { get; set; }  // last backed up item keys
        public string LastBackup { get; set; }
        public bool Updates { get; set; }         // look for new versions
        public string SeenVersion { get; set; }   // whose news were shown

        public Prefs() { Updates = true; Setups = new Dictionary<string, string>(); Folders = new List<string>(); Selection = new List<string>(); Sets = new Dictionary<string, List<string>>(); Notes = new Dictionary<string, string>(); Essential = new List<string>(); Removed = new List<string>(); Tiles = new List<string> { "games" }; Excludes = ""; SecondCopy = ""; }

        static string Folder { get { return Path.Combine(Paths.TestRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RestAura"); } }
        static string FilePath { get { return Path.Combine(Folder, "prefs.json"); } }
        static string Before { get { return FilePath + ".bak"; } }    // as it was one save ago

        static Prefs Read(string file)
        {
            try { return new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(file, Encoding.UTF8)); }
            catch (Exception) { return null; }
        }

        // A damaged file must not cost anyone their settings: it is set aside, and the one before it is used.
        public static Prefs Load()
        {
            if (!File.Exists(FilePath)) return Read(Before) ?? new Prefs();
            var mine = Read(FilePath);
            if (mine != null) return mine;
            try { File.Copy(FilePath, Path.Combine(Folder, "prefs.damaged.json"), true); } catch (Exception) { }
            return Read(Before) ?? new Prefs();
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var js = new JavaScriptSerializer();
            var all = js.Deserialize<Dictionary<string, object>>(js.Serialize(this));
            var whole = false;
            // What another version of RestAura wrote and this one doesn't know stays in the file.
            try
            {
                var there = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(FilePath, Encoding.UTF8));
                whole = there != null;
                foreach (var k in there ?? new Dictionary<string, object>()) if (!all.ContainsKey(k.Key)) all[k.Key] = k.Value;
            }
            catch (Exception) { }
            // Written beside the old one first, so a power cut leaves one of the two whole.
            var fresh = FilePath + ".new";
            File.WriteAllText(fresh, js.Serialize(all), Encoding.UTF8);
            if (File.Exists(FilePath)) File.Replace(fresh, FilePath, whole ? Before : null);
            else File.Move(fresh, FilePath);
        }

        // Before each update. The last five stay. Null when there is nothing to keep yet.
        public static string Keep()
        {
            if (!File.Exists(FilePath)) return null;
            var all = Path.Combine(Folder, "backup");
            var to = Path.Combine(all, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(Folder, "prefs*")) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var old in Directory.GetDirectories(all).OrderByDescending(d => d).Skip(5)) try { Directory.Delete(old, true); } catch (Exception) { }
            return to;
        }

        public static void PutBack(string kept)
        {
            if (kept == null) return;
            foreach (var f in Directory.GetFiles(kept)) File.Copy(f, Path.Combine(Folder, Path.GetFileName(f)), true);
        }

        public static Item CustomFolder(string path)
        {
            var name = Path.GetFileName(path.TrimEnd('\\'));
            var it = new Item("files", "folder", name.Length == 0 ? path : name, path) { Selected = true };
            it.Data["path"] = Paths.Tokenize(path);
            it.Data["custom"] = "1";
            return it;
        }
    }

    // Continuing a restore after a restart.
    public static class Resume
    {
        const string Task = "RestAuraResume";
        static string StateFile(string dir) { return Path.Combine(dir, "restore-state.json"); }

        public static string InstalledExe
        {
            get { return Path.Combine(Updates.InstalledIn() ?? Installer.Usual, "RestAura.exe"); }
        }

        public static List<string> Load(string dir)
        {
            try { return new JavaScriptSerializer().Deserialize<List<string>>(File.ReadAllText(StateFile(dir), Encoding.UTF8)); }
            catch (Exception) { return new List<string>(); }
        }

        public static void Save(string dir, List<string> pending)
        {
            try
            {
                var first = !File.Exists(StateFile(dir));
                File.WriteAllText(StateFile(dir), new JavaScriptSerializer().Serialize(pending), Encoding.UTF8);
                if (first) Register(dir);
            }
            catch (Exception) { }
        }

        // The task starts a copy kept in Program Files, which only administrators can change,
        // never the one in the backup folder.
        static void Register(string dir)
        {
            if (Paths.TestRoot != null) return;
            var self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            Directory.CreateDirectory(Path.GetDirectoryName(InstalledExe));
            if (!self.Equals(InstalledExe, StringComparison.OrdinalIgnoreCase)) File.Copy(self, InstalledExe, true);
            string output;
            Util.Run("schtasks", "/create /tn " + Task + " /sc onlogon /rl highest /f /tr \"\\\"" + InstalledExe +
                "\\\" --resume \\\"" + dir.TrimEnd('\\') + "\\\"\"", out output);
        }

        public static void Clear(string dir)
        {
            try { File.Delete(StateFile(dir)); } catch (Exception) { }
            if (Paths.TestRoot != null) return;
            string output;
            Util.Run("schtasks", "/delete /tn " + Task + " /f", out output);
        }
    }

    // Reusing a Steam library that survived the format.
    public static class Steam
    {
        // Returns the new file text, or null when the library is already listed.
        public static string AddLibrary(string vdf, string library)
        {
            var escaped = library.Replace(@"\", @"\\");
            if (vdf.IndexOf("\"" + escaped + "\"", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            var numbers = Regex.Matches(vdf, "(?m)^\\t\"(\\d+)\"").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();
            var next = numbers.Count == 0 ? 0 : numbers.Max() + 1;
            var end = vdf.LastIndexOf('}');
            if (end < 0) return null;
            var block = "\t\"" + next + "\"\n\t{\n\t\t\"path\"\t\t\"" + escaped + "\"\n\t}\n";
            return vdf.Substring(0, end) + block + vdf.Substring(end);
        }

        // Null when the game's files are not there, so it has to be downloaded.
        public static bool? Link(Item it, out string note)
        {
            note = "";
            var library = it.Get("library");
            long appid;
            if (Util.Fake != null) return null;    // never touch the real Steam settings in a simulation
            if (library == null || !long.TryParse(it.Get("appid"), out appid)) return null;
            if (!Path.IsPathRooted(library) || !File.Exists(Path.Combine(library, @"steamapps\appmanifest_" + appid + ".acf"))) return null;
            var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null) { note = "ملفاتها موجودة، نصّب Steam وأعد المحاولة"; return false; }
            steam = Path.GetFullPath(steam);
            if (library.TrimEnd('\\').Equals(steam.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { note = "موجودة"; return true; }
            var changed = false;
            foreach (var file in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" }.Select(f => Path.Combine(steam, f)))
            {
                if (!File.Exists(file)) continue;
                var text = AddLibrary(File.ReadAllText(file), library);
                if (text == null) continue;
                if (Process.GetProcessesByName("steam").Length > 0) { note = "ملفاتها موجودة، سكّر Steam وأعد المحاولة"; return false; }
                File.Copy(file, file + ".restaura-bak", true);
                File.WriteAllText(file, text, new UTF8Encoding(false));
                changed = true;
            }
            note = changed ? "انربطت المكتبة بدون تنزيل" : "المكتبة مربوطة، بدون تنزيل";
            return true;
        }
    }

    public static class Extras
    {
        const string FontKey = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";

        public static IEnumerable<Item> Windows()
        {
            var keys = new[] {
                new[] { "برامج بدء التشغيل", @"Software\Microsoft\Windows\CurrentVersion\Run", "البرامج اللي بتفتح مع الويندوز" },
                new[] { "ترتيب أيقونات سطح المكتب (جزئي)", @"Software\Microsoft\Windows\Shell\Bags\1\Desktop", "ممكن ويندوز يعيد ترتيبها" },
                new[] { "تثبيتات شريط المهام (جزئي)", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband", "بترجع بس للبرامج المنصّبة بنفس المكان" } };
            foreach (var k in keys)
                using (var open = Registry.CurrentUser.OpenSubKey(k[1]))
                {
                    if (open == null) continue;
                    var it = new Item("windows", "reg", k[0], k[2]) { Selected = true };
                    it.Data["keys"] = @"HKCU\" + k[1];
                    yield return it;
                }

            var roaming = Paths.Map()["APPDATA"];
            foreach (var f in new[] {
                new[] { "مجلد بدء التشغيل", @"Microsoft\Windows\Start Menu\Programs\Startup" },
                new[] { "أيقونات شريط المهام المثبّتة (جزئي)", @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar" } })
            {
                var path = Path.Combine(roaming, f[1]);
                if (!Directory.Exists(path)) continue;
                var it = new Item("windows", "folder", f[0], "اختصارات") { Selected = true };
                it.Data["path"] = Paths.Tokenize(path);
                yield return it;
            }

            // Fonts installed for this user only.
            var fonts = new List<string>();
            using (var k = Registry.CurrentUser.OpenSubKey(FontKey))
                if (k != null)
                    foreach (var name in k.GetValueNames())
                    {
                        var file = k.GetValue(name) as string;
                        if (file != null && Path.IsPathRooted(file) && File.Exists(file)) fonts.Add(name.Replace("*", "").Replace("|", "") + "*" + file);
                    }
            if (fonts.Count > 0)
            {
                var it = new Item("windows", "fonts", "الخطوط اللي نصّبتها", fonts.Count + " خط") { Selected = true };
                it.Data["files"] = string.Join("|", fonts);
                yield return it;
            }

            foreach (var p in Printers()) yield return p;
        }

        static IEnumerable<Item> Printers()
        {
            var list = new List<Item>();
            using (var q = new ManagementObjectSearcher("SELECT Name, DriverName, PortName FROM Win32_Printer"))
            using (var res = q.Get())
                foreach (ManagementObject o in res)
                {
                    string name = Convert.ToString(o["Name"]), driver = Convert.ToString(o["DriverName"]), port = Convert.ToString(o["PortName"]);
                    if (Regex.IsMatch(name + " " + driver, "Microsoft|OneNote|Fax|PDF|XPS|AnyDesk", RegexOptions.IgnoreCase)) continue;
                    var it = new Item("windows", "printer", "طابعة: " + name, driver + " · " + port) { Selected = true };
                    it.Data["printer"] = name; it.Data["driver"] = driver; it.Data["port"] = port;
                    list.Add(it);
                }
            return list;
        }

        public static void InstallFonts(Item it, string saved)
        {
            var folder = Path.Combine(Paths.Map()["LOCALAPPDATA"], @"Microsoft\Windows\Fonts");
            Directory.CreateDirectory(folder);
            if (Util.Fake != null) { Util.Fake("fonts", "register"); return; }
            using (var k = Registry.CurrentUser.CreateSubKey(FontKey))
                foreach (var pair in it.Get("files").Split('|'))
                {
                    var parts = pair.Split('*');
                    var from = Path.Combine(saved, Path.GetFileName(parts[1]));
                    if (!File.Exists(from)) continue;
                    var to = Path.Combine(folder, Path.GetFileName(parts[1]));
                    if (!File.Exists(to)) File.Copy(from, to);
                    k.SetValue(parts[0], to);
                }
        }

        public static bool AddPrinter(Item it, out string note)
        {
            // Values travel as environment variables, so a printer name can never become part of the script.
            Environment.SetEnvironmentVariable("RA_NAME", it.Get("printer"));
            Environment.SetEnvironmentVariable("RA_DRIVER", it.Get("driver"));
            Environment.SetEnvironmentVariable("RA_PORT", it.Get("port"));
            var script = "$ErrorActionPreference='Stop'; " +
                "if (Get-Printer -Name $env:RA_NAME -ErrorAction SilentlyContinue) { exit 0 }; " +
                "Add-PrinterDriver -Name $env:RA_DRIVER; " +
                "if (-not (Get-PrinterPort -Name $env:RA_PORT -ErrorAction SilentlyContinue)) { " +
                "if ($env:RA_PORT -match '(\\d+\\.){3}\\d+') { Add-PrinterPort -Name $env:RA_PORT -PrinterHostAddress $Matches[0] } else { exit 2 } }; " +
                "Add-Printer -Name $env:RA_NAME -DriverName $env:RA_DRIVER -PortName $env:RA_PORT";
            string output;
            var code = Util.Run("powershell", "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)), out output);
            note = code == 0 ? "انضافت" : "وصّل الطابعة وأعد المحاولة";
            return code == 0;
        }

        // Games that belong to launchers without a readable install list.
        public static string Launcher(string publisher, string key, string name)
        {
            if (Regex.IsMatch(name, "Launcher|Riot Client|Ubisoft Connect|Social Club|Vanguard", RegexOptions.IgnoreCase)) return null;
            if (key.StartsWith("Uplay Install ")) return "Ubisoft Connect";
            if (publisher.IndexOf("Riot Games", StringComparison.OrdinalIgnoreCase) >= 0) return "Riot Client";
            if (publisher.IndexOf("Rockstar", StringComparison.OrdinalIgnoreCase) >= 0) return "Rockstar Games Launcher";
            return null;
        }
    }

    // A page listing what was on the computer, readable on a phone.
    public static class Report
    {
        public const string FileName = "report.html";

        public static void Write(string dir, Manifest m)
        {
            var titles = new[] {
                new[] { "programs", "البرامج" }, new[] { "games", "الألعاب" }, new[] { "drivers", "التعريفات" },
                new[] { "windows", "إعدادات ويندوز" }, new[] { "appsettings", "إعدادات البرامج" }, new[] { "saves", "سيفات الألعاب" },
                new[] { "files", "ملفاتي" }, new[] { "wifi", "الواي فاي" }, new[] { "browser", "المتصفح" }, new[] { "more", "أشياء تانية" }, new[] { "accounts", "حساباتك" } };
            var h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"" + Lang.Code + "\" dir=\"" + (Lang.English ? "ltr" : "rtl") + "\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>RestAura</title>");
            h.Append("<style>body{background:#0b0e13;color:#f3f4f6;font-family:Segoe UI,sans-serif;margin:0 auto;max-width:720px;padding:16px}h1{color:#ff8a1f}" +
                     "details{background:#171b24;border:1px solid #262b36;border-radius:14px;padding:12px 16px;margin:10px 0}summary{font-weight:700;cursor:pointer}" +
                     "li{margin:8px 0;word-break:break-word}small{color:#8b93a3;display:block}a{color:#ffb066}</style></head><body><h1>RestAura</h1>");
            h.Append("<p>" + E(m.Computer) + " · " + E(m.Created) + "</p>");
            foreach (var t in titles)
            {
                var list = m.Items.Where(i => i.Section == t[0]).OrderBy(i => i.Name).ToList();
                if (list.Count == 0) continue;
                h.Append("<details><summary>" + Lang.T(t[1]) + " (" + list.Count + ")</summary><ul>");
                foreach (var i in list)
                {
                    h.Append("<li><bdi>" + E(i.ShowName) + "</bdi>");
                    if (i.Get("ok") == "0") h.Append(" ✗");
                    var url = i.Get("url");
                    if (IsWeb(url)) h.Append(" · <a href=\"" + E(url) + "\">" + Lang.T("الموقع") + "</a>");
                    h.Append("<small><bdi>" + E(i.ShowInfo) + "</bdi></small></li>");
                }
                h.Append("</ul></details>");
            }
            h.Append("</body></html>");
            File.WriteAllText(Path.Combine(dir, FileName), h.ToString(), Encoding.UTF8);
        }

        public static void WriteRestore(string dir, List<Item> done)
        {
            var h = new StringBuilder("<!DOCTYPE html><html lang=\"" + Lang.Code + "\" dir=\"" + (Lang.English ? "ltr" : "rtl") + "\"><head><meta charset=\"utf-8\"><title>RestAura</title><style>body{background:#0b0e13;color:#f3f4f6;font-family:Segoe UI;max-width:760px;margin:auto;padding:16px}td{padding:6px 10px;border-bottom:1px solid #262b36}</style></head><body>");
            var ok = done.Count(i => i.Status.StartsWith("✓"));
            h.Append("<h1>" + Lang.T("تقرير الإرجاع") + "</h1><p>" + Lang.T("رجع " + ok + " من " + done.Count) + "</p><table>");
            foreach (var i in done.OrderBy(i => i.Status.StartsWith("✓")))
                h.Append("<tr><td><bdi>" + E(i.ShowName) + "</bdi></td><td>" + E(i.Status.Length > 0 ? i.ShowStatus : Lang.T("ما انعمل")) + "</td></tr>");
            h.Append("</table></body></html>");
            try { File.WriteAllText(Path.Combine(dir, "restore-report.html"), h.ToString(), Encoding.UTF8); }
            catch (Exception) { }
        }

        static string E(string s) { return WebUtility.HtmlEncode(s ?? ""); }

        public static bool IsWeb(string url)
        {
            Uri u;
            return url != null && Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && url.IndexOf('"') < 0;
        }
    }
}
