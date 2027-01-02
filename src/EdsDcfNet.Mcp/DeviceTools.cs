namespace EdsDcfNet.Mcp;

using System.ComponentModel;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using ModelContextProtocol;
using ModelContextProtocol.Server;

/// <summary>
/// The MCP tools. Every tool is read-only: it reads the file given by path and never writes.
/// </summary>
[McpServerToolType]
public static class DeviceTools
{
    /// <summary>Validate using the original conformance defaults.</summary>
    public static ValidationReport ValidateFile(string path, bool profiles = false, int? profile = null) =>
        ValidateFileWithOptions(path, profiles, profile);

    /// <summary>Validate with the original compatibility switch and no additional service roles.</summary>
    public static ValidationReport ValidateFileWithOptions(string path, bool profiles = false, int? profile = null, bool fdCompatibility = false)
        => ValidateFileWithRoles(path, profiles, profile, fdCompatibility);

    /// <summary>Validate with additional declared FD roles and the default XML reader.</summary>
    public static ValidationReport ValidateFileWithRoles(string path, bool profiles = false, int? profile = null,
        bool fdCompatibility = false, string? fdRoles = null)
        => ValidateFileWithXmlOptions(path, profiles, profile, fdCompatibility, fdRoles);

    [McpServerTool(Name = "validate_file", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Validates a CANopen device file and lists every problem with rule code, message and, for EDS/DCF, " +
        "the source line, section and key. EDS/DCF use the edsdcf-check rule engine (raw INI pass plus " +
        "reader and model validation); XDD/XDC include XML reader diagnostics and model validation. " +
        "Use explain_rule for the meaning of a code.")]
    public static ValidationReport ValidateFileWithXmlOptions(
        [Description("Path to a .eds, .dcf, .xdd or .xdc file.")] string path,
        [Description("Also check the device profile (CiA 401, 402, 404, 406, 408, 410, 450). FD XML supports CiA 401-F 1.0, 402-6 1.0, 406-F 1.1, 408-B 1.0 with 408-F 1.1, 410-F 1.1 and 463-F 1.0 with matching 1030h versions.")] bool profiles = false,
        [Description("Profile number to check against instead of the one the file declares (enables profile checks). FD XML supports CiA 401-F 1.0, 402-6 1.0, 406-F 1.1, 408-B 1.0 with 408-F 1.1, 410-F 1.1 and 463-F 1.0 with matching 1030h versions.")] int? profile = null,
        [Description("Accept legacy CANopen FD XML conventions. Keep reader diagnostics and check PDO identifiers.")] bool fdCompatibility = false,
        [Description("Extra CANopen FD roles separated by commas: sync-consumer, sync-producer, time, emcy-producer, nmt-manager.")] string? fdRoles = null,
        [Description("Reject legacy syntax and incomplete CANopen FD XML.")] bool fdStrict = false,
        [Description("Require validation against the server's local CIA1311_DIR schemas. Implies fdStrict.")] bool fdSchema = false)
    {
        if (fdCompatibility && (fdStrict || fdSchema))
            throw new McpException("Cannot combine fdCompatibility with fdStrict or fdSchema.");
        var roles = CanOpenFdRoles.None;
        if (fdRoles != null && !CanOpenValidationOptions.TryParseFdRoles(fdRoles, out roles))
            throw new McpException("Invalid fdRoles list.");
        var full = DeviceFile.ResolveExisting(path);
        var format = DeviceFile.DetectFormat(full);
        if (profile is not null and (< 1 or > 65535))
        {
            throw new McpException("profile must be a number in 1..65535.");
        }

        List<FindingInfo> findings;
        string note;
        var fdStatus = "skipped for classic input.";
        if (format is DeviceFileFormat.Eds or DeviceFileFormat.Dcf)
        {
            var options = new CanOpenIniValidationOptions
            {
                IncludeReaderDiagnostics = true,
                IncludeModelValidation = true,
                IncludeProfileValidation = profiles || profile is not null,
                ProfileNumberOverride = (ushort?)profile,
            };

            IReadOnlyList<IniValidationIssue> issues;
            try
            {
                issues = CanOpenIniValidator.ValidateFile(
                    full, format == DeviceFileFormat.Dcf ? CanOpenIniFormat.Dcf : CanOpenIniFormat.Eds, options);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new McpException("Cannot read '" + full + "': " + ex.Message, ex);
            }

            findings = issues.Select(ToFinding).ToList();
            note = options.IncludeProfileValidation
                ? "Checked with the edsdcf-check rules, including device profile checks."
                : "Checked with the edsdcf-check rules. Pass profiles=true to also check the device profile.";
        }
        else
        {
            var schema = fdSchema ? new Lazy<CanOpenFdSchema>(LoadSchema) : null;
            var read = new CanOpenFdReadOptions
            {
                ApplyToFdOnly = true, StrictParsing = fdStrict || fdSchema,
                DeferredSchema = schema
            };
            try
            {
                var diagnostics = new List<ParseDiagnostic>();
                var device = DeviceFile.Load(full, diagnostics, read);
                if (device.DeviceInfo.Fd != null)
                    fdStatus = "applied to FD XML.";
                findings = diagnostics.Select(ToFinding).ToList();
                findings.AddRange(device.ValidateModel(new()
                {
                    FdRoles = roles,
                    FdCompatibility = fdCompatibility,
                    CheckFdProfiles = profiles,
                    FdProfileOverride = (ushort?)profile
                }).Select(ToFinding));
            }
            catch (McpException ex) when (ex.InnerException is { } inner and not (IOException or UnauthorizedAccessException))
            {
                fdStatus = schema?.IsValueCreated == true
                    ? "requested for FD XML. Schema or strict parsing failed."
                    : "requested. XML reading aborted.";
                // The reader aborted: report it as a finding (LIB002, as in edsdcf-check), not as a tool error.
                findings = [ToFinding(new ValidationIssue("File", inner.Message, "LIB002"))];
            }

            note = "XDD/XDC findings include XML reader diagnostics and checks from the EdsDcfNet model validator.";
        }

        if (fdStrict || fdSchema)
        {
            var checks = fdSchema ? "FD schema and strict parsing" : "Strict FD parsing";
            note += $" {checks} {fdStatus}";
        }

        findings = findings
            .OrderBy(f => f.Severity == "error" ? 0 : 1)
            .ThenBy(f => f.Line ?? int.MaxValue)
            .ToList();
        var errors = findings.Count(f => f.Severity == "error");
        return new ValidationReport(
            full, FormatName(format), errors == 0, errors, findings.Count - errors, findings, note);
    }

