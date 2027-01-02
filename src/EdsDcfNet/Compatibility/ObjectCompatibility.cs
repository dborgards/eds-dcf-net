namespace EdsDcfNet.Compatibility;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>Rates the changes of an object dictionary.</summary>
internal sealed class ObjectCompatibility
{
    private const byte MaxMappedObjects = 64;
    private const uint Bit31 = 0x80000000;
    private const uint Bit30 = 0x40000000;

    private readonly ObjectDictionary _before;
    private readonly ObjectDictionary _after;
    private readonly bool _configured;
    private readonly (byte Before, byte After)? _nodeIds;
    private readonly List<CompatibilityFinding> _findings;
    private readonly ConfigurationUsage? _usage;

    // The object that is compared.
    private ushort _index;
    private byte? _subIndex;
    private string _name = string.Empty;

    /// <summary>Prepares the comparison.</summary>
    /// <param name="before">The objects that are in use.</param>
    /// <param name="after">The objects that are to replace them.</param>
    /// <param name="configured">Whether both are of a configuration, so that configured values count.</param>
    /// <param name="nodeIds">The node-IDs of the two configurations; without them, formulas are compared for the whole range.</param>
    /// <param name="findings">Takes what is found.</param>
    /// <param name="usage">Frame usage for configuration-specific ratings, if requested.</param>
    public ObjectCompatibility(
        ObjectDictionary before,
        ObjectDictionary after,
        bool configured,
        (byte Before, byte After)? nodeIds,
        List<CompatibilityFinding> findings,
        ConfigurationUsage? usage = null)
        => (_before, _after, _configured, _nodeIds, _findings, _usage) = (before, after, configured, nodeIds, findings, usage);

    // The nodes that numbers such as a count are read for.
    private byte NodeBefore => _nodeIds?.Before ?? ComparedNumber.FirstNodeId;

    private byte NodeAfter => _nodeIds?.After ?? ComparedNumber.FirstNodeId;

    public void Compare(CancellationToken cancellationToken)
    {
        foreach (var index in _before.Objects.Keys.Union(_after.Objects.Keys).OrderBy(i => i))
        {
            cancellationToken.ThrowIfCancellationRequested();
            _before.Objects.TryGetValue(index, out var first);
            _after.Objects.TryGetValue(index, out var second);
            (_index, _subIndex, _name) = (index, null, (second ?? first)!.ParameterName);
            if (first is null || second is null)
            {
                Add(second is null ? CompatibilityRules.Removed : CompatibilityRules.Added, null, string.Empty, string.Empty);
                continue;
            }

            CompareObject(first, second);
        }

        CompareDummies();
    }

    // The data types that can fill a gap in an RPDO; one that is not listed is not supported.
    private void CompareDummies()
    {
        (_subIndex, _name) = (null, "DummyUsage");
        foreach (var type in _before.DummyUsage.Keys.Union(_after.DummyUsage.Keys).OrderBy(t => t))
        {
            var had = Supports(_before);
            if (had != Supports(_after))
            {
                _findings.Add(new CompatibilityFinding(
                    had ? CompatibilityRules.MappingLost : CompatibilityRules.MappingGained,
                    null,
                    null,
                    _name,
                    "Dummy" + type.ToString("X4", CultureInfo.InvariantCulture),
                    Flag(had),
                    Flag(!had)));
            }

            bool Supports(ObjectDictionary dictionary) => dictionary.DummyUsage.TryGetValue(type, out var supported) && supported;
        }
    }

