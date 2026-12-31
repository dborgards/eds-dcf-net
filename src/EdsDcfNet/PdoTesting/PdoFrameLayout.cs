namespace EdsDcfNet.PdoTesting;

using System.Globalization;
using System.Numerics;
using EdsDcfNet.Compatibility;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>Reads the places of the mapped objects in the frame of a PDO.</summary>
internal static class PdoFrameLayout
{
    internal static IReadOnlyList<PdoSignal>? ForFrame(ObjectDictionary objects, PdoTestCase test,
        bool configured, byte? nodeId, CanOpenProtocol protocol, out CanOpenFdPdoLayout? fd)
    {
        fd = null;
        if (protocol == CanOpenProtocol.CanOpenCc)
            return test.Frame.Count <= 8 ? Read(objects, test.MappingIndex, configured, nodeId) : null;

        var layout = fd = CanOpenFdPdoLayout.Read(objects, test.MappingIndex, configured);
        if (layout.Problem != null || layout.FrameBytes == 0
            || test.Frame.Count > layout.MaximumFrameBytes || !CanOpenFdPdoLayout.IsFrameLength(test.Frame.Count))
            return null;
        return layout.Entries.Select(e => new PdoSignal(e.MappingSubIndex, e.Index, e.SubIndex,
            e.StartBit, e.BitLength, e.DataType) { IsFd = true }).ToList();
    }

    private const int MaxFrameBits = 64;
    private const int MaxEntries = 64;
    private const int FirstObjectIndex = 0x1000;

    /// <summary>
    /// The entries of a mapping parameter in the order of the frame, those that fill a gap included.
    /// <see langword="null"/> when no frame can be read with it: there is no mapping, it is off or a
    /// multiplexed one, an entry is missing or no number, or it is longer than a frame. Behind an
    /// entry whose length is not known no place is certain.
    /// </summary>
    /// <param name="objects">The object dictionary.</param>
    /// <param name="mappingIndex">Index of the mapping parameter.</param>
    /// <param name="configured">Whether configured values count before default values.</param>
    /// <param name="nodeId">The node for <c>$NODEID</c> formulas; <see langword="null"/> when it is not known.</param>
    public static IReadOnlyList<PdoSignal>? Read(ObjectDictionary objects, int mappingIndex, bool configured, byte? nodeId)
    {
        if (mappingIndex is not ((>= 0x1600 and <= 0x17FF) or (>= 0x1A00 and <= 0x1BFF))
            || !objects.Objects.TryGetValue((ushort)mappingIndex, out var mapping)
            || Number(mapping, 0, configured, nodeId) is not { } count
            || count is 0 or > MaxEntries)
        {
            return null;
        }

        var signals = new List<PdoSignal>();
        var bit = 0;
        for (byte entry = 1; entry <= count; entry++)
        {
            if (Number(mapping, entry, configured, nodeId) is not { } value)
                return null;

            var index = (ushort)(value >> 16);
            var subIndex = (byte)(value >> 8);
            var length = (int)(value & 0xFF);
            if (length == 0 || bit + length > MaxFrameBits)
                return null;

            signals.Add(new PdoSignal(entry, index, subIndex, bit, length, index < FirstObjectIndex ? index : DataTypeOf(objects, index, subIndex)));
            bit += length;
        }

        return signals;
    }

    private static uint? Number(CanOpenObject mapping, byte subIndex, bool configured, byte? nodeId)
    {
        if (!mapping.SubObjects.TryGetValue(subIndex, out var entry))
            return null;

        var text = (configured && !string.IsNullOrWhiteSpace(entry.ParameterValue) ? entry.ParameterValue : entry.DefaultValue)?.Trim() ?? string.Empty;
        return nodeId is null && NodeIdFormula.IsFormula(text)
            ? null
            : ComparedNumber.ReadUnsigned(text, nodeId ?? CanOpenNodeId.MinValue);
    }

    private static ushort? DataTypeOf(ObjectDictionary objects, ushort index, byte subIndex)
    {
        if (!objects.Objects.TryGetValue(index, out var found))
            return null;

        if (found.SubObjects.Count == 0)
            return subIndex == 0 ? found.DataType : null;

        return found.SubObjects.TryGetValue(subIndex, out var entry) ? entry.DataType : null;
    }
}

/// <summary>An object at its place in the frame of a PDO.</summary>
/// <param name="MappingSubIndex">Sub-index of the entry in the mapping parameter.</param>
/// <param name="Index">Index of the object; below 0x1000 a data type that fills a gap.</param>
/// <param name="SubIndex">Sub-index of the object.</param>
/// <param name="StartBit">The first bit; bit 0 is the lowest of byte 0.</param>
/// <param name="BitLength">Number of bits, 1 to 64.</param>
/// <param name="DataType">The data type; <see langword="null"/> when the file does not say.</param>
internal sealed record PdoSignal(byte MappingSubIndex, ushort Index, byte SubIndex, int StartBit, int BitLength, ushort? DataType)
{
    internal bool IsFd { get; init; }

