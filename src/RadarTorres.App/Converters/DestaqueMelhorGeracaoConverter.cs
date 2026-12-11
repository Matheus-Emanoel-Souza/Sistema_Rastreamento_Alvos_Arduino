using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace RadarTorres.App.Converters;

/// <summary>
/// Pinta a linha da tabela de gerações cujo melhor fitness é o melhor da sessão.
/// values[0] = melhor fitness da linha; values[1] = melhor fitness da sessão; values[2] = a
/// tabela está mostrando a sessão atual (nos "registros salvos" não há destaque, pois o melhor
/// da sessão não é o melhor daquela lista).
/// </summary>
public sealed class DestaqueMelhorGeracaoConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 3
            && values[0] is double linha && values[1] is double melhor && values[2] is bool sessao
            && sessao && melhor > 0 && Math.Abs(linha - melhor) < 1e-9)
        {
            return Application.Current.TryFindResource("Selection.Subtle") as Brush ?? Brushes.Transparent;
        }
        return Brushes.Transparent;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
