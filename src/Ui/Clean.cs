using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace RestAura
{
    // The cleaning page: look, choose, clean.
    public partial class App
    {
        ScrollViewer cleanPage;
        StackPanel cleanList;
        List<Junk> junk;

        void BuildClean()
        {
            var page = new StackPanel();
            PageHead(page, "تنظيف", "كاش وملفات مؤقتة بترجع لحالها إذا لزمت. بيفحص أول، وما بينمسح شي قبل ما تختار.");
            cleanList = new StackPanel();
            page.Children.Add(cleanList);
            page.Children.Add(Heading("حذف من الجذور"));
            Row(page, "search", "بقايا أشياء انحذفت من زمان", "مجلدات ومفاتيح واختصارات ما عاد إلها برنامج. بتختار شو ينمسح", Ghost("دوّر عليها", LookForOrphans));
            Row(page, "programs", "احذف برنامج مع بقاياه", "من سلة الزبالة جنب أي برنامج", Ghost("البرامج", () => Navigate("programs")));
            Row(page, "games", "احذف لعبة", "من سلة الزبالة جنب أي لعبة", Ghost("الألعاب", () => Navigate("games")));
            cleanPage = Page(page);
            ShowJunk();
        }

        void ShowJunk()
        {
            cleanList.Children.Clear();
            if (junk == null || junk.Count == 0)
            {
                var look = new Button { Content = T("افحص"), Style = (Style)win.Resources["Primary"], MinWidth = 120 };
                look.Click += (s, e) => LookForJunk();
                Row(cleanList, "search", junk == null ? "شو في للتنظيف؟" : "جهازك نظيف", junk == null ? "الفحص بيشوف بس، وما بيمسح شي" : "ما لقيت شي بيستاهل ينمسح", look);
                return;
            }
            var go = new Button { Style = (Style)win.Resources["Primary"], MinWidth = 150 };
            Action count = () =>
            {
                var on = junk.Where(j => j.On && j.Running == null).ToList();
                go.Content = T("نظّف") + " · " + Util.Human(on.Sum(j => j.Size));
                go.IsEnabled = on.Count > 0;
            };
            go.Click += (s, e) => CleanJunk();
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            var again = Ghost("افحص من جديد", LookForJunk);
            again.Margin = new Thickness(0, 0, 10, 0);
            both.Children.Add(again);
            both.Children.Add(go);
            Row(cleanList, "trash", "لقيت " + Util.Human(junk.Sum(j => j.Size)), "اختار شو ينمسح", both);
            foreach (var j in junk)
            {
                var one = j;
                var end = new StackPanel { Orientation = Orientation.Horizontal };
                end.Children.Add(new TextBlock { Text = Util.Human(j.Size), VerticalAlignment = VerticalAlignment.Center, Foreground = Brush("#A6AEBD"), Margin = new Thickness(0, 0, 14, 0) });
                var sw = new CheckBox { Style = (Style)win.Resources["Switch"], IsChecked = j.On && j.Running == null, IsEnabled = j.Running == null };
                System.Windows.Automation.AutomationProperties.SetName(sw, T(j.Title));
                sw.Click += (s, e) => { one.On = sw.IsChecked == true; count(); };
                end.Children.Add(sw);
                Row(cleanList, j.Icon, j.Title, j.Running != null ? "مفتوح هلأ. سكّره وافحص من جديد" : j.Note, end);
            }
            count();
        }

        void LookForJunk()
        {
            if (busy) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أفحص", "");
            List<Junk> found = null;
            Background(() => found = Cleaner.Look(Working), () =>
            {
                junk = found;
                ShowJunk();
                Status(found.Count == 0 ? "جهازك نظيف" : "لقيت " + Util.Human(found.Sum(j => j.Size)));
            });
        }

        void LookForOrphans()
        {
            if (busy) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أدوّر على البقايا", "");
            List<Leftover> old = null;
            Background(() => old = Orphans.Look(Working), () =>
            {
                if (old.Count == 0) Say("✓ ما لقيت بقايا.");
                else ChooseLeftovers("بقايا أشياء انحذفت من زمان", "هاد تخمين من الأسماء، فما علّمت إلا الاختصارات المكسورة. علّم اللي بتعرف إنك حذفته، واترك اللي مو متأكد منه.", old);
            });
        }

        void Working(string title)
        {
            win.Dispatcher.BeginInvoke((Action)(() => Find<TextBlock>("OvSub").Text = T(title)));
        }

        void CleanJunk()
        {
            if (busy) return;
            var chosen = junk.Where(j => j.On && j.Running == null).ToList();
            if (chosen.Count == 0 || !Ask("رح ينمسح نهائياً " + Util.Human(chosen.Sum(j => j.Size)) + ":\n" + string.Join("\n", chosen.Select(j => j.Title)) + "\n\nبدك تكمّل؟")) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أنظّف", "");
            long freed = 0;
            var stayed = 0;
            var skipped = new List<string>();
            List<Junk> left = null;
            Background(() => { freed = Cleaner.Clean(chosen, Working, out stayed, skipped); left = Cleaner.Look(Working); }, () =>
            {
                junk = left;
                ShowJunk();
                Status("تنظّف " + Util.Human(freed));
                Say("✓ تنظّف " + Util.Human(freed) + (stayed > 0 ? "\nضل " + stayed + " ملف لأنه مستعمل هلأ." : "") + (skipped.Count > 0 ? "\nما انمسح لأنه مفتوح: " + string.Join("، ", skipped) : ""));
            });
        }
    }
}
