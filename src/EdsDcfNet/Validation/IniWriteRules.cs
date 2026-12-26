namespace EdsDcfNet.Validation;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;

/// <summary>
/// Format-family checks applied after shared model validation when an EDS, DCF, or CPJ file is
/// written with <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/>.
/// </summary>
/// <remarks>
/// These rules stay out of <see cref="CanOpenModelValidator"/> because that validator runs for
/// every format, including XDD/XDC, where the same characters are legal XML text.
/// The writer calls <see cref="TryReject(string, IniTextSlot, out string)"/> for every section name, key, and value it emits,
/// independent of <see cref="CanOpenWriteOptions"/>.
/// </remarks>
internal static class IniWriteRules
{
    /// <summary>CiA 306-1 Table 8: bit 0 and bit 1 are defined, bits 2..31 are reserved.</summary>
    private const uint DefinedObjFlagsMask = 0x3;

    /// <summary>CiA 306-1 Table 9: <c>Line&lt;n&gt;</c> of <c>[Comments]</c>.</summary>
    private const int MaxCommentLineLength = 249;

    /// <summary>CiA 306-1 Table 15: <c>Line&lt;n&gt;</c> of <c>[MxComments]</c>.</summary>
    private const int MaxModuleCommentLineLength = 248;

    /// <summary>CiA 306-1 Table 11.</summary>
    private const int MaxParamRefdLength = 249;

    /// <summary>CiA 306-1 Table 10.</summary>
    private const int MaxUploadFileLength = 244;

    /// <summary>CiA 306-1 Table 10.</summary>
    private const int MaxDownloadFileLength = 242;

    internal enum IniTextSlot
    {
        SectionName,
        Key,
        Value
    }

    internal static void Apply(object model, List<ValidationIssue> issues)
    {
        switch (model)
        {
            case DeviceConfigurationFile dcf:
                ApplyFile(dcf, includeDcfFields: true, issues);
                ApplyCommissioning(dcf.DeviceCommissioning, issues);
                ApplySectionRemainingEntries(dcf, issues);
                break;
            case ElectronicDataSheet eds:
                ApplyFile(eds, includeDcfFields: false, issues);
                ApplySectionRemainingEntries(eds, issues);
                break;
            case NodelistProject cpj:
                ApplyProject(cpj, issues);
                break;
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="text"/> cannot be written as INI and
    /// read back unchanged. <paramref name="message"/> explains which rule failed.
    /// </summary>
    internal static bool TryReject(string? text, IniTextSlot slot, out string message)
        => TryReject(text, slot, out message, out _);

    private static bool TryReject(string? text, IniTextSlot slot, out string message, out string? cause)
    {
        cause = null;
        if (text is null)
        {
            if (slot == IniTextSlot.Value)
            {
                message = string.Empty;
                return false;
            }

            message = EmptyMessage(slot);
            cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".empty";
            return true;
        }

        if (text.Length == 0)
        {
            if (slot == IniTextSlot.Key)
            {
                message = EmptyMessage(slot);
                cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".empty";
                return true;
            }

            message = string.Empty;
            return false;
        }

        if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[text.Length - 1]))
        {
            message = string.Format(
                CultureInfo.InvariantCulture,
                "INI {0} must not have leading or trailing whitespace. The file would not round-trip.",
                SlotLabel(slot));
            cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".outer-whitespace";
            return true;
        }

        if (slot == IniTextSlot.Key)
        {
            if (text.Contains('=') || text.Contains('[') || text.Contains(']'))
            {
                message = "INI key must not contain '=', '[' or ']'. The file would not round-trip.";
                cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".key-delimiter";
                return true;
            }

            if (text[0] == ';')
            {
                message = "INI key must not start with ';'. The file would not round-trip.";
                cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".key-comment";
                return true;
            }
        }
        else if (slot == IniTextSlot.SectionName && text.Contains(']'))
        {
            message = "INI section name must not contain ']'. The file would not round-trip.";
            cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".section-delimiter";
            return true;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (character > '\u001F')
                continue;

            if (character == '\t' && slot == IniTextSlot.Value)
                continue;

            message = string.Format(
                CultureInfo.InvariantCulture,
                "INI {0} contains control character U+{1:X4}. A tab is allowed only inside a value; other C0 controls are not allowed. The file would not round-trip.",
                SlotLabel(slot),
                (int)character);
            cause = ValidationIssueCodes.IniTextNotRoundTrippable + ".control-character";
            return true;
        }

        message = string.Empty;
        return false;
    }

