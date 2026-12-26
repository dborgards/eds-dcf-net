namespace EdsDcfNet.Utilities;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

/// <summary>
/// Converts CANopen Object Dictionary values between their EDS/DCF string representation
/// and the corresponding .NET type defined by the CANopen data type index.
/// </summary>
public static class CanOpenValueConverter
{
    private const string DomainNotSupportedMessage =
        "CANopen data type 0x000F (DOMAIN) is not supported for typed value conversion. " +
        "DCF DOMAIN payloads are referenced through CanOpenObject.UploadFile and " +
        "CanOpenObject.DownloadFile rather than an inline ParameterValue; access those " +
        "properties directly.";
    /// <summary>
    /// Parses an Object Dictionary value according to its CANopen data type index.
    /// </summary>
    /// <param name="value">The textual EDS/DCF value.</param>
    /// <param name="dataType">The CANopen data type index.</param>
    /// <param name="nodeId">
    /// Optional node ID used to evaluate <c>$NODEID</c> formulas such as <c>$NODEID+0x200</c>.
    /// Required when <paramref name="value"/> contains a <c>$NODEID</c> expression.
    /// </param>
    /// <returns>The value represented by the corresponding .NET type.</returns>
    /// <remarks>
    /// Integer values may use decimal, hexadecimal (<c>0x</c>), octal notation
    /// (leading <c>0</c> + digit, C-style / CiA DS 306 — <c>010</c> is 8, not 10), or
    /// <c>$NODEID</c> formulas. Empty or whitespace-only integer literals are treated as zero.
    /// REAL32/REAL64 values must be finite: <c>NaN</c> and literals that saturate to infinity
    /// (for example <c>3.5e40</c> for REAL32) are rejected because EDS/DCF has no
    /// interoperable representation for them.
    /// OCTET_STRING values are returned as <see cref="byte"/> arrays when written as
    /// hexadecimal literals. DOMAIN is not supported because DCF files reference its payload
    /// through <c>UploadFile</c>/<c>DownloadFile</c> instead of an inline value.
    /// TIME_OF_DAY and TIME_DIFFERENCE currently remain unsupported
    /// because their file representation does not provide a universally interoperable mapping.
    /// </remarks>
    public static object Parse(string value, ushort dataType, byte? nodeId = null)
    {
        EnsureNotNull(value, nameof(value));

