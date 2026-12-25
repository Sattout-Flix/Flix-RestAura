using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RestAura
{
    // Every pop-up window of the program, drawn in its own style.
    public partial class App
    {
        // A card in the middle of the program, with the rest of it darkened. A press beside the card closes it,
        // the same as the X and Esc. height 0 means "as tall as the content".
        Window Dialog(string title, double width, double height, FrameworkElement content)
        {
            if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
            var box = new Window
            {
                Title = T(title), WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, FontFamily = ChosenFont(), FontSize = 15, Foreground = Brush("#F4F6FA"), WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            TextOptions.SetTextFormattingMode(box, TextFormattingMode.Ideal);
            box.Resources.MergedDictionaries.Add(win.Resources);   // the same buttons and boxes as the main window
            box.Width = Math.Min(width + 80, SystemParameters.WorkArea.Width);
            box.Height = SystemParameters.WorkArea.Height * 0.8;
            if (win.IsVisible)
            {
                // Exactly over the program.
                box.Owner = win;
                box.WindowStartupLocation = WindowStartupLocation.Manual;
                var place = Place(win);
                box.Left = place.X; box.Top = place.Y;
                box.Width = place.Width; box.Height = place.Height;
            }

            var head = new DockPanel { Margin = new Thickness(24, 16, 14, 6) };
            var close = new Button { Content = "✕", Style = (Style)win.Resources["Caption"], IsCancel = true };
            System.Windows.Automation.AutomationProperties.SetName(close, T("سكّر"));
            close.Click += (s, e) => box.Close();
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            head.Children.Add(new TextBlock { Text = T(title), FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });

            var dock = new DockPanel();
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);
            dock.Children.Add(height > 0 ? content : new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            // The light of the program in the upper corner, as on the news of Flix Desk.
            var glow = new Border { CornerRadius = new CornerRadius(21), Child = dock };
            glow.SetResourceReference(Border.BackgroundProperty, "CardGlow");
            var shade = new Border { CornerRadius = new CornerRadius(22), Background = Brushes.Black, Margin = new Thickness(6, 14, 6, 0), Opacity = 0.5, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 40 } };
            var card = new Border { CornerRadius = new CornerRadius(22), Background = Brush("#12151D"), BorderBrush = Brush("#2A2E37"), BorderThickness = new Thickness(1), Child = glow };
            var zoom = Inside(win).LayoutTransform;
            var both = new Grid { Width = width, FlowDirection = Flow, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24), LayoutTransform = zoom };
            if (height > 0) both.Height = Math.Min(height + 60, box.Height - 60);
            both.Children.Add(shade);
            both.Children.Add(card);

            // The press has to start beside the card too, so selecting text and letting go outside does not close it.
            var beside = new Border { Background = Brush("#A8050609"), CornerRadius = new CornerRadius(8) };
            var pressed = false;
            beside.MouseLeftButtonDown += (s, e) => pressed = true;
            beside.MouseLeftButtonUp += (s, e) => { if (pressed) box.Close(); };
            card.PreviewMouseLeftButtonDown += (s, e) => pressed = false;
            var all = new Grid();
            all.Children.Add(beside);
            all.Children.Add(both);
            box.Content = all;
            box.Loaded += (s, e) => { beside.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 180)); Enter(both, 0, 10); };
            return box;
        }

        // Returns the number of the clicked button, or -1 when the box was closed.
        int Message(string text, string icon, Window over, int focus, params string[] buttons)
        {
            var panel = new StackPanel { Margin = new Thickness(24, 8, 24, 22) };
            text = T(text.TrimStart('\u26A0', '\u2713', ' '));
            var badge = Badge(icon, true);
            badge.Width = badge.Height = 54;
            badge.CornerRadius = new CornerRadius(17);
            badge.Margin = new Thickness(0, 0, 0, 14);
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(badge);
            panel.Children.Add(new ScrollViewer
            {
                MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 24 }
            });
            // Short buttons stand side by side in the middle. When their words don't fit on a line, they stand under
            // each other, all as wide as the card.
            var stack = buttons.Length > 2 || buttons.Sum(b => T(b).Length) > 40;
            var row = stack ? (Panel)new StackPanel() : new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            row.Margin = new Thickness(0, 20, 0, 0);
            panel.Children.Add(row);
            var box = Dialog("RestAura", 440, 0, panel);
            if (over != null) box.Owner = over;
            var answer = -1;
            for (var i = 0; i < buttons.Length; i++)
            {
                var n = i;
                var b = new Button { Content = T(buttons[i]), MinWidth = 104, Margin = stack ? new Thickness(5, 0, 5, 8) : new Thickness(5, 0, 5, 6) };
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
            return Message(text, text.Contains("⚠") ? "warn" : "question", null, 1, "أيوا", "لا") == 0;
        }

        void Say(string text)
        {
            Message(text, text.Contains("⚠") || text.StartsWith("✗") ? "warn" : text.StartsWith("✓") ? "check" : "about", null, 0, "تمام");
        }
    }
}
