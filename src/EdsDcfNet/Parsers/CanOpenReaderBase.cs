namespace EdsDcfNet.Parsers;

using System.Globalization;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>
/// Abstract base class for EDS and DCF readers.
/// Contains the polymorphic CANopen INI parsing extension points that vary
/// per format; shared stateless section parsing lives in
/// <see cref="CanOpenSectionParsers"/> and <see cref="IniParser"/>.
/// </summary>
public abstract class CanOpenReaderBase
{
    /// <summary>
    /// Section names that are considered "known" for this file format.
    /// Unknown sections are preserved in AdditionalSections for round-trip fidelity.
    /// </summary>
    protected abstract string[] KnownSectionNames { get; }

    /// <summary>
    /// Template method that parses all sections shared between EDS and DCF files into
    /// <paramref name="model"/>. The parse order (FileInfo, DeviceInfo, format-specific
    /// pre-object sections, ObjectDictionary, Comments, format-specific post-object
    /// sections, SupportedModules, DynamicChannels, Tools, additional sections) is part
    /// of the observable behavior: it determines which parse exception surfaces first
    /// for files with multiple defects and must not change.
    /// </summary>
    /// <remarks>
    /// The shared section parsers in <see cref="CanOpenSectionParsers"/> self-guard
    /// against absent sections (they default counts to 0 and return empty results, or
    /// <see langword="null"/> for <c>[DynamicChannels]</c>), so no
    /// <c>HasSection</c> pre-checks are needed here.
    /// </remarks>
    private protected void ParseCommonSections(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections)
    {
        // Every section parsed here keeps the entries it does not map (CiA 306-1 § 6.2), on its
        // model object or in model.SectionRemainingEntries; see SectionEntryKeys.
        model.FileInfo = ParseFileInfo(sections);
        CanOpenSectionParsers.CaptureUnmappedEntries(
            sections, "FileInfo", IsKnownFileInfoEntryKey, model.FileInfo.RemainingEntries);
        model.DeviceInfo = CanOpenSectionParsers.ParseDeviceInfo(sections);
        ParsePreObjectDictionarySections(model, sections);
        model.ObjectDictionary = ParseObjectDictionary(sections);
        CaptureObjectDictionarySectionEntries(model, sections);
        model.Comments = CanOpenSectionParsers.ParseComments(sections);
        ParsePostObjectDictionarySections(model, sections);

        model.SupportedModules.AddRange(CanOpenSectionParsers.ParseSupportedModules(sections, model.SectionRemainingEntries));
        model.DynamicChannels = CanOpenSectionParsers.ParseDynamicChannels(sections);
        model.Tools.AddRange(CanOpenSectionParsers.ParseTools(sections, model.SectionRemainingEntries));

        // Preserve unknown sections for round-trip fidelity. A hexadecimal name is an
        // object index: listed indexes are parsed as objects, and an index that is in
        // no object list is kept here (with its sub-object and companion sections)
        // instead of being dropped. Module, companion and sub-object sections that look
        // known but that no parser loaded are kept as well (TryPreserveUnloadedSection).
        var listedIndexes = new HashSet<ushort>(model.ObjectDictionary.MandatoryObjects);
        listedIndexes.UnionWith(model.ObjectDictionary.OptionalObjects);
        listedIndexes.UnionWith(model.ObjectDictionary.ManufacturerObjects);
        var bodyIndexes = new HashSet<ushort>();
        foreach (var sectionName in sections.Keys)
        {
            if (TryParseObjectIndexSectionName(sectionName, out var bodyIndex))
                bodyIndexes.Add(bodyIndex);
        }

        var reportedUnlistedIndexes = new HashSet<ushort>();
        var unloaded = new UnloadedSectionState(model.SupportedModules);
        foreach (var sectionName in sections.Keys)
        {
            if (CanOpenSectionParsers.IsParsedToolSection(sections, sectionName) ||
                IsSectionHandledByFormat(sectionName, model) ||
                CanOpenSectionParsers.IsConsumedModuleFixedSection(sectionName, model.SupportedModules))
            {
                continue;
            }

            if (TryPreserveUnlistedObjectSection(
                    model, sections, sectionName, listedIndexes, bodyIndexes, reportedUnlistedIndexes) ||
                TryPreserveUnloadedSection(model, sections, sectionName, unloaded))
            {
                continue;
            }

            if (!IsKnownSection(sectionName))
            {
                model.AdditionalSections[sectionName] = CopySectionEntries(sections[sectionName]);
            }
        }

        // Every path that placed a section in AdditionalSections (kept unlisted object sections,
        // the second commissioning spelling, unknown sections) is covered by this one capture,
        // which records the file order of the sections and of their keys.
        model.AdditionalSectionOrder.Capture(model.AdditionalSections, sections);
    }

    /// <summary>
    /// <see langword="true"/> for a <c>[FileInfo]</c> key mapped onto <see cref="EdsFileInfo"/>.
    /// DCF adds <c>LastEDS</c>.
    /// </summary>
    private protected virtual bool IsKnownFileInfoEntryKey(string key) => SectionEntryKeys.IsEdsFileInfoKey(key);

    /// <summary>
    /// Keeps the unmapped entries of the object-dictionary sections in
    /// <c>SectionRemainingEntries</c>: the three object lists, <c>[DummyUsage]</c>, and for
    /// every parsed object its consumed compact <c>[xxxxName]</c> and its
    /// <c>[xxxxObjectLinks]</c>. Object and sub-object bodies keep theirs on
    /// <see cref="CanOpenObject.RemainingEntries"/> / <see cref="CanOpenSubObject.RemainingEntries"/>.
    /// </summary>
    /// <remarks>
    /// <c>[xxxxObjectLinks]</c> of an EDS object stays in <c>AdditionalSections</c> as before,
    /// but the writer emits the section from the object and skips that copy, so its unmapped
    /// entries are kept here as well.
    /// </remarks>
    private void CaptureObjectDictionarySectionEntries(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections)
    {
        var store = model.SectionRemainingEntries;
        foreach (var listSection in ObjectListSectionNames)
        {
            CanOpenSectionParsers.CaptureCountedListEntries(
                sections, listSection, SectionEntryKeys.SupportedObjectsKey, store);
        }

        CanOpenSectionParsers.CaptureUnmappedEntries(
            sections, "DummyUsage", "DummyUsage", SectionEntryKeys.IsDummyUsageKey, store);

        foreach (var obj in model.ObjectDictionary.Objects.Values)
        {
            var prefix = ToHexInvariant(obj.Index);
            if (obj.CompactSubObj.GetValueOrDefault() > 0)
            {
                var nameSection = string.Concat(prefix, NameSectionSuffix);
                CanOpenSectionParsers.CaptureCompactListEntries(sections, nameSection, obj, store);
            }

            CanOpenSectionParsers.CaptureCountedListEntries(
                sections,
                string.Concat(prefix, ObjectLinksSectionSuffix),
                SectionEntryKeys.ObjectLinksCountKey,
                store);
            CaptureObjectCompanionEntries(sections, obj, store);
        }
    }

    /// <summary>
    /// Extension point for format-specific per-object companion sections whose unmapped entries
    /// are kept in <paramref name="store"/> (DCF: <c>[xxxxValue]</c>, <c>[xxxxDenotation]</c>).
    /// </summary>
    private protected virtual void CaptureObjectCompanionEntries(
        Dictionary<string, Dictionary<string, string>> sections,
        CanOpenObject obj,
        Dictionary<string, OrderedStringDictionary> store)
    {
    }

