namespace EdsDcfNet.Validation;

/// <summary>A member of a pump object. Mandatory applies when the object is present.</summary>
internal sealed record Cia450Member(ProfileEntry Entry, bool Mandatory);

/// <summary>A pump object. Lists hold up to 254 equal members and only describe the first one.</summary>
internal sealed record Cia450Object(uint ObjectType, int Minimum, int Maximum, bool IsList, IReadOnlyList<Cia450Member> Members);

/// <summary>CiA 450 v1.0.1 clauses 12 to 14 with the record structures of clause 11.</summary>
internal static class Cia450Profile
{
    private const uint Var = 7;
    private const uint Array = 8;
    private const uint Record = 9;

    private static readonly Dictionary<int, Cia450Object> Objects = Build();

    internal static IEnumerable<int> Indices => Objects.Keys;

    internal static Cia450Object? Find(int index) => Objects.TryGetValue(index, out var found) ? found : null;

    // Clause 13.1: each pump type implements the mandatory generic objects. Clause 14 adds optional ones only.
    internal static readonly IReadOnlyList<int> Required = [0x6000, 0x6001, 0x6002, 0x6003, 0x6005, 0x6007, 0x6026, 0x6027];

    /// <summary>
    /// The 6003h member with the physical unit of a rotodynamic measurement, or 0. Tables of 633Ah and 633Dh
    /// print the pressure unit; their counterparts 633Bh and 633Ch name frequency and torque.
    /// </summary>
    internal static int Unit(int index) => index switch
    {
        >= 0x6320 and <= 0x632B or 0x6352 or 0x6353 => 0x01,
        >= 0x6340 and <= 0x634D or 0x6354 or 0x6355 => 0x02,
        >= 0x6366 and <= 0x636B => 0x03,
        >= 0x6360 and <= 0x6365 => 0x04,
        0x635C or 0x635D => 0x05,
        0x632C or 0x632D or 0x6356 or 0x6357 => 0x06,
        0x6338 or 0x6339 => 0x08,
        0x633A or 0x633B => 0x09,
        0x633C or 0x633D => 0x0A,
        0x6336 or 0x6337 or 0x6358 or 0x6359 => 0x0C,
        0x632E or 0x632F => 0x0D,
        0x6330 or 0x6331 => 0x0E,
        0x6332 or 0x6333 => 0x0F,
        _ => 0
    };

    /// <summary>Reserved values of writable entries. 80h to FFh stay manufacturer-specific in enumerations.</summary>
    internal static ProfileProblem? Problem(int index, int sub, ulong value, bool rotodynamic)
    {
        var reserved = (index, sub) switch
        {
            (0x6005, 1) or (0x6026, 1) or (0x6310, 1) => (value & 0xF8) != 0,
            (0x600D, 2) or (0x6023, 3) or (0x6305, 5) => (value & 0xFE) != 0,
            (0x6303, 3) => (value & 0xFC) != 0,
            // Upper byte of an object reference.
            (0x6023, 2) or (0x6024, 2) or (0x639C, 8) => (value & 0xFF000000) != 0,
            (0x6005, 2) or (0x6305, 1 or 6) or (0x6310, 2) => value is >= 3 and <= 0x7F,
            (0x6305, 3 or 9) => value is >= 4 and <= 0x7F,
            // Table 71 only defines the control modes of rotodynamic pumps.
            (0x600A, 0x0D) => rotodynamic && value is >= 0x0B and <= 0x7F,
            (0x6303, 1 or 2) => value is >= 0x0B and <= 0x7F,
            _ => false
        };
        return reserved ? new("PRF003.cia450-reserved-value", "reserves this value.") : null;
    }

