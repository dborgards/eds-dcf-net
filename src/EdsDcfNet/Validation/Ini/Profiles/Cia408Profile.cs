namespace EdsDcfNet.Validation;

/// <summary>Numeric constraints transcribed from CiA 408 v2.2.0 (2024-09-12).</summary>
internal static class Cia408Profile
{
    // Explicit reservations in §§9.4.9, 9.7.2, 9.14 and 9.18. Other gaps are not inferred.
    internal static readonly IReadOnlyList<ushort> Reserved = new ushort[]
    {
        0x605F, 0x6280, 0x63A4, 0x63C0, 0x63C1, 0x63C2, 0x63C3, 0x63C4, 0x63C5, 0x63C6,
        0x63E0, 0x63E1, 0x63E2, 0x6460, 0x6461, 0x6462,
    };

    // §9.3.2–9.3.9, Tables 74–95. A null mapping allows either EDS boolean value.
    internal static readonly IReadOnlyList<Cia408Scalar> Scalars = new Cia408Scalar[]
    {
        new(0x6040, new(6, "rw", 1, "0")),
        new(0x6041, new(6, "ro", 1)),
        new(0x6042, new(2, "rw|ro", null)),
        new(0x6043, new(2, "rw|ro", null)),
        new(0x6044, new(7, "rw", 1, "0")),
        new(0x6045, new(7, "ro", 1)),
        new(0x604E, new(6, "ro", 1)),
        new(0x604F, new(2, "rw|ro", null)),
        new(0x640D, new(7, "rw", null, "0x00010001")), // §9.16.2, Table 635
    };

    // These are process-value records, not the complete controller/conditioning catalogue.
    // "ir"/"ir32" is not an SI-unit code: no invented unit default for those records.
    internal static readonly IReadOnlyList<Cia408Record> Records = new Cia408Record[]
    {
        new(0x6300, new(3, "rw", null, "0"), null, "0", true), // §9.8.2
        new(0x6301, new(3, "ro", 1), null, "0"), // §9.8.3
        new(0x6308, new(4, "rw", null, "0"), null, "0"), // §9.8.5
        new(0x6309, new(4, "ro", 1), null, "0"), // §9.8.6
        new(0x6380, new(3, "rw", null, "0"), null, "0"), // §9.12.2
        new(0x6381, new(3, "ro", 1), null, "0"), // §9.12.3
        new(0x6388, new(4, "rw", null, "0"), null, "0"), // §9.12.5
        new(0x6389, new(4, "ro", 1, "0"), null, "0"), // §9.12.6 explicitly gives 0
        new(0x640E, new(3, "ro", 1, "0"), null, "0"), // §9.16.3
        new(0x6700, new(3, "rw", null, "0"), "0xA9", "-3"), // §9.21.2
        new(0x6701, new(3, "ro", 1), "0xA9", "-3"), // §9.21.3
        new(0x6708, new(4, "rw", null, "0"), "0xA9", "-3"), // §9.21.5
        new(0x6709, new(4, "ro", 1), "0xA9", "-3"), // §9.21.6
        new(0x6780, new(4, "rw", null, "0"), "0x24", "-3"), // §9.31.2 overrides Figure 4's reserved range
        new(0x6781, new(4, "ro", 1), "0x24", "-3"), // §9.31.3
        new(0x6480, new(4, "rw", null, "0"), "0xA1", "-3"), // §9.32.2
        new(0x6500, new(4, "rw", null, "0"), "0xA1", "-3"), // §9.37.2
        new(0x6501, new(4, "ro", 1), "0xA1", "-3"), // §9.37.3
        new(0x6580, new(4, "rw", null, "0"), "0x4E", "-3"), // §9.42.2
        new(0x6581, new(4, "ro", 1), "0x4E", "-3"), // §9.42.3
        new(0x6600, new(4, "rw", null, "0"), "0x01", "-6"), // §9.47.2
        new(0x6601, new(4, "ro", 1), "0x01", "-6"), // §9.47.3
    };
}

internal sealed record Cia408Value(ushort DataType, string Access, int? Mapping, string? Default = null);
internal sealed record Cia408Scalar(ushort Index, Cia408Value Value);
internal sealed record Cia408Record(ushort Index, Cia408Value Value, string? Unit, string Prefix, bool UnitMappable = false);