    /// <summary>
    /// Returns whether a recognized companion section cannot be applied to the loaded object
    /// and therefore has to be preserved in full rather than through per-entry remaining storage.
    /// </summary>
    private protected virtual bool IsObjectCompanionSectionUnloaded(string sectionName, CanOpenObject obj)
        => false;

    private static readonly string[] ObjectListSectionNames =
    {
        "MandatoryObjects", "OptionalObjects", "ManufacturerObjects"
    };

    /// <summary>
    /// Keeps a section that belongs to an object index no object list cites: the object
    /// body itself (hexadecimal name) or one of its companions (<c>[xxxxsubN]</c>,
    /// <c>[xxxxName]</c>, <c>[xxxxObjectLinks]</c>, DCF <c>[xxxxValue]</c> /
    /// <c>[xxxxDenotation]</c>). Nothing is loaded as an object. Lenient mode stores the
    /// original entries in <c>AdditionalSections</c> and reports one warning per object
    /// index; strict mode throws on the first reported section.
    /// </summary>
    /// <remarks>
    /// The warning is attached to the object body when the file has one (in any spelling
    /// of the index, see <paramref name="bodyIndexes"/>), even if a companion section
    /// precedes it; otherwise the first companion carries it.
    /// </remarks>
    /// <returns>
    /// <see langword="true"/> when <paramref name="sectionName"/> belongs to an unlisted
    /// object index and has been preserved, unless strict mode threw.
    /// </returns>
    private bool TryPreserveUnlistedObjectSection(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        HashSet<ushort> listedIndexes,
        HashSet<ushort> bodyIndexes,
        HashSet<ushort> reportedIndexes)
    {
        // Standard section names are never object indexes. Checking them first keeps a
        // future hex-shaped standard name on its normal parse path.
        if (KnownSectionNames.Contains(sectionName, StringComparer.OrdinalIgnoreCase))
            return false;

        var isObjectBody = TryParseObjectIndexSectionName(sectionName, out var index);
        if (!isObjectBody && !TryParseObjectCompanionSectionName(sectionName, out index))
            return false;

        if (listedIndexes.Contains(index))
            return false;

        if ((isObjectBody || !bodyIndexes.Contains(index)) && reportedIndexes.Add(index))
        {
            ReportUnlistedObjectSection(sectionName, index);
        }

        model.AdditionalSections[sectionName] = CopySectionEntries(sections[sectionName]);
        return true;
    }

    /// <summary>
    /// Parses the object index out of a per-object companion section name:
    /// <c>[xxxxsubN]</c>, <c>[xxxxName]</c> or <c>[xxxxObjectLinks]</c>. DCF adds
    /// <c>[xxxxValue]</c> and <c>[xxxxDenotation]</c>.
    /// </summary>
    private protected virtual bool TryParseObjectCompanionSectionName(string sectionName, out ushort index)
        => TryParseSubObjectSectionName(sectionName, out index)
           || TryParseCompanionSuffixSection(sectionName, NameSectionSuffix, out index)
           || TryParseCompanionSuffixSection(sectionName, ObjectLinksSectionSuffix, out index);

    /// <summary>
    /// Like <see cref="TryParseHexPrefixedSection"/>, but the prefix must consist solely of
    /// hexadecimal digits: <c>[2000 Name]</c> is an ordinary additional section, not a
    /// companion of object 0x2000, and must not raise an unlisted-object diagnostic.
    /// </summary>
    private protected static bool TryParseCompanionSuffixSection(string sectionName, string suffix, out ushort index)
    {
        if (sectionName.Length > suffix.Length &&
            sectionName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
            HexDigits.IsHexDigitsOnly(sectionName[..^suffix.Length]))
        {
            return TryParseHexPrefixedSection(sectionName, suffix, out index);
        }

        index = 0;
        return false;
    }

    /// <summary>
    /// Reports <see cref="Diagnostics.ParseDiagnosticCodes.IniUnlistedObjectSection"/>.
    /// Strict mode throws <see cref="EdsParseException"/> with the same code and message.
    /// </summary>
    private static void ReportUnlistedObjectSection(string sectionName, ushort index)
        => ReportKeptSection(
            Diagnostics.ParseDiagnosticCodes.IniUnlistedObjectSection,
            sectionName,
            string.Format(
                CultureInfo.InvariantCulture,
                "object section 0x{0:X4} not listed in any object list",
                index));

