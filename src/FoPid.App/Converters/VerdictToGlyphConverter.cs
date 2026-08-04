using FoPid.Core.Model;
using Microsoft.UI.Xaml.Data;

namespace FoPid.App.Converters;

public sealed class VerdictToGlyphConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is PortVerdict verdict
            ? verdict switch
            {
                PortVerdict.Free => "\uE73E",
                PortVerdict.OccupiedByProcess => "\uE783",
                PortVerdict.OccupiedByHttpSys => "\uE774",
                PortVerdict.BlockedByExclusion => "\uE7BA",
                PortVerdict.BlockedByReservation => "\uE72E",
                PortVerdict.BlockedPrivileged => "\uE72E",
                PortVerdict.OccupiedByPortProxy => "\uE8AB",
                _ => "\uE9CE",
            }
            : "\uE9CE";

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
