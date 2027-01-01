namespace EdsDcfNet.Validation;

/// <summary>Recognises mode-specific factory mappings by their object families, independently of PDO number.</summary>
internal static class Cia408PdoMappings
{
    internal static void Check(ProfileCheckContext context, int offset, bool modular, uint flags, int mode)
    {
        var resolution = (flags >> 13) & 3;
        if (resolution == 0 || !Cia408ProfileChecker.SupportsMode(flags, resolution, mode))
            return;

        // Table 53: 11b uses narrow valve parameters and wide drive parameters.
        var wide = resolution == 2 || mode is >= 6 and <= 12;
        var receive = Layout(mode, wide, offset, transmit: false);
        // §8.4.1 allows manufacturer-defined TPDO layouts on modular devices.
        var transmit = modular ? null : Layout(mode, wide, offset, transmit: true);
        var start = FactoryPdoMapping.PdoOffset(offset);
        var slots = modular ? 0x40 : 0x200;
        for (var slot = start; slot < start + slots; slot++)
        {
            Compare(context, 0x1600 + slot, receive);
            if (transmit is not null)
                Compare(context, 0x1A00 + slot, transmit);
        }
    }

    // CiA 408 v2.2.0 Tables 13 and 32. Mapping 1 consists of the first word only.
    internal static uint[] Layout(int mode, bool wide, int offset, bool transmit)
    {
        var direction = transmit ? 1 : 0;
        var width = wide ? 32u : 16u;
        var control = ((uint)(offset + direction + (wide ? 0x6044 : 0x6040)) << 16) | width;
        uint Process(int index, uint bits) => ((uint)(offset + index + direction) << 16) | 0x100u | bits;

        return mode switch
        {
            1 when transmit => new[] { control },
            1 or 2 => new[] { control, Process(wide ? 0x6308 : 0x6300, width) },
            3 when transmit => new[] { control },
            3 or 4 => new[] { control, Process(wide ? 0x6388 : 0x6380, width) },
            5 when !wide => new[] { control, Process(0x6300, 16), Process(0x6380, 16) },
            6 when !transmit => new[] { control, Process(0x6480, 32) },
            7 => new[] { control, Process(0x6500, 32) },
            8 => new[] { control, Process(0x6580, 32) },
            9 or 10 => new[] { control, Process(0x6600, 32) },
            13 => new[] { control, Process(wide ? 0x6708 : 0x6700, width) },
            // Table 31 preserves two 16-bit values behind the wide status word.
            14 when !wide || transmit => new[] { control, Process(0x6700, 16), Process(0x6380, 16) },
            _ => new[] { control },
        };
    }

    private static void Compare(ProfileCheckContext context, int index, uint[] expected)
    {
        var mapping = FactoryPdoMapping.Find(context, index);
        if (mapping?.Count is not { } count || (count != 1 && count != expected.Length))
            return;

        // Direction changes the low bit of each index. Ignore it, the order, sub-index
        // and width only for recognition. Require every distinct family exactly once.
        const uint familyMask = 0xFFFE0000;
        var seen = 0;
        for (var sub = 1; sub <= count; sub++)
        {
            if (mapping.Word(sub) is not { } word)
                return;
            for (var i = 0; i < count; i++)
                if ((word & familyMask) == (expected[i] & familyMask))
                    seen |= 1 << i;
        }
        if (seen != (1 << (int)count) - 1)
            return;

        for (var sub = 1; sub <= count; sub++)
            mapping.CheckWord(sub, expected[sub - 1], "CiA 408");
    }
}