    private void CompareObject(CanOpenObject before, CanOpenObject after)
    {
        Different(CompatibilityRules.NoEffect, "ObjectList", ListOf(_before, _index), ListOf(_after, _index));
        Different(CompatibilityRules.NoEffect, "ObjectLinks", Links(before), Links(after));
        CompareGeneral(Entry.Of(before), Entry.Of(after));

        if (_configured)
        {
            // The value of a DOMAIN is a file.
            Different(CompatibilityRules.ConfiguredValueChanged, "DownloadFile", Clean(before.DownloadFile), Clean(after.DownloadFile));
            Different(CompatibilityRules.ConfiguredValueChanged, "UploadFile", Clean(before.UploadFile), Clean(after.UploadFile));
        }

        // The type, access and values of an object with sub-objects are those of the sub-objects.
        if ((before.SubObjects.Count == 0 || before.FdAccess != null) && (after.SubObjects.Count == 0 || after.FdAccess != null))
        {
            CompareAccess(Entry.Of(before), Entry.Of(after));
            CompareValues(Entry.Of(before), Entry.Of(after), RuleForValue);
        }

        var mapping = IsMapping(_index) ? MappingUses(before, after) : null;
        foreach (var subIndex in before.SubObjects.Keys.Union(after.SubObjects.Keys).OrderBy(s => s))
        {
            before.SubObjects.TryGetValue(subIndex, out var first);
            after.SubObjects.TryGetValue(subIndex, out var second);
            (_subIndex, _name) = (subIndex, (second ?? first)!.ParameterName);
            if (first is null || second is null)
            {
                Add(second is null ? CompatibilityRules.Removed : CompatibilityRules.Added, null, string.Empty, string.Empty);
                continue;
            }

            var entryBefore = Entry.Of(first);
            var entryAfter = Entry.Of(second);
            CompareGeneral(entryBefore, entryAfter);
            CompareAccess(entryBefore, entryAfter);
            CompareValues(entryBefore, entryAfter, mapping is null ? RuleForValue
                : (firstValue, secondValue) => RuleForMapping(mapping, firstValue, entryBefore.DataType, secondValue, entryAfter.DataType));
        }
    }

    private void CompareGeneral(Entry before, Entry after)
    {
        Different(CompatibilityRules.TextChanged, "ParameterName", before.Name, after.Name);
        Different(CompatibilityRules.TextChanged, "Denotation", before.Denotation, after.Denotation);
        Different(CompatibilityRules.TextChanged, "ParamRefd", before.ParamRefd, after.ParamRefd);
        Different(
            IsArrayOrRecord(before.ObjectType) && IsArrayOrRecord(after.ObjectType) ? CompatibilityRules.ArrayOrRecord : CompatibilityRules.ObjectTypeChanged,
            "ObjectType",
            ObjectTypeName(before.ObjectType),
            ObjectTypeName(after.ObjectType));
        Different(CompatibilityRules.SpecialHandlingChanged, "ObjFlags", Hex(before.ObjFlags), Hex(after.ObjFlags));
        Different(before.SrdoMapping ? CompatibilityRules.MappingLost : CompatibilityRules.MappingGained, "SRDOMapping", Flag(before.SrdoMapping), Flag(after.SrdoMapping));
        DifferentValue(CompatibilityRules.SafetySettingChanged, "InvertedSRAD", before.InvertedSrad, null, after.InvertedSrad, null);
    }

