namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Inclinometer TPDO defaults (410-C clause 6.4, 410-F clause 6.3) and the classic SRDO (410-C clause 6.3).</summary>
internal static class Cia410PdoMappings
{
    private const ushort Profile = 410;
    private const string Name = "CiA 410";
    private static readonly PdoCauses Causes = new("PRF003.cia410-tpdo-highest", "PRF002.cia410-cob-id", "PRF002.cia410-tpdo-reserved");

    internal static void Check(ProfileCheckContext context, int offset, RawSection source, uint factory, bool fd)
    {
        var slot = FactoryPdoMapping.PdoOffset(offset);
        var checks = new ProfileObjectChecks(context, Name);
        var multiple = fd ? context.Document.Get("1000sub2") is not null : source.Name != "1000";
        FactoryPdoMapping.CheckDisabled(context, slot, multiple, exempt: 4, profile: Name);
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var index = 0x1800 + slot + ordinal;
            if (context.Document.Get(Hex(index)) is not { } communication)
                continue;
            context.CheckListing(index, communication);
            CheckCommunication(context, checks, communication, ordinal, offset == 0, fd);
        }
        for (var index = 0x1802 + slot; index <= 0x1803 + slot; index++)
            if ((context.Document.Get(Hex(index)) ?? context.Document.Get(Hex(index + 0x200))) is { } reserved)
                context.Add("PRF002.reserved-index", reserved, null, Name + " reserves TPDO 3 and TPDO 4.");

        CheckTpdoMapping(context, checks, offset, slot, source, factory, fd);

