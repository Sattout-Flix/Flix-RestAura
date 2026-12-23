using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;

namespace RestAura
{
    // Plain words for what went wrong.
    public static class Explain
    {
        public static string Text(string status)
        {
            var known = new[] {
                new[] { "0x8A150014", "winget ما لقى البرنامج. تأكد من النت، أو نزّله من موقعه." },
                new[] { "0x8A150011", "الملف المنزّل ما طابق بصمته. جرّب بعدين." },
                new[] { "0x80070005", "ما في صلاحية. شغّل RestAura كمسؤول." },
                new[] { "0x80072EE7", "ما في نت، أو الـ DNS ما عم يشتغل." },
                new[] { "0x8A15", "خطأ من winget. حدّث «App Installer» من متجر مايكروسوفت وأعد المحاولة." },
                new[] { "مفتوحة", "سكّر البرنامج اللي مستعمل الملفات وأعد المحاولة." },
                new[] { "مو موجود", "النسخة ناقصة أو القرص انفصل." },
                new[] { "كلمة السر", "افتح النسخة من جديد واكتب كلمة السر." },
                new[] { "يدوي", "نزّله من موقعه، أو اربط ملف تنصيبه قبل النسخ." },
                new[] { "توقيع", "الملف متغيّر أو مو موثوق. نزّله من جديد من موقعه." } };
            if (!status.StartsWith("✗") && !status.StartsWith("⚠")) return "";
            var hit = known.FirstOrDefault(k => status.IndexOf(k[0], StringComparison.OrdinalIgnoreCase) >= 0);
            return "الحل: " + (hit == null ? "اكبس «أعد الفاشل»، وإذا تكرر انسخ السجل من صفحة «أدوات»." : hit[1]);
        }
    }

    // Every command and how it ended, for when something goes wrong.
    public static class Journal
    {
        static readonly StringBuilder buffer = new StringBuilder();

        public static void Command(string exe, string args, int code, string output)
        {
            lock (buffer)
            {
                buffer.AppendLine(DateTime.Now.ToString("HH:mm:ss") + "  " + exe + " " + (args.Length > 300 ? args.Substring(0, 300) + "..." : args) + "  → " + code);
                if (code != 0 && output != null)
                    foreach (var line in output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 2).Take(8)) buffer.AppendLine("      " + line);
                if (buffer.Length > 200000) buffer.Remove(0, 100000);
            }
        }