    /// <summary>
    /// Reports a section that is kept in <c>AdditionalSections</c> instead of being loaded.
    /// Strict mode throws <see cref="EdsParseException"/> with the same code and message.
    /// </summary>
    private static void ReportKeptSection(string code, string sectionName, string message)
    {
        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            code,
            path: sectionName,
            message: message,
            rawValue: sectionName));

        if (StrictParsingScope.IsEnabled)
        {
            throw new EdsParseException(message)
            {
                Code = code,
                SectionName = sectionName
            };
        }
    }

    /// <summary>
    /// What <see cref="TryPreserveUnloadedSection"/> needs across all sections of one file:
    /// the parsed module numbers and the modules and objects already reported, so the
    /// classification stays linear in the number of sections.
    /// </summary>
    private sealed class UnloadedSectionState
    {
        internal UnloadedSectionState(IEnumerable<ModuleInfo> parsedModules)
        {
            ParsedModuleNumbers = new HashSet<int>(parsedModules.Select(m => m.ModuleNumber));
        }

        internal HashSet<int> ParsedModuleNumbers { get; }

        internal HashSet<int> ReportedModules { get; } = new();

        internal HashSet<ushort> ReportedCompanionIndexes { get; } = new();

        internal HashSet<ushort> ReportedSubObjectIndexes { get; } = new();
    }

    /// <summary>
    /// Keeps a section that <see cref="IsKnownSection"/> treats as known, but that no parser
    /// loads, so it would otherwise be dropped (CiA 306-1 § 6.2 round-trip fidelity):
    /// <list type="bullet">
    /// <item>a module section of a module that is not parsed from <c>[SupportedModules]</c>
    /// (<see cref="Diagnostics.ParseDiagnosticCodes.IniUnlistedModuleSection"/>, once per module);</item>
    /// <item>a companion section, or a differently spelled body, of a listed object index that
    /// has no <c>[xxxx]</c> section
    /// (<see cref="Diagnostics.ParseDiagnosticCodes.IniOrphanCompanionSection"/>, once per index);</item>
    /// <item>a <c>[xxxxsubN]</c> section of a loaded object that was not loaded as a sub-object
    /// (<see cref="Diagnostics.ParseDiagnosticCodes.IniOrphanSubObjectSection"/>, once per index).</item>
    /// </list>
    /// Nothing is loaded into the model. Lenient mode stores the original entries in
    /// <c>AdditionalSections</c>; strict mode throws on the first reported section. Runs after
    /// <see cref="TryPreserveUnlistedObjectSection"/>, so every object index seen here is listed.
    /// </summary>
    /// <returns><see langword="true"/> when the section has been preserved.</returns>
    private bool TryPreserveUnloadedSection(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        UnloadedSectionState state)
    {
        if (KnownSectionNames.Contains(sectionName, StringComparer.OrdinalIgnoreCase))
            return false;

        if (TryGetUnparsedModuleNumber(sectionName, state.ParsedModuleNumbers, out var moduleNumber))
        {
            if (state.ReportedModules.Add(moduleNumber))
            {
                ReportKeptSection(
                    Diagnostics.ParseDiagnosticCodes.IniUnlistedModuleSection,
                    sectionName,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "module {0} sections are not loaded: module {0} is not a parsed entry of [SupportedModules]",
                        moduleNumber));
            }

            return KeepSection(model, sections, sectionName);
        }

        var isObjectBody = TryParseObjectIndexSectionName(sectionName, out var index);
        if (!isObjectBody && !TryParseObjectCompanionSectionName(sectionName, out index))
            return false;

        if (!model.ObjectDictionary.Objects.TryGetValue(index, out var obj))
        {
            if (state.ReportedCompanionIndexes.Add(index))
            {
                ReportKeptSection(
                    Diagnostics.ParseDiagnosticCodes.IniOrphanCompanionSection,
                    sectionName,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "object 0x{0:X4} is listed, but has no [{1}] section; its companion sections are not loaded",
                        index,
                        ToHexInvariant(index)));
            }

            return KeepSection(model, sections, sectionName);
        }

        if (!isObjectBody && IsObjectCompanionSectionUnloaded(sectionName, obj))
        {
            if (state.ReportedCompanionIndexes.Add(index))
            {
                ReportKeptSection(
                    Diagnostics.ParseDiagnosticCodes.IniOrphanCompanionSection,
                    sectionName,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "compact-list sections of object 0x{0:X4} are not loaded: the object has no sub-objects",
                        index));
            }

            return KeepSection(model, sections, sectionName);
        }

        if (isObjectBody || !TryParseSubObjectSectionName(sectionName, out _, out var subIndex))
            return false;

        var expectedName = string.Concat(ToHexInvariant(index), "sub", ToHexInvariant(subIndex));
        var isExpectedName = string.Equals(sectionName, expectedName, StringComparison.OrdinalIgnoreCase);
        if (isExpectedName && obj.SubObjects.ContainsKey(subIndex))
            return false;

        if (state.ReportedSubObjectIndexes.Add(index))
        {
            ReportKeptSection(
                Diagnostics.ParseDiagnosticCodes.IniOrphanSubObjectSection,
                sectionName,
                isExpectedName
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        "sub-object sections of object 0x{0:X4} are not loaded: the object has no SubNumber or CompactSubObj",
                        index)
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "sub-object section [{0}] of object 0x{1:X4} is not loaded: the reader expects [{2}]",
                        sectionName,
                        index,
                        expectedName));
        }

        return KeepSection(model, sections, sectionName);
    }

    /// <summary>Copies <paramref name="sectionName"/> into <c>AdditionalSections</c>; always <see langword="true"/>.</summary>
    private static bool KeepSection(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName)
    {
        model.AdditionalSections[sectionName] = CopySectionEntries(sections[sectionName]);
        return true;
    }

    /// <summary>
    /// <see langword="true"/> when <paramref name="sectionName"/> is a module section the module
    /// parser would load (<see cref="CanOpenSectionParsers.TryClassifyModuleSection"/>) for a
    /// module number that is not in <paramref name="parsedModuleNumbers"/>.
    /// </summary>
    private static bool TryGetUnparsedModuleNumber(string sectionName, HashSet<int> parsedModuleNumbers, out int moduleNumber)
        => CanOpenSectionParsers.TryClassifyModuleSection(sectionName, out moduleNumber, out _)
           && !parsedModuleNumbers.Contains(moduleNumber);

    /// <summary>
    /// Copies one INI section with a case-insensitive key comparer.
    /// </summary>
    private static Dictionary<string, string> CopySectionEntries(Dictionary<string, string> section)
        => new(section, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Extension point for format-specific sections that must be parsed after
    /// <c>[DeviceInfo]</c> but before the object dictionary (DCF: <c>[DeviceComissioning]</c>).
    /// </summary>
    private protected virtual void ParsePreObjectDictionarySections(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections)
    {
    }

    /// <summary>
    /// Extension point for format-specific sections that must be parsed after
    /// <c>[Comments]</c> but before the shared module/tool sections (DCF: <c>[ConnectedModules]</c>).
    /// </summary>
    private protected virtual void ParsePostObjectDictionarySections(
        ICanOpenFileModel model,
        Dictionary<string, Dictionary<string, string>> sections)
    {
    }

    /// <summary>
    /// Extension point that reports whether a section was already captured by
    /// format-specific parsing and therefore must not be preserved in
    /// <c>AdditionalSections</c> (DCF: <c>ObjectLinks</c> of existing objects;
    /// shared: consumed <c>[xxxxName]</c> for compact objects).
    /// </summary>
    private protected virtual bool IsSectionHandledByFormat(string sectionName, ICanOpenFileModel model)
        => IsCompactNameSectionForExistingObject(sectionName, model.ObjectDictionary);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="sectionName"/> is a
    /// <c>[xxxxName]</c> section for an object that uses CompactSubObj storage
    /// (and was therefore consumed by <see cref="ApplyCompactListSection"/>).
    /// Orphan name sections remain in <c>AdditionalSections</c> for round-trip.
    /// </summary>
    private protected static bool IsCompactNameSectionForExistingObject(
        string sectionName,
        ObjectDictionary objectDictionary)
    {
        if (!TryParseHexPrefixedSection(sectionName, NameSectionSuffix, out var index))
            return false;

        return objectDictionary.Objects.TryGetValue(index, out var obj)
               && obj.CompactSubObj.GetValueOrDefault() > 0;
    }

    /// <summary>
    /// Parses the <c>[FileInfo]</c> section into an <see cref="EdsFileInfo"/> object.
    /// Derived classes may override this to read additional format-specific fields.
    /// </summary>
    /// <remarks>
    /// <c>[FileInfo]</c> is treated as <b>optional</b>: CiA 306 recommends the section but
    /// does not make it mandatory, and many real-world EDS/DCF files omit individual fields
    /// or the section entirely. When the section is absent an empty <see cref="EdsFileInfo"/>
    /// with default values is returned so that the rest of the file can still be parsed.
    /// </remarks>
    protected virtual EdsFileInfo ParseFileInfo(Dictionary<string, Dictionary<string, string>> sections)
    {
        var fileInfo = new EdsFileInfo { EdsVersion = MissingEdsVersion };

        // [FileInfo] is optional — return defaults when the section is absent.
        if (!IniParser.HasSection(sections, "FileInfo"))
            return fileInfo;

        fileInfo.FileName = IniParser.GetValue(sections, "FileInfo", "FileName");
        // CiA 306 defines FileVersion/FileRevision as Unsigned8 integers. Lenient mode
        // also accepts major/minor tooling forms (e.g. Polarion "1,0" / "1.0"); StrictParsing
        // requires a plain integer and always attributes failures to this section/key.
        // Plain integers are decimal (aligned with XDD fileVersion): "010" → 10, not octal 8.
        fileInfo.FileVersion = SectionNumericParser.ParseUnsigned8(
            "FileInfo",
            "FileVersion",
            IniParser.GetValue(sections, "FileInfo", "FileVersion", "1"),
            allowMajorMinorVersionForm: true);
        fileInfo.FileRevision = SectionNumericParser.ParseUnsigned8(
            "FileInfo",
            "FileRevision",
            IniParser.GetValue(sections, "FileInfo", "FileRevision", "0"),
            allowMajorMinorVersionForm: true);
        fileInfo.EdsVersion = IniParser.GetValue(sections, "FileInfo", "EDSVersion", MissingEdsVersion);
        fileInfo.Description = IniParser.GetValue(sections, "FileInfo", "Description");
        fileInfo.CreationTime = IniParser.GetValue(sections, "FileInfo", "CreationTime");
        fileInfo.CreationDate = IniParser.GetValue(sections, "FileInfo", "CreationDate");
        fileInfo.CreatedBy = IniParser.GetValue(sections, "FileInfo", "CreatedBy");
        fileInfo.ModificationTime = IniParser.GetValue(sections, "FileInfo", "ModificationTime");
        fileInfo.ModificationDate = IniParser.GetValue(sections, "FileInfo", "ModificationDate");
        fileInfo.ModifiedBy = IniParser.GetValue(sections, "FileInfo", "ModifiedBy");

        return fileInfo;
    }

    /// <summary>
    /// Parses the mandatory, optional, and manufacturer object sections into an
    /// <see cref="ObjectDictionary"/>, including all sub-objects and dummy usage entries.
    /// </summary>
    protected ObjectDictionary ParseObjectDictionary(Dictionary<string, Dictionary<string, string>> sections)
    {
        var objDict = new ObjectDictionary();

        ParseObjectListSection(sections, "MandatoryObjects", objDict.MandatoryObjects);
        ParseObjectListSection(sections, "OptionalObjects", objDict.OptionalObjects);
        ParseObjectListSection(sections, "ManufacturerObjects", objDict.ManufacturerObjects);

        // Parse all object definitions
        var allObjects = objDict.MandatoryObjects
            .Concat(objDict.OptionalObjects)
            .Concat(objDict.ManufacturerObjects)
            .Distinct();

        foreach (var index in allObjects)
        {
            var obj = ParseObject(sections, index);
            if (obj != null)
            {
                objDict.Objects[index] = obj;
            }
        }

        // Parse dummy usage
        if (IniParser.HasSection(sections, "DummyUsage"))
        {
            foreach (var key in IniParser.GetKeys(sections, "DummyUsage"))
            {
                if (!key.StartsWith("Dummy", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (SectionEntryKeys.TryParseDummyUsageKey(key, out var index))
                {
                    objDict.DummyUsage[index] = IniKeyTokens.ParseBoolean(sections, "DummyUsage", key);
                    continue;
                }

                Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
                    Diagnostics.ParseSeverity.Warning,
                    Diagnostics.ParseDiagnosticCodes.IniInvalidDummyUsageKey,
                    path: "DummyUsage." + key,
                    rawValue: key,
                    message: string.Format(
                        CultureInfo.InvariantCulture,
                        "Invalid DummyUsage key '{0}'. Expected DummyXXXX with a hexadecimal index. The entry is ignored.",
                        key)));

                if (StrictParsingScope.IsEnabled)
                {
                    throw new EdsParseException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Invalid DummyUsage key '{0}'. Expected DummyXXXX with a hexadecimal index.",
                            key))
                    {
                        Code = Diagnostics.ParseDiagnosticCodes.IniInvalidDummyUsageKey
                    };
                }
            }
        }

        return objDict;
    }

    private static void ParseObjectListSection(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        List<ushort> targetList)
    {
        if (!IniParser.HasSection(sections, sectionName))
            return;

        LenientIniNumber.AppendIndexes(sections, sectionName, "SupportedObjects", targetList);
        LenientIniNumber.ReportCountMismatch(sections, sectionName, "SupportedObjects");
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="key"/> is mapped onto a
    /// <see cref="CanOpenObject"/> property. Comparison is case-insensitive.
    /// DCF overrides this to include configured-value keywords.
    /// </summary>
    /// <param name="key">INI key from the object section.</param>
    protected virtual bool IsKnownObjectEntryKey(string key) => SectionEntryKeys.IsEdsObjectKey(key);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="key"/> is mapped onto a
    /// <see cref="CanOpenSubObject"/> property. Comparison is case-insensitive.
    /// DCF overrides this to include configured-value keywords.
    /// </summary>
    /// <param name="key">INI key from the sub-object section.</param>
    protected virtual bool IsKnownSubObjectEntryKey(string key) => SectionEntryKeys.IsEdsSubObjectKey(key);

    /// <summary>
    /// Copies section keys that are not mapped onto dedicated properties into
    /// <paramref name="destination"/>, preserving file order.
    /// </summary>
    internal static void CaptureRemainingEntries(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        Func<string, bool> isKnownKey,
        OrderedStringDictionary destination)
    {
        // Callers already confirmed the section exists (HasSection).
        foreach (var entry in EntriesInFileOrder(sections[sectionName]))
        {
            if (isKnownKey(entry.Key))
                continue;

            destination.Add(entry.Key, entry.Value);
        }
    }

    /// <summary>
    /// The entries of <paramref name="section"/> in file order when the INI parser built it,
    /// otherwise in dictionary order.
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string>> EntriesInFileOrder(Dictionary<string, string> section)
        => section is IniSectionDictionary ordered ? ordered.EntriesInOrder() : section;

    /// <summary>
    /// CiA 306-1 v1.4.0 Table 1 footnote a: a missing <c>EDSVersion</c> is equal to "3.0".
    /// The model default for newly created files stays "4.0".
    /// </summary>
    private const string MissingEdsVersion = "3.0";

    /// <summary>
    /// CiA 306-1 Table 7: a DOMAIN object whose raw <c>DataType</c> or <c>AccessType</c> entry is
    /// absent or empty gets the replacement values DOMAIN (0x000F) and <c>rw</c>. A malformed,
    /// non-empty entry is not replaced.
    /// </summary>
    internal static void ApplyDomainDefaults(CanOpenObject obj, string rawDataType, string rawAccessType)
    {
        if (obj.ObjectType != CanOpenObjectType.Domain)
            return;

        if (string.IsNullOrEmpty(rawDataType))
            obj.DataType = CanOpenDataType.Domain;
        if (string.IsNullOrEmpty(rawAccessType))
            obj.SetAccessTypeFromProfile(AccessType.ReadWrite);
    }

    /// <summary>
    /// CiA 306-1 Table 7 <c>DataType</c> of a sub-index section. A missing entry stays <c>0</c>
    /// unless <see cref="DomainDataTypeDefaultScope"/> is enabled and <paramref name="objectType"/>
    /// is DOMAIN, in which case a missing or empty entry becomes DOMAIN (<c>0x000F</c>) and
    /// <paramref name="suppliedDefault"/> tells the caller to remember that for the writer.
    /// A non-empty entry, malformed or not, is parsed and not replaced.
    /// </summary>
    internal static ushort ReadSubIndexDataType(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        byte objectType,
        out bool suppliedDefault)
    {
        suppliedDefault = false;
        if (DomainDataTypeDefaultScope.IsEnabled
            && objectType == CanOpenObjectType.Domain
            && string.IsNullOrEmpty(IniParser.GetValue(sections, sectionName, "DataType")))
        {
            suppliedDefault = true;
            return CanOpenDataType.Domain;
        }

        return LenientIniNumber.ParseUInt16(
            sections,
            sectionName,
            "DataType",
            IniParser.GetValue(sections, sectionName, "DataType", "0"),
            fallback: 0,
            code: Diagnostics.ParseDiagnosticCodes.InvalidDataType,
            coercedTo: "0",
            fallbackDescription: LenientIniNumber.TreatAsZero);
    }

    /// <summary>
    /// Raw <c>ObjectType</c> text of a section. CiA 306-1 Table 7 NOTE 1: a missing key and an
    /// empty value both equal VAR (0x7), so an empty value must not reach the integer parser,
    /// which reads it as 0x0.
    /// </summary>
    private static string ObjectTypeText(Dictionary<string, Dictionary<string, string>> sections, string sectionName)
    {
        var text = IniParser.GetValue(sections, sectionName, "ObjectType", CanOpenObjectType.VarLiteral);
        return string.IsNullOrWhiteSpace(text) ? CanOpenObjectType.VarLiteral : text;
    }

    /// <summary>
    /// Parses a single CANopen object at the given <paramref name="index"/> from the INI sections.
    /// Returns <see langword="null"/> if no section exists for that index.
    /// Derived classes may override this to read additional format-specific fields.
    /// </summary>
    protected virtual CanOpenObject? ParseObject(Dictionary<string, Dictionary<string, string>> sections, ushort index)
    {
        var sectionName = ToHexInvariant(index);
        if (!IniParser.HasSection(sections, sectionName))
            return null;

        var obj = new CanOpenObject
        {
            Index = index,
            ParameterName = IniParser.GetValue(sections, sectionName, "ParameterName"),
            ObjectType = LenientIniNumber.ParseByte(
                sections,
                sectionName,
                "ObjectType",
                ObjectTypeText(sections, sectionName),
                fallback: CanOpenObjectType.Var,
                code: Diagnostics.ParseDiagnosticCodes.InvalidObjectType,
                coercedTo: CanOpenObjectType.VarLiteral,
                fallbackDescription: LenientIniNumber.TreatAsVar)
        };

        var dataTypeStr = IniParser.GetValue(sections, sectionName, "DataType");
        if (!string.IsNullOrEmpty(dataTypeStr))
        {
            obj.DataType = LenientIniNumber.ParseOptionalUInt16(
                sections,
                sectionName,
                "DataType",
                dataTypeStr,
                Diagnostics.ParseDiagnosticCodes.InvalidDataType,
                LenientIniNumber.LeaveUnset);
        }

        var accessTypeStr = IniParser.GetValue(sections, sectionName, "AccessType");
        if (!string.IsNullOrEmpty(accessTypeStr))
        {
            obj.SetAccessTypeFromProfile(IniKeyTokens.ParseAccessType(sections, sectionName, "AccessType"));
        }

        ApplyDomainDefaults(obj, dataTypeStr, accessTypeStr);

        obj.DefaultValue = IniParser.GetValue(sections, sectionName, "DefaultValue");
        obj.LowLimit = IniParser.GetValue(sections, sectionName, "LowLimit");
        obj.HighLimit = IniParser.GetValue(sections, sectionName, "HighLimit");
        obj.PdoMapping = IniKeyTokens.ParseBoolean(sections, sectionName, "PDOMapping");
        obj.DeclaredSrdoMapping = IniKeyTokens.ParseOptionalBoolean(sections, sectionName, "SRDOMapping");
        obj.InvertedSrad = IniParser.GetValue(sections, sectionName, "InvertedSRAD");
        obj.ObjFlags = LenientIniNumber.ParseObjFlags(
            sections,
            sectionName,
            IniParser.GetValue(sections, sectionName, "ObjFlags", "0"));

        var subNumberStr = IniParser.GetValue(sections, sectionName, "SubNumber");
        if (!string.IsNullOrEmpty(subNumberStr))
        {
            obj.SubNumber = LenientIniNumber.ParseOptionalByte(
                sections,
                sectionName,
                "SubNumber",
                subNumberStr,
                Diagnostics.ParseDiagnosticCodes.InvalidSubNumber,
                LenientIniNumber.LeaveUnset);
        }

        var compactSubObjStr = IniParser.GetValue(sections, sectionName, "CompactSubObj");
        if (!string.IsNullOrEmpty(compactSubObjStr))
        {
            obj.CompactSubObj = LenientIniNumber.ParseOptionalByte(
                sections,
                sectionName,
                "CompactSubObj",
                compactSubObjStr,
                Diagnostics.ParseDiagnosticCodes.InvalidCompactSubObj,
                LenientIniNumber.LeaveUnset);
        }

        ReportNotSupportedObjectKeys(sections, sectionName, obj.ObjectType, obj.CompactSubObj.GetValueOrDefault() > 0);

        // Parse sub-objects for composite types, CompactSubObj templates (CiA 306 §4.5.2.4.2),
        // or an explicit SubNumber. CompactSubObj may be non-zero while SubNumber is 0/absent.
        if (obj.SubNumber > 0 ||
            (obj.CompactSubObj.HasValue && obj.CompactSubObj.Value > 0) ||
            CanOpenObjectType.HasSubObjects(obj.ObjectType))
        {
            ParseSubObjects(sections, index, obj);
        }

        CaptureRemainingEntries(sections, sectionName, IsKnownObjectEntryKey, obj.RemainingEntries);

        // Parse object links
        var linksSectionName = string.Concat(ToHexInvariant(index), ObjectLinksSectionSuffix);
        if (IniParser.HasSection(sections, linksSectionName))
        {
            LenientIniNumber.AppendIndexes(sections, linksSectionName, "ObjectLinks", obj.ObjectLinks);
        }

        return obj;
    }

    /// <summary>
    /// Parses all sub-objects for the given <paramref name="obj"/> and populates
    /// <see cref="CanOpenObject.SubObjects"/>.
    /// When <see cref="CanOpenObject.CompactSubObj"/> is non-zero, missing
    /// <c>[xxxsubN]</c> sections are synthesized from the parent object template
    /// per CiA 306 §4.5.2.4.2 (sub-indexes <c>0..min(CompactSubObj, 254)</c>;
    /// sub-index <c>0xFF</c> is never synthesized, but an explicit <c>[xxxxsubFF]</c>
    /// section is still parsed), then optional <c>[xxxxName]</c> overrides are applied.
    /// Derived classes may override this to handle additional compact storage formats.
    /// </summary>
    protected virtual void ParseSubObjects(Dictionary<string, Dictionary<string, string>> sections, ushort index, CanOpenObject obj)
    {
        // Scan every possible sub-index. SubNumber is the *number* of described sub-indexes
        // (CiA 306-1 clause 6.6.3.2), not the highest one: lists may have gaps (e.g. sub0,
        // sub1, sub4 with SubNumber=3, CiA 306-1 Figure 16), so bounding the scan by
        // SubNumber silently dropped the trailing sub-indexes (#563).
        var compactSubObj = (int)obj.CompactSubObj.GetValueOrDefault();
        const int maxSubIndex = byte.MaxValue;

        // CiA 306 compact lists cover sub-indexes 1..254, so 0xFF is never *synthesized*
        // from the template — only an explicit section can populate it.
        var compactMax = Math.Min(compactSubObj, MaxCompactListableSubIndex);
        obj.ExpandedCompactLimit = (byte)compactMax;
        obj.ReadUnsupportedCompactStorage = compactMax > 0
            && ObjectTypeKeyMatrix.IsNotSupported(obj.ObjectType, hasCompactSubObj: true, "CompactSubObj");

        // The parser knows which sub-indexes have a section. A reader derived outside the library
        // may override ParseSubObject and return an object without one, so it is asked for all.
        var described = sections is IniSectionsDictionary parsed && GetType().Assembly == typeof(CanOpenReaderBase).Assembly
            ? parsed.SubIndexesOf(index)
            : null;
        var pending = described?.Count ?? int.MaxValue;

        // Use an int loop counter so a max sub-index of 0xFF does not wrap back to 0.
        for (var subIndex = 0; subIndex <= maxSubIndex && (pending > 0 || subIndex <= compactMax); subIndex++)
        {
            var subIndexValue = (byte)subIndex;
            CanOpenSubObject? subObj = null;
            if (described == null || described.Contains(subIndexValue))
            {
                subObj = ParseSubObject(sections, index, subIndexValue);
                pending--;
            }

            if (subObj == null && compactMax > 0 && subIndex <= compactMax)
            {
                subObj = SynthesizeCompactSubObject(obj, subIndexValue);
            }

            if (subObj != null)
            {
                obj.SubObjects[subIndexValue] = subObj;
            }
        }

        if (compactMax > 0)
        {
            // Optional [xxxxName] parameter-name overrides (CiA 306 §4.5.2.4.2).
            ApplyCompactListSection(
                sections,
                index,
                NameSectionSuffix,
                obj,
                static (subObj, name) => subObj.ParameterName = name);
        }
    }

    /// <summary>
    /// Builds a sub-object from the parent object template when CompactSubObj storage
    /// omits an individual <c>[xxxsubN]</c> section (CiA 306 §4.5.2.4.2).
    /// </summary>
    private static CanOpenSubObject SynthesizeCompactSubObject(CanOpenObject parent, byte subIndex)
    {
        if (subIndex == 0)
        {
            var count = new CanOpenSubObject
            {
                SubIndex = 0,
                ParameterName = "NrOfObjects",
                ObjectType = CanOpenObjectType.Var,
                DataType = Unsigned8DataType,
                DefaultValue = parent.CompactSubObj!.Value.ToString(CultureInfo.InvariantCulture),
                PdoMapping = false
            };
            count.SetAccessTypeFromProfile(AccessType.ReadOnly);
            return count;
        }

        var sub = new CanOpenSubObject
        {
            SubIndex = subIndex,
            ParameterName = string.Concat(
                parent.ParameterName,
                subIndex.ToString(CultureInfo.InvariantCulture)),
            ObjectType = CanOpenObjectType.Var,
            DataType = parent.DataType ?? 0,
            DefaultValue = parent.DefaultValue,
            LowLimit = parent.LowLimit,
            HighLimit = parent.HighLimit,
            PdoMapping = parent.PdoMapping,
            DeclaredSrdoMapping = parent.DeclaredSrdoMapping
        };
        sub.SetAccessTypeFromProfile(parent.AccessType);
        return sub;
    }

    /// <summary>
    /// Applies a compact sub-object list section — <c>[xxxxName]</c> (CiA 306 §4.5.2.4.2)
    /// and, for DCF, <c>[xxxxValue]</c> / <c>[xxxxDenotation]</c> (CiA 306 §5.2.3.2) — to the
    /// sub-objects of <paramref name="obj"/> via <paramref name="apply"/>.
    /// Keys are decimal sub-indexes (1..254) and may be sparse: <c>NrOfEntries</c> is the list
    /// length, not a loop bound, but a present value is still validated (throws on malformed).
    /// Entries with an empty value, a non-numeric key, a key outside 1..254, or a key without a
    /// matching sub-object are ignored.
    /// </summary>
    private protected static void ApplyCompactListSection(
        Dictionary<string, Dictionary<string, string>> sections,
        ushort index,
        string sectionSuffix,
        CanOpenObject obj,
        Action<CanOpenSubObject, string> apply)
    {
        var sectionName = string.Concat(ToHexInvariant(index), sectionSuffix);
        if (!sections.TryGetValue(sectionName, out var section))
            return;

        // NrOfEntries is not a loop bound, but a malformed value is still reported (strict: thrown).
        if (section.TryGetValue(NrOfEntriesKey, out var nrOfEntries))
        {
            _ = LenientIniNumber.ParseUInt16(
                sections,
                sectionName,
                NrOfEntriesKey,
                nrOfEntries,
                fallback: 0,
                code: Diagnostics.ParseDiagnosticCodes.InvalidCompactListCount,
                coercedTo: null,
                fallbackDescription: "The sub-index entries are still applied.");
        }

        foreach (var entry in section)
        {
            // Rejects NrOfEntries and any other non sub-index key.
            if (!SectionEntryKeys.TryParseCompactListSubIndex(entry.Key, out var subIndex))
                continue;

            if (string.IsNullOrEmpty(entry.Value))
                continue;

            if (obj.SubObjects.TryGetValue(subIndex, out var subObj))
            {
                apply(subObj, entry.Value);
            }
        }
    }

    /// <summary>CiA 301 / CiA 306 UNSIGNED8 data-type index.</summary>
    private const ushort Unsigned8DataType = 0x0005;

    /// <summary>Section-name suffix of the optional compact parameter-name list.</summary>
    private const string NameSectionSuffix = "Name";

    /// <summary>Section-name suffix of the per-object <c>[xxxxObjectLinks]</c> section.</summary>
    private const string ObjectLinksSectionSuffix = "ObjectLinks";

    /// <summary>Entry-count key shared by all compact list sections.</summary>
    private const string NrOfEntriesKey = "NrOfEntries";

    /// <summary>
    /// Highest sub-index covered by CompactSubObj value/name/denotation lists (CiA 306).
    /// Sub-index <c>0xFF</c> is reserved and is never synthesized from the template.
    /// </summary>
    private const int MaxCompactListableSubIndex = 254;

    /// <summary>
    /// Parses a single sub-object at the given <paramref name="index"/> and <paramref name="subIndex"/>.
    /// Returns <see langword="null"/> if no section exists for that sub-object.
    /// Derived classes may override this to read additional format-specific fields.
    /// </summary>
    protected virtual CanOpenSubObject? ParseSubObject(Dictionary<string, Dictionary<string, string>> sections, ushort index, byte subIndex)
    {
        var sectionName = string.Concat(ToHexInvariant(index), "sub", ToHexInvariant(subIndex));
        if (!IniParser.HasSection(sections, sectionName))
            return null;

        var objectType = LenientIniNumber.ParseByte(
            sections,
            sectionName,
            "ObjectType",
            ObjectTypeText(sections, sectionName),
            fallback: CanOpenObjectType.Var,
            code: Diagnostics.ParseDiagnosticCodes.InvalidObjectType,
            coercedTo: CanOpenObjectType.VarLiteral,
            fallbackDescription: LenientIniNumber.TreatAsVar);
        var dataType = ReadSubIndexDataType(sections, sectionName, objectType, out var suppliedDefault);

        var subObj = new CanOpenSubObject
        {
            SubIndex = subIndex,
            ParameterName = IniParser.GetValue(sections, sectionName, "ParameterName"),
            ObjectType = objectType,
            DefaultValue = IniParser.GetValue(sections, sectionName, "DefaultValue"),
            LowLimit = IniParser.GetValue(sections, sectionName, "LowLimit"),
            HighLimit = IniParser.GetValue(sections, sectionName, "HighLimit"),
            ObjFlags = LenientIniNumber.ParseObjFlags(
                sections,
                sectionName,
                IniParser.GetValue(sections, sectionName, "ObjFlags", "0")),
            PdoMapping = IniKeyTokens.ParseBoolean(sections, sectionName, "PDOMapping"),
            DeclaredSrdoMapping = IniKeyTokens.ParseOptionalBoolean(sections, sectionName, "SRDOMapping"),
            InvertedSrad = IniParser.GetValue(sections, sectionName, "InvertedSRAD")
        };
        subObj.SetDataTypeFromSection(dataType, suppliedDefault);

        subObj.SetAccessTypeFromProfile(
            IniKeyTokens.ParseAccessType(sections, sectionName, "AccessType"));

        // Every Table 7 key counts; SubNumber and CompactSubObj are not supported in any
        // sub-index section (CanOpenSubObject has neither). A reported key is not kept as a
        // remaining entry, so it is not written back.
        bool IsNotSupportedKey(string key) => ObjectTypeKeyMatrix.IsNotSupportedInSubObject(subObj.ObjectType, key);
        ReportNotSupportedSubObjectKeys(sections, sectionName, subObj.ObjectType);

        CaptureRemainingEntries(
            sections,
            sectionName,
            key => IsKnownSubObjectEntryKey(key) || IsNotSupportedKey(key),
            subObj.RemainingEntries);

        return subObj;
    }

    /// <summary>
    /// Reports the keys of an object section (<c>[xxxx]</c>, <c>[MxFixedxxxx]</c>,
    /// <c>[MxSubExtxxxx]</c>) that CiA 306-1 Table 7 marks "n" for <paramref name="objectType"/>.
    /// </summary>
    internal static void ReportNotSupportedObjectKeys(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        byte objectType,
        bool hasCompactSubObj)
        => ReportNotSupportedKeys(
            sections,
            sectionName,
            objectType,
            hasCompactSubObj,
            key => ObjectTypeKeyMatrix.IsNotSupported(objectType, hasCompactSubObj, key));

    /// <summary>
    /// Reports the keys of a sub-index section (<c>[xxxxsubx]</c>, <c>[MxFixedxxxxsubx]</c>) that
    /// CiA 306-1 Table 7 marks "n" (<see cref="ObjectTypeKeyMatrix.IsNotSupportedInSubObject"/>).
    /// </summary>
    internal static void ReportNotSupportedSubObjectKeys(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        byte objectType)
        => ReportNotSupportedKeys(
            sections,
            sectionName,
            objectType,
            hasCompactSubObj: false,
            key => ObjectTypeKeyMatrix.IsNotSupportedInSubObject(objectType, key));

    /// <summary>
    /// Reports every key of <paramref name="sectionName"/> that CiA 306-1 Table 7 marks as not
    /// supported ("n") for <paramref name="objectType"/>, as selected by
    /// <paramref name="isNotSupported"/>
    /// (<see cref="Diagnostics.ParseDiagnosticCodes.IniObjectKeyNotSupported"/>). The key is
    /// checked on the raw section because the model cannot tell an omitted <c>AccessType</c> or
    /// <c>PDOMapping</c> from its default. The value is still read; the INI writers omit the key.
    /// Strict mode throws on the first such key.
    /// </summary>
    private static void ReportNotSupportedKeys(
        Dictionary<string, Dictionary<string, string>> sections,
        string sectionName,
        byte objectType,
        bool hasCompactSubObj,
        Func<string, bool> isNotSupported)
    {
        foreach (var entry in EntriesInFileOrder(sections[sectionName]))
        {
            if (!isNotSupported(entry.Key))
                continue;

            var message = string.Format(
                CultureInfo.InvariantCulture,
                "Key '{0}' in section '{1}' is not supported for ObjectType 0x{2:X}{3} (CiA 306-1 Table 7).",
                entry.Key,
                sectionName,
                objectType,
                hasCompactSubObj ? " with CompactSubObj" : string.Empty);
            var line = IniKeyLines.TryGetLine(sections, sectionName, entry.Key);

            if (StrictParsingScope.IsEnabled)
            {
                throw new EdsParseException(message)
                {
                    Code = Diagnostics.ParseDiagnosticCodes.IniObjectKeyNotSupported,
                    SectionName = sectionName,
                    LineNumber = line
                };
            }

            Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
                Diagnostics.ParseSeverity.Warning,
                Diagnostics.ParseDiagnosticCodes.IniObjectKeyNotSupported,
                path: sectionName + "." + entry.Key,
                line: line,
                rawValue: entry.Value,
                message: message + " The value is read, but not written back."));
        }
    }

    /// <summary>
    /// Determines whether <paramref name="sectionName"/> is a known section for this file format.
    /// Unknown sections are preserved in <c>AdditionalSections</c> for round-trip fidelity.
    /// A hexadecimal object index and its sub-object sections count as known so a listed
    /// object is not copied into <c>AdditionalSections</c> a second time. Sections of an
    /// index that is absent from every object list are preserved with a diagnostic before
    /// this check runs (see <see cref="TryPreserveUnlistedObjectSection"/>).
    /// Derived classes may override this to recognise additional format-specific sections.
    /// </summary>
    protected virtual bool IsKnownSection(string sectionName)
    {
        if (KnownSectionNames.Contains(sectionName, StringComparer.OrdinalIgnoreCase))
            return true;

        // Object section (hexadecimal index). Unlisted indexes are preserved separately.
        if (TryParseObjectIndexSectionName(sectionName, out _))
            return true;

        // Check for sub-object sections (hex index + "sub" + hex subindex)
        if (IsSubObjectSection(sectionName))
            return true;

        // Check for module sections (M + digits + known suffix)
        if (IsModuleSection(sectionName))
            return true;

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="sectionName"/> matches a
    /// <c>[Tool{n}]</c> section for one of the already-parsed tools (1 ≤ n ≤ <paramref name="parsedToolCount"/>).
    /// Used to avoid treating tool data sections as unknown additional sections.
    /// </summary>
    /// <remarks>
    /// Kept for derived readers. The built-in readers classify a tool section by the
    /// <c>[Tools] Items</c> range the parser reads instead: with a gap (<c>Items=2</c> and only
    /// <c>[Tool2]</c>) the number of parsed tools is smaller than the section number.
    /// </remarks>
    protected static bool IsToolSectionForParsedTools(string sectionName, int parsedToolCount)
    {
        if (!sectionName.StartsWith("Tool", StringComparison.OrdinalIgnoreCase) || sectionName.Length <= 4)
            return false;

        if (!int.TryParse(sectionName[4..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var toolNumber))
            return false;

        return toolNumber >= 1 && toolNumber <= parsedToolCount;
    }

    /// <summary>
    /// Checks if a section name matches the sub-object pattern: {HexIndex}sub{HexSubIndex}.
    /// The suffix after <c>sub</c> must be a valid hex sub-index (and nothing else),
    /// matching <see cref="ParseSubObject"/> section naming.
    /// </summary>
    protected static bool IsSubObjectSection(string sectionName)
        => TryParseSubObjectSectionName(sectionName, out _);

    /// <summary>
    /// Parses a <c>{HexIndex}sub{HexSubIndex}</c> section name and returns the object
    /// index. Accepts exactly the names <see cref="IsSubObjectSection"/> accepts.
    /// </summary>
    private static bool TryParseSubObjectSectionName(string sectionName, out ushort index)
        => TryParseSubObjectSectionName(sectionName, out index, out _);

    /// <summary>
    /// Like <see cref="TryParseSubObjectSectionName(string, out ushort)"/>, and also returns
    /// the sub-index.
    /// </summary>
    private static bool TryParseSubObjectSectionName(string sectionName, out ushort index, out byte subIndex)
    {
        index = 0;
        subIndex = 0;

        var subPos = sectionName.IndexOf("sub", StringComparison.OrdinalIgnoreCase);
        if (subPos < 1)
            return false;

        var prefix = sectionName[..subPos];
        var suffix = sectionName[(subPos + 3)..];
        if (suffix.Length == 0)
            return false;

        // AllowHexSpecifier (not HexNumber): reject whitespace so names like
        // "[1000sub 1]" are preserved in AdditionalSections rather than treated as known.
        // Also reject an optional 0x prefix by requiring hex digits only first.
        if (!HexDigits.IsHexDigitsOnly(prefix) || !HexDigits.IsHexDigitsOnly(suffix))
            return false;

        return ushort.TryParse(prefix, NumberStyles.AllowHexSpecifier,
                   CultureInfo.InvariantCulture, out index)
               && byte.TryParse(suffix, NumberStyles.AllowHexSpecifier,
                   CultureInfo.InvariantCulture, out subIndex);
    }

    /// <summary>
    /// Parses a section name as a CANopen object index. The accepted spellings are the
    /// same ones <see cref="IsKnownSection"/> has always treated as object sections:
    /// a hexadecimal value that fits in <see cref="ushort"/>, including letter-only
    /// names such as <c>Face</c>.
    /// </summary>
    private static bool TryParseObjectIndexSectionName(string sectionName, out ushort index)
        => ushort.TryParse(sectionName, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out index);

    /// <summary>
    /// Checks if a section name has a valid hex object index prefix followed by the given suffix.
    /// </summary>
    protected static bool IsHexPrefixedSection(string sectionName, string suffix)
        => TryParseHexPrefixedSection(sectionName, suffix, out _);

    /// <summary>
    /// Parses a section name of the form <c>{hex object index}{suffix}</c> (for example
    /// <c>1018Name</c>) and returns the object index. Returns <see langword="false"/> when
    /// the suffix does not match or the prefix is not a hexadecimal object index.
    /// </summary>
    private protected static bool TryParseHexPrefixedSection(string sectionName, string suffix, out ushort index)
    {
        index = 0;

        if (!sectionName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return false;

        var prefix = sectionName[..^suffix.Length];
        return ushort.TryParse(prefix, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out index);
    }

    /// <summary>
    /// Formats an object index as uppercase hexadecimal using invariant culture.
    /// </summary>
    protected static string ToHexInvariant(ushort value)
        => value.ToString("X", CultureInfo.InvariantCulture);

    /// <summary>
    /// Formats a sub-index as uppercase hexadecimal using invariant culture.
    /// </summary>
    protected static string ToHexInvariant(byte value)
        => value.ToString("X", CultureInfo.InvariantCulture);

    /// <summary>
    /// Checks if a section name is a module section the module parser loads:
    /// <c>[M{n}ModuleInfo]</c>, <c>[M{n}FixedObjects]</c>, <c>[M{n}SubExtends]</c>,
    /// <c>[M{n}Comments]</c> (module number without leading zeros) or <c>[M{n}SubExtxxxx]</c>
    /// (hexadecimal index). Other <c>M{digits}</c> names are ordinary additional sections.
    /// </summary>
    /// <remarks>
    /// <c>[MxFixedxxxx]</c> is intentionally not included: a body that was parsed onto a module
    /// is excluded separately, and a body for a module that is not parsed is kept with a diagnostic.
    /// </remarks>
    protected static bool IsModuleSection(string sectionName)
        => CanOpenSectionParsers.TryClassifyModuleSection(sectionName, out _, out var kind)
           && kind != ModuleSectionKind.FixedObject;

    #region Obsolete compatibility shims (kept for external subclasses; removal requires a major release)

    // These forwarding shims preserve the previous protected surface of this public
    // base class. They are instance methods for binary compatibility, hence the
    // CA1822 pragma; the real implementations live in IniParser and
    // CanOpenSectionParsers and carry no suppressions.
#pragma warning disable CA1822 // Mark members as static — obsolete compat shims must stay instance members.

    /// <summary>
    /// Parses INI sections from a file path.
    /// </summary>
    [Obsolete("Use IniParser.ParseFile instead.")]
    protected Dictionary<string, Dictionary<string, string>> ParseSectionsFromFile(
        string filePath,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
        => IniParser.ParseFile(filePath, maxInputSize);

    /// <summary>
    /// Parses INI sections from a file path asynchronously.
    /// </summary>
    [Obsolete("Use IniParser.ParseFileAsync instead.")]
    protected Task<Dictionary<string, Dictionary<string, string>>> ParseSectionsFromFileAsync(
        string filePath,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize,
        CancellationToken cancellationToken = default)
        => IniParser.ParseFileAsync(filePath, maxInputSize, cancellationToken);

    /// <summary>
    /// Parses INI sections from a string.
    /// </summary>
    [Obsolete("Use IniParser.ParseString instead.")]
    protected Dictionary<string, Dictionary<string, string>> ParseSectionsFromString(
        string content,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
        => IniParser.ParseString(content, maxInputSize);

    /// <summary>
    /// Parses INI sections from a stream.
    /// </summary>
    [Obsolete("Use IniParser.ParseStream instead.")]
    protected Dictionary<string, Dictionary<string, string>> ParseSectionsFromStream(
        Stream stream,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize)
        => IniParser.ParseStream(stream, maxInputSize);

    /// <summary>
    /// Parses INI sections from a stream asynchronously.
    /// </summary>
    [Obsolete("Use IniParser.ParseStreamAsync instead.")]
    protected Task<Dictionary<string, Dictionary<string, string>>> ParseSectionsFromStreamAsync(
        Stream stream,
        long maxInputSize = ReaderDefaults.DefaultMaxInputSize,
        CancellationToken cancellationToken = default)
        => IniParser.ParseStreamAsync(stream, maxInputSize, cancellationToken);

    /// <summary>
    /// Parses the <c>[DeviceInfo]</c> section into a <see cref="DeviceInfo"/> object.
    /// </summary>
    /// <exception cref="EdsDcfNet.Exceptions.EdsParseException">Thrown when the <c>[DeviceInfo]</c> section is absent.</exception>
    protected DeviceInfo ParseDeviceInfo(Dictionary<string, Dictionary<string, string>> sections)
        => CanOpenSectionParsers.ParseDeviceInfo(sections);

    /// <summary>
    /// Parses the <c>[Comments]</c> section into a <see cref="Comments"/> object,
    /// or returns <see langword="null"/> if the section is absent.
    /// </summary>
    protected Comments? ParseComments(Dictionary<string, Dictionary<string, string>> sections)
        => CanOpenSectionParsers.ParseComments(sections, keepBlankLines: false);

    /// <summary>
    /// Parses the <c>[SupportedModules]</c> section and each module's <c>ModuleInfo</c>
    /// section into a list of <see cref="ModuleInfo"/> objects.
    /// </summary>
    protected List<ModuleInfo> ParseSupportedModules(Dictionary<string, Dictionary<string, string>> sections)
        => CanOpenSectionParsers.ParseSupportedModules(sections);

    /// <summary>
    /// Parses the <c>[M{moduleNumber}ModuleInfo]</c> section for the given module number.
    /// Returns <see langword="null"/> if the section does not exist.
    /// </summary>
    protected ModuleInfo? ParseModuleInfo(Dictionary<string, Dictionary<string, string>> sections, int moduleNumber)
        => CanOpenSectionParsers.ParseModuleInfo(sections, moduleNumber);

    /// <summary>
    /// Parses the <c>[DynamicChannels]</c> section into a <see cref="DynamicChannels"/> object,
    /// or returns <see langword="null"/> if the section has no segments.
    /// </summary>
    protected DynamicChannels? ParseDynamicChannels(Dictionary<string, Dictionary<string, string>> sections)
        => CanOpenSectionParsers.ParseDynamicChannels(sections);

    /// <summary>
    /// Parses the <c>[Tools]</c> section and each individual <c>[Tool{n}]</c> section
    /// into a list of <see cref="ToolInfo"/> objects.
    /// </summary>
    protected List<ToolInfo> ParseTools(Dictionary<string, Dictionary<string, string>> sections)
        => CanOpenSectionParsers.ParseTools(sections);

#pragma warning restore CA1822

    #endregion
}
