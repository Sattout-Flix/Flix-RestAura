using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using Microsoft.Win32;

namespace RestAura
{
    public class Item : INotifyPropertyChanged
    {
        public string Section { get; set; }
        public string Kind { get; set; }
        public string Name { get; set; }
        public string Info { get; set; }
        public Dictionary<string, string> Data { get; set; }

        long size = -1;
        bool selected;
        string status = "";

        public long Size { get { return size; } set { size = value; Raise("Size"); Raise("SizeText"); Raise("DiskText"); } }
        public bool Selected { get { return selected; } set { if (selected != value) { selected = value; Raise("Selected"); } } }
        public string Status { get { return status; } set { status = value; Raise("Status"); Raise("ShowStatus"); } }

        // In a line of Arabic, the bracket that ends "Brave (Default)" would jump to its other side.
        static string Closed(string s) { return s.Length > 1 && s[s.Length - 1] == ')' && s[s.Length - 2] < 128 ? s + "\u200E" : s; }

        // What the person reads. The saved words stay as they are.
        [ScriptIgnore] public string ShowName { get { return Closed(Lang.T(Name ?? "")); } }
        [ScriptIgnore] public string ShowInfo { get { return Closed(Lang.T(Info ?? "")); } }
        [ScriptIgnore] public string ShowStatus { get { return Lang.T(status); } }
        [ScriptIgnore] public string SizeText { get { return size < 0 ? "" : Util.Human(size); } }
        [ScriptIgnore] public string ActionText { get; set; }
        [ScriptIgnore] public string DropText { get; set; }   // what the bin beside it does
        [ScriptIgnore] public byte[] Icon { get { try { var s = Get("icon"); return s == null ? null : Convert.FromBase64String(s); } catch (FormatException) { return null; } } }
        [ScriptIgnore] public string IconVisibility { get { return Get("icon") == null ? "Collapsed" : "Visible"; } }
        // Drawn shape for anything that has no picture of its own.
        [ScriptIgnore] public string GlyphVisibility { get { return Get("icon") == null ? "Visible" : "Collapsed"; } }
        [ScriptIgnore] public string Glyph { get { return Shapes.Letter(this) ?? Shapes.Glyph(this); } }
        [ScriptIgnore] public string GlyphFont { get { return Shapes.Letter(this) == null ? "Segoe MDL2 Assets" : "Segoe UI"; } }
        [ScriptIgnore] public string Tint { get { return Shapes.Letter(this) == null ? Shapes.Tint(Section) : Shapes.Colour(Name); } }
        [ScriptIgnore] public string Star { get { return Get("tag") == null ? "\uE734" : "\uE735"; } }
        [ScriptIgnore] public byte[] Cover { get { try { var s = Get("cover"); return s == null ? null : Convert.FromBase64String(s); } catch (FormatException) { return null; } } }
        [ScriptIgnore] public string Extra
        {
            get
            {
                var parts = new List<string>();
                long disk;
                if (long.TryParse(Get("disk"), out disk)) parts.Add(Lang.T("\u202A" + Util.Human(disk) + "\u202C على القرص"));
                if (Get("used") != null) parts.Add(Lang.T("آخر استعمال " + Plus.Ago(Get("used"))));
                if (Get("note") != null) parts.Add("📝 " + Get("note").Replace("\n", " "));
                return string.Join(" · ", parts);
            }
        }
        // The one quiet line under the name. The package id and the maker are left for the details.
        [ScriptIgnore] public string Line
        {
            get
            {
                var info = Info ?? "";
                if (Section == "programs" && info.StartsWith("تنصيب ")) info = info.Split(new[] { " · " }, StringSplitOptions.None)[0];
                var parts = new List<string>();
                if (info.Length > 0) parts.Add(Lang.T(info));
                if (Get("used") != null) parts.Add(Lang.T("آخر استعمال " + Plus.Ago(Get("used"))));
                if (Get("note") != null) parts.Add("📝 " + Get("note").Replace("\n", " "));
                return string.Join("  ·  ", parts);
            }
        }
        // What it takes: the files of the item itself, or what Windows says about an installed program.
        [ScriptIgnore] public string DiskText { get { long disk; return size < 0 && long.TryParse(Get("disk"), out disk) ? Util.Human(disk) : SizeText; } }
        // The drive it is installed on, "D:". Empty when Windows does not say.
        [ScriptIgnore] public string Drive { get { var at = Get("at"); return at == null || at.Length < 2 ? "" : at.Substring(0, 2).ToUpperInvariant(); } }
        [ScriptIgnore] public string DriveSort { get { return Drive.Length == 0 ? "ZZ" : Drive; } }
        [ScriptIgnore] public string DriveTip { get { return Get("at"); } }
        // Hidden keeps its place, so the columns stay in line.
        [ScriptIgnore] public string DriveVisibility { get { return Drive.Length > 0 ? "Visible" : Section == "programs" || Section == "games" || Section == "old" ? "Hidden" : "Collapsed"; } }
        [ScriptIgnore] public string Marked { get { return Get("tag") == null ? "" : "1"; } }
        public void Changed() { Raise("Star"); Raise("Marked"); Raise("Line"); }
        // Latin names keep their brackets in place only when laid out left to right.
        [ScriptIgnore] public string NameDirection { get { return Regex.IsMatch(ShowName, @"^[^\p{L}]*[\u0600-\u06FF]") ? "RightToLeft" : "LeftToRight"; } }
        [ScriptIgnore] public string ActionVisibility { get { return string.IsNullOrEmpty(ActionText) ? "Collapsed" : "Visible"; } }

