using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LunaStore.App
{
    sealed class WrapPanel : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            double x = 0;
            double y = 0;
            double rowHeight = 0;
            double maxWidth = 0;
            foreach (UIElement child in Children)
            {
                child.Measure(new Size(availableSize.Width, availableSize.Height));
                var desired = child.DesiredSize;
                if (x > 0 && x + desired.Width > availableSize.Width)
                {
                    maxWidth = maxWidth > x ? maxWidth : x;
                    y += rowHeight;
                    x = 0;
                    rowHeight = 0;
                }
                if (desired.Height > rowHeight) rowHeight = desired.Height;
                x += desired.Width;
            }
            maxWidth = maxWidth > x ? maxWidth : x;
            y += rowHeight;
            return new Size(maxWidth, y);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double x = 0;
            double y = 0;
            double rowHeight = 0;
            foreach (UIElement child in Children)
            {
                var desired = child.DesiredSize;
                if (x > 0 && x + desired.Width > finalSize.Width)
                {
                    y += rowHeight;
                    x = 0;
                    rowHeight = 0;
                }
                child.Arrange(new Rect(x, y, desired.Width, desired.Height));
                if (desired.Height > rowHeight) rowHeight = desired.Height;
                x += desired.Width;
            }
            return finalSize;
        }
    }
}
