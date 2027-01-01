using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Converters;

[ValueConversion(typeof(LicenseStatus), typeof(Brush))]
public sealed class LicenseStatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is LicenseStatus status)
        {
            var app = Application.Current;
            return status switch
            {
                LicenseStatus.Available => app.TryFindResource("Brush.Success"),
                LicenseStatus.Assigned => app.TryFindResource("Brush.Primary"),
                LicenseStatus.Used => app.TryFindResource("Brush.Gold"),
                LicenseStatus.Expired => app.TryFindResource("Brush.Danger"),
                LicenseStatus.Revoked => app.TryFindResource("Brush.TextMuted"),
                _ => app.TryFindResource("Brush.TextMuted")
            };
        }
        return Application.Current.TryFindResource("Brush.TextMuted");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

[ValueConversion(typeof(LicenseStatus), typeof(string))]
public sealed class LicenseStatusToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is LicenseStatus status)
        {
            return status switch
            {
                LicenseStatus.Available => "متاح",
                LicenseStatus.Assigned => "مخصص",
                LicenseStatus.Used => "مستخدم",
                LicenseStatus.Expired => "منتهي",
                LicenseStatus.Revoked => "ملغى",
                _ => "غير معروف"
            };
        }
        return "غير معروف";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
