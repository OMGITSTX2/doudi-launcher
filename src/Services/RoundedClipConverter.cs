using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DoudiLauncher.Services;

/// <summary>
/// Gives a box a clip with round corners. The picture and the dark wash are cut by the same
/// shape, so no thin line or square corner shows at the edges.
/// </summary>
public sealed class RoundedClipConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not double width || values[1] is not double height) return null;
        if (width <= 0 || height <= 0) return null;

        var radius = 16.0;
        if (parameter is string text)
            double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out radius);

        return new RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
