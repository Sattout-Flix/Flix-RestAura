using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RestAura
{
    // The window of the setup: installing, updating and removing, in the look of the program.
    public partial class App
    {
        enum SetupPage { Choose, Remove, Work, Done }

        SetupPage setupPage;
        bool removing, updating, wantDesktop = true, wantStart = true, dropSettings, setupBusy;
        string setupDir, setupError;

        // The setup is this program under the name it is downloaded with.
        static bool IsSetup(string[] args)
        {
            if (args.Contains("--uninstall") || args.Contains("--update") || args.Contains("--setup")) return true;
            return args.Length == 0 && Path.GetFileName(Assembly.GetExecutingAssembly().Location).IndexOf("-Setup", StringComparison.OrdinalIgnoreCase) > 0;
        }

        static string After(string[] args, string name)
        {
            var at = Array.IndexOf(args, name);
            return at < 0 || at + 1 >= args.Length ? null : args[at + 1];
        }

        static int RunSetup(string[] args)
        {
            if (args.Contains("--box")) Sandbox.Start(After(args, "--box"));
            LoadOptions();
            if (args.Contains("--en") || args.Contains("--ar")) Lang.English = args.Contains("--en");
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var self = new App();
            self.removing = args.Contains("--uninstall");
            self.updating = args.Contains("--update");
            var installed = Updates.InstalledIn();
            self.setupDir = self.removing ? Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) : After(args, "--update") ?? installed ?? Installer.Usual;
            if (installed != null) { self.wantDesktop = Installer.HasShortcut(true); self.wantStart = Installer.HasShortcut(false); }
            self.setupPage = self.updating ? SetupPage.Work : self.removing ? SetupPage.Remove : SetupPage.Choose;
            self.SetupWindow();
            if (args.Contains("--hidden") || (Paths.TestRoot != null && self.updating))
            {
                self.win.WindowStartupLocation = WindowStartupLocation.Manual;
                self.win.Left = -20000; self.win.ShowActivated = false; self.win.ShowInTaskbar = false;
                if (Paths.TestRoot != null) Snapshots(app);
            }
            if (self.updating)
            {
                int wait, seconds;
                int.TryParse(After(args, "--wait"), out wait);
                if (!int.TryParse(After(args, "--seconds"), out seconds)) seconds = 60;
                // New content raises this again, and the update must only run once.
                EventHandler shown = null;
                shown = (s, e) =>
                {
                    self.win.ContentRendered -= shown;
                    self.SetupWork(() => Installer.Update(self.setupDir, wait, seconds), () => self.win.Close());
                };
                self.win.ContentRendered += shown;
            }
            self.win.Closing += (s, e) => e.Cancel = self.setupBusy;
            app.Run(self.win);
            if (self.removing && self.setupPage == SetupPage.Done) Installer.Vanish(self.setupDir);
            return self.setupError == null ? 0 : 1;
        }

        // The main window without its pages: the styles, the font and the colors stay.
        void SetupWindow()
        {
            using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("UI.xaml"), System.Text.Encoding.UTF8))
                win = (Window)System.Windows.Markup.XamlReader.Parse(Lang.Xaml(Themed(s.ReadToEnd())).Replace("__FLOW__", Lang.Direction).Replace("__BACK__", Lang.English ? "RightToLeft" : "LeftToRight").Replace("__SIDE__", "Left"));
            win.Title = "RestAura Setup";
            win.Resources["SwatchLine"] = Brush("#F4F6FA");
            ApplyAccent();
            ApplyFont();
            RoundCorners();
            win.MinWidth = win.MinHeight = 0;
            win.Width = 860; win.Height = 570;
            win.ResizeMode = ResizeMode.CanMinimize;
            DrawSetup();
        }

        static Button InBar(Button b) { System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true); return b; }

        void DrawSetup()
        {
            var installed = Updates.InstalledIn() != null;
            var all = new Grid { FlowDirection = Flow };
            all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(224) });
            all.ColumnDefinitions.Add(new ColumnDefinition());

            // the side: the logo, the steps and the version
            var side = new DockPanel { Margin = new Thickness(16, 22, 16, 16) };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 26) };
            brand.Children.Add(new Control { Template = (ControlTemplate)win.Resources["Mark"], Width = 38, Height = 38, Focusable = false, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 10, 0) });
            var word = new TextBlock { Text = "RESTAURA", FlowDirection = FlowDirection.LeftToRight, FontFamily = Heavy(), FontStyle = FontStyles.Italic, FontWeight = FontWeights.Black, FontSize = 18, VerticalAlignment = VerticalAlignment.Center };
            word.SetResourceReference(TextBlock.ForegroundProperty, "WordFill");
            brand.Children.Add(word);
            DockPanel.SetDock(brand, Dock.Top);
            side.Children.Add(brand);
            var foot = new TextBlock { Text = VersionText, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 8, 0), Foreground = Brush("#7D869B"), FontSize = 12.5 };
            DockPanel.SetDock(foot, Dock.Bottom);
            side.Children.Add(foot);
            var steps = new StackPanel();
            var at = setupPage == SetupPage.Done ? 2 : setupPage == SetupPage.Work ? 1 : 0;
            if (!removing)
                for (var i = 0; i < 3; i++)
                {
                    var step = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 12, 0) };
                    var number = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 12, 0), Background = Brush("#1B1F2A"),
                        Child = new TextBlock { Text = i < at ? "✓" : (i + 1).ToString(), FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                    if (i == at) { number.SetResourceReference(Border.BackgroundProperty, "Orange"); ((TextBlock)number.Child).SetResourceReference(TextBlock.ForegroundProperty, "OnAccent"); }
                    step.Children.Add(number);
                    step.Children.Add(new TextBlock { Text = T(new[] { "الإعداد", "التثبيت", "جاهز" }[i]), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush(i == at ? "#F4F6FA" : "#7D869B") });
                    steps.Children.Add(new Border { Child = step, Height = 46, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 0, 6), Background = i == at ? (Brush)win.Resources["CardFill"] : Brushes.Transparent, BorderBrush = i == at ? Brush("#2B3242") : Brushes.Transparent, BorderThickness = new Thickness(1) });
                }
            side.Children.Add(steps);
            var glow = new Border { Child = side };
            glow.SetResourceReference(Border.BackgroundProperty, "SideGlow");
            all.Children.Add(new Border { Child = glow, Background = Brush("#12151D"), BorderBrush = Brush("#2B3242"), BorderThickness = new Thickness(0, 0, 1, 0) });

            var main = new DockPanel();
            main.SetResourceReference(Panel.BackgroundProperty, "PageGlow");
            Grid.SetColumn(main, 1);
            all.Children.Add(main);
            var bar = new DockPanel { Height = 46, Margin = new Thickness(28, 0, 8, 0) };
            var close = InBar(new Button { Content = "✕", Style = (Style)win.Resources["Caption"], Tag = "close", IsEnabled = !setupBusy });
            var small = InBar(new Button { Content = "—", Style = (Style)win.Resources["Caption"], Margin = new Thickness(0, 0, 4, 0) });
            System.Windows.Automation.AutomationProperties.SetName(close, T("سكّر"));
            close.Click += (s, e) => win.Close();
            small.Click += (s, e) => win.WindowState = WindowState.Minimized;
            DockPanel.SetDock(close, Dock.Right);
            DockPanel.SetDock(small, Dock.Right);
            bar.Children.Add(close);
            bar.Children.Add(small);
            if (!setupBusy)
            {
                var language = Seg(new[] { "العربية", "English" }, Lang.English ? 1 : 0, n =>
                {
                    Lang.English = n == 1;
                    Options.Language = Lang.Code;
                    DrawSetup();
                });
                language.VerticalAlignment = VerticalAlignment.Center;
                language.Margin = new Thickness(0, 0, 12, 0);
                language.LayoutTransform = new ScaleTransform(0.82, 0.82);
                System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(language, true);
                DockPanel.SetDock(language, Dock.Right);
                bar.Children.Add(language);
            }
            bar.Children.Add(new TextBlock());
            DockPanel.SetDock(bar, Dock.Top);
            main.Children.Add(bar);

            var body = new DockPanel { Margin = new Thickness(30, 4, 30, 26) };
            main.Children.Add(body);
            if (setupPage == SetupPage.Choose || setupPage == SetupPage.Remove) DrawChoices(body, installed);
            else DrawMiddle(body);
            win.Content = all;
        }

        void DrawChoices(DockPanel body, bool installed)
        {
            var go = new Button { Content = T(removing ? "أزل RestAura" : installed ? "حدّث" : "ثبّت"), Style = (Style)win.Resources["Primary"], MinWidth = 170, Padding = new Thickness(28, 12, 28, 12), FontSize = 17, HorizontalAlignment = HorizontalAlignment.Right };
            go.Click += (s, e) =>
            {
                setupError = null;
                if (removing) SetupWork(() => { Installer.Uninstall(setupDir, dropSettings); return true; }, () => { setupPage = SetupPage.Done; DrawSetup(); });
                else SetupWork(() => { Installer.Install(setupDir, wantDesktop, wantStart); return true; }, () => { SaveOptions(); setupPage = SetupPage.Done; DrawSetup(); });
            };
            DockPanel.SetDock(go, Dock.Bottom);
            body.Children.Add(go);
            var page = new StackPanel();
            body.Children.Add(page);
            PageHead(page, removing ? "إزالة RestAura" : installed ? "تحديث RestAura" : "تثبيت RestAura", removing ? "بينحذف البرنامج واختصاراته. نسخك الاحتياطية ما بينلمسوا." : "برامجك وإعداداتك وملفاتك قبل الفورمات وبعده، وتنظيف للجهاز.");
            if (setupError != null) page.Children.Add(new TextBlock { Text = T(setupError), Foreground = Brush(Options.Light ? "#B42318" : "#F87171"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 0, 4, 12) });
            var change = removing || installed ? null : Ghost("غيّر", () =>
            {
                var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = setupDir };
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                setupDir = Path.GetFileName(d.SelectedPath).Equals("RestAura", StringComparison.OrdinalIgnoreCase) ? d.SelectedPath : Path.Combine(d.SelectedPath, "RestAura");
                DrawSetup();
            });
            Row(page, "files", removing ? "مكانه على الجهاز" : "مكان التثبيت", "\u200E" + setupDir, change);
            if (removing)
            {
                SetupSwitch(page, "appsettings", "احذف إعداداتي كمان", "إذا تركته مطفي، بترجع إعداداتك لما تثبّته مرة تانية", dropSettings, v => dropSettings = v);
                return;
            }
            SetupSwitch(page, "windows", "اختصار على سطح المكتب", null, wantDesktop, v => wantDesktop = v);
            SetupSwitch(page, "first", "اختصار بقائمة ابدأ", null, wantStart, v => wantStart = v);
        }

        // Unlike the switches of the settings page, nothing is saved here.
        void SetupSwitch(Panel page, string icon, string title, string note, bool value, Action<bool> set)
        {
            var sw = new CheckBox { Style = (Style)win.Resources["Switch"], IsChecked = value };
            sw.Click += (s, e) => set(sw.IsChecked == true);
            Row(page, icon, title, note, sw);
        }

        void DrawMiddle(DockPanel body)
        {
            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 440 };
            body.Children.Add(middle);
            var done = setupPage == SetupPage.Done;
            var mark = done ? (FrameworkElement)Badge("check", true) : new Control { Template = (ControlTemplate)win.Resources["Mark"], Width = 76, Height = 76, Focusable = false };
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.Margin = new Thickness(0, 0, 0, 18);
            if (done) { mark.Width = mark.Height = 76; ((Border)mark).CornerRadius = new CornerRadius(38); }
            else
            {
                mark.RenderTransformOrigin = new Point(0.5, 0.5);
                var grow = new ScaleTransform(1, 1);
                mark.RenderTransform = grow;
                foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                    grow.BeginAnimation(p, new DoubleAnimation(1, 1.06, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            }
            middle.Children.Add(mark);
            middle.Children.Add(new TextBlock { Text = T(done ? (removing ? "انحذف RestAura" : "تم التثبيت") : removing ? "عم أحذف RestAura..." : updating ? "عم أركّب التحديث..." : "عم أثبّت..."), FontSize = 26, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center });
            middle.Children.Add(new TextBlock { Text = T(done ? (removing ? "شكراً إنك جرّبته." : "كلشي جاهز.") : updating ? "RestAura بيرجع يفتح لحاله." : "لحظات..."), Foreground = Brush("#A6AEBD"), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 20) });
            if (!done)
            {
                var progress = new ProgressBar { Height = 6, IsIndeterminate = true, Background = Brush("#2B3242"), BorderThickness = new Thickness(0) };
                progress.SetResourceReference(Control.ForegroundProperty, "Orange");
                middle.Children.Add(progress);
                return;
            }
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var end = Ghost("سكّر", () => win.Close());
            end.MinWidth = 110;
            end.Margin = new Thickness(5, 0, 5, 0);
            row.Children.Add(end);
            if (!removing)
            {
                var open = new Button { Content = T("افتح RestAura"), Style = (Style)win.Resources["Primary"], MinWidth = 150, Margin = new Thickness(5, 0, 5, 0) };
                open.Click += (s, e) => { Installer.Open(setupDir); win.Close(); };
                row.Children.Add(open);
            }
            middle.Children.Add(row);
        }

        void SetupWork(Func<bool> job, Action done)
        {
            var from = setupPage;
            setupBusy = true;
            setupPage = SetupPage.Work;
            DrawSetup();
            var t = new Thread(() =>
            {
                string error = null;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try { job(); }
                catch (UnauthorizedAccessException) { error = "ما قدرت أكتب بهالمجلد. جرّب غيره"; }
                catch (Exception ex) { error = ex.Message; }
                // Long enough to be seen as something that happened.
                if (error == null && sw.ElapsedMilliseconds < 900) Thread.Sleep(900 - (int)sw.ElapsedMilliseconds);
                win.Dispatcher.BeginInvoke((Action)(() =>
                {
                    setupBusy = false;
                    setupError = error;
                    if (error == null) { done(); return; }
                    if (updating)
                    {
                        // The old version is still there: nobody is left without the program.
                        Say("✗ " + T(error));
                        try { Installer.Open(setupDir); } catch (Exception) { }
                        win.Close();
                        return;
                    }
                    setupPage = from;
                    DrawSetup();
                }));
            });
            t.SetApartmentState(ApartmentState.STA);   // for the shortcuts
            t.IsBackground = true;
            t.Start();
        }
    }
}
