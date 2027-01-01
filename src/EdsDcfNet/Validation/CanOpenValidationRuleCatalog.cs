namespace EdsDcfNet.Validation;

using System.Diagnostics.CodeAnalysis;
using EdsDcfNet.Diagnostics;

/// <summary>
/// Lists INI rules and CANopen FD model diagnostics, with its default severity,
/// a short title and the CiA reference it follows.
/// </summary>
/// <remarks>
/// Besides the raw-source rules, the catalog lists the EDS/DCF and XDD/XDC reader codes
/// (<see cref="ParseDiagnosticCodes"/>) and the <c>LIB</c> fallback codes that
/// <see cref="CanOpenIniValidationOptions.IncludeReaderDiagnostics"/> and
/// <see cref="CanOpenIniValidationOptions.IncludeModelValidation"/> report.
/// </remarks>
public static class CanOpenValidationRuleCatalog
{
    private const IniValidationSeverity Error = IniValidationSeverity.Error;
    private const IniValidationSeverity Warning = IniValidationSeverity.Warning;

    private const string FileFormat = "CiA 306-1 clause 6.2";
    private const string Formula = "CiA 306-1 clause 6.3";
    private const string ObjectKeys = "CiA 306-1 Table 7";
    private const string ObjectLists = "CiA 306-1 Table 4";
    private const string ObjectListEntries = "CiA 306-1 Table 5";
    private const string Commissioning = "CiA 306-1 Table 12";
    private const string Cia301 = "CiA 301";

