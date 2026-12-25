using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RestAura
{
    public class Starter
    {
        public string Name, Command, File, From;
        // Where the entry itself is kept, so that it can be taken out: one of the three.
        public RegistryHive Hive;
        public string Key, Link, Task;
        public List<string> Worries = new List<string>();
    }

    // What starts with Windows, and what about it deserves a second look. It only reads; a worry is not a verdict.
    public static class Startup
    {
        public static List<Starter> Look()
        {
            var found = new List<Starter>();
            const string run = @"Software\Microsoft\Windows\CurrentVersion\";
            foreach (var key in new[] { run + "Run", run + "RunOnce", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run" })
                foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                        using (var k = root.OpenSubKey(key))
                        {
                            if (k == null) continue;
                            foreach (var name in k.GetValueNames())
                                {
                                var s = Add(found, name, Convert.ToString(k.GetValue(name)), "سجل ويندوز");
                                if (s != null) { s.Hive = hive; s.Key = key; }
                            }
                        }
                    }
                    catch (Exception) { }
            foreach (var folder in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup })
                try { Folder(found, Environment.GetFolderPath(folder)); }
                catch (Exception) { }
            try { Tasks(found); }
            catch (Exception) { }
            return found.GroupBy(s => (s.Name + "|" + s.Command).ToLowerInvariant()).Select(g => g.First())
                .OrderByDescending(s => s.Worries.Count).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static void Folder(List<Starter> found, string folder)
        {
            if (!Directory.Exists(folder)) return;
            dynamic shell = null;
            foreach (var file in Directory.GetFiles(folder))
            {
                if (Path.GetFileName(file).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                var command = "\"" + file + "\"";
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    try
                    {
                        if (shell == null) shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        dynamic link = shell.CreateShortcut(file);
                        string target = link.TargetPath, args = link.Arguments;
                        if (!string.IsNullOrEmpty(target)) command = "\"" + target + "\" " + args;
                    }
                    catch (Exception) { }
                var s = Add(found, Path.GetFileNameWithoutExtension(file), command, "مجلد بدء التشغيل");
                if (s != null) s.Link = file;
            }
        }

        // Tasks that run when Windows starts or someone signs in. Windows' own are left out.
        static void Tasks(List<Starter> found)
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            var folders = new Queue<object>();
            folders.Enqueue(service.GetFolder("\\"));
            while (folders.Count > 0)
            {
                dynamic folder = folders.Dequeue();
                foreach (dynamic sub in folder.GetFolders(0))
                {
                    string path = sub.Path;
                    if (!path.Equals(@"\Microsoft", StringComparison.OrdinalIgnoreCase)) folders.Enqueue((object)sub);
                }
                foreach (dynamic task in folder.GetTasks(1))
                    try
                    {
                        if (!(bool)task.Enabled) continue;
                        var starts = false;
                        foreach (dynamic trigger in task.Definition.Triggers)
                        {
                            int type = trigger.Type;
                            if (type == 8 || type == 9) starts = true;   // at boot, at sign-in
                        }
                        if (!starts) continue;
                        foreach (dynamic action in task.Definition.Actions)
                        {
                            if ((int)action.Type != 0) continue;   // only the ones that run a program
                            string file = action.Path, args = action.Arguments, name = task.Name;
                            var s = Add(found, name, "\"" + (file ?? "").Trim('"') + "\" " + args, "مهمة مجدولة");
                            if (s != null) s.Task = task.Path;
                        }
                    }
                    catch (Exception) { }
            }
        }

        static Starter Add(List<Starter> found, string name, string command, string from)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            var s = new Starter { Name = name, Command = command.Trim(), From = from };
            s.File = FileOf(s.Command);
            Judge(s);
            found.Add(s);
            return s;
        }

        // Where the removed entries are kept, to bring one back by hand.
        public static string Kept
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"RestAura\startup-removed"); }
        }

        // Takes an entry out of the start of Windows. The program itself stays. A registry entry and a shortcut
        // are saved first; a task is only switched off.
        public static bool Remove(Starter s)
        {
            if (Paths.TestRoot != null) return true;   // the sandbox changes nothing on the computer
            try
            {
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                if (s.Task != null)
                {
                    dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                    service.Connect();
                    dynamic task = service.GetFolder("\\").GetTask(s.Task);
                    task.Enabled = false;
                    return true;
                }
                Directory.CreateDirectory(Kept);
                if (s.Link != null)
                {
                    System.IO.File.Move(s.Link, Path.Combine(Kept, stamp + "-" + Path.GetFileName(s.Link)));
                    return true;
                }
                var full = (s.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + "\\" + s.Key;
                string output;
                if (Util.Run("reg", "export \"" + full + "\" \"" + Path.Combine(Kept, stamp + ".reg") + "\" /y /reg:64", out output) != 0) return false;
                using (var root = RegistryKey.OpenBaseKey(s.Hive, RegistryView.Registry64))
                using (var k = root.OpenSubKey(s.Key, true))
                    k.DeleteValue(s.Name);
                return true;
            }
            catch (Exception) { return false; }
        }

        // The program in a command line, with or without quotes around it.
        public static string FileOf(string command)
        {
            var text = Environment.ExpandEnvironmentVariables(command).Trim();
            string file;
            if (text.StartsWith("\"")) file = text.Substring(1).Split('"')[0];
            else
            {
                var m = Regex.Match(text, @"^(.+?\.(exe|com|bat|cmd|vbs|js|ps1|scr))(\s|,|$)", RegexOptions.IgnoreCase);
                file = m.Success ? m.Groups[1].Value : text.Split(' ')[0];
            }
            if (file.Length == 0 || file.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return file;
            if (!Path.IsPathRooted(file))
            {
                var name = Path.HasExtension(file) ? file : file + ".exe";
                var at = new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) }
                    .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                    .Where(d => d.Length > 0 && d.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                    .Select(d => Path.Combine(d, name)).FirstOrDefault(System.IO.File.Exists);
                if (at != null) return at;
            }
            return file;
        }

        static void Judge(Starter s)
        {
            var command = Environment.ExpandEnvironmentVariables(s.Command);
            var host = Regex.IsMatch(Path.GetFileName(s.File ?? ""), @"^(powershell|pwsh|cmd|wscript|cscript|mshta|rundll32|regsvr32)(\.exe)?$", RegexOptions.IgnoreCase);
            if (host && Regex.IsMatch(command, @"\s-e(nc|ncodedcommand)?\s|frombase64|https?://|\\appdata\\|\\temp\\|\\users\\public\\", RegexOptions.IgnoreCase))
                s.Worries.Add("بيشغّل أمر من النت أو من مجلد غير معتاد");
            if (!Path.IsPathRooted(s.File ?? "")) return;
            if (!System.IO.File.Exists(s.File)) { s.Worries.Add("الملف مو موجود"); return; }
            if (Regex.IsMatch(s.File, @"\\(temp|downloads|users\\public)\\", RegexOptions.IgnoreCase))
                s.Worries.Add("بيشتغل من مجلد مؤقت أو من التنزيلات");
            // Only where any program may write: Windows' own files are signed another way.
            if (Regex.IsMatch(s.File, @"\\(appdata|programdata|temp|downloads|users\\public)\\", RegexOptions.IgnoreCase) && !Signed(s.File))
                s.Worries.Add("بدون توقيع رقمي");
        }

        static bool Signed(string file)
        {
            try { X509Certificate.CreateFromSignedFile(file); return true; }
            catch (Exception) { return false; }
        }
    }
}
