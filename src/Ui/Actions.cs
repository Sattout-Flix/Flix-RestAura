using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace RestAura
{
    // Buttons added to the tools page, the wizard, and a few extra things worth saving.
    public partial class App
    {
        void BuildMoreTools(StackPanel tools)
        {
            var at = tools.Children.IndexOf(toolsOut);
            Action<string, Action<WrapPanel>> group = (title, fill) =>
            {
                var row = new WrapPanel();
                fill(row);
                tools.Children.Insert(at++, Heading(title));
                tools.Children.Insert(at++, row);
            };
            group("تجهيز الفورمات", row =>
            {
                Tool(row, "دليل فلاشة ويندوز من مايكروسوفت", () => Util.Open("https://www.microsoft.com/software-download/windows11")).ToolTip = "بيفتح موقع مايكروسوفت";
                Tool(row, "حط تعريف النت على الفلاشة", () => Usb(Safety.NetworkDrivers));
                Tool(row, "ملف تخطّي أسئلة ويندوز", () => Usb(Safety.Unattend));
                Tool(row, "زر فتح النسخة على الفلاشة", () => Usb(Launcher));
                Tool(row, "أي قرص بمسح؟", () => Work(Safety.Disks));
                Tool(row, "افحص الفلاشة", () => Usb(Safety.TestDrive));
            });
            group("النسخة", row =>
            {
                Tool(row, "ملفات ما إلها داعي", () => Work(Safety.Unneeded));
                Tool(row, "قسّم نسخة على أكتر من فلاشة", SplitBackup);
                Tool(row, "اجمع الأجزاء", JoinBackup);
                Tool(row, "احفظ تحديدي الحالي باسم", SaveSelection);
                Tool(row, "استعمل تحديد محفوظ", LoadSelection);
                Tool(row, "أضف مجلد مشروع برمجي", AddProject);
            });
            group("الإرجاع والمساعدة", row =>
            {
                Tool(row, "جرّب الإرجاع بدون تنفيذ", () => { if (restoreDir == null) ShowResult("افتح نسخة أول (بعد الفورمات)."); else ShowResult(Safety.Preview(items)); });
                Tool(row, "شو ضل بإيدي؟", () => ShowResult(Safety.Remaining(items)));
                Tool(row, "حدّث كل البرامج", UpdateAll);
                Tool(row, "شو لسا ناقص؟", () => { if (restoreDir == null) ShowResult("افتح نسخة أول (بعد الفورمات)."); else { var saved = items.ToList(); Work(() => Plus.Missing(saved)); } });
                Tool(row, "جاهزية الفورمات", ShowReadiness);
                Tool(row, "السجل", () => ShowResult(Journal.Text()));
                Tool(row, "انسخ السجل", () => { try { Clipboard.SetText(Journal.Text()); ShowResult("انتسخ. الصقه وين ما بدك."); } catch (Exception) { ShowResult(Journal.Text()); } });
                Tool(row, "ثبّت RestAura على الجهاز", InstallSelf);
            });
        }

        void Usb(Func<string, string> job)
        {
            var folder = PickFolder("اختار الفلاشة");
            if (folder != null) Work(() => job(folder));
        }

        static string Launcher(string usb)
        {
            var backup = Options.LastBackup;
            if (backup == null || !backup.StartsWith(usb.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                return "اعمل النسخة على الفلاشة أول.";
            var rel = backup.Substring(usb.TrimEnd('\\').Length + 1);
            if (rel.IndexOfAny(new[] { '%', '"', '&', '^' }) >= 0) return "اسم المجلد فيه رموز ما بتنفع.";
            File.WriteAllText(Path.Combine(usb, "Open-My-Backup.cmd"), "@echo off\r\nstart \"\" \"%~dp0" + rel + "\\RestAura.exe\"\r\n", new UTF8Encoding(false));
            return "انعمل Open-My-Backup.cmd على الفلاشة. بعد الفورمات كبسه مرتين.";
        }

        void SplitBackup()
        {
            var dir = PickFolder("اختار النسخة اللي بدك تقسمها");
            if (dir == null || !File.Exists(Path.Combine(dir, Manifest.FileName))) return;
            var n = 0;
            var parts = 0;
            try { parts = Safety.Split(dir, () => PickFolder("وصّل الفلاشة رقم " + (++n) + " واختارها")); }
            catch (Exception ex) { Say(ex.Message); return; }
            ShowResult(parts < 0 ? "ما اكتمل التقسيم (ملف أكبر من المساحة الفاضية، أو لغيت)." : "انقسمت على " + parts + " أجزاء. بعد الفورمات استعمل «اجمع الأجزاء».");
        }

        void JoinBackup()
        {
            var into = PickFolder("اختار مجلد فاضي تنجمع فيه النسخة");
            if (into == null) return;
            var n = 0;
            while (true)
            {
                var part = PickFolder("اختار الجزء رقم " + (++n) + " (أو إلغاء إذا خلصت)");
                if (part == null) break;
                try { Safety.Join(part, into); }
                catch (Exception ex) { Say(ex.Message); n--; }
            }
            ShowResult("خلص. اكبس «بعد الفورمات» واختار:\n" + into);
        }

        string AskText(string title)
        {
            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock { Text = title, Foreground = Brush("#F3F4F6"), Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap });
            var input = new TextBox { Padding = new Thickness(8) };
            var ok = new Button { Content = "تمام", IsDefault = true, Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 14, 0, 0) };
            panel.Children.Add(input); panel.Children.Add(ok);
            var box = Dialog("RestAura", 420, 0, panel);
            ok.Click += (s, e) => box.DialogResult = true;
            return box.ShowDialog() == true && input.Text.Trim().Length > 0 ? input.Text.Trim() : null;
        }

        void SaveSelection()
        {
            var name = AskText("اسم لهالتحديد:");
            if (name == null) return;
            Options.Sets[name] = items.Where(i => i.Selected && i.Section != "accounts").Select(i => i.Key).ToList();
            SaveOptions();
            ShowResult("انحفظ «" + name + "».");
        }

        void LoadSelection()
        {
            if (Options.Sets.Count == 0) { ShowResult("ما في تحديدات محفوظة."); return; }
            var list = new ListBox { Margin = new Thickness(16) };
            foreach (var n in Options.Sets.Keys) list.Items.Add(n);
            var box = Dialog("اختار تحديد", 420, 360, list);
            list.MouseDoubleClick += (s, e) => { if (list.SelectedItem != null) box.DialogResult = true; };
            if (box.ShowDialog() != true) return;
            var keys = new HashSet<string>(Options.Sets[(string)list.SelectedItem]);
            foreach (var i in items.Where(x => x.Section != "accounts")) i.Selected = keys.Contains(i.Key);
            ShowResult("انطبق «" + list.SelectedItem + "».");
        }

        // A code folder without the parts that are downloaded or built again.
        void AddProject()
        {
            var path = PickFolder("اختار مجلد المشروع");
            if (path == null || path.TrimEnd('\\').Length <= 2) return;
            var it = Prefs.CustomFolder(path);
            var skip = new List<string>();
            var rebuilt = new[] { "node_modules", ".venv", "venv", "__pycache__", "bin", "obj", "target", "dist", ".next", "build" };
            var stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0)
                try
                {
                    foreach (var d in Directory.GetDirectories(stack.Pop()))
                        if (rebuilt.Contains(Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)) skip.Add(d.Substring(path.TrimEnd('\\').Length + 1));
                        else stack.Push(d);
                }
                catch (Exception) { }
            it.Data["skip"] = string.Join("|", skip);
            var prefs = Prefs.Load();
            if (!prefs.Folders.Contains(path)) prefs.Folders.Add(path);
            prefs.Save();
            if (!items.Any(i => i.Key == it.Key)) { items.Add(it); Watch(new[] { it }); }
            MeasureFolders(items);
            ShowResult("انضاف على «ملفاتي». مستثنى " + skip.Count + " مجلد بيتولّد من جديد (node_modules وأمثاله).\nتأكد بزر «تصفّح» إنه ما انشال شي بدك ياه.");
        }

        void UpdateAll()
        {
            if (!Ask("رح يتحدّث كل برنامج إلو تحديث عبر winget. سكّر البرامج المفتوحة. بدك تكمّل؟")) return;
            Work(() =>
            {
                string output;
                var code = Util.Run("winget", "upgrade --all --silent --accept-source-agreements --accept-package-agreements --disable-interactivity", out output, Encoding.UTF8);
                return (code == 0 ? "✓ خلص التحديث.\n" : "خلص، بس في برامج ما تحدّثت.\n") + output;
            });
        }

        void InstallSelf()
        {
            if (!Ask("رح ينتسخ RestAura على Program Files وينعمل إلو اختصار على سطح المكتب وقائمة ابدأ. بدك تكمّل؟")) return;
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RestAura");
                var exe = Path.Combine(dir, "RestAura.exe");
                var self = System.Reflection.Assembly.GetExecutingAssembly().Location;
                Directory.CreateDirectory(dir);
                if (!self.Equals(exe, StringComparison.OrdinalIgnoreCase)) File.Copy(self, exe, true);
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (var place in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs })
                {
                    dynamic link = shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(place), "RestAura.lnk"));
                    link.TargetPath = exe;
                    link.WorkingDirectory = dir;
                    link.Save();
                }
                ShowResult("✓ تنصّب على " + dir);
            }
            catch (Exception ex) { Say("ما زبط: " + ex.Message); }
        }

        // Optional push to the phone through ntfy.sh, only when a topic was typed in.
        static void Notify(string message)
        {
            var topic = (Options.PhoneTopic ?? "").Trim();
            if (topic.Length < 6 || !topic.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')) return;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var web = new WebClient()) web.UploadData("https://ntfy.sh/" + topic, Encoding.UTF8.GetBytes(message));
                }
                catch (Exception) { }
            });
        }

        // ---------- step by step ----------
        void Wizard()
        {
            var panel = new StackPanel { Margin = new Thickness(26) };
            var box = Dialog("خطوة بخطوة", 560, 440, panel);
            Action<string, string, string[], Action<int>> step = (title, text, buttons, pick) =>
            {
                panel.Children.Clear();
                panel.Children.Add(new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
                panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Brush("#A3AAB8"), Margin = new Thickness(0, 0, 0, 16) });
                for (var i = 0; i < buttons.Length; i++)
                {
                    var n = i;
                    var b = new Button { Content = buttons[i], Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 10) };
                    if (i == 0) b.Style = (Style)win.Resources["Primary"];
                    b.Click += (s, e) => pick(n);
                    panel.Children.Add(b);
                }
                Enter(panel);
            };
            step("وين إنت هلأ؟", "اختار وأنا بمشي معك.", new[] { "لسا ما فرمتت", "خلصت الفورمات" }, mode =>
            {
                if (mode == 1) { box.Close(); PickBackup(); return; }
                step("1 من 3: شو بدك تحفظ؟", "فيك تعدّل كل قسم بعدين.", new[] { "كلشي", "برامج وتعريفات وواي فاي بس" }, what =>
                {
                    if (what == 0) Preset("programs", "games", "drivers", "windows", "appsettings", "saves", "files", "wifi", "browser", "more");
                    else Preset("programs", "drivers", "wifi");
                    step("2 من 3: الأمان", "بدك كلمة سر على النسخة؟ إذا نسيتها بتضيع الملفات.", new[] { "بدون كلمة سر", "مع كلمة سر" }, secure =>
                    {
                        Find<CheckBox>("WithLock").IsChecked = secure == 1;
                        step("3 من 3: وصّل الهارد", "الأحسن هارد خارجي. بعد ما تكبس بتختار المكان.", new[] { "يلا اعمل النسخة", "خليني أراجع أول" }, go =>
                        {
                            box.Close();
                            if (go == 0) RunBackup(null);
                        });
                    });
                });
            });
            box.ShowDialog();
        }
    }
}