    private void CompareAccess(Entry before, Entry after)
    {
        Different(CompatibilityRules.DataTypeChanged, "DataType", DataTypeName(before.DataType), DataTypeName(after.DataType));

        if (before.Fd is { } first && after.Fd is { } second)
        {
            var read = first.Usdo is UsdoAccess.ReadOnly or UsdoAccess.ReadWrite;
            var write = CanWrite(before.Access, first);
            var lostRead = read && second.Usdo is not (UsdoAccess.ReadOnly or UsdoAccess.ReadWrite);
            var lostWrite = write && !CanWrite(after.Access, second);
            var from = first.Usdo?.ToString() ?? "";
            var to = second.Usdo?.ToString() ?? "";
            if (lostRead)
                Add(CompatibilityRules.ReadLost, "accessUSDO", from, to);
            if (lostWrite)
                Add(CompatibilityRules.WriteLost, "accessUSDO", from, to);
            if (!lostRead && !lostWrite && first.Usdo != second.Usdo)
                Add(second.Usdo is null or UsdoAccess.None ? CompatibilityRules.NoEffect : CompatibilityRules.AccessExtended,
                    "accessUSDO", from, to);

            Different(CompatibilityRules.FeatureChanged, "unit", first.Unit ?? "", second.Unit ?? "");
            Different(CompatibilityRules.FeatureChanged, "modification",
                Flag(first.Modification), Flag(second.Modification));
            Direction(first.Pdo, second.Pdo, "PDOMapping");
            Direction(first.Srdo, second.Srdo, "SRDOMapping");
            return;
        }

        static string Flag(bool? value) => value switch { true => "true", false => "false", null => "" };

        void Direction(ProcessDataAccess? firstAccess, ProcessDataAccess? secondAccess, string name)
        {
            var oldMask = firstAccess.GetValueOrDefault();
            var newMask = secondAccess.GetValueOrDefault();
            if (oldMask != newMask)
                Add((oldMask & ~newMask) != 0 ? CompatibilityRules.MappingLost : CompatibilityRules.MappingGained,
                    name, oldMask.ToString(), newMask.ToString());
        }

        var readLost = CanRead(before.Access) && !CanRead(after.Access);
        var writeLost = CanWrite(before.Access) && !CanWrite(after.Access);
        var gained = (!CanRead(before.Access) && CanRead(after.Access)) || (!CanWrite(before.Access) && CanWrite(after.Access));
        var accessBefore = ValueConverter.AccessTypeToString(before.Access);
        var accessAfter = ValueConverter.AccessTypeToString(after.Access);
        if (readLost)
        {
            Add(CompatibilityRules.ReadLost, "AccessType", accessBefore, accessAfter);
        }

        if (writeLost)
        {
            Add(CompatibilityRules.WriteLost, "AccessType", accessBefore, accessAfter);
        }

        if (!readLost && !writeLost && before.Access != after.Access)
        {
            Add(gained ? CompatibilityRules.AccessExtended : CompatibilityRules.AccessKindChanged, "AccessType", accessBefore, accessAfter);
        }

        // A direction can be lost through the kind of mapping or through the access type; a lost read
        // or write access says enough by itself.
        var (receiveBefore, transmitBefore) = Directions(before.Mapping, before.Access);
        var (receiveAfter, transmitAfter) = Directions(after.Mapping, after.Access);
        var lost = (receiveBefore && !receiveAfter) || (transmitBefore && !transmitAfter);
        var won = (!receiveBefore && receiveAfter) || (!transmitBefore && transmitAfter);
        var rule = lost ? CompatibilityRules.MappingLost : won ? CompatibilityRules.MappingGained : CompatibilityRules.NoEffect;
        if (before.Mapping != after.Mapping)
        {
            Add(rule, "PDOMapping", MappingName(before.Mapping, after.Mapping), MappingName(after.Mapping, before.Mapping));
        }
        else if (lost && !readLost && !writeLost)
        {
            Add(rule, "AccessType", accessBefore, accessAfter);
        }
    }

    private void CompareValues(Entry before, Entry after, Func<string, string, CompatibilityRule?> ruleFor)
    {
        // What a node starts with: the configured value when there is one, the default value otherwise.
        var configured = _configured && (before.ParameterValue.Length > 0 || after.ParameterValue.Length > 0);
        if (!ComparedNumber.AreSame(before.DefaultValue, before.DataType, after.DefaultValue, after.DataType))
        {
            var rule = SameForNodes(before.DefaultValue, before.DataType, after.DefaultValue, after.DataType) ? CompatibilityRules.NoEffect
                : configured ? null
                : RuleOf(before.DefaultValue, after.DefaultValue);
            Add(rule ?? CompatibilityRules.DefaultChanged, "DefaultValue", before.DefaultValue, after.DefaultValue);
        }

        if (configured && !ComparedNumber.AreSame(before.ParameterValue, before.DataType, after.ParameterValue, after.DataType))
        {
            var rule = ComparedNumber.AreSame(before.Effective, before.DataType, after.Effective, after.DataType)
                || SameForNodes(before.Effective, before.DataType, after.Effective, after.DataType)
                ? CompatibilityRules.NoEffect
                : RuleOf(before.Effective, after.Effective);
            Add(rule ?? CompatibilityRules.ConfiguredValueChanged, "ParameterValue", before.ParameterValue, after.ParameterValue);
        }

        CompareLimit("LowLimit", before.LowLimit, before.DataType, after.LowLimit, after.DataType, upper: false);
        CompareLimit("HighLimit", before.HighLimit, before.DataType, after.HighLimit, after.DataType, upper: true);

        // A value that was not stated before or is not stated any more does not say what changed.
        CompatibilityRule? RuleOf(string first, string second) => first.Length > 0 && second.Length > 0 ? ruleFor(first, second) : null;
    }

