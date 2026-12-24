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
        void ApplyZoom()
        {
            var z = Options.Zoom < 1 || Options.Zoom > 1.3 ? 1 : Options.Zoom;
            Inside(win).LayoutTransform = new ScaleTransform(z, z);
            Fit(win);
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

        // The rim gets lighter while the pointer is over it.
        static void Lift(Border card)
        {
            var normal = card.BorderBrush;
            var lit = Brush("#3B414E");
            card.MouseEnter += (s, e) => card.BorderBrush = lit;
            card.MouseLeave += (s, e) => card.BorderBrush = normal;
        }

        // A small "restore" picture that keeps moving, and the colors to choose from.
        void BuildHero()
        {
            var art = Find<Canvas>("Art");
            if (art.Children.Count > 0) return;
            var spin = new RotateTransform(0, 60, 60);
            var ring = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 60,8 A 52,52 0 1 1 8,60"), StrokeThickness = 11, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Triangle, RenderTransform = spin
            };
            ring.SetResourceReference(Shape.StrokeProperty, "Orange");
            Forever(spin, RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(9)));
            art.Children.Add(ring);
            for (var i = 0; i < 3; i++)
            {
                var tile = new Border { Width = 26, Height = 20, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) };
                if (i == 2) tile.SetResourceReference(Border.BackgroundProperty, "Orange");
                Canvas.SetLeft(tile, 31 + i * 21 - (i == 2 ? 8 : 0));
                Canvas.SetTop(tile, i == 2 ? 62 : 40);
                if (i == 1) Canvas.SetLeft(tile, 62);
                art.Children.Add(tile);
                Forever(tile, UIElement.OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromSeconds(1.1 + i * 0.45)) { AutoReverse = true });
            }

            Swatches(Find<StackPanel>("Dots"), 18);
            foreach (Button b in Find<StackPanel>("Dots").Children) ((Border)b.Tag).Background = Brushes.White;
        }

        // What moves without end on the home page. It costs work the whole time, so it stands still when nobody looks at it.
        readonly List<AnimationClock> moving = new List<AnimationClock>();

        AnimationClock Forever(IAnimatable target, DependencyProperty property, DoubleAnimation how)
        {
            how.RepeatBehavior = RepeatBehavior.Forever;
            Timeline.SetDesiredFrameRate(how, 30);
            var clock = how.CreateClock();
            target.ApplyAnimationClock(property, clock);
            moving.Add(clock);
            Live();
            return clock;
        }

        void Live(bool? told = null)
        {
            var on = told ?? (section == "home" && win.IsActive && win.WindowState != WindowState.Minimized);
            foreach (var clock in moving)
                if (on) clock.Controller.Resume(); else clock.Controller.Pause();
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

        // The numbers under the picture, in one card.
        void BuildTiles()
        {
            var tiles = Find<UniformGrid>("Tiles");
            tiles.Children.Clear();
            var chosen = items.Where(i => i.Selected && i.Section != "accounts").ToList();
            var score = Plus.Readiness(Options).Where(c => c.Done).Sum(c => c.Points);
            Stat(tiles, "check", chosen.Count.ToString(), "عنصر محدد");
            Stat(tiles, "disk", Util.Human(chosen.Where(i => i.Size > 0 && i.Section != "games").Sum(i => i.Size)), "حجم الملفات المحددة");
            Stat(tiles, "clock", T(BackupAge()), "آخر نسخة");
            var ready = Stat(tiles, "shield", "\u200E" + score + "%", "جاهزية الفورمات");
            ready.Cursor = Cursors.Hand;
            ready.ToolTip = T("اضغط لتشوف شو ناقص");
            ready.MouseLeftButtonUp += (s, e) => ShowReadiness();
        }

        Border Stat(UniformGrid into, string icon, string value, string name)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var badge = Badge(icon, false);
            badge.CornerRadius = new CornerRadius(10);
            badge.Margin = new Thickness(0, 0, 14, 0);
            row.Children.Add(badge);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(new TextBlock { Text = value, FontSize = 18, FontWeight = FontWeights.Bold });
            words.Children.Add(new TextBlock { Text = T(name), FontSize = 13, Foreground = Brush("#A6AEBD") });
            row.Children.Add(words);
            var cell = new Border { Child = row, Padding = new Thickness(8, 14, 8, 14), Background = Brushes.Transparent, BorderBrush = Brush("#2B3242"), BorderThickness = new Thickness(into.Children.Count == 0 ? 0 : 1, 0, 0, 0) };
            into.Children.Add(cell);
            return cell;
        }

        int homeBuilds;

        void BuildHome()
        {
            BuildHero();
            Find<TextBlock>("HeroText").Text = T(restoreDir == null
                ? (busy ? "عم أفحص جهازك..." : "كلشي جاهز. اختار شو بدك تحفظ، واكبس «اعمل النسخة».")
                : "نسخة مفتوحة. حدد شو بدك يرجع، واكبس «رجّع المحدد».");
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
                var badge = chosen > 0 || (s.Key == "accounts" && list.Count > 0) ? Badge(s.Icon, true) : Dim(s.Icon);
                DockPanel.SetDock(badge, Dock.Left);
                dock.Children.Add(badge);

                // A few of the section's own icons, the way GlassBar shows its dock.
                var strip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), FlowDirection = FlowDirection.LeftToRight };
                foreach (var item in list.Where(i => i.Get("icon") != null).Take(4))
                    strip.Children.Add(new Image { Width = 20, Height = 20, Margin = new Thickness(3, 0, 3, 0), Source = Picture(item.Icon) });
                DockPanel.SetDock(strip, Dock.Right);
                dock.Children.Add(strip);

                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = T(s.Title), FontWeight = FontWeights.Bold, FontSize = 15.5 });
                var state = new StackPanel { Orientation = Orientation.Horizontal };
                var dotColor = list.Count == 0 ? "#7D869B" : chosen > 0 || s.Key == "accounts" ? "#4ADE80" : "#F59E0B";
                state.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Hex(dotColor)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 6, 0) });
                state.Children.Add(new TextBlock { FontSize = 13.5, Foreground = Brush("#A6AEBD"),
                    Text = T(s.Key == "accounts" ? list.Count + " حساب" : "محدد " + chosen + " من " + list.Count) });
                text.Children.Add(state);
                dock.Children.Add(text);

                var card = Card(dock);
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
                if (e.ClickCount == 2) { item.Selected = !item.Selected; if (item.Section == "old") OpenOld(item); else Details(item); return; }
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
