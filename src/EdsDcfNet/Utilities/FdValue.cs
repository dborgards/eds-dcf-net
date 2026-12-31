namespace EdsDcfNet.Utilities;

using System.Globalization;
using System.Text;

/// <summary>CiA 1311-1 Annex C. File references are data, never input paths.</summary>
internal static class FdValue
{
    internal static bool IsNumeric(ushort type) => CanOpenDataType.IsSigned(type) || CanOpenDataType.IsUnsigned(type)
        || type is CanOpenDataType.Real32 or CanOpenDataType.Real64;

    internal static string? Resolve(string? actual, string? initial, ushort? type)
        => type is { } t && IsNumeric(t) && string.IsNullOrWhiteSpace(actual) ? initial : actual ?? initial;

    internal static uint? NodeIdOffset(string text)
    {
        const string prefix = "$NODEID+0x";
        return text.Length <= prefix.Length + 8 && text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(text[prefix.Length..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var offset)
            && offset <= uint.MaxValue - CanOpenNodeId.MaxValue ? offset : null;
    }

    internal static object? Parse(string text, ushort type, byte? nodeId = null)
    {
        if (text.Length == 0 || (IsNumeric(type) && string.IsNullOrWhiteSpace(text)))
            return type switch
            {
                CanOpenDataType.UnicodeString or CanOpenDataType.VisibleString => string.Empty,
                CanOpenDataType.OctetString or CanOpenDataType.Domain => Array.Empty<byte>(),
                _ => null
            };
        if (type is CanOpenDataType.Domain or CanOpenDataType.OctetString or CanOpenDataType.UnicodeString)
        {
            if (type != CanOpenDataType.UnicodeString && text.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                return text;
            var width = type == CanOpenDataType.UnicodeString ? 4 : 2;
            if (text.Length % width != 0 || (text.Length > 0 && !HexDigits.IsHexDigitsOnly(text)))
                throw new FormatException("Invalid FD hex value.");
            if (width == 2)
                return CanOpenValueConverter.Parse(text, CanOpenDataType.OctetString);
            var result = new StringBuilder(text.Length / 4);
            for (var i = 0; i < text.Length; i += 4)
                result.Append((char)ushort.Parse(
#if NETSTANDARD2_0
                    text.Substring(i, 4),
#else
                    text.AsSpan(i, 4),
#endif
                    NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            return result.ToString();
        }

        if (nodeId.HasValue && type == CanOpenDataType.Unsigned32 && NodeIdOffset(text).HasValue)
            return CanOpenValueConverter.Parse(text, type, nodeId);
        if (CanOpenDataType.IsSigned(type) || CanOpenDataType.IsUnsigned(type))
        {
            if (!text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                // In XML a leading zero never switches the radix to octal.
                if (CanOpenDataType.IsSigned(type))
                    text = long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                else
                    text = ulong.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            }
        }
        if (type is CanOpenDataType.Real32 or CanOpenDataType.Real64 || CanOpenDataType.IsSigned(type) || CanOpenDataType.IsUnsigned(type))
            return CanOpenValueConverter.Parse(text, type);
        return text;
    }

    internal static string Format(object value, ushort type, bool isBoolean = false)
    {
        if (type == CanOpenDataType.Boolean)
            throw new NotSupportedException("Type 0001h is reserved in CANopen FD.");
        if (isBoolean)
        {
            if (type != CanOpenDataType.Unsigned8)
                throw new InvalidOperationException("CANopen FD Boolean data requires UNSIGNED8.");
            if (value is bool flag)
                return flag ? "1" : "0";
            var number = CanOpenValueConverter.Format(value, type);
            return number is "0" or "1" ? number : throw new ArgumentOutOfRangeException(nameof(value), "Expected 0 or 1.");
        }

        if (type == CanOpenDataType.UnicodeString && value is string s)
            return string.Concat(s.Select(c => ((ushort)c).ToString("X4", CultureInfo.InvariantCulture)));
        if (type is CanOpenDataType.OctetString or CanOpenDataType.Domain && value is string reference
            && reference.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return reference;
        if (type is CanOpenDataType.OctetString or CanOpenDataType.Domain && value is byte[] data)
            {
#if NETSTANDARD2_0
            return BitConverter.ToString(data).Replace("-", "");
#else
            return Convert.ToHexString(data);
#endif
        }
        return CanOpenValueConverter.Format(value, type);
    }
}
