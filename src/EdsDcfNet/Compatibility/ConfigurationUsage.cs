namespace EdsDcfNet.Compatibility;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>What one configuration uses of its device, and what a change therefore means for it.</summary>
internal sealed class ConfigurationUsage
{
    private const uint NotValid = 0x80000000;
    private const uint DestinationAddressMode = 255;
    private const byte MaxMappedObjects = 64;
    private const ushort FirstDeviceObject = 0x2000;

    private static readonly byte[] AllNodeIds = Enumerable.Range(ComparedNumber.FirstNodeId,
        ComparedNumber.LastNodeId - ComparedNumber.FirstNodeId + 1).Select(n => (byte)n).ToArray();
    private static readonly byte[] FirstNodeOnly = { ComparedNumber.FirstNodeId };

    private readonly ObjectDictionary _before;
    private readonly ObjectDictionary _after;
    private readonly DeviceCommissioning _node;
    private readonly string? _selectedRate;
    private readonly byte? _nodeId;

    // The objects, sub-objects and dummies the frames carry.
    private readonly Dictionary<(ushort Index, byte SubIndex), Frame> _carried = new();

    // The mapping parameters of the frames in use, with the last sub-index that counts.
    private readonly Dictionary<ushort, uint> _mappings = new();

    // The communication parameters of the frames in use.
    private readonly HashSet<ushort> _communications = new();

    /// <summary>Reads what is used.</summary>
    /// <param name="before">The objects in use, with the values of the configuration.</param>
    /// <param name="after">The objects that are to replace them, with the same values.</param>
    /// <param name="node">Says which node it is and its bit rate.</param>
    /// <param name="profile">Advertised FD rates on the baseline, if applicable.</param>
    /// <param name="cancellationToken">Cancels frame-usage evaluation between possible nodes.</param>
    public ConfigurationUsage(ObjectDictionary before, ObjectDictionary after, DeviceCommissioning node,
        CanOpenFdProfile? profile, CancellationToken cancellationToken)
    {
        (_before, _after, _node) = (before, after, node);
        if (node.FdBitrateIndex is { } selected && profile != null)
        {
            var label = selected.ToString("D2", CultureInfo.InvariantCulture);
            _selectedRate = profile.Bitrates.Find(r => r.Index == label)?.Index
                ?? profile.Bitrates.Find(r => CanOpenFdBitrate.Matches(r.Index, selected))?.Index;
        }
        _nodeId = CanOpenCompatibility.IsStated(node) ? node.NodeId : null;
        foreach (var index in before.Objects.Keys)
        {
            switch (index)
            {
                case >= 0x1600 and <= 0x17FF: AddFrame(index, 0x200, Frame.Received, cancellationToken); break;
                case >= 0x1A00 and <= 0x1BFF: AddFrame(index, 0x200, Frame.Sent, cancellationToken); break;
                case >= 0x1381 and <= 0x13C0: AddFrame(index, 0x80, Frame.AnySafety, cancellationToken); break;
            }
        }
    }

    [Flags]
    private enum Frame
    {
        None = 0,
        Received = 1,
        Sent = 2,
        SafetyReceived = 4,
        SafetySent = 8,
        AnyReceived = Received | SafetyReceived,
        AnySent = Sent | SafetySent,
        AnySafety = SafetyReceived | SafetySent,
    }

    /// <summary>
    /// A copy of the objects of a device with the values a configuration sets. Only what could be
    /// written counts: some tools note a value for every object.
    /// </summary>
    /// <param name="device">The objects of a revision of the device.</param>
    /// <param name="baseline">The objects of the revision the configuration is for.</param>
    /// <param name="configuration">The objects of the configuration.</param>
    public static ObjectDictionary Configure(ObjectDictionary device, ObjectDictionary baseline, ObjectDictionary configuration)
    {
        var result = ModelCloner.CloneObjectDictionary(device);
        foreach (var pair in result.Objects)
        {
            var entry = pair.Value;
            baseline.Objects.TryGetValue(pair.Key, out var known);
            configuration.Objects.TryGetValue(pair.Key, out var source);
            var isWritable = known is not null && ObjectCompatibility.CanWrite(known.AccessType, known.FdAccess);
            entry.ParameterValue = isWritable ? source?.ParameterValue : null;
            entry.DownloadFile = isWritable ? source?.DownloadFile : null;
            entry.UploadFile = null;
            foreach (var sub in entry.SubObjects)
            {
                sub.Value.ParameterValue = known is not null && known.SubObjects.TryGetValue(sub.Key, out var knownSub) && ObjectCompatibility.CanWrite(knownSub.AccessType, knownSub.FdAccess)
                    && source is not null && source.SubObjects.TryGetValue(sub.Key, out var sourceSub)
                    ? sourceSub.ParameterValue
                    : null;
            }
        }

        return result;
    }

