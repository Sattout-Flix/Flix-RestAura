using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml;
using Microsoft.Win32;

namespace RestAura
{
    public static class Scanner
    {
        public static List<Item> ScanAll(Action<string> log)
        {
            var all = new List<Item>();
            // Games go first: it finds the Steam folder, which other steps rely on.
            Step(all, log, "عم دوّر على الألعاب...", Games);

            // The rest only read, and most of their time is spent waiting on other programs, so they run together.
            var names = new[] { "البرامج", "التعريفات", "إعدادات ويندوز", "إعدادات البرامج", "سيفات الألعاب", "ملفاتك", "الواي فاي",
                "المتصفح", "أدوات البرمجة", "الأجهزة", "المهام المجدولة", "مودات الألعاب", "برامجك المفضلة" };
            var steps = Together(Programs, Drivers, WindowsSettings, AppSettings, Saves, PersonalFiles, Wifi,
                More.Browser, More.Developer, More.Devices, More.Tasks, More.GameExtras, Favorites.Find);
            var extras = Together(Plus.Find)[0];
            var waiting = steps.ToList();
            while (waiting.Count > 0)
            {
                var left = string.Join("، ", waiting.Select(w => names[Array.IndexOf(steps, w)]).Take(3));
                log("عم أفحص: " + left + (waiting.Count > 3 ? "..." : ""));
                waiting.RemoveAt(Task.WaitAny(waiting.ToArray()));
            }
            // Results keep their usual order, whichever finished first.
            foreach (var step in steps) Collect(all, log, step);
            log("عم جيب أيقونات البرامج...");
            Icons.Fill(all);
            Collect(all, log, extras);
            Plus.Usage(all);
            Familiar.Mark(all, true);
            all.AddRange(Accounts(all));
            return all;
        }

        static Task<List<Item>>[] Together(params Func<IEnumerable<Item>>[] steps)
        {
            return steps.Select(f => Task.Factory.StartNew(() => f().ToList(), TaskCreationOptions.LongRunning)).ToArray();
        }

        static void Collect(List<Item> all, Action<string> log, Task<List<Item>> step)
        {
            try { all.AddRange(step.Result); }
            catch (AggregateException ex) { log("ما قدرت أكمل هالخطوة: " + ex.InnerException.Message); }
        }
        static void Step(List<Item> all, Action<string> log, string msg, Func<IEnumerable<Item>> f)
        {
            log(msg);
            try { all.AddRange(f().ToList()); }
            catch (Exception ex) { log("ما قدرت أكمل هالخطوة: " + ex.Message); }
        }

        // ---------- programs ----------
        class Installed { public string Name, Version, Publisher, Key, Url, Icon, At; }

        // Where a program is installed: what it says itself, or the folder of its icon or uninstaller.
        static string Place(RegistryKey key)
        {
            var said = (Convert.ToString(key.GetValue("InstallLocation")) ?? "").Trim().Trim('"');
            if (Regex.IsMatch(said, @"^[A-Za-z]:\\.") && Directory.Exists(said)) return said.TrimEnd('\\');
            foreach (var value in new[] { "DisplayIcon", "UninstallString" })
            {
                var m = Regex.Match(Convert.ToString(key.GetValue(value)) ?? "", @"[A-Za-z]:\\[^""<>|]*?\.(exe|ico|dll)", RegexOptions.IgnoreCase);
                if (!m.Success || Shared(m.Value) || !File.Exists(m.Value)) continue;
                return Path.GetDirectoryName(m.Value);
            }
            return null;
        }

        // Installers keep icons and uninstallers in these, whatever drive the program is on.
        static bool Shared(string path)
        {
            return new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.CommonApplicationData }
                .Any(f => path.StartsWith(Environment.GetFolderPath(f) + "\\", StringComparison.OrdinalIgnoreCase));
        }

