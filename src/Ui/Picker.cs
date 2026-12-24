using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace RestAura
{
    // Choosing a color of one's own, the way Flix Desk does it: a small card beside the button, and the program
    // changes color while the pointer moves. A click anywhere else closes it.
    public partial class App
    {
        const double PickWide = 236, PickTall = 150;

        [StructLayout(LayoutKind.Sequential)]
        struct ScreenPoint { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out ScreenPoint p);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);

        // hue 0-360, the rest 0-1
        static Color FromHsv(double h, double s, double v)
        {
            Func<double, byte> part = n =>
            {
                var k = (n + h / 60) % 6;
                return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))));
            };
            return Color.FromRgb(part(5), part(3), part(1));
        }

        static double[] ToHsv(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
            var h = d == 0 ? 0 : max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
            return new[] { (h * 60 + 360) % 360, max == 0 ? 0 : d / max, max };
        }

        void PickColor(Button from)
        {
            var hsv = ToHsv(AccentColors(Options.Accent)[0]);
            var changed = false;
            var writing = false;

            // light and strength
            var hue = new SolidColorBrush();
            var field = new Grid { Width = PickWide, Height = PickTall, Cursor = Cursors.Cross, ClipToBounds = false };
            field.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = hue });
            field.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
            field.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
            var spot = Knob(18);
            field.Children.Add(Floating(spot));

            // the hue, with the chosen color before it
            var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (var i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(FromHsv(i * 60 % 360, 1, 1), i / 6.0));
            const double barWide = PickWide - 88;
            var bar = new Grid { Width = barWide, Height = 20, Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            bar.Children.Add(new Border { Height = 12, CornerRadius = new CornerRadius(6), Background = rainbow });
            var slide = Knob(18);
            bar.Children.Add(Floating(slide));
            var chosen = new SolidColorBrush();
            var sample = new Ellipse { Width = 28, Height = 28, Fill = chosen, Margin = new Thickness(10, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };

            var glass = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M14,4 a2.300,2.300 0 0 1 3.200,3.200 L14.800,9.600 L11.600,6.400 Z M10.300,5.200 L16,10.900 M12.300,7.300 L4.500,15.100 V17.500 H6.900 L14.700,9.700"), StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            var pipette = new Button { Content = glass, ToolTip = T("خود لون من الشاشة"), Style = (Style)win.Resources["Quiet"] };
            System.Windows.Automation.AutomationProperties.SetName(pipette, (string)pipette.ToolTip);
            glass.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = pipette });

            var middle = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 12) };
            middle.Children.Add(pipette); middle.Children.Add(sample); middle.Children.Add(bar);

            // the numbers
            var boxes = new TextBox[4];
            var numbers = new Grid();
            var names = new[] { "HEX", "R", "G", "B" };
            for (var i = 0; i < 4; i++)
            {
                numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? 1.75 : 1, GridUnitType.Star) });
                boxes[i] = new TextBox { MaxLength = i == 0 ? 7 : 3, FontSize = 12.5, Padding = new Thickness(2, 6, 2, 6), TextAlignment = TextAlignment.Center };
                System.Windows.Automation.AutomationProperties.SetName(boxes[i], names[i]);
                var both = new StackPanel { Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0) };
                both.Children.Add(boxes[i]);
                both.Children.Add(new TextBlock { Text = names[i], FontSize = 11, Foreground = Brush("#7D869B"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                Grid.SetColumn(both, i);
                numbers.Children.Add(both);
            }

            var all = new StackPanel { Width = PickWide };
            all.Children.Add(field); all.Children.Add(middle); all.Children.Add(numbers);
            var card = new Border
            {
                Child = all, Padding = new Thickness(14), Margin = new Thickness(20, 8, 20, 28), CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1),
                Background = Brush("#14171F"), BorderBrush = Brush("#2B3242"), FlowDirection = FlowDirection.LeftToRight,
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.45 }
            };
            card.Resources.MergedDictionaries.Add(win.Resources);
            TextBlock.SetForeground(card, Brush("#F4F6FA"));
            TextBlock.SetFontFamily(card, ChosenFont());
            var pop = new Popup { Child = card, PlacementTarget = from, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade };

            // The program follows a moment later, so dragging stays smooth.
            var paint = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            Action keep = () =>
            {
                paint.Stop();
                Options.OwnAccent = Text(FromHsv(hsv[0], hsv[1], hsv[2]));
                Options.Accent = Own;
                ApplyAccent();
                foreach (var row in swatches) MarkSwatch(row);
            };
            paint.Tick += (s, e) => keep();

            Action<TextBox> draw = typing =>
            {
                var now = FromHsv(hsv[0], hsv[1], hsv[2]);
                hue.Color = FromHsv(hsv[0], 1, 1);
                chosen.Color = now;
                ((SolidColorBrush)spot.Fill).Color = now;
                ((SolidColorBrush)slide.Fill).Color = hue.Color;
                Canvas.SetLeft(spot, hsv[1] * PickWide - 9); Canvas.SetTop(spot, (1 - hsv[2]) * PickTall - 9);
                Canvas.SetLeft(slide, hsv[0] / 360 * (barWide - 18)); Canvas.SetTop(slide, 1);
                writing = true;
                var words = new[] { Text(now), now.R.ToString(), now.G.ToString(), now.B.ToString() };
                for (var i = 0; i < 4; i++) if (boxes[i] != typing) boxes[i].Text = words[i];
                writing = false;
            };
            Action<TextBox> change = typing => { changed = true; draw(typing); if (!paint.IsEnabled) paint.Start(); };

            Drag(field, p => { hsv[1] = Part(p.X, PickWide); hsv[2] = 1 - Part(p.Y, PickTall); change(null); });
            // Just under 360, which would be the red of 0 again and throw the knob back to the start.
            Drag(bar, p => { hsv[0] = Math.Min(359.9, Part(p.X - 9, barWide - 18) * 360); change(null); });
            foreach (var one in boxes)
            {
                var box = one;
                box.TextChanged += (s, e) =>
                {
                    Color typed;
                    if (writing || !Typed(boxes, box, out typed)) return;
                    var next = ToHsv(typed);
                    // Gray has no hue of its own, so the knob stays where it was.
                    if (next[1] == 0) next[0] = hsv[0];
                    hsv = next;
                    change(box);
                };
                box.LostKeyboardFocus += (s, e) => draw(null);
                box.GotKeyboardFocus += (s, e) => box.Dispatcher.BeginInvoke((Action)box.SelectAll);
            }
            card.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter) { e.Handled = true; pop.IsOpen = false; } };
            pop.Closed += (s, e) => { if (!changed) return; keep(); SaveOptions(); };
            pipette.Click += (s, e) =>
            {
                pop.IsOpen = false;
                var taken = FromScreen();
                if (taken == null) return;
                hsv = ToHsv(taken.Value);
                keep();
                SaveOptions();
            };
            draw(null);
            pop.IsOpen = true;
        }

        static string Text(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        static double Part(double at, double of) { return Math.Max(0, Math.Min(1, at / of)); }

        static bool Typed(TextBox[] boxes, TextBox changed, out Color color)
        {
            color = Colors.Black;
            if (changed == boxes[0])
            {
                var hex = changed.Text.Trim().TrimStart('#');
                if (!Regex.IsMatch(hex, "^[0-9A-Fa-f]{6}$")) return false;
                color = Hex("#" + hex);
                return true;
            }
            var parts = new byte[3];
            for (var i = 0; i < 3; i++)
                if (!byte.TryParse(boxes[i + 1].Text, NumberStyles.None, CultureInfo.InvariantCulture, out parts[i])) return false;
            color = Color.FromRgb(parts[0], parts[1], parts[2]);
            return true;
        }

        static Ellipse Knob(double size)
        {
            return new Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(), Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Opacity = 0.5 } };
        }

        static Canvas Floating(UIElement knob)
        {
            var canvas = new Canvas { IsHitTestVisible = false };
            canvas.Children.Add(knob);
            return canvas;
        }

        static void Drag(FrameworkElement on, Action<Point> moved)
        {
            on.MouseLeftButtonDown += (s, e) => { on.CaptureMouse(); moved(e.GetPosition(on)); e.Handled = true; };
            on.MouseMove += (s, e) => { if (on.IsMouseCaptured) moved(e.GetPosition(on)); };
            on.MouseLeftButtonUp += (s, e) => on.ReleaseMouseCapture();
        }

        // A window nobody sees over all the screens takes one click; the color under it is the answer. Esc gives up.
        Color? FromScreen()
        {
            Color? taken = null;
            var sheet = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, Topmost = true, Cursor = Cursors.Cross, Owner = win, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = SystemParameters.VirtualScreenLeft, Top = SystemParameters.VirtualScreenTop, Width = SystemParameters.VirtualScreenWidth, Height = SystemParameters.VirtualScreenHeight
            };
            sheet.KeyDown += (s, e) => { if (e.Key == Key.Escape) sheet.Close(); };
            sheet.MouseRightButtonUp += (s, e) => sheet.Close();
            sheet.MouseLeftButtonUp += (s, e) =>
            {
                ScreenPoint p;
                GetCursorPos(out p);
                var dc = GetDC(IntPtr.Zero);
                var c = GetPixel(dc, p.X, p.Y);
                ReleaseDC(IntPtr.Zero, dc);
                if (c != 0xFFFFFFFF) taken = Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16));
                sheet.Close();
            };
            sheet.ShowDialog();
            return taken;
        }
    }
}
