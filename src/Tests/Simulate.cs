using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RestAura
{
    // RestAura.exe --simulate <empty folder>
    // Backs up and restores every item the scan finds. No tool is started: each command is only
    // written down, and every file involved is a made-up one inside that folder.
    public static class Simulate
    {
        static readonly List<string> Commands = new List<string>();
        static readonly HashSet<string> FailOnce = new HashSet<string>();
        static int installs;

        static string Quoted(string args, int fromEnd)
        {
            var all = Regex.Matches(args, "\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            return all[all.Count - 1 - fromEnd];
        }

        static string allowed;

        // Null lets the command run: only file copies that stay inside the test folder.
        static Tuple<int, string> Fake(string exe, string args)
        {
            if (exe == "robocopy")
            {
                var paths = Regex.Matches(args, "\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value).Take(2).ToList();
                var temp = Path.Combine(Path.GetTempPath(), "RestAura-");
                var inside = paths.Count == 2 && paths.All(p => p.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) || p.StartsWith(temp, StringComparison.OrdinalIgnoreCase));
                return inside ? null : Tuple.Create(16, "outside the test folder");
            }
            lock (Commands)
            {
                Commands.Add(exe + " " + args);
                if (exe == "pnputil" && args.StartsWith("/export-driver")) File.WriteAllText(Path.Combine(Quoted(args, 0), "fake.inf"), "fake");
                else if (exe == "reg" && args.StartsWith("export")) File.WriteAllText(Quoted(args, 0), "Windows Registry Editor Version 5.00\r\n", Encoding.Unicode);
                else if (exe == "netsh" && args.Contains("export profile")) File.WriteAllText(Path.Combine(Quoted(args, 0), "wifi.xml"), "<fake/>");
                else if (exe == "powercfg" && args.StartsWith("/export")) File.WriteAllText(Quoted(args, 0), "fake");
                else if (exe == "schtasks" && args.Contains("/xml") && args.StartsWith("/query")) return Tuple.Create(0, "<Task/>");
                else if (exe == "winget" && args.StartsWith("download"))
                {
                    var dir = Quoted(args, 0);
                    File.WriteAllText(Path.Combine(dir, "setup.exe"), "fake");
                    File.WriteAllText(Path.Combine(dir, "setup.yaml"), "InstallerType: nullsoft\r\n");
                }
                else if (exe == "winget" && args.StartsWith("install"))
                {
                    // Every seventh program fails the first time, to exercise the failure and retry paths.
                    var id = Quoted(args, 0);
                    if (++installs % 7 == 0 && FailOnce.Add(id)) return Tuple.Create(1, "simulated failure");
                }
            }
            return Tuple.Create(0, "");
        }

        static void Seed(IEnumerable<Item> items, List<string> made)
        {
            var fake = Path.Combine(Paths.TestRoot, "fake");
            Directory.CreateDirectory(fake);
            var n = 0;
            foreach (var i in items)
            {
                n++;
                if (i.Kind == "folder")
                {
                    var file = Path.Combine(Paths.Expand(i.Get("path")), "sim-" + n + ".txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllText(file, "sim " + n);
                    made.Add(file);
                }
                else if (i.Kind == "gitconfig" || i.Kind == "quickaccess")
                {
                    var file = Paths.Expand(i.Get("path"));
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllText(file, "[user]");
                }
                else if (i.Kind == "bookmarks")
                {
                    var file = Paths.Expand(i.Get("path"));
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllText(file, "{\"roots\":{}}");
                }
                else if (i.Kind == "browserset")
                {
                    var profile = Paths.Expand(i.Get("path"));
                    Directory.CreateDirectory(Path.Combine(profile, "bookmarkbackups"));
                    File.WriteAllText(Path.Combine(profile, "Preferences"), "{\"browser\":{\"theme\":{\"color\":1}}}");
                    File.WriteAllText(Path.Combine(profile, "prefs.js"), "user_pref(\"browser.startup.page\", 3);\n");
                    File.WriteAllText(Path.Combine(profile, "bookmarkbackups", "bookmarks-1.jsonlz4"), "fake");
                }
                else if (i.Kind == "wallpaper")
                {
                    i.Data["path"] = Path.Combine(fake, "wall.jpg");
                    File.WriteAllText(i.Get("path"), "fake");
                }
                else if (i.Kind == "fonts")
                {
                    var file = Path.Combine(fake, "font.ttf");
                    File.WriteAllText(file, "fake");
                    i.Data["files"] = "Fake Font*" + file;
                }
            }
        }

        public static int Run(string work)
        {
            work = Path.GetFullPath(work);
            allowed = work + "\\";
            Directory.CreateDirectory(work);
            var report = new StringBuilder();
            var found = Scanner.ScanAll(s => { });     // reading only
            var sandbox = Path.Combine(work, "sandbox");
            var bad = 0;
            Action<string, bool> check = (name, ok) => { if (!ok) bad++; report.AppendLine((ok ? "PASS " : "FAIL ") + name); };
            Action<int, int, string> quiet = (a, b, c) => { };
            Paths.TestRoot = sandbox;
            Util.Fake = Fake;

            foreach (var pass in new[] { 0, 1, 2 })
            {
                var hard = pass == 1;
                report.AppendLine(new[] { "== default options", "== locked, compressed, offline, restore point", "== parallel installs" }[pass]);
                Commands.Clear(); FailOnce.Clear(); installs = 0;
                Engine.Options = new Prefs { Offline = hard, Parallel = pass == 2, RestorePoint = hard };
                var vault = hard ? Vault.Create("simulation-only") : null;
                var files = new List<string>();
                foreach (var i in found) i.Selected = i.Section != "accounts";
                Seed(found, files);
                var parent = Path.Combine(work, "pass" + pass);
                Directory.CreateDirectory(parent);

                var made = Engine.Backup(found, new BackupOptions { Parent = parent, Installers = true, Compress = hard, Vault = vault }, quiet);
                report.AppendLine("backed up " + found.Count(i => i.Selected) + " items, problems: " + made.Problems.Count);
                foreach (var p in made.Problems.Take(20)) report.AppendLine("   " + p);
                check("backup complete", made.Problems.Count == 0);
                var verify = Engine.Verify(made.Dir, vault, quiet);
                foreach (var p in verify.Take(20)) report.AppendLine("   " + p);
                check("verification clean", verify.Count == 0);

                Directory.Delete(Tree.Long(sandbox), true);
                var loaded = Manifest.Load(made.Dir).Items;
                foreach (var i in loaded) i.Selected = i.Get("ok") == "1";
                Commands.Clear();
                Engine.Restore(made.Dir, loaded, vault, quiet);

                var done = loaded.Where(i => i.Selected && i.Section != "accounts").ToList();
                var failed = done.Where(i => !i.Status.StartsWith("✓")).ToList();
                report.AppendLine("restored " + (done.Count - failed.Count) + " of " + done.Count);
                foreach (var g in failed.GroupBy(i => i.Kind + " | " + i.Status))
                    report.AppendLine("   " + g.Count() + " x " + g.Key + "  e.g. " + g.First().Name);
                check("every item has a result", done.All(i => i.Status.Length > 0));
                // Manual programs have nothing to install from, so they are the one expected kind.
                check("no unexpected failure", failed.All(i => i.Kind == "manual" || i.Kind == "winget"));
                var lost = files.Where(f => !File.Exists(f)).ToList();
                foreach (var f in lost.Take(5)) report.AppendLine("   lost " + f);
                check("all " + files.Count + " files back", lost.Count == 0);
                check("resume state cleared", !File.Exists(Path.Combine(made.Dir, "restore-state.json")));
                check("restore report written", File.Exists(Path.Combine(made.Dir, "restore-report.html")));

                var again = done.Where(i => i.Kind == "winget" && i.Status.StartsWith("✗")).ToList();
                if (again.Count > 0)
                {
                    foreach (var i in loaded) i.Selected = again.Contains(i);
                    Engine.Restore(made.Dir, loaded, vault, quiet);
                    check("retry fixes " + again.Count + " programs", again.All(i => i.Status.StartsWith("✓")));
                }
                report.AppendLine("commands that would have run:");
                foreach (var g in Commands.GroupBy(c => string.Join(" ", c.Split(' ').Take(2))).OrderByDescending(g => g.Count()))
                    report.AppendLine("   " + g.Count() + " x " + g.Key);
            }
            report.AppendLine("failures: " + bad);
            File.WriteAllText(Path.Combine(work, "report.txt"), report.ToString(), Encoding.UTF8);
            return bad == 0 ? 0 : 1;
        }
    }
}
