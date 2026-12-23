using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace RestAura
{
    // The home page, the motion, the accent colours, zoom and keyboard.
    public partial class App
    {
        public static readonly string[][] Accents = {
            new[] { "#FF8A1F", "#EE5F00" }, new[] { "#4DA3FF", "#2563EB" }, new[] { "#FFC83D", "#E59400" },
            new[] { "#3DDC84", "#0E9F6E" }, new[] { "#B57BFF", "#7C3AED" }, new[] { "#FF5C8A", "#E11D62" } };

        static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }

        void ApplyAccent()
        {
            var a = Accents[Math.Max(0, Math.Min(Accents.Length - 1, Options.Accent))];
            var brush = new LinearGradientBrush(Hex(a[0]), Hex(a[1]), 45);
            win.Resources["Orange"] = brush;
            win.Resources["Accent"] = new SolidColorBrush(Hex(a[0]));
        }

        Brush Accent { get { return (Brush)win.Resources["Accent"]; } }

        void ApplyZoom()
        {
            var z = Options.Zoom < 1 || Options.Zoom > 1.3 ? 1 : Options.Zoom;
            ((FrameworkElement)win.Content).LayoutTransform = new ScaleTransform(z, z);
        }

        // ---------- motion ----------
        static DoubleAnimation Anim(double from, double to, int ms, int delay = 0)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
        }

        // Fades in while sliding up.
        static void Enter(FrameworkElement e, int delay = 0, double distance = 22)
        {
            var move = new TranslateTransform(0, distance);
            e.RenderTransform = move;
            var fade = Anim(0, 1, 340, delay);
            fade.FillBehavior = FillBehavior.Stop;
            if (delay > 0)
            {
                e.Opacity = 0;
                fade.Completed += (s, a) => e.Opacity = 1;
            }
            e.BeginAnimation(UIElement.OpacityProperty, fade);
            move.BeginAnimation(TranslateTransform.YProperty, Anim(distance, 0, 420, delay));
        }

        // Grows a little and lights its border while the mouse is over it.
        void Lift(Border card)
        {
            var scale = new ScaleTransform(1, 1);
            var inner = card.Child as FrameworkElement;
            var host = inner == null ? (FrameworkElement)card : inner;
            var normal = card.BorderBrush;
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            host.RenderTransformOrigin = new Point(0.5, 0.5);
            host.RenderTransform = scale;
            card.MouseEnter += (s, e) =>
            {
                card.BorderBrush = Accent;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1, 1.025, 180));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1, 1.025, 180));
            };
            card.MouseLeave += (s, e) =>
            {
                card.BorderBrush = normal;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1.025, 1, 180));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1.025, 1, 180));
            };
        }

        static void Forever(Animatable target, DependencyProperty property, double from, double to, double seconds)
        {
            target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        }

        // Soft lights drifting behind the title, and a small "restore" picture that keeps moving.
        void BuildHero()
        {
            var sky = Find<Canvas>("Sky");
            if (sky.Children.Count > 0) return;
            var colors = new[] { "#90FF7A00", "#707C3AED", "#50FF3D71" };
            for (var i = 0; i < colors.Length; i++)
            {
                var glow = new Ellipse { Width = 300 - i * 40, Height = 300 - i * 40, IsHitTestVisible = false,
                    Fill = new RadialGradientBrush(Hex(colors[i]), Color.FromArgb(0, 0, 0, 0)) };
                var move = new TranslateTransform();
                glow.RenderTransform = move;
                Canvas.SetLeft(glow, 40 + i * 240);
                Canvas.SetTop(glow, -90 + i * 40);
                sky.Children.Add(glow);
                Forever(move, TranslateTransform.XProperty, -50, 90, 7 + i * 2);
                Forever(move, TranslateTransform.YProperty, -20, 45, 5 + i * 1.5);
            }

            var art = Find<Canvas>("Art");
            var spin = new RotateTransform(0, 60, 60);
            var ring = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 60,8 A 52,52 0 1 1 8,60"), StrokeThickness = 11, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Triangle, RenderTransform = spin
            };
            ring.SetResourceReference(Shape.StrokeProperty, "Orange");
            spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(9)) { RepeatBehavior = RepeatBehavior.Forever });
            art.Children.Add(ring);
            for (var i = 0; i < 3; i++)
            {
                var tile = new Border { Width = 26, Height = 20, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) };
                if (i == 2) tile.SetResourceReference(Border.BackgroundProperty, "Orange");
                Canvas.SetLeft(tile, 31 + i * 21 - (i == 2 ? 8 : 0));
                Canvas.SetTop(tile, i == 2 ? 62 : 40);
                if (i == 1) Canvas.SetLeft(tile, 62);
                art.Children.Add(tile);
                Forever(tile, UIElement.OpacityProperty, 0.35, 1, 1.1 + i * 0.45);
            }

            var dots = Find<StackPanel>("Dots");
            for (var i = 0; i < Accents.Length; i++)
            {
                var n = i;
                var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(7), Margin = new Thickness(5, 0, 5, 0), Cursor = Cursors.Hand,
                    Background = new LinearGradientBrush(Hex(Accents[i][0]), Hex(Accents[i][1]), 45), ToolTip = "لون البرنامج" };
                dot.MouseLeftButtonUp += (s, e) => { Options.Accent = n; SaveOptions(); ApplyAccent(); BuildHome(); };
                Lift(dot);
                dots.Children.Add(dot);
            }
        }

        static void Forever(UIElement target, DependencyProperty property, double from, double to, double seconds)
        {
            target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }

        Border Card(UIElement child, double radius = 16)
        {
            return new Border { Background = Brush("#171B24"), BorderBrush = Brush("#262B36"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius), Padding = new Thickness(18, 15, 18, 15), Margin = new Thickness(0, 0, 10, 10), Child = child };
        }

        Border Badge(string icon, bool solid)
        {
            var b = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 14, 0),
                Child = new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            if (solid) { b.SetResourceReference(Border.BackgroundProperty, "Orange"); ((TextBlock)b.Child).Foreground = Brushes.White; }
            else { b.Background = Brush("#1F232D"); ((TextBlock)b.Child).SetResourceReference(TextBlock.ForegroundProperty, "Accent"); }
            return b;
        }

        static string BackupAge()
        {
            try
            {
                if (Options.LastBackup == null) return "ما في";
                var when = DateTime.Parse(Manifest.Load(Options.LastBackup).Created, System.Globalization.CultureInfo.InvariantCulture);
                var days = (int)(DateTime.Now - when).TotalDays;
                return days == 0 ? "اليوم" : "من " + days + " يوم";
            }
            catch (Exception) { return "ما في"; }
        }

        void BuildTiles()
        {
            var tiles = Find<UniformGrid>("Tiles");
            tiles.Children.Clear();
            var chosen = items.Where(i => i.Selected && i.Section != "accounts").ToList();
            foreach (var t in new[] {
                new[] { "\uE73E", chosen.Count.ToString(), "عنصر محدد" },
                new[] { "\uEDA2", Util.Human(chosen.Where(i => i.Size > 0 && i.Section != "games").Sum(i => i.Size)), "حجم الملفات المحددة" },
                new[] { "\uE823", BackupAge(), "آخر نسخة" } })
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(Badge(t[0], false));
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = t[1], FontSize = 20, FontWeight = FontWeights.Bold });
                text.Children.Add(new TextBlock { Text = t[2], FontSize = 12.5, Foreground = Brush("#8B93A3") });
                row.Children.Add(text);
                tiles.Children.Add(Card(row));
            }
            var score = Plus.Readiness(Options).Where(c => c.Done).Sum(c => c.Points);
            var ready = new StackPanel { Orientation = Orientation.Horizontal };
            ready.Children.Add(Badge("\uE9D5", false));
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new TextBlock { Text = score + "%", FontSize = 20, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left,
                Foreground = new SolidColorBrush(Hex(score >= 80 ? "#4ADE80" : score >= 50 ? "#F59E0B" : "#F87171")) });
            label.Children.Add(new TextBlock { Text = "جاهزية الفورمات", FontSize = 12.5, Foreground = Brush("#8B93A3") });
            ready.Children.Add(label);
            var panel = Card(ready);
            panel.Cursor = Cursors.Hand;
            panel.MouseLeftButtonUp += (s, e) => ShowReadiness();
            Lift(panel);
            tiles.Children.Add(panel);
        }

        int homeBuilds;

        void BuildHome()
        {
            BuildHero();
            Find<TextBlock>("HeroText").Text = restoreDir == null
                ? (busy ? "عم أفحص جهازك..." : "كلشي جاهز. اختار شو بدك تحفظ، واكبس الزر البرتقالي.")
                : "نسخة مفتوحة. حدد شو بدك يرجع، واكبس «رجّع المحدد».";
            BuildTiles();
            BuildChart();

            var cards = Find<UniformGrid>("Cards");
            cards.Children.Clear();
            var animate = !busy && items.Count > 0 && homeBuilds++ == 0;
            var order = 0;
            foreach (var s in Sections)
            {
                var list = items.Where(i => i.Section == s.Key && !Familiar.Hidden(i)).ToList();
                var chosen = list.Count(i => i.Selected);
                var dock = new DockPanel();
                if (s.Key != "accounts")
                {
                    var sw = new CheckBox { Style = (Style)win.Resources["Switch"], IsChecked = chosen > 0, IsEnabled = list.Count > 0 && !busy, VerticalAlignment = VerticalAlignment.Center };
                    sw.Click += (o, e) =>
                    {
                        var on = ((CheckBox)o).IsChecked == true;
                        foreach (var i in list) i.Selected = on;
                        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(230) };
                        timer.Tick += (a, b) => { timer.Stop(); BuildHome(); UpdateSummary(); };
                        timer.Start();
                    };
                    DockPanel.SetDock(sw, Dock.Right);
                    dock.Children.Add(sw);
                }
                var badge = Badge(s.Icon, true);
                badge.Background = SectionBrush(s.Key);
                badge.Width = badge.Height = 50;
                badge.CornerRadius = new CornerRadius(15);
                DockPanel.SetDock(badge, Dock.Left);
                dock.Children.Add(badge);

                // A few of the section's own icons, the way GlassBar shows its dock.
                var strip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), FlowDirection = FlowDirection.LeftToRight };
                foreach (var item in list.Where(i => i.Get("icon") != null).Take(4))
                    strip.Children.Add(new Image { Width = 20, Height = 20, Margin = new Thickness(3, 0, 3, 0), Source = Picture(item.Icon) });
                DockPanel.SetDock(strip, Dock.Right);
                dock.Children.Add(strip);

                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = s.Title, FontWeight = FontWeights.Bold, FontSize = 15 });
                var state = new StackPanel { Orientation = Orientation.Horizontal };
                var dotColor = list.Count == 0 ? "#6B7280" : chosen > 0 || s.Key == "accounts" ? "#4ADE80" : "#F59E0B";
                state.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Hex(dotColor)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 6, 0) });
                state.Children.Add(new TextBlock { FontSize = 12.5, Foreground = Brush("#8B93A3"),
                    Text = s.Key == "accounts" ? list.Count + " حساب" : "محدد " + chosen + " من " + list.Count });
                text.Children.Add(state);
                dock.Children.Add(text);

                var share = list.Count == 0 || s.Key == "accounts" ? (s.Key == "accounts" ? 1.0 : 0) : (double)chosen / list.Count;
                var track = new Grid { Height = 4, Margin = new Thickness(0, 12, 0, 0) };
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - share, GridUnitType.Star) });
                var rest = new Border { CornerRadius = new CornerRadius(2), Background = Brush("#262B36") };
                Grid.SetColumnSpan(rest, 2);
                track.Children.Add(rest);
                track.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = SectionBrush(s.Key) });
                var body = new StackPanel();
                body.Children.Add(dock);
                body.Children.Add(track);

                var card = Card(body, 18);
                card.Cursor = Cursors.Hand;
                var key = s.Key;
                card.MouseLeftButtonUp += (o, e) => Navigate(key);
                Lift(card);
                cards.Children.Add(card);
                if (animate) Enter(card, 40 * order++);
            }
        }

        static ImageSource Picture(byte[] png)
        {
            if (png == null) return null;
            try
            {
                var image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.StreamSource = new MemoryStream(png);
                image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.EndInit();
                return image;
            }
            catch (Exception) { return null; }
        }

        // ---------- keyboard ----------
        void OnKey(object sender, KeyEventArgs e)
        {
            var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            var search = Find<TextBox>("Search");
            if (ctrl && e.Key == Key.F) { if (Find<Grid>("ListPage").Visibility != Visibility.Visible) Navigate("programs"); search.Focus(); }
            else if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D9)
            {
                var nav = NavButtons();
                var n = e.Key - Key.D1;
                if (n < nav.Count) nav[n].IsChecked = true;
            }
            else if (e.Key == Key.F5 && !busy) Scan();
            else if (ctrl && e.Key == Key.B && !busy) Go();
            else if (e.Key == Key.Escape && search.Text.Length > 0) search.Text = "";
            else return;
            e.Handled = true;
        }

        // ---------- ticking several rows by dragging over their left edge ----------
        bool? painting;

        static Item RowAt(DependencyObject d)
        {
            while (d != null && !(d is ListBoxItem))
            {
                if (d is ButtonBase || d is ScrollBar) return null;
                d = VisualTreeHelper.GetParent(d);
            }
            return d == null ? null : ((ListBoxItem)d).DataContext as Item;
        }

        void WireList(ListBox list)
        {
            list.PreviewMouseLeftButtonDown += (s, e) =>
            {
                var item = RowAt(e.OriginalSource as DependencyObject);
                if (item == null) return;
                // The first click of a double click already flipped the row, so flip it back before opening.
                if (e.ClickCount == 2) { item.Selected = !item.Selected; Details(item); return; }
                painting = !item.Selected;
                item.Selected = painting.Value;
            };
            list.PreviewMouseMove += (s, e) =>
            {
                if (painting == null) return;
                if (e.LeftButton != MouseButtonState.Pressed) { painting = null; return; }
                var item = RowAt(e.OriginalSource as DependencyObject);
                if (item != null) item.Selected = painting.Value;
            };
            list.PreviewMouseLeftButtonUp += (s, e) => painting = null;
        }

    }
}
