namespace DragonAI.Converters;
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var b = value is bool bv && bv;
        if (parameter?.ToString() == "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;
}
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value != null ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ConfidenceToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double d) return new SolidColorBrush(Colors.Gray);
        return d >= 0.8 ? new SolidColorBrush(Colors.LimeGreen)
            : d >= 0.6 ? new SolidColorBrush(Colors.Orange)
            : d >= 0.4 ? new SolidColorBrush(Colors.OrangeRed)
            : new SolidColorBrush(Colors.Crimson);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class DateTimeToRelativeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DateTime dt) return "";
        var diff = DateTime.Now - dt;
        return diff.TotalSeconds < 60 ? "adesso"
            : diff.TotalMinutes < 60 ? $"{(int)diff.TotalMinutes}m fa"
            : diff.TotalHours < 24 ? $"{(int)diff.TotalHours}h fa"
            : $"{(int)diff.TotalDays}g fa";
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class DoubleToPercentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is double d ? $"{d:P0}" : "0%";
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class LogLevelToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not LogLevel lvl) return new SolidColorBrush(Colors.White);
        return lvl switch
        {
            LogLevel.Debug => new SolidColorBrush(Color.FromRgb(100, 100, 100)),
            LogLevel.Info => new SolidColorBrush(Color.FromRgb(200, 200, 255)),
            LogLevel.Warn => new SolidColorBrush(Colors.Orange),
            LogLevel.Error => new SolidColorBrush(Colors.Crimson),
            LogLevel.Critical => new SolidColorBrush(Colors.HotPink),
            _ => new SolidColorBrush(Colors.White)
        };
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
