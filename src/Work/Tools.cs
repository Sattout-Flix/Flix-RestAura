using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace RestAura
{
    public static class Tools
    {
        static IEnumerable<ManagementObject> Query(string scope, string query)
        {
            using (var s = new ManagementObjectSearcher(scope, query))
            using (var res = s.Get())
                foreach (ManagementObject o in res) yield return o;
        }

        static void Try(StringBuilder b, string title, Action action)
        {
            b.AppendLine().AppendLine("● " + title);
            try { action(); }
            catch (Exception) { b.AppendLine("   ما قدرت أقرأها (بدها صلاحية مسؤول)"); }
        }

        // What to know before wiping the disk. The product key is only shown, never stored.
        public static string Checklist()
        {
            var b = new StringBuilder("قبل ما تفرمت\n");
            Try(b, "مفتاح ويندوز", () =>
            {
                var key = Query(@"root\CIMV2", "SELECT OA3xOriginalProductKey FROM SoftwareLicensingService")
                    .Select(o => Convert.ToString(o["OA3xOriginalProductKey"])).FirstOrDefault(k => !string.IsNullOrEmpty(k));
                b.AppendLine("   " + (key ?? "ما في مفتاح مخزّن باللوحة (غالباً الترخيص رقمي ومربوط بحسابك)"));
                var active = Query(@"root\CIMV2", "SELECT LicenseStatus FROM SoftwareLicensingProduct WHERE ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL")
                    .Any(o => Convert.ToInt32(o["LicenseStatus"]) == 1);
                b.AppendLine("   الويندوز " + (active ? "مفعّل" : "مو مفعّل"));
            });
            Try(b, "تشفير BitLocker", () =>
            {
                var on = Query(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume")
                    .Where(o => Convert.ToInt32(o["ProtectionStatus"]) == 1).Select(o => Convert.ToString(o["DriveLetter"])).ToList();
                b.AppendLine(on.Count == 0 ? "   ما في أقراص محمية"
                    : "   ⚠ مشفّر: " + string.Join("، ", on) + " — احفظ مفتاح الاسترداد من account.microsoft.com/devices/recoverykey");
            });
            Try(b, "صحة الأقراص", () =>
            {
                foreach (var o in Query(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk"))
                    b.AppendLine("   " + o["FriendlyName"] + ": " + (Convert.ToInt32(o["HealthStatus"]) == 0 ? "سليم" : "⚠ فيه مشكلة، لا تحط النسخة عليه"));
            });
            b.AppendLine().AppendLine("● بإيدك إنت");
            foreach (var line in new[] { "شغّل مزامنة المتصفح", "تأكد إنك بتعرف كلمة سر حساب Microsoft وGoogle", "صدّر أو زامن كلمات السر من مدير كلمات السر",
                                          "سجّل رخص البرامج المدفوعة (Adobe وغيرها)", "افصل ترخيص أي برنامج محدود بعدد أجهزة", "خلّي رموز التحقق الاحتياطية معك" })
                b.AppendLine("   ☐ " + line);
            return b.ToString();
        }

        static IEnumerable<FileInfo> All(IEnumerable<string> roots)
        {
            foreach (var root in roots.Where(Directory.Exists))
                foreach (var rel in Tree.Files(root, true))
                {
                    FileInfo f = null;
                    try { f = new FileInfo(Tree.Long(Path.Combine(root, rel))); var unused = f.Length; }
                    catch (Exception) { f = null; }
                    if (f != null) yield return f;
                }
        }

        static string Plain(string p) { return p.StartsWith(@"\\?\") ? p.Substring(4) : p; }

        public static string Largest(List<string> roots)
        {
            var b = new StringBuilder("أكبر 20 ملف\n\n");
            foreach (var f in All(roots).OrderByDescending(f => f.Length).Take(20))
                b.AppendLine(Util.Human(f.Length) + "   " + Plain(f.FullName));
            return b.ToString();
        }

        public static string Duplicates(List<string> roots)
        {
            var groups = new List<List<FileInfo>>();
            // Same size first, so that only real candidates get read. Cloud-only files are left alone.
            foreach (var same in All(roots).Where(f => f.Length > 1 << 20 && ((int)f.Attributes & 0x400000) == 0).GroupBy(f => f.Length).Where(g => g.Count() > 1))
            {
                if (Util.Cancel) break;
                groups.AddRange(same.GroupBy(Hash).Where(g => g.Key.Length > 0 && g.Count() > 1).Select(g => g.ToList()));
            }
            var waste = groups.Sum(g => g[0].Length * (g.Count - 1));
            var b = new StringBuilder("ملفات مكررة (أكبر من 1 ميجا): " + groups.Count + " مجموعة، مساحة زايدة " + Util.Human(waste) + "\nما بحذف شي، هاي قائمة بس.\n");
            foreach (var g in groups.OrderByDescending(g => g[0].Length).Take(100))
            {
                b.AppendLine().AppendLine(Util.Human(g[0].Length));
                foreach (var f in g) b.AppendLine("   " + Plain(f.FullName));
            }
            return b.ToString();
        }

        static string Hash(FileInfo f)
        {
            try
            {
                using (var sha = SHA256.Create())
                using (var s = f.OpenRead()) return Convert.ToBase64String(sha.ComputeHash(s));
            }
            catch (Exception) { return ""; }
        }

        public static string Chart(List<Item> items, Dictionary<string, string> titles)
        {
            var sizes = items.Where(i => i.Selected && i.Size > 0 && i.Section != "games")
                .GroupBy(i => i.Section).Select(g => new { g.Key, Size = g.Sum(i => i.Size) }).OrderByDescending(x => x.Size).ToList();
            if (sizes.Count == 0) return "ما في أحجام محسوبة لسا.";
            var max = sizes[0].Size;
            var b = new StringBuilder("وين رايحة المساحة (المحدد)\n\n");
            foreach (var x in sizes)
                b.AppendLine((titles.ContainsKey(x.Key) ? titles[x.Key] : x.Key) + "  " + Util.Human(x.Size))
                 .AppendLine(new string('█', Math.Max(1, (int)(40 * x.Size / max)))).AppendLine();
            return b.ToString();
        }

        public static string Compare(string olderDir, string newerDir)
        {
            var a = Manifest.Load(olderDir).Items.Where(i => i.Section != "accounts").GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.First());
            var n = Manifest.Load(newerDir).Items.Where(i => i.Section != "accounts").GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.First());
            var b = new StringBuilder("مقارنة نسختين\n");
            Action<string, IEnumerable<string>> list = (title, lines) =>
            {
                var all = lines.ToList();
                b.AppendLine().AppendLine(title + " (" + all.Count + ")");
                foreach (var l in all) b.AppendLine("   " + l);
            };
            list("انضاف بالتانية", n.Keys.Except(a.Keys).Select(k => n[k].Name));
            list("مو موجود بالتانية", a.Keys.Except(n.Keys).Select(k => a[k].Name));
            list("تغيّر", a.Keys.Intersect(n.Keys).Where(k => a[k].Get("print") != n[k].Get("print")).Select(k => n[k].Name));
            return b.ToString();
        }

        // Only well known extras that the Store can install again.
        public static readonly string[] Extras_ = {
            "Microsoft.BingNews", "Microsoft.BingWeather", "Microsoft.MicrosoftSolitaireCollection", "Microsoft.GetHelp", "Microsoft.Getstarted",
            "Microsoft.MixedReality.Portal", "Microsoft.People", "Microsoft.WindowsFeedbackHub", "Microsoft.WindowsMaps", "Microsoft.ZuneVideo",
            "Clipchamp.Clipchamp", "Microsoft.Todos", "Microsoft.PowerAutomateDesktop", "MicrosoftCorporationII.QuickAssist", "Microsoft.MicrosoftOfficeHub" };

        public static List<string> InstalledExtras()
        {
            string output;
            Util.Run("powershell", "-NoProfile -Command \"(Get-AppxPackage).Name\"", out output);
            var have = new HashSet<string>(output.Split('\n').Select(l => l.Trim()), StringComparer.OrdinalIgnoreCase);
            return Extras_.Where(have.Contains).ToList();
        }

        public static string RemoveExtras(IEnumerable<string> names)
        {
            var b = new StringBuilder();
            foreach (var name in names.Where(Extras_.Contains))
            {
                string output;
                var code = Util.Run("powershell", "-NoProfile -Command \"$ErrorActionPreference='Stop'; Get-AppxPackage -Name " + name + " | Remove-AppxPackage\"", out output);
                b.AppendLine((code == 0 ? "✓ " : "✗ ") + name);
            }
            return b.ToString();
        }

        public static string OldDrivers()
        {
            var b = new StringBuilder("تعريفات أقدم من 3 سنين (القديم مو دايماً مشكلة)\n\n");
            foreach (var o in Query(@"root\CIMV2", "SELECT DeviceName, DriverDate, DriverProviderName, InfName FROM Win32_PnPSignedDriver"))
            {
                var inf = Convert.ToString(o["InfName"]);
                var date = Convert.ToString(o["DriverDate"]);
                if (!inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase) || date.Length < 4) continue;
                if (int.Parse(date.Substring(0, 4)) <= DateTime.Now.Year - 3) b.AppendLine(date.Substring(0, 4) + "   " + o["DeviceName"] + " · " + o["DriverProviderName"]);
            }
            return b.AppendLine().AppendLine("فتحت صفحة التحديثات الاختيارية بويندوز.").ToString();
        }
    }
}
