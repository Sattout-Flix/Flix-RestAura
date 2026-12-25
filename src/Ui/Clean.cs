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
            Row(page, "drivers", "تنظيف الرام", "بيرجّع الذاكرة اللي البرامج حاجزتها، بدون ما يسكّر شي. المفعول مؤقت", Ghost("نظّف الرام", CleanMemory));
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
                Button open = null;
                open = Ghost(j.Bin ? "افتح السلة" : "افتح المجلد", () => OpenJunk(one, open));
                open.Margin = new Thickness(0, 0, 14, 0);
                open.Padding = new Thickness(12, 5, 12, 5);
                open.FontSize = 13;
                end.Children.Add(open);
                var sw = new CheckBox { Style = (Style)win.Resources["Switch"], VerticalAlignment = VerticalAlignment.Center, IsChecked = j.On && j.Running == null, IsEnabled = j.Running == null };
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

        void CleanMemory()
        {
            if (busy) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أنظّف الرام", "");
            long freed = 0;
            Background(() => freed = Memory.Clean(), () =>
            {
                Status("تحرّر " + Util.Human(freed) + " من الرام");
                Say("✓ تحرّر " + Util.Human(freed) + " من الرام");
            });
        }

        void LookForOrphans()
        {
            if (busy) return;
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أدوّر على البقايا", "");
            List<Leftover> found = null;
            Background(() => found = Orphans.Look(Working), () =>
            {
                if (found.Count == 0) Say("✓ ما لقيت بقايا.");
                else ShowOld(found);
            });
        }

        // They get a page like the programs have: search, order, all or none.
        List<Item> old = new List<Item>();

        void ShowOld(List<Leftover> found)
        {
            old = found.Select(l =>
            {
                var i = new Item("old", "old" + l.Kind, l.Path.Split('\\').Last(), (l.Kind == "key" ? "مفتاح بالريجستري" : l.Kind == "file" ? "اختصار" : "مجلد") + (l.Used != null ? " · آخر تغيير " + Plus.Ago(l.Used) : "") + " · \u202A" + l.Path + "\u202C") { Size = l.Size, Selected = l.Tick };
                i.Data["path"] = l.Path;
                if (l.Kind != "key") i.Data["at"] = l.Path;
                return i;
            }).ToList();
            Watch(old);
            Status("لقيت " + old.Count + " من البقايا");
            Show("old");
        }

        static void OpenOld(Item i)
        {
            var path = i.Get("path");
            if (i.Kind == "oldfolder") Util.Open(path);
            else if (i.Kind == "oldfile") Util.Open(System.IO.Path.GetDirectoryName(path));
        }

        void CleanOld(List<Item> chosen)
        {
            if (busy || chosen.Count == 0) return;
            var names = string.Join("\n", chosen.Take(8).Select(i => i.Name)) + (chosen.Count > 8 ? "\n..." : "");
            if (!Ask("رح تنمسح هالبقايا (" + chosen.Count + "):\n" + names + "\n\nالمجلدات بتروح على سلة المحذوفات، والمفاتيح بينحفظ منها نسخة أول.\nبدك تكمّل؟")) return;
            WipeLeftovers(chosen.Select(i => new Leftover { Kind = i.Kind.Substring(3), Path = i.Get("path") }).ToList(), failed => old.RemoveAll(i => chosen.Contains(i) && !failed.Contains(i.Get("path"))));
        }

        // Opens the folder of one kind; when it has a few of them, they are shown to choose from.
        void OpenJunk(Junk j, Button from)
        {
            if (j.Bin) { Util.Open("shell:RecycleBinFolder"); return; }
            var places = Cleaner.Places(j);
            if (places.Count == 0) { Say("ما عاد في مجلد لأفتحه."); return; }
            if (places.Count == 1) { Util.Open(places[0]); return; }
            var list = new StackPanel();
            var menu = new System.Windows.Controls.Primitives.Popup { PlacementTarget = from, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 6, StaysOpen = false, AllowsTransparency = true,
                Child = new Border { Padding = new Thickness(6), CornerRadius = new CornerRadius(13), Background = Brush("#1B1F2A"), BorderBrush = Brush("#5D6880"), BorderThickness = new Thickness(1), MaxWidth = 620,
                    Child = new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } } };
            foreach (var p in places)
            {
                var place = p;
                var b = new Button { Style = (Style)win.Resources["MenuButton"], Content = new TextBlock { Text = place, FlowDirection = FlowDirection.LeftToRight, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }, ToolTip = place };
                b.Click += (s, e) => { menu.IsOpen = false; Util.Open(place); };
                list.Children.Add(b);
            }
            menu.IsOpen = true;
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