    // An integer type limits its values by itself, so a limit that says the same is no change.
    private void CompareLimit(string name, string before, ushort? typeBefore, string after, ushort? typeAfter, bool upper)
    {
        if (ComparedNumber.AreSame(before, typeBefore, after, typeAfter))
        {
            return;
        }

        var first = before.Length > 0 ? ComparedNumber.Read(before, typeBefore, _nodeIds?.Before) : ComparedNumber.BoundOf(typeBefore, upper);
        var second = after.Length > 0 ? ComparedNumber.Read(after, typeAfter, _nodeIds?.After) : ComparedNumber.BoundOf(typeAfter, upper);
        CompatibilityRule rule;
        if (first is null || second is null)
        {
            // Without a bound of the type, no limit is the widest one. A limit that cannot be read is worth a look.
            rule = after.Length == 0 ? CompatibilityRules.LimitsWidened : CompatibilityRules.LimitsNarrowed;
        }
        else if (upper ? second.IsBelow(first) : first.IsBelow(second))
        {
            rule = CompatibilityRules.LimitsNarrowed;
        }
        else
        {
            rule = first.IsBelow(second) || second.IsBelow(first) ? CompatibilityRules.LimitsWidened : CompatibilityRules.NoEffect;
        }

        Add(rule, name, before, after);
    }

    // The values that mean more than a default: identity, COB-IDs, communication settings. Null for all others.
    private CompatibilityRule? RuleForValue(string before, string after)
    {
        if (IsCobId(_index, _subIndex))
        {
            var breaks = _nodeIds is { } nodes
                ? BreaksMessage(before, nodes.Before, after, nodes.After)
                : BreaksMessage(before, ComparedNumber.FirstNodeId, after, ComparedNumber.FirstNodeId)
                    || BreaksMessage(before, ComparedNumber.LastNodeId, after, ComparedNumber.LastNodeId);
            return breaks
                ? CompatibilityRules.CobIdChanged
                : CompatibilityRules.CommunicationSettingChanged;
        }

        // The highest sub-index follows from the sub-objects.
        if (_subIndex == 0 && _index != 0x1003 && ComparedNumber.ReadUnsigned(before, NodeBefore) is { } countBefore && ComparedNumber.ReadUnsigned(after, NodeAfter) is { } countAfter)
        {
            return countAfter > countBefore ? CompatibilityRules.Added : CompatibilityRules.Removed;
        }

        return (_index, _subIndex) switch
        {
            (0x1000, null) or (0x1018, 1 or 2) => CompatibilityRules.IdentityChanged,
            (0x1018, 3) => CompatibilityRules.RevisionChanged,
            (0x1006 or 0x1007 or 0x100C or 0x100D or 0x1015 or 0x1016 or 0x1017 or 0x1019, _) => CompatibilityRules.CommunicationSettingChanged,
            ( >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF or >= 0x1301 and <= 0x1340, _) => CompatibilityRules.CommunicationSettingChanged,
            _ => null,
        };
    }

    // Whether two values that differ for some node-ID are the same for the configured ones.
    private bool SameForNodes(string before, ushort? typeBefore, string after, ushort? typeAfter)
        => _nodeIds is { } nodes && ComparedNumber.AreSame(before, typeBefore, after, typeAfter, nodes.Before, nodes.After);

