using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RestAura
{
    // The page that says who made RestAura, and what it is built on.
    public partial class App
    {
        const string Flix = "https://github.com/Sattout-Flix";
        const string Project = Updates.Project;

        ScrollViewer aboutPage;

        public static string VersionText { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        void BuildAbout()
        {
            var page = new StackPanel();
            PageHead(page, "حول", "مين عمل البرنامج، وعلى شو مبني.");

            var maker = new DockPanel();
            var logo = new Image { Source = Asset("flix.png"), Width = 96, Height = 96, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 24, 0) };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            var visit = new Button { Content = T("فليكس على GitHub"), Style = (Style)win.Resources["Primary"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0), ToolTip = Flix };
            visit.Click += (s, e) => Util.Open(Flix);
            DockPanel.SetDock(logo, Dock.Left);
            DockPanel.SetDock(visit, Dock.Right);
            maker.Children.Add(logo);
            maker.Children.Add(visit);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(new TextBlock { Text = T("من صنع فليكس"), Foreground = Brush(Options.Light ? "#B34700" : "#FFA24D"), FontWeight = FontWeights.Bold, FontSize = 13 });
            words.Children.Add(new TextBlock { Text = "FLIX", FontFamily = Heavy(), FontStyle = FontStyles.Italic, FontWeight = FontWeights.Black, FontSize = 38,
                FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left,
                Foreground = Options.Light ? Brush("#F4F6FA") : new LinearGradientBrush(Colors.White, Hex("#FFC58A"), 90) });
            words.Children.Add(new TextBlock { Text = T("RestAura بيحفظ برامجك وإعداداتك وملفاتك قبل الفورمات، وبيرجّعها بعده من قائمة وحدة."),
                TextWrapping = TextWrapping.Wrap, Foreground = Brush("#A6AEBD"), FontSize = 14, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left });
            maker.Children.Add(words);
            // In Flix's own orange, whatever the color of the program is.
            page.Children.Add(new Border { Child = maker, Padding = new Thickness(28, 24, 28, 24), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Hex("#40FF7A00")),
                Background = new LinearGradientBrush(Hex(Options.Light ? "#30FF7A00" : "#38FF7A00"), Hex("#06FF7A00"), 20), Margin = new Thickness(0, 0, 0, 12) });

            UpdateRow(page);
            Row(page, "browser", "موقع البرنامج", "صفحته على الإنترنت: جولة فيه ورابط التنزيل", Ghost("افتح", () => Util.Open(Updates.Website)));
            Row(page, "code", "المشروع على GitHub", "الكود مفتوح للكل، ومعه الشرح", Ghost("افتح", () => Util.Open(Project)));
            Row(page, "paper", "كل الإصدارات", "كل نسخة وشو تغيّر فيها", Ghost("افتح", () => Util.Open(Project + "/releases")));
            Row(page, "talk", "في مشكلة أو فكرة؟", "اكتبها على صفحة المشروع", Ghost("اكتبها", () => Util.Open(Project + "/issues")));
            Row(page, "windows", "Flix Desk", "برنامج تاني من فليكس: شكل ويندوزك من مكان واحد", Ghost("افتح", () => Util.Open(Flix + "/Flix-Desk")));

            page.Children.Add(Heading("شكرًا لكل اللي اعتمد عليهم"));
            var thanks = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -10, 0) };
            foreach (var t in new[] {
                new[] { "Microsoft winget", "تنزيل البرامج وتنصيبها" },
                new[] { "Archivo · Omnibus-Type", "خط البرنامج، برخصة OFL 1.1" },
                new[] { "Microsoft .NET · WPF", "الأدوات اللي انبنى فيها" } })
            {
                var one = new StackPanel();
                one.Children.Add(new TextBlock { Text = t[0], FontWeight = FontWeights.Bold, FontSize = 14, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                one.Children.Add(new TextBlock { Text = T(t[1]), FontSize = 13, Foreground = Brush("#7D869B"), TextWrapping = TextWrapping.Wrap });
                var card = Card(one, 14);
                card.Padding = new Thickness(16, 12, 16, 12);
                thanks.Children.Add(card);
            }
            page.Children.Add(thanks);
            aboutPage = Page(page);
        }
    }
}
