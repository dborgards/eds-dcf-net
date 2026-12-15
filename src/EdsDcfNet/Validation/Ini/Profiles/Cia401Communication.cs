namespace EdsDcfNet.Validation;

using System.Globalization;
using static ProfileCheckContext;

/// <summary>CiA 312-2 Tables 14–19 and CiA 401-1 v3.1.0 §6.2.</summary>
internal sealed class Cia401Communication(ProfileCheckContext context)
{
    internal void CheckNode()
    {
        CheckNodeValues("1001", static value => (value & 0x20) != 0,
            "CiA 401 reserves device-specific error register bit 5.");
        CheckNodeValues("1019", static value => value is 1 or > 240,
            "SYNC counter overflow must be 0 or 2 to 240.");

        if (context.Document.Get("1029") is not { } errors)
            return;
        context.CheckListing(0x1029, errors);
        context.CheckNumber(errors, "ObjectType", 8);
        var compact = Number(errors.GetValue("CompactSubObj")) ?? 0;
        var configured = Cia401ProfileChecker.ConfiguredValues(context, errors);
        var templateChecked = false;
        for (var sub = 2; sub <= 3; sub++)
        {
            var entry = context.Document.Get("1029sub" + Hex(sub));
            if (entry is null && sub > compact)
                continue;
            if (entry is not null || !templateChecked)
            {
                CheckMember(entry ?? errors, 5, generated: entry is null);
                CheckDefault(entry ?? errors, 0);
                templateChecked |= entry is null;
            }
            Cia401ProfileChecker.CheckConfiguredValue(context, configured, entry, (byte)sub, 0x1029);
        }
    }

    private void CheckNodeValues(string index, Func<uint, bool> isInvalid, string message)
    {
        if (context.Document.Get(index) is not { } section)
            return;

        Check("DefaultValue");
        if (context.IsDcf)
            Check("ParameterValue");

        void Check(string key)
        {
            if (Number(section.GetValue(key)) is { } value && isInvalid(value))
                context.Add("PRF003", section, key, message);
        }
    }

    internal void CheckPdos(uint functions, int offset, bool modular, IReadOnlyList<ushort> primaryObjects)
    {
        var pdoOffset = FactoryPdoMapping.PdoOffset(offset);
        CheckAdditionalPdos(pdoOffset, modular ? 64 : 512);
        if ((functions & 0x80) != 0)
            return;

        var info = context.Document.Get("DeviceInfo");
        var implicitPdos = Number(info?.GetValue("CompactPDO")) > 0;
        foreach (var layout in Cia401Profile.Mappings)
        {
            context.Token.ThrowIfCancellationRequested();
            var index = layout.Index + pdoOffset;
            if ((functions & (1u << layout.Function)) == 0)
            {
                // §6.1 leaves unused PDOs available for configuration, but not active at reset.
                CheckDisabled(Hex(index - 0x200), "CiA 401 requires the PDO for an absent I/O function to start disabled.");
                continue;
            }
            var transmit = layout.Index >= 0x1A00;
            var target = primaryObjects[layout.Function] + offset;
            var communication = context.Document.Get(Hex(index - 0x200));
            var mapping = context.Document.Get(Hex(index));
            // CiA 306 permits implicit PDOs. For partial descriptions without a PDO
            // declaration, apply the member tests to records that are actually present.
            var declared = info?.GetValue(transmit ? "NrOfTXPDO" : "NrOfRXPDO") is not null;
            if (communication is not null)
                CheckCommunication(communication, transmit, layout.Index & 3, offset);
            else if (!implicitPdos && declared && context.Document.Get(Hex(target)) is { } primary
                && (layout.FirstChannel == 1 || FactoryChannels(primary) >= layout.FirstChannel))
                context.Missing(index - 0x200, primary);

            if (mapping is null)
            {
                if (communication is not null && !implicitPdos)
                    context.Missing(index, communication);
                continue;
            }

            CheckRecord(index, mapping);
            var factory = FactoryPdoMapping.Find(context, index)!;
            var maximum = 64 / layout.Width;
            var count = factory.ActiveCount(maximum, "CiA 401");
            var compact = Number(mapping.GetValue("CompactSubObj")) ?? 0;
            CheckSub(mapping, 0, 5, required: compact == 0);
            var templateChecked = false;
            for (var sub = 1; sub <= maximum; sub++)
            {
                var member = CheckSub(mapping, sub, 7, required: sub > compact && (sub == 1 || sub <= count));
                if (member is null && sub <= compact && !templateChecked)
                {
                    CheckMember(mapping, 7, generated: true);
                    templateChecked = true;
                }
                if (sub <= count)
                {
                    var channel = (uint)(layout.FirstChannel + sub - 1);
                    factory.CheckWord(sub, ((uint)target << 16) | (channel << 8) | layout.Width, "CiA 401");
                }
            }
        }
    }

