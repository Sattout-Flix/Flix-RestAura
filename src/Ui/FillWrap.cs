using System;
using System.Windows;
using System.Windows.Controls;

namespace RestAura
{
    // Like a wrap panel, but the cells of a row share its whole width, so no empty strip is left.
    public class FillWrap : Panel
    {
        public static readonly DependencyProperty MinCellProperty = DependencyProperty.Register("MinCell", typeof(double), typeof(FillWrap),
            new FrameworkPropertyMetadata(150.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double MinCell { get { return (double)GetValue(MinCellProperty); } set { SetValue(MinCellProperty, value); } }

        public static ItemsPanelTemplate Template(double minCell)
        {
            var factory = new FrameworkElementFactory(typeof(FillWrap));
            factory.SetValue(MinCellProperty, minCell);
            return new ItemsPanelTemplate(factory);
        }

        int Columns(double width)
        {
            return double.IsInfinity(width) ? Math.Max(1, InternalChildren.Count) : Math.Max(1, (int)(width / MinCell));
        }

        double Rows(double width, Action<UIElement, Rect> place)
        {
            var columns = Columns(width);
            var cell = double.IsInfinity(width) ? MinCell : width / columns;
            double top = 0, height = 0;
            for (var i = 0; i < InternalChildren.Count; i++)
            {
                var child = InternalChildren[i];
                if (place == null) child.Measure(new Size(cell, double.PositiveInfinity));
                height = Math.Max(height, child.DesiredSize.Height);
                if (i % columns != columns - 1 && i != InternalChildren.Count - 1) continue;
                if (place != null)
                    for (var k = i - i % columns; k <= i; k++) place(InternalChildren[k], new Rect((k % columns) * cell, top, cell, height));
                top += height;
                height = 0;
            }
            return top;
        }

        protected override Size MeasureOverride(Size available)
        {
            var total = Rows(available.Width, null);
            return new Size(double.IsInfinity(available.Width) ? MinCell * InternalChildren.Count : available.Width, total);
        }

        protected override Size ArrangeOverride(Size final)
        {
            Rows(final.Width, (child, at) => child.Arrange(at));
            return final;
        }
    }
}
