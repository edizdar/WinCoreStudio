using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Converters;

public sealed class RiskToLocalizedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is RiskLevel risk
            ? risk switch
            {
                RiskLevel.Safe => LocalizationService.T("Güvenli", "Safe"),
                RiskLevel.Moderate => LocalizationService.T("Orta", "Moderate"),
                _ => LocalizationService.T("Dikkat", "Caution")
            }
            : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class RiskToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is RiskLevel risk)
        {
            return risk switch
            {
                RiskLevel.Safe => new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                RiskLevel.Moderate => new SolidColorBrush(Color.FromRgb(245, 158, 11)),
                _ => new SolidColorBrush(Color.FromRgb(239, 68, 68))
            };
        }
        return Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolToStatusBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true
            ? new SolidColorBrush(Color.FromRgb(16, 185, 129))
            : new SolidColorBrush(Color.FromRgb(148, 163, 184));

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolToOnOffTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true
            ? LocalizationService.T("Açık", "On")
            : LocalizationService.T("Kapalı", "Off");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolToVisConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolToVisConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        (value?.ToString()?.ToLowerInvariant()) switch
        {
            "danger" => new SolidColorBrush(Color.FromRgb(239, 68, 68)),
            "warn" => new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            "success" => new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            _ => new SolidColorBrush(Color.FromRgb(59, 130, 246))
        };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
