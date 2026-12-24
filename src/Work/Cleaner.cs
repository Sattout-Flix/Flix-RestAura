using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace RestAura
{
    // Files that programs and Windows make again by themselves: caches, temporary files and old reports.
    // It looks first and says how much there is. Only what is chosen is deleted, and nothing outside these folders.
    public class Junk
    {
        public string Icon, Title, Note;
        public bool On;                 // chosen to begin with
        public int Days;                // younger files are left alone
        public string[] Busy = new string[0];   // left alone while one of these programs runs
        public List<string> Folders = new List<string>();
        public List<string> Files = new List<string>();
        public bool Bin;                // the Recycle Bin
        public long Size;
        public int Count;
        public string Running;          // the program that is in the way
    }

    public static class Cleaner
    {
        static string Windows { get { return Paths.TestRoot != null ? Path.Combine(Paths.TestRoot, "WINDOWS") : Environment.GetFolderPath(Environment.SpecialFolder.Windows); } }
        static string Temp { get { return Paths.TestRoot != null ? Path.Combine(Paths.TestRoot, "TEMP") : Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'); } }

        static readonly string[] CacheNames = { "Cache", "Code Cache", "GPUCache", "GrShaderCache", "ShaderCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache" };

        static List<Junk> All()
        {
            var map = Paths.Map();
            string local = map["LOCALAPPDATA"], roaming = map["APPDATA"], data = map["PROGRAMDATA"];
            var all = new List<Junk> {
                new Junk { Icon = "clock", Title = "الملفات المؤقتة", Note = "ملفات تركتها البرامج وعمرها أكتر من يوم", On = true, Days = 1, Folders = { Temp } },
                new Junk { Icon = "windows", Title = "ملفات ويندوز المؤقتة", Note = "نفس الشي بس لويندوز نفسه", On = true, Days = 1, Folders = { Path.Combine(Windows, "Temp") } },
                new Junk { Icon = "restart", Title = "ملفات تحديثات ويندوز", Note = "تحديثات نزلت وعمرها أكتر من أسبوع. إذا لزمت بتنزل من جديد", On = true, Days = 7, Folders = { Path.Combine(Windows, @"SoftwareDistribution\Download") } },
                new Junk { Icon = "warn", Title = "تقارير الأعطال", Note = "تقارير عن برامج وقفت فجأة", On = true, Folders = { Path.Combine(local, "CrashDumps"), Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue"),
                    Path.Combine(data, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(data, @"Microsoft\Windows\WER\ReportQueue"), Path.Combine(Windows, "Minidump") }, Files = { Path.Combine(Windows, "MEMORY.DMP") } } };

            foreach (var b in Browsers.All)
            {
                var root = Browsers.Root(b);
                var found = new Junk { Icon = "browser", Title = "كاش " + b.Name, Note = "صور وملفات مواقع. تسجيل الدخول والمفضلة وكلمات السر ما بيتغيروا", On = true, Busy = new[] { b.Process } };
                if (b.Firefox)
                {
                    foreach (var p in Sub(Path.Combine(local, @"Mozilla\Firefox\Profiles"))) found.Folders.Add(Path.Combine(p, "cache2"));
                }
                else
                {
                    foreach (var p in Browsers.Profiles(b).Concat(new[] { root })) found.Folders.AddRange(CacheNames.Select(c => Path.Combine(p, c)));
                    // Opera keeps its cache in the other half of AppData.
                    if (root.StartsWith(roaming + "\\", StringComparison.OrdinalIgnoreCase)) found.Folders.AddRange(new[] { "", "Default\\" }.SelectMany(d => CacheNames.Select(c => Path.Combine(local + root.Substring(roaming.Length), d + c))));
                }
                all.Add(found);
            }
            foreach (var app in new[] { new[] { "Discord", "discord", "Discord" }, new[] { "Slack", "Slack", "slack" }, new[] { "VS Code", "Code", "Code" }, new[] { "Microsoft Teams", @"Microsoft\Teams", "Teams" }, new[] { "Notion", "Notion", "Notion" } })
                all.Add(new Junk { Icon = "programs", Title = "كاش " + app[0], Note = "بينعمل من جديد لحاله", On = true, Busy = new[] { app[2] }, Folders = CacheNames.Select(c => Path.Combine(roaming, app[1], c)).ToList() });
            all.Add(new Junk { Icon = "programs", Title = "كاش Spotify", Note = "بينعمل من جديد لحاله. الأغاني المنزّلة ما بتنمسح", On = true, Busy = new[] { "Spotify" }, Folders = { Path.Combine(local, @"Spotify\Browser\Cache") } });
            all.Add(new Junk { Icon = "games", Title = "كاش كرت الشاشة", Note = "أول تشغيل للألعاب بعده بيكون أبطأ شوي", Folders = { Path.Combine(local, @"NVIDIA\DXCache"), Path.Combine(local, @"NVIDIA\GLCache"), Path.Combine(map["LOCALLOW"], @"NVIDIA\PerDriverVersion\DXCache"),
                Path.Combine(local, @"AMD\DxCache"), Path.Combine(local, @"AMD\DxcCache"), Path.Combine(local, "D3DSCache") } });
            all.Add(new Junk { Icon = "trash", Title = "سلة المحذوفات", Note = "اللي فيها بيروح نهائياً، حتى الأشياء اللي حذفتها من هون", Bin = true });
            return all;
        }

        static IEnumerable<string> Sub(string folder)
        {
            try { return Directory.GetDirectories(folder); }
            catch (Exception) { return new string[0]; }
        }

        static bool Link(FileSystemInfo f) { return (f.Attributes & FileAttributes.ReparsePoint) != 0; }

        // Every file below a folder. A link to somewhere else is never followed.
        static IEnumerable<FileInfo> Below(string folder)
        {
            var stack = new Stack<DirectoryInfo>();
            var first = new DirectoryInfo(folder);
            if (first.Exists && !Link(first)) stack.Push(first);
            while (stack.Count > 0 && !Util.Cancel)
            {
                var d = stack.Pop();
                FileSystemInfo[] inside;
                try { inside = d.GetFileSystemInfos(); }
                catch (Exception) { continue; }
                foreach (var f in inside)
                {
                    if (Link(f)) continue;
                    var sub = f as DirectoryInfo;
                    // Its own font and whatever it is working on right now stay.
                    if (sub == null) yield return (FileInfo)f;
                    else if (!sub.Name.StartsWith("RestAura", StringComparison.OrdinalIgnoreCase)) stack.Push(sub);
                }
            }
        }

        // The folders of this kind that are there and hold something.
        public static List<string> Places(Junk j)
        {
            return j.Folders.Concat(j.Files.Where(File.Exists).Select(Path.GetDirectoryName)).Distinct(StringComparer.OrdinalIgnoreCase).Where(d =>
            {
                try { return Directory.Exists(d) && Directory.EnumerateFileSystemEntries(d).Any(); }
                catch (UnauthorizedAccessException) { return true; }
                catch (Exception) { return false; }
            }).ToList();
        }

        static IEnumerable<FileInfo> Of(Junk j)
        {
            var before = DateTime.UtcNow.AddDays(-j.Days);
            foreach (var f in j.Folders.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Below).Concat(j.Files.Select(f => new FileInfo(f)).Where(f => f.Exists)))
            {
                bool old;
                try { old = j.Days == 0 || (f.LastWriteTimeUtc < before && f.CreationTimeUtc < before); }
                catch (Exception) { continue; }
                if (old) yield return f;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        struct BinInfo { public int Size; public long Bytes; public long Items; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string root, ref BinInfo info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHEmptyRecycleBin(IntPtr window, string root, int flags);

        static string Runs(Junk j)
        {
            if (Paths.TestRoot != null) return null;
            foreach (var name in j.Busy)
            {
                var open = Process.GetProcessesByName(name);
                foreach (var p in open) p.Dispose();
                if (open.Length > 0) return name;
            }
            return null;
        }

        // What there is to clean, without touching any of it.
        public static List<Junk> Look(Action<string> say)
        {
            var found = new List<Junk>();
            foreach (var j in All())
            {
                if (Util.Cancel) break;
                say(j.Title);
                if (j.Bin)
                {
                    if (Paths.TestRoot != null) continue;
                    var info = new BinInfo { Size = Marshal.SizeOf(typeof(BinInfo)) };
                    if (SHQueryRecycleBin(null, ref info) == 0) { j.Size = info.Bytes; j.Count = (int)Math.Min(int.MaxValue, info.Items); }
                }
                else foreach (var f in Of(j)) try { j.Size += f.Length; j.Count++; } catch (Exception) { }
                if (j.Count == 0) continue;
                j.Running = Runs(j);
                found.Add(j);
            }
            return found;
        }

        // Returns the bytes that were freed; "stayed" counts the files something still uses.
        public static long Clean(IEnumerable<Junk> chosen, Action<string> say, out int stayed, List<string> skipped)
        {
            long freed = 0;
            stayed = 0;
            foreach (var j in chosen)
            {
                if (Util.Cancel) break;
                say(j.Title);
                // It may have been opened since the look.
                if (Runs(j) != null) { skipped.Add(j.Title); continue; }
                if (j.Bin)
                {
                    if (SHEmptyRecycleBin(IntPtr.Zero, null, 7) == 0) freed += j.Size; else skipped.Add(j.Title);
                    continue;
                }
                foreach (var f in Of(j).ToList())
                {
                    if (Util.Cancel) break;
                    try
                    {
                        var size = f.Length;
                        if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal;
                        f.Delete();
                        freed += size;
                    }
                    catch (Exception) { stayed++; }
                }
                foreach (var folder in j.Folders) Empty(new DirectoryInfo(folder), j.Days, true);
            }
            Journal.Command("clean", Util.Human(freed), 0, "");
            return freed;
        }

        // Takes away the folders that are empty now, but never the first one.
        static void Empty(DirectoryInfo d, int days, bool first)
        {
            try
            {
                if (!d.Exists || Link(d) || (!first && d.Name.StartsWith("RestAura", StringComparison.OrdinalIgnoreCase))) return;
                foreach (var sub in d.GetDirectories()) Empty(sub, days, false);
                if (!first && d.CreationTimeUtc < DateTime.UtcNow.AddDays(-days)) d.Delete(false);
            }
            catch (Exception) { }
        }
    }
}
