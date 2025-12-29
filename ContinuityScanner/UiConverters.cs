using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;
using Continuity.Core; // Link to the brain

namespace ContinuityScanner
{
    public class DependencyToolTipConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is List<string> dependencies && dependencies.Count > 0)
            {
                return "Impacts these files:\n• " + string.Join("\n• ", dependencies);
            }
            return "No immediate downstream impacts detected.";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class CurrencyConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is decimal amount)
            {
                string currencyCode = CurrencyService.Instance.ActiveCurrencyCode;
                return CurrencyService.Instance.FormatCurrency(amount, currencyCode);
            }
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}