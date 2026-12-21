namespace EdsDcfNet.Mcp;

/// <summary>Result of <c>validate_file</c>.</summary>
/// <param name="File">Full path of the checked file.</param>
/// <param name="Format">eds, dcf, xdd or xdc.</param>
/// <param name="Valid">No errors were found.</param>
/// <param name="Errors">Number of errors.</param>
/// <param name="Warnings">Number of warnings.</param>
/// <param name="Findings">Every finding, errors first.</param>
/// <param name="Note">How the file was checked.</param>
public sealed record ValidationReport(
    string File,
    string Format,
    bool Valid,
    int Errors,
    int Warnings,
    IReadOnlyList<FindingInfo> Findings,
    string Note);

/// <summary>One validation finding.</summary>
/// <param name="Severity">error or warning.</param>
/// <param name="Code">Rule code, for example <c>VAL001</c>; explain it with <c>explain_rule</c>.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Line">1-based source line, when known (EDS/DCF only).</param>
/// <param name="Section">INI section or model path, when known.</param>
/// <param name="Key">INI key, when known.</param>
/// <param name="Value">Offending raw value, when relevant.</param>
/// <param name="Rule">Title of the rule from the catalog, when the code is catalogued.</param>
public sealed record FindingInfo(
    string Severity,
    string Code,
    string Message,
    int? Line,
    string? Section,
    string? Key,
    string? Value,
    string? Rule);

/// <summary>Result of <c>explain_rule</c> and one entry of <c>list_rules</c>.</summary>
/// <param name="Code">Rule code.</param>
/// <param name="DefaultSeverity">error or warning.</param>
/// <param name="Title">What the rule checks.</param>
/// <param name="SpecReference">CiA reference, when the rule follows one directly.</param>
/// <param name="HelpUri">Further documentation, when available.</param>
public sealed record RuleInfo(string Code, string DefaultSeverity, string Title, string? SpecReference, string? HelpUri);

/// <summary>Result of <c>describe_device</c>.</summary>
public sealed record DeviceSummary(
    string File,
    string Format,
    string VendorName,
    string VendorNumber,
    string ProductName,
    string ProductNumber,
    string RevisionNumber,
    string OrderCode,
    IReadOnlyList<int> SupportedBaudRatesKbit,
    int RxPdos,
    int TxPdos,
    bool LssSupported,
    int Granularity,
    int ObjectCount,
    int MandatoryObjects,
    int OptionalObjects,
    int ManufacturerObjects,
    int? NodeId,
    int? BaudRateKbit,
    string? NodeName);

/// <summary>One line of <c>list_objects</c>.</summary>
public sealed record ObjectLine(string Index, string Name, string ObjectType, string? DataType, string? Access, int SubIndexCount);

/// <summary>Result of <c>list_objects</c>.</summary>
/// <param name="Total">Objects that matched, before the limit.</param>
/// <param name="Objects">Matching objects in index order, at most the limit.</param>
public sealed record ObjectList(int Total, IReadOnlyList<ObjectLine> Objects);

/// <summary>Result of <c>get_object</c>: an object or one sub-index with every property the file defines.</summary>
public sealed record ObjectDetails(
    string Address,
    string Name,
    string ObjectType,
    string? DataType,
    string? Access,
    string? DefaultValue,
    string? ParameterValue,
    string? LowLimit,
    string? HighLimit,
    bool PdoMappable,
    string? Denotation,
    IReadOnlyList<ObjectDetails> SubIndexes);

/// <summary>Result of <c>explain_pdo_mapping</c>.</summary>
/// <param name="NodeId">Node-ID used to resolve <c>$NODEID</c> formulas, when known.</param>
/// <param name="Pdos">Every PDO that has a communication or mapping object.</param>
public sealed record PdoReport(int? NodeId, IReadOnlyList<PdoInfo> Pdos);

/// <summary>One PDO.</summary>
/// <param name="Name">RPDO1, TPDO3, ...</param>
/// <param name="Direction">receive or transmit.</param>
/// <param name="CommunicationIndex">Index of the communication parameter object.</param>
/// <param name="MappingIndex">Index of the mapping parameter object.</param>
/// <param name="CobId">COB-ID as written in the file (formula kept).</param>
/// <param name="CanId">Resolved CAN identifier, when it does not depend on an unknown node-ID.</param>
/// <param name="Enabled">Bit 31 of the COB-ID is clear; null when the COB-ID is unknown.</param>
/// <param name="TransmissionType">Sub-index 2 with its meaning.</param>
/// <param name="InhibitTime">Sub-index 3 in units of 100 µs, with its meaning.</param>
/// <param name="EventTimer">Sub-index 5 in ms, with its meaning.</param>
/// <param name="Entries">Mapped objects in frame order.</param>
/// <param name="TotalBits">Sum of the mapped lengths.</param>
/// <param name="Notes">Problems and remarks.</param>
public sealed record PdoInfo(
    string Name,
    string Direction,
    string? CommunicationIndex,
    string? MappingIndex,
    string? CobId,
    string? CanId,
    bool? Enabled,
    string? TransmissionType,
    string? InhibitTime,
    string? EventTimer,
    IReadOnlyList<PdoEntry> Entries,
    int TotalBits,
    IReadOnlyList<string> Notes);

/// <summary>One mapping entry of a PDO.</summary>
/// <param name="Raw">Mapping value as written (0xIIIISSLL).</param>
/// <param name="Target">Mapped object address.</param>
/// <param name="Name">Name of the mapped object, or the dummy type.</param>
/// <param name="DataType">Data type of the mapped object.</param>
/// <param name="BitOffset">Position of the first bit in the frame.</param>
/// <param name="BitLength">Mapped length in bits.</param>
public sealed record PdoEntry(string Raw, string Target, string? Name, string? DataType, int BitOffset, int BitLength);
