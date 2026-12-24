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

            // a folder with many files is stored as one, and comes back file by file
            var many = Path.Combine(work, "sandbox", "DOCUMENTS", "many");
            Directory.CreateDirectory(Path.Combine(many, "sub"));
            for (var n = 0; n < 500; n++) File.WriteAllText(Path.Combine(many, "sub", n + ".sav"), "save " + n);
            var saves = new Item("saves", "folder", "many", "") { Selected = true };
            saves.Data["path"] = Paths.Tokenize(many);
            var bundleParent = Path.Combine(work, "bundled");
            Directory.CreateDirectory(bundleParent);
            var bundled = Engine.Backup(new List<Item> { saves }, new BackupOptions { Parent = bundleParent }, quiet);
            check("many files stored as one", saves.Get("pack") == "1" && Directory.GetFiles(Path.Combine(bundled.Dir, "saves")).Length == 1);
            check("bundle verifies", bundled.Problems.Count == 0 && Engine.Verify(bundled.Dir, null, quiet).Count == 0);
            Engine.Backup(new List<Item> { saves }, new BackupOptions { UpdateDir = bundled.Dir }, quiet);
            check("bundle update skips unchanged", saves.Status.Contains("ما تغيّر"));
            File.WriteAllText(Path.Combine(many, "sub", "7.sav"), "changed save");
            Engine.Backup(new List<Item> { saves }, new BackupOptions { UpdateDir = bundled.Dir }, quiet);
            check("bundle update takes changes", !saves.Status.Contains("ما تغيّر"));
            Directory.Delete(many, true);
            var again = Manifest.Load(bundled.Dir).Items;
            foreach (var i in again) i.Selected = i.Section == "saves";
            Engine.Restore(bundled.Dir, again, null, quiet);
            check("bundle round trip", Directory.Exists(many) && Directory.GetFiles(Path.Combine(many, "sub")).Length == 500 &&
                  File.ReadAllText(Path.Combine(many, "sub", "7.sav")) == "changed save" && File.ReadAllText(Path.Combine(many, "sub", "499.sav")) == "save 499");

            File.WriteAllText(Path.Combine(work, "there.txt"), "x");
            check("vanished file is not a loss", !Engine.NotCopied(Path.Combine(work, "gone.tmp"), Path.Combine(work, "nowhere")) &&
                  Engine.NotCopied(Path.Combine(work, "there.txt"), Path.Combine(work, "nowhere")));
            check("pack ignores vanished file", Vault.Plain.Pack(Path.Combine(work, "gone.rae"), work, new List<string> { "there.txt", "gone.tmp" }) == 0 &&
                  Vault.Plain.List(Path.Combine(work, "gone.rae")).Count == 1);

            var reg = "\"a\"=\"C:\\\\Users\\\\Old\\\\x\"\n\"b\"=\"C:\\\\Users\\\\Older\\\\y\"";
            var moved = Engine.RewriteProfile(reg, @"C:\Users\Old", @"C:\Users\New");
            check("profile path rewritten", moved.Contains(@"C:\\Users\\New\\x") && moved.Contains(@"C:\\Users\\Older\\y"));
            var order = Engine.Prioritize(new List<Item> { new Item("programs", "winget", "Zed", ""), new Item("programs", "winget", "Steam", ""), new Item("programs", "winget", "Mine", ""), new Item("drivers", "driver", "D", "") });
            check("install order", string.Join(",", order.Select(i => i.Name)) == "D,Steam,Zed,Mine");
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

            // settings: a newer version's words stay, and a damaged file costs nothing
            var prefs = Path.Combine(Paths.TestRoot, @"RestAura\prefs.json");
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            File.WriteAllText(prefs, "{\"Light\":true,\"Excludes\":\"*.iso\",\"FromLater\":{\"a\":[1,2]}}");
            var mine = Prefs.Load();
            mine.Accent = 3;
            mine.Save();
            var text = File.ReadAllText(prefs);
            check("settings keep what they don't know", text.Contains("\"FromLater\":{\"a\":[1,2]}") && Prefs.Load().Light && Prefs.Load().Excludes == "*.iso" && Prefs.Load().Accent == 3 && Prefs.Load().Updates);
            var kept = Prefs.Keep();
            File.WriteAllText(prefs, "{\"Light\":tr");
            check("damaged settings come back", Prefs.Load().Light && Prefs.Load().Excludes == "*.iso" && File.Exists(Path.Combine(Path.GetDirectoryName(prefs), "prefs.damaged.json")));
            Prefs.PutBack(kept);
            check("settings put back as they were", File.ReadAllText(prefs) == text);
            check("newer versions", Updates.Newer("1.10.0", "1.9.9") && !Updates.Newer("1.1.0", "1.1.0") && !Updates.Newer("../x", "1.1.0"));
            string exe, rest;
            check("uninstall command read", Wipe.Split("\"C:\\a b\\un.exe\" /S", out exe, out rest) && exe == @"C:\a b\un.exe" && rest == "/S" && Wipe.Split("MsiExec.exe /I{12}", out exe, out rest) && rest == "/X{12}");
            var home = Paths.Map()["LOCALAPPDATA"];
            check("main folders are guarded", new[] { @"C:\", @"C:\Windows\System32\x", @"C:\Program Files", @"C:\Users", home, "relative", "" }.All(Wipe.Guarded) && !Wipe.Guarded(Path.Combine(home, "Some Game")));
            foreach (var d in new[] { @"Zorbla", @"Acme\Zorbla", @"Acme\Other", @"ZorblaPlus" }) { Directory.CreateDirectory(Path.Combine(home, d)); File.WriteAllText(Path.Combine(home, d, "x"), "x"); }
            var left = Wipe.Leftovers("Acme Zorbla 2.1.0", "Acme Inc.", null, new List<string> { "Acme Other" }, new List<string>());
            check("leftovers are its own", left.Count == 2 && left.All(l => l.Path.EndsWith("Zorbla")) && Wipe.Clean(left).Count == 0 && Directory.Exists(Path.Combine(home, @"Acme\Other")) && !Directory.Exists(Path.Combine(home, "Zorbla")));
            var temp = Path.Combine(Paths.TestRoot, "TEMP");
            Directory.CreateDirectory(temp);
            foreach (var f in new[] { "old.tmp", "new.tmp" }) File.WriteAllText(Path.Combine(temp, f), "x");
            File.SetCreationTimeUtc(Path.Combine(temp, "old.tmp"), DateTime.UtcNow.AddDays(-5));
            File.SetLastWriteTimeUtc(Path.Combine(temp, "old.tmp"), DateTime.UtcNow.AddDays(-5));
            int stayed;
            Cleaner.Clean(Cleaner.Look(s => { }), s => { }, out stayed, new List<string>());
            check("only old temporary files go", !File.Exists(Path.Combine(temp, "old.tmp")) && File.Exists(Path.Combine(temp, "new.tmp")));
            File.WriteAllText(Path.Combine(work, "report.txt"), report.ToString(), Encoding.UTF8);
            return 0;
        }
    }
}
