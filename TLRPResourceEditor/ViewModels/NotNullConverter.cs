using System;
using System.Globalization;
using System.Windows.Data;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>true when the bound value is not null; used to enable panels once something is selected.</summary>
    public class NotNullConverter : IValueConverter
    {
        public static readonly NotNullConverter Instance = new NotNullConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value != null;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
