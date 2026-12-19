using System.Globalization;
using Avalonia.Data.Converters;
using GuitarTeacher.Core.Evaluation;

namespace GuitarTeacher.App.Converters;

/// <summary>Shows a tolerance profile with its values, e.g. "Normal (±80 ms, ±30 cents)".</summary>
public sealed class ToleranceLabelConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ToleranceProfile profile ? ToleranceProfiles.Label(profile) : value?.ToString();

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
