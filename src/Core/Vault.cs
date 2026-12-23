using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RestAura
{
    // File listing shared by copying, verifying and encrypting.
    public static class Tree
    {
        const int CloudBits = 0x1000 | 0x40000 | 0x80000 | 0x100000 | 0x400000;

        public static string Long(string p)
        {
            p = Path.GetFullPath(p);
            if (p.StartsWith(@"\\?\")) return p;
            return p.StartsWith(@"\\") ? @"\\?\UNC\" + p.Substring(2) : @"\\?\" + p;
        }

        // Names or patterns the user never wants copied, such as *.iso or node_modules.
        public static List<string> Excludes = new List<string>();

        public static bool Excluded(string name)
        {
            return Excludes.Any(p => Regex.IsMatch(name, "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase));
        }

        public static bool Skipped(string rel, IEnumerable<string> skip)
        {
            return skip != null && skip.Any(s => rel.Equals(s, StringComparison.OrdinalIgnoreCase) || rel.StartsWith(s + "\\", StringComparison.OrdinalIgnoreCase));
        }

        // Relative paths of every file under root. Junctions are skipped, cloud folders are not.
        public static List<string> Files(string root, bool skipCaches, ICollection<string> skip = null)
        {
            var result = new List<string>();
            var stack = new Stack<string>();
            stack.Push("");
            while (stack.Count > 0 && !Util.Cancel)
            {
                var rel = stack.Pop();
                try
                {
                    var dir = new DirectoryInfo(Long(Path.Combine(root, rel)));
                    foreach (var e in dir.EnumerateFileSystemInfos())
                    {
                        var child = rel.Length == 0 ? e.Name : rel + "\\" + e.Name;
                        var isDir = (e.Attributes & FileAttributes.Directory) != 0;
                        if (Excluded(e.Name) || Skipped(child, skip)) continue;
                        if (!isDir) result.Add(child);
                        else if ((e.Attributes & FileAttributes.ReparsePoint) != 0 && ((int)e.Attributes & CloudBits) == 0) continue;
                        else if (!skipCaches || !Paths.IsCache(e.Name)) stack.Push(child);
                    }
                }
                catch (Exception) { }
            }
            return result;
        }

        public static string Print(string root, bool skipCaches, ICollection<string> skip = null)
        {
            long count = 0, bytes = 0, newest = 0;
            foreach (var rel in Files(root, skipCaches, skip))
            {
                try
                {
                    var f = new FileInfo(Long(Path.Combine(root, rel)));
                    count++; bytes += f.Length; newest = Math.Max(newest, f.LastWriteTimeUtc.Ticks);
                }
                catch (Exception) { }
            }
            return count + "|" + bytes + "|" + newest;
        }

        static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var s = new FileStream(Long(file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return Convert.ToBase64String(sha.ComputeHash(s));
        }

        public static void WriteSums(string folder, string sumsFile)
        {
            var lines = Files(folder, false).Select(rel => Hash(Path.Combine(folder, rel)) + "|" + rel).ToArray();
            File.WriteAllLines(Long(sumsFile), lines, Encoding.UTF8);
        }

        // Number of files that are missing or changed since the sums were written.
        public static int CheckSums(string folder, string sumsFile)
        {
            var bad = 0;
            foreach (var line in File.ReadAllLines(Long(sumsFile), Encoding.UTF8))
            {
                var p = line.Split(new[] { '|' }, 2);
                try { if (Hash(Path.Combine(folder, p[1])) != p[0]) bad++; }
                catch (Exception) { bad++; }
            }
            return bad;
        }
    }

    // Password protected archive: AES-256-CBC, then HMAC-SHA256 over the whole file.
    public class Vault
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("RAE1");
        static readonly byte[] Packed = Encoding.ASCII.GetBytes("RAE2");
        readonly byte[] master;
        public string Lock { get; private set; }
        readonly bool open;     // no password: the archive is only compressed and checksummed

        public static readonly Vault Plain = new Vault();
        Vault() { open = true; master = Encoding.ASCII.GetBytes("RestAura integrity only"); }

        Vault(string password, byte[] salt)
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, 200000, HashAlgorithmName.SHA256))
                master = kdf.GetBytes(32);
            Lock = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(Derive("check", new byte[0]));
        }

        public static Vault Create(string password)
        {
            var salt = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            return new Vault(password, salt);
        }

        // Null when the password is wrong.
        public static Vault Open(string password, string locked)
        {
            var v = new Vault(password, Convert.FromBase64String(locked.Split(':')[0]));
            return v.Lock == locked ? v : null;
        }

        byte[] Derive(string label, byte[] iv)
        {
            using (var h = new HMACSHA256(master))
                return h.ComputeHash(Encoding.ASCII.GetBytes(label).Concat(iv).ToArray());
        }

        // Returns the number of files that could not be read.
        public int Pack(string outFile, string root, List<string> files, bool compress = false)
        {
            var skipped = 0;
            using (var fs = new FileStream(Tree.Long(outFile), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            using (var aes = Aes.Create())
            {
                aes.GenerateIV();
                using (var mac = new HMACSHA256(Derive("mac", aes.IV)))
                {
                    var hashed = new CryptoStream(fs, mac, CryptoStreamMode.Write);
                    hashed.Write(compress ? Packed : Magic, 0, 4);
                    hashed.Write(aes.IV, 0, 16);
                    aes.Key = Derive("enc", aes.IV);
                    var cipher = open ? null : new CryptoStream(hashed, aes.CreateEncryptor(), CryptoStreamMode.Write);
                    Stream sink = open ? (Stream)hashed : cipher;
                    var zip = compress ? new GZipStream(sink, CompressionLevel.Fastest, true) : null;
                    var w = new BinaryWriter(zip ?? sink, Encoding.UTF8);
                    var buffer = new byte[1 << 20];
                    foreach (var rel in files)
                    {
                        if (Util.Cancel) throw new OperationCanceledException("توقّف");
                        FileStream src;
                        try { src = new FileStream(Tree.Long(Path.Combine(root, rel)), FileMode.Open, FileAccess.Read, FileShare.ReadWrite); }
                        catch (Exception) { if (File.Exists(Tree.Long(Path.Combine(root, rel)))) skipped++; continue; }
                        using (src)
                        {
                            var left = src.Length;
                            w.Write(true);
                            w.Write(rel);
                            w.Write(left);
                            w.Write(File.GetLastWriteTimeUtc(Tree.Long(Path.Combine(root, rel))).Ticks);
                            while (left > 0)
                            {
                                var want = (int)Math.Min(left, buffer.Length);
                                int n;
                                try { n = src.Read(buffer, 0, want); }
                                catch (IOException) { n = 0; }
                                // It shrank or got locked halfway: fill the announced size, count it, keep the rest of the folder.
                                if (n == 0) { Array.Clear(buffer, 0, want); n = want; skipped++; while (left > 0) { w.Write(buffer, 0, n); left -= n; n = (int)Math.Min(left, buffer.Length); Array.Clear(buffer, 0, n); } break; }
                                w.Write(buffer, 0, n);
                                left -= n;
                            }
                        }
                    }
                    w.Write(false);
                    w.Flush();
                    if (zip != null) zip.Dispose();
                    if (cipher != null) cipher.FlushFinalBlock(); else hashed.FlushFinalBlock();
                    fs.Write(mac.Hash, 0, mac.Hash.Length);
                }
            }
            return skipped;
        }

        public bool Check(string file)
        {
            using (var fs = new FileStream(Tree.Long(file), FileMode.Open, FileAccess.Read))
            {
                if (fs.Length < 4 + 16 + 32) return false;
                var head = new byte[20];
                fs.Read(head, 0, 20);
                if (!head.Take(4).SequenceEqual(Magic) && !head.Take(4).SequenceEqual(Packed)) return false;
                fs.Position = 0;
                using (var mac = new HMACSHA256(Derive("mac", head.Skip(4).ToArray())))
                {
                    var left = fs.Length - 32;
                    var buffer = new byte[1 << 20];
                    while (left > 0)
                    {
                        var n = fs.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
                        if (n == 0) return false;
                        mac.TransformBlock(buffer, 0, n, null, 0);
                        left -= n;
                    }
                    mac.TransformFinalBlock(buffer, 0, 0);
                    var stored = new byte[32];
                    fs.Read(stored, 0, 32);
                    return stored.SequenceEqual(mac.Hash);
                }
            }
        }

        // Writes the files under dest. Returns the number that could not be written.
        public int Extract(string file, string dest, bool keepNewer, ICollection<string> only = null)
        {
            var failed = 0;
            var root = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
            var buffer = new byte[1 << 20];
            Read(file, (rel, length, time, r) =>
            {
                var target = Tree.Long(root + rel);
                FileStream output = null;
                try
                {
                    if ((only == null || only.Contains(rel)) && !(keepNewer && File.Exists(target) && File.GetLastWriteTimeUtc(target) > time))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        output = new FileStream(target, FileMode.Create);
                    }
                }
                catch (Exception) { failed++; }
                Copy(r, length, output, buffer);
                if (output != null) { output.Dispose(); File.SetLastWriteTimeUtc(target, time); }
            });
            return failed;
        }

        public List<string> List(string file)
        {
            var names = new List<string>();
            var buffer = new byte[1 << 20];
            Read(file, (rel, length, time, r) => { names.Add(rel); Copy(r, length, null, buffer); });
            return names;
        }

        static void Copy(BinaryReader r, long left, Stream output, byte[] buffer)
        {
            while (left > 0)
            {
                var n = r.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
                if (n == 0) throw new InvalidDataException("الملف المحفوظ ناقص");
                if (output != null) output.Write(buffer, 0, n);
                left -= n;
            }
        }

        void Read(string file, Action<string, long, DateTime, BinaryReader> entry)
        {
            if (!Check(file)) throw new InvalidDataException("الملف المحفوظ تالف أو متغيّر");
            using (var fs = new FileStream(Tree.Long(file), FileMode.Open, FileAccess.Read))
            using (var aes = Aes.Create())
            {
                var head = new byte[20];
                fs.Read(head, 0, 20);
                var iv = head.Skip(4).ToArray();
                aes.IV = iv;
                aes.Key = Derive("enc", iv);
                Stream body = new Window_(fs, fs.Length - 20 - 32);
                if (!open) body = new CryptoStream(body, aes.CreateDecryptor(), CryptoStreamMode.Read);
                if (head.Take(4).SequenceEqual(Packed)) body = new GZipStream(body, CompressionMode.Decompress);
                using (var r = new BinaryReader(body, Encoding.UTF8))
                    while (r.ReadBoolean())
                    {
                        var rel = r.ReadString();
                        var length = r.ReadInt64();
                        var time = new DateTime(r.ReadInt64(), DateTimeKind.Utc);
                        if (Path.IsPathRooted(rel) || rel.Split('\\', '/').Contains("..")) throw new InvalidDataException("مسار غير مقبول: " + rel);
                        entry(rel, length, time, r);
                    }
            }
        }
        // Read only view of the next "length" bytes of a stream.
        class Window_ : Stream
        {
            readonly Stream inner; long left;
            public Window_(Stream s, long length) { inner = s; left = length; }
            public override int Read(byte[] b, int o, int c)
            {
                var n = inner.Read(b, o, (int)Math.Min(c, left));
                left -= n;
                return n;
            }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin so) { throw new NotSupportedException(); }
            public override void SetLength(long v) { throw new NotSupportedException(); }
            public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
    }
}
