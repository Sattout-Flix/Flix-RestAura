using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace RestAura
{
    public partial class App
    {
        class Node { public string Rel; public CheckBox Box; public bool IsDir; }

        // Lists one folder level; sub folders fill in when opened.
        void Fill(ItemCollection into, string root, string rel, List<Node> nodes, ICollection<string> unticked, bool parentOn)
        {
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(Tree.Long(Path.Combine(root, rel))).GetFileSystemInfos().OrderBy(e => !(e is DirectoryInfo)).ThenBy(e => e.Name).ToList(); }
            catch (Exception) { return; }
            foreach (var e in entries)
            {
                var child = rel.Length == 0 ? e.Name : rel + "\\" + e.Name;
                var box = new CheckBox { Content = e.Name, IsChecked = parentOn && !unticked.Contains(child), Foreground = Brush("#F4F6FA"), Margin = new Thickness(2) };
                var node = new TreeViewItem { Header = box };
                var info = new Node { Rel = child, Box = box, IsDir = e is DirectoryInfo };
                nodes.Add(info);
                if (info.IsDir)
                {
                    node.Items.Add("...");
                    var loaded = false;
                    node.Expanded += (s, a) =>
                    {
                        a.Handled = true;
                        if (loaded) return;
                        loaded = true;
                        node.Items.Clear();
                        Fill(node.Items, root, info.Rel, nodes, unticked, box.IsChecked == true);
                    };
                }
                into.Add(node);
            }
        }

        // Before a backup: choose what inside a folder is left out.
        void BrowseFolder(Item item)
        {
            var root = Paths.Expand(item.Get("path"));
            var unticked = new HashSet<string>((item.Get("skip") ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            var nodes = new List<Node>();
            var tree = new TreeView { Background = Brush("#14171F"), BorderThickness = new Thickness(0), Margin = new Thickness(14) };
            Fill(tree.Items, root, "", nodes, unticked, true);
            var ok = new Button { Content = T("تمام"), Style = (Style)win.Resources["Primary"] };
            var open = new Button { Content = T("افتح المجلد"), ToolTip = T("بيفتح بمستكشف ويندوز"), Margin = new Thickness(0, 0, 10, 0) };
            open.Click += (s, e) => Util.Open(root);
            var foot = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(open, Dock.Left);
            foot.Children.Add(open); foot.Children.Add(ok);
            var dock = new DockPanel();
            DockPanel.SetDock(foot, Dock.Bottom);
            dock.Children.Add(foot); dock.Children.Add(tree);
            var box = Dialog("شيل الصح عن اللي ما بدك ياه: " + item.Name, 620, 640, dock);
            ok.Click += (s, e) => box.DialogResult = true;
            if (box.ShowDialog() != true) return;
            foreach (var n in nodes)
                if (n.Box.IsChecked == true) unticked.Remove(n.Rel); else unticked.Add(n.Rel);
            item.Data["skip"] = string.Join("|", unticked);
            item.Status = unticked.Count > 0 ? "مستثنى: " + unticked.Count : "";
        }

        // After a backup: copy chosen files out of one item without restoring everything.
        void TakeFiles(Item item)
        {
            try
            {
                var saved = Engine.Saved(restoreDir, item);
                var reader = item.Get("enc") != null ? vault : Vault.Plain;
                var names = Engine.IsPacked(item) ? reader.List(saved + ".rae") : Tree.Files(saved, false);
                var search = new TextBox { Margin = new Thickness(14, 14, 14, 6), Padding = new Thickness(8) };
                var list = new ListBox { Margin = new Thickness(14, 0, 14, 0), SelectionMode = SelectionMode.Multiple, FlowDirection = FlowDirection.LeftToRight };
                var chosen = new HashSet<string>();
                Action show = () =>
                {
                    list.Items.Clear();
                    foreach (var n in names.Where(n => n.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0).Take(500))
                    {
                        var c = new CheckBox { Content = n.Replace("_", "__"), Tag = n, IsChecked = chosen.Contains(n) };
                        c.Click += (s, e) => { if (c.IsChecked == true) chosen.Add((string)c.Tag); else chosen.Remove((string)c.Tag); };
                        list.Items.Add(c);
                    }
                };
                search.TextChanged += (s, e) => show();
                show();
                var ok = new Button { Content = T("طالع المحدد على مجلد"), Style = (Style)win.Resources["Primary"], Margin = new Thickness(14) };
                var dock = new DockPanel();
                DockPanel.SetDock(search, Dock.Top); DockPanel.SetDock(ok, Dock.Bottom);
                dock.Children.Add(search); dock.Children.Add(ok); dock.Children.Add(list);
                var box = Dialog(item.Name + " (" + names.Count + " ملف، ابحث لتلاقي)", 700, 660, dock);
                ok.Click += (s, e) => box.DialogResult = true;
                if (box.ShowDialog() != true || chosen.Count == 0) return;
                var to = PickFolder("وين بدك تحط الملفات؟");
                if (to == null) return;
                var failed = 0;
                if (Engine.IsPacked(item)) failed = reader.Extract(saved + ".rae", to, false, chosen);
                else
                    foreach (var n in chosen)
                    {
                        var target = Tree.Long(Path.Combine(to, n));
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(Tree.Long(Path.Combine(saved, n)), target, true);
                    }
                Say("طلع " + (chosen.Count - failed) + " ملف على:\n" + to);
            }
            catch (Exception ex) { Say("ما قدرت أفتح الملفات: " + ex.Message); }
        }
    }
}