    private static void ApplyFile(ICanOpenFileModel model, bool includeDcfFields, List<ValidationIssue> issues)
    {
        ApplyFileInfo(model.FileInfo, includeDcfFields, issues);
        ApplyDeviceInfo(model.DeviceInfo, issues);
        ApplyDictionary(model.ObjectDictionary, includeDcfFields, issues);
        ApplyComments(model.Comments, issues);
        ApplyModules(model.SupportedModules, issues);
        ApplyDynamicChannels(model.DynamicChannels, issues);
        ApplyTools(model.Tools, issues);
        ApplyAdditionalSections(
            model.AdditionalSections,
            issues,
            model.ObjectDictionary,
            (model as DeviceConfigurationFile)?.DeviceCommissioning,
            model.AdditionalSections.Count == 0 ? null : TryCollectGeneratedSectionHeaders(model));
    }

    /// <summary>
    /// The section headers the EDS/DCF writer generates for <paramref name="model"/>; it skips an
    /// additional section with one of these names. <see langword="null"/> when the writer rejects
    /// the generated part: the write fails anyway, and every additional section is checked.
    /// </summary>
    private static HashSet<string>? TryCollectGeneratedSectionHeaders(ICanOpenFileModel model)
    {
        try
        {
            return model is DeviceConfigurationFile dcf
                ? DcfWriter.CollectGeneratedSectionHeaders(dcf)
                : EdsWriter.CollectGeneratedSectionHeaders((ElectronicDataSheet)model);
        }
        catch (Exceptions.WriteException)
        {
            return null;
        }
    }

    private static void ApplyFileInfo(EdsFileInfo fileInfo, bool includeLastEds, List<ValidationIssue> issues)
    {
        Check(fileInfo.FileName, IniTextSlot.Value, "FileInfo.FileName", issues);
        Check(fileInfo.EdsVersion, IniTextSlot.Value, "FileInfo.EdsVersion", issues);
        Check(fileInfo.Description, IniTextSlot.Value, "FileInfo.Description", issues);
        Check(fileInfo.CreationTime, IniTextSlot.Value, "FileInfo.CreationTime", issues);
        CheckFileTime(fileInfo.CreationTime, "FileInfo.CreationTime", issues);
        Check(fileInfo.CreationDate, IniTextSlot.Value, "FileInfo.CreationDate", issues);
        Check(fileInfo.CreatedBy, IniTextSlot.Value, "FileInfo.CreatedBy", issues);
        Check(fileInfo.ModificationTime, IniTextSlot.Value, "FileInfo.ModificationTime", issues);
        CheckFileTime(fileInfo.ModificationTime, "FileInfo.ModificationTime", issues);
        Check(fileInfo.ModificationDate, IniTextSlot.Value, "FileInfo.ModificationDate", issues);
        Check(fileInfo.ModifiedBy, IniTextSlot.Value, "FileInfo.ModifiedBy", issues);
        if (includeLastEds)
            CheckIfPresent(fileInfo.LastEds, IniTextSlot.Value, "FileInfo.LastEds", issues);

        ApplyRemaining(
            fileInfo.RemainingEntries,
            includeLastEds
                ? key => SectionEntryKeys.IsWrittenDcfFileInfoKey(key, fileInfo.LastEds)
                : SectionEntryKeys.IsEdsFileInfoKey,
            "FileInfo",
            issues);
    }

