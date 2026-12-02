using System.ComponentModel;
using System.Globalization;

namespace MathComps.Shared.Configuration;

/// <summary>
/// Reads a time zone from its IANA name, so a setting written as the name binds as the zone itself and a name the
/// machine doesn't know fails the binding.
/// </summary>
public sealed class TimeZoneInfoConverter : TypeConverter
{
    /// <summary>
    /// Makes this the converter every <see cref="TimeZoneInfo"/> is read with. Calling it again changes nothing.
    /// </summary>
    public static void Register()
    {
        // Already the zone's converter, nothing to add
        if (TypeDescriptor.GetConverter(typeof(TimeZoneInfo)) is TimeZoneInfoConverter)
            return;

        // The zone read through this converter from now on
        TypeDescriptor.AddAttributes(typeof(TimeZoneInfo), new TypeConverterAttribute(typeof(TimeZoneInfoConverter)));
    }

    /// <inheritdoc/>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        // A name, or whatever the base reads
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc/>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
        // The machine's zone of that name, which throws for a name it doesn't know
        value is string name
            ? TimeZoneInfo.FindSystemTimeZoneById(name)
            : base.ConvertFrom(context, culture, value);
}
