using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace RestAura
{
    // Fonts, colors, window corners, and the pieces that every page is made of.
    public partial class App
    {
        static string T(string text) { return Lang.T(text); }

        static FlowDirection Flow { get { return Lang.English ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; } }

        // ---------- font ----------
        static FontFamily archivo;

        // The font travels inside the program, so a freshly formatted computer shows it too.
        // It has Latin letters only: Arabic comes from Segoe UI, as in Flix Desk.
        static FontFamily Archivo()
        {
            if (archivo != null) return archivo;
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RestAura-fonts");
            var assembly = Assembly.GetExecutingAssembly();
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
                    using (var source = assembly.GetManifestResourceStream(name))
                    {
                        var file = System.IO.Path.Combine(folder, name);
                        if (File.Exists(file) && new FileInfo(file).Length == source.Length) continue;
                        using (var target = File.Create(file)) source.CopyTo(target);
                    }
                archivo = new FontFamily(new Uri(folder + "\\"), "./#Archivo, Segoe UI");
            }
            catch (Exception) { archivo = new FontFamily("Segoe UI"); }
            return archivo;
        }

        // For the names RESTAURA and FLIX, used with the weight Black in italic.
        static FontFamily Heavy() { return Archivo(); }

        static FontFamily ChosenFont()
        {
            return string.IsNullOrEmpty(Options.FontName) ? Archivo() : new FontFamily(Options.FontName + ", Segoe UI");
        }

        static List<string> InstalledFonts()
        {
            return Fonts.SystemFontFamilies.Select(f => f.Source).Where(n => n.IndexOf("MDL2") < 0 && n.IndexOf("Fluent Icons") < 0 && n.IndexOf('#') < 0)
                .Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        void ApplyFont()
        {
            win.FontFamily = ChosenFont();
            win.FontSize = 15;
            TextOptions.SetTextFormattingMode(win, TextFormattingMode.Ideal);
            foreach (var name in new[] { "Word", "HeroWord", "FlixWord" }) Find<TextBlock>(name).FontFamily = Heavy();
        }

        static ImageSource Asset(string name)
        {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                var bytes = new MemoryStream();
                source.CopyTo(bytes);
                return Picture(bytes.ToArray());
            }
        }

        // ---------- color ----------
        // Main, light, high, low, pale, the words on it, and two for the sky: the same as in Flix Desk.
        public static readonly string[][] Accents = {
            new[] { "#FF7A00", "#FFA040", "#FF9F45", "#E8540C", "#FFD2A6", "#FFFFFF", "#7A2A55", "#3A1650" },
            new[] { "#2F7DF6", "#7DBCFF", "#66A9FF", "#1D4FD8", "#BCD9FF", "#FFFFFF", "#184A8A", "#1A2068" },
            new[] { "#F5B800", "#FFD45C", "#FFD451", "#D69200", "#FFEAB0", "#241800", "#7E461E", "#421E3A" },
            new[] { "#20B254", "#74E6A0", "#52D683", "#15803D", "#C4F5D5", "#FFFFFF", "#125C4E", "#102E4A" },
            new[] { "#8B5CF6", "#C4A8FF", "#AB88FF", "#6D28D9", "#DDCEFF", "#FFFFFF", "#70267C", "#301874" },
            new[] { "#EE3344", "#FF8088", "#FF6470", "#B8142A", "#FFC9CD", "#FFFFFF", "#861A34", "#46103A" } };
        static readonly string[] AccentNames = { "برتقالي", "أزرق", "أصفر", "أخضر", "بنفسجي", "أحمر" };
        const int Own = 6;   // a color of the person's own

        static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static Color Fade(Color c, double share) { return Color.FromArgb((byte)(255 * share), c.R, c.G, c.B); }

        static double Bright(Color c)
        {
            Func<byte, double> one = v => { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * one(c.R) + 0.7152 * one(c.G) + 0.0722 * one(c.B);
        }

        static Color Hsl(double h, double s, double l)
        {
            Func<double, byte> one = n => { var k = (n + h / 30) % 12; return (byte)Math.Round(255 * (l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); };
            return Color.FromRgb(one(0), one(8), one(4));
        }

        // Works out what goes with any color, so that words on it can be read and it is seen on the dark window.
        static Color[] Around(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, top = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b)), d = top - low, l = (top + low) / 2;
            var h = d == 0 ? 0 : top == r ? (g - b) / d % 6 : top == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h = (h * 60 + 360) % 360;
            var s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
            while (Bright(Hsl(h, s, l)) < 0.13 && l < 0.95) l += 0.01;
            while (Bright(Hsl(h, s, l)) > 0.55 && l > 0.05) l -= 0.01;
            var light = Math.Min(0.9, l + 0.15);
            while (Bright(Hsl(h, s, light)) > 0.72 && light > l) light -= 0.01;
            var warm = h < 70 || h > 320;
            Func<double, double, Color> sky = (by, at) => Hsl((h + (warm ? -by : by * 0.4) + 360) % 360, s * 0.6, at);
            return new[] { Hsl(h, s, l), Hsl(h, s, light), Hsl(h, s, Math.Min(light, l + 0.09)), Hsl(h, s, l * 0.74), Hsl(h, s, 0.88),
                Bright(Hsl(h, s, l)) > 0.36 ? Hsl(h, s * 0.8, 0.08) : Colors.White, sky(45, 0.3), sky(80, 0.2) };
        }

        static Color[] AccentColors(int which)
        {
            if (which == Own)
                try { return Around(Hex(Options.OwnAccent)); }
                catch (Exception) { which = 0; }
            return Accents[Math.Max(0, Math.Min(Accents.Length - 1, which))].Select(Hex).ToArray();
        }

        static Brush Down(Color from, Color to) { return new LinearGradientBrush(from, to, 90); }

        static Brush Light(Color c, double strength, double x, double y, double rx, double ry)
        {
            var b = new RadialGradientBrush { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = rx, RadiusY = ry };
            b.GradientStops.Add(new GradientStop(Fade(c, strength), 0));
            b.GradientStops.Add(new GradientStop(Fade(c, 0), 0.72));
            return b;
        }

        void ApplyAccent()
        {
            var a = AccentColors(Options.Accent);
            var r = win.Resources;
            Color main = a[0], light = a[1], high = a[2], low = a[3];
            r["Orange"] = Down(high, main);
            r["Accent"] = new SolidColorBrush(main);
            r["Accent2"] = new SolidColorBrush(Options.Light ? low : light);
            r["HeroAccent"] = new SolidColorBrush(light);
            r["OnAccent"] = new SolidColorBrush(a[5]);
            r["AccentSoft"] = new SolidColorBrush(Fade(main, 0.1));
            r["AccentEdge"] = new SolidColorBrush(Fade(main, 0.28));
            r["WordFill"] = Options.Light ? new SolidColorBrush(Hex("#14171D")) : Down(Colors.White, a[4]);
            r["MarkHead"] = new SolidColorBrush(high);
            r["MarkGlow"] = Light(main, 0.55, 0.5, 0.95, 0.55, 0.5);
            var fill = new LinearGradientBrush { StartPoint = new Point(0.2, 0), EndPoint = new Point(0.8, 1) };
            fill.GradientStops.Add(new GradientStop(high, 0));
            fill.GradientStops.Add(new GradientStop(main, 0.55));
            fill.GradientStops.Add(new GradientStop(low, 1));
            r["BadgeFill"] = fill;
            r["CardGlow"] = Light(main, 0.16, 0.15, -0.1, 0.8, 0.9);
            r["SideGlow"] = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Fade(main, 0.06), 0), new GradientStop(Fade(main, 0), 0.4) }, 90);
            r["PageGlow"] = Light(main, 0.13, 0.15, -0.1, 0.74, 0.6);
            r["Sky1"] = Light(a[7], 0.85, 0.54, 0.2, 0.52, 1.34);
            r["Sky2"] = Light(a[6], 0.75, 0.92, 0.4, 0.56, 1.43);
            r["Sky3"] = Light(main, 0.75, 0.74, 1.08, 0.45, 1.16);

            // The light that goes around the edge of the picture.
            var turn = new RotateTransform(0, 0.5, 0.5);
            var beam = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0), RelativeTransform = turn };
            beam.GradientStops.Add(new GradientStop(Fade(main, 0), 0.45));
            beam.GradientStops.Add(new GradientStop(main, 0.85));
            beam.GradientStops.Add(new GradientStop(light, 1));
            if (beamClock != null) { moving.Remove(beamClock); beamClock.Controller.Remove(); }   // another color, another light
            beamClock = Forever(turn, RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(9)));
            Find<Border>("Beam").BorderBrush = beam;
        }

        AnimationClock beamClock;

        Brush Accent { get { return (Brush)win.Resources["Accent"]; } }

        void ChooseAccent(int which)
        {
            Options.Accent = which;
            SaveOptions();
            ApplyAccent();
            foreach (var row in swatches) MarkSwatch(row);
        }

        readonly List<StackPanel> swatches = new List<StackPanel>();

        // The colors as small icons, with a line under the chosen one, the way a taskbar marks a program that runs.
        void Swatches(StackPanel row, double size)
        {
            row.FlowDirection = FlowDirection.LeftToRight;
            for (var i = 0; i <= Own; i++)
            {
                var n = i;
                Brush fill;
                if (i < Own) fill = new LinearGradientBrush(Hex(Accents[i][1]), Hex(Accents[i][3]), 60);
                else
                {
                    var all = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                    var colors = new[] { "#FF4D4D", "#FFC53D", "#52D683", "#38BDF8", "#8B5CF6", "#F472B6" };
                    for (var c = 0; c < colors.Length; c++) all.GradientStops.Add(new GradientStop(Hex(colors[c]), c / 5.0));
                    fill = all;
                }
                var face = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.26), Background = fill, HorizontalAlignment = HorizontalAlignment.Center };
                var line = new Border { Width = 14, Height = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                line.SetResourceReference(Border.BackgroundProperty, "SwatchLine");
                var both = new StackPanel { Width = size + 16 };
                both.Children.Add(face);
                both.Children.Add(line);
                var b = new Button { Content = both, Tag = line, ToolTip = T(i < Own ? AccentNames[i] : "لون من عندك"), Padding = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
                System.Windows.Automation.AutomationProperties.SetName(b, (string)b.ToolTip);
                b.Template = PlainButton();
                b.Click += (s, e) => { if (n == Own) PickColor(b); else ChooseAccent(n); };
                row.Children.Add(b);
            }
            swatches.Add(row);
            MarkSwatch(row);
        }

        static void MarkSwatch(StackPanel row)
        {
            for (var i = 0; i < row.Children.Count; i++)
                ((UIElement)((Button)row.Children[i]).Tag).Visibility = i == Math.Min(Own, Math.Max(0, Options.Accent)) ? Visibility.Visible : Visibility.Hidden;
        }

        // Only what is in it, with its opacity as the answer to the pointer.
        static ControlTemplate PlainButton()
        {
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate TargetType=\"Button\" xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
                "<Border x:Name=\"b\" Background=\"Transparent\" CornerRadius=\"8\" Padding=\"{TemplateBinding Padding}\"><ContentPresenter/></Border><ControlTemplate.Triggers>" +
                "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"b\" Property=\"Background\" Value=\"#20FFFFFF\"/></Trigger>" +
                "<Trigger Property=\"IsKeyboardFocused\" Value=\"True\"><Setter TargetName=\"b\" Property=\"Background\" Value=\"#30FFFFFF\"/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        }

        // ---------- the slices of the space chart ----------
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

        // ---------- pieces ----------
        Border Card(UIElement child, double radius = 16)
        {
            return new Border { Background = (Brush)win.Resources["CardFill"], BorderBrush = Brush("#22262F"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 0, 10, 10), Child = child };
        }

        // A rounded square with a drawing. Solid ones are lit in the color of the program.
        Border Badge(string icon, bool solid)
        {
            FrameworkElement face;
            DependencyProperty ink;
            if (Lines.Has(icon)) { face = Lines.Draw(icon, 22); ink = Shape.StrokeProperty; }
            else
            {
                face = new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                ink = TextBlock.ForegroundProperty;
            }
            var b = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 16, 0), Child = face, VerticalAlignment = VerticalAlignment.Center };
            face.SetResourceReference(ink, solid ? "OnAccent" : "Accent");
            b.SetResourceReference(Border.BackgroundProperty, solid ? "BadgeFill" : "AccentSoft");
            b.SetResourceReference(Border.BorderBrushProperty, solid ? "BadgeFill" : "AccentEdge");
            return b;
        }

        // The badge of something that is off.
        Border Dim(string icon)
        {
            var b = Badge(icon, false);
            b.Background = Brush("#1B1F2A");
            b.BorderBrush = Brush("#2B3242");
            var line = b.Child as Shape;
            if (line != null) line.Stroke = Brush("#7D869B");
            return b;
        }

        static ScrollViewer Page(UIElement content)
        {
            return new ScrollViewer { Content = content, Padding = new Thickness(28, 6, 28, 16), Visibility = Visibility.Collapsed, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        void PageHead(Panel page, string title, string lead)
        {
            page.Children.Add(new TextBlock { Text = T(title), FontSize = 24, FontWeight = FontWeights.Bold });
            page.Children.Add(new TextBlock { Text = T(lead), FontSize = 14, Foreground = Brush("#A6AEBD"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
        }

        TextBlock Heading(string text)
        {
            return new TextBlock { Text = T(text), FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(4, 8, 4, 8), Foreground = Brush("#7D869B") };
        }

        // One line of a page: a drawing, what it is, and what to do with it.
        Border Row(Panel page, string icon, string title, string note, FrameworkElement control)
        {
            var dock = new DockPanel();
            var badge = Badge(icon, false);
            DockPanel.SetDock(badge, Dock.Left);
            dock.Children.Add(badge);
            if (control != null)
            {
                control.VerticalAlignment = VerticalAlignment.Center;
                control.Margin = new Thickness(18, 0, 0, 0);
                DockPanel.SetDock(control, Dock.Right);
                dock.Children.Add(control);
                System.Windows.Automation.AutomationProperties.SetName(control, T(title));
            }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(new TextBlock { Text = T(title), FontWeight = FontWeights.Bold, FontSize = 15.5, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(note)) words.Children.Add(new TextBlock { Text = T(note), FontSize = 13.5, Foreground = Brush("#A6AEBD"), TextWrapping = TextWrapping.Wrap });
            dock.Children.Add(words);
            var card = Card(dock);
            card.Margin = new Thickness(0, 0, 0, 10);
            Lift(card);
            page.Children.Add(card);
            return card;
        }

        static Button Ghost(string title, Action click)
        {
            var b = new Button { Content = T(title) };
            b.Click += (s, e) => click();
            return b;
        }

        int segments;

        FrameworkElement Seg(string[] names, int chosen, Action<int> pick)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var group = "seg" + segments++;
            for (var i = 0; i < names.Length; i++)
            {
                var n = i;
                var one = new RadioButton { Content = T(names[i]), Style = (Style)win.Resources["Seg"], GroupName = group, IsChecked = i == chosen };
                one.Click += (s, e) => pick(n);
                row.Children.Add(one);
            }
            return new Border { Background = Brush("#0A0C10"), BorderBrush = Brush("#22262F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(3), Child = row };
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        // Windows 11 rounds the corners when asked; older versions ignore the call.
        void RoundCorners()
        {
            var it = win;
            it.SourceInitialized += (s, e) =>
            {
                try { var round = 2; DwmSetWindowAttribute(new WindowInteropHelper(it).Handle, 33, ref round, 4); }
                catch (Exception) { }
            };
            // After the window's own handler, which has to be asked second.
            it.SourceInitialized += (s, e) =>
            {
                if (it.ResizeMode != ResizeMode.CanResize) return;   // the setup keeps its size
                var window = new WindowInteropHelper(it).Handle;
                HwndSource.FromHwnd(window).AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) => HoldStill(it, h, message, w, l, ref handled));
                SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, 0x37);   // only its frame is asked for again
                if (!Lang.English) OwnPicture.Make(it, window, OnKey);
                Fit(it);
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Edges { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window, out Edges edges);
        [DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr window, out Edges edges);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int wide, int high, uint how);

        // While an edge is dragged, the page is a little slower than the edge, and Windows shows its last picture until then:
        // everything shakes. So, as in Flix Desk, the inside of the window is as large as the largest screen. It begins on the
        // side the menu is on (the right one in Arabic) and reaches out of sight on the other: its size stays the same,
        // and only the page in it is given the size that is seen.
        IntPtr HoldStill(Window it, IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == 0x83 && w != IntPtr.Zero && !IsIconic(window))   // WM_NCCALCSIZE
            {
                var inside = (Edges)Marshal.PtrToStructure(l, typeof(Edges));
                var screens = System.Windows.Forms.Screen.AllScreens;
                int wide = Math.Max(inside.Right - inside.Left, screens.Max(s => s.Bounds.Width) + 32), high = Math.Max(inside.Bottom - inside.Top, screens.Max(s => s.Bounds.Height) + 32);
                if (Lang.English) inside.Right = inside.Left + wide; else inside.Left = inside.Right - wide;
                inside.Bottom = inside.Top + high;
                Marshal.StructureToPtr(inside, l, false);
                handled = true;
            }
            else if (message == 0x84)   // WM_NCHITTEST: Windows' own answer counts from the inside, which begins elsewhere now
            {
                handled = true;
                return (IntPtr)Under(it, window, (short)((long)l & 0xFFFF), (short)(((long)l >> 16) & 0xFFFF));
            }
            else if (message == 0x47) Fit(it);   // WM_WINDOWPOSCHANGED
            else if (message == 0x07 && it.Tag is OwnPicture)   // WM_SETFOCUS: the keys go to the page
            {
                SetFocus(((OwnPicture)it.Tag).Source.Handle);
                handled = true;
            }
            return IntPtr.Zero;
        }

        // The place of the window on the screen, in the units of the page.
        static Rect Place(Window it)
        {
            Edges e;
            var source = PresentationSource.FromVisual(it) as HwndSource;
            if (source == null || !GetWindowRect(source.Handle, out e)) return new Rect(it.Left, it.Top, it.ActualWidth, it.ActualHeight);
            var by = source.CompositionTarget.TransformFromDevice;
            return new Rect(by.Transform(new Point(e.Left, e.Top)), by.Transform(new Point(e.Right, e.Bottom)));
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(uint more, string kind, string name, uint style, int x, int y, int wide, int high, IntPtr parent, IntPtr menu, IntPtr module, IntPtr extra);
        [DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr window, uint color, byte solid, uint how);
        [DllImport("user32.dll")]
        static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")]
        static extern IntPtr SetFocus(IntPtr window);

        // What is drawn in a window.
        static FrameworkElement Inside(Window it)
        {
            var own = it.Tag as OwnPicture;
            return own != null ? own.Page : it.Content as FrameworkElement;
        }

        // Windows keeps the last picture of a window on the left while its size changes, so a menu on the right would jump
        // until the next one. In Arabic the page therefore lives in a window inside this one, with a picture of its own
        // that never changes its size: it goes where the right edge goes.
        class OwnPicture
        {
            public FrameworkElement Page;
            public HwndSource Source;
            IntPtr middle;   // WPF doesn't let its own window have such a picture, so a plain one around it has it
            Edges size;

            public static void Make(Window it, IntPtr window, KeyEventHandler keys)
            {
                Edges inside;
                GetClientRect(window, out inside);
                var middle = CreateWindowEx(0x80000, "Static", "", 0x52000000, 0, 0, inside.Right, inside.Bottom, window, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (middle == IntPtr.Zero) return;   // then it shakes a little, and everything else works
                if (!SetLayeredWindowAttributes(middle, 0, 255, 2)) { DestroyWindow(middle); return; }
                var own = new OwnPicture { Page = (FrameworkElement)it.Content, middle = middle, size = inside };
                it.Content = null;
                // Everything the page had from the window.
                var around = new Grid { Resources = new ResourceDictionary() };
                around.Resources.MergedDictionaries.Add(it.Resources);
                NameScope.SetNameScope(around, NameScope.GetNameScope(it));
                foreach (var p in new[] { Tuple.Create(Panel.BackgroundProperty, Control.BackgroundProperty), Tuple.Create(TextElement.FontFamilyProperty, Control.FontFamilyProperty),
                    Tuple.Create(TextElement.FontSizeProperty, Control.FontSizeProperty), Tuple.Create(TextElement.ForegroundProperty, Control.ForegroundProperty),
                    Tuple.Create(TextOptions.TextFormattingModeProperty, TextOptions.TextFormattingModeProperty), Tuple.Create(FrameworkElement.UseLayoutRoundingProperty, FrameworkElement.UseLayoutRoundingProperty) })
                    around.SetBinding(p.Item1, new Binding { Source = it, Path = new PropertyPath(p.Item2) });
                around.Children.Add(own.Page);
                around.PreviewKeyDown += keys;
                own.Source = new HwndSource(new HwndSourceParameters("page", inside.Right, inside.Bottom) { ParentWindow = middle, WindowStyle = 0x50000000, PositionX = 0, PositionY = 0, TreatAsInputRoot = true });
                own.Source.RootVisual = around;
                own.Source.AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) =>
                {
                    // The edges and the bar belong to the window around it.
                    if (message != 0x84 || Under(it, window, (short)((long)l & 0xFFFF), (short)(((long)l >> 16) & 0xFFFF)) == 1) return IntPtr.Zero;
                    handled = true;
                    return (IntPtr)(-1);
                });
                it.Tag = own;
                it.Closed += (s, e) => own.Source.Dispose();
            }

            // The inside changes with the screens only.
            public void Follow(IntPtr window)
            {
                Edges now;
                GetClientRect(window, out now);
                if (now.Right == size.Right && now.Bottom == size.Bottom)
                {
                    // Neither of the two changes, so Windows goes on with the part of them that was seen before, and the rest
                    // stays black. Asked for their frames again, it looks at how much is seen now.
                    // They are put back at the corner too: after a stay on the taskbar Windows has moved them far out of sight.
                    SetWindowPos(middle, IntPtr.Zero, 0, 0, 0, 0, 0x35);
                    SetWindowPos(Source.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x35);
                    return;
                }
                size = now;
                SetWindowPos(middle, IntPtr.Zero, 0, 0, now.Right, now.Bottom, 0x14);
                SetWindowPos(Source.Handle, IntPtr.Zero, 0, 0, now.Right, now.Bottom, 0x14);
            }
        }

        static void Fit(Window it)
        {
            var page = Inside(it);
            var source = PresentationSource.FromVisual(it) as HwndSource;
            if (page == null || source == null || IsIconic(source.Handle)) return;
            var own = it.Tag as OwnPicture;
            if (own != null) own.Follow(source.Handle);
            var seen = Place(it);
            var zoom = page.LayoutTransform.Value.M11;
            // WPF only knows the size the window began with, so the page is put in its place here, with room to spare.
            Edges inside;
            GetClientRect(source.Handle, out inside);
            var before = Lang.English ? 0 : Math.Max(0, inside.Right * source.CompositionTarget.TransformFromDevice.M11 - seen.Width);
            page.HorizontalAlignment = HorizontalAlignment.Left;
            page.VerticalAlignment = VerticalAlignment.Top;
            page.Margin = new Thickness(before, 0, -20000, -20000);
            var back = it.Background as SolidColorBrush;
            if (back != null) source.CompositionTarget.BackgroundColor = back.Color;
            page.Width = seen.Width / zoom;
            page.Height = seen.Height / zoom;
        }

        // What the mouse is on: an edge to drag, the bar that moves the window, or the page.
        static int Under(Window it, IntPtr window, int x, int y)
        {
            Edges e;
            var page = Inside(it);
            var source = PresentationSource.FromVisual(it);
            if (page == null || source == null || !GetWindowRect(window, out e)) return 1;
            var one = source.CompositionTarget.TransformToDevice.M11;
            if (it.WindowState == WindowState.Normal)
            {
                var edge = 6 * one;
                int across = x < e.Left + edge ? 1 : x >= e.Right - edge ? 2 : 0, down = y < e.Top + edge ? 3 : y >= e.Bottom - edge ? 6 : 0;
                if (across + down > 0) return 9 + across + down;   // HTLEFT is 10, HTTOP 12, HTBOTTOM 15
            }
            if (y >= e.Top + 44 * one) return 1;
            var on = page.InputHitTest(page.PointFromScreen(new Point(x, y))) as DependencyObject;
            while (on != null && on != page)
            {
                var input = on as IInputElement;
                if (input != null && System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(input)) return 1;
                on = on is Visual ? VisualTreeHelper.GetParent(on) : LogicalTreeHelper.GetParent(on);
            }
            return 2;
        }

        List<RadioButton> NavButtons()
        {
            return Find<StackPanel>("Nav").Children.OfType<RadioButton>().ToList();
        }

        // ---------- light and dark ----------
        // The window is written in dark colors; the light theme swaps them.
        static readonly string[][] LightColors = {
            new[] { "#0B0D12", "#F3F4F7" }, new[] { "#12151D", "#FFFFFF" }, new[] { "#14171F", "#FCFCFD" }, new[] { "#1B1F2A", "#EDEFF4" }, new[] { "#252B38", "#E6E9EF" },
            new[] { "#2B3242", "#D8DDE6" }, new[] { "#22262F", "#DEE2EA" }, new[] { "#2A2E37", "#D5DAE3" }, new[] { "#3B414E", "#B4BCCA" }, new[] { "#5D6880", "#C2C9D6" },
            new[] { "#F4F6FA", "#14171D" }, new[] { "#A6AEBD", "#4B5464" }, new[] { "#7D869B", "#667085" }, new[] { "#0A0C10", "#DDE1E9" }, new[] { "#8A93A6", "#FEFEFE" },
            new[] { "#1C1F28", "#FFFFFF" }, new[] { "#15181F", "#FBFBFD" }, new[] { "#252831", "#FFFFFF" }, new[] { "#191D25", "#F2F4F7" }, new[] { "#2E323C", "#FFFFFF" }, new[] { "#1E222B", "#E8EBF0" },
            new[] { "#7FDCA4", "#157A43" } };

        static string Themed(string text)
        {
            if (!Engine.Options.Light) return text;
            foreach (var c in LightColors) text = text.Replace(c[0], c[1]);
            return text;
        }
    }
}
