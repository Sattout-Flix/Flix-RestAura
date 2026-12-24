using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace RestAura
{
    // Puts RestAura on the computer, replaces it with a new version, and takes it off again.
    // The setup is the program itself under another name, so there is only one file to build.
    public static class Installer
    {
        const string Program = "RestAura.exe";
        static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

        public static string Usual { get { return Path.Combine(Paths.TestRoot != null ? Path.Combine(Paths.TestRoot, "PROGRAMFILES") : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RestAura"); } }

        static string Shortcut(bool desktop)
        {
            var place = Paths.TestRoot != null ? Path.Combine(Paths.TestRoot, desktop ? "DESKTOP" : "STARTMENU")
                : Environment.GetFolderPath(desktop ? Environment.SpecialFolder.DesktopDirectory : Environment.SpecialFolder.Programs);
            return Path.Combine(place, "RestAura.lnk");
        }

        public static bool HasShortcut(bool desktop) { return File.Exists(Shortcut(desktop)); }

        static void Link(bool desktop, bool wanted, string exe)
        {
            var file = Shortcut(desktop);
            if (!wanted) { File.Delete(file); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(file);
            link.TargetPath = exe;
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            link.Save();
        }

        static void Register(string dir)
        {
            var exe = Path.Combine(dir, Program);
            using (var k = Updates.Hive.CreateSubKey(Updates.Line))
            {
                k.SetValue("DisplayName", "RestAura");
                k.SetValue("DisplayVersion", AssemblyName.GetAssemblyName(exe).Version.ToString(3));
                k.SetValue("Publisher", "FLIX");
                k.SetValue("DisplayIcon", exe);
                k.SetValue("InstallLocation", dir);
                k.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
                k.SetValue("URLInfoAbout", Updates.Project);
                k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length >> 10));
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
        }

        // A program that has just ended, or the antivirus looking at it, holds its file for a moment.
        static void Persist(Action act)
        {
            for (var i = 0; ; i++)
            {
                try { act(); return; }
                catch (Exception ex) { if (i >= 60 || !(ex is IOException || ex is UnauthorizedAccessException)) throw; }
                System.Threading.Thread.Sleep(250);
            }
        }

        // The file is written whole beside the old one before it takes its place.
        static void Put(string dir)
        {
            string exe = Path.Combine(dir, Program), fresh = exe + ".new", old = exe + ".old";
            File.Copy(Self, fresh, true);
            Persist(() => File.Delete(old));
            Persist(() => { if (File.Exists(exe)) File.Move(exe, old); });
            try { Persist(() => File.Move(fresh, exe)); }
            catch (Exception) { if (File.Exists(old)) File.Move(old, exe); throw; }
        }

        static bool Runs(string dir)
        {
            var mine = Process.GetCurrentProcess().Id;
            return Process.GetProcessesByName("RestAura").Any(p =>
            {
                try { return p.Id != mine && p.MainModule.FileName.Equals(Path.Combine(dir, Program), StringComparison.OrdinalIgnoreCase); }
                catch (Exception) { return false; }
            });
        }

        public static void Install(string dir, bool desktop, bool start)
        {
            dir = Path.GetFullPath(dir).TrimEnd('\\');
            if (Path.GetPathRoot(dir).Length >= dir.Length) throw new InvalidOperationException("اختار مجلد، مو القرص كله");
            if (Runs(dir)) throw new InvalidOperationException("RestAura لسا مفتوح. سكّره وجرّب مرة تانية");
            Directory.CreateDirectory(dir);
            Prefs.Keep();
            Put(dir);
            try { File.Delete(Path.Combine(dir, Program + ".old")); } catch (Exception) { }
            Register(dir);
            Link(true, desktop, Path.Combine(dir, Program));
            Link(false, start, Path.Combine(dir, Program));
        }

        static Process Launch(string dir, string args)
        {
            var test = Paths.TestRoot == null ? "" : "--sandbox \"" + Paths.TestRoot + "\" --hidden ";
            return Process.Start(new ProcessStartInfo(Path.Combine(dir, Program), test + args) { UseShellExecute = false, WorkingDirectory = dir });
        }

        public static void Open(string dir) { Launch(dir, ""); }

        // Goes back to the old version when the new one does not show its window. False means it went back.
        public static bool Update(string dir, int wait, int seconds)
        {
            dir = Path.GetFullPath(dir).TrimEnd('\\');
            string exe = Path.Combine(dir, Program), old = exe + ".old";
            // Only a folder that RestAura was installed in.
            if (!dir.Equals((Updates.InstalledIn() ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("هالنسخة مو مثبّتة على الجهاز");
            try { using (var p = Process.GetProcessById(wait)) if (!p.WaitForExit(60000)) throw new InvalidOperationException("RestAura لسا مفتوح. سكّره وجرّب مرة تانية"); }
            catch (ArgumentException) { }   // it has ended already
            var kept = Prefs.Keep();
            Put(dir);
            Process started = null;
            bool made;
            using (var runs = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.ManualReset, Updates.Signal, out made))
            {
                var good = false;
                try
                {
                    started = Launch(dir, "--updated");
                    for (var i = 0; i < seconds * 4 && !good && !started.HasExited; i++) good = runs.WaitOne(250);
                }
                catch (Exception) { }
                if (good)
                {
                    Register(dir);
                    Updates.Failed = null;
                    try { File.Delete(old); } catch (Exception) { }
                    return true;
                }
            }
            try { if (started != null && !started.HasExited) { started.Kill(); started.WaitForExit(10000); } } catch (Exception) { }
            Persist(() => File.Delete(exe));
            Persist(() => File.Move(old, exe));
            Prefs.PutBack(kept);    // the new one may have changed them before it ended
            Updates.Failed = Updates.Mine;    // this setup is that version
            Launch(dir, "");
            return false;
        }

        public static void Uninstall(string dir, bool settings)
        {
            if (Runs(dir)) throw new InvalidOperationException("RestAura لسا مفتوح. سكّره وجرّب مرة تانية");
            string output;
            foreach (var task in new[] { "RestAuraWeekly", "RestAuraResume" }) Util.Run("schtasks", "/delete /tn " + task + " /f", out output);
            foreach (var desktop in new[] { true, false }) try { File.Delete(Shortcut(desktop)); } catch (Exception) { }
            Updates.Hive.DeleteSubKeyTree(Updates.Line, false);
            if (settings)
            {
                var own = Path.Combine(Paths.TestRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RestAura");
                if (Directory.Exists(own)) Directory.Delete(own, true);
            }
        }

        // A program can't delete its own file while it runs: this waits for its end. Only its own files go, and the folder if nothing else is in it.
        public static void Vanish(string dir)
        {
            // One command for each: a single missing file would stop the others. Some tries, as the window may take a moment to end.
            var exe = Path.Combine(dir, Program);
            var update = Path.Combine(dir, "update");
            var gone = string.Join(" & ", new[] { exe, exe + ".old", exe + ".new", Path.Combine(update, Updates.SetupName), Path.Combine(update, Updates.SetupName + ".part") }.Select(f => "(if exist \"" + f + "\" del /f /q \"" + f + "\")"));
            Process.Start(new ProcessStartInfo("cmd.exe", "/c for /l %i in (1,1,15) do (if exist \"" + dir + "\" (ping 127.0.0.1 -n 2 >nul & " + gone + " & rmdir \"" + update + "\" & rmdir \"" + dir + "\"))")
                { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }
    }
}
