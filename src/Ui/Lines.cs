using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RestAura
{
    // The line drawings of the menu and the badges, on a field of 24 by 24, as in Flix Desk.
    public static class Lines
    {
        static string O(string x, string y, string r)
        {
            var round = double.Parse(r, System.Globalization.CultureInfo.InvariantCulture) * 2;
            // Always with a point: a computer that writes 6,4 would otherwise break the drawing.
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                " M{0},{1} m-{2},0 a{2},{2} 0 1 0 {3},0 a{2},{2} 0 1 0 -{3},0 ", x, y, r, round);
        }

        static string Box(double x, double y, double w, double h, double r)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                " M{0},{1} h{2} a{4},{4} 0 0 1 {4},{4} v{3} a{4},{4} 0 0 1 -{4},{4} h-{2} a{4},{4} 0 0 1 -{4},-{4} v-{3} a{4},{4} 0 0 1 {4},-{4} z ", x + r, y, w - 2 * r, h - 2 * r, r);
        }

        static readonly Dictionary<string, string> Data = new Dictionary<string, string>
        {
            { "home", "M4,11 L12,4 L20,11 V19 a1,1 0 0 1 -1,1 H15 V14 H9 V20 H5 a1,1 0 0 1 -1,-1 z" },
            { "programs", "M4,4 h7 v7 H4 z M13,4 h7 v7 h-7 z M4,13 h7 v7 H4 z M13,13 h7 v7 h-7 z" },
            { "games", Box(2.5, 6.5, 19, 11, 5.5) + "M8,10 v4 M6,12 h4 M15,13.3 h0.01 M17.5,10.7 h0.01" },
            { "drivers", Box(6.5, 6.5, 11, 11, 2) + "M10.5,10.5 h3 v3 h-3 z M9.5,6.5 V3.5 M14.5,6.5 V3.5 M9.5,20.5 V17.5 M14.5,20.5 V17.5 M6.5,9.5 H3.5 M6.5,14.5 H3.5 M20.5,9.5 H17.5 M20.5,14.5 H17.5" },
            { "windows", Box(3, 4, 18, 13, 2.5) + "M9,20.5 h6 M12,17 v3.5" },
            { "appsettings", "M4,7 h9 M17,7 h3 M4,17 h3 M11,17 h9" + O("15", "7", "2") + O("9", "17", "2") },
            { "saves", "M5.5,4 H16 L20,8 V18.5 a1.5,1.5 0 0 1 -1.5,1.5 H5.5 A1.5,1.5 0 0 1 4,18.5 V5.5 A1.5,1.5 0 0 1 5.5,4 z M8,4 v4.5 h6.5 V4 M7.5,20 v-6.5 h9 V20" },
            { "files", "M3,7 a2,2 0 0 1 2,-2 h4 l2,2.5 h8 a2,2 0 0 1 2,2 V17 a2,2 0 0 1 -2,2 H5 a2,2 0 0 1 -2,-2 z" },
            { "wifi", "M3,9.5 a13,13 0 0 1 18,0 M6,13 a8.7,8.7 0 0 1 12,0 M9,16.3 a4.4,4.4 0 0 1 6,0 M12,19.5 h0.01" },
            { "browser", O("12", "12", "8.5") + "M3.5,12 h17 M12,3.5 c5,5 5,12 0,17 M12,3.5 c-5,5 -5,12 0,17" },
            { "more", Box(3.5, 3.5, 17, 17, 5) + "M8,12 h0.01 M12,12 h0.01 M16,12 h0.01" },
            { "accounts", O("12", "8.5", "4") + "M4.5,20 a7.5,6.2 0 0 1 15,0" },
            { "tools", "M14.2,6.2 a4.4,4.4 0 0 1 5.6,-1.9 L17,7.1 L17.4,9 L19.2,9.3 L21,6.6 a4.4,4.4 0 0 1 -6.1,5 L8,19.4 a2.3,2.3 0 0 1 -3.4,-3.2 L12.8,9.2 a4.4,4.4 0 0 1 1.4,-3 z" },
            { "clean", "M19.5,4.5 L13,11 M9.5,9 l5.5,5.5 M9.5,9 C7.500,11.500 5.500,12.300 3.500,12.500 c1.200,4 4,6.800 8,8 c0.200,-2 1,-4 3.500,-6 M7,16 l2.500,-2" },
            { "guard", "M12,3.5 l7.5,2.8 v5.4 c0,4.4 -3,7.4 -7.5,9 c-4.5,-1.6 -7.5,-4.6 -7.5,-9 V6.3 z M9,12 l2.2,2.2 L15.2,10" },
            { "options", O("12", "12", "3.2") + O("12", "12", "6.4") + "M12,3 v2.6 M12,18.4 V21 M3,12 h2.6 M18.4,12 H21 M5.6,5.6 l1.9,1.9 M16.5,16.5 l1.9,1.9 M18.4,5.6 l-1.9,1.9 M7.5,16.5 l-1.9,1.9" },
            { "about", O("12", "12", "9") + "M12,11 v5 M12,8 h0.01" },
            { "code", "M8.5,7.5 L4,12 l4.5,4.5 M15.5,7.5 L20,12 l-4.5,4.5 M13.5,5 l-3,14" },
            { "tag", "M4,5.5 A1.5,1.5 0 0 1 5.5,4 h6 l8,8 a1.5,1.5 0 0 1 0,2.1 l-5.4,5.4 a1.5,1.5 0 0 1 -2.1,0 l-8,-8 z M8.3,8.3 h0.01" },
            { "talk", "M4,6.5 A2.5,2.5 0 0 1 6.5,4 h11 A2.5,2.5 0 0 1 20,6.5 v7 a2.5,2.5 0 0 1 -2.5,2.5 H11 l-4.5,4 v-4 A2.5,2.5 0 0 1 4,13.5 z" },
            { "paper", "M6,3.5 h8 l4.5,4.5 v12.5 H6 z M14,3.5 V8 h4.5 M9,12.5 h6 M9,16 h6" },
            { "language", "M4,6.5 h9 M8.5,4 v2.5 M11.5,6.5 c-0.8,4 -3.4,7 -7,8.7 M6,9.5 c1.3,2.6 3.2,4.4 5.6,5.5 M12.5,20 l4,-9.5 l4,9.5 M14,17 h5" },
            { "color", "M12,3.5 c3.6,4 5.5,7 5.5,9.8 a5.5,5.5 0 0 1 -11,0 c0,-2.8 1.9,-5.8 5.5,-9.8 z M9.3,13.5 a2.7,2.7 0 0 0 2.7,2.7" },
            { "moon", "M19.5,14.2 A8,8 0 1 1 9.8,4.5 a6.4,6.4 0 0 0 9.7,9.7 z" },
            { "font", "M4,19 L10,5 l6,14 M6.2,14 h7.6 M17,19 l0.01,0 M20,10 v9 M20,12.6 a3,3.2 0 1 0 0,3.8" },
            { "size", "M8,4 H4 V8 M16,4 h4 v4 M8,20 H4 v-4 M16,20 h4 v-4 M9,12 h6 M12,9 v6" },
            { "check", "M5,12.5 l4.5,4.5 L19,7.5" },
            { "disk", Box(3.5, 5, 17, 14, 3) + "M3.5,14 h17 M16.5,16.5 h0.01" },
            { "clock", O("12", "12", "8.5") + "M12,7 v5 l3.2,2" },
            { "shield", "M12,3.5 l7.5,2.8 v5.4 c0,4.4 -3,7.4 -7.5,9 c-4.5,-1.6 -7.5,-4.6 -7.5,-9 V6.3 z M9,12 l2.2,2.2 L15.2,10" },
            { "zip", "M6,3.5 h12 v17 H6 z M12,3.5 v2 M12,8 v2 M12,12.5 v4" },
            { "skip", O("12", "12", "8.5") + "M6,6 l12,12" },
            { "copy", Box(8, 8, 12, 12, 2.5) + "M16,8 V6 a2,2 0 0 0 -2,-2 H6 a2,2 0 0 0 -2,2 v8 a2,2 0 0 0 2,2 h2" },
            { "power", "M12,3.5 v8 M7,6.5 a7.8,7.8 0 1 0 10,0" },
            { "calendar", Box(4, 5.5, 16, 14.5, 2.5) + "M4,10 h16 M8.5,3.5 v4 M15.5,3.5 v4" },
            { "restart", "M19.5,12 a7.5,7.5 0 1 1 -2.2,-5.3 M17.8,3 v4 h-4" },
            { "phone", Box(7, 3, 10, 18, 2.5) + "M11,17.8 h2" },
            { "offline", "M12,4 v10 M8,10.5 l4,4 l4,-4 M5,19.5 h14" },
            { "many", "M12,4 l8,4.2 l-8,4.2 l-8,-4.2 z M4,12.2 l8,4.2 l8,-4.2 M4,16 l8,4.2 l8,-4.2" },
            { "first", "M4,6 h0.01 M4,12 h0.01 M4,18 h0.01 M8.5,6 H20 M8.5,12 H20 M8.5,18 H20" },
            { "search", O("11", "11", "6.5") + "M16,16 l4.5,4.5" },
            { "trash", "M4.5,7 h15 M9,7 V4.5 h6 V7 M6.5,7 l0.8,13 h9.4 l0.8,-13 M10.3,11 v5.5 M13.7,11 v5.5" },
            { "warn", "M12,4 L21,19.5 H3 z M12,10 v4.2 M12,16.8 h0.01" },
            { "question", O("12", "12", "9") + "M9.5,9.6 a2.6,2.6 0 1 1 3.6,2.5 c-0.8,0.4 -1.1,0.8 -1.1,1.7 M12,16.6 h0.01" },
            { "usb", Box(7.5, 9, 9, 11.5, 2.5) + "M9.5,9 V3.5 h5 V9 M11,6 h0.01 M13,6 h0.01" },
            { "chart", "M5,20 V12 M12,20 V4 M19,20 V9" },
            { "undo", "M8.5,5 L4,9.5 l4.5,4.5 M4,9.5 h10 a5.2,5.2 0 0 1 0,10.4 h-4" },
            { "split", O("6.5", "6.5", "2.6") + O("6.5", "17.5", "2.6") + "M8.7,8 L20,17 M8.7,16 L20,7" },
            { "play", "M7.5,4.5 L19,12 L7.5,19.500 z" },
            { "compare", "M4,8 h14 M14.5,4.500 L18,8 l-3.500,3.500 M20,16 H6 M9.500,12.500 L6,16 l3.500,3.500" },
        };

        public static bool Has(string key) { return key != null && Data.ContainsKey(key); }

        public static Path Draw(string key, double size)
        {
            return new Path
            {
                Data = Geometry.Parse(Data[key]), Width = 24, Height = 24, Stretch = Stretch.None, StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, StrokeDashCap = PenLineCap.Round,
                LayoutTransform = new ScaleTransform(size / 24, size / 24), FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
        }
    }
}
