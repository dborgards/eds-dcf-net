namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>CiA 404-1 §8.5 refers to the original CiA 404 v1.2.0 §§6.3.4–6.3.13.</summary>
internal static class Cia404PdoMappings
{
    private static readonly (int Index, uint[] Words)[] Layouts =
    {
        (0x1600, [0x9F500120, 0x6F520108]),
        (0x1A00, [0x91300120, 0x61500108, 0x66000108]),
        (0x1601, [0x74020110, 0x64120110, 0x64250108]),
        (0x1A01, [0x64100110, 0x74000110, 0x64270108, 0x66000108]),
        (0x1602, [0x9F510120, 0x6F530108]),
        (0x1A02, [0x66000108, 0x66010108, 0x66030108]),
        (0x1603, [0x62000108, 0x62000208, 0x62000308, 0x62000408, 0x62000508, 0x62000608, 0x62000708, 0x62000808]),
        (0x1A03, [0x60000108, 0x60000208, 0x60000308, 0x60000408, 0x60000508, 0x60000608, 0x60000708, 0x60000808]),
        (0x1604, [0x61600108, 0x64250108])
    };

    internal static void Check(ProfileCheckContext context, int offset, bool multiple, uint? factory)
    {
        var slot = FactoryPdoMapping.PdoOffset(offset);
        FactoryPdoMapping.CheckDisabled(context, slot, multiple, 0, "CiA 404");
        if (factory is not { } flags || (flags & 0x8000) != 0)
            return;
        foreach (var (index, words) in Layouts)
        {
            context.Optional(index + slot - 0x200);
            context.Optional(index + slot);
            var communication = Hex(index + slot - 0x200);
            CheckDefault(2, 255);
            CheckDefault(3, 0);
            CheckDefault(5, index == 0x1A00 ? 1000u : 0u);

            var mapping = FactoryPdoMapping.Find(context, index + slot);
            if (mapping?.Count is not { } count)
                continue;
            // TPDO 1 has an optional alarm byte. The original tables also assign
            // the multiplexed RPDO's sentinel count to 1604h.
            if (index == 0x1604 && count == 255)
                continue;
            if (index != 0x1A00 || count != 2)
                mapping.CheckFixedCount(words.Length, "CiA 404");
            for (var sub = 1; sub <= words.Length && sub <= count; sub++)
            {
                if (!multiple || words[sub - 1] >> 16 < 0x6800)
                    mapping.CheckWord(sub, words[sub - 1] + ((uint)offset << 16), "CiA 404");
            }

            void CheckDefault(int sub, uint expected)
            {
                if (context.Document.Get(communication + "sub" + Hex(sub)) is { } entry && entry.Get("DefaultValue") is not null)
                    context.CheckNumber(entry, "DefaultValue", expected);
            }
        }
    }
}
