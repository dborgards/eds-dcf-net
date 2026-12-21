namespace EdsDcfNet.Mcp;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using ModelContextProtocol;

/// <summary>Formatting and parsing of object addresses and CANopen names.</summary>
internal static class Hex
{
    /// <summary><c>0x1018</c>.</summary>
    public static string Index(ushort index) => "0x" + index.ToString("X4", CultureInfo.InvariantCulture);

    /// <summary><c>0x1018:01</c>.</summary>
    public static string Address(ushort index, byte subIndex) =>
        Index(index) + ":" + subIndex.ToString("X2", CultureInfo.InvariantCulture);

    /// <summary><c>0x00000180</c>.</summary>
    public static string Value32(uint value) => "0x" + value.ToString("X8", CultureInfo.InvariantCulture);

    /// <summary>
    /// Parses an object address: <c>0x1018</c>, <c>1018</c> (always hexadecimal), <c>0x1018:01</c>,
    /// <c>1018:1</c> or <c>1018sub1</c>. The sub-index part is hexadecimal too.
    /// </summary>
    /// <exception cref="McpException">The text is not an address.</exception>
    public static (ushort Index, byte? SubIndex) ParseAddress(string text)
    {
        var value = (text ?? string.Empty).Trim();
        string indexPart = value;
        string? subPart = null;

        var colon = value.IndexOf(':', StringComparison.Ordinal);
        var sub = value.IndexOf("sub", StringComparison.OrdinalIgnoreCase);
        if (colon >= 0)
        {
            indexPart = value[..colon];
            subPart = value[(colon + 1)..];
        }
        else if (sub > 0)
        {
            indexPart = value[..sub];
            subPart = value[(sub + 3)..];
        }

        if (!TryParseHex(indexPart, 0xFFFF, out var index))
        {
            throw new McpException("'" + text + "' is not an object index. Use hexadecimal, for example 0x1018 or 0x1018:01.");
        }

        if (subPart is null)
        {
            return ((ushort)index, null);
        }

        if (!TryParseHex(subPart, 0xFF, out var subIndex))
        {
            throw new McpException("'" + text + "' has no valid sub-index. Use hexadecimal 00..FF, for example 0x1018:01.");
        }

        return ((ushort)index, (byte)subIndex);
    }

    private static bool TryParseHex(string text, uint max, out uint value)
    {
        var digits = text.Trim();
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            digits = digits[2..];
        }

        return uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value) &&
               digits.Length > 0 && value <= max;
    }

    /// <summary>CiA 306 object code name (<c>VAR</c>, <c>ARRAY</c>, <c>RECORD</c>, ...).</summary>
    public static string ObjectType(byte objectType) => objectType switch
    {
        0x0 => "NULL",
        0x2 => "DOMAIN",
        0x5 => "DEFTYPE",
        0x6 => "DEFSTRUCT",
        0x7 => "VAR",
        0x8 => "ARRAY",
        0x9 => "RECORD",
        _ => "0x" + objectType.ToString("X2", CultureInfo.InvariantCulture),
    };

    /// <summary>Data type name (<c>UNSIGNED32</c>) or its index when it is not a standard type.</summary>
    public static string? DataType(ushort? dataType) =>
        dataType is { } type ? CanOpenDataType.GetName(type) ?? Index(type) : null;

    /// <summary>CiA 306 access type keyword (<c>ro</c>, <c>rw</c>, <c>rww</c>, ...).</summary>
    public static string Access(AccessType access) => ValueConverter.AccessTypeToString(access);
}
