using System;
using System.Collections.Generic;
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
    // Browser add-ons and bookmarks, developer tools, scheduled tasks, device software and game extras.
    public static class More
    {
        static readonly string[][] Browsers = {
            new[] { "Chrome", @"Google\Chrome\User Data", "https://chromewebstore.google.com/detail/" },
            new[] { "Edge", @"Microsoft\Edge\User Data", "https://microsoftedge.microsoft.com/addons/detail/" },
            new[] { "Brave", @"BraveSoftware\Brave-Browser\User Data", "https://chromewebstore.google.com/detail/" } };

        static Dictionary<string, object> Json(string file)
        {
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 }.DeserializeObject(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        static IEnumerable<string> Profiles(string userData)
        {
            if (!Directory.Exists(userData)) return new string[0];
            return Directory.GetDirectories(userData).Where(d => Path.GetFileName(d) == "Default" || Path.GetFileName(d).StartsWith("Profile "));
        }

        public static IEnumerable<Item> Browser()
        {
            var local = Paths.Map()["LOCALAPPDATA"];
            var seen = new HashSet<string>();
            foreach (var b in Browsers)
                foreach (var profile in Profiles(Path.Combine(local, b[1])))
                {
                    var marks = Path.Combine(profile, "Bookmarks");
                    if (File.Exists(marks))
                    {
                        var it = new Item("browser", "bookmarks", "مفضلة " + b[0] + " (" + Path.GetFileName(profile) + ")", "ملف بيتستورد بأي متصفح") { Selected = true };
                        it.Data["path"] = Paths.Tokenize(marks);
                        yield return it;
                    }
                    var extensions = Path.Combine(profile, "Extensions");
                    if (!Directory.Exists(extensions)) continue;
                    foreach (var ext in Directory.GetDirectories(extensions))
                    {
                        var id = Path.GetFileName(ext);
                        if (!Regex.IsMatch(id, "^[a-p]{32}$") || !seen.Add(b[0] + id)) continue;
                        var version = Directory.GetDirectories(ext).LastOrDefault();
                        var manifest = version == null ? null : Json(Path.Combine(version, "manifest.json"));
                        if (manifest == null || !manifest.ContainsKey("name")) continue;
                        var name = Convert.ToString(manifest["name"]);
                        if (name.StartsWith("__MSG_")) name = Message(version, manifest, name) ?? id;
                        var item = new Item("browser", "extension", name, "إضافة " + b[0]) { Selected = true };
                        item.Data["url"] = b[2] + id;
                        item.Data["id"] = id;
                        var picture = Icons.FromExtension(version, manifest);
                        if (picture != null) item.Data["icon"] = picture;
                        yield return item;
                    }
                }
        }

        static string Message(string folder, Dictionary<string, object> manifest, string name)
        {
            var key = name.Substring(6).TrimEnd('_');
            var locale = manifest.ContainsKey("default_locale") ? Convert.ToString(manifest["default_locale"]) : "en";
            var messages = Json(Path.Combine(folder, "_locales", locale, "messages.json"));
            if (messages == null) return null;
            var hit = messages.FirstOrDefault(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value as Dictionary<string, object>;
            return hit != null && hit.ContainsKey("message") ? Convert.ToString(hit["message"]) : null;
        }

        // The standard bookmarks file every browser can import.
        public static string BookmarksHtml(string jsonFile)
        {
            var root = Json(jsonFile);
            var h = new StringBuilder("<!DOCTYPE NETSCAPE-Bookmark-file-1>\n<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n<TITLE>Bookmarks</TITLE>\n<H1>Bookmarks</H1>\n<DL><p>\n");
            foreach (var node in ((Dictionary<string, object>)root["roots"]).Values.OfType<Dictionary<string, object>>()) Node(h, node);
            return h.Append("</DL><p>\n").ToString();
        }

        static void Node(StringBuilder h, Dictionary<string, object> n)
        {
            var name = WebUtility.HtmlEncode(n.ContainsKey("name") ? Convert.ToString(n["name"]) : "");
            if (n.ContainsKey("url")) { h.Append("<DT><A HREF=\"" + WebUtility.HtmlEncode(Convert.ToString(n["url"])) + "\">" + name + "</A>\n"); return; }
            if (!n.ContainsKey("children")) return;
            h.Append("<DT><H3>" + name + "</H3>\n<DL><p>\n");
            foreach (var child in ((object[])n["children"]).OfType<Dictionary<string, object>>()) Node(h, child);
            h.Append("</DL><p>\n");
        }

        // Package names are checked so that a backup file can never add arguments to a command.
        public static bool SafePackage(string name) { return Regex.IsMatch(name ?? "", @"^@?[A-Za-z0-9][A-Za-z0-9._/\-]*(==[A-Za-z0-9.+!\-]+)?$"); }

        static Item List(string kind, string title, IEnumerable<string> names)
        {
            var list = names.Where(SafePackage).Distinct().ToList();
            if (list.Count == 0) return null;
            var it = new Item("more", kind, title, list.Count + " حزمة: " + string.Join("، ", list.Take(6))) { Selected = true };
            it.Data["list"] = string.Join("|", list);
            return it;
        }

        static IEnumerable<string> Lines(string command)
        {
            string output;
            if (Util.Run("cmd", "/c " + command, out output) != 0) return new string[0];
            return output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);
        }

        public static IEnumerable<Item> Developer()
        {
            var items = new[] {
                List("vscode", "إضافات VS Code", Lines("code --list-extensions 2>nul")),
                List("pip", "حزم Python", Lines("python -m pip list --not-required --format=freeze 2>nul").Where(l => l.Contains("==") && !l.StartsWith("pip=="))),
                List("npm", "حزم Node العامة", Lines("npm ls -g --depth=0 --parseable 2>nul").Skip(1)
                    .Select(p => { var k = p.LastIndexOf(@"node_modules\", StringComparison.OrdinalIgnoreCase); return k < 0 ? "" : p.Substring(k + 13).Replace('\\', '/'); })
                    .Where(n => n != "npm" && n != "corepack")) };
            return items.Where(i => i != null);
        }

        public static IEnumerable<Item> Tasks()
        {
            string output;
            Util.Run("schtasks", "/query /fo csv /nh", out output);
            // Only tasks in the top folder: the ones Windows ships live in sub folders.
            foreach (var name in output.Split('\n').Select(l => Regex.Match(l, "^\"\\\\([^\\\\\"]+)\"")).Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct())
            {
                if (Regex.IsMatch(name, "^(RestAura|OneDrive|MicrosoftEdge|GoogleUpdat|Adobe|NvTm|NvDriver|NvProfile|NvNode|NVIDIA|CreateExplorer|User_Feed)", RegexOptions.IgnoreCase)) continue;
                var it = new Item("more", "task", name, "مهمة مجدولة · راجعها قبل ما ترجّعها");
                it.Selected = false;
                yield return it;
            }
        }

        static Item Folder(string section, string name, string path, string info, bool on)
        {
            var it = new Item(section, "folder", name, info) { Selected = on };
            it.Data["path"] = Paths.Tokenize(path);
            if (!it.Data["path"].StartsWith("%")) it.Data["custom"] = "1";
            return it;
        }

        public static IEnumerable<Item> Devices()
        {
            var map = Paths.Map();
            var known = new[] {
                new[] { "إعدادات كرت الشاشة NVIDIA", "PROGRAMDATA", @"NVIDIA Corporation\Drs" },
                new[] { "بروفايلات Corsair iCUE", "APPDATA", @"Corsair\CUE5" },
                new[] { "إعدادات Logitech G HUB", "LOCALAPPDATA", "LGHUB" },
                new[] { "إعدادات Razer", "PROGRAMDATA", "Razer" } };
            foreach (var k in known)
            {
                var path = Path.Combine(map[k[1]], k[2]);
                if (Directory.Exists(path)) yield return Folder("more", k[0], path, "إعدادات أجهزة", true);
            }
            var drives = Registry.CurrentUser.OpenSubKey("Network");
            if (drives != null && drives.SubKeyCount > 0)
            {
                var it = new Item("more", "reg", "الأقراص الشبكية", drives.SubKeyCount + " قرص") { Selected = true };
                it.Data["keys"] = @"HKCU\Network";
                yield return it;
            }

            var defaults = new List<string>();
            foreach (var pair in new[] { new[] { "المتصفح", @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice" },
                                         new[] { "الفيديو", @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.mp4\UserChoice" },
                                         new[] { "الصور", @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoice" },
                                         new[] { "PDF", @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\UserChoice" } })
                using (var k = Registry.CurrentUser.OpenSubKey(pair[1]))
                    if (k != null) defaults.Add(pair[0] + ": " + k.GetValue("ProgId"));
            if (defaults.Count > 0)
                yield return new Item("more", "defaults", "البرامج الافتراضية", string.Join(" · ", defaults)) { Selected = true };

            foreach (var q in new[] { new[] { "جهاز صوت", "SELECT Name FROM Win32_SoundDevice" },
                                      new[] { "شاشة", "SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController" } })
            {
                var found = new List<Item>();
                try
                {
                    using (var s = new ManagementObjectSearcher(q[1]))
                    using (var res = s.Get())
                        foreach (ManagementObject o in res)
                        {
                            var info = q[0] + " · للتذكير فقط";
                            if (q[0] == "شاشة" && o["CurrentHorizontalResolution"] != null)
                                info = o["CurrentHorizontalResolution"] + "×" + o["CurrentVerticalResolution"] + " @ " + o["CurrentRefreshRate"] + "Hz · للتذكير فقط";
                            found.Add(new Item("more", "info", Convert.ToString(o["Name"]), info) { Selected = true });
                        }
                }
                catch (Exception) { }
                foreach (var i in found) yield return i;
            }
        }

        public static IEnumerable<Item> GameExtras()
        {
            var map = Paths.Map();
            if (Directory.Exists(map["LOCALAPPDATA"]))
                foreach (var d in new DirectoryInfo(map["LOCALAPPDATA"]).GetDirectories())
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var config = Path.Combine(d.FullName, @"Saved\Config");
                    if (Directory.Exists(config)) yield return Folder("saves", d.Name + " (إعدادات اللعبة)", config, "الجرافيكس والأزرار", true);
                }
            foreach (var library in Libraries())
            {
                var workshop = Path.Combine(library, @"steamapps\workshop\content");
                if (Directory.Exists(workshop)) yield return Folder("saves", "مودات Steam Workshop (" + Path.GetPathRoot(library) + ")", workshop, "مودات", false);
                var common = Path.Combine(library, @"steamapps\common");
                if (!Directory.Exists(common)) continue;
                foreach (var game in Directory.GetDirectories(common))
                {
                    var mods = Path.Combine(game, "Mods");
                    if (Directory.Exists(mods) && Directory.EnumerateFileSystemEntries(mods).Any())
                        yield return Folder("saves", "مودات " + Path.GetFileName(game), mods, "مودات", false);
                }
            }
        }

        static IEnumerable<string> Libraries()
        {
            var steam = Paths.SteamDir;
            if (steam == null) return new string[0];
            var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steam };
            var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return libs;
        }

        // ---------- restore ----------
        public static bool Packages(Item it, out string note)
        {
            var list = it.Get("list").Split('|').Where(SafePackage).ToList();
            var command = it.Kind == "vscode" ? "code --install-extension " : it.Kind == "pip" ? "python -m pip install " : "npm install -g ";
            var failed = 0;
            foreach (var name in list)
            {
                if (Util.Cancel) break;
                string output;
                if (Util.Run("cmd", "/c " + command + name, out output) != 0) failed++;
            }
            note = failed == 0 ? "تنصّب " + list.Count : failed + " من " + list.Count + " ما تنصّب (نصّب البرنامج الأساسي أول)";
            return failed == 0;
        }
    }
}
