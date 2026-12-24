using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RestAura
{
    // Something a program left behind after it was removed.
    public class Leftover
    {
        public string Kind;    // folder, file or key
        public string Path;
        public long Size = -1;
        public bool Tick = true;
        public string Used;    // the day it last changed
    }

    // Takes things off the computer itself. Files go to the Recycle Bin, and drivers, tasks and
    // registry keys are written to a folder first, so that a mistake can be taken back.
    public static class Wipe
    {
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        class Entry
        {
            public string Hive, Key, Name, Publisher, Quiet, Command, At;
            public string Full { get { return Hive + "\\" + Key; } }
        }

        static string kept;
        // Where the copies of what was removed go.
        public static string Kept
        {
            get
            {
                if (kept == null)
                    kept = Path.Combine(Paths.TestRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"RestAura\removed", DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
                Directory.CreateDirectory(kept);
                return kept;
            }
        }

        // What removing it means, in the words of the question. Null when it is not something that can be removed.
        public static string Plan(Item i, out string why)
        {
            why = "هاد إعداد من ويندوز، مو شي بينحذف. فيك تشيله من القائمة بس.";
            switch (i.Kind)
            {
                case "wifi": return "رح ينسى ويندوز هالشبكة وكلمة سرها. لترجع تتصل فيها لازم تكتب كلمة السر من جديد.";
                case "winget":
                case "manual":
                case "othergame": return "رح يشتغل برنامج الحذف تبعه، وبعده بفتّش عن بقاياه (مجلدات ومفاتيح واختصارات) وبتختار شو ينمسح منها.";
                case "steam": return "رح يفتح Steam ويسألك تأكد حذف اللعبة. سيفاتها المحفوظة برّا مجلدها بتضل.";
                case "epic":
                    why = "ألعاب Epic بتنحذف من مكتبة Epic نفسها. فيك تشيلها من القائمة بس.";
                    return null;
                case "driver":
                    if (Regex.IsMatch(i.Info ?? "", @"· (SCSIADAPTER|HDC|SYSTEM|PROCESSOR|VOLUME|DISKDRIVE|FIRMWARE|COMPUTER) ·", RegexOptions.IgnoreCase))
                    {
                        why = "هالتعريف بيشغّل القرص أو اللوحة، وحذفه ممكن يوقّف ويندوز. ما بحذفه.";
                        return null;
                    }
                    return "رح ينحذف التعريف، والجهاز اللي بيستعمله ممكن يوقف (شاشة، صوت، نت) لحتى يتنصّب تعريف غيره. بحفظ نسخة منه أول.";
                case "task": return "رح تنحذف المهمة المجدولة. بحفظ نسخة منها أول.";
                case "printer": return "رح تنشال الطابعة من ويندوز.";
                case "folder":
                    string path;
                    try { path = Whole(Paths.Expand(i.Get("path"))); }
                    catch (InvalidDataException) { return null; }
                    if (Guarded(path)) { why = "هاد مجلد أساسي، وما بحذفه كله. افتحه من «تصفّح» واحذف اللي بدك من جوّاته."; return null; }
                    return (path.Equals(Paths.Expand(i.Get("path")), StringComparison.OrdinalIgnoreCase) ? "رح ينتقل المجلد كله على سلة المحذوفات:\n" : "رح ينتقل مجلد اللعبة كله على سلة المحذوفات، مع سيفاتها إذا كانت جوّاته:\n") + path;
                case "extension": why = "الإضافات بتنحذف من المتصفح نفسه، من صفحة الإضافات. فيك تشيلها من القائمة بس."; return null;
                case "bookmarks":
                case "browserset": why = "هاد من جوّا المتصفح، وبيتغيّر من إعداداته. فيك تشيله من القائمة بس."; return null;
            }
            return null;
        }

        // The same in a few words, for the bin beside it.
        public static string Short(Item i)
        {
            string why;
            if (i.Section == "old") return i.Kind == "oldkey" ? "امسح المفتاح، وبتنحفظ نسخة منه" : "انقله على سلة المحذوفات";
            if (Plan(i, out why) == null) return "شيله من القائمة بس";
            switch (i.Kind)
            {
                case "wifi": return "خلّي ويندوز ينسى الشبكة وكلمة سرها";
                case "steam": return "احذف اللعبة من الجهاز عن طريق Steam";
                case "driver": return "احذف التعريف من الجهاز";
                case "task": return "احذف المهمة من ويندوز";
                case "printer": return "شيل الطابعة من ويندوز";
                case "folder": return "انقل المجلد على سلة المحذوفات";
            }
            return "احذف البرنامج من الجهاز مع بقاياه";
        }

        // Folders that Windows, or everything else, lives in. Whatever holds one of them counts too.
        public static bool Guarded(string path)
        {
            string full;
            try { full = Path.GetFullPath(path).TrimEnd('\\'); }
            catch (Exception) { return true; }
            if (full.Length < 4 || !Regex.IsMatch(path, @"^[A-Za-z]:\\")) return true;
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if ((full + "\\").StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            var roots = Paths.Map().Values.Concat(new[] { windows,
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\Programs", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\Packages",
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\Microsoft", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + "\\Microsoft",
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Microsoft",
                Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) });
            return roots.Any(r => !string.IsNullOrEmpty(r) && (r.TrimEnd('\\') + "\\").StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase));
        }

        // ---------- the uninstall list ----------
        static List<Entry> Entries()
        {
            var list = new List<Entry>();
            foreach (var root in new[] { Tuple.Create("HKLM", UninstallKey), Tuple.Create("HKLM", UninstallKey.Replace(@"SOFTWARE\", @"SOFTWARE\WOW6432Node\")), Tuple.Create("HKCU", UninstallKey) })
                using (var k = (root.Item1 == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(root.Item2))
                {
                    if (k == null) continue;
                    foreach (var sub in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(sub))
                        {
                            var name = s == null ? null : s.GetValue("DisplayName") as string;
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            list.Add(new Entry { Hive = root.Item1, Key = root.Item2 + "\\" + sub, Name = name.Trim(), Publisher = Convert.ToString(s.GetValue("Publisher")),
                                Quiet = s.GetValue("QuietUninstallString") as string, Command = s.GetValue("UninstallString") as string,
                                At = (Convert.ToString(s.GetValue("InstallLocation")) ?? "").Trim().Trim('"').TrimEnd('\\') });
                        }
                }
            return list;
        }

        // Name, maker and folder of everything Windows lists.
        public static List<string[]> Installed() { return Entries().Select(e => new[] { e.Name, e.Publisher, e.At }).ToList(); }

        // Lines whose own uninstaller is gone, so Windows can't remove them any more.
        public static List<string> Broken()
        {
            string exe, args;
            return Entries().Where(e => e.Command != null && Split(e.Command, out exe, out args) && System.Text.RegularExpressions.Regex.IsMatch(exe, @"^[A-Za-z]:\\") && Directory.Exists(Path.GetPathRoot(exe)) && !File.Exists(exe)).Select(e => e.Full).ToList();
        }

        // The settings of a game are listed by their inner folder, but it is removed with all it left.
        static string Whole(string path)
        {
            var inner = @"\Saved\Config";
            var whole = path.EndsWith(inner, StringComparison.OrdinalIgnoreCase) ? path.Substring(0, path.Length - inner.Length) : path;
            return whole != path && !Guarded(whole) ? whole : path;
        }

        static bool Exists(Entry e)
        {
            using (var k = (e.Hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(e.Key)) return k != null;
        }

        // "C:\a b\x.exe" /s, C:\a b\x.exe /s and MsiExec.exe /I{...}: the program and what is said to it.
        public static bool Split(string command, out string exe, out string args)
        {
            exe = args = "";
            command = Environment.ExpandEnvironmentVariables((command ?? "").Trim());
            var m = Regex.Match(command, "^\"([^\"]+)\"\\s*(.*)$");
            if (!m.Success) m = Regex.Match(command, @"^(.+?\.exe)(?=\s|$)\s*(.*)$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            exe = m.Groups[1].Value;
            args = m.Groups[2].Value;
            // Windows Installer programs are often listed with the command that repairs them.
            if (Regex.IsMatch(Path.GetFileName(exe), @"^msiexec(\.exe)?$", RegexOptions.IgnoreCase)) args = Regex.Replace(args, @"/I\s*(?=\{)", "/X", RegexOptions.IgnoreCase);
            return true;
        }

        // Removes the thing. Programs can leave things behind: those come back in "left", for the person to choose from.
        public static bool Remove(Item i, Action<string> say, out string note, out List<Leftover> left)
        {
            left = new List<Leftover>();
            note = "";
            string output, why;
            if (Plan(i, out why) == null) { note = why; return false; }
            var clean = i.Name.Replace("\"", "");
            switch (i.Kind)
            {
                case "wifi":
                    return Util.Run("netsh", "wlan delete profile name=\"" + clean + "\"", out output) == 0;

                case "task":
                    if (Util.Run("schtasks", "/query /tn \"" + clean + "\" /xml", out output) != 0) { note = "ما قدرت أحفظ نسخة منها، فما حذفتها"; return false; }
                    File.WriteAllText(Path.Combine(Kept, Util.Safe(i.Name) + ".xml"), output.Trim(), Encoding.Unicode);
                    return Util.Run("schtasks", "/delete /tn \"" + clean + "\" /f", out output) == 0;

                case "printer":
                    var printer = clean.StartsWith("طابعة: ") ? clean.Substring(7) : clean;
                    return Util.Run("rundll32", "printui.dll,PrintUIEntry /dl /q /n \"" + printer + "\"", out output) == 0;

                case "driver":
                    var inf = i.Get("inf") ?? "";
                    if (!Regex.IsMatch(inf, @"^oem\d+\.inf$", RegexOptions.IgnoreCase)) { note = "ما عرفت أي تعريف هو"; return false; }
                    var copy = Path.Combine(Kept, Util.Safe(i.Name));
                    Directory.CreateDirectory(copy);
                    if (Util.Run("pnputil", "/export-driver " + inf + " \"" + copy + "\"", out output) != 0) { note = "ما قدرت أحفظ نسخة منه، فما حذفته"; return false; }
                    var code = Util.Run("pnputil", "/delete-driver " + inf + " /uninstall", out output);
                    if (code == 3010) note = "بدو إعادة تشغيل";
                    return code == 0 || code == 3010;

                case "steam":
                    Util.Open("steam://uninstall/" + long.Parse(i.Get("appid")));
                    note = "أكّد الحذف من نافذة Steam";
                    return true;

                case "folder":
                    return Recycle(Whole(Paths.Expand(i.Get("path"))), out note);
            }
            return Program(i, say, out note, left);
        }

        static bool Program(Item i, Action<string> say, out string note, List<Leftover> left)
        {
            note = "";
            string output, exe, args;
            var entry = Entries().FirstOrDefault(e => e.Name.Equals(i.Name, StringComparison.OrdinalIgnoreCase));
            var others = Entries().Where(e => entry == null || e.Full != entry.Full).ToList();
            // From the Store, or something only winget knows.
            if (entry == null || string.IsNullOrWhiteSpace(entry.Command))
            {
                if (i.Kind != "winget") { note = "ما إله برنامج حذف بويندوز"; return false; }
                var store = i.Get("source") == "msstore";
                var code = Util.Run("winget", "uninstall --id \"" + i.Get("id").Replace("\"", "") + "\" -e --silent --accept-source-agreements --disable-interactivity" + (store ? " --source msstore" : ""), out output, Encoding.UTF8);
                if (code != 0) { note = "ما انحذف (كود 0x" + code.ToString("X8") + ")"; return false; }
            }
            else
            {
                if (!Split(entry.Command, out exe, out args)) { note = "ما فهمت أمر الحذف تبعه"; return false; }
                var broken = Path.IsPathRooted(exe) && !File.Exists(exe);
                if (!broken)
                {
                    say("كمّل بنافذة الحذف تبعه. إذا لغيتها، اكبس «وقّف».");
                    Util.Run(exe, args, out output);
                    // Many uninstallers go on in a copy of themselves, so the list of Windows is what counts.
                    for (var wait = 0; wait < 1200 && Util.Fake == null && !Util.Cancel && Exists(entry); wait++) System.Threading.Thread.Sleep(500);
                    if (Util.Cancel || (Util.Fake == null && Exists(entry))) { note = "ما انحذف، لسا موجود بويندوز"; return false; }
                }
                else left.Add(new Leftover { Kind = "key", Path = entry.Full });   // the program is gone, only its line is left
            }
            say("عم أفتّش عن بقاياه...");
            left.AddRange(Leftovers(i.Name, entry == null ? "" : entry.Publisher, i.Get("at"), others.Select(o => o.Name).ToList(), others.Select(o => o.At).ToList()));
            return true;
        }

        // ---------- what stays behind ----------
        static readonly string[] Words = { "inc", "llc", "ltd", "gmbh", "corp", "corporation", "software", "technologies", "limited", "co", "the", "team", "company", "ag", "bv", "sro" };
        static readonly string[] Common = { "microsoft", "windows", "classes", "policies", "clients", "intel", "nvidia", "amd", "realtek", "common", "commonfiles", "packages", "programs", "temp", "wow6432node", "google", "mozilla", "restaura" };

        static string Plain(string s)
        {
            s = Regex.Replace(s ?? "", @"\(.*?\)|\b(x64|x86|64-bit|32-bit|version|beta)\b|\bv?\d+(\.\d+)+\b", "", RegexOptions.IgnoreCase);
            return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }

        static string Maker(string publisher)
        {
            return string.Concat(Regex.Split((publisher ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(w => w.Length > 0 && !Words.Contains(w)));
        }

        // Only names that are exactly the program's own: "Name", "Maker Name", or "Name" inside a folder of its maker.
        public static List<Leftover> Leftovers(string name, string publisher, string at, List<string> otherNames, List<string> otherPlaces)
        {
            var found = new List<Leftover>();
            string own = Plain(name), maker = Maker(publisher);
            var names = new HashSet<string> { own };
            if (maker.Length > 2 && own.StartsWith(maker) && own.Length - maker.Length > 2) names.Add(own.Substring(maker.Length));
            names.RemoveWhere(n => n.Length < 3 || Common.Contains(n) || otherNames.Any(o => Plain(o) == n));
            Func<string, bool> used = p => otherPlaces.Any(o => !string.IsNullOrEmpty(o) && (o + "\\").StartsWith(p.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            Action<string> folder = p =>
            {
                if (!Directory.Exists(p) || Guarded(p) || used(p) || found.Any(f => (p + "\\").StartsWith(f.Path + "\\", StringComparison.OrdinalIgnoreCase))) return;
                // A folder with games in it is never ticked for anyone.
                found.Add(new Leftover { Kind = "folder", Path = p.TrimEnd('\\'), Size = Util.DirSize(p), Tick = !Directory.Exists(Path.Combine(p, "steamapps")) });
            };
            // Its own folder counts only when it carries its name, or its maker's: an icon may sit anywhere.
            if (at != null && Regex.IsMatch(at, @"^[A-Za-z]:\\.") && names.Any(n => at.Split('\\').Skip(1).Any(part => Plain(part) == n))) folder(at);

            var map = Paths.Map();
            var roots = new List<string> { map["APPDATA"], map["LOCALAPPDATA"], map["LOCALLOW"], map["PROGRAMDATA"], Path.Combine(map["LOCALAPPDATA"], "Programs") };
            if (Paths.TestRoot == null) roots.AddRange(new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) });
            foreach (var root in roots)
                foreach (var d in Sub(root))
                {
                    var plain = Plain(Path.GetFileName(d));
                    if (names.Contains(plain)) folder(d);
                    else if (maker.Length > 2 && plain == maker) foreach (var inner in Sub(d).Where(x => names.Contains(Plain(Path.GetFileName(x))))) folder(inner);
                }

            foreach (var hive in new[] { Tuple.Create("HKCU", Registry.CurrentUser, "Software"), Tuple.Create("HKLM", Registry.LocalMachine, "SOFTWARE"), Tuple.Create("HKLM", Registry.LocalMachine, @"SOFTWARE\WOW6432Node") })
                using (var software = hive.Item2.OpenSubKey(hive.Item3))
                {
                    if (software == null) continue;
                    foreach (var sub in software.GetSubKeyNames())
                    {
                        var plain = Plain(sub);
                        var full = hive.Item1 + "\\" + hive.Item3 + "\\" + sub;
                        if (names.Contains(plain)) { found.Add(new Leftover { Kind = "key", Path = full }); continue; }
                        if (maker.Length < 3 || plain != maker) continue;
                        try { using (var inner = software.OpenSubKey(sub)) foreach (var s in inner.GetSubKeyNames().Where(x => names.Contains(Plain(x)))) found.Add(new Leftover { Kind = "key", Path = full + "\\" + s }); }
                        catch (Exception) { }
                    }
                }

            foreach (var link in Links().Where(l => names.Contains(Plain(Path.GetFileNameWithoutExtension(l)))))
            {
                var target = Target(link);
                if (target.Length > 0 && !File.Exists(target)) found.Add(new Leftover { Kind = "file", Path = link });
            }
            return found;
        }

        static IEnumerable<string> Sub(string folder)
        {
            try { return new DirectoryInfo(folder).GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0).Select(d => d.FullName).ToList(); }
            catch (Exception) { return new string[0]; }
        }

        public static IEnumerable<string> Links()
        {
            var places = Paths.TestRoot != null ? new[] { Paths.Map()["DESKTOP"] } : new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
                Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }.Select(f => Environment.GetFolderPath(f)).ToArray();
            foreach (var place in places)
            {
                string[] files;
                // Folders on the desktop are the person's own work, so only the desktop itself is looked at.
                try { files = Directory.GetFiles(place, "*.lnk", place.EndsWith("Desktop", StringComparison.OrdinalIgnoreCase) ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories); }
                catch (Exception) { continue; }
                foreach (var f in files) yield return f;
            }
        }

        public static string Target(string link)
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                return Convert.ToString(shell.CreateShortcut(link).TargetPath);
            }
            catch (Exception) { return ""; }
        }

        // The names of what could not be removed.
        public static List<string> Clean(IEnumerable<Leftover> chosen)
        {
            var failed = new List<string>();
            foreach (var l in chosen)
            {
                string note;
                if (!(l.Kind == "key" ? DropKey(l.Path) : Recycle(l.Path, out note))) failed.Add(l.Path);
            }
            return failed;
        }

        static bool DropKey(string key)
        {
            string output;
            // Never a whole hive, or one of the keys right under it.
            if (!Regex.IsMatch(key, @"^(HKCU|HKLM)\\SOFTWARE\\.+", RegexOptions.IgnoreCase) || key.Contains("\"")) return false;
            var copy = Path.Combine(Kept, Util.Safe(key.Replace('\\', '_')) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".reg");
            if (Util.Run("reg", "export \"" + key + "\" \"" + copy + "\" /y", out output) != 0) return false;
            return Util.Run("reg", "delete \"" + key + "\" /f", out output) == 0;
        }

        // ---------- the Recycle Bin ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileOperation
        {
            public IntPtr Window;
            public uint What;
            public string From, To;
            public ushort Flags;
            public bool Stopped;
            public IntPtr Names;
            public string Title;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref FileOperation operation);

        public static bool Recycle(string path, out string note)
        {
            note = "";
            if (Guarded(path)) { note = "هاد مجلد أساسي، ما بحذفه"; return false; }
            // A test never touches anything outside its own folder.
            if (Paths.TestRoot != null && !Path.GetFullPath(path).StartsWith(Paths.TestRoot.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            {
                if (Util.Fake != null) Util.Fake("recycle", path);
                return true;
            }
            if (!Directory.Exists(path) && !File.Exists(path)) return true;
            // Delete, to the bin, without asking again; Windows still warns when something is too big for the bin.
            var o = new FileOperation { What = 3, From = path + "\0", Flags = 0x40 | 0x10 | 0x400 | 0x4000 };
            var code = SHFileOperation(ref o);
            Journal.Command("recycle", path, code, "");
            if (code == 0 && !o.Stopped && !Directory.Exists(path) && !File.Exists(path)) { note = "بسلة المحذوفات"; return true; }
            note = "في ملفات مفتوحة. سكّر البرنامج اللي بيستعملها وجرّب مرة تانية";
            return false;
        }
    }
}