    private static Dictionary<int, Cia450Object> Build()
    {
        var objects = new Dictionary<int, Cia450Object>();

        // Members in sub-index order: data type (B, W, D unsigned 8, 16, 32; I INTEGER16; R REAL32; S VISIBLE_STRING;
        // T TIME_OF_DAY; X DOMAIN), access (r, w), PDO mapping (- no, ? optional, + default), ! if mandatory, =default.
        const string codes = "Dr-! Dr-! Dr-! Dr-! Dr-! Dr-! Dr-! Dr-! Dr- Dr- Dr- Dr- Dr-! Dr-! Dr-! Dr-! Dr-! Dr-!";
        Add(Array, 18, 18, codes, 0x6000, 0x6001, 0x6002);
        Add(Array, 1, 15, "Dw-!=0x004E0000 Dw-=0x00050000 Dw-=0x00260000 Dw-=0x00040000 Dw-=0x00240000 Dw-=0x00594800 "
            + "Dw-=0xFDA10000 Dw-=0x00004700 Dw-=0x00200000 Dw-=0x00560000 Dw-=0x00A00000 Dw-=0x00010000 Dw-=0x004C4800 "
            + "Dw-=0xFD025900 Dw-=0xFA580300", 0x6003);
        Add(Array, 1, 2, "Bw+!=0 Bw?=0", 0x6005);
        Add(Array, 7, 7, "Sr-! Sr-! Sr-! Sr- Sr- Sr- Sr-!", 0x6007);
        Add(Var, 0, 0, "Br-", 0x6008, 0x6306, 0x6311);
        Add(Array, 1, 2, "Sw-! Sw-", 0x6009);
        Add(Record, 1, 16, "Sw-! Rw- Rw- Rw- Rw- Rw- Sw- Sw- Rw- Rw- Rw- Rw- Bw- Rw- Rw- Rw-", 0x600A);
        // The count ranges of 600Bh (1Dh), 6020h (0Bh), 6301h (1Bh) and 639Ch (07h) do not match their members.
        Add(Record, 1, 0x1D, "Sw-! Rw- Rw- Rw- Rw- Rw- Rw- Sw- Sw- Sw- Ww- Ww- Sw-", 0x600B);
        Add(Array, 1, 4, "Rr-! Rr- Rr- Rr-", 0x600C);
        Add(Record, 1, 3, "Iw+! Bw-=0 Rw-=0", 0x600D);
        Add(Record, 1, 3, "Br-! Ir- Ir+", 0x600E);
        Add(Record, 1, 2, "Br-! Dr-", 0x600F, 0x63A0, 0x63A1, 0x63A2, 0x63A3, 0x63A4);
        Add(Record, 9, 0x0C, "Sr- Br? Rr-! Rr-! Rr-! Rr-! Rr- Rr- Rr-! Rr- Rr- Rr-", 0x6020);
        Add(Record, 6, 0x0F, "Sr- Br? Rr-! Rr-! Rr-! Rr-! Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr-", 0x6021);
        Add(Record, 0x0B, 0x0D, "Sr- Br? Rr-! Rr-! Rr-! Rr-! Rr- Rr- Rr-! Rr-! Rr-! Rr- Rr-", 0x6022);
        Add(Record, 3, 5, "Dw-! Dw-! Bw-! Dw- Dw-", 0x6023);
        Add(Array, 2, 2, "Dw-! Dw-!", 0x6024);
        Add(Record, 3, 5, "Dr-! Dr-! Xr-! Tr- Br-", 0x6025);
        Add(Record, 3, 7, "Bw- Sw-! Sw-! Sw- Xw- Sw- Ww-", 0x6026);
        Add(Record, 1, 2, "Br-! Tr-", 0x6027);
        Add(Var, 0, 0, "Br+", 0x6030, 0x63B0);

        Add(Array, 1, 7, "Rw-! Rw- Rw- Rw- Rw- Rw- Rw-", 0x6300);
        Add(Record, 1, 0x1B, "Rw-! Rw- Rw- Sw- Rw- Rw- Rw- Rw- Rw- Rw- Rw-", 0x6301);
        Add(Array, 1, 0x13, "Rr-! Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr- Rr-", 0x6302);
        Add(Array, 1, 3, "Bw+!=0 Bw+=0 Bw-=0", 0x6303);
        Add(Array, 1, 2, "Br+! Br-", 0x6304);
        Add(Record, 3, 9, "Bw-=0 Bw-=0 Bw-!=0 Bw-=0 Bw-=0 Bw-=0 Tw- Dw- Bw-=0", 0x6305);
        Add(Array, 1, 254, "Sw-!", 0x6307, 0x6308, 0x6309);
        Add(Record, 1, 4, "Bw-=0 Bw-=0 Tw- Dw-", 0x6310);
        Add(Array, 1, 254, "Dw-!", 0x6392, 0x6393);
        Add(Record, 1, 5, "Sw-! Tw- Tw- Tw- Sw-", 0x6390);
        Add(Record, 1, 5, "Br-! Br- Dr- Dr- Dr-", 0x6391);
        Add(Var, 0, 0, "Br?", 0x6398, 0x6399);
        Add(Record, 1, 8, "Rw-! Rw? Rw- Ww- Ww- Ww- Ww- Dw-=0x0002639C", 0x639C);
        Add(Record, 1, 4, "Br-! Sr- Rr- Rr-", 0x639D);
        Add(Record, 1, 2, "Br?! Dr-", 0x63A5);

        // Measurements: the configuration (limits and hysteresis) at an even index, value and status after it.
        for (var index = 0x6320; index <= 0x637A; index += 2)
        {
            if (index is 0x633E or 0x634E or 0x635E or 0x637C)
                continue;
            var type = index switch { 0x636C or 0x6374 => "B", 0x6372 => "W", >= 0x6376 => "D", _ => "R" };
            Add(Array, 1, 3, type + "w?!=0 " + type + "w?=0 " + type + "w-=0", index);
            Add(type == "B" ? Array : Record, 1, 2, type + "r?! Br?", index + 1);
        }

        return objects;

        void Add(uint objectType, int minimum, int maximum, string members, params int[] indices)
        {
            var parsed = members.Split(' ').Select(Parse).ToArray();
            foreach (var index in indices)
                objects.Add(index, new(objectType, minimum, maximum, maximum == 254, parsed));
        }
    }

    private static Cia450Member Parse(string text)
    {
        ushort type = text[0] switch { 'B' => 5, 'W' => 6, 'D' => 7, 'I' => 3, 'R' => 8, 'S' => 9, 'T' => 0x0C, _ => 0x0F };
        bool? mapping = text[2] switch { '-' => false, '+' => true, _ => null };
        // CiA 306 also spells the access of mappable writable entries rwr or rww.
        var access = text[1] == 'r' ? "ro" : mapping == false ? "rw" : "rw|rwr|rww";
        var equals = text.IndexOf('=');
        return new(new(type, access, mapping, equals < 0 ? null : text[(equals + 1)..]), text.Contains('!'));
    }
}
