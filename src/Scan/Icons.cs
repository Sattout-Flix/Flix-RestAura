using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RestAura
{
    // Small program and game icons, kept inside the backup list so they show after the format too.
    public static class Icons
    {
        static string Encode(Image image)
        {
            using (var small = new Bitmap(image, 32, 32))
            using (var ms = new MemoryStream())
            {
                small.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }
        }

        // .ico files may hold PNG pictures, which the Icon class draws as noise. Null when the picture for 32 pixels is an ordinary one.
        static string FromPngInside(string path)
        {
            var b = File.ReadAllBytes(path);
            int best = -1, width = 0;
            for (var i = 0; i < BitConverter.ToUInt16(b, 4); i++)
            {
                var at = 6 + 16 * i;
                var w = b[at] == 0 ? 256 : b[at];
                if (best < 0 || (width < 32 ? w > width : w >= 32 && w < width)) { best = at; width = w; }
            }
            if (best < 0) return null;
            int size = BitConverter.ToInt32(b, best + 8), from = BitConverter.ToInt32(b, best + 12);
            if (b[from] != 0x89 || b[from + 1] != 0x50) return null;
            using (var ms = new MemoryStream(b, from, size))
            using (var image = Image.FromStream(ms)) return Encode(image);
        }

        // DisplayIcon values look like "C:\app\app.exe,0".
        public static string FromProgram(string value)
        {
            try
            {
                if (string.IsNullOrEmpty(value)) return null;
                var path = Environment.ExpandEnvironmentVariables(value.Split(',')[0].Trim().Trim('"'));
                if (!File.Exists(path) || path.StartsWith(@"\\")) return null;
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    using (var image = Image.FromFile(path)) return Encode(image);
                if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    var inside = FromPngInside(path);
                    if (inside != null) return inside;
                }
                using (var icon = path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? new Icon(path, 32, 32) : Icon.ExtractAssociatedIcon(path))
                using (var bmp = icon.ToBitmap()) return Encode(bmp);
            }
            catch (Exception) { return null; }
        }

        public static string FromSteam(string steam, string appid)
        {
            try
            {
                var cache = Path.Combine(steam, @"appcache\librarycache");
                var file = Path.Combine(cache, appid + "_icon.jpg");
                var folder = Path.Combine(cache, appid);
                if (!File.Exists(file) && Directory.Exists(folder))
                    file = new DirectoryInfo(folder).GetFiles("*.jpg").Where(f => f.Name.Length > 30).OrderBy(f => f.Length).Select(f => f.FullName).FirstOrDefault();
                if (file == null || !File.Exists(file)) return null;
                using (var image = Image.FromFile(file)) return Encode(image);
            }
            catch (Exception) { return null; }
        }

        // The tall poster Steam already keeps for every game in the library.
        public static string Cover(string steam, string appid)
        {
            try
            {
                var cache = Path.Combine(steam, @"appcache\librarycache");
                var file = Path.Combine(cache, appid + "_library_600x900.jpg");
                if (!File.Exists(file) && Directory.Exists(Path.Combine(cache, appid)))
                    file = Directory.GetFiles(Path.Combine(cache, appid), "library_600x900*.jpg", SearchOption.AllDirectories).FirstOrDefault()
                        ?? Directory.GetFiles(Path.Combine(cache, appid), "library_capsule*.jpg", SearchOption.AllDirectories).FirstOrDefault();
                if (file == null || !File.Exists(file)) return null;
                var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                using (var image = Image.FromFile(file))
                using (var small = new Bitmap(image, 160, 240))
                using (var ms = new MemoryStream())
                using (var quality = new EncoderParameters(1))
                {
                    quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 82L);
                    small.Save(ms, jpeg, quality);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
            catch (Exception) { return null; }
        }

        // The largest picture a browser extension ships with, kept inside its own folder.
        public static string FromExtension(string folder, Dictionary<string, object> manifest)
        {
            try
            {
                var icons = manifest.ContainsKey("icons") ? manifest["icons"] as Dictionary<string, object> : null;
                if (icons == null) return null;
                var best = icons.Select(p => new { Size = Number(p.Key), File = Convert.ToString(p.Value) }).OrderByDescending(p => p.Size).FirstOrDefault();
                if (best == null) return null;
                var path = Path.GetFullPath(Path.Combine(folder, best.File.TrimStart('/', '\\').Replace('/', '\\')));
                return path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase) ? FromProgram(path) : null;
            }
            catch (Exception) { return null; }
        }

        static int Number(string s) { int n; return int.TryParse(s, out n) ? n : 0; }

        // "Corsair iCUE5 Software (64-bit) 5.1" and "iCUE" should meet in the middle.
        static string Plain(string name)
        {
            var s = Regex.Replace((name ?? "").ToLowerInvariant(), @"\([^)]*\)|\b(x64|x86|64-bit|32-bit|version|software|app|launcher)\b|\bv?\d+(\.\d+)+\b", " ");
            return Regex.Replace(s, @"[^a-z0-9]", "");
        }

        // Folder names that differ from the name of the program that made them.
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string> {
            { "code", "visualstudiocode" }, { "vencord", "discord" }, { "idm", "internetdownloadmanager" }, { "ollamaappexe", "ollama" },
            { "nuget", "visualstudio" }, { "unrealengine", "epicgames" }, { "easyanticheat", "epicgames" }, { "npm", "nodejs" } };

        class Source
        {
            public string Name;
            public Func<string> Load;
            public string At;   // the folder of the program, when it is known
        }

        // Gives every program-like item without a picture the picture of the program it belongs to.
        public static void Fill(List<Item> items)
        {
            var sources = new List<Source>();
            try { sources.AddRange(Shortcuts()); } catch (Exception) { }
            try { sources.AddRange(Installed()); } catch (Exception) { }
            try { sources.AddRange(StoreApps()); } catch (Exception) { }
            // Pictures already found for programs and games serve their settings and saves as well.
            foreach (var i in items.Where(x => x.Get("icon") != null && (x.Section == "programs" || x.Section == "games")))
            {
                var picture = i.Get("icon");
                sources.Add(new Source { Name = Plain(i.Name), Load = () => picture });
            }
            sources = sources.Where(s => s.Name.Length >= 3).ToList();
            Places(items, sources);

            foreach (var item in items)
            {
                if (item.Get("icon") != null || item.Section == "drivers" || item.Section == "wifi") continue;
                if (item.Kind == "reg" || item.Kind == "extension") continue;
                // Personal folders are not programs: "Desktop" is not WhatsApp Desktop.
                if (item.Section == "files") continue;
                var picture = Find(sources, Plain(item.Name));
                string other;
                if (picture == null && Aliases.TryGetValue(Plain(item.Name), out other)) picture = Find(sources, other);
                // A winget id such as "Publisher.Product" names the product too.
                if (picture == null && item.Get("id") != null) picture = Find(sources, Plain(item.Get("id").Split('.').Last()));
                if (picture == null && item.Get("path") != null) picture = Find(sources, Plain(Path.GetFileName(item.Get("path").TrimEnd('\\'))));
                if (picture != null) item.Data["icon"] = picture;
            }
        }

        // Programs that Windows has no install folder for: a shortcut, a store app or
        // a folder among the installed programs of exactly that name shows where it is.
        static void Places(List<Item> items, List<Source> sources)
        {
            var folders = ProgramFolders();
            foreach (var item in items.Where(i => i.Get("at") == null && (i.Section == "programs" || i.Section == "games")))
            {
                var names = new[] { Plain(item.Name), Plain((item.Get("id") ?? "").Split('.').Last()) };
                var hit = names.Where(n => n.Length >= 3).SelectMany(n => sources.Where(s => s.Name == n && s.At != null)).FirstOrDefault();
                string folder;
                if (hit != null) item.Data["at"] = hit.At;
                else if (names[0].Length >= 3 && folders.TryGetValue(names[0], out folder)) item.Data["at"] = folder;
            }
        }

        static Dictionary<string, string> ProgramFolders()
        {
            var found = new Dictionary<string, string>();
            var roots = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).SelectMany(d => new[] { d.Name + "Program Files", d.Name + "Program Files (x86)" })
                .Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") });
            foreach (var root in roots)
            {
                try { if (Directory.Exists(root)) foreach (var folder in Directory.GetDirectories(root)) if (!found.ContainsKey(Plain(Path.GetFileName(folder)))) found[Plain(Path.GetFileName(folder))] = folder; }
                catch (Exception) { }
            }
            return found;
        }

        static string FolderOf(string target)
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            return Regex.IsMatch(target, @"^[A-Za-z]:\\.+\.exe$", RegexOptions.IgnoreCase) && !target.StartsWith(windows, StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(target) : null;
        }

        static string Find(List<Source> sources, string name)
        {
            if (name.Length < 3) return null;
            var hits = sources.Where(s => s.Name == name)
                .Concat(sources.Where(s => s.Name.Length >= 5 && name.Contains(s.Name)).OrderByDescending(s => s.Name.Length))
                .Concat(sources.Where(s => name.Length >= 5 && s.Name.Contains(name)).OrderBy(s => s.Name.Length));
            return hits.Take(6).Select(s => s.Load()).FirstOrDefault(x => x != null);
        }

        static IEnumerable<Source> Shortcuts()
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (var place in new[] { Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.StartMenu,
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            {
                foreach (var file in Links(Environment.GetFolderPath(place)))
                {
                    string target = "", icon = "";
                    try
                    {
                        dynamic link = shell.CreateShortcut(file);
                        target = link.TargetPath;
                        icon = link.IconLocation;
                    }
                    catch (Exception) { }
                    if (target.Length == 0 && icon.StartsWith(",")) continue;
                    var from = icon.Length > 0 && !icon.StartsWith(",") ? icon : target;
                    var fallback = target;
                    yield return new Source { Name = Plain(Path.GetFileNameWithoutExtension(file)), At = FolderOf(target), Load = () => FromProgram(from) ?? FromProgram(fallback) };
                }
            }
        }

        // Folder by folder, so one closed folder does not hide all the rest.
        static List<string> Links(string root)
        {
            var links = new List<string>();
            var folders = new Stack<string>();
            folders.Push(root);
            while (folders.Count > 0)
            {
                var folder = folders.Pop();
                try
                {
                    links.AddRange(Directory.GetFiles(folder, "*.lnk"));
                    foreach (var sub in Directory.GetDirectories(folder))
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) folders.Push(sub);
                }
                catch (Exception) { }
            }
            return links;
        }

        static IEnumerable<Source> Installed()
        {
            var found = new List<Source>();
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    using (var list = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (list == null) continue;
                        foreach (var id in list.GetSubKeyNames())
                            using (var key = list.OpenSubKey(id))
                            {
                                var name = key == null ? null : key.GetValue("DisplayName") as string;
                                if (name == null) continue;
                                var icon = key.GetValue("DisplayIcon") as string;
                                var folder = (key.GetValue("InstallLocation") as string ?? "").Trim('"');
                                found.Add(new Source { Name = Plain(name), Load = () => FromProgram(icon) ?? FromFolder(folder, name) });
                            }
                    }
            return found;
        }

        static string FromFolder(string folder, string name)
        {
            try
            {
                if (folder.Length < 4 || folder.StartsWith(@"\\") || !Directory.Exists(folder)) return null;
                var wanted = Plain(name);
                var exe = new DirectoryInfo(folder).GetFiles("*.exe").Where(f => !Regex.IsMatch(f.Name, "unins|setup|update|crash|helper", RegexOptions.IgnoreCase))
                    .OrderByDescending(f => wanted.Contains(Plain(Path.GetFileNameWithoutExtension(f.Name)))).ThenByDescending(f => f.Length).FirstOrDefault();
                return exe == null ? null : FromProgram(exe.FullName);
            }
            catch (Exception) { return null; }
        }

        // Store apps keep their logo as a picture file named in their manifest.
        static IEnumerable<Source> StoreApps()
        {
            var found = new List<Source>();
            using (var list = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (list == null) return found;
                foreach (var id in list.GetSubKeyNames())
                    using (var key = list.OpenSubKey(id))
                    {
                        var root = key == null ? null : key.GetValue("PackageRootFolder") as string;
                        if (root == null) continue;
                        var package = id.Split('_')[0];
                        var display = key.GetValue("DisplayName") as string;
                        Func<string> load = () => Logo(root);
                        found.Add(new Source { Name = Plain(package.Split('.').Last()), At = root, Load = load });
                        if (display != null && !display.StartsWith("@")) found.Add(new Source { Name = Plain(display), At = root, Load = load });
                    }
            }
            return found;
        }

        static string Logo(string root)
        {
            try
            {
                var match = Regex.Match(File.ReadAllText(Path.Combine(root, "AppxManifest.xml")), "Square44x44Logo=\"([^\"]+)\"");
                if (!match.Success) return null;
                var asset = Path.Combine(root, match.Groups[1].Value);
                var folder = Path.GetDirectoryName(asset);
                var files = Directory.GetFiles(folder, Path.GetFileNameWithoutExtension(asset) + "*.png");
                var best = files.FirstOrDefault(f => f.Contains("targetsize-32") || f.Contains("targetsize-48")) ?? files.OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
                return best == null ? null : FromProgram(best);
            }
            catch (Exception) { return null; }
        }
    }
}