        static List<Installed> ReadUninstall()
        {
            var list = new List<Installed>();
            var roots = new[] {
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall") };
            foreach (var r in roots)
                using (var k = r.Item1.OpenSubKey(r.Item2))
                {
                    if (k == null) continue;
                    foreach (var sub in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(sub))
                        {
                            var name = s.GetValue("DisplayName") as string;
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (Convert.ToString(s.GetValue("SystemComponent")) == "1") continue;
                            if (s.GetValue("ParentKeyName") != null || s.GetValue("ReleaseType") != null) continue;
                            list.Add(new Installed
                            {
                                Name = name.Trim(), Key = sub,
                                Version = Convert.ToString(s.GetValue("DisplayVersion")),
                                Publisher = Convert.ToString(s.GetValue("Publisher")),
                                Url = Convert.ToString(s.GetValue("URLInfoAbout") ?? s.GetValue("HelpLink")),
                                Icon = s.GetValue("DisplayIcon") as string,
                                At = Place(s)
                            });
                        }
                }
            return list.GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        static string Norm(string s)
        {
            s = Regex.Replace(s ?? "", @"\(.*?\)|\b(x64|x86|64-bit|32-bit|version)\b|\bv?\d+(\.\d+)+\b", "", RegexOptions.IgnoreCase);
            return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }

        static IEnumerable<Item> Programs()
        {
            var result = new List<Item>();
            var prefs = Prefs.Load();
            var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // id -> source
            var tmp = Path.Combine(Path.GetTempPath(), "restaura-winget-" + Guid.NewGuid().ToString("N") + ".json");
            string output;
            Util.Run("winget", "export --include-versions -o \"" + tmp + "\" --accept-source-agreements --disable-interactivity", out output, Encoding.UTF8);
            if (File.Exists(tmp))
            {
                var root = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(tmp));
                foreach (Dictionary<string, object> src in (object[])root["Sources"])
                {
                    var source = (string)((Dictionary<string, object>)src["SourceDetails"])["Name"];
                    foreach (Dictionary<string, object> p in (object[])src["Packages"])
                        {
                            ids[(string)p["PackageIdentifier"]] = source;
                            if (p.ContainsKey("Version")) versions[(string)p["PackageIdentifier"]] = Convert.ToString(p["Version"]);
                        }
                }
                File.Delete(tmp);
            }

            // "winget list" gives the display name that belongs to each exported id.
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Util.Run("winget", "list --accept-source-agreements --disable-interactivity", out output, Encoding.UTF8);
            foreach (var raw in output.Split('\n'))
            {
                var line = raw.Substring(raw.LastIndexOf('\r', Math.Max(0, raw.Length - 2)) + 1).TrimEnd();
                foreach (Match m in Regex.Matches(line, @"(?<=\s)\S+(?=\s|$)"))
                    if (ids.ContainsKey(m.Value) && !names.ContainsKey(m.Value))
                    {
                        names[m.Value] = line.Substring(0, m.Index).Trim().TrimEnd('…');
                        break;
                    }
            }

            var reg = ReadUninstall();
            var used = new HashSet<Installed>();
            foreach (var kv in ids)
            {
                string name;
                if (!names.TryGetValue(kv.Key, out name) || name.Length == 0) name = kv.Key;
                var n = Norm(name);
                var hits = reg.Where(i => n.Length > 2 && (Norm(i.Name) == n || (name.Length > 25 && Norm(i.Name).StartsWith(n)))).ToList();
                foreach (var h in hits) used.Add(h);
                if (hits.Count > 0) name = hits[0].Name;
                // Runtimes and Windows parts come back on their own.
                if (Regex.IsMatch(kv.Key, @"^Microsoft\.(VCRedist|VCLibs|UI\.Xaml|DotNet\..*Runtime|WindowsAppRuntime|EdgeWebView2|Edge$|OneDrive|AppInstaller)", RegexOptions.IgnoreCase)) continue;
                var it = new Item("programs", "winget", name, kv.Value == "msstore" ? "متجر مايكروسوفت · تنصيب تلقائي" : "تنصيب تلقائي · " + kv.Key);
                it.Data["id"] = kv.Key; it.Data["source"] = kv.Value;
                if (versions.ContainsKey(kv.Key)) it.Data["version"] = versions[kv.Key];
                var picture = hits.Select(h => Icons.FromProgram(h.Icon)).FirstOrDefault(x => x != null);
                if (picture != null) it.Data["icon"] = picture;
                var at = hits.Select(h => h.At).FirstOrDefault(x => x != null);
                if (at != null) it.Data["at"] = at;
                it.Selected = true;
                result.Add(it);
            }

            var skip = new Regex(@"Visual C\+\+|\.NET |Redistributable|WebView2|Windows SDK|Update for|Microsoft Edge$|NVIDIA (PhysX|HD Audio|Graphics Driver|FrameView)|^Steam App", RegexOptions.IgnoreCase);
            foreach (var i in reg.Where(i => !used.Contains(i)))
            {
                if (skip.IsMatch(i.Name) || i.Key.StartsWith("Steam App ")) continue;
                if (result.Any(r => Norm(r.Name) == Norm(i.Name))) continue;
                if (Extras.Launcher(i.Publisher ?? "", i.Key, i.Name) != null) continue;
                var it = new Item("programs", "manual", i.Name, "تنصيب يدوي" + (string.IsNullOrEmpty(i.Publisher) ? "" : " · " + i.Publisher));
                it.Selected = true;
                if (Report.IsWeb(i.Url)) it.Data["url"] = i.Url;
                if (i.At != null) it.Data["at"] = i.At;
                var picture = Icons.FromProgram(i.Icon);
                if (picture != null) it.Data["icon"] = picture;
                string setup;
                if (prefs.Setups.TryGetValue(i.Name, out setup) && File.Exists(setup))
                {
                    it.Data["setup"] = setup;
                    it.Info = "ملف التنصيب مربوط · " + Path.GetFileName(setup);
                }
                result.Add(it);
            }
            return result.OrderBy(r => r.Kind == "manual").ThenBy(r => r.Name);
        }

        // ---------- games ----------
        static string Vdf(string text, string key)
        {
            var m = Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value.Replace(@"\\", @"\") : null;
        }

        static IEnumerable<Item> Games()
        {
            var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam != null)
            {
                steam = Path.GetFullPath(steam);
                Paths.SteamDir = steam;
                var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steam };
                var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (var lib in libs)
                {
                    var apps = Path.Combine(lib, "steamapps");
                    if (!Directory.Exists(apps)) continue;
                    foreach (var f in Directory.GetFiles(apps, "appmanifest_*.acf"))
                    {
                        var t = File.ReadAllText(f);
                        string id = Vdf(t, "appid"), name = Vdf(t, "name");
                        if (id == null || name == null || id == "228980") continue;
                        var it = new Item("games", "steam", name, "Steam");
                        it.Data["appid"] = id;
                        it.Data["library"] = lib;
                        it.Data["at"] = Path.Combine(apps, "common", Vdf(t, "installdir") ?? "");
                        var picture = Icons.FromSteam(steam, id);
                        if (picture != null) it.Data["icon"] = picture;
                        var cover = Icons.Cover(steam, id);
                        if (cover != null) it.Data["cover"] = cover;
                        long played;
                        if (long.TryParse(Vdf(t, "LastPlayed"), out played) && played > 0)
                            it.Data["used"] = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(played).ToLocalTime().ToString("yyyy-MM-dd");
                        long s; if (long.TryParse(Vdf(t, "SizeOnDisk"), out s)) it.Size = s;
                        it.Selected = true;
                        yield return it;
                    }
                }
            }
            var epic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (Directory.Exists(epic))
                foreach (var f in Directory.GetFiles(epic, "*.item"))
                {
                    var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f));
                    if (!d.ContainsKey("DisplayName") || !d.ContainsKey("AppName")) continue;
                    var it = new Item("games", "epic", (string)d["DisplayName"], "Epic Games");
                    it.Data["appname"] = (string)d["AppName"];
                    if (d.ContainsKey("InstallLocation") && Regex.IsMatch(Convert.ToString(d["InstallLocation"]), @"^[A-Za-z]:")) it.Data["at"] = Convert.ToString(d["InstallLocation"]).Replace('/', '\\');
                    if (d.ContainsKey("InstallSize")) it.Size = Convert.ToInt64(d["InstallSize"]);
                    it.Selected = true;
                    yield return it;
                }
            foreach (var i in ReadUninstall())
            {
                var launcher = Extras.Launcher(i.Publisher ?? "", i.Key, i.Name);
                if (launcher == null) continue;
                var it = new Item("games", "othergame", i.Name, launcher);
                it.Data["launcher"] = launcher;
                if (i.At != null) it.Data["at"] = i.At;
                it.Selected = true;
                yield return it;
            }
        }

        // ---------- drivers ----------
        static IEnumerable<Item> Drivers()
        {
            var found = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            using (var q = new ManagementObjectSearcher("SELECT InfName, DeviceName, DriverProviderName, DriverVersion, DeviceClass FROM Win32_PnPSignedDriver"))
            using (var res = q.Get())
                foreach (ManagementObject o in res)
                {
                    var inf = o["InfName"] as string;
                    if (inf == null || !inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase)) continue;
                    if (found.ContainsKey(inf)) continue;
                    var it = new Item("drivers", "driver", Convert.ToString(o["DeviceName"]),
                        o["DriverProviderName"] + " · " + o["DeviceClass"] + " · " + o["DriverVersion"]);
                    it.Data["inf"] = inf;
                    it.Selected = true;
                    found[inf] = it;
                }
            return found.Values.OrderBy(i => i.Name);
        }

        // ---------- windows settings ----------
        static IEnumerable<Item> WindowsSettings()
        {
            var groups = new[] {
                new[] { "الثيم والألوان", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", @"HKCU\Software\Microsoft\Windows\DWM" },
                new[] { "شريط المهام ومستكشف الملفات", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Search" },
                new[] { "الماوس", @"HKCU\Control Panel\Mouse", @"HKCU\Control Panel\Cursors" },
                new[] { "الكيبورد واللغات", @"HKCU\Control Panel\Keyboard", @"HKCU\Keyboard Layout" },
                new[] { "التاريخ والوقت والأرقام", @"HKCU\Control Panel\International" },
                new[] { "متغيرات البيئة", @"HKCU\Environment" } };
            foreach (var g in groups)
            {
                var it = new Item("windows", "reg", g[0], "إعدادات مستخدم ويندوز");
                it.Data["keys"] = string.Join("|", g.Skip(1));
                it.Selected = g[0] != "متغيرات البيئة";
                yield return it;
            }
            foreach (var extra in Extras.Windows()) yield return extra;
            var wall = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
            if (!string.IsNullOrEmpty(wall) && File.Exists(wall))
            {
                var it = new Item("windows", "wallpaper", "خلفية سطح المكتب", Path.GetFileName(wall));
                it.Data["path"] = wall;
                it.Size = new FileInfo(wall).Length;
                it.Selected = true;
                yield return it;
            }
            string output;
            Util.Run("powercfg", "/getactivescheme", out output);
            var m = Regex.Match(output, @"([0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12})(\s*\((.*)\))?", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var it = new Item("windows", "power", "خطة الطاقة", "الخطة المفعّلة حالياً");
                it.Data["guid"] = m.Groups[1].Value;
                it.Selected = true;
                yield return it;
            }
        }

        // ---------- folders ----------
        static Item Folder(string section, string name, string path, string info, bool selected)
        {
            var it = new Item(section, "folder", name, info);
            it.Data["path"] = Paths.Tokenize(path);
            it.Selected = selected;
            return it;
        }

        static IEnumerable<Item> AppSettings()
        {
            var map = Paths.Map();
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                "Microsoft", "Temp", "Packages", "Programs", "CrashDumps", "D3DSCache", "ConnectedDevicesPlatform",
                "Comms", "PeerDistRepub", "PlaceholderTileLogoFolder", "Publishers", "VirtualStore", "Package Cache",
                "Claude-Data", "SquirrelTemp", "Downloaded Installations" };
            // Local AppData is mostly caches, so only these are ticked by default there.
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GlassBar", "Google", "BraveSoftware", "Mozilla", "obs-studio" };
            foreach (var root in new[] { "APPDATA", "LOCALAPPDATA" })
            {
                if (!Directory.Exists(map[root])) continue;
                foreach (var d in new DirectoryInfo(map[root]).GetDirectories().OrderBy(x => x.Name))
                {
                    if (skip.Contains(d.Name) || (d.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0) continue;
                    var roaming = root == "APPDATA";
                    yield return Folder("appsettings", d.Name, d.FullName, roaming ? "AppData\\Roaming" : "AppData\\Local",
                        roaming ? !d.Name.Equals("Claude", StringComparison.OrdinalIgnoreCase) : wanted.Contains(d.Name));
                }
            }
            var edge = Path.Combine(map["LOCALAPPDATA"], @"Microsoft\Edge\User Data");
            if (Directory.Exists(edge)) yield return Folder("appsettings", "Microsoft Edge", edge, "مفضلة وإضافات وإعدادات", true);
        }

        static IEnumerable<Item> Saves()
        {
            var map = Paths.Map();
            var list = new List<Item>();
            Action<string, string, string> add = (name, path, info) =>
            {
                if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
                    list.Add(Folder("saves", name, path, info, true));
            };
            add("Saved Games", map["SAVEDGAMES"], "مجلد الحفظ تبع ويندوز");
            add("My Games", Path.Combine(map["DOCUMENTS"], "My Games"), "Documents\\My Games");
            add("Steam userdata", Path.Combine(map["STEAM"], "userdata"), "سيفات وإعدادات Steam المحلية");
            if (Directory.Exists(map["LOCALLOW"]))
                foreach (var d in new DirectoryInfo(map["LOCALLOW"]).GetDirectories())
                    if (d.Name != "Microsoft" && d.Name != "Temp" && (d.Attributes & FileAttributes.ReparsePoint) == 0)
                        add(d.Name, d.FullName, "AppData\\LocalLow");
            var local = map["LOCALAPPDATA"];
            if (Directory.Exists(local))
                foreach (var d in new DirectoryInfo(local).GetDirectories())
                    if ((d.Attributes & FileAttributes.ReparsePoint) == 0)
                        add(d.Name, Path.Combine(d.FullName, @"Saved\SaveGames"), "سيفات ألعاب Unreal");
            return list;
        }

        static IEnumerable<Item> PersonalFiles()
        {
            var map = Paths.Map();
            var list = new[] {
                new[] { "DESKTOP", "سطح المكتب" }, new[] { "DOCUMENTS", "المستندات" }, new[] { "PICTURES", "الصور" },
                new[] { "VIDEOS", "الفيديوهات" }, new[] { "MUSIC", "الموسيقى" }, new[] { "DOWNLOADS", "التنزيلات" } };
            foreach (var f in list)
                if (Directory.Exists(map[f[0]]))
                    yield return Folder("files", f[1], map[f[0]], map[f[0]], f[0] != "DOWNLOADS" && f[0] != "VIDEOS");
            foreach (var custom in Prefs.Load().Folders.Where(Directory.Exists))
                yield return Prefs.CustomFolder(custom);
        }

        // ---------- wifi ----------
        static IEnumerable<Item> Wifi()
        {
            var tmp = Path.Combine(Path.GetTempPath(), "restaura-wifi-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var names = new List<string>();
            try
            {
                string output;
                Util.Run("netsh", "wlan export profile folder=\"" + tmp + "\"", out output);
                foreach (var f in Directory.GetFiles(tmp, "*.xml"))
                {
                    var x = new XmlDocument();
                    x.Load(f);
                    var n = x.DocumentElement["name"];
                    if (n != null) names.Add(n.InnerText);
                }
            }
            finally { Directory.Delete(tmp, true); }
            return names.Distinct().OrderBy(n => n).Select(n =>
            {
                var it = new Item("wifi", "wifi", n, "شبكة محفوظة مع كلمة سرها");
                it.Selected = true;
                return it;
            });
        }

        // ---------- accounts checklist ----------
        static IEnumerable<Item> Accounts(List<Item> found)
        {
            var known = new[] {
                new[] { "Google Chrome", "chrome", "chrome.exe", "سجّل دخول بحساب Google وشغّل المزامنة" },
                new[] { "Microsoft Edge", "", "msedge.exe", "سجّل دخول بحساب Microsoft وشغّل المزامنة" },
                new[] { "Firefox", "firefox", "firefox.exe", "سجّل دخول وشغّل المزامنة" },
                new[] { "Steam", "^steam$", "steam://open/main", "سجّل دخول وبعدين نزّل ألعابك" },
                new[] { "Epic Games", "epic games", "com.epicgames.launcher://store", "سجّل دخول بحسابك" },
                new[] { "Discord", "discord", "discord://", "سجّل دخول بحسابك" },
                new[] { "Riot Client", "riot|valorant|league of", "", "سجّل دخول بحساب Riot" },
                new[] { "Ubisoft Connect", "ubisoft", "uplay://", "سجّل دخول بحسابك" },
                new[] { "Rockstar Games", "rockstar", "", "سجّل دخول بحسابك" },
                new[] { "WhatsApp", "whatsapp", "whatsapp://", "امسح كود QR من تلفونك" },
                new[] { "Kaspersky Password Manager", "kaspersky password", "", "كلمات سرك كلها بترجع من حسابك" },
                new[] { "Adobe", "adobe", "", "سجّل دخول بحساب Adobe" },
                new[] { "Microsoft Office", "microsoft (365|office)", "", "سجّل دخول بحساب Microsoft" },
                new[] { "AnyDesk / RustDesk", "anydesk|rustdesk", "", "تأكد من رقم الجهاز وكلمة السر" },
                new[] { "Spotify", "spotify", "spotify://", "سجّل دخول بحسابك" },
                new[] { "Telegram", "telegram", "tg://", "سجّل دخول برقمك" } };
            foreach (var k in known)
            {
                if (k[1].Length > 0 && !found.Any(i => (i.Section == "programs") && Regex.IsMatch(i.Name, k[1], RegexOptions.IgnoreCase))) continue;
                var it = new Item("accounts", "account", k[0], k[3]);
                it.Data["open"] = k[2];
                yield return it;
            }
        }
    }
}