    /// <summary>The same change with the rule that applies to the configuration.</summary>
    public CompatibilityFinding Rate(CompatibilityFinding finding) => finding with { Rule = RuleFor(finding) };

    private CompatibilityRule RuleFor(CompatibilityFinding finding)
    {
        var rule = finding.Rule;
        if (rule.Impact < CompatibilityImpact.Review)
        {
            return rule;
        }

        if (finding.Index is not { } index)
        {
            return RuleForDevice(finding);
        }

        if (finding.Attribute == "DefaultValue")
        {
            // Whoever wrote the old default down may have wanted the default, whatever it is.
            return ValuesOf(index, finding.SubIndex) is [var own]
                ? IsDefault(own, finding.Baseline)
                    ? CompatibilityRules.ConfiguredDefaultChanged
                    : CompatibilityRules.SetByConfiguration
                : finding.SubIndex == 1 && TurnsSrdo(index) ? CompatibilityRules.FrameBroken
                : rule == CompatibilityRules.Removed || IsParameterOfUnusedFrame(index) ? Unused(index, rule) : rule;
        }

        var use = UseOf(index, finding.SubIndex);
        if (rule == CompatibilityRules.MappingLost)
        {
            return LosesMapping(finding, use) ? CompatibilityRules.FrameBroken : CompatibilityRules.NotUsedByNode;
        }

        if (rule == CompatibilityRules.LimitsNarrowed)
        {
            return RuleForLimits(finding, use);
        }

        if (rule == CompatibilityRules.ReadLost)
        {
            if (finding.Attribute == "accessUSDO")
                return Unused(index, rule);
            return (use & Frame.AnySent) != 0 ? CompatibilityRules.FrameBroken : Unused(index, rule);
        }

        if (rule != CompatibilityRules.Removed && rule != CompatibilityRules.ObjectTypeChanged
            && rule != CompatibilityRules.DataTypeChanged && rule != CompatibilityRules.WriteLost)
        {
            return rule;
        }

        var values = ValuesOf(index, finding.SubIndex);
        var isSameValue = rule == CompatibilityRules.DataTypeChanged && values.TrueForAll(v => HasSameBytes(v, TypeAfter(index, finding.SubIndex)));
        if (values.Count > 0 && !isSameValue)
        {
            return CompatibilityRules.ConfiguredValueLost;
        }

        var breaksFrame = finding.Attribute == "accessUSDO" ? false : rule == CompatibilityRules.WriteLost
            ? (use & Frame.AnyReceived) != 0
            : use != Frame.None || IsNeededParameter(index, finding.SubIndex);
        return breaksFrame
            ? CompatibilityRules.FrameBroken
            : values.Count > 0 ? CompatibilityRules.SetByConfiguration
            : Unused(index, rule);
    }

