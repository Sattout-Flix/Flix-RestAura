using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RestAura
{
    // The bar under the title that says there is a new version and fills while it arrives, and what is new after an update.
    public partial class App
    {
        Release found;
        int fetched = -1;        // percent while it is downloaded
        string fetchError;
        bool ending;
        Border updateFill;

        // Twice a day while it is open, and only for a copy that was installed.
        void WatchUpdates()
        {
            if (!Updates.Installed) return;
            var t = new Thread(() =>
            {
                Updates.Tidy();
                var last = DateTime.MinValue;
                while (true)
                {
                    if (Options.Updates && DateTime.UtcNow - last > TimeSpan.FromHours(12))
                        try
                        {
                            var r = Updates.Check();
                            last = DateTime.UtcNow;
                            // One that did not start here is not offered again by itself.
                            if (r != null && r.version != Updates.Failed) win.Dispatcher.BeginInvoke((Action)(() => Offer(r)));
                        }
                        catch (Exception) { }   // without a connection it is tried again
                    Thread.Sleep(TimeSpan.FromMinutes(20));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Offer(Release r)
        {
            if (fetched >= 0 || ending) return;
            found = r;
            fetchError = null;
            DrawUpdate();
        }

        void DrawUpdate()
        {
            var bar = Find<Grid>("UpdateBar");
            bar.Children.Clear();
            updateFill = null;
            bar.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
            if (found == null) return;
            var bad = fetchError != null;
            var busyBar = fetched >= 0 || ending;
            var red = Options.Light ? "#B42318" : "#F87171";

            var back = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Background = (Brush)win.Resources["CardFill"] };
            var tint = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1) };
            if (bad) { tint.Background = Brush("#1EF87171"); tint.BorderBrush = Brush("#73F87171"); }
            else { tint.SetResourceReference(Border.BackgroundProperty, "AccentSoft"); tint.SetResourceReference(Border.BorderBrushProperty, "AccentEdge"); }
            bar.Children.Add(back);
            bar.Children.Add(tint);
            if (busyBar)
            {
                updateFill = new Border { CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.42 };
                updateFill.SetResourceReference(Border.BackgroundProperty, "Accent");
                bar.Children.Add(updateFill);
                bar.SizeChanged -= FillUpdate;
                bar.SizeChanged += FillUpdate;
            }

            var row = new DockPanel { Margin = new Thickness(18, 6, 7, 6) };
            bar.Children.Add(row);
            var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            if (bad) dot.Fill = Brush(red); else dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Accent");
            row.Children.Add(dot);
            if (!busyBar)
            {
                var go = new Button { Content = T(bad ? "جرّب مرة تانية" : "حدّث هلأ"), Style = (Style)win.Resources["Primary"], Padding = new Thickness(20, 7, 20, 7), Margin = new Thickness(12, 0, 0, 0) };
                go.Click += (s, e) => GetUpdate();
                DockPanel.SetDock(go, Dock.Right);
                row.Children.Add(go);
            }
            else if (!ending)
            {
                var percent = new TextBlock { Name = "Percent", FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
                DockPanel.SetDock(percent, Dock.Right);
                row.Children.Add(percent);
                updateFill.Tag = percent;
            }
            row.Children.Add(new TextBlock { Text = T(bad ? "ما زبط التحديث: " + fetchError : ending ? "عم أركّب التحديث. البرنامج بيسكّر وبيرجع يفتح لحاله" : fetched >= 0 ? "عم ينزل التحديث" : "في تحديث جديد: " + found.version), FontWeight = FontWeights.SemiBold, FontSize = 14.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            FillUpdate(null, null);
        }

        // Only the width and the number change while it comes.
        void FillUpdate(object sender, SizeChangedEventArgs e)
        {
            if (updateFill == null) return;
            var part = ending ? 100 : Math.Max(0, fetched);
            var all = Find<Grid>("UpdateBar").ActualWidth;
            updateFill.Width = part == 0 ? 0 : Math.Min(all, Math.Max(28, all * part / 100));
            var percent = updateFill.Tag as TextBlock;
            if (percent != null) percent.Text = "\u200E" + part + "%";
        }

        // Reading what is on the computer may be cut short; a backup or a restore may not.
        bool InTheWay { get { return busy && !scanning; } }

        void GetUpdate()
        {
            if (InTheWay) { Say("في شغل ماشي هلأ. حدّث بعد ما يخلص."); return; }
            if (!Updates.Installed)
            {
                if (Message("هالنسخة مو مثبّتة على الجهاز، فما بتقدر تتحدّث لحالها. نزّل ملف التثبيت من صفحة المشروع.", "offline", null, 0, "افتح الصفحة", "ارجع") == 0) Util.Open(Updates.Project + "/releases/latest");
                return;
            }
            var release = found;
            fetched = 0;
            fetchError = null;
            DrawUpdate();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string error = null, setup = null;
                try { setup = Updates.Fetch(release, p => win.Dispatcher.BeginInvoke((Action)(() => { if (fetched < 0) return; fetched = p; FillUpdate(null, null); }))); }
                catch (WebException) { error = "تأكد من النت"; }
                catch (InvalidDataException) { error = "الملف ما وصل كامل"; }
                catch (Exception) { error = "ما قدرت أكتب على القرص"; }
                win.Dispatcher.BeginInvoke((Action)(() =>
                {
                    fetched = -1;
                    fetchError = error;
                    DrawUpdate();
                    if (error != null) return;
                    // Something may have been started while it was coming.
                    if (InTheWay) { fetchError = "خلص الشغل الماشي أول"; DrawUpdate(); return; }
                    try { Updates.Start(setup); }
                    catch (Exception) { fetchError = "ما فتح ملف التثبيت"; DrawUpdate(); return; }
                    ending = true;
                    DrawUpdate();
                    var leave = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
                    leave.Tick += (s, e) => { leave.Stop(); Application.Current.Shutdown(); };
                    leave.Start();
                }));
            });
        }

        // The row on the About page.
        void UpdateRow(Panel page)
        {
            Button look = null;
            var line = new TextBlock { FontSize = 13.5, Foreground = Brush("#A6AEBD"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            look = Ghost("دوّر على تحديث", () =>
            {
                look.IsEnabled = false;
                line.Text = T("لحظات...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Release r = null;
                    string text = null;
                    try { r = Updates.Check(); text = r == null ? "عندك آخر نسخة" : "في تحديث جديد"; }
                    catch (Exception) { text = "ما قدرت أوصل لصفحة التحديث"; }
                    win.Dispatcher.BeginInvoke((Action)(() => { look.IsEnabled = true; line.Text = T(text); if (r != null) Offer(r); }));
                });
            });
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            both.Children.Add(line);
            both.Children.Add(look);
            var failed = Updates.Failed;
            Row(page, "tag", "الإصدار", failed == null ? "\u200E" + VersionText : "النسخة " + failed + " ما اشتغلت على جهازك، فرجعت نسختك القديمة", both);
        }

        // ---------- what is new ----------
        // Once after each update. A new person has the guide for that.
        void News()
        {
            var before = Options.SeenVersion;
            if (before == VersionText) return;
            var first = string.IsNullOrEmpty(before) && !Options.SeenGuide;
            Options.SeenVersion = VersionText;
            SaveOptions();
            if (first) return;
            List<string[]> list = null;
            try
            {
                using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("news.json"), System.Text.Encoding.UTF8))
                {
                    var all = new JavaScriptSerializer().Deserialize<Dictionary<string, Dictionary<string, List<string[]>>>>(s.ReadToEnd());
                    if (all.ContainsKey(VersionText)) list = all[VersionText][Lang.Code];
                }
            }
            catch (Exception) { }
            if (list == null) return;
            var panel = new StackPanel { Margin = new Thickness(24, 4, 24, 24) };
            panel.Children.Add(new TextBlock { Text = "\u200E" + VersionText, Foreground = Brush("#A6AEBD"), Margin = new Thickness(0, 0, 0, 12) });
            foreach (var n in list) Row(panel, n[0], n[1], n[2], null);
            var ok = new Button { Content = T("تمام"), Style = (Style)win.Resources["Primary"], Margin = new Thickness(0, 6, 0, 0) };
            panel.Children.Add(ok);
            var box = Dialog("شو الجديد", 560, 0, panel);
            ok.Click += (s, e) => box.Close();
            box.ShowDialog();
        }
    }
}
