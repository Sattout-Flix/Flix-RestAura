using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RestAura
{
    // Taking something off the computer, together with what it leaves behind.
    public partial class App
    {
        void AskRemove(Item i)
        {
            if (busy) return;
            // What is in a backup is not on this computer.
            if (restoreDir != null) { Drop(i); return; }
            string why;
            var plan = Wipe.Plan(i, out why);
            if (plan == null)
            {
                if (Message(i.Name + "\n\n" + why, "trash", null, 1, "شيله من القائمة", "ارجع") == 0) Drop(i);
                return;
            }
            plan += "\n\n«شيله من القائمة بس» ما بيغيّر شي بالجهاز، بس ما بينحفظ بالنسخة.";
            // No button has the focus: Enter alone removes nothing. The X, Esc and a press beside the card leave it all as it is.
            var answer = Message(i.Name + "\n\n" + plan, "trash", null, -1, i.Kind == "wifi" ? "انسَ الشبكة" : "احذفه من الجهاز", "شيله من القائمة بس");
            if (answer == 1) Drop(i);
            if (answer == 0) RemoveNow(i);
        }

        void RemoveNow(Item i)
        {
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أحذف", i.Name);
            Action<string> say = text => win.Dispatcher.BeginInvoke((Action)(() => { Find<TextBlock>("OvSub").Text = T(text); }));
            var good = false;
            var note = "";
            List<Leftover> left = null;
            Background(() => good = Wipe.Remove(i, say, out note, out left), () =>
            {
                if (!good) { Status("ما انحذف: " + i.Name); Say("✗ ما انحذف: " + i.Name + (note.Length > 0 ? "\n" + note : "")); return; }
                // Steam still has to be told yes, so it stays until the next scan.
                if (i.Kind != "steam")
                {
                    items.Remove(i);
                    Options.Folders.RemoveAll(f => i.Get("custom") == "1" && Paths.Tokenize(f) == i.Get("path"));
                    KeepPlace(Refresh);
                }
                Status("انحذف: " + i.Name);
                if (left.Count > 0) ChooseLeftovers(i.Name, "انحذف البرنامج، وضلّت هالأشياء منه. اختار شو ينمسح:", left);
                else Say("✓ انحذف: " + i.Name + (note.Length > 0 ? "\n" + note : i.Section == "programs" ? "\nما ترك شي وراه." : ""));
            });
        }

        void ChooseLeftovers(string title, string lead, List<Leftover> left)
        {
            var panel = new StackPanel { Margin = new Thickness(24, 4, 24, 24) };
            panel.Children.Add(new TextBlock { Text = T(lead), Foreground = Brush("#A6AEBD"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var list = new StackPanel();
            var boxes = new List<CheckBox>();
            foreach (var l in left)
            {
                var words = new StackPanel();
                words.Children.Add(new TextBlock { Text = T(l.Kind == "key" ? "مفتاح بالريجستري" : l.Kind == "file" ? "اختصار" : "مجلد") + (l.Size > 0 ? " · " + Util.Human(l.Size) : "") + (l.Used != null ? " · " + T("آخر تغيير " + Plus.Ago(l.Used)) : ""), FontWeight = FontWeights.Bold, FontSize = 13.5 });
                words.Children.Add(new TextBlock { Text = l.Path, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 12.5, Foreground = Brush("#A6AEBD"), TextWrapping = TextWrapping.Wrap });
                var box = new CheckBox { Content = words, IsChecked = l.Tick, Tag = l, Foreground = Brush("#F4F6FA"), Margin = new Thickness(0, 6, 0, 6) };
                boxes.Add(box);
                list.Children.Add(box);
            }
            panel.Children.Add(new ScrollViewer { Content = list, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            panel.Children.Add(new TextBlock { Text = T("المجلدات بتروح على سلة المحذوفات، والمفاتيح بينحفظ منها نسخة أول."), Foreground = Brush("#7D869B"), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            var go = new Button { Content = T("امسح المحدد"), Style = (Style)win.Resources["Primary"], MinWidth = 130, Margin = new Thickness(5, 0, 5, 0) };
            var keep = new Button { Content = T("خليهم"), MinWidth = 104, Margin = new Thickness(5, 0, 5, 0) };
            row.Children.Add(go);
            row.Children.Add(keep);
            panel.Children.Add(row);
            var dialog = Dialog(title, 600, 0, panel);
            var clean = false;
            go.Click += (s, e) => { clean = true; dialog.Close(); };
            keep.Click += (s, e) => dialog.Close();
            dialog.ShowDialog();
            var chosen = boxes.Where(b => b.IsChecked == true).Select(b => (Leftover)b.Tag).ToList();
            if (!clean || chosen.Count == 0) return;
            WipeLeftovers(chosen, failed => { });
        }

        void WipeLeftovers(List<Leftover> chosen, Action<List<string>> then)
        {
            Util.Cancel = false;
            SetBusy(true);
            Find<ProgressBar>("Progress").IsIndeterminate = true;
            Overlay("عم أمسح البقايا", "");
            List<string> failed = null;
            Background(() => failed = Wipe.Clean(chosen), () =>
            {
                then(failed);
                Refresh();
                Say(failed.Count == 0 ? "✓ انمسحت كل البقايا المحددة." : "⚠ في أشياء ما انمسحت، غالباً مفتوحة:\n" + string.Join("\n", failed));
            });
        }
    }
}
