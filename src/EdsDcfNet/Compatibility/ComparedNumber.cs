namespace EdsDcfNet.Compatibility;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Utilities;
using EdsDcfNet.Validation;

/// <summary>
/// The number a value of a file stands for. A <c>$NODEID</c> formula has another one for each node,
/// so both ends of the node-ID range are evaluated: two formulas are the same only when both agree.
/// </summary>
internal sealed class ComparedNumber
{
    /// <summary>The first end of the node-ID range.</summary>
    public const byte FirstNodeId = CanOpenNodeId.MinValue;

    /// <summary>The last end of the node-ID range.</summary>
    public const byte LastNodeId = CanOpenNodeId.MaxValue;

    private readonly ObjectValueValidator.ComparableValue _first;
    private readonly ObjectValueValidator.ComparableValue _last;

    private ComparedNumber(ObjectValueValidator.ComparableValue first, ObjectValueValidator.ComparableValue last)
        => (_first, _last) = (first, last);

    /// <summary>Reads a value; <see langword="null"/> when there is none or it is no number of its type.</summary>
    /// <param name="text">The value, trimmed; empty when the file states none.</param>
    /// <param name="dataType">The data type of the entry; without one the value is read as the number it looks like.</param>
    /// <param name="nodeId">The node the value is for; without one it is read for both ends of the range.</param>
    public static ComparedNumber? Read(string text, ushort? dataType, byte? nodeId = null)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var type = dataType.GetValueOrDefault() == 0 ? CanOpenDataType.Unsigned64 : dataType.GetValueOrDefault();
        if (type == CanOpenDataType.Boolean && (text.Equals("0x0", StringComparison.OrdinalIgnoreCase) || text.Equals("0x1", StringComparison.OrdinalIgnoreCase)))
        {
            // The reader accepts this notation, the converter does not.
            text = text.Substring(2);
        }

        try
        {
            var first = ObjectValueValidator.ComparableValue.From(CanOpenValueConverter.Parse(text, type, nodeId ?? FirstNodeId));
            var last = ObjectValueValidator.ComparableValue.From(CanOpenValueConverter.Parse(text, type, nodeId ?? LastNodeId));
            return first.HasValue ? new ComparedNumber(first.Value, last!.Value) : null;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or NotSupportedException or ArgumentException or EdsParseException)
        {
            return null;
        }
    }

    /// <summary>Whether two values say the same: the same text or the same number.</summary>
    public static bool AreSame(string before, ushort? typeBefore, string after, ushort? typeAfter, byte? nodeBefore = null, byte? nodeAfter = null)
        => string.Equals(before, after, StringComparison.Ordinal)
            || (Read(before, typeBefore, nodeBefore) is { } first && Read(after, typeAfter, nodeAfter) is { } second
                && first._first.CompareTo(second._first) == 0 && first._last.CompareTo(second._last) == 0);

    /// <summary>Whether this is below <paramref name="other"/> for any node.</summary>
    public bool IsBelow(ComparedNumber other) => _first.CompareTo(other._first) < 0 || _last.CompareTo(other._last) < 0;

    /// <summary>The number for a node as an unsigned one of up to 32 bits; <see langword="null"/> when it is none.</summary>
    public static uint? ReadUnsigned(string text, byte nodeId = FirstNodeId)
        => Read(text, CanOpenDataType.Unsigned32, nodeId) is null
            ? null
            : (uint)CanOpenValueConverter.Parse(text, CanOpenDataType.Unsigned32, nodeId);

    /// <summary>The smallest or largest number of an integer type; <see langword="null"/> for any other type.</summary>
    public static ComparedNumber? BoundOf(ushort? dataType, bool upper)
    {
        var type = dataType.GetValueOrDefault();
        var unused = 64 - CanOpenDataType.TryGetBitLength(type).GetValueOrDefault();
        if (CanOpenDataType.IsSigned(type))
        {
            return Of(upper ? long.MaxValue >> unused : long.MinValue >> unused);
        }

        return CanOpenDataType.IsUnsigned(type) ? Of(upper ? ulong.MaxValue >> unused : 0UL) : null;

        static ComparedNumber Of(object bound)
        {
            var value = ObjectValueValidator.ComparableValue.From(bound)!.Value;
            return new ComparedNumber(value, value);
        }
    }
}
