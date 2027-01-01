namespace EdsDcfNet.Validation;

internal sealed partial class FdProfilePdo
{
    // CiA 406-F §7.3. TPDOs remain mandatory with manufacturer mappings.
    internal void Encoder(uint flags, bool factory)
    {
        var type = flags & 255;
        for (var ordinal = 0; ordinal < (type == 11 ? 3 : 2); ordinal++)
        {
            var map = 0x1A00 + ordinal;
            if (!factory || (flags & 0x700) != 0)
            {
                RequirePair(map, "CiA 406-F");
                continue;
            }

            // Table 17 prints :01 while Annex A describes a scalar at :00.
            if (ordinal == 2)
                Factory(map, "CiA 406-F", [0x60080040], [0x60080140]);
            else
                Factory(map, "CiA 406-F", [type == 10 ? 0x60200120u : 0x60040020u]);
        }
    }

    private void RequirePair(int map, string profile)
    {
        if (!objects.ContainsKey(Address(map - 0x200)))
            report(Address(map - 0x200), null, $"Missing {profile} PDO communication record.");
        if (!objects.ContainsKey(Address(map)))
            report(Address(map), null, $"Missing {profile} PDO mapping record.");
    }

    // CiA 410-F §6.3.1 and Tables 14–16, 20.
    internal void Inclinometer(uint flags, bool factory, Action<string> unsupported)
    {
        var type = flags & 255;
        var selection = Cia410Requirements.PdoSelection(flags);
        var wide = type >= 3;
        if (selection == 7)
        {
            // Tables 11 and 13 require TPDO 1 even when its contents are vendor-defined.
            RequirePair(0x1A00, "CiA 410-F");
            return;
        }
        if (selection != 0 && selection != (wide ? 2u : 1u))
        {
            // Tables 15 and 16 specify entries only for the corresponding classes.
            unsupported("CiA 410-F does not define this special mapping for the declared class.");
            RequirePair(0x1A00, "CiA 410-F");
            return;
        }

        uint longitudinal = wide ? 0x61100020u : 0x60100010u;
        var map = 0x1A00;
        // Table 9 prints TPDO 1 for the wide default. Prefer the explicit
        // TPDO 2 layout in Table 20 when both carry the slope.
        if (wide && selection == 0 && (CarriesSlope(0x1A01) || !CarriesSlope(0x1A00) && (Present(0x1A01) || !Present(0x1A00))))
            map++;
        if (!factory)
        {
            RequirePair(map, "CiA 410-F");
            return;
        }
        var entries = new List<uint>();
        if (selection == 1)
            entries.Add(0x65110010);
        entries.Add(longitudinal);
        if (type is 2 or 4)
            entries.Add(longitudinal + 0x00100000);
        Factory(map, "CiA 410-F", entries.ToArray());

        bool CarriesSlope(int index) => objects.TryGetValue(Address(index), out var item)
            && Number(item, 0) > 0 && Number(item, 1) == Adjust(longitudinal);
    }
}