    // Bit rates and dummies: what the node does not use is no loss.
    private CompatibilityRule RuleForDevice(CompatibilityFinding finding)
    {
        const string bitRate = "BaudRate_";
        const string dummy = "Dummy";
        var attribute = finding.Attribute!;
        if (attribute.StartsWith("FdBitrate_", StringComparison.Ordinal) && _selectedRate != null)
            return string.Equals(attribute, "FdBitrate_" + _selectedRate, StringComparison.OrdinalIgnoreCase)
                ? finding.Rule : CompatibilityRules.NotUsedByNode;
        if (attribute.StartsWith(bitRate, StringComparison.Ordinal))
        {
            var isKnown = _node.Baudrate != 0 && !_node.IsBaudrateAssumed;
            return isKnown && attribute != bitRate + _node.Baudrate.ToString(CultureInfo.InvariantCulture) ? CompatibilityRules.NotUsedByNode : finding.Rule;
        }

        if (finding.Name != "DummyUsage")
        {
            return finding.Rule;
        }

        return _carried.Keys.Any(c => attribute == dummy + c.Index.ToString("X4", CultureInfo.InvariantCulture)) ? CompatibilityRules.FrameBroken : CompatibilityRules.NotUsedByNode;
    }

    // An object that a PDO writes can get any value.
    private CompatibilityRule RuleForLimits(CompatibilityFinding finding, Frame use)
    {
        var (index, subIndex) = (finding.Index.GetValueOrDefault(), finding.SubIndex);
        if (ValuesOf(index, subIndex) is [var own])
        {
            var type = TypeAfter(index, subIndex);
            var isUpper = finding.Attribute == "HighLimit";
            var value = ComparedNumber.Read(own.Value, type, _nodeId);
            var limit = ComparedNumber.Read(finding.Candidate, type, _nodeId) ?? ComparedNumber.BoundOf(type, isUpper);
            if (value is null || limit is null)
            {
                return finding.Rule;
            }

            if (isUpper ? limit.IsBelow(value) : value.IsBelow(limit))
            {
                return CompatibilityRules.ConfiguredValueNotAllowed;
            }

            return (use & Frame.AnyReceived) != 0 ? finding.Rule : CompatibilityRules.SetByConfiguration;
        }

        return (use & Frame.AnyReceived) != 0 ? finding.Rule : Unused(index, finding.Rule);
    }

    // What the communication profile defines, a master and the device itself use without any configuration.
    private static CompatibilityRule Unused(ushort index, CompatibilityRule rule)
        => index >= FirstDeviceObject || IsFrameParameter(index) ? CompatibilityRules.NotConfigured : rule;

    // The default may be a formula. Without a stated node-ID, the default of any node may be meant.
    private bool IsDefault(ConfiguredValue value, string baseline)
        => _nodeId is { } nodeId
            ? IsDefaultFor(value, baseline, nodeId)
            : Enumerable.Range(ComparedNumber.FirstNodeId, ComparedNumber.LastNodeId).Any(n => IsDefaultFor(value, baseline, (byte)n));

    private static bool IsDefaultFor(ConfiguredValue value, string baseline, byte nodeId)
        => ComparedNumber.AreSame(value.Value, value.DataType, baseline, value.DataType, nodeId, nodeId);

    // An SRDO in use that is sent instead of received, the other way round, or switched off.
    private bool TurnsSrdo(ushort index)
        => index is >= 0x1301 and <= 0x1340 && FrameNodes(index).Any(nodeId => !IsOff(_before, index, nodeId)
            && Number(_before, index, 1, nodeId) is { } before
            && Number(_after, index, 1, nodeId) is { } after && before != after);

    private static bool IsFrameParameter(ushort index)
        => index is >= 0x1301 and <= 0x1340 or >= 0x1381 and <= 0x13C0 or >= 0x1400 and <= 0x1BFF;

    // A frame needs its COB-IDs; the first sub-index of an SRDO is its direction.
    private bool IsNeededParameter(ushort index, byte? subIndex)
        => _communications.Contains(index)
            ? subIndex.GetValueOrDefault() <= 1 || ObjectCompatibility.IsCobId(index, subIndex)
            : _mappings.TryGetValue(index, out var last) && subIndex.GetValueOrDefault() <= last;

    private bool IsParameterOfUnusedFrame(ushort index)
    {
        if (!IsFrameParameter(index))
        {
            return false;
        }

        var communication = CommunicationOf(index);
        return FrameNodes(communication).All(nodeId => IsUnused(communication, nodeId));
    }

