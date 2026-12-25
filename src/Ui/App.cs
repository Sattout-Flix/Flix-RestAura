using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

[assembly: AssemblyTitle("RestAura")]
[assembly: AssemblyProduct("RestAura")]
[assembly: AssemblyVersion("1.1.7.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace RestAura
{
    class Section
    {
        public string Key, Title, Icon, Hint;
        public Section(string k, string t, string i, string h) { Key = k; Title = t; Icon = i; Hint = h; }
    }

    public partial class App
    {
        static readonly Section[] Sections = {
            new Section("programs", "البرامج", "programs", "«تنصيب تلقائي» بينزل وبيتنصّب لحاله. «تنصيب يدوي» بينحفظ اسمه، وبعد الفورمات بتدوّر عليه بكبسة."),
            new Section("games", "الألعاب", "games", "بتنحفظ القائمة بس، وبعد الفورمات بتنزل من جديد عن طريق Steam وEpic. سجّل دخول فيهم قبل ما ترجّعها."),
            new Section("drivers", "التعريفات", "drivers", "تعريفات الشركات المنصّبة على جهازك. بترجع بدون نت."),
            new Section("windows", "إعدادات ويندوز", "windows", "الثيم، شريط المهام، الماوس، الكيبورد، الخلفية وخطة الطاقة. بدها إعادة تشغيل بعد الإرجاع."),
            new Section("appsettings", "إعدادات البرامج", "appsettings", "سكّر البرامج قبل النسخ والإرجاع، لأن الملفات المفتوحة ما بتنتسخ. الكاش ما بينحفظ."),
            new Section("saves", "سيفات الألعاب", "saves", "الأماكن المعروفة للسيفات. إذا لعبة بتحفظ جوّا مجلدها، شغّل الحفظ السحابي فيها."),
            new Section("files", "ملفاتي", "files", "مجلداتك الشخصية. عند الإرجاع ما بينكتب فوق ملف أحدث من النسخة."),
            new Section("wifi", "الواي فاي", "wifi", "تنبيه: كلمات سر الشبكات بتنكتب بملفات النسخة بشكل مقروء، فخلّي النسخة بمكان آمن."),
            new Section("browser", "المتصفح", "browser", "اختار شو بدك من كل متصفح: المفضلة، الإعدادات، أذونات المواقع، والإضافات. كلمات السر ما بتنحفظ."),
            new Section("more", "أشياء تانية", "more", "أدوات البرمجة، المهام المجدولة، إعدادات الأجهزة، والبرامج الافتراضية."),
            new Section("accounts", "حساباتك", "accounts", "تسجيل الدخول ما بينتقل بين ويندوز وويندوز لأنه مشفّر. هاي قائمة بالأشياء اللي بدها دخول. شغّل المزامنة قبل الفورمات.") };

        Window win;
        List<Item> items = new List<Item>();
        List<Item> gone = new List<Item>();   // taken out of the lists by the user
        string restoreDir;          // null = backup mode
        string section = "home";
        bool busy;
        ICollectionView view;
        int sortMode;
        bool showAuto;
        Vault vault;                // password of the open backup, when it has one
        string resumeDir;

        T Find<T>(string name) where T : class { return win.FindName(name) as T; }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run(args);
                if (args.Length > 1 && args[0] == "--simulate") return Simulate.Run(args[1]);
                if (args.Length > 1 && args[0] == "--sandbox") Sandbox.Start(args[1]);
                // --pickers keeps the real Windows folder dialog, to try that too.
                if (args.Contains("--pickers")) Sandbox.Target = null;
                if (args.Contains("--downloads")) Sandbox.Downloads = true;
                var part = Array.IndexOf(args, "--partsize");
                if (part > 0 && Paths.TestRoot != null) Safety.PartLimit = long.Parse(args[part + 1]) << 10;
                if (args.Length > 0 && args[0] == "--auto") return AutoBackup();
                if (IsSetup(args)) return RunSetup(args);
                if (args.Contains("--releases") && Paths.TestRoot != null) Updates.From = After(args, "--releases");
                LoadOptions();
                if (args.Contains("--light")) Engine.Options.Light = true;
                if (args.Contains("--en") || args.Contains("--ar")) { Lang.English = args.Contains("--en"); Engine.Options.Language = Lang.Code; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var self = new App();
                self.Build();
                var here = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (args.Length > 1 && args[0] == "--shot") return self.Shoot(args[1]);
                if (args.Length > 1 && args[0] == "--resume") self.resumeDir = args[1];
                // --hidden (sandbox only) keeps the window off screen, so trying buttons does not get in the way.
                if (args.Contains("--hidden") && Paths.TestRoot != null)
                {
                    self.win.WindowStartupLocation = WindowStartupLocation.Manual;
                    self.win.Left = -20000; self.win.Top = 0;
                    self.win.ShowActivated = false; self.win.ShowInTaskbar = false;
                    Snapshots(app);
                }
                // Not Loaded: that comes before the window is on screen, and the guide would open over nothing.
                self.win.ContentRendered += (s, e) =>
                {
                    Updates.Running();
                    self.WatchUpdates();
                    if (self.resumeDir != null) self.ContinueRestore();
                    else if (File.Exists(Path.Combine(here, Manifest.FileName))) self.LoadBackup(here);
                    else { self.News(); self.Guide(); self.Scan(); }
                };
                app.Run(self.win);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "RestAura");
                return 1;
            }
        }

        void Build()
        {
            using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("UI.xaml"), System.Text.Encoding.UTF8))
                win = (Window)XamlReader.Parse(Lang.Xaml(Themed(s.ReadToEnd()))
                    .Replace("__FLOW__", Lang.Direction).Replace("__BACK__", Lang.English ? "RightToLeft" : "LeftToRight").Replace("__SIDE__", "Left"));
            win.Resources["SwatchLine"] = Brush("#F4F6FA");
            foreach (var clock in moving) clock.Controller.Remove();   // those of the window before this one
            moving.Clear();
            beamClock = null;
            win.Activated += (s, e) => Live();
            win.Deactivated += (s, e) => Live();
            win.StateChanged += (s, e) => Live();
            ApplyAccent();
            ring = null;
            toolButtons.Clear();
            swatches.Clear();

            win.MinHeight = Math.Min(win.MinHeight, SystemParameters.WorkArea.Height);
            win.Height = Math.Min(win.Height, SystemParameters.WorkArea.Height);
            win.Width = Math.Min(win.Width, SystemParameters.WorkArea.Width);
            var nav = Find<StackPanel>("Nav");
            AddNav(nav, "home", "الرئيسية", true);
            foreach (var s in Sections) AddNav(nav, s.Key, s.Title, false);
            AddNav(nav, "clean", "تنظيف", false);
            AddNav(nav, "guard", "فحص الحماية", false);
            AddNav(nav, "tools", "أدوات", false);
            AddNav(nav, "options", "الإعدادات", false);
            AddNav(nav, "about", "حول", false);
            Find<TextBlock>("Version").Text = VersionText;
            Find<Image>("FlixLogo").Source = Asset("flix.png");
            Find<Button>("BtnFlix").Click += (s, e) => Navigate("about");
            BuildPages();
            DrawUpdate();
            var sort = Find<ComboBox>("Sort");
            foreach (var name in new[] { "الترتيب العادي", "حسب الاسم", "حسب الحجم", "حسب النوع", "حسب القرص" }) sort.Items.Add(T(name));
            sort.SelectedIndex = sortMode;
            sort.SelectionChanged += (s, e) =>
            {
                sortMode = sort.SelectedIndex;
                SortView(sortMode);
            };

            Find<Button>("BtnClose").Click += (s, e) => win.Close();
            Find<Button>("BtnMin").Click += (s, e) => win.WindowState = WindowState.Minimized;
            Find<Button>("BtnModeBackup").Click += (s, e) => { if (!busy) Scan(); };
            Find<Button>("BtnRescan").Click += (s, e) => { if (!busy) Scan(); };
            Find<Button>("BtnModeRestore").Click += (s, e) => { if (!busy) PickBackup(); };
            Find<Button>("BtnGo").Click += (s, e) => Go();
            Find<Button>("BtnPause").Click += (s, e) =>
            {
                Safety.Paused = !Safety.Paused;
                Find<Button>("BtnPause").Content = T(Safety.Paused ? "كمّل" : "إيقاف مؤقت");
                if (Safety.Paused) Status("بيوقف بعد العنصر الحالي...");
            };
            Find<Button>("BtnStop").Click += (s, e) => { Safety.Paused = false; Util.Stop(); Status("عم وقّف..."); };
            Find<Button>("BtnAll").Click += (s, e) => SelectShown(true);
            Find<Button>("BtnNone").Click += (s, e) => SelectShown(false);
            Find<TextBox>("Search").TextChanged += (s, e) =>
            {
                Find<TextBlock>("SearchHint").Visibility = Find<TextBox>("Search").Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
                if (view != null) view.Refresh();
            };
            Find<Button>("BtnUpdate").Click += (s, e) => UpdateBackup();
            Find<Button>("BtnVerify").Click += (s, e) => VerifyBackup();
            Find<Button>("BtnReport").Click += (s, e) => OpenReport();
            Find<Button>("BtnQuick").Click += (s, e) => Preset("programs", "drivers", "wifi");
            Find<Button>("BtnFull").Click += (s, e) => Preset("programs", "games", "drivers", "windows", "appsettings", "saves", "files", "wifi", "browser", "more");
            Find<Button>("BtnCustom").Click += (s, e) => Preset();
            Find<Button>("BtnAddFolder").Click += (s, e) => AddFolder();
            Find<Button>("BtnRetry").Click += (s, e) => Retry();
            Find<ListBox>("List").AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(RowClick));
            WireList(Find<ListBox>("List"));
            Find<ListBox>("List").MouseRightButtonUp += (s, e) =>
            {
                var element = e.OriginalSource as FrameworkElement;
                var item = element == null ? null : element.DataContext as Item;
                if (item != null && item.Section != "old") Details(item);
            };
            var picks = Find<Popup>("PickMenu");
            Find<Button>("BtnPick").Click += (s, e) => picks.IsOpen = true;
            picks.Child.AddHandler(ButtonBase.ClickEvent, (RoutedEventHandler)((s, e) => picks.IsOpen = false));
            Find<Button>("BtnEssential").Click += (s, e) => SelectEssential();
            Find<Button>("BtnAuto").Click += (s, e) => { showAuto = !showAuto; Refresh(); };
            Find<Button>("BtnView").Click += (s, e) =>
            {
                if (!Options.Tiles.Remove(section)) Options.Tiles.Add(section);
                SaveOptions();
                Refresh();
            };
            Find<Button>("BtnBack").Click += (s, e) => BringBack();
            Find<Button>("BtnToClean").Click += (s, e) => Show("clean");
            // The menu stays on "clean" while the leftovers are open.
            foreach (var rb in NavButtons().Where(r => (string)r.Tag == "clean")) rb.Click += (s, e) => { if (section != "clean") Show("clean"); };
            ApplyZoom();
            ApplyFont();
            RoundCorners();
            win.PreviewKeyDown += OnKey;
            Find<Button>("BtnWizard").Click += (s, e) => Wizard();
            Find<TextBox>("FindAll").TextChanged += (s, e) =>
            {
                var q = Find<TextBox>("FindAll").Text.Trim();
                Find<TextBlock>("FindHint").Visibility = q.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
                if (q.Length > 0 && section != "search") { section = "search"; foreach (var rb in NavButtons()) rb.IsChecked = false; }
                else if (q.Length == 0 && section == "search") { Navigate("home"); return; }
                Refresh();
            };
            var self = win;
            win.Closing += (s, e) =>
            {
                if (!busy || self != win || ending) return;
                if (!Ask("العملية لسا شغالة. بدك توقّفها وتسكّر؟")) e.Cancel = true;
                else Util.Stop();
            };
            Refresh();
        }

        // Draws the window again, in the language and the theme that were just chosen, and stays where it was.
        bool drawAgain;
        void Rebuild()
        {
            if (busy) { drawAgain = true; return; }
            drawAgain = false;
            var old = win;
            var page = section == "search" ? "home" : section;
            var installers = Find<CheckBox>("WithInstallers").IsChecked;
            var locked = Find<CheckBox>("WithLock").IsChecked;
            var scrolled = optionsPage.VerticalOffset;
            section = "home";
            view = null;
            Build();
            win.WindowStartupLocation = WindowStartupLocation.Manual;
            var at = old.WindowState == WindowState.Normal ? Place(old) : old.RestoreBounds;
            win.Left = at.Left; win.Top = at.Top; win.Width = at.Width; win.Height = at.Height;
            win.ShowInTaskbar = old.ShowInTaskbar;
            win.ShowActivated = old.ShowActivated;
            if (old.WindowState == WindowState.Maximized) win.WindowState = WindowState.Maximized;
            Find<CheckBox>("WithInstallers").IsChecked = installers;
            Find<CheckBox>("WithLock").IsChecked = locked;
            Status(said);
            Navigate(page == "old" ? "clean" : page);
            if (page == "old") Show("old");
            Application.Current.MainWindow = win;
            win.Show();
            optionsPage.ScrollToVerticalOffset(scrolled);
            old.Close();
        }

        void AddNav(StackPanel nav, string key, string title, bool check)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Lines.Draw(key, 20);
            icon.Margin = new Thickness(0, 0, 12, 0);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = T(title), VerticalAlignment = VerticalAlignment.Center });
            var rb = new RadioButton { Content = row, Style = (Style)win.Resources["Nav"], IsChecked = check, Tag = key, GroupName = "nav" };
            Action off = () => { icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding("Foreground") { Source = rb }); icon.Opacity = 0.8; };
            Action on = () => { icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent"); icon.Opacity = 1; };
            if (check) on(); else off();
            rb.Checked += (s, e) => { on(); Show(key); };
            rb.Unchecked += (s, e) => off();
            nav.Children.Add(rb);
        }

        static Brush Brush(string hex) { return (Brush)new BrushConverter().ConvertFromString(Themed(hex)); }

        void Navigate(string key)
        {
            foreach (var rb in NavButtons())
                if ((string)rb.Tag == key) rb.IsChecked = true;
        }

        void Show(string key)
        {
            section = key;
            Find<TextBox>("Search").Text = "";
            Find<TextBox>("FindAll").Text = "";
            Refresh();
            var page = key == "tools" ? (FrameworkElement)toolsPage : key == "options" ? optionsPage : key == "about" ? aboutPage : key == "clean" ? cleanPage : key == "guard" ? guardPage
                : key == "home" ? (FrameworkElement)Find<ScrollViewer>("HomePage") : Find<Grid>("ListPage");
            Enter(page);
            if (key == "guard") LookAtGuard();
        }

        // ---------- rendering ----------
        void Refresh()
        {
            var s = section == "old" ? new Section("old", "بقايا أشياء انحذفت من زمان", "", "هاد تخمين من الأسماء، فما علّمت إلا الاختصارات المكسورة. علّم اللي بتعرف إنك حذفته، واترك اللي مو متأكد منه.")
                : section == "search" ? new Section("search", "نتائج البحث", "", "من كل الأقسام. دبل كليك على أي سطر للتفاصيل.")
                : Sections.FirstOrDefault(x => x.Key == section);
            var extra = section == "guard" || section == "clean" || section == "tools" || section == "options" || section == "about";
            Find<TextBlock>("PageTitle").Text = T(section == "guard" ? "فحص الحماية" : section == "clean" ? "تنظيف" : section == "tools" ? "أدوات" : section == "options" ? "الإعدادات" : section == "about" ? "حول" : s == null ? "الرئيسية" : s.Title);
            toolsPage.Visibility = section == "tools" ? Visibility.Visible : Visibility.Collapsed;
            cleanPage.Visibility = section == "clean" ? Visibility.Visible : Visibility.Collapsed;
            guardPage.Visibility = section == "guard" ? Visibility.Visible : Visibility.Collapsed;
            aboutPage.Visibility = section == "about" ? Visibility.Visible : Visibility.Collapsed;
            optionsPage.Visibility = section == "options" ? Visibility.Visible : Visibility.Collapsed;
            Find<ScrollViewer>("HomePage").Visibility = s == null && !extra ? Visibility.Visible : Visibility.Collapsed;
            Find<Grid>("ListPage").Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
            if (s == null) { if (!extra) BuildHome(); }
            else
            {
                Find<TextBlock>("SectionTitle").Text = T(s.Title);
                Find<TextBlock>("SectionHint").Text = T(s.Hint);
                var all = Find<TextBox>("FindAll").Text.Trim();
                var list = items.Where(i => s.Key == "search" ? i.ShowName.IndexOf(all, StringComparison.OrdinalIgnoreCase) >= 0 : i.Section == s.Key).ToList();
                if (s.Key == "old") list = old.ToList();
                foreach (var i in list) SetAction(i);
                // OrderBy keeps the scan order among equals.
                if (s.Key != "old") list = list.OrderBy(Familiar.Rank).ToList();
                var tucked = list.Count(Familiar.Hidden);
                var more = Find<Button>("BtnAuto");
                more.Visibility = tucked > 0 && s.Key != "search" ? Visibility.Visible : Visibility.Collapsed;
                more.Content = showAuto ? T("خبّي التابعة") : "+" + tucked + " " + T("تابعة");
                var back = Find<Button>("BtnBack");
                var count = gone.Count(i => s.Key == "search" || i.Section == s.Key);
                back.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
                back.Content = T("رجّع المحذوف (" + count + ")");
                view = new ListCollectionView(list);
                view.Filter = o =>
                {
                    var q = Find<TextBox>("Search").Text.Trim();
                    if (q.Length > 0) return ((Item)o).ShowName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    return showAuto || s.Key == "search" || !Familiar.Hidden((Item)o);
                };
                SortView(sortMode);
                ShowAs(s.Key);
                Find<ListBox>("List").ItemsSource = view;
            }
            Find<Button>("BtnToClean").Visibility = section == "old" ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BtnEssential").Visibility = section == "old" ? Visibility.Collapsed : Visibility.Visible;
            Find<Button>("BtnGo").Content = T(section == "old" ? "امسح المحدد" : restoreDir == null ? "اعمل النسخة" : "رجّع المحدد");
            Find<StackPanel>("LockOption").Visibility = Find<StackPanel>("InstallerOption").Visibility = restoreDir == null && section != "old" ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BtnAddFolder").Visibility = section == "files" && restoreDir == null ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BtnRetry").Visibility = !busy && items.Any(i => i.Status.StartsWith("✗") && i.Get("ok") != "0") && restoreDir != null && section != "old" ? Visibility.Visible : Visibility.Collapsed;
            UpdateSummary();
            ShowBar();
            Live();
        }

        // What is selected only matters beside the lists. While something runs, its progress shows everywhere.
        void ShowBar()
        {
            var quiet = section == "guard" || section == "clean" || section == "tools" || section == "options" || section == "about";
            Find<Border>("ActionBar").Visibility = quiet && !busy ? Visibility.Collapsed : Visibility.Visible;
        }

        void SetAction(Item i)
        {
            var backup = restoreDir == null;
            if (i.Kind == "account") i.ActionText = "افتح";
            else if (i.Kind == "manual" && backup) i.ActionText = i.Get("setup") == null ? "أضف ملف تنصيب" : "غيّر الملف";
            else if (i.Kind == "manual") i.ActionText = i.Get("rel") != null ? null : (Report.IsWeb(i.Get("url")) ? "الموقع الرسمي" : "دوّر عليه");
            else if (i.Kind == "extension" && !backup) i.ActionText = "افتح صفحتها";
            else if (i.Kind == "winget" && !backup) i.ActionText = i.Get("location") == null ? "المكان" : i.Get("location");
            else if (i.Get("custom") == "1" && backup) i.ActionText = "شيل";
            else if (i.Kind == "folder" && backup) i.ActionText = "تصفّح";
            else if (i.Kind == "folder" && i.Get("rel") != null) i.ActionText = "ملفات منه";
            else i.ActionText = null;
            if (i.Section == "old") i.ActionText = i.Kind == "oldkey" ? null : "افتح المجلد";
            i.ActionText = T(i.ActionText);
            i.DropText = T(backup || i.Section == "old" ? Wipe.Short(i) : "شيله من القائمة بس");
        }
        void UpdateSummary()
        {
            var chosen = (section == "old" ? old : items).Where(i => i.Selected && i.Section != "accounts").ToList();
            var bytes = chosen.Where(i => i.Section != "games" && i.Size > 0).Sum(i => i.Size);
            if (section == "home") { BuildTiles(); BuildChart(); }
            Find<TextBlock>("Summary").Text = T("محدد " + chosen.Count + " عنصر") + (bytes > 0 ? " · " + Util.Human(bytes) : "");
            Find<Button>("BtnGo").IsEnabled = !busy && chosen.Count > 0;
        }

        void Watch(IEnumerable<Item> list)
        {
            foreach (var i in list)
                i.PropertyChanged += (s, e) => { if (e.PropertyName == "Selected" || e.PropertyName == "Size") Later(UpdateSummary); };
        }

        bool pending;
        void Later(Action a)
        {
            if (pending) return;
            pending = true;
            win.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() => { pending = false; a(); }));
        }

        void SelectShown(bool on)
        {
            if (view == null) return;
            foreach (Item i in view) i.Selected = on;
        }

        void RowClick(object sender, RoutedEventArgs e)
        {
            var b = e.OriginalSource as Button;
            if (b == null) return;
            var i = b.DataContext as Item;
            if (i == null) return;
            if (i.Section == "old") { if ((string)b.Tag == "drop") CleanOld(new List<Item> { i }); else OpenOld(i); return; }
            if ((string)b.Tag == "star") { ToggleStar(i); return; }
            if ((string)b.Tag == "drop") { AskRemove(i); return; }
            if ((string)b.Tag == "more") { Details(i); return; }
            if (i.Kind == "account")
            {
                var target = i.Get("open");
                // Only the targets the scanner itself writes, never an arbitrary path from a backup file.
                var allowed = new[] { "chrome.exe", "msedge.exe", "firefox.exe", "steam://open/main", "com.epicgames.launcher://store", "discord://", "uplay://", "whatsapp://", "spotify://", "tg://" };
                if (!string.IsNullOrEmpty(target) && allowed.Contains(target)) Util.Open(target);
                else Say("افتحه من قائمة ابدأ: " + i.Name);
            }
            else if (i.Get("custom") == "1")
            {
                var prefs = Prefs.Load();
                prefs.Folders.RemoveAll(f => Paths.Tokenize(f) == i.Get("path"));
                prefs.Save();
                items.Remove(i);
                Refresh();
            }
            else if (i.Kind == "extension")
            {
                var url = i.Get("url");
                if (Report.IsWeb(url) && (url.StartsWith("https://chromewebstore.google.com/") || url.StartsWith("https://microsoftedge.microsoft.com/"))) Util.Open(url);
            }
            else if (i.Kind == "winget")
            {
                var to = PickFolder("وين يتنصّب " + i.Name + "؟ (بعض البرامج ما بتقبل تغيير المكان)");
                if (to != null) i.Data["location"] = to; else i.Data.Remove("location");
                Refresh();
            }
            else if (i.Kind == "folder" && restoreDir == null) BrowseFolder(i);
            else if (i.Kind == "folder") TakeFiles(i);
            else if (restoreDir == null) AttachSetup(i);
            else if (Report.IsWeb(i.Get("url"))) Util.Open(i.Get("url"));
            else Util.Open("https://www.bing.com/search?q=" + Uri.EscapeDataString(i.Name + " download"));
        }

        // ---------- work ----------
        void SetBusy(bool on)
        {
            busy = on;
            Safety.Paused = false;
            Find<Button>("BtnPause").Content = T("إيقاف مؤقت");
            Find<Button>("BtnPause").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BtnStop").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            Find<ProgressBar>("Progress").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            foreach (var n in new[] { "BtnModeBackup", "BtnModeRestore", "BtnRescan", "BtnAll", "BtnNone", "BtnUpdate", "BtnVerify",
                                      "BtnReport", "BtnQuick", "BtnFull", "BtnCustom", "BtnAddFolder", "BtnRetry", "BtnEssential", "BtnBack" })
                Find<Button>(n).IsEnabled = !on;
            Find<CheckBox>("WithInstallers").IsEnabled = !on;
            Find<CheckBox>("WithLock").IsEnabled = !on;
            foreach (var b in toolButtons) b.IsEnabled = !on;
            ShowBar();
            UpdateSummary();
        }

        string said = "";   // as it is in the code, so it can be shown again in the other language
        void Status(string text)
        {
            said = text;
            Find<TextBlock>("Log").Text = T(text);
        }

        void Log(string s)
        {
            win.Dispatcher.BeginInvoke((Action)(() =>
            {
                Status(s);
                if (scanning) Find<TextBlock>("OvSub").Text = T(s);
            }));
        }
        bool scanning;

        void Background(Action work, Action done)
        {
            var t = new Thread(() =>
            {
                Exception error = null;
                try { work(); }
                catch (Exception ex) { error = ex; }
                win.Dispatcher.BeginInvoke((Action)(() =>
                {
                    Find<ProgressBar>("Progress").IsIndeterminate = false;
                    SetBusy(false);
                    scanning = false;
                    HideOverlay();
                    if (error != null) { Status(error.Message); Say("⚠ " + error.Message); }
                    else done();
                    Refresh();
                    if (drawAgain) Rebuild();
                }));
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        void Scan()
        {
            restoreDir = null;
            items = new List<Item>();
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Refresh();
            scanning = true;
            Overlay("عم أفحص جهازك", "لحظات...");
            List<Item> found = null;
            Background(() => found = Scanner.ScanAll(Log), () =>
            {
                gone = found.Where(i => Options.Removed.Contains(i.Key)).ToList();
                items = found.Except(gone).ToList();
                ApplyMarks(items);
                Watch(items);
                Status("خلص الفحص.");
                MeasureFolders(items);
            });
        }

        // Folder sizes can take a while, so they fill in after the list is shown.
        void MeasureFolders(List<Item> list)
        {
            var t = new Thread(() =>
            {
                foreach (var i in list.Where(x => x.Kind == "folder").ToList())
                {
                    if (items != list) return;
                    try { var size = Util.DirSize(Paths.Expand(i.Get("path"))); win.Dispatcher.BeginInvoke((Action)(() => i.Size = size)); }
                    catch (Exception) { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        static string PickFolder(string description)
        {
            // In the sandbox the Windows picker is skipped: everything goes to one folder there.
            if (Sandbox.Target != null) return Sandbox.Pick(description);
            var d = new WinForms.FolderBrowserDialog { Description = T(description), ShowNewFolderButton = true };
            return d.ShowDialog() == WinForms.DialogResult.OK ? d.SelectedPath : null;
        }

        // Returns null when the user closes the box.
        string AskPassword(string title, bool confirm)
        {
            var panel = new StackPanel { Margin = new Thickness(24, 8, 24, 24) };
            panel.Children.Add(new TextBlock { Text = T(title), Foreground = Brush("#F4F6FA"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var first = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), FlowDirection = FlowDirection.LeftToRight };
            var second = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 8, 0, 0) };
            panel.Children.Add(first);
            if (confirm) panel.Children.Add(second);
            var ok = new Button { Content = T("تمام"), IsDefault = true, Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 14, 0, 0) };
            panel.Children.Add(ok);
            var box = Dialog("كلمة السر", 420, 0, panel);
            ok.Click += (s, e) =>
            {
                if (first.Password.Length < 4) Message("كلمة السر لازم 4 أحرف على الأقل", "warn", box, 0, "تمام");
                else if (confirm && first.Password != second.Password) Message("الكلمتين مو متل بعض", "warn", box, 0, "تمام");
                else box.DialogResult = true;
            };
            first.Loaded += (s, e) => first.Focus();
            return box.ShowDialog() == true ? first.Password : null;
        }

        Vault Unlock(string locked)
        {
            while (true)
            {
                var p = AskPassword("النسخة مقفولة. اكتب كلمة السر:", false);
                if (p == null) return null;
                var v = Vault.Open(p, locked);
                if (v != null) return v;
                Say("كلمة السر غلط.");
            }
        }

        void PickBackup()
        {
            var dir = PickFolder("اختار مجلد النسخة (RestAura-Backup-...)");
            if (dir != null) LoadBackup(dir);
        }

        bool LoadBackup(string dir)
        {
            try
            {
                var m = Manifest.Load(dir);
                Vault opened = null;
                if (m.Lock != null && (opened = Unlock(m.Lock)) == null) return false;
                if (m.Incomplete) Say("⚠ هالنسخة ما خلصت. اللي فيها بيرجع، بس في أشياء ناقصة.");
                vault = opened;
                restoreDir = dir;
                items = m.Items;
                gone = new List<Item>();
                Familiar.Mark(items, false);
                foreach (var i in items)
                {
                    i.Status = i.Get("ok") == "0" ? "✗ ما انحفظ" : "";
                    i.Selected = i.Get("ok") == "1";
                }
                ApplyMarks(items);
                Watch(items);
                Status("نسخة من " + m.Created + " · " + m.Computer + (vault != null ? " · مقفولة" : ""));
                Navigate("home");
                Refresh();
                return true;
            }
            catch (Exception ex) { Say("ما قدرت أفتح النسخة: " + ex.Message); return false; }
        }

        void ContinueRestore()
        {
            var dir = resumeDir;
            var pending = Resume.Load(dir);
            if (pending.Count == 0 || !File.Exists(Path.Combine(dir, Manifest.FileName)))
            {
                Say("ما لقيت الإرجاع اللي ما خلص. إذا النسخة على هارد خارجي، وصّله وافتح RestAura.exe من مجلدها.");
                Scan();
                return;
            }
            if (!LoadBackup(dir)) return;
            foreach (var i in items) i.Selected = pending.Contains(i.Key);
            Refresh();
            if (Ask("في إرجاع ما خلص، باقي " + pending.Count + " عنصر. بدك تكمّل؟")) RunRestore();
            else Resume.Clear(dir);
        }

        void Preset(params string[] sections)
        {
            foreach (var i in items.Where(x => x.Section != "accounts"))
                i.Selected = !(restoreDir == null && i.Get("auto") != null) && sections.Contains(i.Section) && (restoreDir == null || i.Get("ok") == "1");
            Refresh();
        }

        void AddFolder()
        {
            var path = PickFolder("اختار مجلد بدك ينحفظ");
            if (path == null) return;
            if (path.TrimEnd('\\').Length <= 2 || path.StartsWith(@"\\")) { Say("اختار مجلد جوّا قرص، مو القرص كله ولا مجلد على الشبكة."); return; }
            var it = Prefs.CustomFolder(path);
            if (items.Any(i => i.Key == it.Key)) return;
            var prefs = Prefs.Load();
            prefs.Folders.Add(path);
            prefs.Save();
            items.Add(it);
            Watch(new[] { it });
            Refresh();
            MeasureFolders(items);
        }

        void AttachSetup(Item i)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("ملف تنصيب " + i.Name), Filter = T("ملفات التنصيب") + "|*.exe;*.msi;*.msix;*.msixbundle" };
            if (d.ShowDialog(win) != true) return;
            i.Data["setup"] = d.FileName;
            var prefs = Prefs.Load();
            prefs.Setups[i.Name] = d.FileName;
            prefs.Save();
            i.Info = "ملف التنصيب مربوط · " + Path.GetFileName(d.FileName);
            i.Selected = true;
            Refresh();
        }

        void Retry()
        {
            var failed = items.Where(i => i.Status.StartsWith("✗") && i.Get("ok") != "0").ToList();
            foreach (var i in items.Where(x => x.Section != "accounts")) i.Selected = failed.Contains(i);
            Refresh();
            RunRestore();
        }

        void OpenReport()
        {
            var dir = restoreDir ?? PickFolder("اختار مجلد النسخة");
            if (dir == null) return;
            try
            {
                var file = Path.Combine(dir, Report.FileName);
                if (!File.Exists(file)) Report.Write(dir, Manifest.Load(dir));
                Util.Open(file);
            }
            catch (Exception ex) { Say("ما قدرت أعمل التقرير: " + ex.Message); }
        }

        Action<int, int, string> ProgressSink()
        {
            var bar = Find<ProgressBar>("Progress");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            return (n, total, name) => win.Dispatcher.BeginInvoke((Action)(() =>
            {
                bar.Maximum = Math.Max(1, total);
                bar.Value = n;
                var left = n > 2 ? (int)Math.Ceiling(watch.Elapsed.TotalMinutes / n * (total - n)) : 0;
                OverlayItem(n, total, name, left);
                if (name.Length > 0) Find<TextBlock>("Log").Text = (n + 1) + " / " + total + " · " + T(name) + (left > 0 ? " · " + T("باقي تقريباً " + left + " دقيقة") : "");
            }));
        }

        static string Short(List<string> problems)
        {
            return string.Join("\n", problems.Take(12)) + (problems.Count > 12 ? "\n... و" + (problems.Count - 12) + " غيرهم" : "");
        }

        void VerifyBackup()
        {
            var dir = restoreDir ?? PickFolder("اختار مجلد النسخة اللي بدك تفحصها");
            if (dir == null) return;
            Vault v;
            try
            {
                var m = Manifest.Load(dir);
                v = m.Lock == null ? null : (dir == restoreDir ? vault : Unlock(m.Lock));
                if (m.Lock != null && v == null) return;
            }
            catch (Exception ex) { Say("ما قدرت أفتح النسخة: " + ex.Message); return; }
            Util.Cancel = false;
            SetBusy(true);
            var progress = ProgressSink();
            List<string> problems = null;
            Background(() => problems = Engine.Verify(dir, v, progress), () =>
            {
                if (problems.Count == 0) { Options.Verified = dir; SaveOptions(); }
                Status("خلص فحص النسخة.");
                Say(problems.Count == 0 ? "✓ النسخة سليمة." : "⚠ في " + problems.Count + " مشكلة:\n\n" + Short(problems));
            });
        }

        void Go()
        {
            if (busy) return;
            if (section == "old") CleanOld(old.Where(i => i.Selected).ToList());
            else if (restoreDir == null) RunBackup(null);
            else if (Ask("الوقت التقريبي: " + Safety.Minutes(items.Where(i => i.Selected && i.Section != "accounts")) + " دقيقة.\nرح ينرجع " + items.Count(i => i.Selected && i.Section != "accounts") + " عنصر على هالجهاز. سكّر البرامج المفتوحة.\nبدك تبلّش؟")) RunRestore();
        }

        void UpdateBackup()
        {
            if (busy) return;
            if (restoreDir != null || items.Count == 0) { Say("اكبس «قبل الفورمات» وخلّي الفحص يخلص، وبعدين حدّث النسخة."); return; }
            var dir = PickFolder("اختار مجلد النسخة القديمة (RestAura-Backup-...)");
            if (dir != null) RunBackup(dir);
        }

        // Writes 64 MB to the target to see how fast it is. Returns bytes per second, or 0.
        static double Speed(string dir)
        {
            var file = Path.Combine(dir, "restaura-speed.tmp");
            try
            {
                var block = new byte[1 << 20];
                new Random().NextBytes(block);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                using (var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                    for (var n = 0; n < 64; n++) f.Write(block, 0, block.Length);
                return (64 << 20) / Math.Max(0.05, watch.Elapsed.TotalSeconds);
            }
            catch (Exception) { return 0; }
            finally { try { File.Delete(file); } catch (Exception) { } }
        }

        void RunBackup(string updateDir)
        {
            var chosen = items.Where(i => i.Selected && i.Section != "accounts").ToList();
            if (chosen.Count == 0) return;
            if (!CheckOpenApps(chosen)) return;
            var opt = new BackupOptions { Installers = Find<CheckBox>("WithInstallers").IsChecked == true, UpdateDir = updateDir, Compress = Options.Compress };
            string locked = null;
            if (updateDir != null)
            {
                try { locked = Manifest.Load(updateDir).Lock; }
                catch (Exception ex) { Say("ما قدرت أفتح النسخة: " + ex.Message); return; }
            }
            else
            {
                opt.Parent = PickFolder("وين بدك تنحفظ النسخة؟ الأضمن هارد خارجي أو فلاشة.");
                if (opt.Parent == null) return;
            }

            var target = updateDir ?? opt.Parent;
            var need = chosen.Where(i => i.Section != "games" && i.Size > 0).Sum(i => i.Size);
            var root = Path.GetPathRoot(target);
            var text = "الحجم: " + Util.Human(need) + (opt.Installers ? " + ملفات التنصيب (حجمها بيبين وقت التنزيل)" : "") + "\n";
            if (!root.StartsWith(@"\\"))
            {
                var free = new DriveInfo(root).AvailableFreeSpace;
                text += "الفاضي: " + Util.Human(free) + "\n";
                if (need > free && updateDir == null) text += "⚠ المساحة ما بتكفي.\n";
            }
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            var speed = Speed(target);
            Mouse.OverrideCursor = null;
            if (speed > 0) text += "الوقت التقريبي للملفات: " + Math.Max(1, (int)Math.Ceiling(need / speed / 60)) + " دقيقة أو أكتر\n";
            if (root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase))
                text += "\n⚠ هاد المكان على قرص الويندوز، والفورمات رح يمسحه.\n";
            if (chosen.Any(i => i.Size < 0 && i.Kind == "folder")) text += "\n⚠ لسا عم أحسب حجم بعض المجلدات.\n";
            if (!Ask(text + "\nبدك تكمّل؟")) return;

            if (locked != null)
            {
                opt.Vault = Unlock(locked);
                if (opt.Vault == null) return;
            }
            else if (updateDir == null && Find<CheckBox>("WithLock").IsChecked == true)
            {
                var p = AskPassword("اختار كلمة سر للنسخة. إذا نسيتها ما في أي طريقة ترجّع الملفات.", true);
                if (p == null) return;
                opt.Vault = Vault.Create(p);
            }

            Util.Cancel = false;
            SetBusy(true);
            var progress = ProgressSink();
            Overlay("عم أعمل النسخة", "");
            var list = items;
            Options.Selection = chosen.Select(i => i.Key).ToList();
            Options.LastBackup = updateDir ?? Options.LastBackup;
            SaveOptions();
            var copy = Options.SecondCopy;
            BackupResult result = null;
            List<string> problems = null;
            Background(() =>
            {
                result = Engine.Backup(list, opt, progress);
                // Read everything back before calling the backup ready.
                if (!Util.Cancel) problems = Engine.Verify(result.Dir, opt.Vault, progress);
                if (!Util.Cancel) { Log("عم أعمل النسخة التانية..."); CopyTo(result.Dir, copy, result); }
            }, () =>
            {
                var all = result.Problems.Concat((problems ?? new List<string>())
                    .Where(p => !result.Problems.Any(r => r.StartsWith(p.Split(':')[0] + ":")))).Distinct().ToList();
                var msg = Util.Cancel ? "توقّفت العملية. النسخة مو كاملة."
                    : all.Count == 0 ? "✓ النسخة انفحصت وكل المحدد جوّاتها. جاهز تفرمت."
                    : "⚠ لا تفرمت لسا. في " + all.Count + " مشكلة:\n\n" + Short(all);
                Status(result.Dir);
                Options.LastBackup = result.Dir;
                var good = !Util.Cancel && all.Count == 0;
                if (good) Options.Verified = result.Dir;
                SaveOptions();
                Finished();
                var folder = result.Dir;
                Finish(good, good ? "النسخة جاهزة" : "النسخة بدها انتباه", msg.Split('\n')[0],
                    (all.Count > 0 ? Short(all) + "\n\n" : "") + "النسخة هون:\n" + folder + "\nبعد الفورمات افتح RestAura.exe من جوّاها.",
                    Tuple.Create("افتح المجلد", (Action)(() => Util.Open(folder))));
                if (!Util.Cancel) Prune(result.Dir);
                if (!Util.Cancel && all.Count == 0 && Options.Shutdown) ShutdownSoon();
            });
        }

        void RunRestore()
        {
            var chosen = items.Where(i => i.Selected && i.Section != "accounts").ToList();
            if (chosen.Count == 0) return;
            Util.Cancel = false;
            SetBusy(true);
            var progress = ProgressSink();
            Overlay("عم رجّع أغراضك", "");
            var list = items;
            var dir = restoreDir;
            var v = vault;
            Background(() => Engine.Restore(dir, list, v, progress), () =>
            {
                var failed = chosen.Count(i => i.Status.StartsWith("✗"));
                Status("خلص الإرجاع.");
                Finished();
                if (Options.RestartAfter && !Util.Cancel && failed == 0 && Ask("بدك أعيد تشغيل الجهاز هلأ؟ احفظ شغلك أول."))
                    { string ignored; Util.Run("shutdown", "/r /t 15", out ignored); }
                var lines = string.Join("\n", chosen.Where(i => i.Status.StartsWith("✗")).Select(i => i.Name + "  " + i.Status));
                var buttons = new List<Tuple<string, Action>>();
                if (failed > 0) buttons.Add(Tuple.Create("أعد الفاشل", (Action)Retry));
                Finish(!Util.Cancel && failed == 0, Util.Cancel ? "توقّفت العملية" : failed == 0 ? "رجع كلشي" : "خلصنا، بس في أشياء ما زبطت",
                    "زبط " + chosen.Count(i => i.Status.StartsWith("✓")) + " من " + chosen.Count + ". أعد تشغيل الجهاز، وبعدين شوف «حساباتك».", lines, buttons.ToArray());
            });
        }

        // Opens a dialog, takes its picture and closes it again.
        void ShootDialog(string outDir, string name, Action open)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                foreach (var box in win.OwnedWindows.Cast<Window>().ToList())
                {
                    SavePicture(Path.Combine(outDir, name + ".png"), win, box);
                    box.Close();
                }
            };
            timer.Start();
            open();
        }

        // One window, or a few on top of each other.
        static void SavePicture(string file, params Window[] windows)
        {
            var first = Inside(windows[0]);
            var area = new Rect(0, 0, first.ActualWidth, first.ActualHeight);
            var picture = new DrawingVisual();
            using (var dc = picture.RenderOpen())
                foreach (var w in windows)
                {
                    dc.DrawRectangle(w.Background, null, area);
                    dc.DrawRectangle(new VisualBrush(Inside(w)) { Stretch = Stretch.None }, null, area);
                }
            var bmp = new RenderTargetBitmap((int)area.Width, (int)area.Height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(picture);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(file)) png.Save(f);
        }

        // ---------- screenshots of every page, for checking the layout ----------
        // Writing snap.txt into the sandbox saves a picture of every open window there, as <text>-<n>.png.
        static void Snapshots(Application app)
        {
            var request = Path.Combine(Paths.TestRoot, "snap.txt");
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += (s, e) =>
            {
                if (!File.Exists(request)) return;
                var name = File.ReadAllText(request).Trim();
                File.Delete(request);
                var n = 0;
                foreach (Window w in app.Windows)
                {
                    var root = Inside(w);
                    if (root == null || !w.IsVisible || root.ActualWidth < 1) continue;
                    SavePicture(Path.Combine(Paths.TestRoot, name + "-" + n++ + ".png"), w);
                }
            };
            timer.Start();
        }

        int Shoot(string outDir)
        {
            keepOptions = true;
            Directory.CreateDirectory(outDir);
            win.ShowInTaskbar = false;
            win.WindowStartupLocation = WindowStartupLocation.Manual;
            win.Left = -20000; win.Top = 0;
            win.Show();
            Scan();
            while (busy)
            {
                Thread.Sleep(100);
                win.Dispatcher.Invoke(DispatcherPriority.Background, (Action)(() => { }));
            }
            File.WriteAllText(Path.Combine(outDir, "auto.txt"), string.Join("\r\n", items.Where(i => i.Get("auto") != null).Select(i => i.Section + ": " + i.Name)), System.Text.Encoding.UTF8);
            File.WriteAllText(Path.Combine(outDir, "scan.txt"), "items: " + items.Count + "  log: " + Find<TextBlock>("Log").Text + "\r\n" + string.Join("\r\n", items.GroupBy(i => i.Section).Select(g => g.Key + ": " + g.Count(i => i.Get("icon") != null) + "/" + g.Count() + " real  without: " + string.Join(", ", g.Where(i => i.Get("icon") == null).Select(i => i.Name).Take(12)))), System.Text.Encoding.UTF8);
            foreach (var key in new[] { "home", "programs", "games", "browser", "more", "clean", "guard", "tools", "options", "about", "tiles", "finish", "settingstiles", "appsettings" })
            {
                if (key == "settingstiles") { HideOverlay(); Navigate("drivers"); if (!Options.Tiles.Contains("drivers")) Options.Tiles.Add("drivers"); }
                else if (key == "tiles") { Navigate("programs"); if (!Options.Tiles.Contains("programs")) Options.Tiles.Add("programs"); }
                else if (key == "finish") Finish(false, "خلصنا، بس في أشياء ما زبطت", "زبط 302 من 305. أعد تشغيل الجهاز، وبعدين شوف «حساباتك».", "مثال: برنامج  ✗ ما تنصّب", Tuple.Create("أعد الفاشل", (Action)(() => { })));
                else { if (key == "appsettings") { Navigate("home"); Options.Tiles.Remove("appsettings"); } Navigate(key); }
                if (key != "finish") Refresh();
                win.UpdateLayout();
                if (key == "games")
                {
                    var cell = Find<ListBox>("List").ItemContainerGenerator.ContainerFromIndex(1) as ListBoxItem;
                    DependencyObject d = cell;
                    while (d != null && !(d is CheckBox)) d = VisualTreeHelper.GetChildrenCount(d) > 0 ? VisualTreeHelper.GetChild(d, 0) : null;
                    var box = d as CheckBox;
                    var border = box == null ? null : box.Template.FindName("b", box) as Border;
                    if (border != null) border.RenderTransform = new ScaleTransform(1.03, 1.03);
                }
                var frame = new DispatcherFrame();
                var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
                wait.Tick += (s, e) => { wait.Stop(); frame.Continue = false; };
                wait.Start();
                Dispatcher.PushFrame(frame);
                SavePicture(Path.Combine(outDir, key + ".png"), win);
            }
            ShootDialog(outDir, "ask", () => Ask("⚠ هالمكان على قرص الويندوز، والفورمات رح يمسحه.\nبدك تكمّل؟"));
            ShootDialog(outDir, "say", () => Say("✓ النسخة سليمة."));
            ShootDialog(outDir, "details", () => Details(items.First(i => i.Section == "programs")));
            var browsed = items.FirstOrDefault(i => i.Section == "appsettings" && i.Kind == "folder");
            if (browsed != null) ShootDialog(outDir, "browse", () => BrowseFolder(browsed));
            ShootDialog(outDir, "password", () => AskPassword("اختار كلمة سر للنسخة.", true));
            ShootDialog(outDir, "result", () => ShowResult(Safety.Remaining(items)));
            ShootDialog(outDir, "wizard", Wizard);
            // Words that were shown without a translation.
            File.WriteAllLines(Path.Combine(outDir, "missing.txt"), Lang.Missing, System.Text.Encoding.UTF8);
            win.Close();
            return 0;
        }
    }
}
