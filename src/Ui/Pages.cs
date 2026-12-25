using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace RestAura
{
    // The tools and settings pages, and the extras around making a backup.
    public partial class App
    {
        ScrollViewer toolsPage, optionsPage;
        readonly List<Button> toolButtons = new List<Button>();

        static Prefs Options { get { return Engine.Options; } }

        static bool keepOptions;   // taking pictures must not touch the person's own settings

        static void SaveOptions()
        {
            if (keepOptions) return;
            // Setups and folders are written by other screens, so take the newest ones.
            var disk = Prefs.Load();
            Options.Setups = disk.Setups;
            Options.Folders = disk.Folders;
            Options.Save();
        }

        static void LoadOptions()
        {
            Engine.Options = Prefs.Load();
            Tree.Excludes = (Engine.Options.Excludes ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim()).Where(s => s.Length > 0 && s != "*").ToList();
            Lang.Choose(Engine.Options.Language, Engine.Options.SeenGuide);
            Engine.Options.Language = Lang.Code;
        }

        static string ToolIcon(string title)
        {
            var icons = new[] {
                new[] { "تحقق", "check" }, new[] { "مساحة", "chart" }, new[] { "أكبر", "chart" }, new[] { "مكرر", "copy" }, new[] { "قارن", "compare" },
                new[] { "تراجع", "undo" }, new[] { "احذف", "trash" }, new[] { "تعريف", "drivers" }, new[] { "دليل", "windows" }, new[] { "أسئلة", "question" }, new[] { "قسّم", "split" }, new[] { "فلاشة", "usb" },
                new[] { "قرص", "disk" }, new[] { "مجلد", "files" }, new[] { "الأجزاء", "many" }, new[] { "احفظ تحديدي", "saves" }, new[] { "تحديد", "first" }, new[] { "جرّب", "play" },
                new[] { "بإيدي", "accounts" }, new[] { "حدّث", "restart" }, new[] { "انسخ", "copy" }, new[] { "السجل", "paper" }, new[] { "ثبّت", "offline" },
                new[] { "ناقص", "search" }, new[] { "جاهزية", "shield" }, new[] { "داعي", "trash" } };
            foreach (var i in icons)
                if (title.Contains(i[0])) return i[1];
            return "files";
        }

        // Tools stand three in a row, all of one size.
        static Panel ToolRow(Panel page)
        {
            var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -10, 6) };
            page.Children.Add(row);
            return row;
        }

        Button Tool(Panel panel, string title, Action click)
        {
            var content = new DockPanel();
            var badge = Badge(ToolIcon(title), false);
            badge.Width = badge.Height = 38;
            badge.CornerRadius = new CornerRadius(12);
            badge.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(badge, Dock.Left);
            content.Children.Add(badge);
            content.Children.Add(new TextBlock { Text = T(title), FontWeight = FontWeights.Bold, FontSize = 14.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = content, Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(14, 10, 14, 10), MinHeight = 62, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            b.Click += (s, e) => { if (!busy) click(); };
            panel.Children.Add(b);
            toolButtons.Add(b);
            return b;
        }

        void BuildPages()
        {
            var content = (Grid)Find<Grid>("ListPage").Parent;

            var tools = new StackPanel();
            PageHead(tools, "أدوات", "أشياء بتساعدك قبل الفورمات وبعده.");
            tools.Children.Add(Heading("قبل الفورمات"));
            var row = ToolRow(tools);
            Tool(row, "قائمة التحقق ومفتاح ويندوز", () => Work(Tools.Checklist));
            Tool(row, "وين رايحة المساحة", () => ShowResult(Tools.Chart(items, Sections.ToDictionary(s => s.Key, s => s.Title))));
            Tool(row, "أكبر 20 ملف", () => Work(() => Tools.Largest(FileRoots())));
            Tool(row, "الملفات المكررة", () => Work(() => Tools.Duplicates(FileRoots())));
            Tool(row, "قارن نسختين", CompareBackups);
            BuildMoreTools(tools);
            tools.Children.Add(Heading("بعد الفورمات"));
            row = ToolRow(tools);
            Tool(row, "تراجع عن إعدادات رجّعتها", UndoSettings);
            Tool(row, "احذف برامج ويندوز الزايدة", RemoveExtras);
            Tool(row, "التعريفات القديمة", () => { Util.Open("ms-settings:windowsupdate-optionalupdates"); Work(Tools.OldDrivers); });
            toolsPage = Page(tools);

            var o = new StackPanel();
            PageHead(o, "الإعدادات", "اللغة والشكل، وكيف بتنعمل النسخة وبترجع.");
            o.Children.Add(Heading("البرنامج"));
            Row(o, "language", "اللغة", "لغة البرنامج كله، حتى التقارير", Seg(new[] { "العربية", "English" }, Lang.English ? 1 : 0, n =>
            {
                if (Lang.English == (n == 1)) return;
                Options.Language = n == 1 ? "en" : "ar";
                Lang.English = n == 1;
                SaveOptions();
                Rebuild();
            }));
            var colors = new StackPanel { Orientation = Orientation.Horizontal };
            Swatches(colors, 24);
            Row(o, "color", "لون البرنامج", "لون الأزرار والإضاءة", colors);
            Row(o, "moon", "الثيم", null, Seg(new[] { "غامق", "فاتح" }, Options.Light ? 1 : 0, n =>
            {
                if (Options.Light == (n == 1)) return;
                Options.Light = n == 1;
                SaveOptions();
                Rebuild();
            }));
            var fonts = new ComboBox { Width = 250 };
            fonts.Items.Add(T("خط البرنامج (Archivo)"));
            foreach (var name in InstalledFonts()) fonts.Items.Add(name);
            fonts.SelectedIndex = string.IsNullOrEmpty(Options.FontName) ? 0 : Math.Max(0, fonts.Items.IndexOf(Options.FontName));
            fonts.SelectionChanged += (s, e) => { Options.FontName = fonts.SelectedIndex <= 0 ? "" : (string)fonts.SelectedItem; SaveOptions(); ApplyFont(); };
            Row(o, "font", "الخط", "خط البرنامج، أو أي خط موجود على جهازك", fonts);
            var zooms = new[] { 1, 1.1, 1.25 };
            Row(o, "size", "حجم الكلام", null, Seg(new[] { "عادي", "أكبر", "كبير كتير" }, Math.Max(0, Array.IndexOf(zooms, Options.Zoom)), n => { Options.Zoom = zooms[n]; SaveOptions(); ApplyZoom(); }));

            Switch(o, "offline", "التحديث التلقائي", "بيشوف إذا في نسخة جديدة. ما بينزل شي قبل ما تكبس", Options.Updates, v => Options.Updates = v);

            o.Children.Add(Heading("النسخ"));
            Switch(o, "zip", "ضغط النسخة", "أصغر، وأبطأ شوي", Options.Compress, v => Options.Compress = v);
            Text(o, "skip", "أسماء ما بتنتسخ", "افصل بـ ; مثل \u202A*.iso;node_modules\u202C", Options.Excludes, v => Options.Excludes = v);
            var second = Text(o, "copy", "نسخة تانية تلقائية", "على مجلد أو \\\\جهاز\\مجلد", Options.SecondCopy, v => Options.SecondCopy = v);
            var places = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) }; o.Children.Add(places);
            Action<Panel, string, Action> small = (panel, title, act) =>
            {
                var b = Ghost(title, () => { if (!busy) act(); });
                b.Margin = new Thickness(0, 0, 8, 8);
                toolButtons.Add(b);
                panel.Children.Add(b);
            };
            small(places, "اختار مجلد النسخة التانية", () => { var d = PickFolder("وين النسخة التانية؟"); if (d != null) second.Text = d; });
            foreach (var c in Clouds()) { var path = c.Value; small(places, c.Key, () => second.Text = path); }
            Switch(o, "power", "طفّي الجهاز بعد النسخ", "بس إذا خلصت النسخة بدون مشاكل", Options.Shutdown, v => Options.Shutdown = v);
            var weekly = new StackPanel { Orientation = Orientation.Horizontal };
            small(weekly, "شغّله", () => Weekly(true));
            small(weekly, "وقّفه", () => Weekly(false));
            foreach (Button b in weekly.Children) b.Margin = new Thickness(8, 0, 0, 0);
            Row(o, "calendar", "نسخ أسبوعي تلقائي", "كل يوم أحد الساعة 8 المسا بتتحدّث آخر نسخة", weekly);

            o.Children.Add(Heading("الإرجاع"));
            Switch(o, "tag", "نفس نسخة البرنامج القديمة", "بدل الأحدث", Options.SameVersion, v => Options.SameVersion = v);
            Switch(o, "restart", "أعد تشغيل الجهاز بعد الإرجاع", "مرة وحدة بعد ما يخلص كلشي", Options.RestartAfter, v => Options.RestartAfter = v);
            Switch(o, "offline", "نصّب من الملفات المحفوظة", "بدون نت", Options.Offline, v => Options.Offline = v);
            Switch(o, "many", "نصّب أكتر من برنامج بنفس الوقت", "أسرع، وبيضغط على الجهاز أكتر", Options.Parallel, v => Options.Parallel = v);
            Switch(o, "shield", "نقطة استعادة قبل الإرجاع", "لترجع لورا إذا صار شي", Options.RestorePoint, v => Options.RestorePoint = v);
            optionsPage = Page(o);

            BuildAbout();
            BuildClean();
            BuildGuard();
            foreach (var page in new[] { toolsPage, optionsPage, aboutPage, cleanPage, guardPage }) { Grid.SetRow(page, 1); content.Children.Add(page); }
            // The waiting screen covers them.
            Panel.SetZIndex(Find<Border>("Overlay"), 10);
        }

        void Switch(Panel panel, string icon, string title, string note, bool value, Action<bool> set)
        {
            var sw = new CheckBox { Style = (Style)win.Resources["Switch"], IsChecked = value };
            sw.Click += (s, e) => { set(sw.IsChecked == true); SaveOptions(); };
            Row(panel, icon, title, note, sw);
        }

        TextBox Text(Panel panel, string icon, string title, string note, string value, Action<string> set)
        {
            var box = new TextBox { Text = value ?? "", Width = 300, Height = 38, Padding = new Thickness(11, 0, 11, 0), VerticalContentAlignment = VerticalAlignment.Center, Background = Brush("#1B1F2A"),
                FlowDirection = FlowDirection.LeftToRight };
            box.TextChanged += (s, e) => { set(box.Text); SaveOptions(); LoadOptions(); };
            Row(panel, icon, title, note, box);
            return box;
        }

        static Dictionary<string, string> Clouds()
        {
            var result = new Dictionary<string, string>();
            var one = Environment.GetEnvironmentVariable("OneDrive");
            if (!string.IsNullOrEmpty(one) && Directory.Exists(one)) result["OneDrive"] = Path.Combine(one, "RestAura");
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
                foreach (var name in new[] { "My Drive", "ملفاتي" })
                    if (Directory.Exists(Path.Combine(drive.Name, name)) && drive.VolumeLabel.IndexOf("Google", StringComparison.OrdinalIgnoreCase) >= 0)
                        result["Google Drive"] = Path.Combine(drive.Name, name, "RestAura");
            return result;
        }

        // What a tool found, in a window of its own.
        void ShowResult(string text)
        {
            var panel = new DockPanel { Margin = new Thickness(24, 8, 24, 24) };
            var words = T(text);
            var copy = Ghost("انسخ", () => { try { Clipboard.SetText(words); } catch (Exception) { } });
            copy.HorizontalAlignment = HorizontalAlignment.Left;
            copy.Margin = new Thickness(0, 14, 0, 0);
            DockPanel.SetDock(copy, Dock.Bottom);
            panel.Children.Add(copy);
            var box = new TextBox { Text = words, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(14, 12, 14, 12), MinHeight = 90, FontSize = 14,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 460 };
            panel.Children.Add(box);
            Dialog("النتيجة", 640, 0, panel).ShowDialog();
        }

        void Work(Func<string> job)
        {
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أشتغل...", "لحظات...");
            string text = null;
            Background(() => text = job(), () => ShowResult(text));
        }

        List<string> FileRoots()
        {
            return items.Where(i => i.Section == "files" && i.Kind == "folder" && i.Selected && restoreDir == null)
                .Select(i => Paths.Expand(i.Get("path"))).ToList();
        }

        void CompareBackups()
        {
            var a = PickFolder("اختار النسخة الأقدم");
            var b = a == null ? null : PickFolder("اختار النسخة الأحدث");
            if (b != null) Work(() => Tools.Compare(a, b));
        }

        void UndoSettings()
        {
            var dir = PickFolder("اختار مجلد التراجع (undo-...) من جوّا النسخة");
            if (dir == null) return;
            var files = Directory.GetFiles(dir, "*.reg", SearchOption.AllDirectories);
            if (!Path.GetFileName(dir).StartsWith("undo-") || files.Length == 0) { Say("هاد مو مجلد تراجع."); return; }
            if (!Ask("رح ترجع الإعدادات متل ما كانت قبل الإرجاع (" + files.Length + " ملف). بدك تكمّل؟")) return;
            Work(() =>
            {
                var failed = 0;
                foreach (var f in files) { string output; if (Util.Run("reg", "import \"" + f + "\"", out output) != 0) failed++; }
                return failed == 0 ? "✓ رجعت الإعدادات. أعد تشغيل الجهاز." : "✗ " + failed + " ملف ما رجع.";
            });
        }

        void RemoveExtras()
        {
            var found = Tools.InstalledExtras();
            if (found.Count == 0) { ShowResult("ما لقيت برامج زايدة من القائمة."); return; }
            var panel = new StackPanel { Margin = new Thickness(24, 8, 24, 24) };
            var boxes = found.Select(n => new CheckBox { Content = n, Foreground = Brush("#F4F6FA"), Margin = new Thickness(0, 4, 0, 4), FlowDirection = FlowDirection.LeftToRight }).ToList();
            foreach (var c in boxes) panel.Children.Add(c);
            var ok = new Button { Content = T("احذف المحدد"), Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 12, 0, 0) };
            panel.Children.Add(ok);
            var box = Dialog("برامج ويندوز الزايدة", 520, 620, new ScrollViewer { Content = panel });
            ok.Click += (s, e) => box.DialogResult = true;
            if (box.ShowDialog() != true) return;
            var chosen = boxes.Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToList();
            if (chosen.Count == 0 || !Ask("رح تنحذف من حسابك:\n\n" + string.Join("\n", chosen) + "\n\nبترجع بس من متجر مايكروسوفت. متأكد؟")) return;
            Work(() => Tools.RemoveExtras(chosen));
        }

        // ---------- around a backup ----------
        // Programs holding the files that are about to be copied. Returns false to cancel.
        bool CheckOpenApps(List<Item> chosen)
        {
            var folders = chosen.Where(i => i.Section == "appsettings").Select(i => i.Name).ToList();
            var alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "chrome", "Google" }, { "firefox", "Mozilla" }, { "brave", "BraveSoftware" },
                { "msedge", "Microsoft Edge" }, { "obs64", "obs-studio" }, { "iCUE", "Corsair" } };
            var open = Process.GetProcesses().Where(p =>
            {
                try
                {
                    if (p.MainWindowHandle == IntPtr.Zero || p.Id == Process.GetCurrentProcess().Id) return false;
                    var name = alias.ContainsKey(p.ProcessName) ? alias[p.ProcessName] : p.ProcessName;
                    return folders.Contains(name, StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception) { return false; }
            }).ToList();
            if (open.Count == 0) return true;
            var answer = Message("⚠ هالبرامج مفتوحة وممكن ملفاتها تنتسخ ناقصة:\n" + string.Join("، ", open.Select(p => p.ProcessName).Distinct()) +
                "\n\nإذا بدك أسكّرها، احفظ شغلك أول.", "warn", null, 2, "سكّرها", "كمّل وهي مفتوحة", "ارجع");
            if (answer < 0 || answer == 2) return false;
            if (answer == 0)
            {
                foreach (var p in open) try { p.CloseMainWindow(); } catch (Exception) { }
                System.Threading.Thread.Sleep(3000);
            }
            return true;
        }

        static void CopyTo(string backupDir, string folder, BackupResult result)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            var target = Path.Combine(folder.Trim(), Path.GetFileName(backupDir));
            string output;
            if (target.IndexOf('"') >= 0 || (target + "\\").StartsWith(backupDir + "\\", StringComparison.OrdinalIgnoreCase)) { result.Problems.Add("النسخة التانية: مكان غير مقبول"); return; }
            var code = Util.Run("robocopy", "\"" + backupDir + "\" \"" + target.TrimEnd('\\') + "\" /E /R:1 /W:1 /NFL /NDL /NJH /NP", out output);
            if (code < 0 || code >= 8) result.Problems.Add("النسخة التانية ما اكتملت: " + target);
        }

        // Offers to delete the oldest backups of this computer once there are more than three.
        void Prune(string dir)
        {
            var parent = Path.GetDirectoryName(dir);
            if (parent == null) return;
            var mine = new List<Tuple<string, string>>();
            foreach (var d in Directory.GetDirectories(parent, "RestAura-Backup-*"))
                try { var m = Manifest.Load(d); if (m.Computer == Environment.MachineName) mine.Add(Tuple.Create(d, m.Created)); }
                catch (Exception) { }
            var old = mine.Where(x => !x.Item1.Equals(dir, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Item2).Skip(2).Select(x => x.Item1).ToList();
            if (old.Count == 0) return;
            if (!Ask("صار عندك أكتر من 3 نسخ. بدك أحذف الأقدم نهائياً؟ ما بترجع.\n\n" + string.Join("\n", old.Select(Path.GetFileName)))) return;
            foreach (var d in old)
                try { Directory.Delete(Tree.Long(d), true); }
                catch (Exception ex) { Say("ما قدرت أحذف " + Path.GetFileName(d) + ": " + ex.Message); }
        }

        void Finished()
        {
            System.Media.SystemSounds.Asterisk.Play();
            if (!win.IsActive) win.Activate();
        }

        void ShutdownSoon()
        {
            string ignored;
            Util.Run("shutdown", "/s /t 90", out ignored);
            if (Message("الجهاز رح يطفي بعد دقيقة ونص.", "power", null, 0, "إلغاء الإطفاء", "خلّيه يطفي") == 0)
                Util.Run("shutdown", "/a", out ignored);
        }

        void Weekly(bool on)
        {
            string output;
            if (!on)
            {
                Util.Run("schtasks", "/delete /tn RestAuraWeekly /f", out output);
                Say("النسخ الأسبوعي متوقف.");
                return;
            }
            var last = Options.LastBackup;
            if (last == null || !Directory.Exists(last)) { Say("اعمل نسخة أول، والنسخ الأسبوعي بيحدّثها."); return; }
            if (Manifest.Load(last).Lock != null) { Say("آخر نسخة مقفولة بكلمة سر، وما بقدر حدّثها لحالي. اعمل نسخة بدون قفل."); return; }
            var exe = Resume.InstalledExe;
            var self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(exe));
                if (!self.Equals(exe, StringComparison.OrdinalIgnoreCase)) File.Copy(self, exe, true);
            }
            catch (Exception ex) { Say("ما قدرت أجهّز المهمة: " + ex.Message); return; }
            var code = Util.Run("schtasks", "/create /tn RestAuraWeekly /sc weekly /d SUN /st 20:00 /rl highest /f /tr \"\\\"" + exe + "\\\" --auto\"", out output);
            Say(code == 0 ? "تمام. كل يوم أحد الساعة 8 المسا بتتحدّث النسخة:\n" + last : "ما قدرت أعمل المهمة (بدها صلاحية مسؤول).");
        }

        // Started by the weekly task: no window, no questions, nothing deleted.
        static int AutoBackup()
        {
            LoadOptions();
            var dir = Options.LastBackup;
            if (dir == null || !File.Exists(Path.Combine(dir, Manifest.FileName)) || Manifest.Load(dir).Lock != null) return 1;
            var found = Scanner.ScanAll(s => { });
            var keys = new HashSet<string>(Options.Selection.Except(Options.Removed));
            foreach (var i in found) i.Selected = keys.Contains(i.Key);
            var old = Manifest.Load(dir).Items.Where(i => i.Get("skip") != null).GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.First().Get("skip"));
            foreach (var i in found.Where(i => old.ContainsKey(i.Key))) i.Data["skip"] = old[i.Key];
            var result = Engine.Backup(found, new BackupOptions { UpdateDir = dir, Compress = Options.Compress }, (a, b, c) => { });
            CopyTo(result.Dir, Options.SecondCopy, result);
            File.WriteAllText(Path.Combine(dir, "auto-log.txt"), DateTime.Now.ToString("s") + "\r\n" + string.Join("\r\n", result.Problems));
            return result.Problems.Count == 0 ? 0 : 1;
        }

        void Guide()
        {
            if (Options.SeenGuide) return;
            Say("أهلاً بـ RestAura\n\n1. قبل الفورمات: خلّي الفحص يخلص، حدد شو بدك، واكبس «اعمل النسخة».\n2. احفظها على هارد خارجي، وتأكد إنه طلع «جاهز تفرمت».\n3. بعد الفورمات: افتح RestAura.exe من جوّا مجلد النسخة.");
            Options.SeenGuide = true;
            SaveOptions();
        }

        void SortView(int how)
        {
            if (view == null) return;
            view.SortDescriptions.Clear();
            if (how == 1) view.SortDescriptions.Add(new SortDescription("ShowName", ListSortDirection.Ascending));
            else if (how == 2) view.SortDescriptions.Add(new SortDescription("Size", ListSortDirection.Descending));
            else if (how == 3) view.SortDescriptions.Add(new SortDescription("Kind", ListSortDirection.Ascending));
            else if (how == 4) { view.SortDescriptions.Add(new SortDescription("DriveSort", ListSortDirection.Ascending)); view.SortDescriptions.Add(new SortDescription("ShowName", ListSortDirection.Ascending)); }
        }

    }
}
