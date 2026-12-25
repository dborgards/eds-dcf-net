namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using Finding = EdsDcfNet.Validation.IniValidationIssue;
using Severity = EdsDcfNet.Validation.IniValidationSeverity;

/// <summary>
/// Checks a DCF against the EDS it is based on (<c>REFnnn</c>): whether both describe the same
/// device, what the DCF states about an object that the EDS contradicts, and whether configured
/// values keep to the limits of the EDS.
/// </summary>
/// <remarks>
/// Only a contradiction is reported. An entry the DCF leaves out contradicts nothing, and names
/// are not compared. Values are compared as numbers of their data type, not as text.
/// </remarks>
internal sealed class DataSheetChecker
{
    // Objects a node creates for network variables at run time (CiA 302-4).
    private const ushort FirstDynamicIndex = 0xA000;
    private const ushort LastDynamicIndex = 0xAFFF;

    // How many addresses a message names before it only counts the rest.
    private const int NamedAddresses = 10;

    private readonly string _sourceName;
    private readonly RawIniDocument _document;
    private readonly DeviceConfigurationFile _dcf;
    private readonly IReadOnlyList<ParseDiagnostic> _diagnostics;
    private readonly DeviceInfo _edsInfo;
    private readonly Dictionary<ushort, CanOpenObject> _described;
    private readonly bool _hasModules;
    private readonly bool _hasDynamicChannels;
    private readonly string _edsName;
    private readonly byte? _nodeId;
    private readonly HashSet<int> _outsideOwnLimits;
    private readonly List<Finding> _findings;
    private readonly CancellationToken _cancellationToken;

    public DataSheetChecker(
        string sourceName,
        RawIniDocument document,
        CanOpenReadResult<DeviceConfigurationFile> dcf,
        ElectronicDataSheet eds,
        string? edsName,
        IEnumerable<Finding> reported,
        List<Finding> findings,
        CancellationToken cancellationToken)
    {
        _sourceName = sourceName;
        _document = document;
        _dcf = dcf.Model;
        _diagnostics = dcf.Diagnostics;

        // The EDS may be built in code; a store that is null has no entries.
        _edsInfo = eds.DeviceInfo ?? new DeviceInfo();
        _described = eds.ObjectDictionary?.Objects ?? new Dictionary<ushort, CanOpenObject>();
        _hasModules = eds.SupportedModules.Count > 0;
        _hasDynamicChannels = eds.DynamicChannels?.Segments is { Count: > 0 };
        _edsName = string.IsNullOrWhiteSpace(edsName) ? "the EDS" : edsName!;
        _outsideOwnLimits = new HashSet<int>(reported
            .Where(f => f.Cause is "VAL004.above-maximum" or "VAL004.below-minimum")
            .Select(f => f.Line.GetValueOrDefault()));
        _findings = findings;
        _cancellationToken = cancellationToken;

        // The reader puts 1 in the place of a NodeID that is missing or malformed, which nobody configured.
        var nodeId = _dcf.DeviceCommissioning.NodeId;
        var isStated = !string.IsNullOrWhiteSpace(document.GetDeviceCommissioning()?.GetValue("NodeID"));
        _nodeId = isStated && !_diagnostics.Any(d => d.Code == ParseDiagnosticCodes.InvalidNodeId) ? nodeId : null;
    }

    public void Run()
    {
        // Every object of another device would differ; that would hide the actual problem.
        if (!CheckIdentity())
        {
            return;
        }

        CheckRevision();
        CheckBaudRate();
        CheckObjects();
    }

    private bool CheckIdentity()
    {
        var own = _dcf.DeviceInfo;
        var other = _edsInfo;
        var before = _findings.Count;
        CheckNumber("REF007.vendor-number", "VendorNumber", own.VendorNumber, other.VendorNumber);
        CheckNumber("REF007.product-number", "ProductNumber", own.ProductNumber, other.ProductNumber);
        return _findings.Count == before;

        void CheckNumber(string cause, string key, uint number, uint expected)
        {
            // 0 is a placeholder and names no device.
            if (number != 0 && expected != 0 && number != expected)
            {
                Add(Severity.Error, cause, _document.Get("DeviceInfo"), "DeviceInfo", key,
                    key + " is " + Hex(expected) + " in " + _edsName + ": it describes another device. The objects were not compared.");
            }
        }
    }

    private void CheckRevision()
    {
        var own = _dcf.DeviceInfo.RevisionNumber;
        var other = _edsInfo.RevisionNumber;
        if (own != 0 && other != 0 && own != other)
        {
            Add(Severity.Warning, "REF008.revision-number", _document.Get("DeviceInfo"), "DeviceInfo", "RevisionNumber",
                "RevisionNumber is " + Hex(other) + " in " + _edsName + ".");
        }
    }

