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
        TextBox toolsOut;
        readonly List<Button> toolButtons = new List<Button>();

        static Prefs Options { get { return Engine.Options; } }

        static void SaveOptions()
        {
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
        }

        TextBlock Heading(string text)
        {
            return new TextBlock { Text = text, FontWeight = FontWeights.Bold, FontSize = 16, Margin = new Thickness(0, 16, 0, 8), Foreground = Brush("#F3F4F6") };
        }

        static string ToolIcon(string title)
        {
            var icons = new[] {
                new[] { "تحقق", "\uE9D5" }, new[] { "مساحة", "\uE9D2" }, new[] { "أكبر", "\uE8A9" }, new[] { "مكرر", "\uE8C8" }, new[] { "قارن", "\uE8AB" },
                new[] { "تراجع", "\uE7A7" }, new[] { "احذف", "\uE74D" }, new[] { "تعريف", "\uE950" }, new[] { "دليل", "\uE82D" }, new[] { "فلاشة", "\uE88E" },
                new[] { "قرص", "\uEDA2" }, new[] { "مجلد", "\uE8B7" }, new[] { "الأجزاء", "\uE8C6" }, new[] { "تحديد", "\uE73A" }, new[] { "جرّب", "\uE768" },
                new[] { "بإيدي", "\uE9D5" }, new[] { "حدّث", "\uE895" }, new[] { "السجل", "\uE7C3" }, new[] { "ثبّت", "\uE896" }, new[] { "خط", "\uE8D2" },
                new[] { "أسبوعي", "\uE787" }, new[] { "أسئلة", "\uE897" }, new[] { "داعي", "\uE721" } };
            foreach (var i in icons)
                if (title.Contains(i[0])) return i[1];
            return "\uE8B7";
        }

        Button Tool(Panel panel, string title, Action click)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var glyph = new TextBlock { Text = ToolIcon(title), FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            glyph.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            content.Children.Add(glyph);
            content.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = content, Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(16, 10, 16, 10) };
            b.Click += (s, e) => { if (!busy) click(); };
            panel.Children.Add(b);
            toolButtons.Add(b);
            return b;
        }

        void BuildPages()
        {
            var content = (Grid)Find<Grid>("ListPage").Parent;

            var tools = new StackPanel();
            tools.Children.Add(Heading("قبل الفورمات"));
            var row = new WrapPanel(); tools.Children.Add(row);
            Tool(row, "قائمة التحقق ومفتاح ويندوز", () => Work(Tools.Checklist));
            Tool(row, "وين رايحة المساحة", () => ShowResult(Tools.Chart(items, Sections.ToDictionary(s => s.Key, s => s.Title))));
            Tool(row, "أكبر 20 ملف", () => Work(() => Tools.Largest(FileRoots())));
            Tool(row, "الملفات المكررة", () => Work(() => Tools.Duplicates(FileRoots())));
            Tool(row, "قارن نسختين", CompareBackups);
            tools.Children.Add(Heading("بعد الفورمات"));
            row = new WrapPanel(); tools.Children.Add(row);
            Tool(row, "تراجع عن إعدادات رجّعتها", UndoSettings);
            Tool(row, "احذف برامج ويندوز الزايدة", RemoveExtras);
            Tool(row, "التعريفات القديمة", () => { Util.Open("ms-settings:windowsupdate-optionalupdates"); Work(Tools.OldDrivers); });
            toolsOut = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Background = Brush("#171B24"), Foreground = Brush("#F3F4F6"),
                BorderBrush = Brush("#262B36"), Padding = new Thickness(14), MinHeight = 340, Margin = new Thickness(0, 8, 10, 0) };
            tools.Children.Add(toolsOut);
            toolsPage = new ScrollViewer { Content = tools, Margin = new Thickness(22, 0, 12, 8), Visibility = Visibility.Collapsed, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

            var o = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            o.Children.Add(Heading("النسخ"));
            Switch(o, "ضغط النسخة (أصغر، وأبطأ شوي)", Options.Compress, v => Options.Compress = v);
            Text(o, "لا تنسخ هالأسماء (افصل بـ ; مثل *.iso;node_modules)", Options.Excludes, v => Options.Excludes = v);
            var second = Text(o, "نسخة تانية تلقائية على (مجلد أو \\\\جهاز\\مجلد)", Options.SecondCopy, v => Options.SecondCopy = v);
            var places = new WrapPanel(); o.Children.Add(places);
            Tool(places, "اختار مجلد", () => { var d = PickFolder("وين النسخة التانية؟"); if (d != null) second.Text = d; });
            var cloud = Clouds();
            foreach (var c in cloud) { var path = c.Value; Tool(places, c.Key, () => second.Text = path); }
            Switch(o, "طفّي الجهاز بعد ما تخلص النسخة بدون مشاكل", Options.Shutdown, v => Options.Shutdown = v);
            var weekly = new WrapPanel(); o.Children.Add(weekly);
            Tool(weekly, "شغّل نسخ أسبوعي تلقائي", () => Weekly(true));
            Tool(weekly, "وقّف النسخ الأسبوعي", () => Weekly(false));
            o.Children.Add(Heading("الإرجاع"));
            Switch(o, "رجّع نفس نسخة البرنامج القديمة، مو الأحدث", Options.SameVersion, v => Options.SameVersion = v);
            Switch(o, "أعد تشغيل الجهاز مرة وحدة بعد ما يخلص الإرجاع", Options.RestartAfter, v => Options.RestartAfter = v);
            Text(o, "إشعار على التلفون: اسم قناة من تطبيق ntfy (اختار اسم طويل صعب التخمين؛ بتنبعت رسالة «خلصت» بس)", Options.PhoneTopic, v => Options.PhoneTopic = v);
            Switch(o, "نصّب من الملفات المحفوظة (بدون نت)", Options.Offline, v => Options.Offline = v);
            Switch(o, "نصّب أكتر من برنامج بنفس الوقت", Options.Parallel, v => Options.Parallel = v);
            Switch(o, "اعمل نقطة استعادة قبل الإرجاع", Options.RestorePoint, v => Options.RestorePoint = v);
            Text(o, "برامج تتنصّب أول (افصل بـ ;)", Options.InstallFirst, v => Options.InstallFirst = v);
            o.Children.Add(Heading("الشكل"));
            var fontRow = new WrapPanel(); o.Children.Add(fontRow);
            for (var i = 0; i < FontNames.Length; i++)
            {
                var n = i;
                Tool(fontRow, "خط " + FontNames[i], () => { Options.Font = n; SaveOptions(); ApplyFont(); });
            }
            var sizes = new WrapPanel(); o.Children.Add(sizes);
            foreach (var z in new[] { new[] { "خط عادي", "1" }, new[] { "خط أكبر", "1.1" }, new[] { "خط كبير كتير", "1.25" } })
            {
                var value = double.Parse(z[1], System.Globalization.CultureInfo.InvariantCulture);
                Tool(sizes, z[0], () => { Options.Zoom = value; SaveOptions(); ApplyZoom(); });
            }
            Switch(o, "ثيم فاتح (بيتطبق لما تسكّر البرنامج وتفتحه)", Options.Light, v => Options.Light = v);
            optionsPage = new ScrollViewer { Content = o, Margin = new Thickness(22, 0, 12, 8), Visibility = Visibility.Collapsed, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

            BuildMoreTools(tools);
            foreach (var page in new[] { toolsPage, optionsPage }) { Grid.SetRow(page, 1); content.Children.Add(page); }
        }

        void Switch(Panel panel, string title, bool value, Action<bool> set)
        {
            var dock = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var sw = new CheckBox { Style = (Style)win.Resources["Switch"], IsChecked = value };
            sw.Click += (s, e) => { set(sw.IsChecked == true); SaveOptions(); };
            DockPanel.SetDock(sw, Dock.Right);
            dock.Children.Add(sw);
            dock.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush("#F3F4F6") });
            panel.Children.Add(dock);
        }

        TextBox Text(Panel panel, string title, string value, Action<string> set)
        {
            panel.Children.Add(new TextBlock { Text = title, Foreground = Brush("#A3AAB8"), Margin = new Thickness(0, 8, 0, 4) });
            var box = new TextBox { Text = value ?? "", Padding = new Thickness(10, 8, 10, 8), Background = Brush("#171B24"), Foreground = Brush("#F3F4F6"),
                BorderBrush = Brush("#2C323F"), FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            box.TextChanged += (s, e) => { set(box.Text); SaveOptions(); LoadOptions(); };
            panel.Children.Add(box);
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

        void ShowResult(string text) { toolsOut.Text = text; }

        void Work(Func<string> job)
        {
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            ShowResult("عم أشتغل...");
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
            var panel = new StackPanel { Margin = new Thickness(16) };
            var boxes = found.Select(n => new CheckBox { Content = n, Foreground = Brush("#F3F4F6"), Margin = new Thickness(0, 4, 0, 4), FlowDirection = FlowDirection.LeftToRight }).ToList();
            foreach (var c in boxes) panel.Children.Add(c);
            var ok = new Button { Content = "احذف المحدد", Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 12, 0, 0) };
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
                "\n\nإذا بدك أسكّرها، احفظ شغلك أول.", "\uE7BA", null, 2, "سكّرها", "كمّل وهي مفتوحة", "ارجع");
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
            Process.Start(new ProcessStartInfo("shutdown", "/s /t 90") { CreateNoWindow = true, UseShellExecute = false });
            if (Message("الجهاز رح يطفي بعد دقيقة ونص.", "\uE7E8", null, 0, "إلغاء الإطفاء", "خلّيه يطفي") == 0)
                Process.Start(new ProcessStartInfo("shutdown", "/a") { CreateNoWindow = true, UseShellExecute = false });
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
            var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"RestAura\RestAura.exe");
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
            var keys = new HashSet<string>(Options.Selection);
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
            if (how == 1) view.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            else if (how == 2) view.SortDescriptions.Add(new SortDescription("Size", ListSortDirection.Descending));
            else if (how == 3) view.SortDescriptions.Add(new SortDescription("Kind", ListSortDirection.Ascending));
        }

        // The window is written in dark colours; the light theme swaps them.
        static readonly string[][] LightColors = {
            new[] { "#0B0E13", "#F4F5F7" }, new[] { "#12151C", "#FFFFFF" }, new[] { "#171B24", "#FFFFFF" }, new[] { "#1C212B", "#ECEEF2" },
            new[] { "#F3F4F6", "#14171D" }, new[] { "#181C25", "#EEF0F4" }, new[] { "#1F232D", "#FFEBD6" }, new[] { "#262B36", "#DDE1E8" },
            new[] { "#232833", "#DDE1E8" }, new[] { "#2C323F", "#D3D8E1" }, new[] { "#8B93A3", "#5B6475" }, new[] { "#A3AAB8", "#4B5464" },
            new[] { "#C9CED8", "#333A47" }, new[] { "#262C38", "#E3E6EC" }, new[] { "#2A303B", "#C3C9D3" }, new[] { "#7FDCA4", "#157A43" } };

        static string Themed(string text)
        {
            if (!Engine.Options.Light) return text;
            foreach (var c in LightColors) text = text.Replace(c[0], c[1]);
            return text.Replace("Property=\"Foreground\" Value=\"White\"", "Property=\"Foreground\" Value=\"#14171D\"");
        }
    }
}