        return dataType switch
        {
            CanOpenDataType.Boolean => ParseBoolean(value),
            CanOpenDataType.Integer8 => (sbyte)ParseSignedInteger(value, BitLength(CanOpenDataType.Integer8), nodeId),
            CanOpenDataType.Integer16 => (short)ParseSignedInteger(value, BitLength(CanOpenDataType.Integer16), nodeId),
            CanOpenDataType.Integer32 => (int)ParseSignedInteger(value, BitLength(CanOpenDataType.Integer32), nodeId),
            CanOpenDataType.Unsigned8 => (byte)ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned8), nodeId),
            CanOpenDataType.Unsigned16 => (ushort)ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned16), nodeId),
            CanOpenDataType.Unsigned32 => (uint)ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned32), nodeId),
            CanOpenDataType.Real32 => ParseReal32(value),
            CanOpenDataType.VisibleString => value,
            CanOpenDataType.OctetString => ParseByteString(value),
            CanOpenDataType.UnicodeString => value,
            CanOpenDataType.Integer24 => (int)ParseSignedInteger(value, BitLength(CanOpenDataType.Integer24), nodeId),
            CanOpenDataType.Real64 => ParseReal64(value),
            CanOpenDataType.Integer40 => ParseSignedInteger(value, BitLength(CanOpenDataType.Integer40), nodeId),
            CanOpenDataType.Integer48 => ParseSignedInteger(value, BitLength(CanOpenDataType.Integer48), nodeId),
            CanOpenDataType.Integer56 => ParseSignedInteger(value, BitLength(CanOpenDataType.Integer56), nodeId),
            CanOpenDataType.Integer64 => ParseSignedInteger(value, BitLength(CanOpenDataType.Integer64), nodeId),
            CanOpenDataType.Unsigned24 => (uint)ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned24), nodeId),
            CanOpenDataType.Unsigned40 => ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned40), nodeId),
            CanOpenDataType.Unsigned48 => ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned48), nodeId),
            CanOpenDataType.Unsigned56 => ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned56), nodeId),
            CanOpenDataType.Unsigned64 => ParseUnsignedInteger(value, BitLength(CanOpenDataType.Unsigned64), nodeId),
            CanOpenDataType.TimeOfDay or CanOpenDataType.TimeDifference => throw new NotSupportedException(
                "CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + " does not have a universally interoperable EDS/DCF to .NET mapping."),
            CanOpenDataType.Domain => throw new NotSupportedException(DomainNotSupportedMessage),
            _ => throw new NotSupportedException("CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + " is not supported for typed value conversion.")
        };
    }

    /// <summary>
    /// Fixed conversion width for an integer data type, derived from
    /// <see cref="CanOpenDataType.TryGetBitLength"/> so the converter and the public metadata
    /// table cannot drift apart. Only reached for fixed-width integer types.
    /// </summary>
    [ExcludeFromCodeCoverage] // the throw is unreachable: every call site passes a fixed-width constant
    private static int BitLength(ushort dataType) =>
        CanOpenDataType.TryGetBitLength(dataType)
        ?? throw new NotSupportedException(
            "CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + " has no fixed bit length and cannot be converted as an integer.");

    /// <summary>
    /// Formats a .NET value according to its CANopen data type index for storage in an EDS/DCF model.
    /// </summary>
    /// <remarks>
    /// REAL32/REAL64 values must be finite. <c>NaN</c> and infinities are rejected, including
    /// inputs that only become infinite through the narrowing conversion (for example
    /// <see cref="double.MaxValue"/> for a REAL32 entry), so a value that cannot be represented
    /// is never persisted as <c>Infinity</c>.
    /// </remarks>
    public static string Format(object value, ushort dataType)
    {
        EnsureNotNull(value, nameof(value));

        try
        {
            return dataType switch
            {
                CanOpenDataType.Boolean => FormatBoolean(value),
                CanOpenDataType.Integer8 => FormatSigned(value, BitLength(CanOpenDataType.Integer8)),
                CanOpenDataType.Integer16 => FormatSigned(value, BitLength(CanOpenDataType.Integer16)),
                CanOpenDataType.Integer32 => FormatSigned(value, BitLength(CanOpenDataType.Integer32)),
                CanOpenDataType.Unsigned8 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned8)),
                CanOpenDataType.Unsigned16 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned16)),
                CanOpenDataType.Unsigned32 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned32)),
                CanOpenDataType.Real32 => FormatReal32(value),
                CanOpenDataType.VisibleString or CanOpenDataType.UnicodeString => value as string
                    ?? throw new InvalidCastException("VISIBLE_STRING and UNICODE_STRING values must be supplied as strings."),
                CanOpenDataType.OctetString => FormatByteString(value),
                CanOpenDataType.Integer24 => FormatSigned(value, BitLength(CanOpenDataType.Integer24)),
                CanOpenDataType.Real64 => FormatReal64(value),
                CanOpenDataType.Integer40 => FormatSigned(value, BitLength(CanOpenDataType.Integer40)),
                CanOpenDataType.Integer48 => FormatSigned(value, BitLength(CanOpenDataType.Integer48)),
                CanOpenDataType.Integer56 => FormatSigned(value, BitLength(CanOpenDataType.Integer56)),
                CanOpenDataType.Integer64 => FormatSigned(value, BitLength(CanOpenDataType.Integer64)),
                CanOpenDataType.Unsigned24 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned24)),
                CanOpenDataType.Unsigned40 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned40)),
                CanOpenDataType.Unsigned48 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned48)),
                CanOpenDataType.Unsigned56 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned56)),
                CanOpenDataType.Unsigned64 => FormatUnsigned(value, BitLength(CanOpenDataType.Unsigned64)),
                CanOpenDataType.TimeOfDay or CanOpenDataType.TimeDifference => throw new NotSupportedException(
                    "CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + " does not have a universally interoperable EDS/DCF to .NET mapping."),
                CanOpenDataType.Domain => throw new NotSupportedException(DomainNotSupportedMessage),
                _ => throw new NotSupportedException("CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + " is not supported for typed value conversion.")
            };
        }
        catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException)
        {
            throw new ArgumentException(
                "Value '" + Convert.ToString(value, CultureInfo.InvariantCulture) + "' cannot be represented by CANopen data type 0x" + dataType.ToString("X4", CultureInfo.InvariantCulture) + ".",
                nameof(value),
                ex);
        }
    }

    private static bool ParseBoolean(string value)
    {
        var normalized = value.Trim();
        if (normalized == "1"
            || normalized.Equals("true", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("yes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (normalized == "0"
            || normalized.Equals("false", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("no", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        throw new FormatException($"'{value}' is not a valid CANopen BOOLEAN value.");
    }

    private static string FormatBoolean(object value)
    {
        if (value is bool boolean)
        {
            return boolean ? "1" : "0";
        }

        // Accept numeric 0/1 only; any other number is outside the CANopen BOOLEAN value range.
        // Fractional inputs must be rejected before conversion so 0.25 does not round to 0.
        EnsureIntegral(value);
        var numeric = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        return numeric switch
        {
            0 => "0",
            1 => "1",
            _ => throw new OverflowException("Value " + numeric.ToString(CultureInfo.InvariantCulture) + " is outside the CANopen BOOLEAN value range (0 or 1).")
        };
    }

    private static long ParseSignedInteger(string value, int bits, byte? nodeId)
    {
        var trimmed = value.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return 0;
        }

        long result;
        if (NodeIdFormula.IsFormula(trimmed))
        {
            result = EvaluateSignedNodeIdFormula(trimmed, nodeId);
            ValidateSignedRange(result, bits);
            return result;
        }

        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var raw = ulong.Parse(trimmed[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            ValidateUnsignedRange(raw, bits);
            if (bits < 64 && (raw & (1UL << (bits - 1))) != 0)
            {
                result = (long)(raw - (1UL << bits));
            }
            else
            {
                result = unchecked((long)raw);
            }
        }
        else if (IsOctal(trimmed))
        {
            var raw = Convert.ToUInt64(trimmed, 8);
            ValidateUnsignedRange(raw, bits);
            result = bits < 64 && (raw & (1UL << (bits - 1))) != 0
                ? (long)(raw - (1UL << bits))
                : unchecked((long)raw);
        }
        else
        {
            result = long.Parse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture);
            ValidateSignedRange(result, bits);
        }

        return result;
    }

    private static ulong ParseUnsignedInteger(string value, int bits, byte? nodeId)
    {
        var trimmed = value.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return 0;
        }

        ulong result;
        if (NodeIdFormula.IsFormula(trimmed))
        {
            result = EvaluateUnsignedNodeIdFormula(trimmed, nodeId);
        }
        else if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            result = ParseUnsignedLiteral(trimmed);
        }
        else if (IsOctal(trimmed))
        {
            result = ParseUnsignedLiteral(trimmed);
        }
        else
        {
            result = ParseUnsignedLiteral(trimmed);
        }

        ValidateUnsignedRange(result, bits);
        return result;
    }

    private static string FormatSigned(object value, int bits)
    {
        EnsureIntegral(value);
        var converted = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        ValidateSignedRange(converted, bits);
        return converted.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatUnsigned(object value, int bits)
    {
        EnsureIntegral(value);
        var converted = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        ValidateUnsignedRange(converted, bits);
        return converted.ToString(CultureInfo.InvariantCulture);
    }

    private static void EnsureIntegral(object value)
    {
        if (value is float or double or decimal)
        {
            throw new InvalidCastException(
                "Value '" + Convert.ToString(value, CultureInfo.InvariantCulture) + "' is a floating-point number and cannot be stored in an integer CANopen data type without loss.");
        }

        // Only genuine integral numeric types are allowed. bool, char, strings, and other
        // convertible types must be rejected: BOOLEAN is a separate CANopen data type, so
        // e.g. SetParameterValue(index, true) must not silently write 1 to an UNSIGNED8.
        if (value is not (sbyte or byte or short or ushort or int or uint or long or ulong))
        {
            throw new InvalidCastException(
                $"Value of type {value.GetType().Name} cannot be stored in an integer CANopen data type. " +
                "Provide an integral numeric value.");
        }
    }

    private static string FormatReal32(object value)
    {
        EnsureNumeric(value);
        var converted = Convert.ToSingle(value, CultureInfo.InvariantCulture);
        EnsureFiniteReal(float.IsNaN(converted), float.IsInfinity(converted), value, 32);
        return converted.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string FormatReal64(object value)
    {
        EnsureNumeric(value);
        var converted = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        EnsureFiniteReal(double.IsNaN(converted), double.IsInfinity(converted), value, 64);
        return converted.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Parses a REAL32 literal. <c>float.Parse</c> saturates out-of-range literals such as
    /// <c>3.5e40</c> to infinity instead of throwing, so the result is validated explicitly.
    /// </summary>
    private static float ParseReal32(string value)
    {
        var parsed = float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        EnsureFiniteReal(float.IsNaN(parsed), float.IsInfinity(parsed), value.Trim(), 32);
        return parsed;
    }

    /// <summary>
    /// Parses a REAL64 literal. <c>double.Parse</c> saturates out-of-range literals such as
    /// <c>3.5e400</c> to infinity instead of throwing, so the result is validated explicitly.
    /// </summary>
    private static double ParseReal64(string value)
    {
        var parsed = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        EnsureFiniteReal(double.IsNaN(parsed), double.IsInfinity(parsed), value.Trim(), 64);
        return parsed;
    }

    /// <summary>
    /// Rejects REAL32/REAL64 values that are not finite. EDS/DCF stores REAL values as plain
    /// numeric literals, so <c>NaN</c> and infinities have no interoperable representation.
    /// Infinity is reported as <see cref="OverflowException"/> because it is also what a
    /// narrowing conversion silently produces when a wider input such as
    /// <see cref="double.MaxValue"/> exceeds the finite <see cref="float"/> range; without this
    /// check the value would be persisted as <c>Infinity</c>.
    /// </summary>
    private static void EnsureFiniteReal(bool isNaN, bool isInfinity, object value, int bits)
    {
        if (isNaN)
        {
            throw new FormatException("'" + Convert.ToString(value, CultureInfo.InvariantCulture) + "' is not a valid CANopen REAL" + bits.ToString(CultureInfo.InvariantCulture) + " value.");
        }

        if (isInfinity)
        {
            throw new OverflowException("Value '" + Convert.ToString(value, CultureInfo.InvariantCulture) + "' is outside the finite REAL" + bits.ToString(CultureInfo.InvariantCulture) + " range.");
        }
    }

    /// <summary>
    /// Ensures a value destined for a REAL32/REAL64 entry is a genuine numeric type.
    /// bool, char, strings, and other <see cref="IConvertible"/> inputs must be rejected:
    /// BOOLEAN is a separate CANopen data type, so e.g. SetParameterValue(index, true)
    /// must not silently write 1 to a REAL32 object.
    /// </summary>
    private static void EnsureNumeric(object value)
    {
        if (value is not (sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal))
        {
            throw new InvalidCastException(
                $"Value of type {value.GetType().Name} cannot be stored in a REAL CANopen data type. " +
                "Provide a numeric value.");
        }
    }

    private static void ValidateSignedRange(long value, int bits)
    {
        if (bits == 64)
        {
            return;
        }

        var minimum = -(1L << (bits - 1));
        var maximum = (1L << (bits - 1)) - 1;
        if (value < minimum || value > maximum)
        {
            throw new OverflowException("Value " + value.ToString(CultureInfo.InvariantCulture) + " is outside the signed " + bits.ToString(CultureInfo.InvariantCulture) + "-bit range.");
        }
    }

    private static void ValidateUnsignedRange(ulong value, int bits)
    {
        if (bits < 64 && value >= (1UL << bits))
        {
            throw new OverflowException("Value " + value.ToString(CultureInfo.InvariantCulture) + " is outside the unsigned " + bits.ToString(CultureInfo.InvariantCulture) + "-bit range.");
        }
    }

    // Leading 0 + digit → octal (same rule as ValueConverter; see #411 / docs §8.3).
    private static bool IsOctal(string value) =>
        value.Length > 1 && value[0] == '0' && char.IsDigit(value[1]);

    /// <summary>
    /// Parses an unsigned integer literal (decimal, hexadecimal, or octal) into a
    /// <see cref="ulong"/> so 40/48/56/64-bit values are preserved.
    /// </summary>
    private static ulong ParseUnsignedLiteral(string trimmed)
    {
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return ulong.Parse(trimmed[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        }

        if (IsOctal(trimmed))
        {
            return Convert.ToUInt64(trimmed, 8);
        }

        return ulong.Parse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Splits a <c>$NODEID</c> formula into its start value (the node ID, multiplied when the formula
    /// has a factor), its operator and unsigned operand. The operand is
    /// parsed as <see cref="ulong"/> so 40/48/56/64-bit offsets are preserved, and malformed
    /// input consistently surfaces as <see cref="FormatException"/> like other literals in
    /// this converter.
    /// </summary>
    /// <remarks>
    /// CiA 306-1 §6.3 defines <c>IntEntryValue = $NODEID {"+" number}</c>, so several <c>+</c>
    /// offsets are summed into one operand (#560). A single <c>-</c> offset and a
    /// factor (<c>0xFF+2*$NODEID</c>) are EdsDcfNet extensions; mixing operators is rejected.
    /// </remarks>
    private static (ulong Start, char? Operator, ulong Operand) SplitNodeIdFormula(string formula, byte? nodeId)
    {
        if (!nodeId.HasValue)
        {
            throw new NotSupportedException(
                $"Cannot evaluate $NODEID formula '{formula}' without a node ID context.");
        }

        ulong start = nodeId.Value;
        if (NodeIdFormula.TrySplitFactor(formula, out var factor, out var offsets))
        {
            try
            {
                return (checked(ParseUnsignedLiteral(factor) * start), '+', Sum(offsets));
            }
            catch (OverflowException ex)
            {
                throw Overflow(ex);
            }
        }

        const string token = "$NODEID";
        var suffix = formula[token.Length..].Trim();
        if (suffix.Length == 0)
        {
            return (start, null, 0);
        }

        if (suffix[0] == '-')
        {
            var rightSide = suffix[1..].Trim();
            if (rightSide.Length == 0 || rightSide.Contains('+') || rightSide.Contains('-'))
            {
                throw UnsupportedFormula(formula);
            }

            return (start, '-', ParseUnsignedLiteral(rightSide));
        }

        if (suffix[0] == '+')
        {
            var terms = suffix[1..].Split('+').Select(static t => t.Trim()).ToList();
            if (terms.Exists(static t => t.Length == 0 || t.Contains('-')))
            {
                throw UnsupportedFormula(formula);
            }

            try
            {
                return (start, '+', Sum(terms));
            }
            catch (OverflowException ex)
            {
                throw Overflow(ex);
            }
        }

        throw UnsupportedFormula(formula);

        static ulong Sum(List<string> literals) =>
            literals.Aggregate(0UL, static (sum, literal) => checked(sum + ParseUnsignedLiteral(literal)));

        OverflowException Overflow(OverflowException inner) =>
            new($"$NODEID formula '{formula}' overflows the unsigned 64-bit range.", inner);
    }

    private static FormatException UnsupportedFormula(string formula) =>
        new($"Unsupported $NODEID formula '{formula}'. Expected '$NODEID', '$NODEID+<number>[+<number>...]', '$NODEID-<number>' or '[<number>+]<factor>*$NODEID[+<number>...]'.");

    /// <summary>
    /// Evaluates a <c>$NODEID</c> formula in signed 64-bit arithmetic so subtraction can yield
    /// negative values for signed target types (e.g. <c>$NODEID-2</c> with node ID 1 is -1).
    /// </summary>
    private static long EvaluateSignedNodeIdFormula(string formula, byte? nodeId)
    {
        var (start, op, operand) = SplitNodeIdFormula(formula, nodeId);
        if (start > long.MaxValue)
        {
            throw new OverflowException($"$NODEID formula '{formula}' overflows the signed 64-bit range.");
        }

        var baseValue = (long)start;
        if (op is null)
        {
            return baseValue;
        }

        if (op.Value == '+')
        {
            if (operand > (ulong)(long.MaxValue - baseValue))
            {
                throw new OverflowException($"$NODEID formula '{formula}' overflows the signed 64-bit range.");
            }

            return baseValue + (long)operand;
        }

        if (operand <= (ulong)baseValue)
        {
            return baseValue - (long)operand;
        }

        // The result is negative. Evaluate its magnitude in unsigned space so operands above
        // long.MaxValue still produce valid results, e.g. $NODEID-0x8000000000000000 with node
        // ID 1 is -9223372036854775807, which fits in a signed 64-bit value.
        const ulong maximumNegativeMagnitude = (ulong)long.MaxValue + 1;
        var magnitude = operand - (ulong)baseValue;
        if (magnitude > maximumNegativeMagnitude)
        {
            throw new OverflowException($"$NODEID formula '{formula}' underflows the signed 64-bit range.");
        }

        return magnitude == maximumNegativeMagnitude ? long.MinValue : -(long)magnitude;
    }

    /// <summary>
    /// Evaluates a <c>$NODEID</c> formula in unsigned 64-bit arithmetic so 40/48/56/64-bit
    /// offsets are preserved. Subtraction below zero raises <see cref="OverflowException"/>.
    /// </summary>
    private static ulong EvaluateUnsignedNodeIdFormula(string formula, byte? nodeId)
    {
        var (start, op, operand) = SplitNodeIdFormula(formula, nodeId);
        return op switch
        {
            null => start,
            '+' => checked(start + operand),
            _ => start >= operand
                ? start - operand
                : throw new OverflowException($"$NODEID formula '{formula}' underflows the unsigned value range.")
        };
    }

    private static byte[] ParseByteString(string value)
    {
        var normalized = value.Trim();
        if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[2..];
        }

        normalized = normalized.Replace(" ", string.Empty).Replace("-", string.Empty);
        if (normalized.Length % 2 != 0)
        {
            throw new FormatException("A CANopen byte string must contain an even number of hexadecimal digits.");
        }

        var result = new byte[normalized.Length / 2];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = (byte)((ParseHexDigit(normalized[i * 2]) << 4) | ParseHexDigit(normalized[(i * 2) + 1]));
        }

        return result;
    }

    // CiA 306-1 v1.4.0 section 6.3: octet strings are stored as hexadecimal bytes without a
    // leading "0x"; Parse still accepts both forms.
    private static string FormatByteString(object value)
    {
        if (value is not byte[] bytes)
        {
            // DOMAIN (0x000F) is rejected earlier with NotSupportedException, so OCTET_STRING
            // is the only data type that reaches this conversion. Do not mention DOMAIN here:
            // it misleads callers debugging a type mismatch.
            throw new InvalidCastException(
                "OCTET_STRING values must be supplied as byte arrays, but a value of type " +
                $"{value.GetType().Name} was provided.");
        }

        if (bytes.Length == 0)
        {
            // An empty string means "not set" (typed reads fall back to DefaultValue, writers omit
            // the key), and CiA 306-1 has no other textual form for zero bytes. Keep the bare "0x"
            // marker, which Parse reads back as an empty array, so an explicit empty value stays
            // distinguishable.
            return "0x";
        }

        const string hexDigits = "0123456789ABCDEF";
        var chars = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            chars[i * 2] = hexDigits[bytes[i] >> 4];
            chars[(i * 2) + 1] = hexDigits[bytes[i] & 0x0F];
        }

        return new string(chars);
    }

    private static int ParseHexDigit(char value)
    {
        if (value >= '0' && value <= '9')
        {
            return value - '0';
        }

        if (value >= 'A' && value <= 'F')
        {
            return value - 'A' + 10;
        }

        if (value >= 'a' && value <= 'f')
        {
            return value - 'a' + 10;
        }

        throw new FormatException($"'{value}' is not a hexadecimal digit.");
    }

    private static void EnsureNotNull(object? value, string parameterName)
    {
        if (value == null)
        {
            throw new ArgumentNullException(parameterName);
        }
    }
}
