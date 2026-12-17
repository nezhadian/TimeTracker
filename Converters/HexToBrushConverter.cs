using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using TimeTracker.Services;

namespace TimeTracker.Converters;

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, string language)
    {
        if (value is not string hex)
            return new SolidColorBrush(Microsoft.UI.Colors.LightGray);
        if (hex.Equals("Transparent", StringComparison.OrdinalIgnoreCase))
            return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        if (hex.Equals("ThemeCard", StringComparison.OrdinalIgnoreCase))
            return ThemeBrush("CardBackgroundFillColorDefaultBrush");
        if (hex.Equals("ThemeStroke", StringComparison.OrdinalIgnoreCase))
            return ThemeBrush("CardStrokeColorDefaultBrush");
        if (hex.Equals("ThemeText", StringComparison.OrdinalIgnoreCase))
            return ThemeBrush("TextFillColorPrimaryBrush");
        return ColorUtil.ToBrush(hex);
    }

    static Brush ThemeBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Brush brush)
            return brush;
        return new SolidColorBrush(Microsoft.UI.Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object? parameter, string language)
        => throw new NotSupportedException();
}