    // CiA 306-1 v1.4.0 § 6.4 Table 1: CreationTime and ModificationTime are "hh:mm(AM|PM)". An
    // xsd:time read from an XDD/XDC is converted by the writer; anything else is written unchanged.
    // Not in CanOpenModelValidator or the writer: XDD/XDC accept xsd:time, and the writer cannot
    // tell a validated write from a plain one.
    private static void CheckFileTime(string value, string path, List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value) || XddFormatHelper.TryConvertFileTimeToEds(value, out _))
            return;

        issues.Add(new ValidationIssue(
            path,
            string.Format(
                CultureInfo.InvariantCulture,
                "{0} '{1}' is neither hh:mm(AM|PM) nor an xsd:time that converts to it (CiA 306-1 § 6.4). It is written unchanged.",
                path,
                value),
            ValidationIssueCodes.IniFileTimeInvalid));
    }

    private static void CheckXddOnlyBaudRate(bool flagged, string path, string spelling, List<ValidationIssue> issues)
    {
        if (!flagged)
            return;

        issues.Add(new ValidationIssue(
            path,
            string.Format(
                CultureInfo.InvariantCulture,
                "'{0}' can only be written to XDD/XDC. EDS and DCF have no key for it (CiA 306-1 § 6.5 Table 2), so it is omitted.",
                spelling),
            ValidationIssueCodes.IniBaudRateNotRepresentable));
    }

    private static void ApplyDeviceInfo(DeviceInfo deviceInfo, List<ValidationIssue> issues)
    {
        Check(deviceInfo.VendorName, IniTextSlot.Value, "DeviceInfo.VendorName", issues);
        Check(deviceInfo.ProductName, IniTextSlot.Value, "DeviceInfo.ProductName", issues);
        Check(deviceInfo.OrderCode, IniTextSlot.Value, "DeviceInfo.OrderCode", issues);
        CheckXddOnlyBaudRate(
            deviceInfo.SupportedBaudRates.BaudRate100,
            "DeviceInfo.SupportedBaudRates.BaudRate100",
            "100 Kbps",
            issues);
        CheckXddOnlyBaudRate(
            deviceInfo.SupportedBaudRates.AutoBaudRate,
            "DeviceInfo.SupportedBaudRates.AutoBaudRate",
            "auto-baudRate",
            issues);
        ApplyRemaining(deviceInfo.RemainingEntries, SectionEntryKeys.IsDeviceInfoKey, "DeviceInfo", issues);
    }

    private static void ApplyCommissioning(DeviceCommissioning commissioning, List<ValidationIssue> issues)
    {
        if (!DeviceCommissioningSemantics.IsWrittenToDcf(commissioning))
            return;

        // Kept entries alone can require [DeviceComissioning] (same emission rule as the DCF
        // writer). The commissioning data is then omitted, so NodeId is 0, which the DCF writer
        // rejects. CanOpenModelValidator accepts NodeId 0 for omitted commissioning because it
        // also serves XDC, which does not write these entries.
        if (DeviceCommissioningSemantics.IsOmitted(commissioning))
        {
            issues.Add(new ValidationIssue(
                "DeviceCommissioning.NodeId",
                "Node-ID 0 is outside the CANopen range " + CanOpenNodeId.RangeDescription
                + ". The kept DeviceCommissioning.RemainingEntries require the [DeviceComissioning] section."));
        }

        Check(commissioning.NodeName, IniTextSlot.Value, "DeviceCommissioning.NodeName", issues);
        CheckIfPresent(commissioning.NodeRefd, IniTextSlot.Value, "DeviceCommissioning.NodeRefd", issues);
        Check(commissioning.NetworkName, IniTextSlot.Value, "DeviceCommissioning.NetworkName", issues);
        CheckIfPresent(commissioning.NetRefd, IniTextSlot.Value, "DeviceCommissioning.NetRefd", issues);
        ApplyRemaining(
            commissioning.RemainingEntries,
            SectionEntryKeys.IsDeviceCommissioningKey,
            "DeviceCommissioning",
            issues);
    }

    private static void ApplyDictionary(ObjectDictionary dictionary, bool includeDcfFields, List<ValidationIssue> issues)
    {
        foreach (var entry in dictionary.Objects)
        {
            var objectPath = string.Format(
                CultureInfo.InvariantCulture,
                "ObjectDictionary.Objects[0x{0:X4}]",
                entry.Key);
            ApplyObjectTypeSubObjects(entry.Value, objectPath, issues);
            ApplyObject(entry.Value, includeDcfFields, objectPath, issues);
        }
    }

    /// <summary>
    /// CiA 306-1 Table 7 does not support <c>SubNumber</c> (or <c>CompactSubObj</c>) for VAR,
    /// DEFTYPE, and DOMAIN. An unvalidated write still emits <c>SubNumber</c> for such an object
    /// with sub-objects or preserves reader-expanded compact storage so nothing is lost; a validated
    /// write rejects it (decision E10). CiA 311
    /// does not tie sub-objects to the object type, so this is an INI rule, not a
    /// <see cref="CanOpenModelValidator"/> rule.
    /// </summary>
    private static void ApplyObjectTypeSubObjects(CanOpenObject obj, string objectPath, List<ValidationIssue> issues)
    {
        if ((obj.SubObjects.Count == 0 && Writers.IniWriterBase.GetCompactMaxSubIndex(obj) == 0)
            || ObjectTypeKeyMatrix.AllowsSubObjects(obj.ObjectType))
            return;

        issues.Add(new ValidationIssue(
            objectPath + ".SubObjects",
            string.Format(
                CultureInfo.InvariantCulture,
                "ObjectType 0x{0:X} has no sub-indexes in EDS/DCF (CiA 306-1 Table 7: SubNumber or CompactSubObj not supported). The written sub-object storage violates the specification.",
                obj.ObjectType),
            ValidationIssueCodes.IniSubObjectsNotSupported));
    }

    /// <summary>
    /// Checks the text fields the writer emits. Object-dictionary entries are written without
    /// the CiA 306-1 Table 7 "n" keys (<see cref="Writers.IniWriterBase.IsObjectKeyWritten"/>), so
    /// those keys are not checked; module fixed objects are written with the matrix as well.
    /// </summary>
    private static void ApplyObject(
        CanOpenObject obj,
        bool includeDcfFields,
        string objectPath,
        List<ValidationIssue> issues)
    {
        Check(obj.ParameterName, IniTextSlot.Value, objectPath + ".ParameterName", issues);
        CheckObjFlags(obj.ObjFlags, objectPath + ".ObjFlags", issues);
        if (Writers.IniWriterBase.IsObjectKeyWritten(obj, "DefaultValue"))
            CheckIfPresent(obj.DefaultValue, IniTextSlot.Value, objectPath + ".DefaultValue", issues);
        if (Writers.IniWriterBase.IsObjectKeyWritten(obj, "LowLimit"))
            CheckIfPresent(obj.LowLimit, IniTextSlot.Value, objectPath + ".LowLimit", issues);
        if (Writers.IniWriterBase.IsObjectKeyWritten(obj, "HighLimit"))
            CheckIfPresent(obj.HighLimit, IniTextSlot.Value, objectPath + ".HighLimit", issues);
        CheckIfPresent(obj.InvertedSrad, IniTextSlot.Value, objectPath + ".InvertedSrad", issues);
        if (includeDcfFields)
        {
            CheckIfPresent(obj.ParameterValue, IniTextSlot.Value, objectPath + ".ParameterValue", issues);
            CheckIfPresent(obj.Denotation, IniTextSlot.Value, objectPath + ".Denotation", issues);
            CheckIfPresent(obj.ParamRefd, IniTextSlot.Value, objectPath + ".ParamRefd", issues);
            CheckIfPresent(obj.UploadFile, IniTextSlot.Value, objectPath + ".UploadFile", issues);
            CheckIfPresent(obj.DownloadFile, IniTextSlot.Value, objectPath + ".DownloadFile", issues);
            CheckMaxLength(obj.ParamRefd, MaxParamRefdLength, objectPath + ".ParamRefd", "ParamRefd", "Table 11", issues);
            CheckMaxLength(obj.UploadFile, MaxUploadFileLength, objectPath + ".UploadFile", "UploadFile", "Table 10", issues);
            CheckMaxLength(obj.DownloadFile, MaxDownloadFileLength, objectPath + ".DownloadFile", "DownloadFile", "Table 10", issues);
        }

        ApplyRemaining(
            obj.RemainingEntries,
            includeDcfFields ? SectionEntryKeys.IsDcfObjectKey : SectionEntryKeys.IsEdsObjectKey,
            objectPath,
            issues);

        foreach (var subEntry in obj.SubObjects)
        {
            var subPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.SubObjects[0x{1:X2}]",
                objectPath,
                subEntry.Key);
            ApplySubObject(subEntry.Value, includeDcfFields, subPath, issues);
        }
    }

    private static void ApplySubObject(
        CanOpenSubObject subObj,
        bool includeDcfFields,
        string subPath,
        List<ValidationIssue> issues)
    {
        Check(subObj.ParameterName, IniTextSlot.Value, subPath + ".ParameterName", issues);
        CheckObjFlags(subObj.ObjFlags, subPath + ".ObjFlags", issues);
        if (Writers.IniWriterBase.IsSubObjectKeyWritten(subObj, "DefaultValue"))
            CheckIfPresent(subObj.DefaultValue, IniTextSlot.Value, subPath + ".DefaultValue", issues);
        if (Writers.IniWriterBase.IsSubObjectKeyWritten(subObj, "LowLimit"))
            CheckIfPresent(subObj.LowLimit, IniTextSlot.Value, subPath + ".LowLimit", issues);
        if (Writers.IniWriterBase.IsSubObjectKeyWritten(subObj, "HighLimit"))
            CheckIfPresent(subObj.HighLimit, IniTextSlot.Value, subPath + ".HighLimit", issues);
        CheckIfPresent(subObj.InvertedSrad, IniTextSlot.Value, subPath + ".InvertedSrad", issues);
        if (includeDcfFields)
        {
            CheckIfPresent(subObj.ParameterValue, IniTextSlot.Value, subPath + ".ParameterValue", issues);
            CheckIfPresent(subObj.Denotation, IniTextSlot.Value, subPath + ".Denotation", issues);
            CheckIfPresent(subObj.ParamRefd, IniTextSlot.Value, subPath + ".ParamRefd", issues);
            CheckMaxLength(subObj.ParamRefd, MaxParamRefdLength, subPath + ".ParamRefd", "ParamRefd", "Table 11", issues);
        }

        Func<string, bool> isDedicatedKey = includeDcfFields ? SectionEntryKeys.IsDcfSubObjectKey : SectionEntryKeys.IsEdsSubObjectKey;
        ApplyRemaining(
            subObj.RemainingEntries,
            key => isDedicatedKey(key) ||
                   !Writers.IniWriterBase.IsSubObjectKeyWritten(subObj, key),
            subPath,
            issues);
    }

    private static void ApplyRemaining(
        OrderedStringDictionary entries,
        Func<string, bool> isDedicatedKey,
        string ownerPath,
        List<ValidationIssue> issues)
    {
        foreach (var entry in entries)
        {
            if (isDedicatedKey(entry.Key))
                continue;

            var path = ownerPath + ".RemainingEntries[" + entry.Key + "]";
            Check(entry.Key, IniTextSlot.Key, path, issues);
            Check(entry.Value, IniTextSlot.Value, path, issues);
        }
    }

    private static void ApplyComments(Comments? comments, List<ValidationIssue> issues)
    {
        ApplyCommentLines(comments, "Comments", MaxCommentLineLength, "Table 9", issues);
        if (comments == null)
            return;

        // The writer emits Lines as the highest line number, so a gap would leave a Line<n> missing
        // inside Lines. A legacy Line<n> kept in RemainingEntries also fills its gap.
        foreach (var number in comments.CommentLines.Keys.Where(key => key < 1).OrderBy(key => key))
        {
            issues.Add(new ValidationIssue(
                "Comments.CommentLines",
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Comment line number {0} is below 1. Line numbers start at 1 (CiA 306-1 Table 9); the line would not be read back.",
                    number)));
        }

        foreach (var number in comments.CommentLines.Keys.Where(key => key > ushort.MaxValue).OrderBy(key => key))
        {
            issues.Add(new ValidationIssue(
                "Comments.CommentLines",
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Comment line number {0} is above 65535, the largest value of Lines (Unsigned16). The line would not be read back.",
                    number)));
        }

        if (comments.TryFindMissingLine(out var missing))
        {
            issues.Add(new ValidationIssue(
                "Comments.CommentLines",
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Comment line {0} is missing between line 1 and line {1}. The line numbers must be contiguous from 1, because Lines counts them (CiA 306-1 Table 9).",
                    missing,
                    comments.WrittenLineCount())));
        }
    }

    private static void ApplyCommentLines(
        Comments? comments,
        string path,
        int maxLineLength,
        string table,
        List<ValidationIssue> issues)
    {
        if (comments == null)
            return;

        ApplyRemaining(
            comments.RemainingEntries,
            key => SectionEntryKeys.IsGeneratedCommentsKey(key, comments.CommentLines.Keys),
            path,
            issues);

        // A preserved Line<n> is emitted unchanged (kept empty line, or a line above Lines).
        foreach (var entry in comments.RemainingEntries)
        {
            if (!SectionEntryKeys.IsGeneratedCommentsKey(entry.Key, comments.CommentLines.Keys)
                && entry.Key.StartsWith("Line", StringComparison.OrdinalIgnoreCase)
                && SectionEntryKeys.TryParseEntryNumber(entry.Key[4..], out _))
            {
                CheckMaxLength(
                    entry.Value,
                    maxLineLength,
                    path + ".RemainingEntries[" + entry.Key + "]",
                    "Comment line",
                    table,
                    issues);
            }
        }

        foreach (var line in comments.CommentLines)
        {
            var linePath = string.Format(CultureInfo.InvariantCulture, "{0}.CommentLines[{1}]", path, line.Key);
            Check(line.Value, IniTextSlot.Value, linePath, issues);
            CheckMaxLength(line.Value, maxLineLength, linePath, "Comment line", table, issues);
        }
    }

    private static void ApplyModules(List<ModuleInfo> modules, List<ValidationIssue> issues)
    {
        for (var i = 0; i < modules.Count; i++)
        {
            var module = modules[i];
            var path = string.Format(CultureInfo.InvariantCulture, "SupportedModules[{0}]", i);
            Check(module.ProductName, IniTextSlot.Value, path + ".ProductName", issues);
            Check(module.OrderCode, IniTextSlot.Value, path + ".OrderCode", issues);
            ApplyCommentLines(module.Comments, path + ".Comments", MaxModuleCommentLineLength, "Table 15", issues);

            foreach (var entry in module.FixedObjectDefinitions)
            {
                var objectPath = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}.FixedObjectDefinitions[0x{1:X4}]",
                    path,
                    entry.Key);
                // WriteModuleFixedObject emits DCF value fields and filters remaining
                // entries with the DCF key set for both EDS and DCF. It applies CiA 306-1
                // Table 7 like the object writer, including decision E10.
                ApplyObjectTypeSubObjects(entry.Value, objectPath, issues);
                ApplyObject(entry.Value, includeDcfFields: true, objectPath, issues);
            }

            foreach (var entry in module.SubExtensionDefinitions)
            {
                var extensionPath = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}.SubExtensionDefinitions[0x{1:X4}]",
                    path,
                    entry.Key);
                var extension = entry.Value;
                Check(extension.ParameterName, IniTextSlot.Value, extensionPath + ".ParameterName", issues);
                CheckObjFlags(extension.ObjFlags, extensionPath + ".ObjFlags", issues);
                if (Writers.IniWriterBase.IsSubExtensionKeyWritten(extension, "DefaultValue"))
                    CheckIfPresent(extension.DefaultValue, IniTextSlot.Value, extensionPath + ".DefaultValue", issues);
                if (Writers.IniWriterBase.IsSubExtensionKeyWritten(extension, "LowLimit"))
                    CheckIfPresent(extension.LowLimit, IniTextSlot.Value, extensionPath + ".LowLimit", issues);
                if (Writers.IniWriterBase.IsSubExtensionKeyWritten(extension, "HighLimit"))
                    CheckIfPresent(extension.HighLimit, IniTextSlot.Value, extensionPath + ".HighLimit", issues);
                Check(extension.Count, IniTextSlot.Value, extensionPath + ".Count", issues);
            }
        }
    }

    private static void ApplyDynamicChannels(DynamicChannels? dynamicChannels, List<ValidationIssue> issues)
    {
        if (dynamicChannels == null)
            return;

        ApplyRemaining(
            dynamicChannels.RemainingEntries,
            key => SectionEntryKeys.IsDynamicChannelsKey(key, dynamicChannels.Segments.Count),
            "DynamicChannels",
            issues);

        for (var i = 0; i < dynamicChannels.Segments.Count; i++)
        {
            Check(
                dynamicChannels.Segments[i].Range,
                IniTextSlot.Value,
                string.Format(CultureInfo.InvariantCulture, "DynamicChannels.Segments[{0}].Range", i),
                issues);
        }
    }

    private static void ApplyTools(List<ToolInfo> tools, List<ValidationIssue> issues)
    {
        for (var i = 0; i < tools.Count; i++)
        {
            var path = string.Format(CultureInfo.InvariantCulture, "Tools[{0}]", i);
            Check(tools[i].Name, IniTextSlot.Value, path + ".Name", issues);
            Check(tools[i].Command, IniTextSlot.Value, path + ".Command", issues);
            ApplyRemaining(tools[i].RemainingEntries, SectionEntryKeys.IsToolKey, path, issues);
        }
    }

    /// <summary>
    /// Checks the kept entries of <c>SectionRemainingEntries</c> that the writer outputs. The
    /// filter comes from <see cref="Writers.IniWriterBase.TryGetWrittenSectionFilter"/>: a
    /// section the writer does not emit (for example of a removed module) and a kept key the
    /// writer generates itself (for example slot <c>1</c> of a non-empty object list) are not
    /// written and therefore not checked. Only keys and values are checked; the writer emits
    /// the canonical section name.
    /// </summary>
    /// <summary>
    /// Opt-in rule <see cref="CanOpenValidationOptions.CheckObjectListEntries"/>: reports every
    /// numbered entry of an object list kept in <c>SectionRemainingEntries</c>. The writer emits it
    /// after the generated list, above <c>SupportedObjects</c>, unless a generated entry with the
    /// same number replaces it.
    /// </summary>
    internal static void ApplyKeptObjectListEntries(
        ICanOpenFileModel model,
        List<ValidationIssue> issues,
        CancellationToken cancellationToken)
    {
        var objectDictionary = model.ObjectDictionary;
        ApplyKeptObjectListEntries(model, "MandatoryObjects", objectDictionary.MandatoryObjects.Count, issues, cancellationToken);
        ApplyKeptObjectListEntries(model, "OptionalObjects", objectDictionary.OptionalObjects.Count, issues, cancellationToken);
        ApplyKeptObjectListEntries(model, "ManufacturerObjects", objectDictionary.ManufacturerObjects.Count, issues, cancellationToken);
    }

    private static void ApplyKeptObjectListEntries(
        ICanOpenFileModel model,
        string listName,
        int writtenCount,
        List<ValidationIssue> issues,
        CancellationToken cancellationToken)
    {
        // A null store is "nothing kept"; the writer treats it the same way.
        if (!model.SectionRemainingEntries.TryGetValue(listName, out var kept) || kept == null)
            return;

        foreach (var entry in kept)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!SectionEntryKeys.TryParseEntryNumber(entry.Key, out var number))
                continue;

            var message = number > writtenCount
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    "Kept entry {0} of [{1}] is written above SupportedObjects={2} (CiA 306-1 Table 5).",
                    number,
                    listName,
                    writtenCount)
                : string.Format(
                    CultureInfo.InvariantCulture,
                    "Kept entry {0} of [{1}] ('{2}') is replaced by the generated entry {0} (SupportedObjects={3}) and not written.",
                    number,
                    listName,
                    entry.Value,
                    writtenCount);
            issues.Add(new ValidationIssue(
                "SectionRemainingEntries[" + listName + "][" + entry.Key + "]",
                message,
                ValidationIssueCodes.IniObjectListExtraEntry));
        }
    }

    private static void ApplySectionRemainingEntries(ICanOpenFileModel model, List<ValidationIssue> issues)
    {
        foreach (var section in model.SectionRemainingEntries)
        {
            if (section.Value == null
                || !Writers.IniWriterBase.TryGetWrittenSectionFilter(model, section.Key, out var isSuppressedKey))
            {
                continue;
            }

            foreach (var entry in section.Value)
            {
                if (isSuppressedKey(entry.Key))
                    continue;

                var path = "SectionRemainingEntries[" + section.Key + "][" + entry.Key + "]";
                Check(entry.Key, IniTextSlot.Key, path, issues);
                Check(entry.Value, IniTextSlot.Value, path, issues);
            }
        }
    }

    private static void ApplyAdditionalSections(
        Dictionary<string, Dictionary<string, string>> sections,
        List<ValidationIssue> issues,
        ObjectDictionary? objectDictionary = null,
        DeviceCommissioning? commissioning = null,
        HashSet<string>? generatedHeaders = null)
    {
        foreach (var section in sections)
        {
            // The EDS/DCF writer skips an additional section whose header it already generated.
            if (generatedHeaders != null && IniWriterBase.IsGeneratedSection(generatedHeaders, section.Key))
                continue;

            // The DCF writer drops this entry in favour of the generated section.
            if (commissioning != null
                && DeviceCommissioningSemantics.IsDiscardedAdditionalSection(section.Key, commissioning))
            {
                continue;
            }

            // EdsWriter and DcfWriter drop a stale [xxxxObjectLinks] section when that
            // object already exists and emit ObjectLinks from the object instead.
            if (objectDictionary != null
                && ObjectLinksSectionHelper.IsObjectLinksSectionForExistingObject(section.Key, objectDictionary))
            {
                continue;
            }

            var sectionPath = "AdditionalSections[" + section.Key + "]";
            Check(section.Key, IniTextSlot.SectionName, sectionPath, issues);
            if (section.Value == null)
                continue;

            foreach (var entry in section.Value)
            {
                var path = sectionPath + "." + entry.Key;
                Check(entry.Key, IniTextSlot.Key, path, issues);
                Check(entry.Value, IniTextSlot.Value, path, issues);
            }
        }
    }

    private static void ApplyProject(NodelistProject project, List<ValidationIssue> issues)
    {
        for (var i = 0; i < project.Networks.Count; i++)
        {
            var network = project.Networks[i];
            var path = string.Format(CultureInfo.InvariantCulture, "Networks[{0}]", i);
            CheckIfPresent(network.NetName, IniTextSlot.Value, path + ".NetName", issues);
            CheckIfPresent(network.NetRefd, IniTextSlot.Value, path + ".NetRefd", issues);
            CheckIfPresent(network.EdsBaseName, IniTextSlot.Value, path + ".EdsBaseName", issues);
            ApplyRemaining(
                network.RemainingEntries,
                key => SectionEntryKeys.IsWrittenTopologyKey(network, key),
                path,
                issues);

            foreach (var nodeEntry in network.Nodes)
            {
                var nodePath = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}.Nodes[{1}]",
                    path,
                    nodeEntry.Key);
                var node = nodeEntry.Value;
                CheckIfPresent(node.Name, IniTextSlot.Value, nodePath + ".Name", issues);
                CheckIfPresent(node.Refd, IniTextSlot.Value, nodePath + ".Refd", issues);
                CheckIfPresent(node.DcfFileName, IniTextSlot.Value, nodePath + ".DcfFileName", issues);
            }
        }

        ApplyAdditionalSections(project.AdditionalSections, issues);
    }

    private static void Check(string? text, IniTextSlot slot, string path, List<ValidationIssue> issues)
    {
        if (!TryReject(text, slot, out var message, out var cause))
            return;

        issues.Add(new ValidationIssue(path, message, ValidationIssueCodes.IniTextNotRoundTrippable) { Cause = cause });
    }

    /// <summary>
    /// CiA 306-1 Table 8 reserves <c>ObjFlags</c> bits 2..31. CiA 311 defines bit 2, so the shared
    /// <see cref="CanOpenModelValidator"/> must not report it; this rule applies to EDS and DCF only.
    /// </summary>
    private static void CheckObjFlags(uint flags, string path, List<ValidationIssue> issues)
    {
        if ((flags & ~DefinedObjFlagsMask) == 0)
            return;

        issues.Add(new ValidationIssue(
            path,
            string.Format(
                CultureInfo.InvariantCulture,
                "ObjFlags 0x{0:X} sets reserved bits 2..31. CiA 306-1 Table 8 defines only bit 0 (refuse write on download) and bit 1 (refuse read on scan).",
                flags),
            ValidationIssueCodes.IniObjFlagsReservedBits));
    }

    /// <summary>
    /// CiA 306-1 limits the text of a few entries (comment lines, <c>ParamRefd</c>, <c>UploadFile</c>,
    /// <c>DownloadFile</c>). The limits describe what the INI writers emit, so they stay out of the shared
    /// <see cref="CanOpenModelValidator"/>: an XML comment or a DCF-only field of an XDD/XDC is not bound by them.
    /// </summary>
    private static void CheckMaxLength(
        string? text,
        int maxLength,
        string path,
        string name,
        string table,
        List<ValidationIssue> issues)
    {
        if (text == null || text.Length <= maxLength)
            return;

        issues.Add(new ValidationIssue(
            path,
            string.Format(
                CultureInfo.InvariantCulture,
                "{0} has {1} characters; CiA 306-1 {2} allows at most {3}.",
                name,
                text.Length,
                table,
                maxLength),
            ValidationIssueCodes.IniValueTooLong));
    }

    private static void CheckIfPresent(string? text, IniTextSlot slot, string path, List<ValidationIssue> issues)
    {
        if (string.IsNullOrEmpty(text))
            return;

        Check(text, slot, path, issues);
    }

    private static string EmptyMessage(IniTextSlot slot)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "INI {0} must not be empty. The file would not round-trip.",
            SlotLabel(slot));
    }

    private static string SlotLabel(IniTextSlot slot) => slot switch
    {
        IniTextSlot.SectionName => "section name",
        IniTextSlot.Key => "key",
        _ => "value"
    };
}
