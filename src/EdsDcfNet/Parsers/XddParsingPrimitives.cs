namespace EdsDcfNet.Parsers;

using System.Globalization;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;

internal static class XddParsingPrimitives
{
    /// <summary>
    /// Styles for XSD unsigned integer-derived attributes after whitespace collapse.
    /// Optional leading sign is schema-valid (<c>+n</c>, <c>-0</c>); out-of-range
    /// negatives still fail <c>TryParse</c> for the target unsigned type.
    /// </summary>
    internal const NumberStyles UnsignedXsdIntegerStyles = NumberStyles.AllowLeadingSign;

    internal const string FdNamespace = "http://www.canopenfd.org/xml/1.0";
    internal const string UnsupportedFd = "CANopen FD XDD/XDC files (CiA 1311-1) are not supported.";

    // Use the same identity for profile selection and in-place edits. Legacy files
    // omit the CiA 311 namespace, but a vendor may use the same local type name.
    internal static string ProfileBodyType(XElement body)
    {
        var type = (body.Attribute(XddNames.Xsi + "type") ?? body.Attribute("type"))?.Value.Trim() ?? string.Empty;
        var colon = type.IndexOf(':');
        var ns = colon > 0 ? body.GetNamespaceOfPrefix(type[..colon]) : body.GetDefaultNamespace();
        if (body.Name.NamespaceName == FdNamespace || body.Parent?.Name.NamespaceName == FdNamespace || ns == FdNamespace)
            throw new EdsParseException(UnsupportedFd);

        if (ns == null || colon == 0)
            return type;
        var local = type[(colon + 1)..];
        if (ns != XNamespace.None && ns != XddNames.Namespace)
            return "{" + ns.NamespaceName + "}" + local;

        if (local.Equals("ProfileBody_Device_CANopenFD", StringComparison.OrdinalIgnoreCase)
            || local.Equals("ProfileBody_CommunicationNetwork_CANopenFD", StringComparison.OrdinalIgnoreCase))
            throw new EdsParseException(UnsupportedFd);

        if (local.Equals(XddNames.DeviceProfileBodyType, StringComparison.OrdinalIgnoreCase))
            return XddNames.DeviceProfileBodyType;
        if (local.Equals(XddNames.NetworkProfileBodyType, StringComparison.OrdinalIgnoreCase))
            return XddNames.NetworkProfileBodyType;
        return local;
    }

    internal static string GetChildText(XElement parent, string localName)
    {
        var child = parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName);
        if (child == null)
            return string.Empty;

