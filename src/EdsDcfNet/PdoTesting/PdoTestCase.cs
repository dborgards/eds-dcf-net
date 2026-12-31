namespace EdsDcfNet.PdoTesting;

using System.Globalization;

/// <summary>Which way a PDO goes, seen from the device.</summary>
public enum PdoDirection
{
    /// <summary>An RPDO: the device receives it.</summary>
    Receive,

    /// <summary>A TPDO: the device sends it.</summary>
    Transmit,
}

/// <summary>What a mapped object has to be in the frame of a test case.</summary>
/// <param name="Index">Index of the object.</param>
/// <param name="SubIndex">Sub-index of the object.</param>
/// <param name="Value">
/// The raw value: a decimal number, also with a leading zero, or <c>0x…</c> for the pattern of the bits.
/// </param>
public sealed record PdoExpectation(ushort Index, byte SubIndex, string Value)
{
    /// <summary>The object, for example <c>0x6041:00</c>.</summary>
    public string Address => string.Format(CultureInfo.InvariantCulture, "0x{0:X4}:{1:X2}", Index, SubIndex);
}

/// <summary>A CAN frame with the values that have to come out of it.</summary>
/// <param name="Name">What the test case is called.</param>
/// <param name="Direction">Whether the device receives or sends the PDO.</param>
/// <param name="Number">Number of the PDO, 1 to 512.</param>
/// <param name="Frame">The data bytes, up to eight for CC and up to 64 for FD.</param>
/// <param name="Expected">The values. An object that is mapped twice is listed twice, in the order of the mapping.</param>
public sealed record PdoTestCase(
    string Name,
    PdoDirection Direction,
    int Number,
    IReadOnlyList<byte> Frame,
    IReadOnlyList<PdoExpectation> Expected)
{
    /// <summary>The PDO, for example <c>TPDO1</c>.</summary>
    public string PdoName => (Direction == PdoDirection.Receive ? "RPDO" : "TPDO") + Number.ToString(CultureInfo.InvariantCulture);

    /// <summary>Index of the mapping parameter of the PDO, for example <c>0x1A00</c>.</summary>
    public int MappingIndex => (Direction == PdoDirection.Receive ? 0x1600 : 0x1A00) + Number - 1;
}

/// <summary>A value that is not the expected one.</summary>
/// <param name="Expected">What was expected.</param>
/// <param name="MappingSubIndex">The entry of the mapping parameter that maps the object; <see langword="null"/> when the PDO does not carry it.</param>
/// <param name="Actual">The value; <see langword="null"/> when the PDO does not carry the object or the frame ends before it.</param>
public sealed record PdoDeviation(PdoExpectation Expected, byte? MappingSubIndex, string? Actual)
{
    /// <summary>Formats the deviation, for example <c>0x6064:00 expected -1, got 4294967295</c>.</summary>
    public string ToDisplayString()
        => Expected.Address + " expected " + Expected.Value
            + (Actual is not null ? ", got " + Actual
                : MappingSubIndex is not null ? ", but the frame ends before it"
                : ", but the PDO does not carry the object");
}

/// <summary>What came of a test case.</summary>
/// <param name="Case">The test case.</param>
/// <param name="IsPdoMissing">
/// Whether the file has no such PDO, or none that a frame can be read with: its mapping is off,
/// multiplexed, incomplete or longer than a classic CAN frame.
/// </param>
/// <param name="Deviations">The values that are not the expected ones.</param>
public sealed record PdoTestResult(PdoTestCase Case, bool IsPdoMissing, IReadOnlyList<PdoDeviation> Deviations)
{
    /// <summary>Layout and any mapping problem for FD tests. Null for classic frames.</summary>
    public CanOpenFdPdoLayout? FdLayout { get; init; }

    /// <summary>The byte count cannot be encoded by a CAN FD data length code.</summary>
    public bool IsFrameLengthInvalid => FdLayout != null && !CanOpenFdPdoLayout.IsFrameLength(Case.Frame.Count);

    /// <summary>The physical FD frame exceeds the device payload limit at 1042h.</summary>
    public bool IsFrameTooLong => FdLayout != null && Case.Frame.Count > FdLayout.MaximumFrameBytes;

    /// <summary>The supplied FD frame ends before the complete mapping.</summary>
    public bool IsFrameTooShort { get; internal init; }

    /// <summary>Whether every value came out as expected. A test case that expects nothing does not pass.</summary>
    public bool Passed => !IsPdoMissing && !IsFrameTooShort && !IsFrameTooLong && !IsFrameLengthInvalid && Case.Expected.Count > 0 && Deviations.Count == 0;
}