    private uint? FactoryChannels(RawSection primary)
        => context.Document.Get(primary.Name + "sub0") is { } sub
            ? Number(sub.GetValue("DefaultValue")) : Number(primary.GetValue("CompactSubObj"));

    private void CheckCommunication(RawSection record, bool transmit, int ordinal, int offset)
    {
        CheckRecord((transmit ? 0x1800 : 0x1400) + FactoryPdoMapping.PdoOffset(offset) + ordinal, record);
        var count = CheckSub(record, 0, 5, required: true, readOnly: true);
        if (count is not null && Number(count.GetValue("DefaultValue")) is { } value && (value < 2 || value > (transmit ? 6 : 2)))
            context.Add("PRF002", count, "DefaultValue", "Unexpected highest supported PDO communication sub-index.");

        var id = CheckSub(record, 1, 7, required: true);
        if (offset == 0 && id?.GetValue("DefaultValue") is { } raw && CobId(raw, out var formula) is { } cob)
        {
            var expected = (transmit ? 0x180u : 0x200u) + ((uint)ordinal << 8);
            var baseId = transmit ? cob & ~0x40000000u : cob;
            if (formula ? baseId != expected : baseId <= expected || baseId > expected + 127)
                context.Add("PRF002", id, "DefaultValue", "CiA 401 expects COB-ID 0x" + Hex((int)expected) + " + node-ID.");
        }
        CheckDefault(CheckSub(record, 2, 5, required: true), 255);
        if (!transmit)
            return;
        CheckDefault(CheckSub(record, 3, 6), 0);
        if (context.Document.Get(record.Name + "sub4") is { } reserved)
            context.Add("PRF002", reserved, null, "CiA 401 reserves TPDO communication sub-index 4.");
        CheckDefault(CheckSub(record, 5, 6), 0);
        CheckSub(record, 6, 5);
    }

    private void CheckAdditionalPdos(int offset, int limit)
    {
        // Only additional PDOs in this device's own communication range are covered.
        foreach (var record in context.Document.Sections.Values)
        {
            context.Token.ThrowIfCancellationRequested();
            if (record.Name.Length != 4 || !int.TryParse(record.Name, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var index))
                continue;
            var ordinal = index - offset - (index >= 0x1800 ? 0x1800 : 0x1400);
            if (ordinal >= 4 && ordinal < limit)
                CheckDisabled(record.Name, "CiA 401 requires additional PDOs to be disabled by default.");
        }
    }

    private void CheckDisabled(string record, string message)
    {
        if (context.Document.Get(record + "sub1") is { } member
            && member.GetValue("DefaultValue") is { } raw && CobId(raw, out _) < 0x80000000u)
            context.Add("PRF002", member, "DefaultValue", message);
    }

    private static uint? CobId(string raw, out bool formula)
    {
        formula = ValueSupport.TrySplitFormula(raw, out var terms, out _);
        if (!formula)
            return Number(raw);
        long value = 0;
        foreach (var (sign, operand) in terms)
        {
            if (Number(operand) is not { } number)
                return null;
            value += sign * (long)number;
        }
        return value is >= 0 and <= uint.MaxValue ? (uint)value : null;
    }

    private void CheckRecord(int index, RawSection record)
    {
        context.CheckListing(index, record);
        context.CheckNumber(record, "ObjectType", 9);
    }

    private RawSection? CheckSub(RawSection parent, int sub, uint type, bool required = false, bool readOnly = false)
    {
        var member = context.Document.Get(parent.Name + "sub" + Hex(sub));
        if (member is not null)
            CheckMember(member, type, readOnly);
        else if (required)
            context.Add("PRF001", parent, null, "CiA 401 record " + parent.Name + "h requires sub-index " + Hex(sub) + ".");
        return member;
    }

    private void CheckMember(RawSection member, uint type, bool readOnly = false, bool generated = false)
    {
        if (!generated)
            context.CheckNumber(member, "ObjectType", 7, 7);
        context.CheckNumber(member, "DataType", type);
        context.CheckBoolean(member, "PDOMapping", false);
        var access = member.GetValue("AccessType")?.ToLowerInvariant();
        if (access is not ("ro" or "const") && (readOnly || access != "rw"))
            context.Add("PRF002", member, "AccessType", readOnly ? "CiA 401 expects ro or const." : "CiA 401 expects rw, ro or const.");
    }

    private void CheckDefault(RawSection? member, uint expected)
    {
        if (member?.Get("DefaultValue") is not null)
            context.CheckNumber(member, "DefaultValue", expected);
    }
}
