using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RestAura
{
    // RestAura.exe --sandbox <folder>
    // The window as usual, for trying every button: commands that would change the computer only pretend,
    // and personal folders and settings live inside the given folder.
    public static class Sandbox
    {
        static readonly Regex Reads = new Regex(
            @"^(winget (export|list) |powercfg /(getactivescheme|list|export) |netsh wlan export |schtasks /query |reg export |pnputil /(export-driver|enum)|robocopy |cmd /c (code --list|pip (list|freeze)|npm (ls|list)))",
            RegexOptions.IgnoreCase);

        public static bool Downloads;   // let "winget download" really fetch installers
        public static string Target;    // stands in for whatever folder would have been picked

        // Asking for a backup gives the newest one there, anything else the folder itself.
        public static string Pick(string question)
        {
            // picks.txt scripts several choices in a row: one folder per line, "cancel" for the Cancel button.
            var script = Path.Combine(Paths.TestRoot, "picks.txt");
            if (File.Exists(script))
            {
                var lines = File.ReadAllLines(script);
                if (lines.Length > 0)
                {
                    File.WriteAllLines(script, lines.Skip(1).ToArray());
                    File.AppendAllText(Path.Combine(Paths.TestRoot, "picked.log"), question + " => " + lines[0] + Environment.NewLine);
                    return lines[0] == "cancel" ? null : Path.Combine(Paths.TestRoot, lines[0]);
                }
            }
            var backups = Directory.GetDirectories(Target, "RestAura-Backup-*");
            Array.Sort(backups);
            return question.Contains("RestAura-Backup") && backups.Length > 0 ? backups[backups.Length - 1] : Target;
        }

        public static void Start(string folder)
        {
            Paths.TestRoot = Path.GetFullPath(folder);
            Target = Path.Combine(Paths.TestRoot, "target");
            Directory.CreateDirectory(Target);
            Util.Fake = (exe, args) =>
            {
                if (Reads.IsMatch(exe + " " + args)) return null;
                if (Downloads && exe == "winget" && args.StartsWith("download ")) return null;
                File.AppendAllText(Path.Combine(Paths.TestRoot, "pretended.log"), exe + " " + args + Environment.NewLine);
                return Tuple.Create(0, "");
            };
        }
    }
}