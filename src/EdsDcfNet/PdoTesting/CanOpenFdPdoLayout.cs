namespace EdsDcfNet.PdoTesting;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>A fixed-width CANopen FD mapping entry, in bits from the start of the frame.</summary>
public sealed record CanOpenFdPdoEntry(byte MappingSubIndex, ushort Index, byte SubIndex, int StartBit, int BitLength, ushort DataType);

/// <summary>CANopen FD mapping with its minimum physical frame length. Zero entries disable a valid mapping.</summary>
public sealed record CanOpenFdPdoLayout(IReadOnlyList<CanOpenFdPdoEntry> Entries, int FrameBytes, byte? InvalidEntry, string? Problem)
{
    /// <summary>Maximum payload declared by 1042h, or 64 bytes when unspecified.</summary>
    public int MaximumFrameBytes { get; private init; } = 64;

    /// <summary>Whether a byte count can be encoded by a CAN FD DLC.</summary>
    public static bool IsFrameLength(int bytes) => bytes is >= 0 and <= 8 or 12 or 16 or 20 or 24 or 32 or 48 or 64;

    /// <summary>Reads a receive or transmit mapping. Configured values take precedence only for configurations.</summary>
    public static CanOpenFdPdoLayout Read(ObjectDictionary objects, int mappingIndex, bool configured)
    {
#if NETSTANDARD2_0
        if (objects == null)
            throw new ArgumentNullException(nameof(objects));
#else
        ArgumentNullException.ThrowIfNull(objects);
#endif
        var entries = new List<CanOpenFdPdoEntry>();
        var limit = 64u;
        if (mappingIndex is not (>= 0x1600 and <= 0x17FF or >= 0x1A00 and <= 0x1BFF)
            || !objects.Objects.TryGetValue((ushort)mappingIndex, out var mapping))
            return Invalid(null, "Missing PDO mapping record.");
        if (ReadEntry(0) is not { } count || count > 64)
            return Invalid(0, "Expected 0 to 64 mapping entries.");

        var transmit = mappingIndex >= 0x1A00;
        var direction = transmit ? ProcessDataAccess.Transmit : ProcessDataAccess.Receive;
        var bit = 0;
        if (objects.Objects.TryGetValue(0x1042, out var payload)
            && FdValue.Resolve(configured ? payload.ParameterValue : null, payload.DefaultValue, CanOpenDataType.Unsigned16) is { } text)
        {
            var size = Number(text);
            if (size is not (>= 32 and <= 64))
                return Invalid(null, "1042h must specify 32 to 64 payload bytes.");
            limit = size.Value;
        }

        for (byte i = 1; i <= count; i++)
        {
            if (ReadEntry(i) is not { } value)
                return Invalid(i, "Missing or invalid mapping value.");
            var index = (ushort)(value >> 16);
            var sub = (byte)(value >> 8);
            if (sub == 0xFF)
                return Invalid(i, "Sub-index FFh cannot be a PDO mapping target.");
            var bits = (byte)value;
            if (bits is < 8 or > 64 || bits % 8 != 0)
                return Invalid(i, "Expected 8 to 64 bits in steps of eight.");
            if (bit + bits > limit * 8)
                return Invalid(i, "Mapping exceeds the CANopen FD payload limit.");

            ushort? type;
            if (index < 0x1000)
            {
                if (transmit || sub != 0 || index is not (>= 2 and <= 7 or 0x10 or >= 0x12 and <= 0x16 or >= 0x18 and <= 0x1B))
                    return Invalid(i, "Invalid RPDO dummy or dummy used in a TPDO.");
                if (objects.DummyUsage.TryGetValue(index, out var enabled) && !enabled)
                    return Invalid(i, "The device disables this RPDO dummy type in dummyUsage.");
                type = index;
            }
            else
            {
                if (!objects.Objects.TryGetValue(index, out var target))
                    return Invalid(i, "Missing mapping target.");
                var scalar = sub == 0 && target.ObjectType is CanOpenObjectType.Var or CanOpenObjectType.DefType or CanOpenObjectType.Domain;
                target.SubObjects.TryGetValue(sub, out var element);
                type = scalar ? target.DataType : element?.DataType;
                var access = scalar ? target.FdAccess : element?.FdAccess;
                if (((access?.Pdo ?? ProcessDataAccess.None) & direction) == 0)
                    return Invalid(i, transmit ? "Target does not allow TPDO access." : "Target does not allow RPDO access.");
            }
            if (type is null or 1 || CanOpenDataType.TryGetBitLength(type.Value) != bits)
                return Invalid(i, "Mapping requires a matching fixed-width FD data type.");
            entries.Add(new(i, index, sub, bit, bits, type.Value));
            bit += bits;
        }
        var bytes = bit / 8;
        while (!IsFrameLength(bytes))
            bytes++;
        if (bytes > limit)
            return Invalid(null, "The padded frame exceeds the device payload limit at 1042h.");
        return new(entries, bytes, null, null) { MaximumFrameBytes = (int)limit };

        CanOpenFdPdoLayout Invalid(byte? sub, string message) => new(entries, 0, sub, message) { MaximumFrameBytes = (int)limit };

        uint? ReadEntry(byte key) => mapping.SubObjects.TryGetValue(key, out var s)
            ? Number(FdValue.Resolve(configured ? s.ParameterValue : null, s.DefaultValue, CanOpenDataType.Unsigned32)) : null;
    }

    internal static uint? Number(string? text)
    {
        if (text == null)
            return null;
        text = text.Trim();
        var hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return uint.TryParse(hex ? text[2..] : text, hex ? NumberStyles.HexNumber : NumberStyles.Integer,
            CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}