    private static readonly ValidationRule[] Rules =
    {
        Rule("INI001", Error, "Malformed section header or line without Key=Value", FileFormat),
        Rule("INI002", Error, "Duplicate section, including two spellings of the same object or sub-index", FileFormat),
        Rule("INI003", Warning, "Duplicate key within a section", FileFormat),
        Rule("INI004", Error, "Entry outside of any section", FileFormat),

        Rule("OBJ001", Error, "ObjectType is not a number or not a CiA 306 object code", ObjectKeys),
        Rule("OBJ002", Error, "DataType is not a number", ObjectKeys),
        Rule("OBJ003", Error, "DataType is not a basic type or not defined by a DEFTYPE/DEFSTRUCT", ObjectKeys),
        Rule("OBJ004", Error, "DataType is missing", ObjectKeys),
        Rule("OBJ005", Error, "AccessType is missing or not ro/wo/rw/rwr/rww/const", ObjectKeys),
        Rule("OBJ006", Error, "SubNumber or CompactSubObj does not match the sub-index sections", "CiA 306-1 clause 6.6.3.2"),
        Rule("OBJ007", Error, "Sub-index 0 value does not match the highest defined sub-index", "CiA 306-1 Table 6"),
        Rule("OBJ008", Error, "Sub-index section without parent object section", null),
        Rule("OBJ009", Error, "SubNumber/CompactSubObj is not UNSIGNED8 or PDOMapping is not 0/1", ObjectKeys),
        Rule("OBJ010", Error, "ParameterName is missing or longer than 241 characters", ObjectKeys),
        Rule("OBJ011", Error, "Zero-padded section name that the reader does not probe", null),

        Rule("VAL001", Error, "Value is invalid or out of range for the data type", ObjectKeys),
        Rule("VAL002", Error, "LowLimit is greater than HighLimit", ObjectKeys),
        Rule("VAL003", Error, "DefaultValue is outside LowLimit..HighLimit", ObjectKeys),
        Rule("VAL004", Error, "ParameterValue is outside LowLimit..HighLimit", ObjectKeys),
        Rule("VAL005", Warning, "Leading zero makes the value an octal literal", ObjectKeys),
        Rule("VAL006", Warning, "Limits on a non-numeric data type", ObjectKeys),
        Rule("VAL007", Warning, "Hex literal for REAL32/REAL64", ObjectKeys),
        Rule("VAL008", Error, "DCF compact value entry that the reader discards", null),

        Rule("FRM001", Error, "Invalid $NODEID formula or operand", Formula),
        Rule("FRM002", Error, "$NODEID is not at the beginning of the formula", Formula),
        Rule("FRM003", Error, "$NODEID formula on a non-integer data type", Formula),
        Rule("FRM004", Error, "Formula result out of range", Formula),
        Rule("FRM005", Warning, "Subtraction in a $NODEID formula is not CiA 306 syntax", Formula),
        Rule("FRM006", Warning, "Factor in a $NODEID formula is not CiA 306 syntax", Formula),

        Rule("STD001", Error, "Well-known CiA 301 entry has the wrong DataType", Cia301),

        Rule("PRF001", Warning, "Required device-profile object or sub-index is missing", "CiA 312-2 v1.0.0 clauses 4, 5.2.1–5.2.5; CiA 401-1 v3.1.0 clause 6.2; CiA 402-2 v5.0.0 mode-dependent objects; CiA 402-3 v5.0.0 clause 6.2; CiA 404-1 v2.1.0 clause 9, 404-2 v2.0.0 clause 4, CiA 406-B v1.1.0 Annex A, 406-C/F v1.1.0 clause 7; CiA 408 v2.2.0 clauses 8.6, 9 (covered core/process objects); CiA 410-B v1.1.0 Annex A, 410-C/F v1.1.0 clause 6; CiA 450 v1.0.1 clauses 9–14"),
        Rule("PRF002", Warning, "Device-profile object attribute or listing is incorrect", "CiA 312-2 v1.0.0 Tables 2–19; CiA 401-1 v3.1.0 clause 6.2; CiA 402-2 v5.0.0 drive objects; CiA 402-3 v5.0.0 clause 6.2; CiA 404 v1.2.0 clause 6.3, 404-1 v2.1.0 clauses 8–9, 404-2 v2.0.0 clause 4, CiA 406 v4.1.0 clauses 7–8, 406-B/C/F v1.1.0 clause 6 and Annex A; CiA 408 v2.2.0 clauses 8.4–8.6, 9 (covered mappings and core/process objects); CiA 410 v1.3.0 clauses 6–7, 410-B/C/F v1.1.0 clause 6 and Annex A; CiA 450 v1.0.1 clauses 10–14"),
        Rule("PRF003", Warning, "Device-profile declarations or related channel counts disagree", "CiA 401-1 v3.1.0 clauses 6.2, 8.6, 8.7; CiA 402-2 v5.0.0 Tables 54, 59, 379; CiA 402-3 v5.0.0 Tables 1, 2; CiA 404-1 v2.1.0 Tables 1, 3, 5 and clause 9, 404-2 v2.0.0 Table 35, CiA 406-B v1.1.0 clause 6, 406-C/F v1.1.0 Table 2; CiA 408 v2.2.0 Tables 53, 56, 79, 82, 93; CiA 410-B v1.1.0 clause 6, 410-C/F v1.1.0 Table 2; CiA 450 v1.0.1 clauses 4, 10–14; static coherence checks"),
        Rule("PRF004", Warning, "Device profile is unresolved or has no implemented rule set", null),

        Rule("LST001", Error, "SupportedObjects is missing or does not match the number of entries", ObjectListEntries),
        Rule("LST002", Error, "Object list references a missing section", ObjectLists),
        Rule("LST003", Error, "Object section is not listed in any object list", ObjectLists),
        Rule("LST004", Error, "Object is listed more than once", ObjectLists),
        Rule("LST005", Error, "Mandatory object 1000h/1001h/1018h is missing or in the wrong list", ObjectLists),
        Rule("LST006", Error, "Invalid object list entry", ObjectListEntries),
        Rule("LST007", Warning, "Object is listed in the wrong object list", ObjectLists),

        Rule("PDO001", Error, "PDO mapping references a missing object or an invalid dummy type", Cia301),
        Rule("PDO002", Error, "Mapped object is not PDO-mappable or has the wrong access direction", Cia301),
        Rule("PDO003", Error, "Mapping length does not match the mapped data type", Cia301),
        Rule("PDO004", Error, "PDO maps more than 64 bits", Cia301),
        Rule("PDO005", Warning, "Object is mapped more than once in the same PDO", null),

        Rule("COB001", Error, "CAN-ID of a COB-ID needs more than 11 bits, but bit 29 is not set", Cia301),
        Rule("COB002", Warning, "COB-ID uses a CAN-ID that CiA 301 restricts", "CiA 301, restricted CAN-IDs"),
        Rule("COB003", Warning, "CAN-ID is used by two communication objects of the device", null),

        Rule("MND001", Error, "Mandatory section is missing", "CiA 306-1 Tables 1, 2, 4 and 12"),
        Rule("MND002", Warning, "Mandatory FileInfo/DeviceInfo/DeviceComissioning entry is missing or empty", "CiA 306-1 Tables 1, 2 and 12"),
        Rule("MND003", Error, "Entry value has the wrong type or format", "CiA 306-1 Tables 1, 2 and 12"),
        Rule("MND004", Warning, "No supported baud rate is set", "CiA 306-1 Table 2"),
        Rule("MND005", Error, "DeviceInfo disagrees with the object dictionary", "CiA 306-1 Table 2"),
        Rule("MND006", Warning, "Vendor-ID is 0", null),

        Rule("DCF001", Warning, "DCF without configured NodeID", Commissioning),
        Rule("DCF002", Error, "DCF NodeID is outside 1..127", Commissioning),
        Rule("DCF003", Warning, "DCF has both [DeviceComissioning] and [DeviceCommissioning]", Commissioning),

        Rule("REF001", Error, "Object or sub-index is not in the EDS the DCF is based on", null),
        Rule("REF002", Warning, "Objects or sub-indices of the EDS are missing in the DCF", null),
        Rule("REF003", Error, "ObjectType or DataType differs from the EDS", null),
        Rule("REF004", Warning, "AccessType or PDOMapping differs from the EDS", null),
        Rule("REF005", Warning, "DefaultValue, LowLimit or HighLimit differs from the EDS", null),
        Rule("REF006", Error, "ParameterValue is outside the limits of the EDS", null),
        Rule("REF007", Error, "The EDS describes another device", null),
        Rule("REF008", Warning, "The EDS describes another revision of the device", null),
        Rule("REF009", Error, "Baudrate is not supported according to the EDS", null),

        Rule(ValidationIssueCodes.FdMandatory, Error, "Missing mandatory FD object", "CiA 1301"),
        Rule(ValidationIssueCodes.FdType, Error, "Incorrect FD object or element type", "CiA 1301"),
        Rule(ValidationIssueCodes.FdLogicalDevice, Error, "Invalid logical device count, slot or function bits", "CiA 1301"),
        Rule(ValidationIssueCodes.FdReserved, Error, "Reserved FD object index or data type", "CiA 1301"),
        Rule(ValidationIssueCodes.FdAttribute, Error, "Missing or invalid FD XML attribute", "CiA 1311-1 Tables 15 and 16"),
        Rule(ValidationIssueCodes.FdValue, Error, "Invalid FD element value", "CiA 1301"),
        Rule(ValidationIssueCodes.FdPdoPair, Error, "Missing or malformed PDO record pair", "CiA 1301"),
        Rule(ValidationIssueCodes.FdPdoParameter, Error, "Invalid PDO communication parameter", "CiA 1301"),
        Rule(ValidationIssueCodes.FdMapping, Error, "Invalid mapping, payload size or PDO permission", "CiA 1301"),
        Rule(ValidationIssueCodes.FdBitrate, Error, "Missing or unsupported FD bitrate selection", "CiA 1311-1"),
        Rule(ValidationIssueCodes.FdChannel, Error, "Invalid network variable channel", "CiA 1311-1"),
        Rule(ValidationIssueCodes.FdProfile, Error, "Invalid CiA 401-F, 402-6, 406-F, 408-F, 410-F or 463-F device profile", "CiA 401-F; CiA 402-6; CiA 406-F; CiA 408-F; CiA 410-F; CiA 463-B; CiA 463-F"),
        Rule(ValidationIssueCodes.FdProfileUnsupported, Warning, "No FD checks for the declared profile or version", "CiA 1301"),
        Rule("LIB001", Warning, "Reader diagnostic without a code", null),
        Rule("LIB002", Error, "The EdsDcfNet reader aborted", null),
        Rule("LIB003", Error, "Model validation issue without a code", null),

        Rule(ParseDiagnosticCodes.IniDuplicateKey, Warning, "Reader: duplicate key, the last value is kept", null),
        Rule(ParseDiagnosticCodes.IniMalformedSectionHeader, Warning, "Reader: malformed section header is ignored with its keys", null),
        Rule(ParseDiagnosticCodes.IniMissingEquals, Warning, "Reader: line without Key=Value is ignored", null),
        Rule(ParseDiagnosticCodes.IniDuplicateSection, Warning, "Reader: repeated section is merged into the first one", null),
        Rule(ParseDiagnosticCodes.IniDecodedAsIso88591, Warning, "Reader: file is not valid UTF-8 and was decoded as ISO-8859-1", null),
        Rule(ParseDiagnosticCodes.InvalidEncodedBytes, Warning, "Reader: bytes are not valid in the requested encoding", null),
        Rule(ParseDiagnosticCodes.IniInvalidDummyUsageKey, Warning, "Reader: invalid DummyUsage key is ignored", null),
        Rule(ParseDiagnosticCodes.IniUnlistedObjectSection, Warning, "Reader: object section is not listed in an object list and is not loaded", ObjectLists),
        Rule(ParseDiagnosticCodes.IniUnlistedModuleSection, Warning, "Reader: module section of a module that is not parsed", null),
        Rule(ParseDiagnosticCodes.IniOrphanCompanionSection, Warning, "Reader: companion section of a listed object without object section", null),
        Rule(ParseDiagnosticCodes.IniOrphanSubObjectSection, Warning, "Reader: sub-index section is not loaded as a sub-object", null),
        Rule(ParseDiagnosticCodes.IniVersionMajorMinor, Warning, "Reader: FileVersion/FileRevision in major.minor form, the major part is used", null),
        Rule(ParseDiagnosticCodes.IniObjectKeyNotSupported, Warning, "Reader: key not supported for the ObjectType", ObjectKeys),
        Rule(ParseDiagnosticCodes.UnknownBooleanToken, Warning, "Reader: unknown boolean value", null),
        Rule(ParseDiagnosticCodes.UnknownAccessTypeToken, Warning, "Reader: unknown AccessType, read as ro", null),
        Rule(ParseDiagnosticCodes.InvalidObjectType, Warning, "Reader: malformed ObjectType, read as VAR", ObjectKeys),
        Rule(ParseDiagnosticCodes.InvalidDataType, Warning, "Reader: malformed DataType", ObjectKeys),
        Rule(ParseDiagnosticCodes.InvalidSubNumber, Warning, "Reader: malformed SubNumber is ignored", ObjectKeys),
        Rule(ParseDiagnosticCodes.InvalidCompactSubObj, Warning, "Reader: malformed CompactSubObj is ignored", ObjectKeys),
        Rule(ParseDiagnosticCodes.InvalidObjFlags, Warning, "Reader: malformed ObjFlags, read as 0", "CiA 306-1 Table 8"),
        Rule(ParseDiagnosticCodes.IniObjFlagsReservedBits, Warning, "Reader: ObjFlags sets reserved bits 2..31", "CiA 306-1 Table 8"),
        Rule(ParseDiagnosticCodes.IniObjectListCountMismatch, Warning, "Reader: SupportedObjects disagrees with the numbered entries", ObjectListEntries),
        Rule(ParseDiagnosticCodes.InvalidModuleObjExtend, Warning, "Reader: malformed module ObjExtend is ignored", null),
        Rule(ParseDiagnosticCodes.InvalidObjectListCount, Warning, "Reader: malformed object list count, read as 0", ObjectListEntries),
        Rule(ParseDiagnosticCodes.InvalidObjectIndex, Warning, "Reader: malformed object list index is skipped", ObjectListEntries),
        Rule(ParseDiagnosticCodes.InvalidDynamicChannelPpOffset, Warning, "Reader: malformed DynamicChannels PPOffset", null),
        Rule(ParseDiagnosticCodes.IniDuplicateDeviceCommissioning, Warning, "Reader: both [DeviceComissioning] and [DeviceCommissioning] are present", Commissioning),
        Rule(ParseDiagnosticCodes.InvalidNodeId, Warning, "Reader: malformed or out-of-range NodeID", Commissioning),
        Rule(ParseDiagnosticCodes.InvalidBaudrate, Warning, "Reader: malformed Baudrate, read as 250", Commissioning),
        Rule(ParseDiagnosticCodes.InvalidNetNumber, Warning, "Reader: malformed NetNumber, read as 0", Commissioning),
        Rule(ParseDiagnosticCodes.InvalidLssSerialNumber, Warning, "Reader: malformed LSS_SerialNumber is ignored", Commissioning),
        Rule(ParseDiagnosticCodes.InvalidDeviceInfoNumber, Warning, "Reader: malformed numeric DeviceInfo entry", "CiA 306-1 Table 2"),
        Rule(ParseDiagnosticCodes.InvalidDynamicChannelCount, Warning, "Reader: malformed DynamicChannels NrOfSeg, read as 0", null),
        Rule(ParseDiagnosticCodes.InvalidCommentLineCount, Warning, "Reader: malformed Comments Lines, read as 0", "CiA 306-1 Table 9"),
        Rule(ParseDiagnosticCodes.InvalidCompactListCount, Warning, "Reader: malformed NrOfEntries of a compact list", null),
        Rule(ParseDiagnosticCodes.InvalidToolCount, Warning, "Reader: malformed Tools Items, read as 0", null),
        Rule(ParseDiagnosticCodes.InvalidModuleCount, Warning, "Reader: malformed module NrOfEntries, read as 0", null),
        Rule(ParseDiagnosticCodes.InvalidModuleVersion, Warning, "Reader: malformed module ProductVersion/ProductRevision", "CiA 306-1 Table 14"),
        Rule(ParseDiagnosticCodes.XddDuplicateDeviceProfile, Warning, "XML reader: Duplicate device profile", null),
        Rule(ParseDiagnosticCodes.XddDuplicateCommNetProfile, Warning, "XML reader: Duplicate communication network profile", null),
        Rule(ParseDiagnosticCodes.XddFileVersionMajorMinor, Warning, "XML reader: File version uses major and minor components", null),
        Rule(ParseDiagnosticCodes.XddFileVersionNotNumeric, Warning, "XML reader: File version is not numeric", null),
        Rule(ParseDiagnosticCodes.XddMissingIndex, Warning, "XML reader: Missing object index", null),
        Rule(ParseDiagnosticCodes.XddMissingObjectType, Warning, "XML reader: Missing object type", null),
        Rule(ParseDiagnosticCodes.XddInvalidObjectType, Warning, "XML reader: Invalid object type", null),
        Rule(ParseDiagnosticCodes.XddUnknownAccessType, Warning, "XML reader: Unknown access type", null),
        Rule(ParseDiagnosticCodes.XddUnknownXmlBool, Warning, "XML reader: Unknown XML boolean", null),
        Rule(ParseDiagnosticCodes.XddUnknownBaudRate, Warning, "XML reader: Unknown baud rate", null),
        Rule(ParseDiagnosticCodes.XddInvalidNumericAttribute, Warning, "XML reader: Invalid numeric attribute", null),
        Rule(ParseDiagnosticCodes.XddObjFlagsOddHexLength, Warning, "XML reader: Odd number of object flag digits", null),
        Rule(ParseDiagnosticCodes.XddObjFlagsReservedBits, Warning, "XML reader: Reserved object flags set", null),
        Rule(ParseDiagnosticCodes.XddObjFlagsExceedsUInt32, Warning, "XML reader: Object flags exceed UInt32", null),
        Rule(ParseDiagnosticCodes.XddNetworkNumberExceedsUInt32, Warning, "XML reader: Network number exceeds UInt32", null),
        Rule(ParseDiagnosticCodes.XddInvalidDummyUsage, Warning, "XML reader: Invalid dummy usage", null),
        Rule(ParseDiagnosticCodes.XddUnresolvedUniqueIdRef, Warning, "XML reader: Unresolved unique ID reference", null),
        Rule(ParseDiagnosticCodes.XddUniqueIdRefNoAccess, Warning, "XML reader: Referenced parameter lacks access metadata", null),
        Rule(ParseDiagnosticCodes.XddUnresolvedIndirectUniqueIdRef, Warning, "XML reader: Unresolved indirect unique ID reference", null),
        Rule(ParseDiagnosticCodes.XddUnresolvedDataTypeIdRef, Warning, "XML reader: Unresolved data type ID reference", null),
        Rule(ParseDiagnosticCodes.XddAddressOffsetExceedsUInt32, Warning, "XML reader: Address offset exceeds UInt32", null),
        Rule(ParseDiagnosticCodes.XddFdEncodingOverride, Warning, "XML reader: Explicit FD encoding is not UTF-8", "CiA 1311-1 C.2"),
        Rule(ParseDiagnosticCodes.XddFdEncodingSignature, Warning, "XML reader: FD byte signature indicates a non-UTF-8 encoding", "CiA 1311-1 C.2"),
        Rule(ParseDiagnosticCodes.XddFdEncodingDeclaration, Warning, "XML reader: FD declaration specifies a non-UTF-8 encoding", "CiA 1311-1 C.2"),
        Rule(ParseDiagnosticCodes.XddLegacyAttribute, Warning, "XML reader: Legacy attribute", null),
        Rule(ParseDiagnosticCodes.XddUnknownVersionType, Warning, "XML reader: Unknown version type", null),
        Rule(ParseDiagnosticCodes.InvalidDynamicChannelType, Warning, "Reader: malformed DynamicChannels Type, read as 0", null),
    };

