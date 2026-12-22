using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RestAura
{
    // Every pop-up window of the program, drawn in its own style.
    public partial class App
    {
        // A rounded dark window with its own title line. height 0 means "as tall as the content".
        Window Dialog(string title, double width, double height, FrameworkElement content)
        {
            var box = new Window
            {
                Title = title, Width = width + 40, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, FontFamily = ChosenFont(), FontSize = 15, Foreground = Brush("#F3F4F6"),
                FlowDirection = FlowDirection.RightToLeft, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            if (win.IsVisible) box.Owner = win;
            // The same buttons, boxes and scrollbars as the main window.
            box.Resources.MergedDictionaries.Add(win.Resources);
            if (height > 0) box.Height = Math.Min(height + 90, SystemParameters.WorkArea.Height);
            else { box.SizeToContent = SizeToContent.Height; box.MaxHeight = SystemParameters.WorkArea.Height; }

            var head = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(18, 12, 12, 4) };
            var close = new Button { Content = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Padding = new Thickness(9, 7, 9, 7),
                Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, IsCancel = true };
            close.Click += (s, e) => box.Close();
            DockPanel.SetDock(close, Dock.Left);
            head.Children.Add(close);
            var mark = new Border { Width = 8, Height = 18, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            mark.SetResourceReference(Border.BackgroundProperty, "Orange");
            DockPanel.SetDock(mark, Dock.Right);
            head.Children.Add(mark);
            DockPanel.SetDock(mark, Dock.Left);
            head.Children.Remove(mark);
            head.Children.Insert(0, mark);
            DockPanel.SetDock(mark, Dock.Left);
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            head.MouseLeftButtonDown += (s, e) => box.DragMove();

            var dock = new DockPanel();
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);
            dock.Children.Add(content);
            var frame = new Border
            {
                Background = Brush("#12151C"), BorderBrush = Brush("#2C323F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Margin = new Thickness(20), Child = dock,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.55, Color = Colors.Black }
            };
            box.Content = frame;

            // The main window steps back while a dialog is open.
            var behind = win.Content as FrameworkElement;
            var before = 1.0;
            box.Loaded += (s, e) => { before = behind.Opacity; behind.Opacity = before * 0.45; Enter(frame, 0, 14); };
            box.Closed += (s, e) => behind.Opacity = before;
            return box;
        }

        // Returns the number of the clicked button, or -1 when the box was closed.
        int Message(string text, string icon, Window over, int focus, params string[] buttons)
        {
            var panel = new StackPanel { Margin = new Thickness(24, 8, 24, 22) };
            text = text.TrimStart('\u26A0', '\u2713', ' ');
            var badge = Badge(icon, true);
            badge.Width = badge.Height = 54;
            badge.CornerRadius = new CornerRadius(27);
            badge.Margin = new Thickness(0, 0, 0, 14);
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(badge);
            panel.Children.Add(new ScrollViewer
            {
                MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 24 }
            });
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 0) };
            panel.Children.Add(row);
            var box = Dialog("RestAura", 440, 0, panel);
            if (over != null) box.Owner = over;
            var answer = -1;
            for (var i = 0; i < buttons.Length; i++)
            {
                var n = i;
                var b = new Button { Content = buttons[i], MinWidth = 104, Margin = new Thickness(5, 0, 5, 6) };
                if (i == 0) b.Style = (Style)win.Resources["Primary"];
                b.Click += (s, e) => { answer = n; box.Close(); };
                if (i == focus) box.Loaded += (s, e) => b.Focus();
                row.Children.Add(b);
            }
            box.ShowDialog();
            return answer;
        }

        // "No" has the focus, so a stray Enter never agrees to anything.
        bool Ask(string text)
        {
            return Message(text, text.Contains("⚠") ? "\uE7BA" : "\uE9CE", null, 1, "أيوا", "لا") == 0;
        }

        void Say(string text)
        {
            Message(text, text.Contains("⚠") || text.Contains("✗") ? "\uE7BA" : text.Contains("✓") ? "\uE73E" : "\uE946", null, 0, "تمام");
        }
    }
}
