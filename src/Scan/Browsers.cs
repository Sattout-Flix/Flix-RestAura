using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RestAura
{
    public class BrowserKind
    {
        public string Name, Base, Folder, Process, Store;   // Base is a name from Paths.Map
        public bool Firefox;
    }

    // Bookmarks, settings and site permissions of every browser, each of them on its own.
    // Only a list of known settings is taken: never a password, a sign-in, a cookie, a wallet or the history.
    public static class Browsers
    {
        const string Chromium = "https://chromewebstore.google.com/detail/";
        public static readonly BrowserKind[] All = {
            new BrowserKind { Name = "Chrome", Base = "LOCALAPPDATA", Folder = @"Google\Chrome\User Data", Process = "chrome", Store = Chromium },
            new BrowserKind { Name = "Edge", Base = "LOCALAPPDATA", Folder = @"Microsoft\Edge\User Data", Process = "msedge", Store = "https://microsoftedge.microsoft.com/addons/detail/" },
            new BrowserKind { Name = "Brave", Base = "LOCALAPPDATA", Folder = @"BraveSoftware\Brave-Browser\User Data", Process = "brave", Store = Chromium },
            new BrowserKind { Name = "Vivaldi", Base = "LOCALAPPDATA", Folder = @"Vivaldi\User Data", Process = "vivaldi", Store = Chromium },
            new BrowserKind { Name = "Chromium", Base = "LOCALAPPDATA", Folder = @"Chromium\User Data", Process = "chrome", Store = Chromium },
            new BrowserKind { Name = "Opera", Base = "APPDATA", Folder = @"Opera Software\Opera Stable", Process = "opera", Store = Chromium },
            new BrowserKind { Name = "Opera GX", Base = "APPDATA", Folder = @"Opera Software\Opera GX Stable", Process = "opera", Store = Chromium },
            new BrowserKind { Name = "Firefox", Base = "APPDATA", Folder = @"Mozilla\Firefox\Profiles", Process = "firefox", Firefox = true } };

        public static string Root(BrowserKind b) { return Path.Combine(Paths.Map()[b.Base], b.Folder); }

        public static List<string> Profiles(BrowserKind b)
        {
            var root = Root(b);
            var list = new List<string>();
            if (!Directory.Exists(root)) return list;
            // Older versions of Opera have no profile folders.
            if (!b.Firefox && File.Exists(Path.Combine(root, "Preferences"))) list.Add(root);
            foreach (var d in Directory.GetDirectories(root))
            {
                var name = Path.GetFileName(d);
                if (b.Firefox ? File.Exists(Path.Combine(d, "prefs.js")) : name == "Default" || name.StartsWith("Profile ")) list.Add(d);
            }
            return list;
        }

        static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 }; }

        public static Dictionary<string, object> Json(string file)
        {
            try { using (var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8)) return Js().DeserializeObject(r.ReadToEnd()) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        // ---------- what is there ----------
        public static IEnumerable<Item> Find(BrowserKind b, string profile)
        {
            var tail = " (" + (b.Firefox ? Path.GetFileName(profile).Split('.').Last() : Path.GetFileName(profile)) + ")";
            var parts = b.Firefox
                ? new[] { new[] { "fxbookmarks", "مفضلة ", "آخر نسخة حفظها Firefox من المفضلة" }, new[] { "fxsettings", "إعدادات ", "الشكل والأزرار والخصوصية وباقي الخيارات" } }
                : new[] { new[] { "settings", "إعدادات ", "الشكل والأزرار والاختصارات واللغة وباقي الخيارات" }, new[] { "sites", "أذونات المواقع بـ ", "الإشعارات والكاميرا والحماية لكل موقع" } };
            foreach (var part in parts)
            {
                if (part[0] == "fxbookmarks" ? Newest(profile) == null : part[0] == "fxsettings" ? false : Pick(profile, part[0]).Count == 0) continue;
                var it = new Item("browser", "browserset", part[1] + b.Name + tail, part[2]) { Selected = true };
                it.Data["path"] = Paths.Tokenize(profile);
                it.Data["part"] = part[0];
                it.Data["browser"] = b.Name;
                yield return it;
            }
        }

        static string Newest(string profile)
        {
            var folder = Path.Combine(profile, "bookmarkbackups");
            return !Directory.Exists(folder) ? null : Directory.GetFiles(folder, "bookmarks-*.jsonlz4").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }

        // ---------- which settings ----------
        static readonly string[] Settings = {
            "accessibility", "bookmark_bar", "brave", "browser", "enable_do_not_track", "https_only_mode_enabled", "intl", "NewTabPage", "ntp", "omnibox", "opera", "vivaldi",
            "safebrowsing.enabled", "safebrowsing.enhanced", "search.suggest_enabled", "side_panel", "spellcheck", "tab_search", "toolbar", "translate", "translate_allowlists", "translate_blocked_languages",
            "translate_recent_target", "vertical_tabs", "webkit", "profile.block_third_party_cookies", "profile.cookie_controls_mode", "profile.default_content_setting_values" };

        static readonly string[] Permissions = {
            "notifications", "geolocation", "media_stream_camera", "media_stream_mic", "popups", "images", "javascript", "cookies", "sound", "automatic_downloads", "clipboard", "midi_sysex", "autoplay",
            "braveShields", "cosmeticFiltering", "cosmeticFilteringV2", "shieldsAds", "trackers", "fingerprintingV2", "httpsUpgrades", "httpUpgradableResources", "referrers", "file_system_write_guard" };

        // Whatever the list above brings along, these stay behind: accounts, ads, wallets, counters and things of this one computer.
        static readonly Regex Never = new Regex(@"account|token|passw|credential|signin|sign_in|sync|secret|private_key|e?mail|wallet|reward|(^|_)ads($|_)|vpn|stats|weekly|daily|metrics|usage|histogram|placement|install|client_id|session|last_|_time$|_guid$|recent_(search|quer)|today|discovery|ai_chat|history|show_home_button", RegexOptions.IgnoreCase);

        static object Step(object at, string key)
        {
            var d = at as Dictionary<string, object>;
            object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }

        static void Put(Dictionary<string, object> into, string path, object value)
        {
            var keys = path.Split('.');
            foreach (var k in keys.Take(keys.Length - 1))
            {
                if (!(Step(into, k) is Dictionary<string, object>)) into[k] = new Dictionary<string, object>();
                into = (Dictionary<string, object>)into[k];
            }
            into[keys.Last()] = value;
        }

        static object Clean(object value)
        {
            var d = value as Dictionary<string, object>;
            if (d == null) return value;
            var to = new Dictionary<string, object>();
            foreach (var pair in d.Where(p => !Never.IsMatch(p.Key)))
            {
                var inner = Clean(pair.Value);
                var empty = inner as Dictionary<string, object>;
                if (empty == null || empty.Count > 0) to[pair.Key] = inner;
            }
            return to;
        }

        // The chosen part of a Preferences file. The same choice is made again when it comes back,
        // so a backup file can never bring anything else into a browser.
        public static Dictionary<string, object> Choose(Dictionary<string, object> all, string part)
        {
            var to = new Dictionary<string, object>();
            if (all == null) return to;
            foreach (var path in part == "settings" ? Settings : Permissions.Select(p => "profile.content_settings.exceptions." + p))
            {
                object at = all;
                foreach (var k in path.Split('.')) at = Step(at, k);
                if (at == null) continue;
                // The names below a permission are sites, so nothing is looked for in them.
                if (part == "settings") at = Clean(at);
                var empty = at as Dictionary<string, object>;
                if (empty == null || empty.Count > 0) Put(to, path, at);
            }
            return to;
        }

        static Dictionary<string, object> Pick(string profile, string part) { return Choose(Json(Path.Combine(profile, "Preferences")), part); }

        static readonly Regex FirefoxLine = new Regex("^user_pref\\(\"((browser\\.(startup\\.page|toolbars|uiCustomization|uidensity|tabs|urlbar|compactmode|theme|newtabpage|download\\.useDownloadDir|ctrlTab|search\\.suggest)|general\\.(autoScroll|smoothScroll)|" +
            "intl\\.(accept_languages|locale)|layout\\.(css|spellcheckDefault)|privacy\\.(trackingprotection|donottrackheader|globalprivacycontrol|resistFingerprinting)|media\\.(autoplay|videocontrols)|font|extensions\\.activeThemeID|accessibility|dom\\.security\\.https_only_mode|sidebar|toolkit\\.legacyUserProfileCustomizations)[^\"]*)\", (.*)\\);\\s*$");

        static List<string> FirefoxLines(string file)
        {
            return File.ReadAllLines(file, Encoding.UTF8).Where(l => FirefoxLine.IsMatch(l) && !Regex.IsMatch(FirefoxLine.Match(l).Groups[1].Value, @"token|account|passw|lastCheck|\.last|time$", RegexOptions.IgnoreCase)).ToList();
        }

        // ---------- save and bring back ----------
        public static bool Save(Item it, string to, out string note)
        {
            note = "";
            var profile = Paths.Expand(it.Get("path"));
            switch (it.Get("part"))
            {
                case "fxbookmarks":
                    var newest = Newest(profile);
                    if (newest == null) { note = "ما لقيت نسخة للمفضلة"; return false; }
                    File.Copy(newest, Path.Combine(to, Path.GetFileName(newest)), true);
                    return true;
                case "fxsettings":
                    File.WriteAllLines(Path.Combine(to, "prefs.js"), FirefoxLines(Path.Combine(profile, "prefs.js")).ToArray(), new UTF8Encoding(false));
                    if (Directory.Exists(Path.Combine(profile, "chrome"))) Copy(Path.Combine(profile, "chrome"), Path.Combine(to, "chrome"));
                    return true;
            }
            var all = Json(Path.Combine(profile, "Preferences"));
            if (all == null) { note = "ما قدرت أقرأ إعداداته"; return false; }
            File.WriteAllText(Path.Combine(to, "settings.json"), Js().Serialize(Choose(all, it.Get("part"))), new UTF8Encoding(false));
            return true;
        }

        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }

        static BrowserKind Kind(string profile)
        {
            return All.FirstOrDefault(b => (profile + "\\").StartsWith(Root(b) + "\\", StringComparison.OrdinalIgnoreCase));
        }

        static bool Open(BrowserKind b)
        {
            if (Util.Fake != null || Paths.TestRoot != null) return false;
            var all = Process.GetProcessesByName(b.Process);
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }

        // Where a profile of the old computer goes on this one. Null, with the reason, when it can't be done now.
        static string Place(Item it, out string note)
        {
            note = "";
            var profile = Paths.Expand(it.Get("path"));
            var b = Kind(profile);
            if (b == null) { note = "مسار غير مقبول"; return null; }
            // It writes its settings when it closes, over whatever was put there.
            if (Open(b)) { note = "سكّر " + b.Name + " وأعد المحاولة"; return null; }
            if (Directory.Exists(profile)) return profile;
            if (b.Firefox)
            {
                // Its folder has another name on every computer.
                var end = "." + Path.GetFileName(profile).Split('.').Last();
                var same = Profiles(b).OrderByDescending(p => p.EndsWith(end, StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
                if (same == null) note = "افتح Firefox مرة وسكّره، وأعد المحاولة";
                return same;
            }
            if (Path.GetFileName(profile).StartsWith("Profile ")) { note = "اعمل ملف شخصي تاني بـ " + b.Name + " وأعد المحاولة"; return null; }
            Directory.CreateDirectory(profile);
            return profile;
        }

        static void Merge(Dictionary<string, object> into, Dictionary<string, object> from)
        {
            foreach (var pair in from)
            {
                var a = Step(into, pair.Key) as Dictionary<string, object>;
                var b = pair.Value as Dictionary<string, object>;
                if (a != null && b != null) Merge(a, b); else into[pair.Key] = pair.Value;
            }
        }

        static void Replace(string file, string text)
        {
            var fresh = file + ".restaura-new";
            File.WriteAllText(fresh, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(fresh, file, file + ".restaura-bak"); else File.Move(fresh, file);
        }

        public static bool Restore(Item it, string saved, out string note)
        {
            var part = it.Get("part");
            if (part == "fxbookmarks")
            {
                var docs = Paths.Map()["DOCUMENTS"];
                Directory.CreateDirectory(docs);
                foreach (var f in Directory.GetFiles(saved, "*.jsonlz4")) File.Copy(f, Path.Combine(docs, "RestAura-" + Path.GetFileName(f)), true);
                note = "بالمستندات. من Firefox: إدارة العلامات، استعادة، اختيار ملف";
                return true;
            }
            var profile = Place(it, out note);
            if (profile == null) return false;
            if (part == "fxsettings")
            {
                var prefs = Path.Combine(profile, "prefs.js");
                var lines = FirefoxLines(Path.Combine(saved, "prefs.js"));
                var names = new HashSet<string>(lines.Select(l => FirefoxLine.Match(l).Groups[1].Value));
                var now = File.Exists(prefs) ? File.ReadAllLines(prefs, Encoding.UTF8).Where(l => { var m = Regex.Match(l, "^user_pref\\(\"([^\"]+)\""); return !m.Success || !names.Contains(m.Groups[1].Value); }) : new string[0];
                Replace(prefs, string.Join("\n", now.Concat(lines)) + "\n");
                if (Directory.Exists(Path.Combine(saved, "chrome"))) Copy(Path.Combine(saved, "chrome"), Path.Combine(profile, "chrome"));
                note = "رجعت، بتبين لما تفتحه";
                return true;
            }
            var chosen = Choose(Json(Path.Combine(saved, "settings.json")), part);
            var file = Path.Combine(profile, "Preferences");
            var all = File.Exists(file) ? Json(file) : new Dictionary<string, object>();
            if (all == null) { note = "ما قدرت أقرأ إعداداته"; return false; }
            Merge(all, chosen);
            Replace(file, Js().Serialize(all));
            note = "رجعت، بتبين لما تفتحه";
            return true;
        }

        static bool AnyBookmark(object node)
        {
            var d = node as Dictionary<string, object>;
            if (d == null) return false;
            if (d.ContainsKey("url")) return true;
            var inside = Step(d, "children") as IEnumerable;
            return inside != null && inside.Cast<object>().Any(AnyBookmark);
        }

        // Straight into the browser when it has no bookmarks yet, as after a format. Otherwise nothing of its own is replaced.
        public static bool PutBookmarks(Item it, string saved)
        {
            string note;
            var from = Path.Combine(saved, "Bookmarks");
            if (!File.Exists(from) || Json(from) == null) return false;
            var profile = Place(it.Get("path").EndsWith(@"\Bookmarks") ? Folder(it) : it, out note);
            if (profile == null) return false;
            var file = Path.Combine(profile, "Bookmarks");
            if (File.Exists(file))
            {
                var roots = Step(Json(file), "roots") as Dictionary<string, object>;
                if (roots == null || roots.Values.Any(AnyBookmark)) return false;
            }
            Replace(file, File.ReadAllText(from, Encoding.UTF8));
            return true;
        }

        static Item Folder(Item bookmarks)
        {
            var it = new Item("browser", "browserset", "", "");
            it.Data["path"] = Path.GetDirectoryName(bookmarks.Get("path"));
            return it;
        }
    }
}