    private void CheckBaudRate()
    {
        var section = _document.GetDeviceCommissioning();
        var rate = _dcf.DeviceCommissioning.Baudrate;

        // The reader replaces a missing or malformed rate by a default, which nobody configured.
        if (section?.GetValue("Baudrate") is null || rate == 0 || _diagnostics.Any(d => d.Code == ParseDiagnosticCodes.InvalidBaudrate))
        {
            return;
        }

        var supported = SupportedRates(_edsInfo.SupportedBaudRates);
        if (supported.Count > 0 && !supported.Contains(rate))
        {
            Add(Severity.Error, "REF009.baud-rate-unsupported", section, section.Name, "Baudrate",
                _edsName + " lists " + string.Join(", ", supported.Select(r => r.ToString(CultureInfo.InvariantCulture))) + " kbit/s only.");
        }
    }

    private static List<ushort> SupportedRates(BaudRates? rates)
    {
        var result = new List<ushort>();
        if (rates is null)
        {
            return result;
        }

        Add(rates.BaudRate10, 10);
        Add(rates.BaudRate20, 20);
        Add(rates.BaudRate50, 50);
        Add(rates.BaudRate100, 100);
        Add(rates.BaudRate125, 125);
        Add(rates.BaudRate250, 250);
        Add(rates.BaudRate500, 500);
        Add(rates.BaudRate800, 800);
        Add(rates.BaudRate1000, 1000);
        return result;

        void Add(bool isSupported, ushort rate)
        {
            if (isSupported)
            {
                result.Add(rate);
            }
        }
    }

    private void CheckObjects()
    {
        var described = _described;
        var configured = _dcf.ObjectDictionary.Objects;
        foreach (var own in configured.Values.OrderBy(o => o.Index))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (described.TryGetValue(own.Index, out var other))
            {
                CheckObject(own, other);
            }
            else if (!MayComeFromElsewhere(own.Index))
            {
                var name = SectionName(own.Index);
                Add(Severity.Error, "REF001.object-unknown", _document.Get(name), name, null, "The object is not in " + _edsName + ".");
            }
        }