    // Whether a message that was in use is gone or has another CAN-ID.
    private bool BreaksMessage(string before, byte nodeBefore, string after, byte nodeAfter)
    {
        if (ComparedNumber.ReadUnsigned(before, nodeBefore) is not { } first || UseOf(first) == 0)
        {
            return false;
        }

        // Bits 30 and 31 say how the message is used, such as whether a TPDO can be requested by a
        // remote frame. They are not part of the CAN-ID.
        const uint useBits = Bit31 | Bit30;
        return ComparedNumber.ReadUnsigned(after, nodeAfter) is not { } second
            || (UseOf(first) & ~UseOf(second)) != 0
            || (first & ~useBits) != (second & ~useBits);
    }

    // How the device uses the message, as flags; 0 when it does not use it (CiA 301).
    private uint UseOf(uint cobId) => _index switch
    {
        // SYNC: bit 30 makes the device its producer, bit 31 has no meaning; it can be received either way.
        0x1005 => Bit31 | (cobId & Bit30),

        // TIME: bit 31 makes the device a consumer, bit 30 a producer.
        0x1012 => cobId & (Bit31 | Bit30),

        // All others: bit 31 marks a message that is not valid.
        _ => ~cobId & Bit31,
    };

    // When the node is not stated, the mapping count and entries may depend on it.
    // Keep each node's count, active mode and last used entry together. Literal
    // mappings need only one evaluation, as do explicitly commissioned nodes.
    private MappingUse[] MappingUses(CanOpenObject before, CanOpenObject after)
    {
        if (_usage is not null)
            return _usage.MappingNodes(_index).Select(nodeId => new MappingUse(this, before, after, nodeId, nodeId)).ToArray();

        if (_nodeIds is { } nodes)
            return new[] { new MappingUse(this, before, after, nodes.Before, nodes.After) };

        if (!HasFormula(before) && !HasFormula(after))
            return new[] { new MappingUse(this, before, after, ComparedNumber.FirstNodeId, ComparedNumber.FirstNodeId) };

        return Enumerable.Range(ComparedNumber.FirstNodeId, ComparedNumber.LastNodeId - ComparedNumber.FirstNodeId + 1)
            .Select(nodeId => new MappingUse(this, before, after, (byte)nodeId, (byte)nodeId)).ToArray();

        bool HasFormula(CanOpenObject parameter) => parameter.SubObjects.Values.Any(entry =>
            NodeIdFormula.IsFormula(EffectiveOf(entry)));
    }

    private CompatibilityRule RuleForMapping(MappingUse[] mappings, string before, ushort? beforeType,
        string after, ushort? afterType)
    {
        var strongest = CompatibilityRules.NoEffect;
        bool inactiveImpact = false;
        foreach (var mapping in mappings)
        {
            // A formula change that has no effect on a particular node cannot
            // break that node's layout, even if its mapping uses the entry.
            if (ComparedNumber.AreSame(before, beforeType, after, afterType, mapping.NodeBefore, mapping.NodeAfter))
                continue;

            var rule = RuleForMapping(mapping);
            // A breaking/review layout change for an inactive frame does not
            // break the configured node. Re-rate before combining different nodes.
            if (_usage is not null && rule.Impact >= CompatibilityImpact.Review
                && !_usage.IsMappingUsed(_index, mapping.NodeBefore))
            {
                inactiveImpact = true;
                continue;
            }

            if (rule.Impact > strongest.Impact)
                strongest = rule;
            if (strongest == CompatibilityRules.PdoLayoutChanged)
                break;
        }

        // Preserve the established not-configured review for a layout change
        // that matters only on inactive nodes, without masking an active review.
        return inactiveImpact && strongest.Impact < CompatibilityImpact.Review
            ? CompatibilityRules.NotConfigured : strongest;
    }

