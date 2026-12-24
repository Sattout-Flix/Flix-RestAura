using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace RestAura
{
    public class BackupOptions
    {
        public bool Installers;
        public bool Compress;
        public Vault Vault;            // null = not encrypted
        public string UpdateDir;       // null = new backup
        public string Parent;
    }

    public class BackupResult
    {
        public string Dir;
        public List<string> Problems = new List<string>();
        public bool Ready { get { return Problems.Count == 0 && !Util.Cancel; } }
    }

    public static class Engine
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SystemParametersInfo(int action, int param, string value, int flags);

        static readonly string[] Order = { "drivers", "wifi", "programs", "windows", "appsettings", "saves", "files", "games", "browser", "more" };

        public static List<Item> Sorted(IEnumerable<Item> items)
        {
            return items.Where(i => i.Selected && i.Section != "accounts")
                        .OrderBy(i => Array.IndexOf(Order, i.Section)).ToList();
        }

        static string Q(string s) { return "\"" + s.TrimEnd('\\') + (s.EndsWith("\\") ? "\\\\" : "") + "\""; }

        // Stable name of an item's data inside a backup, so that an update reuses it.
        static string RelFor(Item it)
        {
            using (var sha = SHA1.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(it.Key));
                return it.Section + "\\" + Util.Safe(it.Name) + " " + BitConverter.ToString(h, 0, 4).Replace("-", "");
            }
        }

        static bool Robocopy(string from, string to, string extra)
        {
            string output;
            var code = Util.Run("robocopy", Q(from) + " " + Q(to) + " /E /XJD /MT:8 /R:0 /W:0 /NFL /NDL /NJH /NP " + extra, out output);
            // 8 and above means at least one file could not be copied.
            return code >= 0 && code < 8;
        }

        // Flash drives are very slow at writing thousands of small files, so such a folder is stored as one file.
        // Personal files stay as they are, and so does anything too big for one file on FAT32.
        const int BundleFiles = 300;

        static bool Bundle(Item it, string source, List<string> files)
        {
            if (it.Kind != "folder" || it.Section == "files" || files.Count < BundleFiles) return false;
            long total = 0;
            foreach (var f in files)
            {
                var info = new FileInfo(Tree.Long(Path.Combine(source, f)));
                if (info.Exists) total += info.Length;
            }
            return total < 3500L << 20;
        }

        // Open programs create and delete files while we copy: one that is gone from the source is not a loss.
        public static bool NotCopied(string source, string copy)
        {
            var from = new FileInfo(Tree.Long(source));
            if (!from.Exists) return false;
            var to = new FileInfo(Tree.Long(copy));
            return !to.Exists || to.Length != from.Length;
        }

        // ---------- backup ----------
        public static BackupResult Backup(List<Item> items, BackupOptions opt, Action<int, int, string> progress)
        {
            var chosen = Sorted(items);
            var dir = opt.UpdateDir ?? Path.Combine(opt.Parent, "RestAura-Backup-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
            foreach (var f in chosen.Where(i => i.Kind == "folder"))
            {
                var src = Paths.Expand(f.Get("path")).TrimEnd('\\') + "\\";
                if ((Path.GetFullPath(dir).TrimEnd('\\') + "\\").StartsWith(src, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("مكان الحفظ جوّا مجلد رح ينتسخ (" + f.Name + "). اختار مكان تاني.");
            }

            var old = opt.UpdateDir != null ? Manifest.Load(opt.UpdateDir) : null;
            Directory.CreateDirectory(dir);
            var manifest = new Manifest
            {
                App = "RestAura", Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Computer = Environment.MachineName, Items = new List<Item>(),
                Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Lock = opt.Vault == null ? null : opt.Vault.Lock, Incomplete = true
            };
            // Entries of an older backup stay unless this run replaces them.
            var keep = old == null ? new Dictionary<string, Item>() :
                old.Items.Where(i => i.Section != "accounts").GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.First());
            var self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            File.Copy(self, Path.Combine(dir, "RestAura.exe"), true);

            var result = new BackupResult { Dir = dir };
            var done = new List<Item>();
            int n = 0;
            foreach (var it in chosen)
            {
                if (Util.Cancel) break;
                Safety.WaitIfPaused();
                if (!Directory.Exists(dir)) throw new IOException("انفصل القرص. وصّله واكبس «حدّث نسخة قديمة»، وبيكمّل من وين وقف.");
                progress(n++, chosen.Count, it.Name);
                it.Status = "عم ينحفظ...";
                string note = "";
                bool ok;
                Item previous;
                keep.TryGetValue(it.Key, out previous);
                try { ok = BackupOne(dir, it, previous, opt, out note); }
                catch (Exception ex) { ok = false; note = ex.Message; }
                if (Util.Cancel) { it.Status = "توقّف"; break; }
                var missing = it.Get("missing");
                if (ok && missing != null) result.Problems.Add(it.Name + ": " + missing + " ملف ما انتسخ");
                if (!ok) result.Problems.Add(it.Name + ": " + note);
                it.Status = ok ? (missing != null ? "⚠ ناقص " + missing + " ملف" : (note.Length > 0 ? "✓ " + note : "✓ انحفظ")) : "✗ " + note;
                it.Data["ok"] = ok ? "1" : "0";
                keep.Remove(it.Key);
                done.Add(it);
                manifest.Items = done.Concat(keep.Values).ToList();
                manifest.Save(dir);
            }
            manifest.Items = done.Concat(keep.Values).Concat(items.Where(i => i.Section == "accounts")).ToList();
            manifest.Incomplete = Util.Cancel;
            manifest.Save(dir);
            Report.Write(dir, manifest);
            progress(n, chosen.Count, "");
            return result;
        }

        static bool BackupOne(string dir, Item it, Item previous, BackupOptions opt, out string note)
        {
            note = "";
            foreach (var k in new[] { "rel", "missing", "print", "enc", "pack" }) it.Data.Remove(k);
            var skip = Skips(it);
            var archive = opt.Vault != null || opt.Compress;
            var rel = RelFor(it);
            var target = Path.Combine(dir, rel);
            var packed = previous != null && previous.Get("pack") != null;
            var had = previous != null && previous.Get("rel") != null && previous.Get("ok") == "1" &&
                      (previous.Get("enc") != null) == (opt.Vault != null) && (packed || !archive) &&
                      (packed ? File.Exists(Tree.Long(target + ".rae")) : Directory.Exists(Tree.Long(target)));

            string source = null;        // folder that holds what gets stored
            string temp = null;          // export area outside the backup, removed afterwards
            var skipCaches = false;
            try
            {
                if (it.Kind == "folder")
                {
                    if (it.Get("secret") != null && opt.Vault == null) { note = "ما انحفظ: بدها نسخة مقفولة بكلمة سر"; return false; }
                    source = Paths.Expand(it.Get("path"));
                    if (!Directory.Exists(source)) { note = "المجلد مو موجود"; return false; }
                    skipCaches = it.Section != "files";
                    var print = Tree.Print(source, skipCaches, skip) + "|" + string.Join(";", skip.Concat(Tree.Excludes));
                    it.Data["print"] = print;
                    if (had && previous.Get("print") == print && previous.Get("missing") == null)
                    { Reuse(it, previous); note = "ما تغيّر"; return true; }
                }
                else
                {
                    if (had && it.Kind == "winget" && opt.Installers) { Reuse(it, previous); note = "ملف التنصيب موجود"; return true; }
                    temp = Path.Combine(Path.GetTempPath(), "RestAura-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(temp);
                    bool hasData;
                    if (!Export(temp, it, opt.Installers, out hasData, out note)) return false;
                    if (!hasData) return true;
                    source = temp;
                }

                var files = Tree.Files(source, skipCaches, it.Kind == "folder" ? skip : null);
                Directory.CreateDirectory(Tree.Long(Path.GetDirectoryName(target)));
                int missing;
                if (archive || Bundle(it, source, files))
                {
                    // An older backup may hold this folder as loose files.
                    if (Directory.Exists(Tree.Long(target))) { Remove(target); File.Delete(Tree.Long(target + ".sums")); }
                    missing = (opt.Vault ?? Vault.Plain).Pack(target + ".rae", source, files, opt.Compress);
                    it.Data["pack"] = "1";
                    if (opt.Vault != null) it.Data["enc"] = "1";
                }
                else
                {
                    if (it.Kind != "folder" && Directory.Exists(Tree.Long(target))) Remove(target);
                    if (File.Exists(Tree.Long(target + ".rae"))) File.Delete(Tree.Long(target + ".rae"));
                    Directory.CreateDirectory(Tree.Long(target));
                    if (it.Kind == "folder" && opt.UpdateDir != null)
                    {
                        var changed = files.Where(f =>
                        {
                            var was = new FileInfo(Tree.Long(Path.Combine(target, f)));
                            return was.Exists && was.LastWriteTimeUtc != File.GetLastWriteTimeUtc(Tree.Long(Path.Combine(source, f)));
                        }).ToList();
                        if (changed.Count > 0) Safety.KeepOld(target, changed, Path.Combine(dir, "history", DateTime.Now.ToString("yyyy-MM-dd-HHmmss"), rel));
                    }
                    Robocopy(source, target, (skipCaches ? Paths.CacheArgs() : "") + SkipArgs(source, skip));
                    missing = files.Count(f => NotCopied(Path.Combine(source, f), Path.Combine(target, f)));
                    Tree.WriteSums(target, target + ".sums");
                }
                it.Data["rel"] = rel;
                if (missing > 0) it.Data["missing"] = missing.ToString();
                if (it.Kind == "winget") note = "مع ملف التنصيب";
                if (it.Kind != "folder") it.Size = Util.DirSize(source);
                return true;
            }
            finally { if (temp != null) Remove(temp); }
        }

        // Files and folders the user unticked while browsing an item.
        static string[] Skips(Item it)
        {
            return (it.Get("skip") ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        }

        static string SkipArgs(string source, string[] skip)
        {
            var names = Tree.Excludes.Where(x => x.IndexOf('"') < 0).Select(x => "\"" + x + "\"").ToList();
            var dirs = names.ToList();
            foreach (var s in skip)
            {
                var full = Path.Combine(source, s);
                if (Directory.Exists(full)) dirs.Add(Q(full)); else names.Add(Q(full));
            }
            return (names.Count > 0 ? " /XF " + string.Join(" ", names) : "") + (dirs.Count > 0 ? " /XD " + string.Join(" ", dirs) : "");
        }

        static void Reuse(Item it, Item previous)
        {
            foreach (var k in new[] { "rel", "enc", "pack", "missing" })
                if (previous.Get(k) != null) it.Data[k] = previous.Get(k);
            if (it.Kind != "folder") it.Size = previous.Size;
        }

        static void Remove(string dir)
        {
            try { Directory.Delete(Tree.Long(dir), true); }
            catch (Exception) { }
        }

        // Puts the data of a non-folder item into temp. hasData is false when the list entry is enough.
        static bool Export(string temp, Item it, bool installers, out bool hasData, out string note)
        {
            note = "";
            hasData = true;
            string output;
            switch (it.Kind)
            {
                case "winget":
                    if (!installers || it.Get("source") != "winget") { hasData = false; note = "انحفظ بالقائمة"; return true; }
                    var code = Util.Run("winget", "download --id \"" + it.Get("id") + "\" -e --source winget -d " + Q(temp) +
                        " --accept-source-agreements --accept-package-agreements --disable-interactivity", out output, Encoding.UTF8);
                    if (code != 0) { hasData = false; note = "بالقائمة بس، بينزل من النت"; }
                    return true;

                case "manual":
                    var setup = it.Get("setup");
                    if (setup == null) { hasData = false; note = "انحفظ بالقائمة"; return true; }
                    if (!File.Exists(setup)) { note = "ملف التنصيب اللي ربطته مو موجود"; return false; }
                    File.Copy(setup, Path.Combine(temp, Path.GetFileName(setup)), true);
                    it.Data["setupName"] = Path.GetFileName(setup);
                    note = "مع ملف التنصيب";
                    return true;

                case "steam":
                case "epic":
                case "othergame":
                case "printer":
                case "extension":
                case "info":
                case "defaults":
                case "vscode":
                case "pip":
                case "npm":
                    hasData = false;
                    note = "انحفظ بالقائمة";
                    return true;

                case "assoc":
                    hasData = false;
                    note = "انحفظ بالقائمة";
                    return true;

                case "env":
                    Plus.ExportVariables(temp);
                    return true;

                case "hosts":
                    File.Copy(Plus.SystemHosts(), Path.Combine(temp, "hosts"), true);
                    return true;

                case "quickaccess":
                    File.Copy(Paths.Expand(it.Get("path")), Path.Combine(temp, "pins.bin"), true);
                    return true;

                case "gitconfig":
                    File.Copy(Paths.Expand(it.Get("path")), Path.Combine(temp, "gitconfig"), true);
                    return true;

                case "bookmarks":
                    File.WriteAllText(Path.Combine(temp, "bookmarks.html"), More.BookmarksHtml(Paths.Expand(it.Get("path"))), Encoding.UTF8);
                    File.Copy(Paths.Expand(it.Get("path")), Path.Combine(temp, "Bookmarks"), true);
                    return true;

                case "browserset":
                    return Browsers.Save(it, temp, out note);

                case "task":
                    if (Util.Run("schtasks", "/query /tn \"" + it.Name.Replace("\"", "") + "\" /xml", out output) != 0)
                    { note = "ما قدرت أصدّر المهمة"; return false; }
                    File.WriteAllText(Path.Combine(temp, "task.xml"), output.Trim(), Encoding.Unicode);
                    return true;

                case "driver":
                    if (Util.Run("pnputil", "/export-driver " + it.Get("inf") + " " + Q(temp), out output) != 0)
                    { note = "ما قدرت أصدّر التعريف"; return false; }
                    return true;

                case "reg":
                    int i = 0, done = 0;
                    foreach (var key in it.Get("keys").Split('|'))
                        if (Util.Run("reg", "export \"" + key + "\" " + Q(Path.Combine(temp, (i++) + ".reg")) + " /y", out output) == 0) done++;
                    if (done == 0) note = "ما في إعدادات محفوظة";
                    return done > 0;

                case "wallpaper":
                    File.Copy(it.Get("path"), Path.Combine(temp, "wallpaper" + Path.GetExtension(it.Get("path"))), true);
                    return true;

                case "power":
                    if (Util.Run("powercfg", "/export " + Q(Path.Combine(temp, "plan.pow")) + " " + it.Get("guid"), out output) != 0)
                    { note = "ما قدرت أصدّر خطة الطاقة"; return false; }
                    return true;

                case "fonts":
                    foreach (var pair in it.Get("files").Split('|'))
                    {
                        var file = pair.Split('*')[1];
                        if (File.Exists(file)) File.Copy(file, Path.Combine(temp, Path.GetFileName(file)), true);
                    }
                    return true;

                case "wifi":
                    Util.Run("netsh", "wlan export profile name=\"" + it.Name.Replace("\"", "") + "\" key=clear folder=" + Q(temp), out output);
                    if (Directory.GetFiles(temp, "*.xml").Length == 0) { note = "ما قدرت أصدّر الشبكة"; return false; }
                    return true;
            }
            note = "نوع غير معروف";
            return false;
        }

        // ---------- verify ----------
        public static List<string> Verify(string dir, Vault vault, Action<int, int, string> progress)
        {
            var manifest = Manifest.Load(dir);
            var problems = new List<string>();
            var list = manifest.Items.Where(i => i.Section != "accounts").ToList();
            var n = 0;
            foreach (var it in list)
            {
                if (Util.Cancel) { problems.Add("الفحص توقّف قبل ما يخلص"); break; }
                progress(n++, list.Count, it.Name);
                if (it.Get("ok") != "1") { problems.Add(it.Name + ": ما انحفظ"); continue; }
                if (it.Get("missing") != null) problems.Add(it.Name + ": ناقص " + it.Get("missing") + " ملف");
                if (it.Get("rel") == null) continue;
                try
                {
                    var saved = Saved(dir, it);
                    if (IsPacked(it))
                    {
                        if (!For(it, vault).Check(saved + ".rae")) problems.Add(it.Name + ": الملف تالف");
                    }
                    else
                    {
                        var bad = Tree.CheckSums(saved, saved + ".sums");
                        if (bad > 0) problems.Add(it.Name + ": " + bad + " ملف تالف أو ناقص");
                    }
                }
                catch (Exception ex) { problems.Add(it.Name + ": " + ex.Message); }
            }
            progress(n, list.Count, "");
            return problems;
        }

        // ---------- restore ----------
        public static void Restore(string dir, List<Item> items, Vault vault, Action<int, int, string> progress)
        {
            var chosen = Prioritize(Sorted(items));
            var pending = chosen.Select(i => i.Key).ToList();
            Resume.Save(dir, pending);
            try { OldProfile = Manifest.Load(dir).Profile; } catch (Exception) { OldProfile = null; }
            Undo = Path.Combine(dir, "undo-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
            if (Options.RestorePoint && Paths.TestRoot == null) { progress(0, chosen.Count, "عم أعمل نقطة استعادة"); CreateRestorePoint(); }
            var early = new HashSet<Item>();
            int n = 0;
            foreach (var it in chosen)
            {
                Safety.WaitIfPaused();
                if (Util.Cancel) break;
                // Drivers and Wi-Fi go first; the parallel installs start right after them.
                if (Options.Parallel && !Options.Offline && it.Kind == "winget" && early.Count == 0) InstallTogether(chosen, early, progress);
                if (early.Contains(it)) { n++; pending.Remove(it.Key); Resume.Save(dir, pending); continue; }
                progress(n++, chosen.Count, it.Name);
                it.Status = "عم يرجع...";
                string note = "";
                bool ok;
                try { ok = RestoreOne(dir, it, vault, out note); }
                catch (Exception ex) { ok = false; note = ex.Message; }
                it.Status = (ok ? "✓ " : "✗ ") + (note.Length > 0 ? note : (ok ? "رجع" : "ما زبط"));
                try { File.AppendAllText(Path.Combine(dir, "restore-log.txt"), DateTime.Now.ToString("s") + "  " + it.Name + "  " + it.Status + "\r\n", Encoding.UTF8); }
                catch (Exception) { }
                if (Util.Cancel) break;
                pending.Remove(it.Key);
                Resume.Save(dir, pending);
            }
            // Stopping on purpose ends the resume too; only a restart or a crash should bring it back.
            Resume.Clear(dir);
            Report.WriteRestore(dir, chosen);
            progress(n, chosen.Count, "");
        }

        public static bool IsPacked(Item it) { return it.Get("pack") != null || it.Get("enc") != null; }

        static Vault For(Item it, Vault vault) { return it.Get("enc") != null ? vault : Vault.Plain; }

        public static Prefs Options = new Prefs();
        static string OldProfile, Undo;

        static Dictionary<string, Version> installedDrivers;

        static bool HasNewer(Item it)
        {
            if (Util.Fake != null) return false;
            if (installedDrivers == null)
            {
                installedDrivers = new Dictionary<string, Version>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (var q = new System.Management.ManagementObjectSearcher("SELECT DeviceName, DriverVersion FROM Win32_PnPSignedDriver WHERE InfName LIKE 'oem%'"))
                    using (var res = q.Get())
                        foreach (System.Management.ManagementObject o in res)
                        {
                            Version v;
                            if (o["DeviceName"] != null && Version.TryParse(Convert.ToString(o["DriverVersion"]), out v)) installedDrivers[(string)o["DeviceName"]] = v;
                        }
                }
                catch (Exception) { }
            }
            Version have, saved;
            return installedDrivers.TryGetValue(it.Name, out have) && Version.TryParse((it.Info ?? "").Split('·').Last().Trim(), out saved) && have >= saved;
        }

        public static List<Item> Prioritize(List<Item> items)
        {
            var first = new[] { "7-Zip", "WinRAR", "Chrome", "Firefox", "Brave", "Kaspersky", "Steam", "Epic Games" };
            Func<Item, int> rank = i =>
            {
                if (i.Section != "programs") return 0;
                var k = Array.FindIndex(first, a => i.Name.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0);
                return k < 0 ? first.Length : k;
            };
            // OrderBy is stable, so everything keeps its section order.
            return items.OrderBy(i => Array.IndexOf(Order, i.Section)).ThenBy(i => i.Get("tag") == null ? 1 : 0).ThenBy(rank).ToList();
        }

        static void CreateRestorePoint()
        {
            string output;
            Util.Run("powershell", "-NoProfile -Command \"Enable-ComputerRestore -Drive $env:SystemDrive; Checkpoint-Computer -Description RestAura -RestorePointType MODIFY_SETTINGS\"", out output);
        }

        static void InstallTogether(List<Item> chosen, HashSet<Item> done, Action<int, int, string> progress)
        {
            var list = chosen.Where(i => i.Kind == "winget" && i.Get("location") == null).ToList();
            var finished = 0;
            System.Threading.Tasks.Parallel.ForEach(list, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, it =>
            {
                if (Util.Cancel) return;
                it.Status = "عم يتنصّب...";
                string output;
                var code = Util.Run("winget", InstallArgs(it), out output, Encoding.UTF8);
                // A failure here (often another installer holding the lock) gets a second, single try later.
                if (code == 0 || AlreadyThere(code))
                {
                    it.Status = code == 0 ? "✓ تنصّب" : "✓ منصّب من قبل";
                    lock (done) done.Add(it);
                }
                progress(System.Threading.Interlocked.Increment(ref finished), chosen.Count, it.Name);
            });
        }

        static string InstallArgs(Item it)
        {
            var location = it.Get("location");
            return "install --id \"" + it.Get("id").Replace("\"", "") + "\" -e --source " +
                (it.Get("source") == "msstore" ? "msstore" : "winget") +
                " --silent --accept-source-agreements --accept-package-agreements --disable-interactivity" +
                (location == null || location.Contains("\"") ? "" : " --location " + Q(Path.Combine(location, Util.Safe(it.Name)))) +
                (Options.SameVersion && More.SafePackage(it.Get("version")) ? " --version " + it.Get("version") : "");
        }

        // UPDATE_NOT_APPLICABLE / PACKAGE_ALREADY_INSTALLED
        static bool AlreadyThere(int code) { return code == unchecked((int)0x8A15002B) || code == unchecked((int)0x8A150061); }

        // Installs silently from the installer stored in the backup, using what its winget manifest says.
        static bool InstallSaved(string folder, out string note)
        {
            note = "";
            var setup = Installer(folder);
            if (setup == null) { note = "ما في ملف تنصيب محفوظ"; return false; }
            if (!Safety.SignatureOk(setup, out note)) return false;
            var yaml = Directory.GetFiles(folder, "*.yaml").Select(File.ReadAllText).FirstOrDefault() ?? "";
            var type = System.Text.RegularExpressions.Regex.Match(yaml, @"InstallerType:\s*(\w+)").Groups[1].Value.ToLowerInvariant();
            var silent = System.Text.RegularExpressions.Regex.Match(yaml, @"(?m)^\s+Silent:\s*(.+?)\s*$").Groups[1].Value.Trim('\'', '"');
            var ext = Path.GetExtension(setup).ToLowerInvariant();
            string exe = setup, args = silent;
            if (ext == ".msi") { exe = "msiexec"; args = "/i " + Q(setup) + " /qn /norestart"; }
            else if (ext.StartsWith(".msix")) { exe = "powershell"; args = "-NoProfile -Command \"Add-AppxPackage -Path '" + setup.Replace("'", "''") + "'\""; }
            else if (args.Length == 0) args = type == "nullsoft" ? "/S" : type == "inno" ? "/VERYSILENT /NORESTART" : type == "burn" ? "/quiet /norestart" : "";
            if (args.Length == 0) return false;
            string output;
            var code = Util.Run(exe, args, out output);
            note = code == 0 || code == 3010 ? "تنصّب بدون نت" : "ملف التنصيب المحفوظ فشل (كود " + code + ")";
            return code == 0 || code == 3010;
        }

        // Points registry values at this user folder when the account name changed.
        public static string RewriteProfile(string text, string from, string to)
        {
            if (string.IsNullOrEmpty(from) || from.Equals(to, StringComparison.OrdinalIgnoreCase)) return text;
            var pattern = System.Text.RegularExpressions.Regex.Escape(from.Replace(@"\", @"\\")) + @"(?=\\\\|"")";
            return System.Text.RegularExpressions.Regex.Replace(text, pattern, m => to.Replace(@"\", @"\\"),
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        public static string Saved(string dir, Item it)
        {
            var rel = it.Get("rel");
            if (string.IsNullOrEmpty(rel)) return null;
            var full = Path.GetFullPath(Path.Combine(dir, rel));
            if (!full.StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("مسار غير مقبول بملف النسخة");
            return full;
        }

        static bool RestoreOne(string dir, Item it, Vault vault, out string note)
        {
            note = "";
            var saved = Saved(dir, it);
            var encrypted = it.Get("enc") != null;
            if (saved != null && !(IsPacked(it) ? File.Exists(saved + ".rae") : Directory.Exists(saved)))
            { note = "ملفاته مو موجودة بالنسخة"; return false; }
            var listOnly = it.Kind == "winget" || it.Kind == "manual" || it.Kind == "steam" || it.Kind == "epic" ||
                           it.Kind == "othergame" || it.Kind == "printer" || new[] { "extension", "info", "defaults", "assoc", "vscode", "pip", "npm" }.Contains(it.Kind);
            if (saved == null && !listOnly) { note = "ملفاته مو موجودة بالنسخة"; return false; }
            if (encrypted && vault == null) { note = "بدها كلمة السر"; return false; }

            if (it.Kind == "folder")
            {
                var to = Paths.Target(it);
                var moved = to.Item2 ? " (القرص الأصلي مو موجود، رجع على المستندات)" : "";
                // Personal files: never replace a newer file with the older backup copy.
                var keepNewer = it.Section == "files";
                bool ok;
                var incoming = IsPacked(it) ? For(it, vault).List(saved + ".rae") : Tree.Files(saved, false);
                Safety.KeepOld(to.Item1, incoming, Path.Combine(dir, "overwritten", Util.Safe(it.Name)));
                if (IsPacked(it)) ok = For(it, vault).Extract(saved + ".rae", to.Item1, keepNewer) == 0;
                else ok = Robocopy(saved, to.Item1, keepNewer ? "/XO" : "");
                note = ok ? "رجع" + moved : "في ملفات ما رجعت (غالباً مفتوحة)";
                return ok;
            }

            string temp = null;
            var keepTemp = false;
            try
            {
                if (saved != null && IsPacked(it))
                {
                    temp = Path.Combine(Path.GetTempPath(), "RestAura-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(temp);
                    For(it, vault).Extract(saved + ".rae", temp, false);
                    saved = temp;
                }
                return Apply(it, saved, out note, out keepTemp);
            }
            finally { if (temp != null && !keepTemp) Remove(temp); }
        }

        static string Installer(string folder)
        {
            if (folder == null) return null;
            return Directory.GetFiles(folder).FirstOrDefault(f =>
                new[] { ".exe", ".msi", ".msix", ".msixbundle" }.Contains(Path.GetExtension(f).ToLowerInvariant()));
        }

        // Restores one non-folder item from "saved", a plain folder (or null).
        static bool Apply(Item it, string saved, out string note, out bool keepTemp)
        {
            note = "";
            keepTemp = false;
            string output;
            switch (it.Kind)
            {
                case "winget":
                    if (Options.Offline && InstallSaved(saved, out note)) return true;
                    var code = Util.Run("winget", InstallArgs(it), out output, Encoding.UTF8);
                    if (code == 0) { note = "تنصّب"; return true; }
                    if (AlreadyThere(code)) { note = "منصّب من قبل"; return true; }
                    var offline = Installer(saved);
                    string check = "";
                    if (offline != null && Safety.SignatureOk(offline, out check)) { Util.Open(offline); keepTemp = true; note = "فتحت ملف التنصيب المحفوظ، كمّله إنت"; return true; }
                    note = "ما تنصّب (كود 0x" + code.ToString("X8") + ")";
                    return false;
                case "gitconfig":
                    var config = Path.Combine(Paths.Map()["USERPROFILE"], ".gitconfig");
                    Directory.CreateDirectory(Path.GetDirectoryName(config));
                    if (File.Exists(config)) File.Copy(config, config + ".restaura-bak", true);
                    File.Copy(Path.Combine(saved, "gitconfig"), config, true);
                    return true;

                case "manual":
                    var setup = saved == null ? null : Path.Combine(saved, Path.GetFileName(it.Get("setupName") ?? ""));
                    if (setup != null && File.Exists(setup))
                    {
                        string signed;
                        if (!Safety.SignatureOk(setup, out signed)) { note = signed; return false; }
                        Util.Open(setup); keepTemp = true;
                        note = "فتحت ملف التنصيب، كمّله إنت" + (signed.Length > 0 ? " (" + signed + ")" : "");
                        return true;
                    }
                    note = "بدو تنصيب يدوي، استعمل الزر جنبه";
                    return false;

                case "steam":
                    var linked = Steam.Link(it, out note);
                    if (linked.HasValue) return linked.Value;
                    Util.Open("steam://install/" + long.Parse(it.Get("appid")));
                    System.Threading.Thread.Sleep(2500);
                    note = "انبعت لـ Steam";
                    return true;

                case "epic":
                    Util.Open("com.epicgames.launcher://apps/" + Uri.EscapeDataString(it.Get("appname")) + "?action=install");
                    System.Threading.Thread.Sleep(2500);
                    note = "انبعت لـ Epic";
                    return true;

                case "othergame":
                    note = "نزّلها من " + it.Get("launcher");
                    return true;

                case "env":
                    return Plus.RestoreVariables(saved, out note);

                case "hosts":
                    return Plus.RestoreHosts(saved, out note);

                case "quickaccess":
                    var pins = Paths.Expand(it.Get("path"));
                    Directory.CreateDirectory(Path.GetDirectoryName(pins));
                    if (File.Exists(pins)) File.Copy(pins, pins + ".restaura-bak", true);
                    File.Copy(Path.Combine(saved, "pins.bin"), pins, true);
                    return true;

                case "assoc":
                    var listFile = Path.Combine(Paths.Map()["DOCUMENTS"], "RestAura-file-types.txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(listFile));
                    File.WriteAllText(listFile, it.Get("list") ?? "", Encoding.UTF8);
                    note = "القائمة بالمستندات، اختارهم من الإعدادات";
                    return true;

                case "printer":
                    return Extras.AddPrinter(it, out note);

                case "extension":
                    note = "اكبس «افتح صفحتها» لتنصّبها";
                    return true;

                case "info":
                    note = "للتذكير، ما في شي بيرجع";
                    return true;

                case "defaults":
                    Util.Open("ms-settings:defaultapps");
                    note = "فتحت الإعدادات، اختارهم من هناك";
                    return true;

                case "vscode":
                case "pip":
                case "npm":
                    return More.Packages(it, out note);

                case "browserset":
                    return Browsers.Restore(it, saved, out note);

                case "bookmarks":
                    if (Browsers.PutBookmarks(it, saved)) { note = "رجعت، بتبين لما تفتحه"; return true; }
                    var docs = Paths.Map()["DOCUMENTS"];
                    Directory.CreateDirectory(docs);
                    var html = Path.Combine(docs, "RestAura-" + Util.Safe(it.Name) + ".html");
                    File.Copy(Path.Combine(saved, "bookmarks.html"), html, true);
                    note = "بالمستندات، استوردها من المتصفح";
                    return true;

                case "task":
                    var ran = Util.Run("schtasks", "/create /tn \"" + it.Name.Replace("\"", "") + "\" /xml " + Q(Path.Combine(saved, "task.xml")) + " /f", out output);
                    return ran == 0;

                case "driver":
                    if (HasNewer(it)) { note = "الموجود بالويندوز نفسه أو أحدث"; return true; }
                    var c = Util.Run("pnputil", "/add-driver " + Q(Path.Combine(saved, "*.inf")) + " /subdirs /install", out output);
                    // 259: nothing to update, 3010: reboot required
                    if (c == 3010) note = "تنصّب، بدو إعادة تشغيل";
                    return c == 0 || c == 259 || c == 3010;

                case "reg":
                    var all = true;
                    // Keep what is there now, so the change can be taken back.
                    var back = Path.Combine(Undo ?? Path.GetTempPath(), Util.Safe(it.Name));
                    Directory.CreateDirectory(back);
                    var k = 0;
                    foreach (var key in it.Get("keys").Split('|'))
                        Util.Run("reg", "export \"" + key + "\" " + Q(Path.Combine(back, (k++) + ".reg")) + " /y", out output);
                    foreach (var f in Directory.GetFiles(saved, "*.reg"))
                    {
                        var copy = Path.Combine(Path.GetTempPath(), "RestAura-" + Guid.NewGuid().ToString("N") + ".reg");
                        File.WriteAllText(copy, RewriteProfile(File.ReadAllText(f), OldProfile, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), Encoding.Unicode);
                        all &= Util.Run("reg", "import " + Q(copy), out output) == 0;
                        File.Delete(copy);
                    }
                    note = all ? "رجع، بيبين بعد إعادة التشغيل" : "بعض المفاتيح ما رجعت";
                    return all;

                case "wallpaper":
                    var picture = Directory.GetFiles(saved).First();
                    var pics = Paths.Map()["PICTURES"];
                    Directory.CreateDirectory(pics);
                    var dest = Path.Combine(pics, "RestAura-" + Path.GetFileName(picture));
                    File.Copy(picture, dest, true);
                    return Paths.TestRoot != null || SystemParametersInfo(20, 0, dest, 3);

                case "power":
                    var guid = Guid.NewGuid().ToString();
                    if (Util.Run("powercfg", "/import " + Q(Path.Combine(saved, "plan.pow")) + " " + guid, out output) != 0) return false;
                    return Util.Run("powercfg", "/setactive " + guid, out output) == 0;

                case "fonts":
                    Extras.InstallFonts(it, saved);
                    note = "رجعت، بتبين بعد إعادة التشغيل";
                    return true;

                case "wifi":
                    var good = true;
                    foreach (var f in Directory.GetFiles(saved, "*.xml"))
                        good &= Util.Run("netsh", "wlan add profile filename=" + Q(f) + " user=all", out output) == 0;
                    return good;
            }
            note = "نوع غير معروف";
            return false;
        }
    }
}