    private static CanOpenFdSchema LoadSchema()
    {
        // Only the server operator can choose the trusted directory.
        var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
        if (string.IsNullOrWhiteSpace(directory))
            throw new McpException("Set CIA1311_DIR on the MCP server to enable FD schema validation.");
        try
        {
            return CanOpenFdSchema.Load(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or System.Xml.XmlException or System.Xml.Schema.XmlSchemaException or NotSupportedException)
        {
            // Configuration errors are tool failures, never XML reader diagnostics.
            throw new McpException("Cannot load FD schemas from CIA1311_DIR.");
        }
    }

    [McpServerTool(Name = "explain_rule", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Explains a validation rule code from validate_file or edsdcf-check (for example VAL001, OBJ006, PRF002): " +
        "what it checks, its default severity and the CiA clause it follows.")]
    public static RuleInfo ExplainRule([Description("Rule code, for example VAL001.")] string code)
    {
        var id = code.Trim().ToUpperInvariant();
        if (!CanOpenValidationRuleCatalog.TryGet(id, out var rule))
        {
            throw new McpException("Unknown rule code '" + code + "'. Call list_rules for every known code.");
        }

        return ToRule(rule);
    }

    [McpServerTool(Name = "list_rules", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Lists every validation rule with its code, default severity, title and CiA reference.")]
    public static IReadOnlyList<RuleInfo> ListRules() =>
        CanOpenValidationRuleCatalog.All.Select(ToRule).ToList();

    [McpServerTool(Name = "describe_device", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Summarises a CANopen device file: vendor, product, revision, supported baud rates, PDO counts, " +
        "object counts and, for DCF/XDC, the configured node-ID and baud rate. A good first call for an unknown file.")]
    public static DeviceSummary DescribeDevice([Description("Path to a .eds, .dcf, .xdd or .xdc file.")] string path)
    {
        var file = DeviceFile.Load(path);
        var info = file.DeviceInfo;
        var od = file.ObjectDictionary;
        var rates = info.SupportedBaudRates;
        var supported = new (bool On, int Kbit)[]
        {
            (rates.BaudRate10, 10), (rates.BaudRate20, 20), (rates.BaudRate50, 50), (rates.BaudRate100, 100),
            (rates.BaudRate125, 125), (rates.BaudRate250, 250), (rates.BaudRate500, 500), (rates.BaudRate800, 800),
            (rates.BaudRate1000, 1000),
        }.Where(r => r.On).Select(r => r.Kbit).ToList();

        var commissioning = file.Commissioning;
        return new DeviceSummary(
            file.Path,
            FormatName(file.Format),
            info.VendorName,
            Hex.Value32(info.VendorNumber),
            info.ProductName,
            Hex.Value32(info.ProductNumber),
            Hex.Value32(info.RevisionNumber),
            info.OrderCode,
            supported,
            info.NrOfRxPdo,
            info.NrOfTxPdo,
            info.LssSupported,
            info.Granularity,
            od.Objects.Count,
            od.MandatoryObjects.Count,
            od.OptionalObjects.Count,
            od.ManufacturerObjects.Count,
            commissioning is null || commissioning.IsNodeIdAssumed ? null : commissioning.NodeId,
            commissioning is null || commissioning.IsBaudrateAssumed || commissioning.Baudrate == 0 ? null : commissioning.Baudrate,
            string.IsNullOrEmpty(commissioning?.NodeName) ? null : commissioning.NodeName);
    }

    [McpServerTool(Name = "list_objects", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Lists the objects of the object dictionary with index, name, object type, data type and access. " +
        "Filter by a text that appears in the name or the index, and/or by an index range.")]
    public static ObjectList ListObjects(
        [Description("Path to a .eds, .dcf, .xdd or .xdc file.")] string path,
        [Description("Case-insensitive text that must appear in the name or the index (for example 'PDO' or '0x60').")] string? query = null,
        [Description("Lowest index to list, hexadecimal (for example 0x6000).")] string? from = null,
        [Description("Highest index to list, hexadecimal (for example 0x6FFF).")] string? to = null,
        [Description("Maximum number of objects to return (default 200).")] int limit = 200)
    {
        var file = DeviceFile.Load(path);
        var low = from is null ? (ushort)0 : Hex.ParseAddress(from).Index;
        var high = to is null ? ushort.MaxValue : Hex.ParseAddress(to).Index;
        var matches = file.ObjectDictionary.Objects.Values
            .Where(o => o.Index >= low && o.Index <= high)
            .Where(o => string.IsNullOrWhiteSpace(query) ||
                        o.ParameterName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        Hex.Index(o.Index).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(o => o.Index)
            .ToList();

        var lines = matches
            .Take(Math.Max(0, limit))
            .Select(o => new ObjectLine(
                Hex.Index(o.Index),
                o.ParameterName,
                Hex.ObjectType(o.ObjectType),
                Hex.DataType(o.DataType),
                ObjectAccess(o),
                o.SubObjects.Count))
            .ToList();
        return new ObjectList(matches.Count, lines);
    }

    [McpServerTool(Name = "get_object", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Looks up one object or sub-index and returns everything the file defines for it: name, object type, " +
        "data type, access, default and configured value, limits and PDO mappability, with all sub-indexes of an object.")]
    public static ObjectDetails GetObject(
        [Description("Path to a .eds, .dcf, .xdd or .xdc file.")] string path,
        [Description("Object address in hexadecimal: 0x1018 for the object, 0x1018:01 for one sub-index.")] string address)
    {
        var file = DeviceFile.Load(path);
        var (index, subIndex) = Hex.ParseAddress(address);
        if (!file.ObjectDictionary.Objects.TryGetValue(index, out var obj))
        {
            throw new McpException("Object " + Hex.Index(index) + " is not defined in " + file.Path + ".");
        }

        // Sub-index 00 addresses the scalar itself even with an FD structure entry at FF.
        if (subIndex is { } s && !(s == 0 && (obj.SubObjects.Count == 0 || obj.FdAccess is not null)))
        {
            if (!obj.SubObjects.TryGetValue(s, out var sub))
            {
                throw new McpException("Sub-index " + Hex.Address(index, s) + " is not defined in " + file.Path + ".");
            }

            return ToDetails(index, sub);
        }

        return new ObjectDetails(
            Hex.Index(index),
            obj.ParameterName,
            Hex.ObjectType(obj.ObjectType),
            Hex.DataType(obj.DataType),
            ObjectAccess(obj),
            obj.DefaultValue,
            obj.ParameterValue,
            obj.LowLimit,
            obj.HighLimit,
            obj.PdoMapping,
            obj.Denotation,
            obj.SubObjects.Values.OrderBy(x => x.SubIndex).Select(x => ToDetails(index, x)).ToList());
    }

    [McpServerTool(Name = "explain_pdo_mapping", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description(
        "Explains the PDOs of a device file: COB-ID and CAN identifier, whether the PDO is enabled, transmission " +
        "type, inhibit time and event timer, and the mapped objects with bit offset, length, name and data type. " +
        "Reports mapping problems such as unknown objects, length mismatches, non-mappable objects and frames over 64 bits.")]
    public static PdoReport ExplainPdoMapping(
        [Description("Path to a .eds, .dcf, .xdd or .xdc file.")] string path,
        [Description("receive, transmit or both (default).")] string direction = "both",
        [Description("Node-ID (1..127) for resolving $NODEID formulas. Defaults to the node-ID of a DCF/XDC.")] int? nodeId = null)
    {
        var (receive, transmit) = direction.Trim().ToLowerInvariant() switch
        {
            "both" or "" => (true, true),
            "receive" or "rx" or "rpdo" => (true, false),
            "transmit" or "tx" or "tpdo" => (false, true),
            _ => throw new McpException("direction must be receive, transmit or both."),
        };

        if (nodeId is not null and (< 1 or > 127))
        {
            throw new McpException("nodeId must be in 1..127.");
        }

        var file = DeviceFile.Load(path);
        var node = nodeId is { } n ? (byte)n : file.NodeId;
        var pdos = new List<PdoInfo>();
        if (receive)
        {
            pdos.AddRange(PdoExplainer.Explain(file.ObjectDictionary, transmit: false, node, file.DeviceInfo.Fd != null, file.Commissioning != null));
        }

        if (transmit)
        {
            pdos.AddRange(PdoExplainer.Explain(file.ObjectDictionary, transmit: true, node, file.DeviceInfo.Fd != null, file.Commissioning != null));
        }

        return new PdoReport(node, pdos);
    }

    internal static string FormatName(DeviceFileFormat format) => format.ToString().ToLowerInvariant();

    // VAR and DOMAIN carry access on the object itself; other types keep it on sub-indexes.
    private static string FdAccess(CanOpenFdAccess access)
        => $"USDO {access.Usdo}, PDO {access.Pdo}, SRDO {access.Srdo}";

    private static string? ObjectAccess(CanOpenObject obj) =>
        obj.FdAccess is { } fd ? FdAccess(fd) :
        obj.ObjectType is 0x7 or 0x2 ? Hex.Access(obj.AccessType) : null;

    private static ObjectDetails ToDetails(ushort index, CanOpenSubObject sub) => new(
        Hex.Address(index, sub.SubIndex),
        sub.ParameterName,
        Hex.ObjectType(sub.ObjectType),
        Hex.DataType(sub.DataType),
        sub.FdAccess is { } fd ? FdAccess(fd) : Hex.Access(sub.AccessType),
        sub.DefaultValue,
        sub.ParameterValue,
        sub.LowLimit,
        sub.HighLimit,
        sub.PdoMapping,
        sub.Denotation,
        []);

    private static FindingInfo ToFinding(IniValidationIssue issue) => new(
        issue.Severity == IniValidationSeverity.Error ? "error" : "warning",
        issue.Code,
        issue.Message,
        issue.Line,
        issue.Section,
        issue.Key,
        issue.Value,
        RuleTitle(issue.Code));

    internal static FindingInfo ToFinding(ParseDiagnostic diagnostic)
    {
        var code = string.IsNullOrEmpty(diagnostic.Code) ? "LIB001" : diagnostic.Code;
        return new(
            diagnostic.Severity == ParseSeverity.Error ? "error" : "warning",
            code,
            diagnostic.Message,
            diagnostic.Line,
            diagnostic.Path,
            null,
            diagnostic.RawValue,
            RuleTitle(code));
    }

    // Model issues without a code get LIB003, as in edsdcf-check.
    internal static FindingInfo ToFinding(ValidationIssue issue)
    {
        var code = issue.Code ?? "LIB003";
        return new(
            issue.Severity == ValidationSeverity.Error ? "error" : "warning",
            code,
            issue.Message,
            null,
            issue.Path,
            null,
            null,
            RuleTitle(code));
    }

    private static string? RuleTitle(string code) =>
        CanOpenValidationRuleCatalog.TryGet(code, out var rule) ? rule.Title : null;

    private static RuleInfo ToRule(ValidationRule rule) => new(
        rule.Id,
        rule.DefaultSeverity == IniValidationSeverity.Error ? "error" : "warning",
        rule.Title,
        rule.SpecReference);
}
