namespace EdsDcfNet.Validation;

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using Finding = EdsDcfNet.Validation.IniValidationIssue;
using Severity = EdsDcfNet.Validation.IniValidationSeverity;
using static EdsDcfNet.Validation.CanOpenValidationRules;

/// <summary>
/// Checks the object dictionary of an EDS/DCF file on the raw INI level: object types,
/// data types, value ranges, limits, <c>$NODEID</c> formulas, sub-index consistency,
/// object lists and PDO mappings.
/// </summary>
internal sealed class RawObjectChecker
{

    // Any hex length that still fits in a ushort, including over-width leading zeros
    // ([00020] is 0x20; [10000] is not an index). ParseObject probes only the
    // unpadded form ([20], not [0020] or [00020]); a leading zero is OBJ011.
    private static readonly Regex ObjectSectionPattern = new(
        "^(?<index>[0-9A-Fa-f]+)$", RegexOptions.CultureInvariant);

    // Index (ushort) and sub-index (byte), including over-width leading zeros.
    // ParseSubObject probes [20sub1], not [00020sub1] or [20sub001]; a leading
    // zero is OBJ011. A part that does not fit the integer width is not a sub-index.
    private static readonly Regex SubSectionPattern = new(
        "^(?<index>[0-9A-Fa-f]+)sub(?<sub>[0-9A-Fa-f]+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> AccessTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ro", "wo", "rw", "rwr", "rww", "const",
    };

    private static readonly byte[] ValidObjectTypes = { 0x0, 0x2, 0x5, 0x6, 0x7, 0x8, 0x9 };

    private static readonly string[] ObjectListSections = { "MandatoryObjects", "OptionalObjects", "ManufacturerObjects" };

    /// <summary>Complex data types predefined by CiA 301 (PDO/SDO parameter, identity).</summary>
    private static readonly HashSet<ushort> PredefinedComplexTypes = new() { 0x0020, 0x0021, 0x0022, 0x0023 };

    private readonly string _file;
    private readonly RawIniDocument _doc;
    private readonly bool _isDcf;
    private readonly List<Finding> _findings;
    private readonly byte[] _nodeIds;
    private readonly CancellationToken _cancellationToken;

    private readonly Dictionary<ushort, RawSection> _objects = new();
    private readonly Dictionary<ushort, SortedDictionary<byte, RawSection>> _subObjects = new();
    private readonly List<(ushort Index, byte SubIndex, RawSection Section)> _duplicateSubSections = new();

    public RawObjectChecker(
        string file,
        RawIniDocument doc,
        bool isDcf,
        List<Finding> findings,
        CancellationToken cancellationToken)
    {
        _file = file;
        _doc = doc;
        _isDcf = isDcf;
        _findings = findings;
        _cancellationToken = cancellationToken;
        _nodeIds = ResolveNodeIds();
    }

    public void Run()
    {
        CollectObjectSections();
        // Padded [0040Value] / [0040Name] / [0040Denotation] / [0040ObjectLinks] are not
        // stand-ins for the unpadded names the reader probes.
        ReportPaddedIndexSections();

        CheckObjectLists();

        foreach (var (index, section) in _objects.OrderBy(o => o.Key))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            CheckObject(index, section);
        }

