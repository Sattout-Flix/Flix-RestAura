using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RestAura
{
    // What was left by programs and games that were removed long ago: folders, registry keys and shortcuts that belong
    // to nothing installed now. It is a guess by name, so it leans to silence, and nothing is ticked for the person
    // except shortcuts that lead nowhere.
    public static class Orphans
    {
        // Parts of Windows and of shared software, which no installed program answers for.
        static readonly string[] Shared = {
            "microsoft", "windows", "common", "package", "programs", "temp", "crashdumps", "d3dscache", "connecteddevices", "comms", "peerdist", "placeholder", "publishers", "virtualstore", "history",
            "application", "assembly", "internet", "modifiable", "reference", "msbuild", "dotnet", "nuget", "npm", "pip", "python", "node", "java", "oracle", "nvidia", "intel", "amd", "ati", "realtek", "uninstall", "installer",
            "classes", "policies", "clients", "wow6432", "registered", "appdata", "local", "roaming", "sysinternals", "openssh", "ssh", "gnupg", "regid", "softwaredistribution", "usoshared", "usoprivate", "ssl", "docker",
            "netframework", "odbc", "khronos", "vulkan", "directx", "steam", "epic", "unity", "unreal", "squirrel", "electron", "elevated", "fontcache", "iconcache", "caches", "identity", "toast", "speech", "sync", "mozilla",
            "google", "adobe", "apple", "wsl", "git", "gradle", "android", "vscode", "yarn", "pnpm", "rust", "cargo", "corsair", "logitech", "razer", "kaspersky", "eset", "avast", "norton", "mcafee", "malwarebytes",
            "bitwarden", "keepass", "1password", "wallet", "ledger", "fontconfig", "dart", "kotlin", "digitalentitlements", "playwright", "backup", "restaura", "flix", "glassbar", "claude", "hp", "dell", "lenovo", "asus", "acer", "msi", "gigabyte", "samsung", "settings", "documents", "desktop", "startmenu", "templates" };

        static string Plain(string s) { return new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }

        // Every name that something on this computer still goes by.
        static HashSet<string> Known()
        {
            var known = new HashSet<string>(Shared);
            Action<string> add = s =>
            {
                var plain = Plain(Regex.Replace(s ?? "", @"\bv?\d+(\.\d+)+\b|\(.*?\)", ""));
                if (plain.Length > 2) known.Add(plain);
                foreach (var word in Regex.Split(s ?? "", @"[^\p{L}\p{N}]+").Select(Plain)) if (word.Length > 3) known.Add(word);
            };
            foreach (var p in Wipe.Installed())
            {
                add(p[0]);
                add(p[1]);
                foreach (var part in (p[2] ?? "").Split('\\').Skip(1)) add(part);
            }
            var programs = Paths.TestRoot != null ? new[] { Path.Combine(Paths.TestRoot, "PROGRAMFILES") } : new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Select(f => Environment.GetFolderPath(f)).ToArray();
            // A program folder with a program in it is in use, whether Windows lists it or not.
            foreach (var d in programs.Concat(new[] { Path.Combine(Paths.Map()["LOCALAPPDATA"], "Programs") }).SelectMany(Sub).Where(HasProgram)) add(Path.GetFileName(d));
            // Games of Steam and Epic, and apps from the Store.
            foreach (var library in More.Libraries()) foreach (var d in Sub(Path.Combine(library, @"steamapps\common"))) add(Path.GetFileName(d));
            foreach (var d in Sub(Path.Combine(Paths.Map()["LOCALAPPDATA"], "Packages"))) add(Path.GetFileName(d).Split('_')[0].Replace('.', ' '));
            foreach (var p in System.Diagnostics.Process.GetProcesses()) { try { add(p.ProcessName); } catch (Exception) { } p.Dispose(); }
            foreach (var link in Wipe.Links())
            {
                var target = Wipe.Target(link);
                if (target.Length == 0 || !File.Exists(target)) continue;
                add(Path.GetFileNameWithoutExtension(link));
                foreach (var part in Path.GetDirectoryName(target).Split('\\').Skip(1)) add(part);
            }
            return known;
        }

        static bool Owned(string name, HashSet<string> known)
        {
            var plain = Plain(name);
            if (plain.Length < 4 || known.Contains(plain)) return true;
            // Folders like {GUID} or 3f2a... say nothing about whose they are.
            if (Regex.IsMatch(name, @"^\{|^[0-9a-fA-F\-]{8,}$|^\.")) return true;
            return known.Any(k => k.Length > 3 && (plain.Contains(k) || k.Contains(plain)));
        }

        static IEnumerable<string> Sub(string folder)
        {
            try { return new DirectoryInfo(folder).GetDirectories().Where(d => (d.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0).Select(d => d.FullName).ToList(); }
            catch (Exception) { return new string[0]; }
        }

        static bool HasProgram(string folder)
        {
            try { return Directory.EnumerateFiles(folder, "*.exe").Any() || Sub(folder).Any(d => { try { return Directory.EnumerateFiles(d, "*.exe").Any() || Sub(d).Any(x => { try { return Directory.EnumerateFiles(x, "*.exe").Any(); } catch (Exception) { return true; } }); } catch (Exception) { return true; } }); }
            catch (Exception) { return true; }
        }

        // The last time anything in it was written; now, when that can't be read.
        static DateTime Touched(string folder)
        {
            var last = DateTime.MinValue;
            var stack = new Stack<string>(new[] { folder });
            var seen = 0;
            try
            {
                while (stack.Count > 0 && seen < 20000)
                {
                    var at = stack.Pop();
                    foreach (var f in new DirectoryInfo(at).GetFiles()) { seen++; if (f.LastWriteTime > last) last = f.LastWriteTime; }
                    foreach (var d in Sub(at)) stack.Push(d);
                }
            }
            catch (Exception) { return DateTime.Now; }
            return last == DateTime.MinValue ? Directory.GetLastWriteTime(folder) : last;
        }

        public static List<Leftover> Look(Action<string> say)
        {
            var found = new List<Leftover>();
            say("عم أشوف شو منصّب...");
            var known = Known();
            var map = Paths.Map();
            var places = new List<string> { map["LOCALAPPDATA"], map["APPDATA"], map["LOCALLOW"], map["PROGRAMDATA"], map["SAVEDGAMES"], Path.Combine(map["DOCUMENTS"], "My Games") };
            if (Paths.TestRoot == null) places.AddRange(new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) });
            foreach (var place in places)
                foreach (var d in Sub(place))
                {
                    if (Util.Cancel) return found;
                    if (Owned(Path.GetFileName(d), known) || Wipe.Guarded(d)) continue;
                    // Something that still changes belongs to someone, and so does a folder with a program in it.
                    if (Sub(d).Select(x => Plain(Path.GetFileName(x))).Any(x => x.Length > 5 && known.Contains(x) && !Shared.Contains(x))) continue;
                    var touched = Touched(d);
                    if (touched > DateTime.Now.AddDays(-14) || HasProgram(d)) continue;
                    say(Path.GetFileName(d));
                    found.Add(new Leftover { Kind = "folder", Path = d, Size = Util.DirSize(d), Tick = false, Used = touched.ToString("yyyy-MM-dd") });
                }

            say("عم أفحص الريجستري...");
            if (Paths.TestRoot == null)
                using (var software = Registry.CurrentUser.OpenSubKey("Software"))
                    foreach (var sub in software.GetSubKeyNames().Where(n => !Owned(n, known)))
                        found.Add(new Leftover { Kind = "key", Path = @"HKCU\Software\" + sub, Tick = false });
            foreach (var key in Wipe.Broken()) found.Add(new Leftover { Kind = "key", Path = key, Tick = false });

            foreach (var link in Wipe.Links())
            {
                var target = Wipe.Target(link);
                // A drive that is not plugged in is no reason to call it broken.
                if (Regex.IsMatch(target, @"^[A-Za-z]:\\") && Directory.Exists(Path.GetPathRoot(target)) && !File.Exists(target) && !Directory.Exists(target)) found.Add(new Leftover { Kind = "file", Path = link });
            }
            return found.OrderBy(l => l.Kind == "folder" ? 0 : l.Kind == "file" ? 1 : 2).ThenByDescending(l => l.Size).ToList();
        }
    }
}
