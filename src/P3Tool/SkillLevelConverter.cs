using System.Globalization;
using System.Windows.Data;
using Diagnostic;

namespace P3Tool;

/// <summary>Zeigt Fähigkeitspunkte als Stufe an. Werte: Punkte, Schalter „mit Nachkommastelle“.</summary>
public sealed class SkillLevelConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values[0] is byte points
            ? CaptainInfo.FormatLevel(points, values[1] is true)
            : string.Empty;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}