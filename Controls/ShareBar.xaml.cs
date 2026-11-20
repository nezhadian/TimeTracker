using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TimeTracker.Controls;

public sealed partial class ShareBar : UserControl
{
    public static readonly DependencyProperty ShareProperty = DependencyProperty.Register(
        nameof(Share),
        typeof(double),
        typeof(ShareBar),
        new PropertyMetadata(0d, (d, _) => ((ShareBar)d).Redraw()));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill),
        typeof(Brush),
        typeof(ShareBar),
        new PropertyMetadata(null, (d, _) => ((ShareBar)d).Redraw()));

    public ShareBar()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Redraw();
    }

    public double Share
    {
        get => (double)GetValue(ShareProperty);
        set => SetValue(ShareProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    void Redraw()
    {
        Indicator.Background = Fill;
        var share = Share;
        if (double.IsNaN(share) || share < 0)
            share = 0;
        if (share > 1)
            share = 1;

        var width = Track.ActualWidth * share;
        if (share > 0 && width < 4 && Track.ActualWidth >= 4)
            width = 4;
        Indicator.Width = width;
    }
}
