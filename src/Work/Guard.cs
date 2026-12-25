using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;

namespace RestAura
{
    public class Threat
    {
        public string Name, Where;
        public bool Active;
    }

    // Looking for harmful files is Windows' own Defender's work: RestAura asks it and shows what it says.
    public static class Guard
    {
        const string Space = @"root\Microsoft\Windows\Defender";

        public class State
        {
            public bool On, RealTime, Locked;   // Locked: Windows lets no program change the protection
            public DateTime? Updated;
        }

        static IEnumerable<ManagementObject> Query(string query)
        {
            using (var s = new ManagementObjectSearcher(Space, query))
            using (var found = s.Get())
                foreach (ManagementObject o in found) yield return o;
        }

        // Off when Defender is switched off, has made way for another antivirus, or isn't there at all.
        public static State Look()
        {
            var state = new State();
            try
            {
                foreach (var o in Query("SELECT * FROM MSFT_MpComputerStatus"))
                {
                    state.On = Convert.ToBoolean(o["AMServiceEnabled"]) && Convert.ToBoolean(o["AntivirusEnabled"]);
                    state.RealTime = Convert.ToBoolean(o["RealTimeProtectionEnabled"]);
                    state.Locked = Convert.ToBoolean(o["IsTamperProtected"]);
                    var at = Convert.ToString(o["AntivirusSignatureLastUpdated"]);
                    if (!string.IsNullOrEmpty(at)) state.Updated = ManagementDateTimeConverter.ToDateTime(at);
                }
            }
            catch (Exception) { }
            return state;
        }

        // Defender keeps its newest tool in a folder named after its version.
        static string Tool()
        {
            var platform = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows Defender\Platform");
            try
            {
                var newest = Directory.GetDirectories(platform).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                    .Select(d => Path.Combine(d, "MpCmdRun.exe")).FirstOrDefault(File.Exists);
                if (newest != null) return newest;
            }
            catch (Exception) { }
            var files = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return Path.Combine(files, @"Windows Defender\MpCmdRun.exe");
        }

        public enum Kind { Quick = 1, Full = 2, Folder = 3 }

        public static string ScanArgs(Kind kind, string folder)
        {
            var args = "-Scan -ScanType " + (int)kind;
            // A backslash before the closing quote would take the quote away: "D:\" has to be written "D:\\".
            if (kind == Kind.Folder) args += " -File \"" + folder + (folder.EndsWith("\\") ? "\\" : "") + "\"";
            return args;
        }

        // 0: nothing left to do. 2: something was found that needs a look, or the scan did not run.
        public static int Scan(Kind kind, string folder, out string output)
        {
            var code = Util.Run(Tool(), ScanArgs(kind, folder), out output);
            if (Util.Cancel)
            {
                // Stopping the tool does not stop the scan it asked for.
                string ignored;
                Util.Run(Tool(), "-Scan -Cancel", out ignored);
            }
            return code;
        }

        public static bool Update()
        {
            string output;
            return Util.Run(Tool(), "-SignatureUpdate", out output) == 0;
        }

        // What Defender remembers having found, the ones still on the computer first. Null when it can't be read.
        public static List<Threat> Threats()
        {
            try
            {
                // Where each one was is kept with the times it was seen, not with the threat itself.
                var seen = Query("SELECT ThreatID, Resources FROM MSFT_MpThreatDetection")
                    .ToLookup(o => Convert.ToString(o["ThreatID"]), o => (o["Resources"] as string[]) ?? new string[0]);
                return Query("SELECT * FROM MSFT_MpThreat").Select(o => new Threat
                {
                    Name = Convert.ToString(o["ThreatName"]),
                    Active = Convert.ToBoolean(o["IsActive"]),
                    Where = string.Join("\n", seen[Convert.ToString(o["ThreatID"])].SelectMany(r => r)
                        .Select(r => System.Text.RegularExpressions.Regex.Replace(r, "^[a-z]+:_", "")).Distinct().Take(3))
                }).OrderByDescending(t => t.Active).ToList();
            }
            catch (Exception) { return null; }
        }

        // Says whether it really changed: Windows may refuse without saying so.
        public static bool SetRealTime(bool on)
        {
            string output;
            Util.Run("powershell", "-NoProfile -Command \"$ErrorActionPreference='Stop'; Set-MpPreference -DisableRealtimeMonitoring $" + (on ? "false" : "true") + "\"", out output);
            System.Threading.Thread.Sleep(2000);
            return Look().RealTime == on;
        }

        // Defender takes away everything that is still active.
        public static bool Remove()
        {
            string output;
            return Util.Run("powershell", "-NoProfile -Command \"$ErrorActionPreference='Stop'; Remove-MpThreat\"", out output) == 0;
        }
    }
}