        public static string Text() { lock (buffer) return buffer.Length == 0 ? "ما في سجل لسا." : buffer.ToString(); }
    }

    public static class Safety
    {
        static volatile bool paused;
        public static bool Paused { get { return paused; } set { paused = value; } }

        public static void WaitIfPaused()
        {
            while (paused && !Util.Cancel) System.Threading.Thread.Sleep(200);
        }

        // False when the file was changed after signing, or signed by someone Windows rejects.
        public static bool SignatureOk(string file, out string note)
        {
            note = "";
            if (Util.Fake != null) return true;
            Environment.SetEnvironmentVariable("RA_FILE", file);
            string output;
            Util.Run("powershell", "-NoProfile -Command \"(Get-AuthenticodeSignature -LiteralPath $env:RA_FILE).Status\"", out output);
            var status = output.Trim();
            if (status == "HashMismatch" || status == "NotTrusted") { note = "توقيع ملف التنصيب مو سليم (" + status + ")، ما شغّلته"; return false; }
            if (status != "Valid") note = "ملف غير موقّع";
            return true;
        }

        // Copies what a restore is about to overwrite.
        public static int KeepOld(string target, IEnumerable<string> incoming, string keep)
        {
            var kept = 0;
            foreach (var rel in incoming)
            {
                if (Util.Cancel) break;
                var file = Tree.Long(Path.Combine(target, rel));
                if (!File.Exists(file)) continue;
                try
                {
                    var to = Tree.Long(Path.Combine(keep, rel));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Copy(file, to, true);
                    kept++;
                }
                catch (Exception) { }
            }
            return kept;
        }

        // Writes, reads back and times 64 MB.
        public static string TestDrive(string folder)
        {
            var file = Path.Combine(folder, "restaura-test.tmp");
            try
            {
                var block = new byte[1 << 20];
                new Random(7).NextBytes(block);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                using (var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                    for (var i = 0; i < 64; i++) f.Write(block, 0, block.Length);
                var write = 64 / Math.Max(0.05, watch.Elapsed.TotalSeconds);
                var read = new byte[1 << 20];
                using (var f = File.OpenRead(file))
                    for (var i = 0; i < 64; i++)
                    {
                        var got = 0;
                        while (got < read.Length) { var n = f.Read(read, got, read.Length - got); if (n == 0) return "⚠ القرص ما رجّع كل البيانات."; got += n; }
                        if (!read.SequenceEqual(block)) return "⚠ البيانات رجعت غلط. لا تستعمل هالقرص.";
                    }
                return "✓ الكتابة والقراءة سليمة.\nسرعة الكتابة: " + write.ToString("0") + " MB بالثانية\n(فحص صغير، ما بيغطّي كل مساحة القرص)";
            }
            catch (Exception ex) { return "✗ " + ex.Message; }
            finally { try { File.Delete(file); } catch (Exception) { } }
        }

        // Old installers and archives in Downloads that probably don't need to travel.
        public static string Unneeded()
        {
            var folder = Paths.Map()["DOWNLOADS"];
            if (!Directory.Exists(folder)) return "مجلد التنزيلات مو موجود، ما في شي أفحصه.";
            var b = new StringBuilder("ملفات بالتنزيلات ممكن ما تلزمك (أقدم من 90 يوم). ما بحذف شي.\n\n");
            var ext = new[] { ".exe", ".msi", ".iso", ".zip", ".rar", ".7z", ".apk" };
            long total = 0;
            foreach (var f in new DirectoryInfo(folder).GetFiles().Where(f => ext.Contains(f.Extension.ToLowerInvariant()) && f.LastWriteTime < DateTime.Now.AddDays(-90)).OrderByDescending(f => f.Length))
            {
                total += f.Length;
                b.AppendLine(Util.Human(f.Length) + "   " + f.Name);
            }
            return b.AppendLine().AppendLine("المجموع: " + Util.Human(total)).ToString();
        }

        // Spread a finished backup over several small drives, and put it back together.
        public static long PartLimit;   // tests only: pretend each drive holds this many bytes

        public static int Split(string backup, Func<string> nextDrive)
        {
            var files = Tree.Files(backup, false).OrderByDescending(f => new FileInfo(Tree.Long(Path.Combine(backup, f))).Length).ToList();
            var parts = 0;
            while (files.Count > 0)
            {
                var drive = nextDrive();
                if (drive == null) return -1;
                var free = PartLimit > 0 ? PartLimit : new DriveInfo(Path.GetPathRoot(drive)).AvailableFreeSpace - (50L << 20);
                var target = Path.Combine(drive, Path.GetFileName(backup) + "-part" + (parts + 1));
                var moved = new List<string>();
                foreach (var rel in files)
                {
                    var from = Tree.Long(Path.Combine(backup, rel));
                    var size = new FileInfo(from).Length;
                    if (size > free) continue;
                    var to = Tree.Long(Path.Combine(target, rel));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Copy(from, to, true);
                    free -= size;
                    moved.Add(rel);
                }
                if (moved.Count == 0) return -1;
                files = files.Except(moved).ToList();
                parts++;
            }
            return parts;
        }

        public static void Join(string part, string into)
        {
            foreach (var rel in Tree.Files(part, false))
            {
                var to = Tree.Long(Path.Combine(into, rel));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(Tree.Long(Path.Combine(part, rel)), to, true);
            }
        }

        // Network drivers next to a small script, for a fresh Windows with no internet.
        public static string NetworkDrivers(string usb)
        {
            var infs = new HashSet<string>();
            using (var q = new ManagementObjectSearcher("SELECT InfName FROM Win32_PnPSignedDriver WHERE DeviceClass='NET'"))
            using (var res = q.Get())
                foreach (ManagementObject o in res)
                {
                    var inf = o["InfName"] as string;
                    if (inf != null && inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase)) infs.Add(inf);
                }
            if (infs.Count == 0) return "تعريف النت تبعك جزء من ويندوز، فما في شي لازم ينحفظ.";
            var folder = Path.Combine(usb, "NetDrivers");
            var failed = 0;
            foreach (var inf in infs)
            {
                var one = Path.Combine(folder, Path.GetFileNameWithoutExtension(inf));
                Directory.CreateDirectory(one);
                string output;
                if (Util.Run("pnputil", "/export-driver " + inf + " \"" + one + "\"", out output) != 0) failed++;
            }
            File.WriteAllText(Path.Combine(usb, "Install-Network-Drivers.cmd"),
                "@echo off\r\nrem Run as administrator\r\npnputil /add-driver \"%~dp0NetDrivers\\*.inf\" /subdirs /install\r\npause\r\n");
            return (infs.Count - failed) + " تعريف نت صار بالفلاشة.\nبعد الفورمات كبس يمين على Install-Network-Drivers.cmd وشغّله كمسؤول.";
        }

        // Answers the first-run questions. It deliberately says nothing about disks or the licence.
        public static string Unattend(string usb)
        {
            var culture = System.Globalization.CultureInfo.CurrentCulture.Name;
            var zone = System.Security.SecurityElement.Escape(TimeZoneInfo.Local.Id);
            var file = Path.Combine(usb, "autounattend.xml");
            if (File.Exists(file)) return "في ملف autounattend.xml على الفلاشة من قبل، ما غيّرته.";
            var arch = Environment.Is64BitOperatingSystem ? "amd64" : "x86";
            var head = "name=\"Microsoft-Windows-{0}\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\"";
            File.WriteAllText(file,
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<unattend xmlns=\"urn:schemas-microsoft-com:unattend\">\r\n <settings pass=\"oobeSystem\">\r\n" +
                "  <component " + string.Format(head, "International-Core") + ">\r\n   <InputLocale>" + culture + "</InputLocale><SystemLocale>" + culture + "</SystemLocale><UserLocale>" + culture + "</UserLocale>\r\n  </component>\r\n" +
                "  <component " + string.Format(head, "Shell-Setup") + ">\r\n   <TimeZone>" + zone + "</TimeZone>\r\n   <OOBE><ProtectYourPC>3</ProtectYourPC></OOBE>\r\n  </component>\r\n </settings>\r\n</unattend>\r\n", new UTF8Encoding(false));
            return "انكتب autounattend.xml: اللغة والمنطقة الزمنية وإعدادات الخصوصية.\nما فيه أي أمر للأقراص، فما بيمسح شي.";
        }

        // What is on each disk, so the right one gets wiped.
        public static string Disks()
        {
            var b = new StringBuilder("أقراصك: قبل ما تمسح، تأكد أي واحد هو\n");
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                b.AppendLine().AppendLine(d.Name + "  " + d.VolumeLabel + "  " + Util.Human(d.TotalSize) + " (فاضي " + Util.Human(d.AvailableFreeSpace) + ")" +
                    (d.Name.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase) ? "  ← الويندوز هون، هاد اللي بيتفرمت" : "  ← لا تمسحه إذا بدك محتوياته"));
                try { foreach (var e in d.RootDirectory.GetDirectories().Where(x => (x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).Take(10)) b.AppendLine("      " + e.Name); }
                catch (Exception) { }
            }
            return b.ToString();
        }

        // What a restore would do, without doing any of it.
        public static string Preview(List<Item> items)
        {
            var b = new StringBuilder("تجربة بدون تنفيذ: هيك رح يصير\n\n");
            var n = 0;
            foreach (var i in Engine.Prioritize(Engine.Sorted(items), Engine.Options.InstallFirst))
            {
                string what;
                switch (i.Kind)
                {
                    case "winget": what = Engine.Options.Offline && i.Get("rel") != null ? "تنصيب من الملف المحفوظ" : "تنزيل وتنصيب عبر winget"; break;
                    case "manual": what = i.Get("rel") != null ? "فتح ملف التنصيب المحفوظ" : "ما بيتنصّب، بإيدك"; break;
                    case "driver": what = "تنصيب تعريف"; break;
                    case "steam": what = "طلب تنزيل من Steam أو ربط المكتبة"; break;
                    case "folder": what = "نسخ ملفات على " + i.Get("path"); break;
                    case "reg": what = "استيراد إعدادات بالـ Registry"; break;
                    case "wifi": what = "إضافة شبكة واي فاي"; break;
                    case "task": what = "إنشاء مهمة مجدولة"; break;
                    default: what = i.Info; break;
                }
                b.AppendLine((++n) + ". " + i.Name + "  —  " + what);
            }
            return b.ToString();
        }

        // Rough minutes, to set expectations.
        public static int Minutes(IEnumerable<Item> items)
        {
            var list = items.ToList();
            var bytes = list.Where(i => i.Section != "games" && i.Size > 0).Sum(i => i.Size);
            return (int)Math.Ceiling(list.Count(i => i.Kind == "winget") * 1.2 + list.Count(i => i.Kind == "driver") * 0.1 + bytes / (100.0 * (1 << 20)) / 60 + 2);
        }

        public static string Remaining(List<Item> items)
        {
            var b = new StringBuilder("شو ضل بإيدك\n");
            var failed = items.Where(i => i.Section != "accounts" && (i.Status.StartsWith("✗") || i.Kind == "extension" && i.Selected)).ToList();
            foreach (var i in failed) b.AppendLine("☐ " + i.Name + "  " + i.Status);
            foreach (var i in items.Where(i => i.Section == "accounts")) b.AppendLine("☐ سجّل دخول: " + i.Name);
            return b.ToString();
        }
    }
}
