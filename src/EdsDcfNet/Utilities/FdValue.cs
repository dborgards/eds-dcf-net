namespace EdsDcfNet.Utilities;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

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

    // Keep representable legacy spellings on import. Check Annex C on strict
    // input and model validation, in addition to the ordinary range checks.
    internal static object? ParseChecked(string text, ushort type)
    {
        var valid = type switch
        {
            CanOpenDataType.VisibleString => text.All(c => c is >= ' ' and <= '~'),
            CanOpenDataType.Real32 or CanOpenDataType.Real64 =>
                Regex.IsMatch(text, @"\A[+-]?[0-9]+\.[0-9]+(?:[Ee][+-]?[0-9]+)?\z"),
            CanOpenDataType.Domain or CanOpenDataType.OctetString when text.StartsWith("file:", StringComparison.OrdinalIgnoreCase) =>
                IsFileReference(text),
            _ when CanOpenDataType.IsSigned(type) => Regex.IsMatch(text, @"\A(?:[+-]?[0-9]+|0x[0-9a-fA-F]+)\z"),
            _ when CanOpenDataType.IsUnsigned(type) => Regex.IsMatch(text, @"\A(?:[0-9]+|0x[0-9a-fA-F]+)\z"),
            _ => true
        };
        if (!valid)
            throw new FormatException("Invalid CANopen FD value syntax.");
        return Parse(text, type);
    }

    // Only the compatibility validator calls this after a syntax failure.
    // Never rewrite the model, resolve the URI or relax typed setters.
    internal static bool IsLegacyText(string text, ushort type)
    {
        if (type == CanOpenDataType.VisibleString)
        {
            if (text.Any(char.IsControl))
                return false;
            try { System.Xml.XmlConvert.VerifyXmlChars(text); }
            catch (System.Xml.XmlException) { return false; }
            return true;
        }

        if (type is not (CanOpenDataType.OctetString or CanOpenDataType.Domain)
            || !text.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(text[5..]))
            return false;

        // Check the original URI grammar with a non-hex placeholder for each
        // printable character needing escaping. This cannot repair a broken %HH.
        var syntax = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c <= 0x7F)
            {
                syntax.Append(c == ' ' ? '_' : c);
                continue;
            }

            var category = CharUnicodeInfo.GetUnicodeCategory(text, i);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)
                return false;
            if (char.IsHighSurrogate(c))
                i++;
            syntax.Append('_');
        }
        return IsFileReference(syntax.ToString());
    }

    private static bool IsFileReference(string text)
    {
        // Annex C allows local relative references such as file:sample.
        // Validate escaping without resolving or opening the referenced file.
        return Regex.IsMatch(text, @"\A[fF][iI][lL][eE]:(?:[a-zA-Z0-9/._~!$&'()*+,;=:@-]|%[0-9a-fA-F]{2})+\z")
            && !text.Equals("file://", StringComparison.OrdinalIgnoreCase);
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
        {
            return CheckedText(reference);
        }
        if (type is CanOpenDataType.OctetString or CanOpenDataType.Domain && value is byte[] data)
            {
#if NETSTANDARD2_0
            return BitConverter.ToString(data).Replace("-", "");
#else
            return Convert.ToHexString(data);
#endif
        }
        var formatted = CanOpenValueConverter.Format(value, type);
        if (type == CanOpenDataType.VisibleString)
            return CheckedText(formatted);
        if (type is CanOpenDataType.Real32 or CanOpenDataType.Real64 && formatted.IndexOf('.') < 0)
        {
            var exponent = formatted.IndexOf('E');
            return exponent < 0 ? formatted + ".0" : formatted.Insert(exponent, ".0");
        }
        return formatted;

        string CheckedText(string text)
        {
            try { ParseChecked(text, type); }
            catch (FormatException ex) { throw new ArgumentException(ex.Message, nameof(value), ex); }
            return text;
        }
    }
}
