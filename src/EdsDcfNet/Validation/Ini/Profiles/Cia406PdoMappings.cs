namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Encoder TPDO defaults (406-C §7.4 and 406-F §7.3) and CC SRDO mappings (§7.3).</summary>
internal static class Cia406PdoMappings
{
    private static readonly PdoCauses Causes = new("PRF003.cia406-tpdo-highest", "PRF002.cia406-cob-id", "PRF002.cia406-tpdo-reserved");

    internal static void Check(ProfileCheckContext context, int offset, RawSection source, uint factory, bool fd)
    {
        var slot = FactoryPdoMapping.PdoOffset(offset);
        var info = context.Document.Get("DeviceInfo");
        // CiA 406-C §7.4.1 and 406-F §7.3.1 require TPDO 1 and 2 even when
        // the file claims zero. A missing count leaves the description incomplete.
        var checkMissingTpdos = info?.GetValue("NrOfTXPDO") is not null &&
            Number(info.GetValue("CompactPDO")).GetValueOrDefault() == 0;
        var type = factory & 255;
        var generic = (factory & 0x700) == 0;
        var checks = new ProfileObjectChecks(context, "CiA 406");
        var multiple = fd ? context.Document.Get("1000sub2") is not null : source.Name != "1000";
        // The manufacturer-specific range starts at PDO 5 in both directions
        // (CiA 406-C §7.4.8 and 406-F §7.3.8).
        FactoryPdoMapping.CheckDisabled(context, slot, multiple, exempt: 4, profile: "CiA 406");
        for (var ordinal = 0; ordinal < (type == 11 ? 3 : 2); ordinal++)
        {
            var index = 0x1800 + slot + ordinal;
            var communication = context.Document.Get(Hex(index));
            if (communication is not null)
            {
                context.CheckListing(index, communication);
                PdoCommunicationChecks.Check(context, checks, communication, 0x180u + ((uint)ordinal << 8), offset == 0, "CiA 406", Causes,
                    new(5, "ro|rw|const", false, ordinal == 0 ? "254" : "1", false), new(5, "rw", false, "0", false));
            }
            if (checkMissingTpdos)
            {
                context.Require(406, index, source);
                if (communication is not null)
                    context.Require(406, index + 0x200, communication);
            }

            var mapping = FactoryPdoMapping.Find(context, index + 0x200);
            if (context.Document.Get(Hex(index + 0x200)) is not { } record || mapping is null)
                continue;
            context.CheckListing(index + 0x200, record);
            context.CheckNumber(record, "ObjectType", 9);
            checks.Member(record, 0, new(5, "ro|rw|const", Srdo: false), true);
            checks.Member(record, 1, new(7, "ro|rw|const", Srdo: false), true);
            if (!generic || type is < 1 or > 11)
                continue;
            mapping.CheckFixedCount(1, "CiA 406");
            // The member check above reports a missing entry for every encoder type.
            if (!(mapping.Count > 0) || !mapping.HasEntry(1)) continue;
            var shift = (uint)offset << 16;
            // CiA 406 v4.1.0 uses :00h for 6008h. Parts C and F print :01h.
            if (ordinal == 2 && mapping.Word(1) == 0x60080140u + shift) continue;
            var target = ordinal == 2 ? 0x60080040u : type == 10 ? 0x60200120u : 0x60040020u;
            mapping.CheckWord(1, target + shift, "CiA 406");
        }

        // SRDO numbers are node-wide. Do not assign a shared SRDO to a logical device.
        if (!fd && !multiple && ((factory >> 11) & 7) == 6)
        {
            var capability = Number(context.Document.Get("650E")?.GetValue("DefaultValue"));
            var high = type == 11 || (capability.GetValueOrDefault() & 8) != 0;
            CheckSrdo(context, 0x1381, type == 10 ? 0x6128 : high ? 0x6122 : 0x6120, type == 10 ? 1 : high ? 16 : 8, type == 10 ? 32 : 8);
            CheckSrdo(context, 0x1382, type == 10 ? 0x6126 : 0x6124, type == 10 ? 1 : 4, type == 10 ? 16 : 8);
        }
    }

    private static void CheckSrdo(ProfileCheckContext context, int index, int target, int length, int bits)
    {
        var mapping = FactoryPdoMapping.Find(context, index);
        if (mapping?.Count is not { } count) return;
        mapping.CheckFixedCount(length, "CiA 406");
        for (var i = 0; i < length && i < count; i++)
        {
            var word = ((target + i % 2) << 16) | ((i / 2 + 1) << 8) | bits;
            mapping.CheckWord(i + 1, (uint)word, "CiA 406");
        }
    }
}