        foreach (var (index, subIndex, section) in _duplicateSubSections)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            CheckObjectType(section);
            CheckParameterName(section);
            CheckEntryValues(section, index, subIndex);
        }

        foreach (var (index, subs) in _subObjects.OrderBy(o => o.Key))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!_objects.ContainsKey(index))
            {
                foreach (var sub in subs.Values)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    Add(Severity.Error, "OBJ008.parent-missing", sub, null, null,
                        "Sub-index section without a parent object section [" + UnpaddedIndex(index) + "].");
                }
            }
        }

        CheckPdoMappings();
        CheckCobIds();
    }

    // ---------------------------------------------------------------- setup

    private byte[] ResolveNodeIds()
    {
        // EDS: formulas must hold for every possible node-ID, so evaluate both ends of 1..127.
        byte[] allNodeIds = { 1, 127 };
        if (!_isDcf)
        {
            return allNodeIds;
        }

        var commissioning = _doc.GetDeviceCommissioning();
        var entry = commissioning?.Get("NodeID");
        if (commissioning is null || entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            _findings.Add(Finding.Create(Severity.Warning, "DCF001.node-id-missing", _file, commissioning?.Line, commissioning?.Name ?? "DeviceComissioning", "NodeID", null,
                "DCF has no configured NodeID; $NODEID formulas are checked for the whole range 1..127."));
            return allNodeIds;
        }

        try
        {
            var nodeId = ValueConverter.ParseInteger(entry.Value);
            if (nodeId is >= 1 and <= 127)
            {
                return new[] { (byte)nodeId };
            }
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
        {
            // Reported below.
        }

        _findings.Add(Finding.Create(Severity.Error, "DCF002.node-id-invalid", _file, entry.Line, commissioning.Name, entry.Key, entry.Value,
            "NodeID must be a number in the range 1..127."));
        return allNodeIds;
    }

    private void CollectObjectSections()
    {
        foreach (var section in _doc.Sections.Values)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var objectMatch = ObjectSectionPattern.Match(section.Name);
            if (objectMatch.Success &&
                TryParseObjectIndex(objectMatch.Groups["index"].Value, out var index))
            {
                var indexText = objectMatch.Groups["index"].Value;
                if (!IsUnpaddedHex(indexText, index))
                {
                    // CanOpenReaderBase.ParseObject probes only ToHexInvariant(index).
                    Add(Severity.Error, "OBJ011.padded-object", section, null, null, string.Format(CultureInfo.InvariantCulture,
                        "Object section [{0}] is zero-padded. EdsDcfNet reads only [{1}].",
                        section.Name,
                        UnpaddedIndex(index)));
                }

                if (_objects.TryGetValue(index, out var existingObject))
                {
                    // e.g. [40] and [0040]: different INI sections, same object index.
                    Add(Severity.Error, "INI002.duplicate-object", section, null, null, string.Format(CultureInfo.InvariantCulture,
                        "Object {0} is already described by [{1}] (line {2}); readers keep only one of them.",
                        Hex4(index), existingObject.Name, existingObject.Line));

                    // ParseObject loads the unpadded name. A padded section seen first must not
                    // hide [40] from the later value checks (including --no-library).
                    if (IsUnpaddedHex(indexText, index) && !IsUnpaddedHex(existingObject.Name, index))
                    {
                        _objects[index] = section;
                    }

                    continue;
                }

                _objects[index] = section;
                continue;
            }

            var subMatch = SubSectionPattern.Match(section.Name);
            if (subMatch.Success &&
                TryParseObjectIndex(subMatch.Groups["index"].Value, out var subObjectIndex) &&
                TryParseSubIndex(subMatch.Groups["sub"].Value, out var sub))
            {
                var indexText = subMatch.Groups["index"].Value;
                var subSuffix = subMatch.Groups["sub"].Value;
                if (!IsUnpaddedHex(indexText, subObjectIndex) || !IsUnpaddedHex(subSuffix, sub))
                {
                    // CanOpenReaderBase.ParseSubObject probes only "{index:X}sub{sub:X}".
                    Add(Severity.Error, "OBJ011.padded-sub-index", section, null, null, string.Format(CultureInfo.InvariantCulture,
                        "Sub-index section [{0}] is zero-padded. EdsDcfNet reads only [{1}sub{2}].",
                        section.Name,
                        UnpaddedIndex(subObjectIndex),
                        sub.ToString("X", CultureInfo.InvariantCulture)));
                }

                if (!_subObjects.TryGetValue(subObjectIndex, out var subs))
                {
                    subs = new SortedDictionary<byte, RawSection>();
                    _subObjects[subObjectIndex] = subs;
                }

                if (subs.TryGetValue(sub, out var existing))
                {
                    // e.g. [1018sub1] and [1018sub01]: different INI sections, same sub-index.
                    Add(Severity.Error, "INI002.duplicate-sub-index", section, null, null, string.Format(CultureInfo.InvariantCulture,
                        "Sub-index 0x{0:X2} of {1} is already described by [{2}] (line {3}); readers keep only one of them.",
                        sub, Hex4(subObjectIndex), existing.Name, existing.Line));

                    // ParseSubObject loads the unpadded name. A padded section seen first must
                    // not hide [20sub1] from later cross-checks (sub-index 0, DCF overrides, PDO
                    // mapping). The displaced section is still checked on its own in Run().
                    if (IsCanonicalSubSection(section.Name, subObjectIndex, sub) &&
                        !IsCanonicalSubSection(existing.Name, subObjectIndex, sub))
                    {
                        subs[sub] = section;
                        _duplicateSubSections.Add((subObjectIndex, sub, existing));
                    }
                    else
                    {
                        _duplicateSubSections.Add((subObjectIndex, sub, section));
                    }

                    continue;
                }

                subs[sub] = section;
            }
        }
    }

    // ---------------------------------------------------------------- object lists

    private void CheckObjectLists()
    {
        var listed = new Dictionary<ushort, string>();

        foreach (var listName in ObjectListSections)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var list = _doc.Get(listName);
            if (list is null)
            {
                continue;
            }

            var countEntry = list.Get("SupportedObjects");
            var count = 0;
            if (countEntry is null)
            {
                Add(Severity.Error, "LST001.count-missing", list, null, null, "SupportedObjects is missing.");
            }
            else if (!TryParseInt(countEntry.Value, out count))
            {
                Add(Severity.Error, "LST001.count-invalid", list, countEntry, "SupportedObjects is not a valid number.");
            }

            var entryCount = list.Entries.Keys.Count(k => !k.Equals("SupportedObjects", StringComparison.OrdinalIgnoreCase));
            if (countEntry is not null && entryCount != count)
            {
                Add(Severity.Error, "LST001.count-mismatch", list, countEntry, string.Format(CultureInfo.InvariantCulture,
                    "SupportedObjects={0} but the section contains {1} entries.", count, entryCount));
            }

            foreach (var entry in list.Entries.Values)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (entry.Key.Equals("SupportedObjects", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!TryParseInt(entry.Key, out var position) || position < 1 || position > count)
                {
                    Add(Severity.Error, "LST006.position-invalid", list, entry, string.Format(CultureInfo.InvariantCulture,
                        "List position '{0}' is outside 1..{1}.", entry.Key, count));
                }

                ushort index;
                try
                {
                    index = ValueConverter.ParseUInt16(entry.Value);
                }
                catch (EdsParseException)
                {
                    Add(Severity.Error, "LST006.index-invalid", list, entry, "Entry is not a valid object index.");
                    continue;
                }

                if (listed.TryGetValue(index, out var otherList))
                {
                    Add(Severity.Error, "LST004.duplicate-listing", list, entry,
                        "Object " + Hex4(index) + " is already listed in [" + otherList + "].");
                    continue;
                }

                listed[index] = listName;

                var expectedList = index is >= 0x2000 and <= 0x5FFF ? "ManufacturerObjects" : "OptionalObjects";
                if (listName != "MandatoryObjects" && listName != expectedList)
                {
                    Add(Severity.Warning, "LST007.wrong-list", list, entry,
                        "Object " + Hex4(index) + " belongs in [" + expectedList + "] (CiA 306-1 Table 4: 2000h-5FFFh manufacturer, others optional).");
                }

                if (!_objects.ContainsKey(index))
                {
                    Add(Severity.Error, "LST002.section-missing", list, entry,
                        "Listed object " + Hex4(index) + " has no [" + UnpaddedIndex(index) + "] section.");
                }
            }
        }

        foreach (var (index, section) in _objects)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!listed.ContainsKey(index))
            {
                Add(Severity.Error, "LST003.object-unlisted", section, null, null,
                    "Object is not listed in [MandatoryObjects], [OptionalObjects] or [ManufacturerObjects]; EdsDcfNet and other list-driven tools ignore it.");
            }
        }

        foreach (ushort mandatory in MandatoryObjectIndexes)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!_objects.ContainsKey(mandatory))
            {
                _findings.Add(Finding.Create(Severity.Error, "LST005.mandatory-object-missing", _file, null, Hex4(mandatory), null, null,
                    "Mandatory CiA 301 object " + Hex4(mandatory) + " is missing."));
            }
            else if (listed.TryGetValue(mandatory, out var listName) && listName != "MandatoryObjects")
            {
                Add(Severity.Warning, "LST005.mandatory-object-misplaced", _objects[mandatory], null, null,
                    "Mandatory object " + Hex4(mandatory) + " is listed in [" + listName + "] instead of [MandatoryObjects].");
            }
        }
    }

    // ---------------------------------------------------------------- objects

    private void CheckObject(ushort index, RawSection section)
    {
        var objectType = CheckObjectType(section);
        CheckParameterName(section);

        _subObjects.TryGetValue(index, out var subs);
        // SubNumber does not count the reserved sub-index FFh (CiA 306-1 Table 6).
        var subCount = subs?.Keys.Count(k => k != 0xFF) ?? 0;
        var compactSubObj = ParseOptionalByte(section, "CompactSubObj");
        var subNumber = ParseOptionalByte(section, "SubNumber");

        // An invalid ObjectType (already reported) must not hide its sub-index sections: check them as a composite.
        var isComposite = objectType is CanOpenObjectType.Array or CanOpenObjectType.Record or CanOpenObjectType.DefStruct ||
                          (objectType is null && subCount > 0);
        CheckedValues? compactTemplate = null;
        // CompactSubObj still generates sub-indices when ObjectType is omitted (it defaults to VAR).
        if (isComposite || compactSubObj is > 0)
        {
            if (compactSubObj is > 0 &&
                objectType is CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType)
            {
                Add(Severity.Error, "OBJ006.compact-on-scalar", section, section.Get("CompactSubObj"),
                    "Object with ObjectType VAR/DOMAIN/DEFTYPE must not have a non-zero CompactSubObj (ObjectType defaults to VAR when omitted). Compact arrays use ARRAY (0x8).");
            }

            if (compactSubObj is > 0)
            {
                // A nonzero SubNumber is valid when it covers explicit sub-indices above
                // the compact range. IniWriterBase.ResolveSubNumberForWrite emits that
                // form (CompactSubObj=2, SubNumber=255, [2100subFF]). Without such
                // entries SubNumber must stay 0, empty or absent. 0/absent is still
                // accepted: the reader scans every sub-index regardless of SubNumber.
                if (subNumber is > 0)
                {
                    var compactMax = Math.Min(compactSubObj.Value, (byte)254);
                    byte? highestBeyond = null;
                    if (subs is not null)
                    {
                        foreach (var subIndex in subs.Keys)
                        {
                            if (subIndex <= compactMax)
                            {
                                continue;
                            }

                            if (highestBeyond is null || subIndex > highestBeyond.Value)
                            {
                                highestBeyond = subIndex;
                            }
                        }
                    }

                    if (highestBeyond is null)
                    {
                        Add(Severity.Error, "OBJ006.compact-with-sub-number", section, section.Get("SubNumber"),
                            "SubNumber is not supported together with a non-zero CompactSubObj; it shall be 0, empty or absent.");
                    }
                    else if (subNumber.Value < highestBeyond.Value)
                    {
                        Add(Severity.Error, "OBJ006.sub-number-too-small", section, section.Get("SubNumber"), string.Format(CultureInfo.InvariantCulture,
                            "SubNumber={0} does not cover expanded sub-index {1} above CompactSubObj range 1..{2}.",
                            subNumber.Value, highestBeyond.Value, compactMax));
                    }
                }

                // Compact array: sub-indices are generated from the parent template.
                // DCF stores commissioned sub-object values in [XXXXValue] (checked below).
                compactTemplate = CheckEntryValues(section, index, null);
            }
            else if (subNumber is null)
            {
                Add(Severity.Error, "OBJ006.count-missing", section, null, null,
                    "ARRAY/RECORD object has neither SubNumber nor CompactSubObj.");
            }
            else if (subNumber.Value != subCount &&
                     !(subNumber.Value == 0 && subCount == 1 && subs!.ContainsKey(0)))
            {
                // SubNumber=0 with only [XXXXsub0] is accepted like in CanOpenModelValidator.
                Add(Severity.Error, "OBJ006.count-mismatch", section, section.Get("SubNumber"), string.Format(CultureInfo.InvariantCulture,
                    "SubNumber={0} but {1} sub-index section(s) exist.", subNumber.Value, subCount));
            }

            // [XXXXValue] overrides are applied to explicit sub-objects with their own data type
            // and limits (DcfReader); on compact lists the remaining ones use the parent template.
            var explicitValues = new Dictionary<byte, CheckedValues>();
            if (subs is not null)
            {
                CheckSubIndexZero(index, subs, compactSubObj);
                foreach (var (subIndex, subSection) in subs)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    CheckObjectType(subSection);
                    CheckParameterName(subSection);

                    // DEFSTRUCT sub-indices describe member types, not values.
                    if (objectType != CanOpenObjectType.DefStruct)
                    {
                        var checkedSub = CheckEntryValues(subSection, index, subIndex);
                        if (checkedSub is not null)
                        {
                            explicitValues[subIndex] = checkedSub.Value;
                        }
                    }
                }
            }

            if (compactSubObj is > 0)
            {
                if (compactTemplate is not null)
                {
                    CheckCompactValueEntries(section, index, compactSubObj.Value, compactTemplate.Value, explicitValues);
                }
            }
            else
            {
                CheckExpandedValueOverrides(index, explicitValues);
            }
        }
        else if (objectType is CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType)
        {
            if (subCount > 0 || subNumber is > 0)
            {
                Add(Severity.Error, "OBJ006.sub-indices-on-scalar", section, section.Get("SubNumber"),
                    "Object with ObjectType VAR/DOMAIN/DEFTYPE must not have sub-indices.");
            }

            if (objectType == CanOpenObjectType.Var)
            {
                CheckEntryValues(section, index, null);
            }
            else if (objectType == CanOpenObjectType.Domain)
            {
                // DOMAIN has no checkable value, but it still needs a valid AccessType.
                CheckAccessType(section);
            }
        }
        else if (objectType is null && subCount == 0)
        {
            // Invalid ObjectType (already reported): still check the values as if it were a VAR.
            CheckEntryValues(section, index, null);
        }
    }

    private byte? CheckObjectType(RawSection section)
    {
        var entry = section.Get("ObjectType");
        if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            // CiA 306: ObjectType defaults to VAR.
            return CanOpenObjectType.Var;
        }

        byte objectType;
        try
        {
            objectType = ValueConverter.ParseByte(entry.Value);
        }
        catch (EdsParseException)
        {
            Add(Severity.Error, "OBJ001.invalid-number", section, entry, "ObjectType is not a valid number.");
            return null;
        }

        if (Array.IndexOf(ValidObjectTypes, objectType) < 0)
        {
            Add(Severity.Error, "OBJ001.unknown-type", section, entry, string.Format(CultureInfo.InvariantCulture,
                "ObjectType 0x{0:X} is not a valid CiA 306 object code (0x0, 0x2, 0x5-0x9).", objectType));
            return null;
        }

        return objectType;
    }

    private void CheckParameterName(RawSection section)
    {
        var entry = section.Get("ParameterName");
        if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            Add(Severity.Error, "OBJ010.name-missing", section, entry, "Mandatory entry ParameterName is missing or empty (CiA 306-1 Table 7).");
        }
        else if (entry.Value.Length > MaxParameterNameLength)
        {
            Add(Severity.Error, "OBJ010.name-too-long", section, entry, string.Format(CultureInfo.InvariantCulture,
                "ParameterName has {0} characters; CiA 306 allows at most {1}.", entry.Value.Length, MaxParameterNameLength));
        }
    }

    private void CheckSubIndexZero(ushort index, SortedDictionary<byte, RawSection> subs, byte? compactSubObj)
    {
        if (!subs.TryGetValue(0, out var sub0))
        {
            if (compactSubObj is > 0)
            {
                // The reader synthesizes sub-index 0 from CompactSubObj, and the writer omits
                // [XXXXsub0] when that entry still matches the synthesized template.
                return;
            }

            _findings.Add(Finding.Create(Severity.Error, "OBJ007.sub-zero-missing", _file, _objects[index].Line, _objects[index].Name, null, null,
                "ARRAY/RECORD object has no sub-index 0 section ([" + UnpaddedIndex(index) + "sub0])."));
            return;
        }

        var value = sub0.Get(_isDcf && sub0.GetValue("ParameterValue") is not null ? "ParameterValue" : "DefaultValue");
        if (value is null || compactSubObj is > 0 || value.Value.Contains('$'))
        {
            return;
        }

        // For writable sub-index 0 (PDO mappings, error history, ...) the value is the number of
        // entries currently in use, not the highest supported sub-index.
        var access = sub0.GetValue("AccessType")?.ToLowerInvariant();
        if (access is "rw" or "wo" or "rww" or "rwr" || index == 0x1003 || IsPdoMapping(index))
        {
            return;
        }

        if (!TryParseInt(value.Value, out var highest))
        {
            return; // reported by the value checks
        }

        // Sub-index 0 gives the highest sub-index not counting FFh (CiA 301).
        var maxSub = subs.Keys.Where(k => k != 0xFF).DefaultIfEmpty((byte)0).Max();
        if (highest < maxSub)
        {
            Add(Severity.Error, "OBJ007.highest-too-low", sub0, value, string.Format(CultureInfo.InvariantCulture,
                "Sub-index 0 announces highest sub-index {0}, but sub-index {1} is defined.", highest, maxSub));
        }
        else if (highest > maxSub)
        {
            Add(Severity.Warning, "OBJ007.highest-too-high", sub0, value, string.Format(CultureInfo.InvariantCulture,
                "Sub-index 0 announces highest sub-index {0}, but the highest defined sub-index is {1}.", highest, maxSub));
        }
    }

    // ---------------------------------------------------------------- values

    private readonly record struct CheckedValues(ushort DataType, Dictionary<string, ValueEvaluation> Evaluations);

    private CheckedValues? CheckEntryValues(RawSection section, ushort index, byte? subIndex)
    {
        CheckAccessType(section);
        CheckPdoMappingFlag(section);

        var dataTypeEntry = section.Get("DataType");
        if (dataTypeEntry is null || string.IsNullOrWhiteSpace(dataTypeEntry.Value))
        {
            Add(Severity.Error, "OBJ004.data-type-missing", section, dataTypeEntry, "DataType is missing.");
            return null;
        }

        ushort dataType;
        try
        {
            dataType = ValueConverter.ParseUInt16(dataTypeEntry.Value);
        }
        catch (EdsParseException)
        {
            Add(Severity.Error, "OBJ002.invalid-number", section, dataTypeEntry, "DataType is not a valid number.");
            return null;
        }

        if (!CanOpenDataType.IsStandardType(dataType))
        {
            if (dataType < 0x0020)
            {
                Add(Severity.Error, "OBJ003.undefined-basic-type", section, dataTypeEntry, string.Format(CultureInfo.InvariantCulture,
                    "DataType 0x{0:X4} is not a defined CANopen basic data type.", dataType));
            }
            else if (!PredefinedComplexTypes.Contains(dataType) && !_objects.ContainsKey(dataType))
            {
                Add(Severity.Warning, "OBJ003.undefined-complex-type", section, dataTypeEntry, string.Format(CultureInfo.InvariantCulture,
                    "DataType 0x{0:X4} is neither a standard type nor defined by a [{0:X4}] DEFTYPE/DEFSTRUCT section; values are not checked.", dataType));
            }

            return null;
        }

        CheckWellKnownDataType(section, index, subIndex, dataType, dataTypeEntry);

        var evaluations = new Dictionary<string, ValueEvaluation>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in new[] { "DefaultValue", "LowLimit", "HighLimit", "ParameterValue" })
        {
            var entry = section.Get(key);
            if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
            {
                continue;
            }

            var evaluation = EvaluateValue(section, entry, dataType);
            if (evaluation is not null)
            {
                evaluations[key] = evaluation;
            }
        }

        var hasLimits = section.GetValue("LowLimit") is not null || section.GetValue("HighLimit") is not null;
        if (hasLimits && !ValueSupport.IsNumeric(dataType))
        {
            Add(Severity.Warning, "VAL006.non-numeric-limits", section, section.Get("LowLimit") ?? section.Get("HighLimit"),
                "LowLimit/HighLimit are only meaningful for numeric data types, not " + ValueSupport.TypeName(dataType) + ".");
            return new CheckedValues(dataType, evaluations);
        }

        evaluations.TryGetValue("LowLimit", out var low);
        evaluations.TryGetValue("HighLimit", out var high);

        foreach (var nodeId in _nodeIds)
        {
            NumericValue lowValue = default, highValue = default;
            var hasLow = low is not null && low.TryGet(nodeId, out lowValue);
            var hasHigh = high is not null && high.TryGet(nodeId, out highValue);

            if (hasLow && hasHigh && lowValue.CompareTo(highValue) > 0)
            {
                Add(Severity.Error, "VAL002.limits-reversed", section, section.Get("LowLimit"),
                    "LowLimit " + lowValue + " is greater than HighLimit " + highValue + NodeSuffix(low!, high!, nodeId) + ".");
            }

            foreach (var key in new[] { "DefaultValue", "ParameterValue" })
            {
                if (!evaluations.TryGetValue(key, out var evaluation) || !evaluation.TryGet(nodeId, out var value))
                {
                    continue;
                }

                var isDefault = key == "DefaultValue";
                if (hasLow && value.CompareTo(lowValue) < 0)
                {
                    Add(Severity.Error, isDefault ? "VAL003.below-minimum" : "VAL004.below-minimum", section, section.Get(key),
                        key + " " + value + " is below LowLimit " + lowValue + NodeSuffix(evaluation, low!, nodeId) + ".");
                }

                if (hasHigh && value.CompareTo(highValue) > 0)
                {
                    Add(Severity.Error, isDefault ? "VAL003.above-maximum" : "VAL004.above-maximum", section, section.Get(key),
                        key + " " + value + " is above HighLimit " + highValue + NodeSuffix(evaluation, high!, nodeId) + ".");
                }
            }

            if (!evaluations.Values.Any(e => e.IsFormula))
            {
                break; // no node-ID dependency: one pass is enough
            }
        }

        return new CheckedValues(dataType, evaluations);
    }

    /// <summary>
    /// Validates DCF <c>[xxxxValue]</c> entries (CiA 306 §5.2.3.2). Each decimal key in
    /// <c>1..min(CompactSubObj, 254)</c> is applied as that sub-object's <c>ParameterValue</c>
    /// and must fit the parent template's data type and limits. An explicit
    /// <c>[XXXXsubN]</c> the reader loads above that range still receives the override
    /// (<c>DcfReader.ApplyCompactListSection</c>) and is checked against its own type and limits.
    /// A zero-padded alias is not that section. A nonempty key in <c>1..254</c> above the
    /// compact range with no reader-visible sub-object is discarded; that loss is reported
    /// as <c>VAL008</c> because default library validation does not.
    /// </summary>
    private void CheckCompactValueEntries(
        RawSection template,
        ushort index,
        byte compactSubObj,
        CheckedValues templateValues,
        Dictionary<byte, CheckedValues> explicitSubs)
    {
        var dataType = templateValues.DataType;
        var templateEvaluations = templateValues.Evaluations;
        if (!_isDcf)
        {
            return;
        }

        var valueSection = GetValueSection(index);
        if (valueSection is null)
        {
            return;
        }

        var compactMax = Math.Min(compactSubObj, (byte)254);
        var hasLimits = template.GetValue("LowLimit") is not null || template.GetValue("HighLimit") is not null;
        templateEvaluations.TryGetValue("LowLimit", out var low);
        templateEvaluations.TryGetValue("HighLimit", out var high);
        if (!hasLimits || !ValueSupport.IsNumeric(dataType))
        {
            // Non-numeric limits are already reported as VAL006 on the template.
            low = null;
            high = null;
        }

        foreach (var entry in valueSection.Entries.Values.OrderBy(e => e.Line))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var subIndex) ||
                string.IsNullOrWhiteSpace(entry.Value))
            {
                continue;
            }

            if (explicitSubs.TryGetValue(subIndex, out var explicitSub) &&
                HasReaderVisibleSubObject(index, subIndex))
            {
                // An explicit [XXXXsubN] the reader loads keeps its own data type and limits,
                // including sub-indices above CompactSubObj (DcfReader still applies the value).
                // A zero-padded alias is already in explicitSubs, but ParseSubObject does not
                // load it; above the compact range that commissioned value is discarded.
                ValueEvaluation? subLow = null;
                ValueEvaluation? subHigh = null;
                if (ValueSupport.IsNumeric(explicitSub.DataType))
                {
                    explicitSub.Evaluations.TryGetValue("LowLimit", out subLow);
                    explicitSub.Evaluations.TryGetValue("HighLimit", out subHigh);
                }

                CheckAppliedListValue(valueSection, entry, explicitSub.DataType, subLow, subHigh);
                continue;
            }

            if (subIndex > compactMax)
            {
                // No synthesized sub-object. ApplyCompactListSection drops the entry when
                // ParseSubObject did not load [XXXXsubN] either (a padded alias is not that
                // section). Default library validation does not report the discarded value.
                if (!HasReaderVisibleSubObject(index, subIndex))
                {
                    ReportDiscardedParameterValue(valueSection, entry, index, subIndex, compactMax);
                }

                continue;
            }

            CheckAppliedListValue(valueSection, entry, dataType, low, high);
        }
    }

    /// <summary>
    /// Validates DCF <c>[xxxxValue]</c> overrides on an expanded object (<c>CompactSubObj</c>
    /// absent or zero). <c>DcfReader.ApplyCompactListSection</c> applies an entry only when
    /// <c>obj.SubObjects</c> contains that index, which requires a reader-visible
    /// <c>[XXXXsubN]</c>. A decimal key with no such section is discarded. <c>[xxxxValue]</c>
    /// is a known section, so the loss is not visible as an additional section and default
    /// library validation does not report it; the checker reports <c>VAL008</c>.
    /// </summary>
    private void CheckExpandedValueOverrides(ushort index, Dictionary<byte, CheckedValues> subs)
    {
        if (!_isDcf)
        {
            return;
        }

        var valueSection = GetValueSection(index);
        if (valueSection is null)
        {
            return;
        }

        foreach (var entry in valueSection.Entries.Values.OrderBy(e => e.Line))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var subIndex) ||
                string.IsNullOrWhiteSpace(entry.Value))
            {
                continue;
            }

            if (!HasReaderVisibleSubObject(index, subIndex))
            {
                // Same discarded-value loss as a key above a nonzero compact range.
                // A zero-padded [XXXXsubN] alias is not the section ParseSubObject loads.
                ReportDiscardedParameterValue(valueSection, entry, index, subIndex, compactMax: null);
                continue;
            }

            if (!subs.TryGetValue(subIndex, out var checkedSub))
            {
                // The section is loaded (for example DataType is missing and already
                // reported). The commissioned value is still applied.
                continue;
            }

            ValueEvaluation? low = null;
            ValueEvaluation? high = null;
            if (ValueSupport.IsNumeric(checkedSub.DataType))
            {
                checkedSub.Evaluations.TryGetValue("LowLimit", out low);
                checkedSub.Evaluations.TryGetValue("HighLimit", out high);
            }

            CheckAppliedListValue(valueSection, entry, checkedSub.DataType, low, high);
        }
    }

    /// <summary>
    /// Reports a DCF <c>[xxxxValue]</c> entry the reader drops because no sub-object
    /// exists for that index. <paramref name="compactMax"/> is the inclusive compact
    /// range when <c>CompactSubObj</c> is nonzero; otherwise the object is expanded.
    /// </summary>
    private void ReportDiscardedParameterValue(
        RawSection valueSection,
        RawEntry entry,
        ushort index,
        byte subIndex,
        byte? compactMax)
    {
        var subName = subIndex.ToString("X", CultureInfo.InvariantCulture);
        var message = compactMax is not null
            ? string.Format(CultureInfo.InvariantCulture,
                "ParameterValue for sub-index {0} is above CompactSubObj range 1..{1} and has no [{2}sub{3}] section, so EdsDcfNet discards it.",
                subIndex,
                compactMax.Value,
                UnpaddedIndex(index),
                subName)
            : string.Format(CultureInfo.InvariantCulture,
                "ParameterValue for sub-index {0} has no [{1}sub{2}] section, so EdsDcfNet discards it.",
                subIndex,
                UnpaddedIndex(index),
                subName);
        Add(Severity.Error, compactMax.HasValue ? "VAL008.above-compact-range" : "VAL008.sub-index-missing", valueSection, entry, message);
    }

    private void CheckAppliedListValue(
        RawSection valueSection,
        RawEntry entry,
        ushort dataType,
        ValueEvaluation? low,
        ValueEvaluation? high)
    {
        var evaluation = EvaluateValue(valueSection, entry, dataType);
        if (evaluation is null)
        {
            return;
        }

        foreach (var nodeId in _nodeIds)
        {
            NumericValue lowValue = default, highValue = default;
            var hasLow = low is not null && low.TryGet(nodeId, out lowValue);
            var hasHigh = high is not null && high.TryGet(nodeId, out highValue);
            if (evaluation.TryGet(nodeId, out var value))
            {
                if (hasLow && value.CompareTo(lowValue) < 0)
                {
                    Add(Severity.Error, "VAL004.below-minimum", valueSection, entry,
                        "ParameterValue " + value + " is below LowLimit " + lowValue + NodeSuffix(evaluation, low!, nodeId) + ".");
                }

                if (hasHigh && value.CompareTo(highValue) > 0)
                {
                    Add(Severity.Error, "VAL004.above-maximum", valueSection, entry,
                        "ParameterValue " + value + " is above HighLimit " + highValue + NodeSuffix(evaluation, high!, nodeId) + ".");
                }
            }

            if (!evaluation.IsFormula && low?.IsFormula != true && high?.IsFormula != true)
            {
                break;
            }
        }
    }

    private ValueEvaluation? EvaluateValue(RawSection section, RawEntry entry, ushort dataType)
    {
        var value = entry.Value.Trim();

        if (value.Contains("$NODEID", StringComparison.OrdinalIgnoreCase))
        {
            return EvaluateFormula(section, entry, value, dataType);
        }

        try
        {
            // Convert.ToUInt64 throws OverflowException for an all-octal literal that does not fit
            // in 64 bits. Keep it inside this handler so the checker reports VAL001 and continues.
            if (ValueSupport.IsInteger(dataType) && ValueSupport.IsOctalLiteral(value) && value.All(c => c is >= '0' and <= '7'))
            {
                var octal = Convert.ToUInt64(value, 8);
                Add(Severity.Warning, "VAL005.octal-literal", section, entry, string.Format(CultureInfo.InvariantCulture,
                    "Leading zero makes this an octal literal (= {0} decimal). Use '{1}' or '0x{0:X}' if decimal was intended.",
                    octal, value.TrimStart('0').Length == 0 ? "0" : value.TrimStart('0')));
            }

            if (ValueSupport.IsReal(dataType) && value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                Add(Severity.Warning, "VAL007.hex-real", section, entry,
                    "Hexadecimal literal for " + ValueSupport.TypeName(dataType) + "; REAL values should be written as decimal floating point numbers.");
                return null;
            }

            var parsed = ValueSupport.ParseLiteral(value, dataType);
            if (parsed is null)
            {
                return null;
            }

            var evaluation = new ValueEvaluation();
            evaluation.Values[0] = parsed.Value;
            return evaluation;
        }
        catch (NotSupportedException)
        {
            return null; // DOMAIN, TIME_OF_DAY, ... have no typed representation
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or EdsParseException or ArgumentException)
        {
            ReportInvalidValue(section, entry, dataType, value, ex);
            return null;
        }
    }

    private ValueEvaluation? EvaluateFormula(RawSection section, RawEntry entry, string value, ushort dataType)
    {
        if (!ValueSupport.IsInteger(dataType))
        {
            Add(Severity.Error, "FRM003.non-integer", section, entry,
                "$NODEID formulas are only allowed for integer data types, not " + ValueSupport.TypeName(dataType) + ".");
            return null;
        }

        var factor = BigInteger.One;
        var prefixForm = false;
        List<(int Sign, string Operand)> terms;
        if (NodeIdFormula.TrySplitFactor(value, out var factorText, out var offsets))
        {
            terms = offsets.ConvertAll(static o => (1, o));
            if (ParseOperand(factorText) is not { } multiplier)
            {
                return null;
            }

            factor = multiplier;
            Add(Severity.Warning, "FRM006.factor", section, entry,
                "A factor is not part of the CiA 306 formula syntax ($NODEID {\"+\" number}); other tools may reject it.");
        }
        else if (!ValueSupport.TrySplitFormula(value, out terms, out prefixForm))
        {
            Add(Severity.Error, "FRM001.syntax", section, entry,
                "Invalid $NODEID formula. CiA 306 allows only '$NODEID' followed by '+<number>' offsets.");
            return null;
        }

        if (prefixForm)
        {
            Add(Severity.Error, "FRM002.node-id-position", section, entry,
                "$NODEID must appear at the beginning (CiA 306-1 clause 6.3); otherwise the entry is not a formula and not a valid number. Write '$NODEID+" + terms[0].Operand + "'.");
            return null;
        }

        if (terms.Count > 1 && terms.Any(t => t.Sign < 0))
        {
            Add(Severity.Error, "FRM001.mixed-subtraction", section, entry,
                "Mixed or repeated '-' offsets are not supported; use '$NODEID' with '+<number>' offsets (CiA 306) or a single '$NODEID-<number>'.");
            return null;
        }

        var offset = BigInteger.Zero;
        foreach (var (termSign, operandText) in terms)
        {
            if (ParseOperand(operandText) is not { } operand)
            {
                return null;
            }

            offset += termSign * operand;
        }

        if (terms.Any(t => t.Sign < 0))
        {
            Add(Severity.Warning, "FRM005.subtraction", section, entry,
                "Subtraction is not part of the CiA 306 formula syntax ($NODEID {\"+\" number}); other tools may reject it.");
        }

        var evaluation = new ValueEvaluation { IsFormula = true };
        foreach (var nodeId in _nodeIds)
        {
            var result = (factor * nodeId) + offset;
            try
            {
                var parsed = ValueSupport.ParseLiteral(result.ToString(CultureInfo.InvariantCulture), dataType);
                if (parsed is not null)
                {
                    evaluation.Values[nodeId] = parsed.Value;
                }
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or EdsParseException or ArgumentException)
            {
                Add(Severity.Error, "FRM004.result-overflow", section, entry, string.Format(CultureInfo.InvariantCulture,
                    "Formula evaluates to {0} for node-ID {1}, which does not fit {2}.",
                    result, nodeId, ValueSupport.RangeDescription(dataType)));
                return null;
            }
        }

        return evaluation;

        BigInteger? ParseOperand(string text)
        {
            try
            {
                return new BigInteger(ValueSupport.ParseOperand(text));
            }
            catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
            {
                Add(Severity.Error, "FRM001.invalid-operand", section, entry, "Formula operand '" + text + "' is not a valid number.");
                return null;
            }
        }
    }

    private void ReportInvalidValue(RawSection section, RawEntry entry, ushort dataType, string value, Exception ex)
    {
        string cause;
        string reason;
        if (ValueSupport.IsInteger(dataType) || dataType == CanOpenDataType.Boolean)
        {
            cause = ex is OverflowException ? "VAL001.out-of-range" : "VAL001.invalid-literal";
            reason = ex is OverflowException
                ? "Value does not fit " + ValueSupport.RangeDescription(dataType) + "."
                : "Value is not a valid " + ValueSupport.RangeDescription(dataType) + " literal.";

            if (ValueSupport.IsOctalLiteral(value) && value.Any(c => c is '8' or '9'))
            {
                cause = "VAL001.invalid-octal-digit";
                reason += " A leading zero marks an octal literal, so digits 8/9 are invalid.";
            }
        }
        else
        {
            cause = "VAL001.invalid-typed-value";
            reason = "Value is not valid for " + ValueSupport.TypeName(dataType) + ": " + ex.Message;
        }

        Add(Severity.Error, cause, section, entry, reason);
    }

    private void CheckAccessType(RawSection section)
    {
        var entry = section.Get("AccessType");
        if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            Add(Severity.Error, "OBJ005.access-missing", section, entry, "AccessType is missing.");
            return;
        }

        if (!AccessTypes.Contains(entry.Value.Trim()))
        {
            Add(Severity.Error, "OBJ005.access-invalid", section, entry,
                "AccessType must be one of ro, wo, rw, rwr, rww, const.");
        }
    }

    private void CheckPdoMappingFlag(RawSection section)
    {
        var entry = section.Get("PDOMapping");
        if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            return;
        }

        if (ParseFlag(entry.Value) is null)
        {
            Add(Severity.Warning, "OBJ009.pdo-mapping-invalid", section, entry, "PDOMapping should be 0 or 1.");
        }
    }

    // ---------------------------------------------------------------- well-known objects

    private void CheckWellKnownDataType(RawSection section, ushort index, byte? subIndex, ushort dataType, RawEntry entry)
    {
        var expected = ExpectedDataType(index, subIndex);
        if (expected.HasValue && expected.Value != dataType)
        {
            Add(Severity.Error, "STD001.data-type-mismatch", section, entry, string.Format(CultureInfo.InvariantCulture,
                "CiA 301 defines this entry as {0}, but DataType is {1}.",
                ValueSupport.TypeName(expected.Value), ValueSupport.TypeName(dataType)));
        }
    }

    private static ushort? ExpectedDataType(ushort index, byte? subIndex)
    {
        const ushort u8 = CanOpenDataType.Unsigned8, u16 = CanOpenDataType.Unsigned16, u32 = CanOpenDataType.Unsigned32;

        if (subIndex is null)
        {
            return index switch
            {
                0x1000 or 0x1002 or 0x1005 or 0x1006 or 0x1007 or 0x1012 or 0x1014 => u32,
                0x1001 or 0x100D or 0x1019 => u8,
                0x100C or 0x1015 or 0x1017 => u16,
                _ => null,
            };
        }

        var sub = subIndex.Value;
        if (sub == 0 && index is 0x1003 or 0x1016 or 0x1018 or (>= 0x1200 and <= 0x12FF) or (>= 0x1400 and <= 0x1BFF))
        {
            return u8;
        }

        return index switch
        {
            0x1003 or 0x1016 => u32,
            0x1018 when sub <= 4 => u32,
            >= 0x1200 and <= 0x12FF when sub is 1 or 2 => u32,
            >= 0x1200 and <= 0x12FF when sub == 3 => u8,
            >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF when sub == 1 => u32,
            >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF when sub is 2 or 4 or 6 => u8,
            >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF when sub is 3 or 5 => u16,
            >= 0x1600 and <= 0x17FF or >= 0x1A00 and <= 0x1BFF => u32,
            _ => null,
        };
    }

    // ---------------------------------------------------------------- PDO mapping

    private void CheckPdoMappings()
    {
        var indexes = new SortedSet<ushort>();
        foreach (var index in _subObjects.Keys)
        {
            if (IsPdoMapping(index))
            {
                indexes.Add(index);
            }
        }

        foreach (var (index, section) in _objects)
        {
            if (IsPdoMapping(index) && ParseOptionalByte(section, "CompactSubObj") is > 0)
            {
                indexes.Add(index);
            }
        }

        foreach (var index in indexes)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            CheckPdoMapping(index);
        }
    }

    private void CheckPdoMapping(ushort index)
    {
        _subObjects.TryGetValue(index, out var subs);
        _objects.TryGetValue(index, out var parent);
        var compact = parent is null ? null : ParseOptionalByte(parent, "CompactSubObj", report: false);
        var compactMax = compact is > 0 ? Math.Min((int)compact.Value, 254) : 0;
        var valueSection = _isDcf ? GetValueSection(index) : null;

        // A DCF with a valid NodeID has one effective value for every $NODEID formula.
        byte? nodeId = _nodeIds.Length == 1 ? _nodeIds[0] : null;

        var numberOfEntries = int.MaxValue;
        var countValue = subs is not null && subs.TryGetValue(0, out var sub0) ? MappingValue(sub0) : null;
        var hasReadableCount = TryParseInt(countValue ?? string.Empty, out var count, nodeId);
        if (hasReadableCount)
        {
            numberOfEntries = count;
        }
        else if (compact is > 0)
        {
            // No explicit sub-index 0: the reader synthesizes it with DefaultValue = CompactSubObj.
            numberOfEntries = compact.Value;
        }

        var countIsUnreadable = countValue is not null && !hasReadableCount;

        var slots = new SortedSet<byte>();
        if (subs is not null)
        {
            foreach (var subIndex in subs.Keys)
            {
                slots.Add(subIndex);
            }
        }

        if (compactMax > 0)
        {
            var last = numberOfEntries == int.MaxValue ? compactMax : Math.Min(compactMax, numberOfEntries);
            for (var subIndex = 1; subIndex <= last; subIndex++)
            {
                slots.Add((byte)subIndex);
            }
        }

        var isTx = index >= 0x1A00;
        var totalBits = 0;
        var firstSlots = new Dictionary<(ushort Index, byte SubIndex), byte>();
        var compactRepeatReported = false;
        foreach (var subIndex in slots)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (subIndex == 0 || subIndex > numberOfEntries)
            {
                continue;
            }

            if (!TryResolveEffectiveEntry(subIndex, subs, parent, compactMax, valueSection, out var section, out var entry, out var raw))
            {
                continue;
            }

            uint mapping;
            try
            {
                mapping = ValueConverter.ParseInteger(raw, nodeId);
            }
            catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
            {
                continue; // reported by value checks, or a formula without a known node-ID
            }

            if (mapping == 0)
            {
                continue;
            }

            var mappedIndex = (ushort)(mapping >> 16);
            var mappedSub = (byte)((mapping >> 8) & 0xFF);
            var length = (int)(mapping & 0xFF);
            totalBits += length;

            CheckMappedObject(section, entry, mappedIndex, mappedSub, length, isTx);

            // Dummy entries only fill gaps and may repeat. Without a readable number of entries
            // it is not known which slots are active.
            if (mappedIndex < 0x0020 || countIsUnreadable)
            {
                continue;
            }

            var target = (mappedIndex, mappedSub);
            if (!firstSlots.TryGetValue(target, out var firstSlot))
            {
                firstSlots.Add(target, subIndex);
                continue;
            }

            // Every slot of a compact template shares one line, so it is reported once.
            var isTemplate = ReferenceEquals(section, parent);
            if (isTemplate && compactRepeatReported)
            {
                continue;
            }

            compactRepeatReported |= isTemplate;
            Add(Severity.Warning, "PDO005.object-repeated", section, entry, string.Format(CultureInfo.InvariantCulture,
                "Mapped object 0x{0:X4}sub{1:X} is already mapped by sub-index 0x{2:X2} of the same PDO.", mappedIndex, mappedSub, firstSlot));
        }

        if (totalBits > 64)
        {
            RawSection? anchor = null;
            if (subs is not null && subs.TryGetValue(0, out var anchorSub))
            {
                anchor = anchorSub;
            }
            else if (valueSection is not null)
            {
                anchor = valueSection;
            }
            else if (parent is not null)
            {
                anchor = parent;
            }
            else if (subs is not null)
            {
                anchor = subs.Values.First();
            }

            if (anchor is not null)
            {
                Add(Severity.Error, "PDO004.length-exceeded", anchor, null, null, string.Format(CultureInfo.InvariantCulture,
                    "PDO mapping [{0}] maps {1} bits; a CAN frame carries at most 64.", Hex4(index), totalBits));
            }
        }
    }

    /// <summary>
    /// Resolves the value of one sub-index as the reader does. DCF <c>[xxxxValue]</c> overwrites <c>ParameterValue</c>;
    /// otherwise an explicit <c>[XXXXsubY]</c> is used, then the compact parent template.
    /// </summary>
    private bool TryResolveEffectiveEntry(
        byte subIndex,
        SortedDictionary<byte, RawSection>? subs,
        RawSection? parent,
        int compactMax,
        RawSection? valueSection,
        out RawSection section,
        out RawEntry entry,
        out string raw)
    {
        section = null!;
        entry = null!;
        raw = string.Empty;

        if (valueSection is not null)
        {
            var applies = (subs is not null && subs.ContainsKey(subIndex)) || (subIndex >= 1 && subIndex <= compactMax);
            if (applies)
            {
                // "2" and "02" address the same slot: like the reader, the last non-empty one wins.
                foreach (var candidate in valueSection.Entries.Values)
                {
                    if (!SectionEntryKeys.TryParseCompactListSubIndex(candidate.Key, out var keySub) || keySub != subIndex ||
                        string.IsNullOrWhiteSpace(candidate.Value))
                    {
                        continue;
                    }

                    section = valueSection;
                    entry = candidate;
                    raw = candidate.Value.Trim();
                }

                if (section is not null)
                {
                    return true;
                }
            }
        }

        if (subs is not null && subs.TryGetValue(subIndex, out var explicitSub))
        {
            var key = _isDcf && explicitSub.GetValue("ParameterValue") is not null ? "ParameterValue" : "DefaultValue";
            var explicitEntry = explicitSub.Get(key);
            var value = explicitSub.GetValue(key);
            if (explicitEntry is null || value is null)
            {
                return false;
            }

            section = explicitSub;
            entry = explicitEntry;
            raw = value;
            return true;
        }

        if (parent is not null && subIndex >= 1 && subIndex <= compactMax)
        {
            var templateEntry = parent.Get("DefaultValue");
            var value = parent.GetValue("DefaultValue");
            if (templateEntry is null || value is null)
            {
                return false;
            }

            section = parent;
            entry = templateEntry;
            raw = value;
            return true;
        }

        return false;
    }

    private string? MappingValue(RawSection section) =>
        (_isDcf ? section.GetValue("ParameterValue") : null) ?? section.GetValue("DefaultValue");

    private void CheckMappedObject(RawSection section, RawEntry entry, ushort index, byte sub, int length, bool isTx)
    {
        var target = string.Format(CultureInfo.InvariantCulture, "0x{0:X4}sub{1:X}", index, sub);

        if (index < 0x0020)
        {
            // Dummy mapping: index is the data type.
            if (!CanOpenDataType.IsStandardType(index) || sub != 0)
            {
                Add(Severity.Error, "PDO001.dummy-type-invalid", section, entry, string.Format(CultureInfo.InvariantCulture,
                    "Mapping 0x{0:X8} references {1}, which is neither an object nor a valid dummy data type (index 0x0001-0x001F, sub-index 0).",
                    ((uint)index << 16) | ((uint)sub << 8) | (uint)length, target));
                return;
            }

            var dummyBits = CanOpenDataType.TryGetBitLength(index);
            if (isTx)
            {
                Add(Severity.Warning, "PDO002.dummy-in-tpdo", section, entry, "Dummy entry " + target + " mapped into a TPDO.");
            }

            if (dummyBits.HasValue && dummyBits.Value != length)
            {
                Add(Severity.Error, "PDO003.dummy-length", section, entry, string.Format(CultureInfo.InvariantCulture,
                    "Dummy entry {0} has length {1} bits, but {2} is {3} bits.", target, length, ValueSupport.TypeName(index), dummyBits.Value));
            }

            return;
        }

        RawSection? mapped = null;
        _objects.TryGetValue(index, out var parent);
        var compact = parent is null ? null : ParseOptionalByte(parent, "CompactSubObj", report: false);
        var compactActive = compact is > 0;
        if (_subObjects.TryGetValue(index, out var subs))
        {
            subs.TryGetValue(sub, out mapped);
        }
        else if (sub == 0 && parent is not null && !compactActive)
        {
            // No sub-sections: sub-index 0 is the object itself.
            // Compact storage is different — sub-index 0 is synthesized and is not the template.
            mapped = parent;
        }

        if (mapped is null && compact is > 0 and var compactCount && parent is not null)
        {
            var compactMax = Math.Min((int)compactCount, 254);
            if (sub >= 1 && sub <= compactMax)
            {
                // Synthesized element: type, access and PDOMapping come from the parent template.
                mapped = parent;
            }
            else if (sub == 0)
            {
                // Synthesized sub-index 0 is UNSIGNED8, read-only, and not PDO-mappable,
                // even when the file has no explicit [XXXXsubN] sections at all.
                Add(Severity.Error, "PDO002.not-mappable", section, entry, "Mapped object " + target + " is not PDO-mappable (PDOMapping is not 1).");
                if (!isTx)
                {
                    Add(Severity.Error, "PDO002.rpdo-read-only", section, entry, "Mapped object " + target + " is ro and cannot be written by an RPDO.");
                }

                if (length != 8)
                {
                    Add(Severity.Error, "PDO003.compact-count-length", section, entry, string.Format(CultureInfo.InvariantCulture,
                        "Mapping length {0} bits does not match UNSIGNED8 (8 bits) of {1}.", length, target));
                }

                return;
            }
        }

        if (mapped is null)
        {
            Add(Severity.Error, "PDO001.object-missing", section, entry, "Mapped object " + target + " does not exist.");
            return;
        }

        if (ParseFlag(mapped.GetValue("PDOMapping")) != true)
        {
            Add(Severity.Error, "PDO002.not-mappable", section, entry, "Mapped object " + target + " is not PDO-mappable (PDOMapping is not 1).");
        }

        var access = mapped.GetValue("AccessType")?.ToLowerInvariant();
        if (!isTx && access is "ro" or "const")
        {
            Add(Severity.Error, "PDO002.rpdo-read-only", section, entry, "Mapped object " + target + " is " + access + " and cannot be written by an RPDO.");
        }
        else if (!isTx && access is "rwr")
        {
            // rwr is ReadWriteInput: process input, mapped in a TPDO only.
            Add(Severity.Error, "PDO002.rpdo-process-input", section, entry, "Mapped object " + target + " is rwr (process input) and cannot be written by an RPDO.");
        }
        else if (isTx && access is "wo")
        {
            Add(Severity.Error, "PDO002.tpdo-write-only", section, entry, "Mapped object " + target + " is write-only and cannot be sent in a TPDO.");
        }
        else if (isTx && access is "rww")
        {
            // rww is ReadWriteOutput: process output, mapped in an RPDO only.
            Add(Severity.Error, "PDO002.tpdo-process-output", section, entry, "Mapped object " + target + " is rww (process output) and cannot be sent in a TPDO.");
        }

        var dataTypeText = mapped.GetValue("DataType");
        if (dataTypeText is null)
        {
            return;
        }

        try
        {
            var dataType = ValueConverter.ParseUInt16(dataTypeText);
            var bits = CanOpenDataType.TryGetBitLength(dataType);
            if (bits.HasValue && bits.Value != length)
            {
                Add(Severity.Error, "PDO003.data-type-length", section, entry, string.Format(CultureInfo.InvariantCulture,
                    "Mapping length {0} bits does not match {1} ({2} bits) of {3}.",
                    length, ValueSupport.TypeName(dataType), bits.Value, target));
            }
        }
        catch (EdsParseException)
        {
            // reported by value checks
        }
    }

    // ---------------------------------------------------------------- COB-IDs

    private void CheckCobIds()
    {
        var entries = new List<CobIdEntry>();
        foreach (var index in new SortedSet<ushort>(_objects.Keys.Concat(_subObjects.Keys)))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var subIndexes = CobIdRules.CobIdSubIndexes(index);
            if (subIndexes.Length == 0)
            {
                continue;
            }

            _objects.TryGetValue(index, out var parent);
            _subObjects.TryGetValue(index, out var subs);
            var compact = parent is null ? null : ParseOptionalByte(parent, "CompactSubObj", report: false);
            var compactMax = compact is > 0 ? Math.Min((int)compact.Value, 254) : 0;
            var valueSection = _isDcf ? GetValueSection(index) : null;

            foreach (var subIndex in subIndexes)
            {
                if (subIndex == 0)
                {
                    var key = _isDcf && parent?.GetValue("ParameterValue") is not null ? "ParameterValue" : "DefaultValue";
                    if (parent?.Get(key) is { } own && parent.GetValue(key) is { } value)
                    {
                        entries.Add(new CobIdEntry(index, subIndex, parent, own, value.Trim()));
                    }
                }
                else if (TryResolveEffectiveEntry(subIndex, subs, parent, compactMax, valueSection, out var section, out var entry, out var raw))
                {
                    entries.Add(new CobIdEntry(index, subIndex, section, entry, raw.Trim()));
                }
            }
        }

        // The bounds are not enough here: a CAN-ID can be restricted or taken in between.
        var nodeIds = _nodeIds.Length == 1
            ? _nodeIds
            : Enumerable.Range(CanOpenNodeId.MinValue, CanOpenNodeId.MaxValue).Select(id => (byte)id).ToArray();
        CobIdRules.Check(_file, entries, nodeIds, _findings, _cancellationToken);
    }

    // ---------------------------------------------------------------- helpers

    private byte? ParseOptionalByte(RawSection section, string key, bool report = true)
    {
        var entry = section.Get(key);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Value))
        {
            return null;
        }

        try
        {
            return ValueConverter.ParseByte(entry.Value);
        }
        catch (EdsParseException)
        {
            if (report)
            {
                Add(Severity.Error, key == "SubNumber" ? "OBJ009.sub-number-invalid" : "OBJ009.compact-count-invalid", section, entry, key + " is not a valid UNSIGNED8 number (0..255).");
            }

            return null;
        }
    }

    /// <summary>Parses a 0/1 flag (decimal or hex such as <c>0x1</c>); <see langword="null"/> when invalid.</summary>
    private static bool? ParseFlag(string? value) =>
        value is not null && TryParseInt(value, out var flag) && flag is 0 or 1 ? flag == 1 : null;

    private static bool TryParseInt(string value, out int result, byte? nodeId = null)
    {
        try
        {
            var parsed = ValueConverter.ParseInteger(value, nodeId);
            if (parsed <= int.MaxValue && !string.IsNullOrWhiteSpace(value))
            {
                result = (int)parsed;
                return true;
            }
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
        {
            // fall through
        }

        result = 0;
        return false;
    }

    private static bool IsPdoMapping(ushort index) => index is (>= 0x1600 and <= 0x17FF) or (>= 0x1A00 and <= 0x1BFF);

    private static string NodeSuffix(ValueEvaluation a, ValueEvaluation b, byte nodeId) =>
        a.IsFormula || b.IsFormula
            ? string.Format(CultureInfo.InvariantCulture, " (node-ID {0})", nodeId)
            : string.Empty;

    /// <summary>
    /// Parses a hexadecimal object index, including over-width leading zeros
    /// (<c>00020</c> is 0x20). Returns <see langword="false"/> above <see cref="ushort.MaxValue"/>.
    /// </summary>
    private static bool TryParseObjectIndex(string text, out ushort index) =>
        ushort.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out index);

    /// <summary>
    /// Parses a hexadecimal sub-index, including over-width leading zeros
    /// (<c>001</c> is 0x1). Returns <see langword="false"/> above <see cref="byte.MaxValue"/>.
    /// </summary>
    private static bool TryParseSubIndex(string text, out byte subIndex) =>
        byte.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out subIndex);

    /// <summary>
    /// True when <paramref name="text"/> is the unpadded hex form <c>ToHexInvariant</c> writes
    /// (<c>0</c>, <c>20</c>, <c>A</c>, <c>100</c>, <c>1018</c>). Comparison is case-insensitive,
    /// matching the reader's section dictionary.
    /// </summary>
    private static bool IsUnpaddedHex(string text, ushort value) =>
        text.Equals(UnpaddedIndex(value), StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc cref="IsUnpaddedHex(string, ushort)"/>
    private static bool IsUnpaddedHex(string text, byte value) =>
        text.Equals(value.ToString("X", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when <paramref name="name"/> is the sub-index section
    /// <c>ParseSubObject</c> probes (<c>20sub1</c>, not <c>00020sub1</c> or <c>20sub001</c>).
    /// Comparison is case-insensitive, matching the reader's section dictionary.
    /// </summary>
    private static bool IsCanonicalSubSection(string name, ushort index, byte sub) =>
        name.Equals(
            string.Concat(UnpaddedIndex(index), "sub", sub.ToString("X", CultureInfo.InvariantCulture)),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when <c>ParseSubObject</c> loads this sub-index. Only the unpadded section
    /// name is probed; a padded alias is reported as OBJ011 and does not keep a compact
    /// value entry.
    /// </summary>
    private bool HasReaderVisibleSubObject(ushort index, byte subIndex) =>
        _subObjects.TryGetValue(index, out var subs) &&
        subs.TryGetValue(subIndex, out var section) &&
        IsCanonicalSubSection(section.Name, index, subIndex);

    /// <summary>
    /// DCF <c>[xxxxValue]</c> section. <c>ApplyCompactListSection</c> probes only the
    /// unpadded name (<c>40Value</c>). Padded spellings are reported by
    /// <see cref="ReportPaddedIndexSections"/> and are not applied.
    /// </summary>
    private RawSection? GetValueSection(ushort index) =>
        _doc.Get(string.Concat(UnpaddedIndex(index), "Value"));

    /// <summary>
    /// Index-prefixed sections <c>ParseObject</c> / <c>ApplyCompactListSection</c> look up
    /// by the unpadded index. Longer suffixes are listed first. Value and Denotation exist
    /// only on DCF; Name is consumed only when <c>CompactSubObj</c> is non-zero.
    /// </summary>
    private static readonly (string Suffix, string Label, bool DcfOnly)[] IndexSectionSuffixes =
    {
        ("ObjectLinks", "Object links", false),
        ("Denotation", "Compact denotation", true),
        ("Value", "Compact value", true),
        ("Name", "Compact name", false),
    };

    /// <summary>
    /// Flags index-prefixed sections whose index is not the unpadded form the reader
    /// probes (<c>[0040Value]</c>, <c>[0040Name]</c>, <c>[0040Denotation]</c>,
    /// <c>[0040ObjectLinks]</c>). Those spellings are not applied when a parent
    /// object exists. Orphan <c>[xxxxName]</c> and <c>[xxxxObjectLinks]</c> stay in
    /// AdditionalSections. Orphan DCF Value and Denotation sections are still
    /// reported: <c>DcfReader.IsKnownSection</c> drops them.
    /// </summary>
    private void ReportPaddedIndexSections()
    {
        foreach (var section in _doc.Sections.Values)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!TryMatchPaddedIndexSection(section.Name, out var suffix, out var label, out var index))
            {
                continue;
            }

            if (suffix == "Name" &&
                ParseOptionalByte(_objects[index], "CompactSubObj", report: false) is not > 0)
            {
                // Without compact storage the reader keeps [xxxxName] in AdditionalSections.
                continue;
            }

            Add(Severity.Error, "OBJ011.padded-companion", section, null, null, string.Format(CultureInfo.InvariantCulture,
                "{0} section [{1}] is zero-padded. EdsDcfNet reads only [{2}{3}].",
                label,
                section.Name,
                UnpaddedIndex(index),
                suffix));
        }
    }

    private bool TryMatchPaddedIndexSection(string name, out string suffix, out string label, out ushort index)
    {
        suffix = string.Empty;
        label = string.Empty;
        index = 0;

        foreach (var candidate in IndexSectionSuffixes)
        {
            if (candidate.DcfOnly && !_isDcf)
            {
                continue;
            }

            if (name.Length <= candidate.Suffix.Length ||
                !name.EndsWith(candidate.Suffix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var prefix = name[..^candidate.Suffix.Length];
            // Name and ObjectLinks without a parent stay in AdditionalSections.
            // Value and Denotation do not: IsKnownSection drops them with no [40].
            var requiresParent = candidate.Suffix is "Name" or "ObjectLinks";
            if (!HexDigits.IsHexDigitsOnly(prefix) ||
                !TryParseObjectIndex(prefix, out index) ||
                (requiresParent && !_objects.ContainsKey(index)) ||
                IsUnpaddedHex(prefix, index))
            {
                return false;
            }

            suffix = candidate.Suffix;
            label = candidate.Label;
            return true;
        }

        return false;
    }

    private static string UnpaddedIndex(ushort index) => index.ToString("X", CultureInfo.InvariantCulture);

    private static string Hex4(ushort index) => index.ToString("X4", CultureInfo.InvariantCulture);

    private void Add(Severity severity, string cause, RawSection section, RawEntry? entry, string message) =>
        _findings.Add(Finding.Create(severity, cause, _file, entry?.Line ?? section.Line, section.Name, entry?.Key, entry?.Value, message));

    private void Add(Severity severity, string cause, RawSection section, string? key, string? value, string message) =>
        _findings.Add(Finding.Create(severity, cause, _file, section.Line, section.Name, key, value, message));
}
