using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace DesktopFrance.Converters
{
    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is not bool boolValue)
                return Visibility.Collapsed;

            bool invert = parameter is string s && s.Equals("Reverse", StringComparison.OrdinalIgnoreCase);
            if (invert) boolValue = !boolValue;

            return boolValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            if (value is Visibility v) return v == Visibility.Visible;
            return false;
        }
    }
}
