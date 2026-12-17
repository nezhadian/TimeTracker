using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace TimeTracker.Converters;

public sealed class DoubleToThicknessConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, string language)
    {
        var size = value switch
        {
            double number => number,
            int number => number,
            _ => 0d
        };
        return new Thickness(size);
    }

    public object ConvertBack(object value, Type targetType, object? parameter, string language)
        => throw new NotSupportedException();
}
