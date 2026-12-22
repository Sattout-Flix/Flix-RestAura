using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RestAura
{
    // RestAura.exe --selftest <empty folder>
    // Scans the machine, backs up a small sample, then restores it into a sandbox inside that folder.
    public static class SelfTest
    {
        public static int Run(string[] args)
        {
            var work = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(work);
            var report = new StringBuilder();
            var items = Scanner.ScanAll(s => report.AppendLine(s));
            foreach (var g in items.GroupBy(i => i.Section))
            {
                report.AppendLine("== " + g.Key + ": " + g.Count() + " (" + string.Join(", ", g.GroupBy(i => i.Kind).Select(k => k.Key + " " + k.Count())) + ")");
                foreach (var i in g.Take(6)) report.AppendLine("   " + i.Name);
            }

            // A made-up folder under the real temp directory stands in for user data.
            var sample = Path.Combine(work, "sandbox", "DOCUMENTS", "sample");
            Paths.TestRoot = Path.Combine(work, "sandbox");
            Directory.CreateDirectory(Path.Combine(sample, "مجلد"));
            File.WriteAllText(Path.Combine(sample, "مجلد", "ملف.txt"), "hello", Encoding.UTF8);
            var folder = new Item("files", "folder", "sample", "") { Selected = true };
            folder.Data["path"] = Paths.Tokenize(sample);

            foreach (var i in items) i.Selected = false;
            var test = new List<Item> { folder };
            foreach (var pick in new[] { "driver", "reg", "wallpaper", "power", "steam", "manual", "winget" })
            {
                var i = items.FirstOrDefault(x => x.Kind == pick);
                if (i != null) { i.Selected = true; test.Add(i); }
            }
            var extra = Path.Combine(work, "custom folder");
            Directory.CreateDirectory(extra);
            File.WriteAllText(Path.Combine(extra, "a.txt"), "custom");
            test.Add(Prefs.CustomFolder(extra));
            var back = Path.Combine(sample, "مجلد", "ملف.txt");
            Action<string, bool> check = (name, ok) => report.AppendLine((ok ? "PASS " : "FAIL ") + name);
            Action<int, int, string> quiet = (a, b, c) => { };

            foreach (var password in new[] { null, "test-only-pass" })
            {
                report.AppendLine(password == null ? "== plain" : "== locked");
                var vault = password == null ? null : Vault.Create(password);
                var parent = Path.Combine(work, password == null ? "plain" : "locked");
                Directory.CreateDirectory(parent);
                Directory.CreateDirectory(Path.GetDirectoryName(back));
                File.WriteAllText(back, "hello", Encoding.UTF8);
                foreach (var i in test) i.Selected = true;
                var made = Engine.Backup(test, new BackupOptions { Parent = parent, Vault = vault }, quiet);
                foreach (var i in test) report.AppendLine("   " + i.Kind + " | " + i.Name + " | " + i.Status);
                check("report written", File.Exists(Path.Combine(made.Dir, Report.FileName)));
                check("verify clean", Engine.Verify(made.Dir, vault, quiet).All(p => p.StartsWith("خطة")));

                Engine.Backup(test, new BackupOptions { UpdateDir = made.Dir, Vault = vault }, quiet);
                check("update skips unchanged", test[0].Status.Contains("ما تغيّر"));
                File.WriteAllText(back, "hello again", Encoding.UTF8);
                Engine.Backup(test, new BackupOptions { UpdateDir = made.Dir, Vault = vault }, quiet);
                check("update takes changes", !test[0].Status.Contains("ما تغيّر"));

                if (vault != null)
                {
                    var locked = Manifest.Load(made.Dir).Lock;
                    check("wrong password refused", Vault.Open("nope", locked) == null);
                    check("right password accepted", Vault.Open(password, locked) != null);
                    check("no plain text on disk", !Directory.GetFiles(made.Dir, "*.txt", SearchOption.AllDirectories).Any(f => f.EndsWith("ملف.txt") || f.EndsWith("a.txt")));
                }

                Directory.Delete(sample, true);
                Directory.Delete(extra, true);
                var loaded = Manifest.Load(made.Dir).Items;
                // Only file restores are exercised: the other kinds would change this machine.
                foreach (var i in loaded) i.Selected = i.Kind == "folder" && i.Section == "files" || i.Kind == "wallpaper";
                Engine.Restore(made.Dir, loaded, vault, quiet);
                foreach (var i in loaded.Where(x => x.Selected)) report.AppendLine("   " + i.Kind + " | " + i.Status);
                check("restore round trip", File.Exists(back) && File.ReadAllText(back) == "hello again");
                check("custom folder back", File.Exists(Path.Combine(extra, "a.txt")));
                check("resume state cleared", !File.Exists(Path.Combine(made.Dir, "restore-state.json")));

                // Damage one stored file and make sure the check notices.
                var victim = Directory.GetFiles(Path.Combine(made.Dir, "files"), password == null ? "a.txt" : "*.rae", SearchOption.AllDirectories)[0];
                var bytes = File.ReadAllBytes(victim);
                bytes[bytes.Length / 2] ^= 1;
                File.WriteAllBytes(victim, bytes);
                check("damage detected", Engine.Verify(made.Dir, vault, quiet).Any(p => !p.StartsWith("خطة")));
            }

            // compression, excludes, unticked files, single file extraction
            var src = Path.Combine(work, "pack src");
            Directory.CreateDirectory(Path.Combine(src, "keep"));
            Directory.CreateDirectory(Path.Combine(src, "node_modules"));
            File.WriteAllText(Path.Combine(src, "keep", "a.txt"), new string('a', 100000));
            File.WriteAllText(Path.Combine(src, "keep", "b.txt"), "b");
            File.WriteAllText(Path.Combine(src, "big.iso"), "x");
            File.WriteAllText(Path.Combine(src, "node_modules", "m.js"), "x");
            Tree.Excludes = new List<string> { "*.iso", "node_modules" };
            check("excludes applied", Tree.Files(src, false).Count == 2);
            check("unticked skipped", Tree.Files(src, false, new[] { @"keep\b.txt" }).Count == 1);
            foreach (var pass in new[] { null, "test-only-pass" })
            {
                var v = pass == null ? Vault.Plain : Vault.Create(pass);
                var label = pass == null ? "plain" : "locked";
                var arc = Path.Combine(work, label + ".rae");
                v.Pack(arc, src, Tree.Files(src, false), true);
                check(label + " compressed smaller", new FileInfo(arc).Length < 5000);
                check(label + " list", v.List(arc).Count == 2);
                var one = Path.Combine(work, "one " + label);
                v.Extract(arc, one, false, new HashSet<string> { @"keep\b.txt" });
                check(label + " single file", File.Exists(Path.Combine(one, "keep", "b.txt")) && !File.Exists(Path.Combine(one, "keep", "a.txt")));
                var whole = new Item("files", "folder", "packed", "") { Selected = true };
                whole.Data["path"] = src; whole.Data["custom"] = "1";
                var parent = Path.Combine(work, "compressed " + label);
                Directory.CreateDirectory(parent);
                var made = Engine.Backup(new List<Item> { whole }, new BackupOptions { Parent = parent, Compress = true, Vault = pass == null ? null : v }, quiet);
                check(label + " compressed backup verifies", made.Problems.Count == 0 && Engine.Verify(made.Dir, v, quiet).Count == 0);
                check(label + " finished flag", !Manifest.Load(made.Dir).Incomplete);
                check(label + " compare same", Tools.Compare(made.Dir, made.Dir).Contains("(0)"));
            }
            Tree.Excludes = new List<string>();

            var reg = "\"a\"=\"C:\\\\Users\\\\Old\\\\x\"\n\"b\"=\"C:\\\\Users\\\\Older\\\\y\"";
            var moved = Engine.RewriteProfile(reg, @"C:\Users\Old", @"C:\Users\New");
            check("profile path rewritten", moved.Contains(@"C:\\Users\\New\\x") && moved.Contains(@"C:\\Users\\Older\\y"));
            var order = Engine.Prioritize(new List<Item> { new Item("programs", "winget", "Zed", ""), new Item("programs", "winget", "Steam", ""), new Item("programs", "winget", "Mine", ""), new Item("drivers", "driver", "D", "") }, "Mine");
            check("install order", string.Join(",", order.Select(i => i.Name)) == "D,Mine,Steam,Zed");
            check("package names checked", More.SafePackage("ms-python.python") && More.SafePackage("@angular/cli") && More.SafePackage("six==1.16.0") && !More.SafePackage("a & calc") && !More.SafePackage("-r"));
            var marks = Path.Combine(work, "Bookmarks");
            File.WriteAllText(marks, "{\"roots\":{\"bar\":{\"name\":\"Bar\",\"children\":[{\"name\":\"<x>\",\"url\":\"https://example.com/?a=1&b=2\"}]}}}");
            var page = More.BookmarksHtml(marks);
            check("bookmarks export", page.Contains("&lt;x&gt;") && page.Contains("a=1&amp;b=2"));
            check("checklist runs", Tools.Checklist().Length > 100);

            var vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Steam\"\n\t}\n}\n";
            var added = Steam.AddLibrary(vdf, @"D:\Games");
            check("steam library added", added != null && added.Contains("\t\"1\"") && added.Contains(@"D:\\Games") && added.TrimEnd().EndsWith("}"));
            check("steam library not added twice", Steam.AddLibrary(added, @"D:\Games") == null);
            File.WriteAllText(Path.Combine(work, "report.txt"), report.ToString(), Encoding.UTF8);
            return 0;
        }
    }
}