    private CompatibilityRule RuleForMapping(MappingUse mapping)
    {
        var subIndex = _subIndex.GetValueOrDefault();
        if (mapping.MultiplexMode is { } mode)
        {
            // The mode itself is always in use: the frame or the scanner list names the object. Of the
            // entries only the first one of a DAM-MPDO that is sent counts, it is the object to send.
            return subIndex == 0 || (subIndex == 1 && mode == MappingUse.DestinationAddressMode && _index >= 0x1A00)
                ? CompatibilityRules.PdoLayoutChanged
                : CompatibilityRules.UnusedPdoEntryChanged;
        }

        if (mapping.LastUsed == 0 || subIndex > mapping.CountBefore)
        {
            return CompatibilityRules.UnusedPdoEntryChanged;
        }

        // Whatever comes after the last object that was carried makes the frame longer and moves nothing.
        var longer = subIndex == 0
            ? mapping.CountAfter > mapping.CountBefore && mapping.CountAfter <= MaxMappedObjects
            : subIndex > mapping.LastUsed;
        return longer && _index >= 0x1A00 ? CompatibilityRules.PdoGrown : CompatibilityRules.PdoLayoutChanged;
    }

    private string EffectiveOf(CanOpenSubObject entry)
        => CleanNumber(_configured && !string.IsNullOrWhiteSpace(entry.ParameterValue)
            ? entry.ParameterValue : entry.DefaultValue, entry.DataType, entry.FdAccess);

    // The mapping parameters of RPDOs, TPDOs and SRDOs.
    private static bool IsMapping(ushort index)
        => index is >= 0x1600 and <= 0x17FF or >= 0x1A00 and <= 0x1BFF or >= 0x1381 and <= 0x13C0;

    internal static bool IsCobId(ushort index, byte? subIndex)
        => (index, subIndex) switch
        {
            (0x1005 or 0x1012 or 0x1014, null) => true,
            ( >= 0x1200 and <= 0x12FF, 1 or 2) => true,
            ( >= 0x1301 and <= 0x1340, 5 or 6) => true,
            ( >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF, 1) => true,
            _ => false,
        };

    private static bool IsArrayOrRecord(byte objectType) => objectType is CanOpenObjectType.Array or CanOpenObjectType.Record;

    private static bool CanRead(AccessType access) => access != AccessType.WriteOnly;

    internal static bool CanWrite(AccessType access, CanOpenFdAccess? fd = null)
        => fd != null ? fd.Usdo is UsdoAccess.ReadWrite or UsdoAccess.WriteOnly : access is not (AccessType.ReadOnly or AccessType.Constant);

    // rwr is written by SDO and read by TPDO, rww the other way round (CiA 306).
    internal static (bool Receive, bool Transmit) Directions(PdoMappingMode mapping, AccessType access, CanOpenFdAccess? fd = null)
        => fd != null ? (fd.Pdo.GetValueOrDefault().HasFlag(ProcessDataAccess.Receive),
            fd.Pdo.GetValueOrDefault().HasFlag(ProcessDataAccess.Transmit)) : (
            mapping is not (PdoMappingMode.No or PdoMappingMode.Tpdo)
                && access is AccessType.ReadWrite or AccessType.WriteOnly or AccessType.ReadWriteOutput,
            mapping is not (PdoMappingMode.No or PdoMappingMode.Rpdo)
                && access is AccessType.ReadWrite or AccessType.ReadOnly or AccessType.ReadWriteInput or AccessType.Constant);

    private static string ListOf(ObjectDictionary dictionary, ushort index)
        => dictionary.MandatoryObjects.Contains(index) ? "MandatoryObjects"
            : dictionary.OptionalObjects.Contains(index) ? "OptionalObjects"
            : dictionary.ManufacturerObjects.Contains(index) ? "ManufacturerObjects"
            : string.Empty;

    private static string Links(CanOpenObject entry)
        => string.Join(", ", entry.ObjectLinks.Select(link => "0x" + link.ToString("X4", CultureInfo.InvariantCulture)));

    private static string DataTypeName(ushort? dataType)
        => dataType is not { } type || type == 0
            ? string.Empty
            : CanOpenDataType.GetName(type) ?? "0x" + type.ToString("X4", CultureInfo.InvariantCulture);

