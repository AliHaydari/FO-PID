using FuPid.Core.Model;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace FuPid.App.Converters;

public sealed class VerdictToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var key = value is PortVerdict verdict
            ? verdict switch
            {
                PortVerdict.Free => "SystemFillColorSuccessBrush",
                PortVerdict.OccupiedByProcess or PortVerdict.OccupiedByHttpSys => "SystemFillColorCriticalBrush",
                PortVerdict.BlockedByExclusion or PortVerdict.BlockedByReservation
                    or PortVerdict.BlockedPrivileged or PortVerdict.OccupiedByPortProxy => "SystemFillColorCautionBrush",
                _ => "SystemFillColorNeutralBrush",
            }
            : "SystemFillColorNeutralBrush";

        if (Application.Current.Resources.TryGetValue(key, out var resource) && resource is Brush brush)
            return brush;

        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
