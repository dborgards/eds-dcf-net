namespace EdsDcfNet.Compatibility;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>Rates the changes of an object dictionary.</summary>
internal sealed class ObjectCompatibility
{
    private const byte MaxMappedObjects = 64;
    private const uint NotValid = 0x80000000;

    private readonly ObjectDictionary _before;
    private readonly ObjectDictionary _after;
    private readonly bool _configured;
    private readonly List<CompatibilityFinding> _findings;

    // The object that is compared.
    private ushort _index;
    private byte? _subIndex;
    private string _name = string.Empty;

    public ObjectCompatibility(ObjectDictionary before, ObjectDictionary after, bool configured, List<CompatibilityFinding> findings)
        => (_before, _after, _configured, _findings) = (before, after, configured, findings);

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
        if (before.SubObjects.Count == 0 && after.SubObjects.Count == 0)
        {
            CompareAccess(Entry.Of(before), Entry.Of(after));
            CompareValues(Entry.Of(before), Entry.Of(after), RuleForValue);
            return;
        }

        var mapping = IsMapping(_index) ? new MappingUse(this, before, after) : null;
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

            var entryBefore = Entry.Of(before, first);
            var entryAfter = Entry.Of(after, second);
            CompareGeneral(entryBefore, entryAfter);
            CompareAccess(entryBefore, entryAfter);
            CompareValues(entryBefore, entryAfter, mapping is null ? RuleForValue : (_, _) => RuleForMapping(mapping));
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
        var (receiveBefore, transmitBefore) = Directions(before);
        var (receiveAfter, transmitAfter) = Directions(after);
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
            var rule = configured ? null : RuleOf(before.DefaultValue, after.DefaultValue);
            Add(rule ?? CompatibilityRules.DefaultChanged, "DefaultValue", before.DefaultValue, after.DefaultValue);
        }

        if (configured && !ComparedNumber.AreSame(before.ParameterValue, before.DataType, after.ParameterValue, after.DataType))
        {
            var rule = ComparedNumber.AreSame(before.Effective, before.DataType, after.Effective, after.DataType)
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

        var first = before.Length > 0 ? ComparedNumber.Read(before, typeBefore) : ComparedNumber.BoundOf(typeBefore, upper);
        var second = after.Length > 0 ? ComparedNumber.Read(after, typeAfter) : ComparedNumber.BoundOf(typeAfter, upper);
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
            // Bit 31 marks a message the device does not use until somebody configures it.
            return ComparedNumber.ReadUnsigned(before) is { } cobId && (cobId & NotValid) == 0
                ? CompatibilityRules.CobIdChanged
                : CompatibilityRules.CommunicationSettingChanged;
        }

        // The highest sub-index follows from the sub-objects.
        if (_subIndex == 0 && _index != 0x1003 && ComparedNumber.ReadUnsigned(before) is { } countBefore && ComparedNumber.ReadUnsigned(after) is { } countAfter)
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

    private CompatibilityRule RuleForMapping(MappingUse mapping)
    {
        var subIndex = _subIndex.GetValueOrDefault();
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

    private string EffectiveOf(string? parameterValue, string? defaultValue)
        => _configured && !string.IsNullOrWhiteSpace(parameterValue) ? parameterValue!.Trim() : Clean(defaultValue);

    // The mapping parameters of RPDOs, TPDOs and SRDOs.
    private static bool IsMapping(ushort index)
        => index is >= 0x1600 and <= 0x17FF or >= 0x1A00 and <= 0x1BFF or >= 0x1381 and <= 0x13C0;

    private static bool IsCobId(ushort index, byte? subIndex)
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

    private static bool CanWrite(AccessType access) => access is not (AccessType.ReadOnly or AccessType.Constant);

    // rwr is written by SDO and read by TPDO, rww the other way round (CiA 306).
    private static (bool Receive, bool Transmit) Directions(Entry entry)
        => (
            entry.Mapping is not (PdoMappingMode.No or PdoMappingMode.Tpdo)
                && entry.Access is AccessType.ReadWrite or AccessType.WriteOnly or AccessType.ReadWriteOutput,
            entry.Mapping is not (PdoMappingMode.No or PdoMappingMode.Rpdo)
                && entry.Access is AccessType.ReadWrite or AccessType.ReadOnly or AccessType.ReadWriteInput or AccessType.Constant);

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
            Mapping = entry.PdoMappingMode,
            DefaultValue = CleanValue(entry.DefaultValue, entry.DataType),
            ParameterValue = CleanValue(entry.ParameterValue, entry.DataType),
            LowLimit = Clean(entry.LowLimit),
            HighLimit = Clean(entry.HighLimit),
            ObjFlags = entry.ObjFlags,
            SrdoMapping = entry.SrdoMapping,
            InvertedSrad = Clean(entry.InvertedSrad),
        };

        // The limits of an array stored with CompactSubObj hold for all its elements.
        public static Entry Of(CanOpenObject owner, CanOpenSubObject entry)
        {
            var shared = owner.CompactSubObj is > 0 && entry.SubIndex is not (0 or 0xFF);
            return new Entry
            {
                Name = Clean(entry.ParameterName),
                Denotation = Clean(entry.Denotation),
                ParamRefd = Clean(entry.ParamRefd),
                ObjectType = entry.ObjectType,
                DataType = entry.DataType,
                Access = entry.AccessType,
                Mapping = entry.PdoMappingMode,
                DefaultValue = CleanValue(entry.DefaultValue, entry.DataType),
                ParameterValue = CleanValue(entry.ParameterValue, entry.DataType),
                LowLimit = Clean(shared && string.IsNullOrWhiteSpace(entry.LowLimit) ? owner.LowLimit : entry.LowLimit),
                HighLimit = Clean(shared && string.IsNullOrWhiteSpace(entry.HighLimit) ? owner.HighLimit : entry.HighLimit),
                ObjFlags = entry.ObjFlags,
                SrdoMapping = entry.SrdoMapping,
                InvertedSrad = Clean(entry.InvertedSrad),
            };
        }
    }

    private static string Clean(string? text) => text?.Trim() ?? string.Empty;

    // Spaces around a string belong to it.
    private static string CleanValue(string? text, ushort? dataType)
        => dataType is CanOpenDataType.VisibleString or CanOpenDataType.UnicodeString ? text ?? string.Empty : Clean(text);

    /// <summary>Which entries of a mapping parameter are in use.</summary>
    private sealed class MappingUse
    {
        public MappingUse(ObjectCompatibility owner, CanOpenObject before, CanOpenObject after)
        {
            CountBefore = Count(before);
            CountAfter = Count(after);
            LastUsed = before.SubObjects
                .Where(s => s.Key != 0 && s.Key <= CountBefore && ValueOf(s.Value) is { Length: > 0 } value && ComparedNumber.ReadUnsigned(value) != 0)
                .Select(s => s.Key)
                .DefaultIfEmpty((byte)0)
                .Max();

            // Without a number that can be read, every entry counts.
            uint Count(CanOpenObject parameter)
                => parameter.SubObjects.TryGetValue(0, out var count) && ComparedNumber.ReadUnsigned(ValueOf(count)) is { } number ? number : byte.MaxValue;

            string ValueOf(CanOpenSubObject entry) => owner.EffectiveOf(entry.ParameterValue, entry.DefaultValue);
        }

        /// <summary>How many entries sub-index 0 of the baseline counts.</summary>
        public uint CountBefore { get; }

        /// <summary>How many entries sub-index 0 of the candidate counts.</summary>
        public uint CountAfter { get; }

        /// <summary>The last counted entry of the baseline that carries an object; 0 for an empty frame.</summary>
        public byte LastUsed { get; }
    }
}