    private static string ObjectTypeName(byte objectType) => objectType switch
    {
        CanOpenObjectType.Null => "NULL",
        CanOpenObjectType.Domain => "DOMAIN",
        CanOpenObjectType.DefType => "DEFTYPE",
        CanOpenObjectType.DefStruct => "DEFSTRUCT",
        CanOpenObjectType.Var => "VAR",
        CanOpenObjectType.Array => "ARRAY",
        CanOpenObjectType.Record => "RECORD",
        _ => "0x" + objectType.ToString("X", CultureInfo.InvariantCulture),
    };

    // An EDS knows yes and no only; the kind of mapping shows where it is what differs.
    private static string MappingName(PdoMappingMode mode, PdoMappingMode other)
        => mode == PdoMappingMode.No ? "0"
            : other == PdoMappingMode.No ? "1"
            : mode.ToString().ToLowerInvariant();

    private static string Hex(uint flags) => flags == 0 ? string.Empty : "0x" + flags.ToString("X", CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";

    private void DifferentValue(CompatibilityRule rule, string attribute, string before, ushort? typeBefore, string after, ushort? typeAfter)
    {
        if (!ComparedNumber.AreSame(before, typeBefore, after, typeAfter))
        {
            Add(rule, attribute, before, after);
        }
    }

    private void Different(CompatibilityRule rule, string attribute, string before, string after)
    {
        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            Add(rule, attribute, before, after);
        }
    }

    private void Add(CompatibilityRule rule, string? attribute, string before, string after)
        => _findings.Add(new CompatibilityFinding(rule, _index, _subIndex, _name, attribute, before, after));

    /// <summary>What an object and a sub-object have in common.</summary>
    private sealed class Entry
    {
        public string Name { get; private init; } = string.Empty;

        public string Denotation { get; private init; } = string.Empty;

        public string ParamRefd { get; private init; } = string.Empty;

        public byte ObjectType { get; private init; }

        public ushort? DataType { get; private init; }

        public AccessType Access { get; private init; }

        public CanOpenFdAccess? Fd { get; private init; }

        public PdoMappingMode Mapping { get; private init; }

        public string DefaultValue { get; private init; } = string.Empty;

        public string ParameterValue { get; private init; } = string.Empty;

        public string LowLimit { get; private init; } = string.Empty;

        public string HighLimit { get; private init; } = string.Empty;

        public uint ObjFlags { get; private init; }

        public bool SrdoMapping { get; private init; }

        public string InvertedSrad { get; private init; } = string.Empty;

        public string Effective => ParameterValue.Length > 0 ? ParameterValue : DefaultValue;

        public static Entry Of(CanOpenObject entry) => new()
        {
            Name = Clean(entry.ParameterName),
            Denotation = Clean(entry.Denotation),
            ParamRefd = Clean(entry.ParamRefd),
            ObjectType = entry.ObjectType,
            DataType = entry.DataType,
            Access = entry.AccessType,
            Fd = entry.FdAccess,
            Mapping = entry.PdoMappingMode,
            DefaultValue = CleanValue(entry.DefaultValue, entry.DataType, entry.FdAccess),
            ParameterValue = CleanValue(entry.ParameterValue, entry.DataType, entry.FdAccess),
            LowLimit = CleanNumber(entry.LowLimit, entry.DataType, entry.FdAccess),
            HighLimit = CleanNumber(entry.HighLimit, entry.DataType, entry.FdAccess),
            ObjFlags = entry.ObjFlags,
            SrdoMapping = entry.SrdoMapping,
            InvertedSrad = Clean(entry.InvertedSrad),
        };