        // SRDO numbers are node-wide. Do not assign a shared SRDO to a logical device.
        if (!fd && !multiple && Cia410Requirements.SrdoSelection(factory) is 6 or 7)
            CheckSrdo(context, checks, source, factory);
    }

    private static void CheckCommunication(ProfileCheckContext context, ProfileObjectChecks checks, RawSection record,
        int ordinal, bool firstDevice, bool fd)
    {
        // Clause 6.4.1 of 410-C transmits predefined TPDOs synchronously, as v1.3.0 does with type 1.
        // Table 24 prints FEh for TPDO 1. Accept both there.
        PdoCommunicationChecks.Check(context, checks, record, 0x180u + ((uint)ordinal << 8), firstDevice, Name, Causes,
            new(5, "ro|rw|const", false, ordinal == 0 ? null : "1", false),
            // v1.3.0 also allows a constant, manufacturer-specific SYNC start value. FD only has 410-F.
            fd ? new(5, "rw", false, "0", false) : new(5, "ro|rw|const", Srdo: false));
        if (ordinal == 0 && context.Document.Get(record.Name + "sub2") is { } type
            && Number(type.GetValue("DefaultValue")) is { } transmission && transmission is not (1 or 254))
            context.Add("PRF002.default-value", type, "DefaultValue", Name + " expects DefaultValue=1 or 254.");
    }

    private static void CheckTpdoMapping(ProfileCheckContext context, ProfileObjectChecks checks, int offset, int slot,
        RawSection source, uint factory, bool fd)
    {
        var type = factory & 255;
        if (type is < 1 or > 4)
            return;
        var wide = type >= 3;
        var selection = Cia410Requirements.PdoSelection(factory);
        // Special mapping 1 only describes C1 and C2, special mapping 2 only C3 and C4.
        // The profile leaves every other combination and manufacturer-specific mappings open.
        if (selection != 0 && selection != (wide ? 2u : 1u))
            return;

        // Table 9 of 410-F maps the 32-bit defaults into TPDO 1, clause 6.3.1 and Table 20 into TPDO 2.
        var ambiguous = fd && wide && selection == 0;
        var useFirst = ambiguous ? UsesFirstTpdo() : !wide || selection != 0;
        var ordinal = useFirst ? 0 : 1;
        var index = 0x1800 + slot + ordinal;
        RequireRecords(context, source, index, slot, ambiguous);

        var mapping = FactoryPdoMapping.Find(context, index + 0x200);
        if (context.Document.Get(Hex(index + 0x200)) is not { } record || mapping is null)
            return;
        context.CheckListing(index + 0x200, record);
        context.CheckNumber(record, "ObjectType", 9);
        checks.Member(record, 0, new(5, "ro|rw|const", Srdo: false), true);

        var bits = wide ? 32u : 16u;
        var slope = wide ? 0x6110u : 0x6010u;
        var words = new List<uint>(3);
        if (selection == 1) words.Add(0x65110010);
        words.Add((slope << 16) | bits);
        if (type is 2 or 4) words.Add(((slope + 0x10) << 16) | bits);

        // Tables 27 and 28 of 410-C print the two-axes count for the special mappings, while
        // Tables 20 and 22 leave the lateral axis out for C1 and C3. Accept both counts. The
        // additional entry can only be the lateral slope.
        if (selection != 0 && type is 1 or 3 && mapping.Count == words.Count + 1)
            words.Add(((slope + 0x10) << 16) | bits);
        mapping.CheckFixedCount(words.Count, Name);
        // CheckWord requires every active entry. The first one is mandatory even without a readable count.
        var active = (int)Math.Min(mapping.Count ?? 0, (uint)words.Count);
        for (var sub = 1; sub <= Math.Max(active, 1); sub++)
            checks.Member(record, sub, new(7, "ro|rw|const", Srdo: false), required: active == 0);
        for (var sub = 1; sub <= active; sub++)
            mapping.CheckWord(sub, words[sub - 1] + ((uint)offset << 16), Name);

        bool Has(int record) => context.Document.Get(Hex(record + slot)) is not null;

        // The mapping that carries the 32-bit slope decides. Without one, a TPDO 2 mapping is expected
        // unless the file only describes TPDO 1.
        bool UsesFirstTpdo()
        {
            var expected = 0x61100020u + ((uint)offset << 16);
            if (FactoryPdoMapping.Find(context, 0x1A01 + slot)?.Word(1) == expected)
                return false;
            return FactoryPdoMapping.Find(context, 0x1A00 + slot)?.Word(1) == expected
                || !Has(0x1A01) && (Has(0x1A00) || !Has(0x1801) && Has(0x1800));
        }
    }

    private static void RequireRecords(ProfileCheckContext context, RawSection source, int index, int slot, bool ambiguous)
    {
        // An omitted count marks a partial description, and CompactPDO supplies records implicitly.
        var info = context.Document.Get("DeviceInfo");
        if (info?.GetValue("NrOfTXPDO") is null || Number(info.GetValue("CompactPDO")).GetValueOrDefault() != 0)
            return;
        if (!ambiguous)
            context.Require(Profile, index, source);
        else if (!context.RequireOneOf(Profile, new[] { (ushort)(0x1801 + slot), (ushort)(0x1800 + slot) }))
            context.Add("PRF001.cia410-tpdo-missing", source, null, "CiA 410-F requires " + Hex(0x1801 + slot) + "h or "
                + Hex(0x1800 + slot) + "h for the 32-bit slope values.");
        if (context.Document.Get(Hex(index)) is { } communication)
            context.Require(Profile, index + 0x200, communication);
    }

    private static void CheckSrdo(ProfileCheckContext context, ProfileObjectChecks checks, RawSection source, uint factory)
    {
        foreach (var index in new[] { 0x1301, 0x1381, 0x13FE, 0x13FF })
        {
            context.Require(Profile, index, source);
            if (context.Document.Get(Hex(index)) is { } section)
                context.CheckListing(index, section);
        }

        if (context.Document.Get("1301") is { } communication)
        {
            // COB-IDs above node-ID 40h are manufacturer-specific, so only their type is checked.
            checks.Member(communication, 0, new(5, "ro|const", false, "6", false), true);
            checks.Member(communication, 1, new(5, "ro|rw|const", false, "1", false), true);
            checks.Member(communication, 2, new(6, "ro|rw|const", false, "25", false), true);
            checks.Member(communication, 4, new(5, "ro|rw|const", false, "254", false), true);
            checks.Member(communication, 5, new(7, "ro|rw|const", Srdo: false), true);
            checks.Member(communication, 6, new(7, "ro|rw|const", Srdo: false), true);
        }

        var type = factory & 255;
        if (Cia410Requirements.SrdoSelection(factory) != 6 || type is < 1 or > 4
            || context.Document.Get("1381") is not { } record
            || FactoryPdoMapping.Find(context, 0x1381) is not { Count: { } count } mapping)
            return;
        var bytes = type >= 3 ? 4 : 2;
        var sequence = type >= 3 ? 0x6310 : 0x6210;
        var length = bytes * (type is 2 or 4 ? 4 : 2);
        mapping.CheckFixedCount(length, Name);
        // Plain and inverted bytes alternate, first for the longitudinal and then for the lateral axis.
        for (var i = 0; i < length && i < count; i++)
        {
            checks.Member(record, i + 1, new(7, "ro|rw|const", Srdo: false), required: false);
            var target = sequence + i / (2 * bytes) * 0x10 + i % 2;
            mapping.CheckWord(i + 1, (uint)((target << 16) | ((i / 2 % bytes + 1) << 8) | 8), Name);
        }
    }
}