    /// <summary>The value in a frame; <see langword="null"/> when the frame ends before it does.</summary>
    public PdoValue? Read(IReadOnlyList<byte> frame)
    {
        if (StartBit + BitLength > frame.Count * 8)
            return null;

        // CiA 301: the lowest byte goes first.
        ulong pattern = 0;
        for (var i = 0; i < BitLength; i++)
        {
            var bit = StartBit + i;
            pattern |= (ulong)((frame[bit / 8] >> (bit % 8)) & 1) << i;
        }

        return new PdoValue(DataType, BitLength, pattern);
    }
}

/// <summary>The value of a mapped object in a frame.</summary>
/// <param name="DataType">The data type; <see langword="null"/> when it is not known.</param>
/// <param name="BitLength">Number of bits.</param>
/// <param name="Pattern">The bits.</param>
internal sealed record PdoValue(ushort? DataType, int BitLength, ulong Pattern)
{
    // REAL needs its exact length; an integer is read in the length that is mapped.
    private bool IsSingle => DataType == CanOpenDataType.Real32 && BitLength == 32;

    private bool IsReal => IsSingle || (DataType == CanOpenDataType.Real64 && BitLength == 64);

    private bool IsSigned => CanOpenDataType.IsSigned(DataType.GetValueOrDefault());

    private bool IsUnsigned => DataType == CanOpenDataType.Boolean || CanOpenDataType.IsUnsigned(DataType.GetValueOrDefault());

    private BigInteger Integer => IsSigned ? (long)(Pattern << (64 - BitLength)) >> (64 - BitLength) : Pattern;

    private double Real => ToReal(Pattern);

    /// <summary>
    /// Whether this is the value that <paramref name="expected"/> says. The number counts, not the data
    /// type or the number of bits. An integer is compared exactly, also with a REAL. A number with a
    /// decimal point or an exponent stands for the REAL closest to it, because few have an exact one.
    /// </summary>
    /// <param name="expected">A decimal number, or <c>0x…</c> for the pattern of the bits.</param>
    public bool Matches(string expected)
    {
        var text = expected.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            // The zero of the prefix stays: without it the first digit could be read as a sign.
            return BigInteger.TryParse(text.Remove(1, 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var pattern)
                && text.Length > 2
                && pattern < BigInteger.One << BitLength
                && pattern == Pattern;
        }

        // Not as in a device description, where a leading zero makes a number octal.
        if (BigInteger.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
            return IsReal ? IsWhole(Real) && new BigInteger(Real) == integer : Integer == integer;

        return IsReal && TryParseReal(text.Replace(',', '.'), out var real) && Real.Equals(real);
    }

    /// <summary>The value as text that <see cref="Matches"/> takes for the same value.</summary>
    public override string ToString()
        => IsReal ? (IsWhole(Real) ? new BigInteger(Real).ToString(CultureInfo.InvariantCulture)
                : IsSingle ? ((float)Real).ToString("R", CultureInfo.InvariantCulture)
                : TextOf(Real))
            : IsSigned || IsUnsigned ? Integer.ToString(CultureInfo.InvariantCulture)
            : "0x" + Pattern.ToString("X" + ((BitLength + 3) / 4).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string TextOf(double real)
    {
        var text = real.ToString("R", CultureInfo.InvariantCulture);
#if NETSTANDARD2_0
        // On .NET Framework, "R" loses the last digit of a few numbers.
        if (!double.Parse(text, CultureInfo.InvariantCulture).Equals(real))
            return real.ToString("G17", CultureInfo.InvariantCulture);
#endif
        return text;
    }

    private double ToReal(ulong pattern)
        => IsSingle ? BitConverter.ToSingle(BitConverter.GetBytes((uint)pattern), 0) : BitConverter.Int64BitsToDouble((long)pattern);

    // Read as REAL32 straight away: by way of REAL64 it could be rounded twice.
    private bool TryParseReal(string text, out double real)
    {
        bool isNumber;
        if (IsSingle)
        {
            isNumber = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var single);
            real = single;
        }
        else
        {
            isNumber = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out real);
        }

        // A number that is too large is infinite on some runtimes and none on others.
        return isNumber && (!double.IsInfinity(real) || text.Contains("inf", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsWhole(double real) => !double.IsInfinity(real) && Math.Floor(real).Equals(real) && !double.IsNaN(real);
}
