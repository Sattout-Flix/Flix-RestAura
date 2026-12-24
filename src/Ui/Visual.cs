using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace RestAura
{
    // The waiting, progress and finish screens, tiles, the chart and the item card.
    public partial class App
    {
        // ---------- marks the user put on items ----------
        void ApplyMarks(IEnumerable<Item> list)
        {
            foreach (var i in list)
            {
                string note;
                if (i.Get("note") == null && Options.Notes.TryGetValue(i.Key, out note)) i.Data["note"] = note;
                if (i.Get("tag") == null && Options.Essential.Contains(i.Key)) i.Data["tag"] = "1";
                i.Changed();
            }
        }

        void ToggleStar(Item i)
        {
            if (i.Get("tag") == null) { i.Data["tag"] = "1"; if (!Options.Essential.Contains(i.Key)) Options.Essential.Add(i.Key); }
            else { i.Data.Remove("tag"); Options.Essential.Remove(i.Key); }
            SaveOptions();
            i.Changed();
        }

        // Takes one thing out of the lists, so it is not saved or restored. Nothing on the computer or in a backup is touched.
        void Drop(Item i)
        {
            if (busy || !items.Remove(i)) return;
            gone.Add(i);
            // An open backup is shown whole again the next time.
            if (restoreDir == null && !Options.Removed.Contains(i.Key)) { Options.Removed.Add(i.Key); SaveOptions(); }
            Status("انحذف من القائمة: " + i.Name);
            KeepPlace(Refresh);
        }

        void BringBack()
        {
            var back = gone.Where(i => section == "search" || i.Section == section).ToList();
            gone = gone.Except(back).ToList();
            items.AddRange(back);
            if (restoreDir == null) { Options.Removed.RemoveAll(k => back.Any(i => i.Key == k)); SaveOptions(); }
            Refresh();
        }

        // The list is made again, but stays scrolled where it was.
        void KeepPlace(Action change)
        {
            DependencyObject d = Find<ListBox>("List");
            while (d != null && !(d is ScrollViewer)) d = VisualTreeHelper.GetChildrenCount(d) > 0 ? VisualTreeHelper.GetChild(d, 0) : null;
            var scroll = d as ScrollViewer;
            var at = scroll == null ? 0 : scroll.VerticalOffset;
            change();
            if (scroll != null) { win.UpdateLayout(); scroll.ScrollToVerticalOffset(at); }
        }

        void SelectEssential()
        {
            if (!items.Any(i => i.Get("tag") != null)) { Say("لسا ما علّمت شي أساسي. اكبس النجمة ☆ جنب أي عنصر."); return; }
            foreach (var i in items.Where(x => x.Section != "accounts")) i.Selected = i.Get("tag") != null && (restoreDir == null || i.Get("ok") == "1");
            Refresh();
        }

        // Double click, or the ⋯ button.
        void Details(Item i)
        {
            var panel = new StackPanel { Margin = new Thickness(24, 6, 24, 24) };
            panel.Children.Add(new TextBlock { Text = i.ShowName, FontSize = 20, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            var text = new System.Text.StringBuilder(i.Info);
            if (i.Size > 0) text.Append("\nحجم النسخ: " + Util.Human(i.Size));
            if (i.Extra.Length > 0) text.Append("\n" + i.Extra);
            if (i.Status.Length > 0) text.Append("\nالحالة: " + i.Status + "\n" + Explain.Text(i.Status));
            foreach (var pair in new[] { new[] { "at", "مكانه على الجهاز" }, new[] { "path", "المسار" }, new[] { "id", "المعرّف" }, new[] { "version", "النسخة" }, new[] { "url", "الموقع" }, new[] { "list", "القائمة" } })
                if (i.Get(pair[0]) != null) text.Append("\n" + pair[1] + ": " + i.Get(pair[0]));
            panel.Children.Add(new ScrollViewer { MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 8, 0, 14),
                Content = new TextBlock { Text = T(text.ToString()), TextWrapping = TextWrapping.Wrap, Foreground = Brush("#A6AEBD") } });
            panel.Children.Add(new TextBlock { Text = T("ملاحظتك (لا تكتب كلمات سر هون)"), Margin = new Thickness(0, 0, 0, 6) });
            var note = new TextBox { Text = i.Get("note") ?? "", Padding = new Thickness(8), TextWrapping = TextWrapping.Wrap, MinHeight = 60, AcceptsReturn = true };
            panel.Children.Add(note);
            var star = new CheckBox { Content = T("أساسي (برجّعه أول شي)"), IsChecked = i.Get("tag") != null, Margin = new Thickness(0, 12, 0, 0), Foreground = Brush("#F4F6FA") };
            panel.Children.Add(star);
            var ok = new Button { Content = T("تمام"), Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 14, 0, 0) };
            panel.Children.Add(ok);
            var drop = new Button { Content = T("احذفه..."), Margin = new Thickness(0, 8, 0, 0), IsEnabled = !busy };
            panel.Children.Add(drop);
            var dropped = false;
            var box = Dialog("تفاصيل", 520, 0, panel);
            ok.Click += (s, e) => box.Close();
            drop.Click += (s, e) => { dropped = true; box.Close(); };
            // However it is closed, a note that was typed is kept.
            box.ShowDialog();
            var value = note.Text.Trim();
            if (value.Length > 0) { i.Data["note"] = value; Options.Notes[i.Key] = value; }
            else { i.Data.Remove("note"); Options.Notes.Remove(i.Key); }
            if ((star.IsChecked == true) != (i.Get("tag") != null)) ToggleStar(i);
            else { SaveOptions(); i.Changed(); }
            if (dropped) AskRemove(i);
        }

        // ---------- list or tiles ----------
        bool ShowsTiles(string key) { return Options.Tiles.Contains(key); }

        void ShowAs(string key)
        {
            var list = Find<ListBox>("List");
            var tiles = ShowsTiles(key);
            var button = Find<Button>("BtnView");
            var shape = Lines.Draw(tiles ? "first" : "programs", 18);
            shape.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
            button.Content = shape;
            button.ToolTip = T(tiles ? "عرض قائمة" : "عرض مربعات");
            var template = (DataTemplate)win.Resources[!tiles ? "RowTemplate" : key == "games" ? "CoverTemplate" : "TileTemplate"];
            if (list.ItemTemplate == template) return;
            list.ItemsSource = null;
            list.ItemTemplate = template;
            list.ItemContainerStyle = (Style)win.Resources[tiles ? "Cell" : "Row"];
            list.ItemsPanel = !tiles ? (ItemsPanelTemplate)win.Resources["Stack"] : FillWrap.Template(key == "games" ? 172 : 150);
            // tile edges line up with the toolbar above them
            list.Margin = tiles ? new Thickness(-6, 0, -22, 0) : new Thickness(0, 0, -16, 0);   // the scroll bar sits beside the cards
        }

        // ---------- overlay: scanning, working, finished ----------
        RotateTransform ring;

        void Overlay(string title, string sub)
        {
            var o = Find<Border>("Overlay");
            if (ring == null)
            {
                var canvas = Find<Canvas>("OvRing");
                canvas.Children.Add(new Ellipse { Width = 170, Height = 170, Stroke = Brush("#1B1F2A"), StrokeThickness = 12 });
                var arc = new System.Windows.Shapes.Path { StrokeThickness = 12, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Data = Arc(0.28) };
                arc.SetResourceReference(Shape.StrokeProperty, "Orange");
                ring = new RotateTransform(0, 85, 85);
                arc.RenderTransform = ring;
                canvas.Children.Add(arc);
            }
            Find<TextBlock>("OvTitle").Text = T(title);
            Find<TextBlock>("OvSub").Text = T(sub);
            Find<TextBlock>("OvGlyph").Text = "\uE721";
            Find<Image>("OvImage").Source = null;
            Find<ScrollViewer>("OvDetails").Visibility = Visibility.Collapsed;
            Find<WrapPanel>("OvButtons").Children.Clear();
            ring.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever });
            if (o.Visibility != Visibility.Visible) { o.Visibility = Visibility.Visible; Enter(o, 0, 14); }
        }

        static Geometry Arc(double share)
        {
            share = Math.Max(0.001, Math.Min(0.999, share));
            var angle = share * 2 * Math.PI;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(85, 6), false, false);
                c.ArcTo(new Point(85 + 79 * Math.Sin(angle), 85 - 79 * Math.Cos(angle)), new Size(79, 79), 0, share > 0.5, SweepDirection.Clockwise, true, false);
            }
            return g;
        }

        void HideOverlay()
        {
            if (ring != null) ring.BeginAnimation(RotateTransform.AngleProperty, null);
            Find<Border>("Overlay").Visibility = Visibility.Collapsed;
        }

        // Called for every item while copying or restoring.
        void OverlayItem(int n, int total, string name, int minutesLeft)
        {
            if (Find<Border>("Overlay").Visibility != Visibility.Visible || name.Length == 0) return;
            var item = items.FirstOrDefault(i => i.Name == name);
            Find<TextBlock>("OvTitle").Text = T(name);
            Find<TextBlock>("OvSub").Text = T((n + 1) + " من " + total) + (minutesLeft > 0 ? " · " + T("باقي تقريباً " + minutesLeft + " دقيقة") : "");
            var picture = item == null ? null : Picture(item.Icon);
            Find<Image>("OvImage").Source = picture;
            Find<TextBlock>("OvGlyph").Text = picture != null ? "" : item == null ? "\uE895" : item.Glyph;
        }

        void Finish(bool good, string title, string sub, string details, params Tuple<string, Action>[] buttons)
        {
            Overlay(title, sub);
            ring.BeginAnimation(RotateTransform.AngleProperty, null);
            var canvas = Find<Canvas>("OvRing");
            var full = new Ellipse { Width = 170, Height = 170, StrokeThickness = 12, Stroke = new SolidColorBrush(Hex(good ? "#4ADE80" : "#F59E0B")), Tag = "done" };
            canvas.Children.Add(full);
            Find<TextBlock>("OvGlyph").Text = good ? "\uE73E" : "\uE7BA";
            if (details.Length > 0)
            {
                Find<ScrollViewer>("OvDetails").Visibility = Visibility.Visible;
                Find<TextBlock>("OvList").Text = T(details);
            }
            var row = Find<WrapPanel>("OvButtons");
            foreach (var b in buttons.Concat(new[] { Tuple.Create("تمام", (Action)(() => { })) }))
            {
                var button = new Button { Content = T(b.Item1), Margin = new Thickness(6, 0, 6, 0), Padding = new Thickness(22, 10, 22, 10) };
                var act = b.Item2;
                if (row.Children.Count == 0) button.Style = (Style)win.Resources["Primary"];
                button.Click += (s, e) => { canvas.Children.Remove(full); HideOverlay(); act(); };
                row.Children.Add(button);
            }
        }

        // ---------- what takes the space ----------
        void BuildChart()
        {
            var host = Find<Border>("Chart");
            var parts = Sections.Where(s => s.Key != "games").Select(s => new { s.Title, s.Key, Bytes = items.Where(i => i.Section == s.Key && i.Selected && i.Size > 0).Sum(i => i.Size) })
                .Where(p => p.Bytes > 0).OrderByDescending(p => p.Bytes).ToList();
            var total = parts.Sum(p => p.Bytes);
            host.Visibility = total > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (total == 0) return;
            var donut = new Canvas { Width = 120, Height = 120, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 22, 0) };
            double at = 0;
            foreach (var p in parts)
            {
                var share = (double)p.Bytes / total;
                var circle = 2 * Math.PI * 50;
                // A dashed circle shows one slice: dash lengths are counted in stroke widths.
                var slice = new Ellipse { Width = 120, Height = 120, StrokeThickness = 20, Stroke = SectionBrush(p.Key),
                    StrokeDashArray = new DoubleCollection { share * circle / 20, 100 }, RenderTransform = new RotateTransform(-90 + at * 360, 60, 60),
                    ToolTip = T(p.Title) + " · " + Util.Human(p.Bytes) };
                donut.Children.Add(slice);
                at += share;
            }
            var legend = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (var p in parts.Take(8))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Width = 230, Margin = new Thickness(0, 4, 0, 4) };
                row.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = SectionBrush(p.Key), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new TextBlock { Text = T(p.Title) + " · \u202A" + Util.Human(p.Bytes) + "\u202C", FontSize = 13 });
                legend.Children.Add(row);
            }
            var dock = new DockPanel();
            DockPanel.SetDock(donut, Dock.Left);
            dock.Children.Add(donut);
            dock.Children.Add(legend);
            host.Child = dock;
        }

        void ShowReadiness()
        {
            var checks = Plus.Readiness(Options);
            Say("جاهزية الفورمات: " + checks.Where(c => c.Done).Sum(c => c.Points) + "%\n\n" +
                string.Join("\n", checks.Select(c => (c.Done ? "✓  " : "✗  ") + c.Text)) +
                "\n\nوتذكّر: انسخ ملفاتك المهمة بإيدك كمان.");
        }
    }
}