    private static ushort CommunicationOf(ushort index) => index switch
    {
        >= 0x1381 and <= 0x13C0 => (ushort)(index - 0x80),
        >= 0x1600 and <= 0x17FF or >= 0x1A00 and <= 0x1BFF => (ushort)(index - 0x200),
        _ => index,
    };

    // Mapping layout and communication availability must be rated using the
    // same node. Consider communication formulas even when the mapping is literal.
    internal byte[] MappingNodes(ushort mapping) => FrameNodes(CommunicationOf(mapping), mapping);

    internal bool IsMappingUsed(ushort mapping, byte nodeId) => !IsUnused(CommunicationOf(mapping), nodeId);

    // A frame that only the new revision switches on is in use from then on; without the entry it cannot be on.
    private bool IsUnused(ushort communication, byte nodeId)
        => IsOff(_before, communication, nodeId)
            && (IsOff(_after, communication, nodeId) || !_after.Objects.TryGetValue(communication, out var parameter) || !parameter.SubObjects.ContainsKey(1));

    // The revision that has the frame in use, the one before if both do.
    private ObjectDictionary RevisionOf(ushort communication, byte nodeId)
        => IsOff(_before, communication, nodeId) ? _after : _before;

    // The direction 0 switches an SRDO off, bit 31 of its COB-ID a PDO. One that does not say it counts as used.
    private static bool IsOff(ObjectDictionary objects, ushort communication, byte nodeId)
        => Number(objects, communication, 1, nodeId) is { } value && (communication < 0x1400 ? value == 0 : (value & NotValid) != 0);

    private bool LosesMapping(CompatibilityFinding finding, Frame use)
    {
        var entry = _after.Objects[finding.Index.GetValueOrDefault()];
        var (mode, access, isForSafety, fd) = finding.SubIndex is { } subIndex && entry.SubObjects[subIndex] is var sub
            ? (sub.PdoMappingMode, sub.AccessType, sub.SrdoMapping, sub.FdAccess)
            : (entry.PdoMappingMode, entry.AccessType, entry.SrdoMapping, entry.FdAccess);
        if (finding.Attribute == "SRDOMapping")
        {
            if (fd == null)
                return (use & Frame.AnySafety) != 0;
            var safety = fd.Srdo.GetValueOrDefault();
            return (use.HasFlag(Frame.SafetyReceived) && !safety.HasFlag(ProcessDataAccess.Receive))
                || (use.HasFlag(Frame.SafetySent) && !safety.HasFlag(ProcessDataAccess.Transmit));
        }

        var (receive, transmit) = ObjectCompatibility.Directions(mode, access, fd);
        return (use.HasFlag(Frame.Received) && !receive)
            || (use.HasFlag(Frame.Sent) && !transmit)
            || (fd == null && !isForSafety && ((use.HasFlag(Frame.SafetyReceived) && !receive) || (use.HasFlag(Frame.SafetySent) && !transmit)));
    }

    // The use of an object covers its sub-objects.
    private Frame UseOf(ushort index, byte? subIndex)
        => _carried.Where(c => c.Key.Index == index && c.Key.SubIndex == (subIndex ?? c.Key.SubIndex))
            .Aggregate(Frame.None, (all, c) => all | c.Value);

    // The values the configuration sets for an object with its sub-objects, or for one of them.
    private List<ConfiguredValue> ValuesOf(ushort index, byte? subIndex)
    {
        var entry = _before.Objects[index];
        IEnumerable<ConfiguredValue> values = entry.SubObjects.Where(s => s.Key == (subIndex ?? s.Key))
            .Select(s => new ConfiguredValue(ObjectCompatibility.CleanValue(s.Value.ParameterValue, s.Value.DataType, s.Value.FdAccess), s.Value.DataType));
        if (subIndex is null)
        {
            var value = ObjectCompatibility.CleanValue(entry.ParameterValue, entry.DataType, entry.FdAccess);
            values = values.Append(new ConfiguredValue(value.Length > 0 ? value : (entry.DownloadFile ?? string.Empty).Trim(), entry.DataType));
        }

        return values.Where(v => v.Value.Length > 0).ToList();
    }

    private ushort? TypeAfter(ushort index, byte? subIndex)
        => subIndex is { } sub ? _after.Objects[index].SubObjects[sub].DataType : _after.Objects[index].DataType;

