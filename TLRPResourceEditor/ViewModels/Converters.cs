using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>Green for a percentage over 100, red under 100, white for exactly 100.</summary>
    public class PercentBrushConverter : IValueConverter
    {
        public static readonly PercentBrushConverter Instance = new PercentBrushConverter();
        private static readonly Brush Better = Frozen(0xD5, 0xF2, 0xDF), Worse = Frozen(0xFB, 0xDC, 0xD9);

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var n = value is int ? (int)value : 100;
            return n > 100 ? Better : n < 100 ? Worse : Brushes.White;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }

    /// <summary>Visible for true, no space taken for false.</summary>
    public class ShowConverter : IValueConverter
    {
        public static readonly ShowConverter Instance = new ShowConverter();
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool && (bool)value ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
