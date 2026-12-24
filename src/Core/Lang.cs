using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RestAura
{
    // The program is written in Arabic, and backups keep Arabic names inside, so a backup made in one
    // language opens in the other. Words change only when they are shown: en.json holds the English, and
    // ar.json the standard Arabic, because the words in the code (and in older backups) are colloquial.
    // Both have the same keys. {0} stands for anything, {0#} for a number.
    public static class Lang
    {
        class Pattern { public Regex Match; public string Fixed, To; public int[] Slots; }

        public static bool English;
        public static readonly HashSet<string> Missing = new HashSet<string>();   // seen without a translation, for --shot

        static readonly Regex Arabic = new Regex(@"[\u0621-\u064A]");
        static readonly Regex Slot = new Regex(@"\{(\d)(#?)\}");
        static readonly Dictionary<string, string> done = new Dictionary<string, string>();
        static Dictionary<string, string> exact;
        static List<Pattern> patterns;
        static string loaded;

        public static string Code { get { return English ? "en" : "ar"; } }
        public static string Direction { get { return English ? "LeftToRight" : "RightToLeft"; } }

        // What to use until the person chooses: Arabic on an Arabic Windows, and for whoever used it before there was a choice.
        public static void Choose(string code, bool usedBefore)
        {
            English = code == "en" || (code != "ar" && !usedBefore && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ar");
        }

        static void Load()
        {
            if (loaded == Code) return;
            done.Clear();
            using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(Code + ".json"), Encoding.UTF8))
                exact = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, string>>(s.ReadToEnd());
            patterns = new List<Pattern>();
            foreach (var pair in exact.Where(p => Slot.IsMatch(p.Key)))
            {
                var slots = Slot.Matches(pair.Key).Cast<Match>().ToList();
                var text = new StringBuilder("^");
                var at = 0;
                foreach (var m in slots)
                {
                    text.Append(Regex.Escape(pair.Key.Substring(at, m.Index - at))).Append(m.Groups[2].Length > 0 ? @"(\d+)" : "(.+?)");
                    at = m.Index + m.Length;
                }
                text.Append(Regex.Escape(pair.Key.Substring(at))).Append("$");
                patterns.Add(new Pattern { Match = new Regex(text.ToString()), To = pair.Value, Slots = slots.Select(m => int.Parse(m.Groups[1].Value)).ToArray(),
                    Fixed = Slot.Split(pair.Key).OrderByDescending(p => p.Length).First() });
            }
            // The most particular pattern goes first.
            patterns = patterns.OrderByDescending(p => p.Match.ToString().Length).ToList();
            loaded = Code;
        }

        public static string T(string text)
        {
            if (string.IsNullOrEmpty(text) || !Arabic.IsMatch(text)) return text;
            lock (done)
            {
                Load();
                string known;
                if (done.TryGetValue(text, out known)) return known;
                var result = Find(text);
                if (done.Count > 5000) done.Clear();
                done[text] = result;
                return result;
            }
        }

        static string Find(string text)
        {
            if (!Arabic.IsMatch(text)) return text;
            string to;
            if (exact.TryGetValue(text, out to)) return to;
            if (text.Contains("\n")) return string.Join("\n", text.Split('\n').Select(l => Find(l.TrimEnd('\r'))));

            // Marks and spaces around the words stay as they are.
            var core = text.Trim(' ', '\u26A0', '\u2713', '\u2717', '\u2610', '\u25CF', '\u2190');
            if (core.Length != text.Length)
            {
                var start = text.IndexOf(core, StringComparison.Ordinal);
                return text.Substring(0, start).Replace('\u2190', English ? '\u2192' : '\u2190') + Find(core) + text.Substring(start + core.Length);
            }
            foreach (var p in patterns)
            {
                if (text.IndexOf(p.Fixed, StringComparison.Ordinal) < 0) continue;
                var m = p.Match.Match(text);
                if (!m.Success) continue;
                to = p.To;
                for (var i = 0; i < p.Slots.Length; i++) to = to.Replace("{" + p.Slots[i] + "}", Find(m.Groups[i + 1].Value));
                return to;
            }
            foreach (var mark in new[] { " · ", "، ", ": " })
                if (text.Contains(mark))
                    return string.Join(mark == "، " && English ? ", " : mark, text.Split(new[] { mark }, StringSplitOptions.None).Select(Find));
            if (text.EndsWith(":")) return Find(text.TrimEnd(':')) + ":";
            Missing.Add(text);
            return text;
        }

        static readonly Regex Attribute = new Regex("=\"([^\"]*[\u0621-\u064A][^\"]*)\"");

        // The words inside UI.xaml.
        public static string Xaml(string text)
        {
            return Attribute.Replace(text, m => "=\"" + System.Security.SecurityElement.Escape(T(m.Groups[1].Value)) + "\"");
        }
    }
}