        public Item() { Data = new Dictionary<string, string>(); }
        public Item(string section, string kind, string name, string info) : this()
        {
            Section = section; Kind = kind; Name = name; Info = info;
        }
        public string Get(string key) { string v; return Data.TryGetValue(key, out v) ? v : null; }

        // Identifies the same thing across scans and backups.
        [ScriptIgnore] public string Key
        {
            get { return Section + "|" + Kind + "|" + Name + "|" + (Get("path") ?? Get("id") ?? Get("inf") ?? Get("appid") ?? Get("appname") ?? ""); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        void Raise(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }
    }

    public class Manifest
    {
        public string App { get; set; }
        public string Created { get; set; }
        public string Computer { get; set; }
        public List<Item> Items { get; set; }
        public bool Incomplete { get; set; }  // the backup was interrupted
        public string Lock { get; set; }     // set when the data is password protected
        public string Profile { get; set; }  // user folder of the computer that made the backup

        public const string FileName = "restaura.json";

        public void Save(string dir)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string path = Path.Combine(dir, FileName), tmp = path + ".tmp";
            File.WriteAllText(tmp, js.Serialize(this), Encoding.UTF8);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
        public static Manifest Load(string dir)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var m = js.Deserialize<Manifest>(File.ReadAllText(Path.Combine(dir, FileName), Encoding.UTF8));
            if (m == null || m.App != "RestAura" || m.Items == null) throw new InvalidDataException("هاد مو مجلد نسخة RestAura");
            return m;
        }
    }

    public static class Util
    {
        public static volatile bool Cancel;
        static readonly HashSet<Process> running = new HashSet<Process>();

        public static string Human(long b)
        {
            if (b >= 1L << 30) return "\u200E" + (b / (double)(1L << 30)).ToString("0.0") + " GB";
            if (b >= 1L << 20) return "\u200E" + (b / (double)(1L << 20)).ToString("0") + " MB";
            if (b >= 1024) return "\u200E" + (b / 1024.0).ToString("0") + " KB";
            return b + " B";
        }