    private static readonly Dictionary<string, ValidationRule> ById =
        Rules.ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, IReadOnlyList<string>> CausesById = BuildCauses();

    /// <summary>
    /// Lists the stable cause identifiers for an INI rule or model validation code.
    /// Returns an empty list for unknown codes and rules without separate causes.
    /// </summary>
    /// <param name="id">Rule code, matched case-insensitively.</param>
    public static IReadOnlyList<string> GetCauses(string id)
        => id is not null && CausesById.TryGetValue(id, out var causes) ? causes : Array.Empty<string>();

    private static Dictionary<string, IReadOnlyList<string>> BuildCauses()
    {
        var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        void Add(string id, params string[] names)
            => result.Add(id, Array.AsReadOnly(Array.ConvertAll(names, name => id + "." + name)));

        Add("INI001", "malformed-section", "missing-equals");
        Add("INI002", "duplicate-object", "duplicate-section", "duplicate-sub-index");
        Add("INI003", "duplicate-key");
        Add("INI004", "outside-section");
        Add("OBJ001", "invalid-number", "unknown-type");
        Add("OBJ002", "invalid-number");
        Add("OBJ003", "undefined-basic-type", "undefined-complex-type");
        Add("OBJ004", "data-type-missing");
        Add("OBJ005", "access-invalid", "access-missing");
        Add("OBJ006", "compact-on-scalar", "compact-with-sub-number", "count-mismatch", "count-missing",
            "sub-indices-on-scalar", "sub-number-too-small");
        Add("OBJ007", "highest-too-high", "highest-too-low", "sub-zero-missing");
        Add("OBJ008", "parent-missing");
        Add("OBJ009", "compact-count-invalid", "pdo-mapping-invalid", "sub-number-invalid");
        Add("OBJ010", "name-missing", "name-too-long");
        Add("OBJ011", "padded-companion", "padded-object", "padded-sub-index");
        Add("VAL001", "invalid-literal", "invalid-octal-digit", "invalid-typed-value", "out-of-range");
        Add("VAL002", "limits-reversed");
        Add("VAL003", "above-maximum", "below-minimum");
        Add("VAL004", "above-maximum", "below-minimum");
        Add("VAL005", "octal-literal");
        Add("VAL006", "non-numeric-limits");
        Add("VAL007", "hex-real");
        Add("VAL008", "above-compact-range", "sub-index-missing");
        Add("FRM001", "invalid-operand", "mixed-subtraction", "syntax");
        Add("FRM002", "node-id-position");
        Add("FRM003", "non-integer");
        Add("FRM004", "result-overflow");
        Add("FRM005", "subtraction");
        Add("FRM006", "factor");
        Add("STD001", "data-type-mismatch");
        Add("PRF001", "cia401-array-count-missing", "cia401-first-channel-missing", "cia401-sub-index-missing",
            "cia402-sub-index-missing", "cia404-representation-missing", "cia408-sub-index-missing",
            "cia410-tpdo-missing",
            "fd-description-missing", "logical-description-missing", "object-missing", "sub-index-missing");
        Add("PRF002", "access-type", "cia401-absent-function-pdo", "cia401-additional-pdo", "cia401-cob-id",
            "cia401-pdo-highest", "cia401-tpdo-reserved", "cia406-cob-id", "cia406-fd-safety-object",
            "cia406-tpdo-reserved", "cia410-cob-id", "cia410-fd-safety-object", "cia410-tpdo-reserved", "cia450-cob-id",
            "cia450-pdo-reserved", "compact-count", "data-type", "default-value", "mapping-count-fixed",
            "mapping-count-range", "mapping-word", "object-type", "optional-list-required", "pdo-enabled",
            "pdo-mapping", "reserved-index", "srdo-mapping");
        Add("PRF003", "cia401-channel-mismatch", "cia401-channel-range", "cia401-compact-count",
            "cia401-error-behaviour", "cia401-error-register", "cia401-function-clear", "cia401-interrupt-bits",
            "cia401-no-function", "cia401-output-error-mode", "cia401-reserved-functions", "cia401-si-unit",
            "cia401-sync-overflow", "cia402-drive-type", "cia402-reserved-mode", "cia402-reserved-mode-bit",
            "cia402-unsupported-mode", "cia402-version", "cia404-alarm-type", "cia404-and-group",
            "cia404-controller-mode", "cia404-controller-output", "cia404-decimal-digits",
            "cia404-error-behaviour", "cia404-error-register", "cia404-euromap-code", "cia404-euromap-selector",
            "cia404-fault-mode", "cia404-filter-type", "cia404-function-clear", "cia404-no-function",
            "cia404-operating-mode", "cia404-reserved-bits", "cia404-reserved-functions", "cia404-si-unit",
            "cia404-teds-command", "cia406-alarm-bits", "cia406-capability-bits", "cia406-device-type",
            "cia406-direction-bits", "cia406-encoder-class", "cia406-error-behaviour", "cia406-fd-safety",
            "cia406-high-resolution-position", "cia406-high-resolution-required", "cia406-no-alarms",
            "cia406-no-warnings", "cia406-operating-bits",
            "cia406-parameter-count", "cia406-position-source", "cia406-revolution-count",
            "cia406-rotary-position", "cia406-serial-mismatch", "cia406-srdo-capability", "cia406-tpdo-highest",
            "cia406-unsupported-bits", "cia406-warning-bits", "cia408-control-mode-conflict",
            "cia408-control-mode-reserved", "cia408-error-behaviour", "cia408-error-count",
            "cia408-mode-source-reserved", "cia408-process-count", "cia408-reserved-device-bit",
            "cia410-device-type", "cia410-error-behaviour", "cia410-operating-bits", "cia410-resolution",
            "cia410-safety-count", "cia410-tpdo-highest", "cia450-baud-rate", "cia450-device-type",
            "cia450-error-behaviour", "cia450-error-register", "cia450-pdo-highest", "cia450-reserved-value",
            "fd-description-excess", "fd-device-count", "fd-encoder-declaration",
            "fd-inclinometer-declaration", "first-profile-mismatch", "highest-sub-index", "logical-description-gap", "profile-override-mismatch", "single-logical-device",
            "sub-index-excess");
        Add("PRF004", "cia401-generic-only", "cia408-control-mode-unknown", "cia408-pq-conflict",
            "cia408-resolution-reserved", "device-type-unreadable", "fd-encoder-unresolved",
            "logical-functions-unreadable", "no-usable-logical-device", "profile-unsupported");
        Add("LST001", "count-invalid", "count-mismatch", "count-missing");
        Add("LST002", "section-missing");
        Add("LST003", "object-unlisted");
        Add("LST004", "duplicate-listing");
        Add("LST005", "mandatory-object-misplaced", "mandatory-object-missing");
        Add("LST006", "index-invalid", "position-invalid");
        Add("LST007", "wrong-list");
        Add("PDO001", "dummy-type-invalid", "object-missing");
        Add("PDO002", "dummy-in-tpdo", "not-mappable", "rpdo-process-input", "rpdo-read-only",
            "tpdo-process-output", "tpdo-write-only");
        Add("PDO003", "compact-count-length", "data-type-length", "dummy-length");
        Add("PDO004", "length-exceeded");
        Add("PDO005", "object-repeated");
        Add("COB001", "identifier-too-long");
        Add("COB002", "restricted-identifier");
        Add("COB003", "identifier-repeated");
        Add("MND001", "commissioning-missing", "device-info-missing", "file-info-missing",
            "mandatory-objects-missing");
        Add("MND002", "eds-version-defaulted", "entry-empty", "entry-missing");
        Add("MND003", "baud-rate-unsupported", "boolean", "commissioning-spelling", "date-format",
            "eds-version-format", "granularity-range", "manager-boolean", "text-too-long", "time-format",
            "unsigned16", "unsigned32", "unsigned8", "version-byte", "version-major-minor",
            "version-major-overflow");
        Add("MND004", "no-baud-rate");
        Add("MND005", "identity-mismatch", "pdo-count");
        Add("MND006", "vendor-id-zero");
        Add("DCF001", "node-id-missing");
        Add("DCF002", "node-id-invalid");
        Add("DCF003", "duplicate-commissioning");
        Add("REF001", "object-unknown", "sub-index-unknown");
        Add("REF002", "objects-missing", "sub-indices-missing");
        Add("REF003", "data-type", "object-type");
        Add("REF004", "access-type", "pdo-mapping");
        Add("REF005", "default-value", "high-limit", "low-limit");
        Add("REF006", "above-maximum", "below-minimum");
        Add("REF007", "product-number", "vendor-number");
        Add("REF008", "revision-number");
        Add("REF009", "baud-rate-unsupported");
        Add(ValidationIssueCodes.IniTextNotRoundTrippable, "empty", "outer-whitespace", "key-delimiter",
            "key-comment", "section-delimiter", "control-character");
        Add(ValidationIssueCodes.XddLexicalValueInvalid, "empty-access-list", "enumeration", "schema-type");
        return result;
    }

    /// <summary>Gets every rule, grouped by rule family.</summary>
    public static IReadOnlyList<ValidationRule> All { get; } = Array.AsReadOnly(Rules);

    /// <summary>Looks up a rule by its id (case-insensitive).</summary>
    /// <param name="id">Rule id, for example <c>VAL001</c>.</param>
    /// <param name="rule">The rule, or <see langword="null"/> when the id is unknown.</param>
    /// <returns><see langword="true"/> when the id is in the catalog.</returns>
    public static bool TryGet(string id, [NotNullWhen(true)] out ValidationRule? rule)
    {
        if (id is null)
        {
            rule = null;
            return false;
        }

        return ById.TryGetValue(id, out rule);
    }

    private static ValidationRule Rule(string id, IniValidationSeverity severity, string title, string? specReference) =>
        new(id, severity, title, specReference, null);
}
