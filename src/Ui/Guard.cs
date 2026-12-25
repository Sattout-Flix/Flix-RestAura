using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace RestAura
{
    // The protection page: Defender's scans, what it found, and what starts with Windows.
    public partial class App
    {
        ScrollViewer guardPage;
        StackPanel guardTop, guardFound, guardStarts;
        List<Starter> starters;

        void BuildGuard()
        {
            var page = new StackPanel();
            PageHead(page, "فحص الحماية", "الفحص بيعمله Microsoft Defender الموجود بويندوز، واللي بيلاقيه بيتعامل معه حسب إعداداته.");
            guardTop = new StackPanel();
            page.Children.Add(guardTop);
            guardFound = new StackPanel();
            page.Children.Add(guardFound);
            page.Children.Add(Heading("برامج الإقلاع"));
            guardStarts = new StackPanel();
            page.Children.Add(guardStarts);
            ShowStarters();
            guardPage = Page(page);
            // Back from Windows Security, the page says how things are now.
            win.Activated += (s, e) => { if (section == "guard" && !busy) LookAtGuard(); };
        }

        // Asking Defender takes a moment, so the page is filled in when the answer is there.
        void LookAtGuard()
        {
            if (guardTop.Children.Count == 0) Row(guardTop, "clock", "عم أسأل Defender", "لحظات...", null);
            var top = guardTop;
            var t = new Thread(() =>
            {
                var state = Guard.Look();
                var threats = Guard.Threats();
                win.Dispatcher.BeginInvoke((Action)(() => { if (top == guardTop) ShowGuard(state, threats); }));
            });
            t.IsBackground = true;
            t.Start();
        }

        void ShowGuard(Guard.State state, List<Threat> threats)
        {
            guardTop.Children.Clear();
            var update = Ghost("حدّث التعريفات", UpdateSignatures);
            update.IsEnabled = state.On;
            Row(guardTop, "shield", state.On ? "Defender شغّال" : "Defender مو شغّال",
                !state.On ? "مطفي، أو في مضاد فيروسات تاني على الجهاز. الفحص من هون مو متاح"
                : state.Updated == null ? "ما قدرت أعرف تاريخ التعريفات" : "آخر تحديث للتعريفات: \u200E" + state.Updated.Value.ToString("yyyy-MM-dd HH:mm"), update);

            if (state.On)
                Row(guardTop, state.RealTime ? "shield" : "warn", state.RealTime ? "الحماية الفورية شغّالة" : "الحماية الفورية موقوفة",
                    state.RealTime ? "بتفحص كل ملف وقت ما ينفتح أو ينزل" : "الجهاز مكشوف. شغّلها أول ما تخلص",
                    state.RealTime ? Ghost("أوقفها", () => SetProtection(false, state.Locked)) : Ghost("شغّلها", () => SetProtection(true, state.Locked)));

            guardTop.Children.Add(Heading("الفحص"));
            var quick = new Button { Content = T("فحص سريع"), Style = (Style)win.Resources["Primary"], MinWidth = 130 };
            quick.Click += (s, e) => RunScan(Guard.Kind.Quick, null);
            var full = Ghost("فحص كامل", () => RunScan(Guard.Kind.Full, null));
            var folder = Ghost("اختار مجلد", () =>
            {
                if (busy) return;
                var dir = PickFolder("اختار المجلد اللي بدك تفحصه");
                if (dir != null) RunScan(Guard.Kind.Folder, dir);
            });
            foreach (var b in new[] { quick, full, folder }) { b.IsEnabled = state.On; b.MinWidth = 130; }
            Row(guardTop, "search", "الأماكن المعرّضة", "دقايق قليلة", quick);
            Row(guardTop, "disk", "كل الجهاز", "ممكن ياخد ساعة أو أكتر", full);
            Row(guardTop, "files", "مجلد محدد", "مثل مجلد النسخة قبل ما ترجّعها", folder);

            guardFound.Children.Clear();
            guardFound.Children.Add(Heading("التهديدات"));
            if (threats == null) { Row(guardFound, "question", "ما قدرت أقرأ سجل Defender", "بدها صلاحية مسؤول", null); return; }
            if (threats.Count == 0) { Row(guardFound, "check", "ما في تهديدات مسجّلة", null, null); return; }
            if (threats.Any(t => t.Active))
            {
                var remove = new Button { Content = T("أزل التهديدات"), Style = (Style)win.Resources["Primary"], MinWidth = 130 };
                remove.Click += (s, e) => RemoveThreats(threats.Where(t => t.Active).ToList());
                Row(guardFound, "warn", "في تهديدات لسا على الجهاز", "Defender بيشيلها كلها مرة وحدة", remove);
            }
            foreach (var t in threats.Take(30))
                Row(guardFound, t.Active ? "warn" : "check", t.Name, (t.Active ? "لسا موجود" : "تعامل معه Defender") + (t.Where.Length > 0 ? "\n\u202A" + t.Where + "\u202C" : ""), null);
        }

        // Runs while the program waits under its cover; it can be stopped, not paused.
        void GuardWork(string title, string sub, Action work, Action done)
        {
            if (busy) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<Button>("BtnPause").Visibility = Visibility.Collapsed;
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay(title, sub);
            Background(work, () => { done(); LookAtGuard(); });
        }

        void RunScan(Guard.Kind kind, string folder)
        {
            var code = 0;
            var output = "";
            List<Threat> threats = null;
            GuardWork("Defender عم يفحص", kind == Guard.Kind.Full ? "ممكن ياخد ساعة أو أكتر" : "لحظات...",
                () => { code = Guard.Scan(kind, folder, out output); threats = Guard.Threats(); },
                () =>
                {
                    if (Util.Cancel) { Status("توقّف الفحص"); return; }
                    var active = threats == null ? 0 : threats.Count(t => t.Active);
                    Status(code == 0 && active == 0 ? "خلص الفحص" : "خلص الفحص، وفي شي بدو انتباه");
                    if (code == 0 && active == 0) Say("✓ خلص الفحص وما في شي ضل بدو معالجة.");
                    else if (code == 0 || code == 2) Say("⚠ خلص الفحص، وفي شي بدو انتباه. شوف قسم «التهديدات».");
                    else Say("✗ الفحص ما اشتغل.\n\u202A" + output.Trim() + "\u202C");
                });
        }

        void UpdateSignatures()
        {
            var fine = false;
            GuardWork("عم أحدّث التعريفات", "لحظات...", () => fine = Guard.Update(),
                () => { if (!Util.Cancel) Say(fine ? "✓ التعريفات محدّثة." : "✗ ما قدرت أحدّث التعريفات. تأكد من النت."); });
        }

        void RemoveThreats(List<Threat> active)
        {
            if (busy || !Ask("رح يشيل Defender هالتهديدات من الجهاز:\n\n" + string.Join("\n", active.Take(8).Select(t => t.Name)) + "\n\nبدك تكمّل؟")) return;
            var fine = false;
            GuardWork("Defender عم يشيل التهديدات", "لحظات...", () => fine = Guard.Remove(),
                () => Say(fine ? "✓ انشالت التهديدات. أعد تشغيل الجهاز." : "✗ ما قدرت أشيلها. افتح «أمن Windows» وشيلها من هناك."));
        }

        void SetProtection(bool on, bool locked)
        {
            if (busy) return;
            if (!on && !Ask("⚠ إذا وقّفت الحماية الفورية، أي ملف ضار بتفتحه أو بتنزله ممكن يشتغل بدون ما حدا يوقفه، ويسرق كلمات السر أو يشفّر ملفاتك.\nوقّفها بس إذا في سبب واضح، وارجع شغّلها بعده. ويندوز ممكن يشغّلها لحاله بعد فترة.\n\nبدك توقّفها؟")) return;
            if (locked) { OpenSecurity(); return; }
            var fine = false;
            GuardWork(on ? "عم أشغّل الحماية الفورية" : "عم أوقّف الحماية الفورية", "لحظات...", () => fine = Guard.SetRealTime(on),
                () => { if (!fine) OpenSecurity(); });
        }

        void OpenSecurity()
        {
            if (Message("ويندوز ما بيسمح للبرامج تغيّر الحماية الفورية لأن «الحماية من العبث» مفعّلة. فيك تغيّرها إنت من «أمن Windows».", "shield", null, 0, "افتح أمن Windows", "ارجع") == 0)
                Util.Open("windowsdefender://threatsettings");
        }

        void RemoveStarter(Starter s)
        {
            if (busy || !Ask("رح ينشال «" + s.Name + "» من الإقلاع. البرنامج نفسه بيضل على الجهاز.\nبدك تكمّل؟")) return;
            if (!Startup.Remove(s)) { Say("✗ ما قدرت أشيله. بدها صلاحية مسؤول."); return; }
            starters.Remove(s);
            ShowStarters();
            Status("انشال من الإقلاع");
        }

        // The folder of the program, or the nearest one above it that is still there.
        static string FolderOf(string file)
        {
            try
            {
                if (!Path.IsPathRooted(file)) return null;
                var at = Path.GetDirectoryName(Path.GetFullPath(file));
                while (at != null && !Directory.Exists(at)) at = Path.GetDirectoryName(at);
                return at;
            }
            catch (Exception) { return null; }
        }

        void ShowStarters()
        {
            guardStarts.Children.Clear();
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            var settings = Ghost("إعدادات الإقلاع", () => Util.Open("ms-settings:startupapps"));
            settings.Margin = new Thickness(0, 0, 10, 0);
            both.Children.Add(settings);
            both.Children.Add(Ghost(starters == null ? "راجع الإقلاع" : "راجع من جديد", ReviewStartup));
            Row(guardStarts, "power", starters == null ? "شو بيشتغل مع ويندوز؟" : "بيشتغل مع ويندوز: " + starters.Count + "، بدها انتباه: " + starters.Count(s => s.Worries.Count > 0),
                "المراجعة بتقرأ بس. التنبيه مو معناه إنه فيروس، معناه اتأكد منه", both);
            if (starters == null) return;
            foreach (var s in starters)
            {
                var one = s;
                var actions = new StackPanel { Orientation = Orientation.Horizontal };
                var folder = FolderOf(s.File);
                if (folder != null)
                {
                    var open = Ghost("افتح المكان", () => Util.Open(folder));
                    open.Margin = new Thickness(0, 0, 10, 0);
                    actions.Children.Add(open);
                }
                actions.Children.Add(Ghost("احذف من الإقلاع", () => RemoveStarter(one)));
                var why = s.Worries.Count > 0 ? string.Join(" · ", s.Worries.ToArray()) : s.From;
                Row(guardStarts, s.Worries.Count > 0 ? "warn" : "check", s.Name, why + "\n\u202A" + s.Command.Replace("\"", "").Trim() + "\u202C", actions);
            }
        }

        void ReviewStartup()
        {
            List<Starter> found = null;
            GuardWork("عم أراجع برامج الإقلاع", "لحظات...", () => found = Startup.Look(), () => { starters = found; ShowStarters(); });
        }
    }
}
