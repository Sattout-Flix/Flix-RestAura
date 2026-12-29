using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RestAura
{
    // latest.json of a release, as .github/release.ps1 writes it.
    public class Release
    {
        public string version { get; set; }
        public long size { get; set; }
        public string sha256 { get; set; }
    }

    // Where RestAura is installed, and new versions of it from its releases on GitHub. Nothing is downloaded before
    // the person says so, and only a file that is exactly the one its release names is started.
    public static class Updates
    {
        public const string Project = "https://github.com/Sattout-Flix/Flix-RestAura";
        public const string Website = "https://sattout-flix.github.io/Flix-RestAura/";
        public const string SetupName = "Flix-RestAura-Setup.exe";
        public static string From = Project + "/releases";     // another place in the sandbox, to try updates out
        const long Most = 100 << 20;    // no version of it is as large as this

        public static string Mine { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

        // ---------- the line in the list of installed programs ----------
        // A test has its own, in the part of the registry that needs no administrator.
        public static RegistryKey Hive { get { return Paths.TestRoot == null ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64) : Registry.CurrentUser; } }
        public static string Line { get { return Paths.TestRoot == null ? @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\RestAura" : @"Software\RestAura-test\Uninstall"; } }

        public static string InstalledIn()
        {
            using (var k = Hive.OpenSubKey(Line))
            {
                var dir = k == null ? null : k.GetValue("InstallLocation") as string;
                return string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "RestAura.exe")) ? null : dir;
            }
        }

        // A copy that was not installed can't be replaced.
        public static bool Installed
        {
            get { var dir = InstalledIn(); return dir != null && Path.Combine(dir, "RestAura.exe").Equals(Self, StringComparison.OrdinalIgnoreCase); }
        }

        // ---------- versions ----------
        public static bool Newer(string version, string than)
        {
            Version a, b;
            return Regex.IsMatch(version ?? "", @"^\d+\.\d+\.\d+$") && Version.TryParse(version, out a) && Version.TryParse(than, out b) && a > b;
        }

        public static Release Read(string text)
        {
            Release r = null;
            try { r = new JavaScriptSerializer().Deserialize<Release>(text); }
            catch (Exception) { }
            if (r == null || !Regex.IsMatch(r.version ?? "", @"^\d+\.\d+\.\d+$") || !Regex.IsMatch(r.sha256 ?? "", "^[0-9a-fA-F]{64}$") || r.size <= 0 || r.size > Most) throw new InvalidDataException("release");
            return r;
        }

        static HttpWebResponse Get(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var ask = (HttpWebRequest)WebRequest.Create(url);
            ask.UserAgent = "RestAura";
            ask.Timeout = ask.ReadWriteTimeout = 20000;
            return (HttpWebResponse)ask.GetResponse();
        }

        // Null when there is nothing newer. Throws without a connection, or before the first release.
        public static Release Check()
        {
            using (var answer = Get(From + "/latest/download/latest.json"))
            using (var r = new StreamReader(answer.GetResponseStream(), Encoding.UTF8))
            {
                var text = new char[1 << 16];
                var release = Read(new string(text, 0, r.ReadBlock(text, 0, text.Length)));
                return Newer(release.version, Mine) ? release : null;
            }
        }

        // Next to the program, where only administrators can write, so nobody swaps the file before it starts.
        public static string Folder { get { return Path.Combine(Path.GetDirectoryName(Self), "update"); } }

        // Writes the setup of a version there, or nothing at all.
        public static string Fetch(Release r, Action<int> say)
        {
            var folder = Folder;
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, SetupName), part = file + ".part";
            try
            {
                using (var answer = Get(From + "/download/v" + r.version + "/" + SetupName))
                using (var from = answer.GetResponseStream())
                using (var to = File.Create(part))
                using (var sha = SHA256.Create())
                {
                    var bytes = new byte[1 << 16];
                    long done = 0;
                    int n, last = -1;
                    while ((n = from.Read(bytes, 0, bytes.Length)) > 0)
                    {
                        done += n;
                        if (done > r.size) throw new InvalidDataException("size");
                        sha.TransformBlock(bytes, 0, n, null, 0);
                        to.Write(bytes, 0, n);
                        var percent = (int)(done * 100 / r.size);
                        if (percent != last) say(last = percent);
                    }
                    sha.TransformFinalBlock(bytes, 0, 0);
                    if (done != r.size || !string.Concat(sha.Hash.Select(b => b.ToString("x2"))).Equals(r.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("sha256");
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(part, file);
                return file;
            }
            catch (Exception) { try { File.Delete(part); } catch (Exception) { } throw; }
        }

        // Starts the setup, which waits for this program to end and then takes its place.
        public static void Start(string setup)
        {
            var test = Paths.TestRoot == null ? "" : " --box \"" + Paths.TestRoot + "\"";
            Process.Start(new ProcessStartInfo(setup, "--update \"" + Path.GetDirectoryName(Self).TrimEnd('\\') + "\" --wait " + Process.GetCurrentProcess().Id + test) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        // ---------- what is remembered ----------
        static string Memory { get { return Path.Combine(Paths.TestRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"RestAura\update.txt"); } }

        // The version that did not start here and was taken back.
        public static string Failed
        {
            get { try { var v = File.ReadAllText(Memory).Trim(); return Newer(v, Mine) ? v : null; } catch (Exception) { return null; } }
            set { try { Directory.CreateDirectory(Path.GetDirectoryName(Memory)); File.WriteAllText(Memory, value ?? ""); } catch (Exception) { } }
        }

        // Tells the setup that waits for it that this version runs.
        public const string Signal = @"Local\RestAuraRuns";
        public static void Running()
        {
            System.Threading.EventWaitHandle e;
            if (System.Threading.EventWaitHandle.TryOpenExisting(Signal, out e)) using (e) e.Set();
        }

        // The setup that brought this version may still be ending.
        public static void Tidy()
        {
            for (var i = 0; i < 20 && Directory.Exists(Folder); i++)
            {
                try { Directory.Delete(Folder, true); }
                catch (Exception) { System.Threading.Thread.Sleep(1500); }
            }
        }
    }
}