        // The reader gives the elements of a compact array the limits of the array. One with a section of
        // its own has the limits that section states, so none is none.
        public static Entry Of(CanOpenSubObject entry) => new()
        {
            Name = Clean(entry.ParameterName),
            Denotation = Clean(entry.Denotation),
            ParamRefd = Clean(entry.ParamRefd),
            ObjectType = entry.ObjectType,
            DataType = entry.DataType,
            Access = entry.AccessType,
            Fd = entry.FdAccess,
            Mapping = entry.PdoMappingMode,
            DefaultValue = CleanValue(entry.DefaultValue, entry.DataType, entry.FdAccess),
            ParameterValue = CleanValue(entry.ParameterValue, entry.DataType, entry.FdAccess),
            LowLimit = CleanNumber(entry.LowLimit, entry.DataType, entry.FdAccess),
            HighLimit = CleanNumber(entry.HighLimit, entry.DataType, entry.FdAccess),
            ObjFlags = entry.ObjFlags,
            SrdoMapping = entry.SrdoMapping,
            InvertedSrad = Clean(entry.InvertedSrad),
        };
    }

    private static string Clean(string? text) => text?.Trim() ?? string.Empty;

    // Preserve spaces in strings and in FD time literals with no defined XML normalization.
    internal static string CleanValue(string? text, ushort? dataType, CanOpenFdAccess? fd)
        => dataType is CanOpenDataType.VisibleString or CanOpenDataType.UnicodeString
            || (fd != null && dataType is CanOpenDataType.TimeOfDay or CanOpenDataType.TimeDifference)
            ? text ?? string.Empty : CleanNumber(text, dataType, fd);

    // FD integers use decimal even with leading zeros. Preserve hexadecimal, formulas and non-numeric text.
    internal static string CleanNumber(string? text, ushort? dataType, CanOpenFdAccess? fd)
    {
        if (fd != null && dataType is { } type && (CanOpenDataType.IsSigned(type) || CanOpenDataType.IsUnsigned(type))
            && decimal.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return value.ToString(CultureInfo.InvariantCulture);
        return Clean(text);
    }

    /// <summary>Which entries of a mapping parameter are in use.</summary>
    private sealed class MappingUse
    {
        private const uint SourceAddressMode = 254;
        public const uint DestinationAddressMode = 255;

        public MappingUse(ObjectCompatibility owner, CanOpenObject before, CanOpenObject after, byte nodeBefore, byte nodeAfter)
        {
            NodeBefore = nodeBefore;
            NodeAfter = nodeAfter;
            CountBefore = Count(before, nodeBefore);
            CountAfter = Count(after, nodeAfter);
            MultiplexMode = owner._index >= 0x1600 && before.SubObjects.TryGetValue(0, out var first)
                && ComparedNumber.ReadUnsigned(ValueOf(first), nodeBefore) is { } mode and (SourceAddressMode or DestinationAddressMode)
                ? mode
                : null;
            LastUsed = before.SubObjects
                .Where(s => s.Key != 0 && s.Key <= CountBefore && ValueOf(s.Value) is { Length: > 0 } value && ComparedNumber.ReadUnsigned(value, nodeBefore) != 0)
                .Select(s => s.Key)
                .DefaultIfEmpty((byte)0)
                .Max();

            // Without a number that can be read, every entry counts.
            uint Count(CanOpenObject parameter, byte nodeId)
                => parameter.SubObjects.TryGetValue(0, out var count) && ComparedNumber.ReadUnsigned(ValueOf(count), nodeId) is { } number ? number : byte.MaxValue;

            string ValueOf(CanOpenSubObject entry) => owner.EffectiveOf(entry);
        }

        public byte NodeBefore { get; }

        public byte NodeAfter { get; }

        /// <summary>The mode when sub-index 0 of the baseline made the PDO a multiplexed one (SAM-MPDO or DAM-MPDO) instead of counting entries.</summary>
        public uint? MultiplexMode { get; }

        /// <summary>How many entries sub-index 0 of the baseline counts.</summary>
        public uint CountBefore { get; }

        /// <summary>How many entries sub-index 0 of the candidate counts.</summary>
        public uint CountAfter { get; }

        /// <summary>The last counted entry of the baseline that carries an object; 0 for an empty frame.</summary>
        public byte LastUsed { get; }
    }
}