    // A value within the range of both integer types of the same length is sent as the same bytes.
    private bool HasSameBytes(ConfiguredValue value, ushort? typeAfter)
    {
        var (before, after) = (value.DataType.GetValueOrDefault(), typeAfter.GetValueOrDefault());
        return IsInteger(before) && IsInteger(after)
            && CanOpenDataType.TryGetBitLength(before) == CanOpenDataType.TryGetBitLength(after)
            && ComparedNumber.Read(value.Value, after, _nodeId) is not null;

        static bool IsInteger(ushort type) => CanOpenDataType.IsSigned(type) || CanOpenDataType.IsUnsigned(type);
    }

    // The direction of an SRDO is its sub-index 1.
    private Frame SafetyFrameOf(ushort communication, byte nodeId)
        => Number(RevisionOf(communication, nodeId), communication, 1, nodeId) switch
        {
            1 => Frame.SafetySent,
            2 => Frame.SafetyReceived,
            _ => Frame.AnySafety,
        };

    // A stated node is evaluated exactly. If a node is not stated, frame use is
    // the union of possible nodes, so a change cannot be rated unused merely
    // because node 1 happens not to use it. Literal parameters need just one pass.
    private byte[] FrameNodes(ushort communication, ushort? mapping = null)
    {
        if (_nodeId is { } nodeId)
            return new[] { nodeId };

        return HasFormula(_before, communication, 1) || HasFormula(_after, communication, 1)
            || (mapping is { } index && (HasFormula(_before, index, null) || HasFormula(_after, index, null)))
            ? AllNodeIds : FirstNodeOnly;
    }

    private static bool HasFormula(ObjectDictionary objects, ushort index, byte? subIndex)
        => objects.Objects.TryGetValue(index, out var parameter)
            && parameter.SubObjects.Any(sub => (subIndex is not { } specified || sub.Key == specified)
                && NodeIdFormula.IsFormula(EffectiveText(sub.Value)));

    private static string EffectiveText(CanOpenSubObject entry)
        => ObjectCompatibility.CleanNumber(string.IsNullOrWhiteSpace(entry.ParameterValue)
            ? entry.DefaultValue : entry.ParameterValue, entry.DataType, entry.FdAccess);

    // Note each possible mapping and direction coherently for the same node,
    // accumulating use across nodes but never mixing fields from different nodes.
    private void AddFrame(ushort mapping, ushort distance, Frame frame, CancellationToken cancellationToken)
    {
        var communication = (ushort)(mapping - distance);
        foreach (var nodeId in FrameNodes(communication, mapping))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsUnused(communication, nodeId))
                continue;

            var objects = RevisionOf(communication, nodeId);
            var direction = frame == Frame.AnySafety ? SafetyFrameOf(communication, nodeId) : frame;
            // A multiplexed PDO names its object in the frame; only one that is sent to an address maps it.
            var count = Number(objects, mapping, 0, nodeId) ?? MaxMappedObjects;
            var last = count <= MaxMappedObjects ? count : count == DestinationAddressMode && direction == Frame.Sent ? 1u : 0u;
            _mappings.TryGetValue(mapping, out var previous);
            _mappings[mapping] = Math.Max(previous, last);
            _communications.Add(communication);
            for (byte subIndex = 1; subIndex <= last; subIndex++)
            {
                if (Number(objects, mapping, subIndex, nodeId) is { } entry && entry != 0)
                {
                    var key = ((ushort)(entry >> 16), (byte)(entry >> 8));
                    _carried.TryGetValue(key, out var known);
                    _carried[key] = known | direction;
                }
            }
        }
    }

    private static uint? Number(ObjectDictionary objects, ushort index, byte subIndex, byte nodeId)
        => objects.Objects.TryGetValue(index, out var parameter) && parameter.SubObjects.TryGetValue(subIndex, out var entry)
            ? ComparedNumber.ReadUnsigned(EffectiveText(entry), nodeId)
            : null;

    private sealed record ConfiguredValue(string Value, ushort? DataType);
}