        var missing = described.Keys.Where(index => !configured.ContainsKey(index)).OrderBy(index => index)
            .Select(index => index.ToString("X4", CultureInfo.InvariantCulture)).ToList();
        if (missing.Count > 0)
        {
            Add(Severity.Warning, "REF002.objects-missing", null, null, null, "Objects of " + _edsName + " are missing in the DCF: " + Name(missing) + ".");
        }
    }

    /// <summary>Modules and dynamic channels bring objects that the EDS describes outside its object lists.</summary>
    private bool MayComeFromElsewhere(ushort index) =>
        _hasModules ||
        (index is >= FirstDynamicIndex and <= LastDynamicIndex && _hasDynamicChannels);

    private void CheckObject(CanOpenObject own, CanOpenObject other)
    {
        var name = SectionName(own.Index);
        var section = _document.Get(name);
        CheckObjectType(section, name, own.ObjectType, other.ObjectType);

        // With CompactSubObj an object states type, access and values for its elements. Written out,
        // the elements do, and only those are comparable then.
        var isCompact = own.CompactSubObj is > 0;
        var sameStorage = isCompact == other.CompactSubObj is > 0;
        var hasElements = own.SubObjects.Count > 0 || other.SubObjects.Count > 0;
        var reported = new HashSet<string>(StringComparer.Ordinal);
        if (!hasElements || (isCompact && sameStorage))
        {
            var first = _findings.Count;
            CheckAttributes(section, name, Entry.Of(own), Entry.Of(other));
            reported.UnionWith(_findings.Skip(first).Select(f => f.Message));
        }

        if (!hasElements)
        {
            CheckConfiguredValue(section, name, "ParameterValue", Entry.Of(own), Entry.Of(other));
            return;
        }

        foreach (var sub in own.SubObjects.Values.OrderBy(s => s.SubIndex))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var subName = name + "sub" + sub.SubIndex.ToString("X", CultureInfo.InvariantCulture);
            var subSection = _document.Get(subName);
            if (!other.SubObjects.TryGetValue(sub.SubIndex, out var otherSub))
            {
                // An element without a section of its own exists because of the count its object states.
                if (!MayComeFromElsewhere(own.Index))
                {
                    Add(Severity.Error, "REF001.sub-index-unknown", subSection ?? section, subSection is null ? name : subName, null,
                        "Sub-index " + sub.SubIndex.ToString("X2", CultureInfo.InvariantCulture) + "h is not in " + _edsName + ".");
                }

                continue;
            }

            var ownEntry = Entry.Of(sub);
            var otherEntry = Entry.Of(otherSub);
            if (subSection is not null)
            {
                CheckObjectType(subSection, subName, sub.ObjectType, otherSub.ObjectType);
                CheckAttributes(subSection, subName, ownEntry, otherEntry);
            }
            else if (sub.SubIndex is not (0 or 0xFF))
            {
                CheckCompactElement(section, name, sub.SubIndex, ownEntry, otherEntry, reported);
            }

            CheckConfiguredElement(section, name, subSection, subName, sub.SubIndex, ownEntry, otherEntry);
        }

        var missing = other.SubObjects.Keys.Where(sub => !own.SubObjects.ContainsKey(sub)).OrderBy(sub => sub)
            .Select(sub => sub.ToString("X2", CultureInfo.InvariantCulture)).ToList();
        if (missing.Count > 0)
        {
            Add(Severity.Warning, "REF002.sub-indices-missing", section, name, null,
                "Sub-indices of " + _edsName + " are missing in the DCF: " + Name(missing) + ".");
        }
    }

    /// <summary>
    /// Compares an element the DCF states once for all elements with that of the EDS. The EDS can
    /// write out some or all of its elements, and those can differ from each other, so each is
    /// compared; a difference already reported for the object or an earlier element is not repeated.
    /// </summary>
    private void CheckCompactElement(RawSection? section, string name, byte subIndex, Entry own, Entry other, HashSet<string> reported)
    {
        var first = _findings.Count;
        CheckAttributes(section, name, own, other);
        for (var i = _findings.Count - 1; i >= first; i--)
        {
            var finding = _findings[i];
            if (reported.Add(finding.Message))
            {
                _findings[i] = finding with
                {
                    Message = "Sub-index " + subIndex.ToString("X2", CultureInfo.InvariantCulture) + "h: " + finding.Message,
                };
            }
            else
            {
                _findings.RemoveAt(i);
            }
        }
    }

    private void CheckConfiguredElement(
        RawSection? section, string name, RawSection? subSection, string subName, byte subIndex, Entry own, Entry other)
    {
        // The reader applies the list of values of the object last, so its entry wins over the section of the element.
        var values = _document.Get(name + "Value");
        var entry = values?.Entries.Values
            .Where(e => !string.IsNullOrEmpty(e.Value) && SectionEntryKeys.TryParseCompactListSubIndex(e.Key, out var listed) && listed == subIndex)
            .OrderBy(e => e.Line)
            .LastOrDefault();
        if (entry is not null)
        {
            CheckConfiguredValue(values, values!.Name, entry.Key, own, other);
        }
        else
        {
            CheckConfiguredValue(subSection ?? section, subSection is null ? name : subName, "ParameterValue", own, other);
        }
    }

    private void CheckObjectType(RawSection? section, string name, byte own, byte other)
    {
        if (section?.GetValue("ObjectType") is not null && own != other)
        {
            Add(Severity.Error, "REF003.object-type", section, name, "ObjectType",
                "ObjectType is 0x" + other.ToString("X", CultureInfo.InvariantCulture) + " in " + _edsName + ".");
        }
    }

    private void CheckAttributes(RawSection? section, string name, Entry own, Entry other)
    {
        if (section is null)
        {
            return;
        }

        if (section.GetValue("DataType") is not null && own.DataType is { } type && other.DataType is { } otherType && type != otherType)
        {
            Add(Severity.Error, "REF003.data-type", section, name, "DataType", "DataType is " + ValueSupport.TypeName(otherType) + " in " + _edsName + ".");
        }

        if (section.GetValue("AccessType") is not null && own.Access != other.Access)
        {
            Add(Severity.Warning, "REF004.access-type", section, name, "AccessType",
                "AccessType is " + ValueConverter.AccessTypeToString(other.Access) + " in " + _edsName + ".");
        }

        if (section.GetValue("PDOMapping") is not null && own.PdoMapping != other.PdoMapping)
        {
            Add(Severity.Warning, "REF004.pdo-mapping", section, name, "PDOMapping", "PDOMapping is " + (other.PdoMapping ? "1" : "0") + " in " + _edsName + ".");
        }

        CheckValue("REF005.default-value", "DefaultValue", own.Default, other.Default);
        CheckValue("REF005.low-limit", "LowLimit", own.Low, other.Low);
        CheckValue("REF005.high-limit", "HighLimit", own.High, other.High);

        void CheckValue(string cause, string key, string? value, string? expected)
        {
            if (section.GetValue(key) is not null && !string.IsNullOrWhiteSpace(value) && !string.IsNullOrWhiteSpace(expected) &&
                !IsSameValue(value!.Trim(), own.DataType, expected!.Trim(), other.DataType))
            {
                Add(Severity.Warning, cause, section, name, key, key + " is " + expected.Trim() + " in " + _edsName + ".");
            }
        }
    }

    private bool IsSameValue(string own, ushort? ownType, string other, ushort? otherType)
    {
        if (string.Equals(own, other, StringComparison.Ordinal))
        {
            return true;
        }

        if (_nodeId is null && IsFormula(own, ownType) != IsFormula(other, otherType))
        {
            // Some tools write the number the formula gives. Without a node-ID there is nothing to compare it with.
            return true;
        }

        // Two formulas that agree for one node-ID agree for all: they are $NODEID plus an offset.
        var nodeId = _nodeId ?? CanOpenNodeId.MinValue;
        return Evaluate(own, ownType, nodeId) is { } left && Evaluate(other, otherType, nodeId) is { } right && left.CompareTo(right) == 0;

        // In a string, $NODEID is text like any other.
        static bool IsFormula(string value, ushort? type) =>
            ObjectValueValidator.IsFormula(value) && (type is not { } known || ValueSupport.IsNumeric(known));
    }

    private void CheckConfiguredValue(RawSection? section, string name, string key, Entry own, Entry other)
    {
        // A value of another type is reported for its type.
        if (own.Value is not { } raw || string.IsNullOrWhiteSpace(raw) || own.DataType != other.DataType ||
            Evaluate(raw, own.DataType, _nodeId) is not { } value ||
            IsReportedForItsOwnLimits())
        {
            return;
        }

        if (IsBelow(value, other))
        {
            Add(Severity.Error, "REF006.below-minimum", section, name, key,
                "ParameterValue " + raw.Trim() + " is below LowLimit " + other.Low!.Trim() + " in " + _edsName + ".");
        }
        else if (IsAbove(value, other))
        {
            Add(Severity.Error, "REF006.above-maximum", section, name, key,
                "ParameterValue " + raw.Trim() + " is above HighLimit " + other.High!.Trim() + " in " + _edsName + ".");
        }

        // The limits alone do not tell: VAL004 can be switched off.
        bool IsReportedForItsOwnLimits() =>
            section?.Get(key) is { } entry && _outsideOwnLimits.Contains(entry.Line) &&
            (IsBelow(value, own) || IsAbove(value, own));
    }

    private bool IsBelow(NumericValue value, Entry entry) => Evaluate(entry.Low, entry.DataType, _nodeId) is { } low && value.CompareTo(low) < 0;

    private bool IsAbove(NumericValue value, Entry entry) => Evaluate(entry.High, entry.DataType, _nodeId) is { } high && value.CompareTo(high) > 0;

    /// <summary>The number a value stands for; <see langword="null"/> when it is none, is invalid or needs a node-ID there is not.</summary>
    private static NumericValue? Evaluate(string? raw, ushort? dataType, byte? nodeId)
    {
        if (string.IsNullOrWhiteSpace(raw) || dataType is not { } type || !ValueSupport.IsNumeric(type))
        {
            return null;
        }

        var text = raw!.Trim();
        var isFormula = ObjectValueValidator.IsFormula(text);
        if (isFormula && nodeId is null)
        {
            return null;
        }

        try
        {
            return ValueSupport.ParseLiteral(text, type, isFormula ? nodeId : null);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or Exceptions.EdsParseException)
        {
            // The rules for values report it.
            return null;
        }
    }

    private void Add(Severity severity, string cause, RawSection? section, string? sectionName, string? key, string message)
    {
        var entry = key is null ? null : section?.Get(key);
        _findings.Add(Finding.Create(severity, cause, _sourceName, entry?.Line ?? section?.Line, sectionName, key, entry?.Value, message));
    }

    private static string SectionName(ushort index) => index.ToString("X", CultureInfo.InvariantCulture);

    private static string Hex(uint number) => "0x" + number.ToString("X8", CultureInfo.InvariantCulture);

    private static string Name(List<string> addresses) =>
        string.Join(", ", addresses.Take(NamedAddresses)) +
        (addresses.Count > NamedAddresses
            ? " and " + (addresses.Count - NamedAddresses).ToString(CultureInfo.InvariantCulture) + " more"
            : string.Empty);

    /// <summary>
    /// What an object or sub-object states. The reader gives an element without a section what its
    /// object with CompactSubObj states; one with a section of its own inherits nothing.
    /// </summary>
    private sealed record Entry(
        ushort? DataType, AccessType Access, bool PdoMapping, string? Default, string? Low, string? High, string? Value)
    {
        public static Entry Of(CanOpenObject item) =>
            new(item.DataType, item.AccessType, item.PdoMapping, item.DefaultValue, item.LowLimit, item.HighLimit, item.ParameterValue);

        public static Entry Of(CanOpenSubObject item) =>
            new(item.DataType, item.AccessType, item.PdoMapping, item.DefaultValue, item.LowLimit, item.HighLimit, item.ParameterValue);
    }
}
