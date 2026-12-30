using System.Buffers.Binary;
using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// Allows a version 7 UUID that a page made. Its time comes from the device's clock, and items can be in the order of their
/// IDs, so it can't be more than a day in the future. The limit is the same as in web/src/ids.ts. Change both together. It
/// can be old, because a form can stay open for days.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NewIdAttribute() : ValidationAttribute("The new ID can't be used. Check the date on your device.")
{
    public override bool IsValid(object? value) =>
        value is not Guid id
        || (id is { Version: 7, Variant: >= 8 and <= 11 } && ReadTime(id) <= DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds());

    /// <summary>The first 48 bits, in milliseconds since 1970.</summary>
    private static long ReadTime(Guid id) => (long)(BinaryPrimitives.ReadUInt64BigEndian(id.ToByteArray(bigEndian: true)) >> 16);
}