        public static string Safe(string s)
        {
            var bad = Path.GetInvalidFileNameChars();
            var r = new string((s ?? "item").Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
            if (r.Length == 0) r = "item";
            return r.Length > 60 ? r.Substring(0, 60) : r;
        }

        public static Func<string, string, Tuple<int, string>> Fake;   // set only by --simulate

        public static int Run(string exe, string args, out string output, Encoding enc = null)
        {
            var fake = Fake == null ? null : Fake(exe, args);
            if (fake != null) { output = fake.Item2; return fake.Item1; }
            var sb = new StringBuilder();
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                if (enc != null) { psi.StandardOutputEncoding = enc; psi.StandardErrorEncoding = enc; }
                using (var p = new Process { StartInfo = psi })
                {
                    DataReceivedEventHandler h = (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.OutputDataReceived += h; p.ErrorDataReceived += h;
                    p.Start();
                    lock (running) running.Add(p);
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    p.WaitForExit();
                    lock (running) running.Remove(p);
                    output = sb.ToString();
                    Journal.Command(exe, args, p.ExitCode, output);
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { output = ex.Message; return -1; }
        }

        public static void Stop()
        {
            Cancel = true;
            lock (running)
                foreach (var p in running.ToList()) try { p.Kill(); } catch (Exception) { }
        }

        // Opens through Explorer so the target does not inherit administrator rights.
        public static void Open(string target)
        {
            if (Fake != null) { Fake("open", target); return; }
            try { Process.Start("explorer.exe", "\"" + target + "\""); } catch (Exception) { }
        }

        public static long DirSize(string path)
        {
            long total = 0;
            var stack = new Stack<DirectoryInfo>();
            stack.Push(new DirectoryInfo(path));
            while (stack.Count > 0 && !Cancel)
            {
                var d = stack.Pop();
                try
                {
                    foreach (var f in d.EnumerateFileSystemInfos())
                    {
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        var sub = f as DirectoryInfo;
                        if (sub != null) { if (!Paths.IsCache(sub.Name)) stack.Push(sub); }
                        else total += ((FileInfo)f).Length;
                    }
                }
                catch (Exception) { }
            }
            return total;
        }
    }

    public static class Paths
    {
        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        static string Known(string guid, string fallback)
        {
            IntPtr p;
            if (SHGetKnownFolderPath(new Guid(guid), 0, IntPtr.Zero, out p) != 0) return fallback;
            var s = Marshal.PtrToStringUni(p);
            Marshal.FreeCoTaskMem(p);
            return s;
        }

        static readonly string[] Caches = {
            "Cache", "Caches", "Code Cache", "GPUCache", "CacheStorage", "ShaderCache", "GrShaderCache", "DawnCache",
            "DawnGraphiteCache", "DawnWebGPUCache", "Crashpad", "CrashDumps", "Temp", "logs" };

        public static bool IsCache(string name) { return Caches.Contains(name, StringComparer.OrdinalIgnoreCase); }
        public static string CacheArgs() { return "/XD " + string.Join(" ", Caches.Select(c => "\"" + c + "\"")); }

        // Set only by the self test, so that a restore never touches the real profile.
        public static string TestRoot;
        public static string SteamDir;

        public static Dictionary<string, string> Map()
        {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var m = new Dictionary<string, string>
            {
                { "APPDATA", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) },
                { "LOCALAPPDATA", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) },
                { "LOCALLOW", Path.Combine(profile, @"AppData\LocalLow") },
                { "DESKTOP", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) },
                { "DOCUMENTS", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) },
                { "PICTURES", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) },
                { "VIDEOS", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) },
                { "MUSIC", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) },
                { "DOWNLOADS", Known("374DE290-123F-4565-9164-39C4925E467B", Path.Combine(profile, "Downloads")) },
                { "SAVEDGAMES", Known("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4", Path.Combine(profile, "Saved Games")) },
                { "PROGRAMDATA", Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) },
                { "STEAM", SteamDir ?? @"C:\Program Files (x86)\Steam" },
                { "USERPROFILE", profile }
            };
            if (TestRoot != null)
                foreach (var k in m.Keys.ToList()) m[k] = Path.Combine(TestRoot, k);
            return m;
        }

        public static string Tokenize(string path)
        {
            foreach (var kv in Map().Where(k => !string.IsNullOrEmpty(k.Value)).OrderByDescending(k => k.Value.Length))
            {
                if (path.Equals(kv.Value, StringComparison.OrdinalIgnoreCase)) return "%" + kv.Key + "%";
                if (path.StartsWith(kv.Value + "\\", StringComparison.OrdinalIgnoreCase))
                    return "%" + kv.Key + "%" + path.Substring(kv.Value.Length);
            }
            return path;
        }

        static string Sandboxed(string path)
        {
            if (TestRoot == null || Util.Fake == null) return path;
            return Path.Combine(TestRoot, "drive-" + path[0], path.Substring(3));
        }

        // Where a saved folder goes back to. The flag is true when the original drive is gone.
        public static Tuple<string, bool> Target(Item it)
        {
            var path = it.Get("path");
            if (path.StartsWith("%") || it.Get("custom") != "1" || TestRoot != null) return Tuple.Create(Expand(path), false);
            // Folders the user added may sit anywhere except inside Windows and the program folders.
            var full = Path.GetFullPath(path);
            foreach (var f in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles,
                                      Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData })
                if ((full + "\\").StartsWith(Environment.GetFolderPath(f) + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("مسار غير مقبول: " + path);
            if (Directory.Exists(Path.GetPathRoot(full))) return Tuple.Create(full, false);
            return Tuple.Create(Path.Combine(Map()["DOCUMENTS"], "RestAura-restored", Util.Safe(it.Name)), true);
        }

        public static string Expand(string token)
        {
            if (Regex.IsMatch(token, @"^[A-Za-z]:\\") && !token.Split('\\').Contains("..")) return Sandboxed(token);
            var map = Map();
            var m = Regex.Match(token, "^%([A-Z]+)%(.*)$");
            if (!m.Success || !map.ContainsKey(m.Groups[1].Value)) throw new InvalidDataException("مسار غير معروف: " + token);
            var rest = m.Groups[2].Value;
            if (rest.Split('\\').Contains("..")) throw new InvalidDataException("مسار غير مقبول: " + token);
            return map[m.Groups[1].Value] + rest;
        }
    }
}