        return child.Value.Trim();
    }

    /// <summary>
    /// Parses a hex index string (e.g. "1000" or "0x1000") to ushort.
    /// </summary>
    internal static ushort ParseHexIndex(string value)
    {
        var trimmed = value.Trim();
        var hex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? trimmed[2..] : trimmed;

        if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
            return result;

        throw new EdsParseException(
            string.Format(CultureInfo.InvariantCulture,
                "Malformed CANopen object index '{0}'. Expected a 4-digit hex value (e.g. '1000' or '0x1000').",
                value));
    }

    internal static byte ParseHexSubIndex(string value)
    {
        var trimmed = value.Trim();
        var hex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? trimmed[2..] : trimmed;

        if (byte.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
            return result;

        throw new EdsParseException(
            string.Format(CultureInfo.InvariantCulture,
                "Malformed CANopen sub-object subIndex '{0}'. Expected a 2-digit hex value (e.g. '00' or '0x00').",
                value));
    }

    internal static ushort ParseHexDataType(string value)
    {
        var trimmed = value.Trim();
        var hex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? trimmed[2..] : trimmed;

        if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
            return result;

        throw new EdsParseException(
            string.Format(CultureInfo.InvariantCulture,
                "Malformed CANopen dataType '{0}'. Expected a hex value (e.g. '0007' or '0x0007').",
                value));
    }

    internal static uint ParseHexId(string value)
    {
        var trimmed = value.Trim();
        var hex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? trimmed[2..] : trimmed;

        if (uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
            return result;

        throw new EdsParseException(
            string.Format(CultureInfo.InvariantCulture,
                "Malformed CANopen identifier '{0}'. Expected a hex value (e.g. '0x00000100').",
                value));
    }

    /// <summary>
    /// Parses a CiA 311 <c>accessType</c> / channel <c>accessType</c> token.
    /// </summary>
    /// <remarks>
    /// Recognized tokens (case-insensitive): <c>const</c>, <c>ro</c>, <c>wo</c>,
    /// <c>rw</c>, <c>rwr</c>, <c>rww</c>. Empty/whitespace maps to
    /// <see cref="AccessType.ReadOnly"/> (absent field). Unknown non-empty tokens
    /// map to <see cref="AccessType.ReadOnly"/> when lenient, or throw
    /// <see cref="EdsParseException"/> when <see cref="StrictParsingScope"/> is enabled.
    /// <c>rwr</c>/<c>rww</c> match EDS <see cref="Utilities.ValueConverter.ParseAccessType(string)"/>;
    /// the XDD writer still emits <c>rw</c> for those model values (no CiA 311 equivalent).
    /// </remarks>
    internal static AccessType ParseXddAccessType(string value)
    {
        var token = value.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(token))
            return AccessType.ReadOnly;

        return token switch
        {
            "const" => AccessType.Constant,
            "ro" => AccessType.ReadOnly,
            "wo" => AccessType.WriteOnly,
            "rw" => AccessType.ReadWrite,
            "rwr" => AccessType.ReadWriteInput,
            "rww" => AccessType.ReadWriteOutput,
            _ when StrictParsingScope.IsEnabled => throw new EdsParseException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unknown access type token '{0}'. Expected one of: ro, wo, rw, rwr, rww, const.",
                    value))
            {
                Code = Diagnostics.ParseDiagnosticCodes.XddUnknownAccessType
            },
            _ => ReportUnknownAccessType(value)
        };
    }

    /// <summary>
    /// Parses a CiA 311 <c>dynamicChannel</c> <c>accessType</c> token.
    /// </summary>
    /// <remarks>
    /// Strict mode accepts <c>readOnly</c>, <c>writeOnly</c>, and <c>readWriteOutput</c>
    /// (case-insensitive). Lenient mode also accepts the EDS short forms
    /// <c>ro</c>, <c>wo</c>, <c>rw</c>, <c>rwr</c>, <c>rww</c>, and <c>const</c>.
    /// Empty input maps to <see cref="AccessType.ReadOnly"/>. Any other token maps
    /// to <see cref="AccessType.ReadOnly"/> when lenient, or throws
    /// <see cref="EdsParseException"/> when <see cref="StrictParsingScope"/> is enabled.
    /// Object <c>accessType</c> stays on <see cref="ParseXddAccessType"/>.
    /// </remarks>
    internal static AccessType ParseDynamicChannelAccessType(string value)
    {
        var token = value.Trim();
        if (token.Length == 0)
            return AccessType.ReadOnly;

        if (token.Equals("readOnly", StringComparison.OrdinalIgnoreCase))
            return AccessType.ReadOnly;
        if (token.Equals("writeOnly", StringComparison.OrdinalIgnoreCase))
            return AccessType.WriteOnly;
        if (token.Equals("readWriteOutput", StringComparison.OrdinalIgnoreCase))
            return AccessType.ReadWriteOutput;

        if (!StrictParsingScope.IsEnabled)
        {
            switch (token.ToLowerInvariant())
            {
                case "ro":
                    return AccessType.ReadOnly;
                case "wo":
                    return AccessType.WriteOnly;
                case "rw":
                    return AccessType.ReadWrite;
                case "rwr":
                    return AccessType.ReadWriteInput;
                case "rww":
                    return AccessType.ReadWriteOutput;
                case "const":
                    return AccessType.Constant;
            }
        }

        if (StrictParsingScope.IsEnabled)
        {
            throw new EdsParseException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unknown dynamicChannel accessType '{0}'. Expected one of: readOnly, writeOnly, readWriteOutput.",
                    value))
            {
                Code = Diagnostics.ParseDiagnosticCodes.XddUnknownAccessType
            };
        }

        return ReportUnknownDynamicChannelAccessType(value);
    }

    private static AccessType ReportUnknownDynamicChannelAccessType(string value)
    {
        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            Diagnostics.ParseDiagnosticCodes.XddUnknownAccessType,
            path: "dynamicChannel/accessType",
            rawValue: value,
            coercedTo: "readOnly",
            message: string.Format(
                CultureInfo.InvariantCulture,
                "Unknown dynamicChannel accessType '{0}'. Expected one of: readOnly, writeOnly, readWriteOutput. Mapped to readOnly.",
                value)));

        return AccessType.ReadOnly;
    }

    private static AccessType ReportUnknownAccessType(string value)
    {
        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            Diagnostics.ParseDiagnosticCodes.XddUnknownAccessType,
            path: string.Empty,
            rawValue: value,
            coercedTo: "ro",
            message: string.Format(
                CultureInfo.InvariantCulture,
                "Unknown access type token '{0}'. Expected one of: ro, wo, rw, rwr, rww, const. Mapped to ro.",
                value)));

        return AccessType.ReadOnly;
    }

    internal static PdoMappingMode ParseXddPdoMapping(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return PdoMappingMode.No;

        var token = value!.Trim();
        if (token.Equals("no", StringComparison.OrdinalIgnoreCase))
            return PdoMappingMode.No;
        if (token.Equals("default", StringComparison.OrdinalIgnoreCase))
            return PdoMappingMode.Default;
        if (token.Equals("optional", StringComparison.OrdinalIgnoreCase))
            return PdoMappingMode.Optional;
        if (token.Equals("TPDO", StringComparison.OrdinalIgnoreCase))
            return PdoMappingMode.Tpdo;
        if (token.Equals("RPDO", StringComparison.OrdinalIgnoreCase))
            return PdoMappingMode.Rpdo;

        throw new EdsParseException(
            string.Format(CultureInfo.InvariantCulture,
                "Invalid PDOmapping '{0}'. Expected one of: no, default, optional, TPDO, RPDO.",
                value));
    }

    /// <summary>
    /// Parses an XML boolean attribute (<c>true</c>/<c>false</c>/<c>1</c>/<c>0</c>).
    /// </summary>
    /// <remarks>
    /// Empty/whitespace maps to <see langword="false"/>. Unknown non-empty tokens
    /// map to <see langword="false"/> when lenient, or throw
    /// <see cref="EdsParseException"/> when <see cref="StrictParsingScope"/> is enabled.
    /// </remarks>
    internal static bool ParseXmlBool(string value)
    {
        value = value.Trim();

        if (string.IsNullOrEmpty(value))
            return false;

        if (value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("1", StringComparison.Ordinal))
            return true;

        if (value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("0", StringComparison.Ordinal))
            return false;

        if (StrictParsingScope.IsEnabled)
        {
            throw new EdsParseException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unknown XML boolean token '{0}'. Expected one of: true, false, 1, 0.",
                    value))
            {
                Code = Diagnostics.ParseDiagnosticCodes.XddUnknownXmlBool
            };
        }

        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            Diagnostics.ParseDiagnosticCodes.XddUnknownXmlBool,
            path: string.Empty,
            rawValue: value,
            coercedTo: "false",
            message: string.Format(
                CultureInfo.InvariantCulture,
                "Unknown XML boolean token '{0}'. Expected one of: true, false, 1, 0. Treated as false.",
                value)));

        return false;
    }

    private const string AutoBaudRateToken = "auto-baudRate";

    private const string BaudRateVocabulary =
        "10 Kbps, 20 Kbps, 50 Kbps, 100 Kbps, 125 Kbps, 250 Kbps, 500 Kbps, 800 Kbps, 1000 Kbps, auto-baudRate";

    /// <summary>
    /// Parses a CiA 311 baud-rate vocabulary string such as <c>250 Kbps</c> (<c>supportedBaudRate/@value</c>,
    /// <c>baudRate/@defaultValue</c>).
    /// </summary>
    /// <remarks>
    /// Supported values (case-insensitive):
    /// <c>10 Kbps</c>, <c>20 Kbps</c>, <c>50 Kbps</c>, <c>100 Kbps</c>, <c>125 Kbps</c>,
    /// <c>250 Kbps</c>, <c>500 Kbps</c>, <c>800 Kbps</c>, <c>1000 Kbps</c> and <c>auto-baudRate</c>
    /// (reported through <paramref name="isAuto"/>, the result is <c>0</c>).
    /// Empty input returns <c>0</c>. Unknown non-empty values return <c>0</c> when
    /// lenient, or throw <see cref="EdsParseException"/> when
    /// <see cref="StrictParsingScope"/> is enabled. The XDC <c>deviceCommissioning/@actualBaudRate</c>
    /// does not use this method: that attribute is a free string and is preserved instead.
    /// </remarks>
    internal static ushort ParseBaudRateString(string value, out bool isAuto)
    {
        isAuto = false;
        if (string.IsNullOrEmpty(value))
            return 0;

        value = value.Trim();
        if (value.Length == 0)
            return 0;

        if (value.Equals(AutoBaudRateToken, StringComparison.OrdinalIgnoreCase))
        {
            isAuto = true;
            return 0;
        }

        if (TryParseKnownBaudRate(value, out var known))
            return known;

        if (StrictParsingScope.IsEnabled)
        {
            throw new EdsParseException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unknown baud-rate string '{0}'. Expected one of: {1}.",
                    value,
                    BaudRateVocabulary))
            {
                Code = Diagnostics.ParseDiagnosticCodes.XddUnknownBaudRate
            };
        }

        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            Diagnostics.ParseDiagnosticCodes.XddUnknownBaudRate,
            path: string.Empty,
            rawValue: value,
            coercedTo: "0",
            message: string.Format(
                CultureInfo.InvariantCulture,
                "Unknown baud-rate string '{0}'. Expected one of: {1}. Treated as 0.",
                value,
                BaudRateVocabulary)));

        return 0;
    }

    /// <summary>Recognises the CiA 311 baud-rate vocabulary (case-insensitive, surrounding whitespace ignored).</summary>
    internal static bool TryParseKnownBaudRate(string value, out ushort kbps)
    {
        kbps = 0;
        value = value.Trim();
        if (value.Equals("10 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 10;
        else if (value.Equals("20 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 20;
        else if (value.Equals("50 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 50;
        else if (value.Equals("100 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 100;
        else if (value.Equals("125 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 125;
        else if (value.Equals("250 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 250;
        else if (value.Equals("500 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 500;
        else if (value.Equals("800 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 800;
        else if (value.Equals("1000 Kbps", StringComparison.OrdinalIgnoreCase)) kbps = 1000;
        return kbps != 0;
    }

    /// <summary>
    /// When <paramref name="raw"/> is non-empty and <paramref name="parsed"/> is
    /// <see langword="false"/>, either ignore (lenient) or throw
    /// <see cref="EdsParseException"/> (strict) with attribute context.
    /// </summary>
    internal static void RejectFailedNumericAttribute(string? raw, bool parsed, string attributeName)
    {
        RejectFailedIntegerAttribute(raw, parsed, attributeName, signed: false);
    }

    /// <summary>
    /// Like <see cref="RejectFailedNumericAttribute"/>, but the diagnostic describes a
    /// signed integer (for attributes parsed via <c>long.TryParse</c>).
    /// </summary>
    internal static void RejectFailedSignedNumericAttribute(string? raw, bool parsed, string attributeName)
    {
        RejectFailedIntegerAttribute(raw, parsed, attributeName, signed: true);
    }

    private static void RejectFailedIntegerAttribute(
        string? raw,
        bool parsed,
        string attributeName,
        bool signed)
    {
        if (string.IsNullOrEmpty(raw) || parsed)
            return;

        Diagnostics.ParseDiagnosticScope.Report(new Diagnostics.ParseDiagnostic(
            Diagnostics.ParseSeverity.Warning,
            Diagnostics.ParseDiagnosticCodes.XddInvalidNumericAttribute,
            path: attributeName,
            rawValue: raw,
            message: string.Format(
                CultureInfo.InvariantCulture,
                signed
                    ? "Invalid {0} '{1}'. Value cannot be parsed as a signed integer. The attribute is ignored."
                    : "Invalid {0} '{1}'. Value cannot be parsed as an unsigned integer. The attribute is ignored.",
                attributeName,
                raw)));

        if (!StrictParsingScope.IsEnabled)
            return;

        throw new EdsParseException(
            string.Format(
                CultureInfo.InvariantCulture,
                signed
                    ? "Invalid {0} '{1}'. Value cannot be parsed as a signed integer."
                    : "Invalid {0} '{1}'. Value cannot be parsed as an unsigned integer.",
                attributeName,
                raw))
        {
            Code = Diagnostics.ParseDiagnosticCodes.XddInvalidNumericAttribute
        };
    }

    /// <summary>
    /// Returns the trimmed attribute value, or <see langword="null"/> when absent.
    /// Collapses XML Schema surrounding whitespace for integer-derived types.
    /// </summary>
    internal static string? GetTrimmedAttributeValue(XElement element, string localName)
    {
        var attr = element.Attribute(localName);
        if (attr == null)
            return null;

        return attr.Value.Trim();
    }

    internal static string ConvertXsdDateToEds(string xsdDate)
        => Writers.XddFormatHelper.ConvertXsdDateToEds(xsdDate);
}
