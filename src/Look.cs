using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace RestAura
{
    // Fonts, section colours and window corners.
    public partial class App
    {
        public static readonly string[] FontNames = { "Dubai", "Segoe UI", "Tahoma" };

        static FontFamily dubai;

        // The font travels inside the program, so a freshly formatted computer shows it too.
        static FontFamily Dubai()
        {
            if (dubai != null) return dubai;
            var folder = Path.Combine(Path.GetTempPath(), "RestAura-fonts");
            var assembly = Assembly.GetExecutingAssembly();
            var found = false;
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var name in assembly.GetManifestResourceNames())
                {
                    if (!name.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;
                    found = true;
                    var file = Path.Combine(folder, name);
                    using (var source = assembly.GetManifestResourceStream(name))
                    {
                        if (File.Exists(file) && new FileInfo(file).Length == source.Length) continue;
                        using (var target = File.Create(file)) source.CopyTo(target);
                    }
                }
            }
            catch (Exception) { }
            dubai = found ? new FontFamily(new Uri(folder + "\\"), "./#Dubai, Segoe UI") : new FontFamily("Dubai, Segoe UI");
            return dubai;
        }

        static FontFamily ChosenFont()
        {
            var i = Math.Max(0, Math.Min(FontNames.Length - 1, Options.Font));
            return i == 0 ? Dubai() : new FontFamily(FontNames[i]);
        }

        void ApplyFont()
        {
            win.FontFamily = ChosenFont();
            win.FontSize = Options.Font == 0 ? 15.5 : 14;
            TextOptions.SetTextFormattingMode(win, TextFormattingMode.Ideal);
        }

        static readonly string[][] SectionColors = {
            new[] { "programs", "#4DA3FF", "#2563EB" }, new[] { "games", "#B57BFF", "#7C3AED" }, new[] { "drivers", "#3DDC84", "#0E9F6E" },
            new[] { "windows", "#38D5E8", "#0891B2" }, new[] { "appsettings", "#FF9F45", "#EA580C" }, new[] { "saves", "#FF5C8A", "#E11D62" },
            new[] { "files", "#FFC83D", "#D97706" }, new[] { "wifi", "#5EE6C5", "#0D9488" }, new[] { "browser", "#7C9CFF", "#4F46E5" },
            new[] { "more", "#C7CEDB", "#6B7488" }, new[] { "accounts", "#FF8A73", "#DC4C3E" } };

        static Brush SectionBrush(string key)
        {
            foreach (var c in SectionColors)
                if (c[0] == key) return new LinearGradientBrush(Hex(c[1]), Hex(c[2]), 45);
            return Brushes.Gray;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        // Windows 11 rounds the corners when asked; older versions ignore the call.
        void RoundCorners()
        {
            win.SourceInitialized += (s, e) =>
            {
                try { var round = 2; DwmSetWindowAttribute(new WindowInteropHelper(win).Handle, 33, ref round, 4); }
                catch (Exception) { }
            };
        }

        // Small headings that group the long menu.
        void NavGroup(StackPanel nav, string title)
        {
            nav.Children.Add(new TextBlock { Text = title, FontSize = 12, Foreground = Brush("#6B7280"), Margin = new Thickness(14, 10, 14, 2) });
        }

        System.Collections.Generic.List<RadioButton> NavButtons()
        {
            return System.Linq.Enumerable.ToList(System.Linq.Enumerable.OfType<RadioButton>(System.Linq.Enumerable.Cast<object>(Find<StackPanel>("Nav").Children)));
        }
    }
}
