using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace WindowsPet.App.Converters;

/// <summary>
/// Converts a drive value (0.0-1.0) to a color brush indicating severity.
///
/// By default (for drives where high = bad, such as Hunger and Boredom):
///   0.0 - 0.3  =>  Green  (healthy)
///   0.3 - 0.7  =>  Yellow (moderate)
///   0.7 - 1.0  =>  Red    (critical)
///
/// When the ConverterParameter is "invert" (for drives where high = good,
/// such as Energy and Mood), the color mapping is inverted:
///   0.0 - 0.3  =>  Red    (critical - low energy/mood is bad)
///   0.3 - 0.7  =>  Yellow (moderate)
///   0.7 - 1.0  =>  Green  (healthy - high energy/mood is good)
/// </summary>
public class DriveToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush GreenBrush = new(Color.FromRgb(166, 227, 161));
    private static readonly SolidColorBrush YellowBrush = new(Color.FromRgb(249, 226, 175));
    private static readonly SolidColorBrush RedBrush = new(Color.FromRgb(243, 139, 168));
    private static readonly SolidColorBrush GrayBrush = new(Color.FromRgb(128, 128, 128));

    static DriveToColorConverter()
    {
        GreenBrush.Freeze();
        YellowBrush.Freeze();
        RedBrush.Freeze();
        GrayBrush.Freeze();
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double driveValue)
            return GrayBrush;

        driveValue = Math.Clamp(driveValue, 0.0, 1.0);

        bool invert = parameter is string param &&
                      param.Equals("invert", StringComparison.OrdinalIgnoreCase);

        if (invert)
        {
            // High = good: invert so we evaluate (1 - value) against thresholds
            driveValue = 1.0 - driveValue;
        }

        // Now: low value = green (healthy), high value = red (critical)
        if (driveValue < 0.3)
            return GreenBrush;
        if (driveValue < 0.7)
            return YellowBrush;
        return RedBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException("DriveToColorConverter is one-way only.");
    }
}
