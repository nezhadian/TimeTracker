using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace TimeTracker.Controls;

public sealed class WrapPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var limit = availableSize.Width;
        if (double.IsInfinity(limit) || limit <= 0)
            limit = AncestorWidth();

        double width = 0, height = 0, rowWidth = 0, rowHeight = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(limit, double.PositiveInfinity));
            var size = child.DesiredSize;
            if (rowWidth > 0 && rowWidth + size.Width > limit)
            {
                width = Math.Max(width, rowWidth);
                height += rowHeight;
                rowWidth = 0;
                rowHeight = 0;
            }

            rowWidth += size.Width;
            rowHeight = Math.Max(rowHeight, size.Height);
        }

        width = Math.Max(width, rowWidth);
        height += rowHeight;
        if (!double.IsInfinity(availableSize.Width) && availableSize.Width > 0)
            width = Math.Min(width, availableSize.Width);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0, y = 0, rowHeight = 0;
        var limit = finalSize.Width > 0 ? finalSize.Width : AncestorWidth();
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > limit)
            {
                y += rowHeight;
                x = 0;
                rowHeight = 0;
            }

            child.Arrange(new Rect(x, y, size.Width, size.Height));
            x += size.Width;
            rowHeight = Math.Max(rowHeight, size.Height);
        }

        return finalSize;
    }

    double AncestorWidth()
    {
        DependencyObject? node = this;
        while (node is not null)
        {
            if (node is FrameworkElement element && element.ActualWidth > 1 && node is not WrapPanel)
                return element.ActualWidth;
            node = VisualTreeHelper.GetParent(node);
        }

        return 0;
    }
}
