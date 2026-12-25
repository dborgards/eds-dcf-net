namespace EdsDcfNet.Tests.Utilities;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using EdsDcfNet.Utilities;
using AwesomeAssertions;
using Xunit;

public class ValueConverterTests
{
    #region ParseInteger Tests

    [Theory]
    [InlineData("0", 0u)]
    [InlineData("1", 1u)]
    [InlineData("123", 123u)]
    [InlineData("65535", 65535u)]
    [InlineData("4294967295", 4294967295u)]
    public void ParseInteger_DecimalValues_ParsesCorrectly(string input, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("0x0", 0u)]
    [InlineData("0x1", 1u)]
    [InlineData("0xFF", 255u)]
    [InlineData("0x100", 256u)]
    [InlineData("0x1000", 4096u)]
    [InlineData("0xFFFF", 65535u)]
    [InlineData("0x00000191", 401u)]
    [InlineData("0X1A", 26u)] // Uppercase X
    public void ParseInteger_HexadecimalValues_ParsesCorrectly(string input, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("00", 0u)]
    [InlineData("01", 1u)]
    [InlineData("010", 8u)]
    [InlineData("0377", 255u)]
    [InlineData("01000", 512u)]
    public void ParseInteger_OctalValues_ParsesCorrectly(string input, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(input);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Parse_HexLiteralWithSign_ThrowsEdsParseException()
    {
        // Convert.ToUInt32("-1", 16) throws an ArgumentException, not a FormatException.
        foreach (var act in new Action[]
        {
            () => ValueConverter.ParseInteger("0x-1"),
            () => ValueConverter.ParseByte("0x-1"),
            () => ValueConverter.ParseUInt16("0x-1"),
        })
        {
            act.Should().Throw<EdsParseException>();
        }
    }

    /// <summary>
    /// Locks the #411 leading-zero decision: keep C-style octal; hex needs 0x; plain decimal
    /// has no leading zero. Zero-padded decimals are intentionally NOT treated as decimal.
    /// </summary>
    [Theory]
    [InlineData("10", 10u)]      // plain decimal
    [InlineData("010", 8u)]      // octal, not padded decimal 10
    [InlineData("0x10", 16u)]    // hex
    [InlineData("0X10", 16u)]
    public void ParseInteger_LeadingZeroDecision_Matrix_ParsesExpected(string input, uint expected)
    {
        ValueConverter.ParseInteger(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("08")]
    [InlineData("09")]
    public void ParseInteger_PaddedDecimalLookingOctal_ThrowsEdsParseException(string input)
    {
        // "08"/"09" look like zero-padded decimals but are invalid octal under the current rule
        var act = () => ValueConverter.ParseInteger(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage("*octal literal contains characters outside 0-7*");
    }

    [Theory]
    [InlineData("  123  ", 123u)]
    [InlineData("  0xFF  ", 255u)]
    [InlineData("  010  ", 8u)]
    public void ParseInteger_WithWhitespace_TrimsAndParses(string input, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("", 0u)]
    [InlineData("   ", 0u)]
    public void ParseInteger_EmptyOrWhitespace_ReturnsZero(string input, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("$NODEID", 5, 5u)]
    [InlineData("$NODEID   ", 7, 7u)] // Trailing whitespace should still behave like plain $NODEID
    [InlineData("$nodeid", 10, 10u)] // Case insensitive
    [InlineData("$NODEID+0x200", 5, 517u)] // 5 + 512
    [InlineData("$NODEID+0x180", 5, 389u)] // 5 + 384
    [InlineData("$NODEID+512", 10, 522u)] // 10 + 512
    [InlineData("$nodeid+0x200", 5, 517u)] // 5 + 512, lowercase with operator
    [InlineData("$NODEID-0x5", 10, 5u)] // 10 - 5, subtraction operation
    [InlineData("$NODEID+0x200+1", 5, 518u)] // CiA 306 allows several "+" offsets (#560)
    [InlineData("$NODEID + 0x180 + 0x80 + 1", 1, 514u)] // whitespace around operators
    public void ParseInteger_NodeIdFormula_EvaluatesCorrectly(string formula, byte nodeId, uint expected)
    {
        // Act
        var result = ValueConverter.ParseInteger(formula, nodeId);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ParseInteger_NodeIdFormulaWithoutNodeId_ThrowsNotSupportedException()
    {
        // Arrange
        var formula = "$NODEID+0x200";

        // Act
        var act = () => ValueConverter.ParseInteger(formula);

        // Assert
        act.Should().Throw<NotSupportedException>()
            .WithMessage("*Cannot evaluate $NODEID formula*");
    }

    [Theory]
    [InlineData("$NODEID*2")]
    [InlineData("$NODEID+0x200+")]
    [InlineData("$NODEID++1")]
    [InlineData("$NODEID+1-1")]
    [InlineData("$NODEID-1+1")]
    [InlineData("$NODEID-1-1")]
    [InlineData("$NODEID+")]
    [InlineData("$NODEID+   ")]
    [InlineData("$NODEID-")]
    [InlineData("$NODEID-   ")]
    public void ParseInteger_UnsupportedNodeIdFormula_ThrowsEdsParseException(string formula)
    {
        var normalizedFormula = formula.Trim();

        // Act
        var act = () => ValueConverter.ParseInteger(formula, 5);

        // Assert
        act.Should().Throw<EdsParseException>()
            .WithMessage($"*Unsupported $NODEID formula*'{normalizedFormula}'*");
    }

    [Fact]
    public void ParseInteger_NodeIdFormulaWithSeveralOffsets_AtMaxValue()
    {
        // 1 + 0xFFFFFF00 + 0xFE == uint.MaxValue
        ValueConverter.ParseInteger("$NODEID+0xFFFFFF00+0xFE", 1).Should().Be(uint.MaxValue);
    }

    [Fact]
    public void ParseInteger_NodeIdFormulaWithSeveralOffsets_OverflowingSum_ThrowsEdsParseException()
    {
        var act = () => ValueConverter.ParseInteger("$NODEID+0xFFFFFF00+0xFF", 1);

        act.Should().Throw<EdsParseException>().WithMessage("*overflows uint range*");
    }

    #endregion

    #region ParseBoolean Tests

    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("TRUE", true)]
    [InlineData("yes", true)]
    [InlineData("Yes", true)]
    [InlineData("YES", true)]
    public void ParseBoolean_TrueValues_ReturnsTrue(string input, bool expected)
    {
        // Act
        var result = ValueConverter.ParseBoolean(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("0x0", false)]
    [InlineData("0X0", false)]
    [InlineData("0x1", true)]
    [InlineData("0X1", true)]
    [InlineData("  0x1  ", true)]
    public void ParseBoolean_HexTokens_ReturnsExpected(string input, bool expected)
    {
        // Real-world writers (e.g. python-canopen) emit booleans as 0x0/0x1 (#543).
        ValueConverter.ParseBoolean(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("no", false)]
    [InlineData("No", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("2", false)]
    [InlineData("0x2", false)]
    [InlineData("random", false)]
    public void ParseBoolean_FalseValues_ReturnsFalse(string input, bool expected)
    {
        // Act
        var result = ValueConverter.ParseBoolean(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("  1  ", true)]
    [InlineData("  true  ", true)]
    [InlineData("  0  ", false)]
    public void ParseBoolean_WithWhitespace_TrimsAndParses(string input, bool expected)
    {
        // Act
        var result = ValueConverter.ParseBoolean(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("0x2")]
    [InlineData("random")]
    [InlineData("yeah")]
    public void ParseBoolean_UnknownToken_StrictParsing_ThrowsEdsParseException(string input)
    {
        using (StrictParsingScope.Enter(true))
        {
            var act = () => ValueConverter.ParseBoolean(input);
            act.Should().Throw<EdsParseException>()
                .WithMessage("*Unknown boolean token*");
        }
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("no", false)]
    [InlineData("0x0", false)]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("yes", true)]
    [InlineData("0x1", true)]
    public void ParseBoolean_KnownTokens_StrictParsing_Parses(string input, bool expected)
    {
        using (StrictParsingScope.Enter(true))
        {
            ValueConverter.ParseBoolean(input).Should().Be(expected);
        }
    }

    #endregion

    #region ParsePresentFlag Tests

    [Theory]
    [InlineData("0x01", true)]
    [InlineData("0x1", true)]
    [InlineData("0X1", true)]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("yes", true)]
    [InlineData("0x00", false)]
    [InlineData("0x0", false)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("no", false)]
    [InlineData("", false)]
    [InlineData("random", false)]
    public void ParsePresentFlag_KnownVocabulary_ParsesExpected(string input, bool expected)
    {
        ValueConverter.ParsePresentFlag(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("random")]
    [InlineData("0x02")]
    [InlineData("present")]
    public void ParsePresentFlag_UnknownToken_StrictParsing_ThrowsEdsParseException(string input)
    {
        using (StrictParsingScope.Enter(true))
        {
            var act = () => ValueConverter.ParsePresentFlag(input);
            act.Should().Throw<EdsParseException>()
                .WithMessage("*boolean*" + input + "*");
        }
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("0x01", true)]
    [InlineData("0", false)]
    [InlineData("0x00", false)]
    [InlineData("false", false)]
    public void ParsePresentFlag_KnownTokens_StrictParsing_Parses(string input, bool expected)
    {
        using (StrictParsingScope.Enter(true))
        {
            ValueConverter.ParsePresentFlag(input).Should().Be(expected);
        }
    }

    #endregion

    #region ParseByte Tests

    [Theory]
    [InlineData("0", (byte)0)]
    [InlineData("1", (byte)1)]
    [InlineData("255", (byte)255)]
    public void ParseByte_DecimalValues_ParsesCorrectly(string input, byte expected)
    {
        // Act
        var result = ValueConverter.ParseByte(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("0x0", (byte)0)]
    [InlineData("0xFF", (byte)255)]
    [InlineData("0x10", (byte)16)]
    public void ParseByte_HexadecimalValues_ParsesCorrectly(string input, byte expected)
    {
        // Act
        var result = ValueConverter.ParseByte(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("00", (byte)0)]
    [InlineData("010", (byte)8)]
    [InlineData("0377", (byte)255)]
    public void ParseByte_OctalValues_ParsesCorrectly(string input, byte expected)
    {
        // Act
        var result = ValueConverter.ParseByte(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("010", (byte)10)]
    [InlineData("08", (byte)8)]
    [InlineData("012", (byte)12)]
    [InlineData("0", (byte)0)]
    [InlineData("255", (byte)255)]
    [InlineData("", (byte)0)]
    public void ParseByteDecimalPlain_ZeroPaddedAndPlain_StaysDecimal(string input, byte expected)
    {
        ValueConverter.ParseByteDecimalPlain(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("0x0A")]
    [InlineData("1.0")]
    [InlineData("abc")]
    public void ParseByteDecimalPlain_NonDecimal_ThrowsEdsParseException(string input)
    {
        var act = () => ValueConverter.ParseByteDecimalPlain(input);
        act.Should().Throw<EdsParseException>();
    }

    [Theory]
    [InlineData("1.0", (byte)1)]
    [InlineData("1,0", (byte)1)]
    [InlineData("7.3", (byte)7)]
    [InlineData("07.3", (byte)7)]
    [InlineData("07,3", (byte)7)]
    [InlineData("012.5", (byte)12)]
    [InlineData("010.0", (byte)10)]
    [InlineData("12,5", (byte)12)]
    [InlineData("255.1", (byte)255)]
    [InlineData(" 2.0 ", (byte)2)]
    public void ParseByteAllowingMajorMinor_MajorMinorForms_UsesMajor(string input, byte expected)
    {
        ValueConverter.ParseByteAllowingMajorMinor(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("", (byte)0)]
    [InlineData("   ", (byte)0)]
    public void ParseByteAllowingMajorMinor_EmptyOrWhitespace_ReturnsZero(string input, byte expected)
    {
        ValueConverter.ParseByteAllowingMajorMinor(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0x10")]
    [InlineData("010")]
    public void ParseByteAllowingMajorMinor_PlainLiterals_MatchesParseByte(string input)
    {
        ValueConverter.ParseByteAllowingMajorMinor(input).Should().Be(ValueConverter.ParseByte(input));
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1,0,0")]
    [InlineData("1.")]
    [InlineData(",0")]
    [InlineData("1.x")]
    [InlineData("a.0")]
    [InlineData("1./")] // digit check: char < '0'
    [InlineData("1.+")]
    [InlineData("NaN")]
    [InlineData("256.0")] // major overflows byte
    [InlineData("999,1")]
    public void ParseByteAllowingMajorMinor_InvalidForms_ThrowsEdsParseException(string input)
    {
        var act = () => ValueConverter.ParseByteAllowingMajorMinor(input);
        act.Should().Throw<EdsParseException>();
    }

    [Theory]
    [InlineData("1. ")] // minor whitespace-only after trim
    [InlineData("1, ")]
    [InlineData(" .0")] // major whitespace-only after trim (caller may not pre-trim)
    [InlineData(" ,0")]
    public void TrySplitMajorMinorDecimal_WhitespaceOnlySide_ReturnsFalse(string input)
    {
        ValueConverter.TrySplitMajorMinorDecimal(input, out var major).Should().BeFalse();
        major.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", (byte)0)]
    [InlineData("   ", (byte)0)]
    public void ParseByte_EmptyOrWhitespace_ReturnsZero(string input, byte expected)
    {
        // Act
        var result = ValueConverter.ParseByte(input);

        // Assert
        result.Should().Be(expected);
    }

    #endregion

    #region ParseUInt16 Tests

    [Theory]
    [InlineData("0", (ushort)0)]
    [InlineData("1", (ushort)1)]
    [InlineData("65535", (ushort)65535)]
    public void ParseUInt16_DecimalValues_ParsesCorrectly(string input, ushort expected)
    {
        // Act
        var result = ValueConverter.ParseUInt16(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("0x0", (ushort)0)]
    [InlineData("0xFFFF", (ushort)65535)]
    [InlineData("0x1000", (ushort)4096)]
    public void ParseUInt16_HexadecimalValues_ParsesCorrectly(string input, ushort expected)
    {
        // Act
        var result = ValueConverter.ParseUInt16(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("00", (ushort)0)]
    [InlineData("010", (ushort)8)]
    [InlineData("0177777", (ushort)65535)]
    public void ParseUInt16_OctalValues_ParsesCorrectly(string input, ushort expected)
    {
        // Act
        var result = ValueConverter.ParseUInt16(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("", (ushort)0)]
    [InlineData("   ", (ushort)0)]
    public void ParseUInt16_EmptyOrWhitespace_ReturnsZero(string input, ushort expected)
    {
        // Act
        var result = ValueConverter.ParseUInt16(input);

        // Assert
        result.Should().Be(expected);
    }

    #endregion

    #region ParseAccessType Tests

    [Theory]
    [InlineData("ro", AccessType.ReadOnly)]
    [InlineData("RO", AccessType.ReadOnly)]
    [InlineData("Ro", AccessType.ReadOnly)]
    [InlineData("  ro  ", AccessType.ReadOnly)]
    public void ParseAccessType_ReadOnly_ReturnsReadOnly(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("wo", AccessType.WriteOnly)]
    [InlineData("WO", AccessType.WriteOnly)]
    public void ParseAccessType_WriteOnly_ReturnsWriteOnly(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("rw", AccessType.ReadWrite)]
    [InlineData("RW", AccessType.ReadWrite)]
    public void ParseAccessType_ReadWrite_ReturnsReadWrite(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("rwr", AccessType.ReadWriteInput)]
    [InlineData("RWR", AccessType.ReadWriteInput)]
    public void ParseAccessType_ReadWriteInput_ReturnsReadWriteInput(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("rww", AccessType.ReadWriteOutput)]
    [InlineData("RWW", AccessType.ReadWriteOutput)]
    public void ParseAccessType_ReadWriteOutput_ReturnsReadWriteOutput(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("const", AccessType.Constant)]
    [InlineData("CONST", AccessType.Constant)]
    [InlineData("Const", AccessType.Constant)]
    public void ParseAccessType_Constant_ReturnsConstant(string input, AccessType expected)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseAccessType_InvalidOrEmpty_ReturnsReadOnly(string? input)
    {
        // Act
        var result = ValueConverter.ParseAccessType(input!);

        // Assert
        result.Should().Be(AccessType.ReadOnly);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("read")]
    public void ParseAccessType_UnknownToken_StrictParsing_ThrowsEdsParseException(string input)
    {
        using (StrictParsingScope.Enter(true))
        {
            var act = () => ValueConverter.ParseAccessType(input);
            act.Should().Throw<EdsParseException>()
                .WithMessage("*Unknown access type token*");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ParseAccessType_EmptyOrNull_StrictParsing_ReturnsReadOnly(string? input)
    {
        using (StrictParsingScope.Enter(true))
        {
            ValueConverter.ParseAccessType(input!).Should().Be(AccessType.ReadOnly);
        }
    }

    [Theory]
    [InlineData("ro", AccessType.ReadOnly)]
    [InlineData("rw", AccessType.ReadWrite)]
    [InlineData("const", AccessType.Constant)]
    public void ParseAccessType_KnownTokens_StrictParsing_Parses(string input, AccessType expected)
    {
        using (StrictParsingScope.Enter(true))
        {
            ValueConverter.ParseAccessType(input).Should().Be(expected);
        }
    }

    #endregion

    #region AccessTypeToString Tests

    [Fact]
    public void AccessTypeToString_ReadOnly_ReturnsRo()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.ReadOnly);

        // Assert
        result.Should().Be("ro");
    }

    [Fact]
    public void AccessTypeToString_WriteOnly_ReturnsWo()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.WriteOnly);

        // Assert
        result.Should().Be("wo");
    }

    [Fact]
    public void AccessTypeToString_ReadWrite_ReturnsRw()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.ReadWrite);

        // Assert
        result.Should().Be("rw");
    }

    [Fact]
    public void AccessTypeToString_ReadWriteInput_ReturnsRwr()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.ReadWriteInput);

        // Assert
        result.Should().Be("rwr");
    }

    [Fact]
    public void AccessTypeToString_ReadWriteOutput_ReturnsRww()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.ReadWriteOutput);

        // Assert
        result.Should().Be("rww");
    }

    [Fact]
    public void AccessTypeToString_Constant_ReturnsConst()
    {
        // Act
        var result = ValueConverter.AccessTypeToString(AccessType.Constant);

        // Assert
        result.Should().Be("const");
    }

    [Fact]
    public void AccessTypeToString_InvalidEnumValue_FallsBackToRo()
    {
        // Act
        var result = ValueConverter.AccessTypeToString((AccessType)999);

        // Assert
        result.Should().Be("ro");
    }

    #endregion

    #region FormatInteger Tests

    [Theory]
    [InlineData(0u, true, "0x0")]
    [InlineData(1u, true, "0x1")]
    [InlineData(255u, true, "0xFF")]
    [InlineData(256u, true, "0x100")]
    [InlineData(4096u, true, "0x1000")]
    [InlineData(65535u, true, "0xFFFF")]
    public void FormatInteger_WithHex_FormatsCorrectly(uint value, bool useHex, string expected)
    {
        // Act
        var result = ValueConverter.FormatInteger(value, useHex);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(0u, false, "0")]
    [InlineData(1u, false, "1")]
    [InlineData(255u, false, "255")]
    [InlineData(65535u, false, "65535")]
    public void FormatInteger_WithoutHex_FormatsDecimal(uint value, bool useHex, string expected)
    {
        // Act
        var result = ValueConverter.FormatInteger(value, useHex);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(0u, "0x0")]
    [InlineData(255u, "0xFF")]
    public void FormatInteger_DefaultParameter_UsesHex(uint value, string expected)
    {
        // Act
        var result = ValueConverter.FormatInteger(value);

        // Assert
        result.Should().Be(expected);
    }

    #endregion

    #region FormatBoolean Tests

    [Fact]
    public void FormatBoolean_True_ReturnsOne()
    {
        // Act
        var result = ValueConverter.FormatBoolean(true);

        // Assert
        result.Should().Be("1");
    }

    [Fact]
    public void FormatBoolean_False_ReturnsZero()
    {
        // Act
        var result = ValueConverter.FormatBoolean(false);

        // Assert
        result.Should().Be("0");
    }

    #endregion

    #region Round-trip Tests

    [Theory]
    [InlineData("ro")]
    [InlineData("wo")]
    [InlineData("rw")]
    [InlineData("rwr")]
    [InlineData("rww")]
    [InlineData("const")]
    public void AccessType_RoundTrip_PreservesValue(string input)
    {
        // Act
        var accessType = ValueConverter.ParseAccessType(input);
        var output = ValueConverter.AccessTypeToString(accessType);

        // Assert
        output.Should().Be(input);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Boolean_RoundTrip_PreservesValue(bool input)
    {
        // Act
        var formatted = ValueConverter.FormatBoolean(input);
        var parsed = ValueConverter.ParseBoolean(formatted);

        // Assert
        parsed.Should().Be(input);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(255u)]
    [InlineData(65535u)]
    [InlineData(4294967295u)]
    public void Integer_HexRoundTrip_PreservesValue(uint input)
    {
        // Act
        var formatted = ValueConverter.FormatInteger(input, useHex: true);
        var parsed = ValueConverter.ParseInteger(formatted);

        // Assert
        parsed.Should().Be(input);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(255u)]
    [InlineData(65535u)]
    public void Integer_DecimalRoundTrip_PreservesValue(uint input)
    {
        // Act
        var formatted = ValueConverter.FormatInteger(input, useHex: false);
        var parsed = ValueConverter.ParseInteger(formatted);

        // Assert
        parsed.Should().Be(input);
    }

    #endregion

    #region Invalid Value Tests

    [Theory]
    [InlineData("0x100000000", "*hexadecimal literal*", "*outside the representable range*")]
    [InlineData("040000000000", "*octal literal*", "*outside the representable range*")]
    [InlineData("4294967296", "*decimal literal*", "*outside the representable range*")]
    [InlineData("+4294967296", "*decimal literal*", "*outside the representable range*")]
    [InlineData("-1", "*decimal literal*", "*outside the representable range*")]
    [InlineData("12a34", "*decimal literal contains non-digit characters*")]
    public void ParseInteger_InvalidValueWithDiagnostics_ProvidesActionableContext(string input, string expectedFragment1, string? expectedFragment2 = null)
    {
        var act = () => ValueConverter.ParseInteger(input);

        var assertion = act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedFragment1);
        if (expectedFragment2 != null)
        {
            assertion.WithMessage(expectedFragment2);
        }
    }

    [Theory]
    [InlineData("0xZZZZ")]
    [InlineData("0x1FFFFFFFF")]
    [InlineData("not_a_number")]
    [InlineData("999999999999")]
    public void ParseInteger_InvalidValue_ThrowsEdsParseException(string input)
    {
        var act = () => ValueConverter.ParseInteger(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithInnerException<Exception>();
    }

    [Fact]
    public void ParseInteger_InvalidFormat_ErrorMessageDoesNotIncludeOverflowPhrase()
    {
        var act = () => ValueConverter.ParseInteger("0xZZ");

        var ex = act.Should().Throw<EdsParseException>().Which;
        ex.Message.Should().Contain("Invalid uint value");
        ex.Message.Should().Contain("hexadecimal literal");
        ex.Message.Should().NotContain("outside the representable range");
    }

    [Theory]
    [InlineData("0xGGG", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0xAG", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0xag", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x/", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x", "*hexadecimal literal has no digits after the 0x prefix*")]
    [InlineData("0x-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x -1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x\t-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("008", "*octal literal contains characters outside 0-7*")]
    [InlineData("00/", "*octal literal contains characters outside 0-7*")]
    [InlineData("+", "*decimal literal contains non-digit characters*")]
    [InlineData("-", "*decimal literal contains non-digit characters*")]
    public void ParseInteger_InvalidLiteral_ProvidesActionableContext(string input, string expectedMessageFragment)
    {
        var act = () => ValueConverter.ParseInteger(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedMessageFragment)
            .WithInnerException<Exception>();
    }

    [Theory]
    [InlineData("0x100", "*hexadecimal literal*", "*outside the representable range*")]
    [InlineData("0400", "*octal literal*", "*outside the representable range*")]
    public void ParseByte_InvalidValueWithOverflow_ProvidesActionableContext(string input, string expectedFragment1, string expectedFragment2)
    {
        var act = () => ValueConverter.ParseByte(input);
        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedFragment1)
            .WithMessage(expectedFragment2);
    }

    [Theory]
    [InlineData("0x", "*hexadecimal literal has no digits after the 0x prefix*")]
    [InlineData("0x-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x -1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x\t-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0xGGG", "*hexadecimal literal contains non-hex characters*")]
    public void ParseByte_InvalidLiteral_ProvidesActionableContext(string input, string expectedMessageFragment)
    {
        var act = () => ValueConverter.ParseByte(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedMessageFragment)
            .WithInnerException<Exception>();
    }

    [Theory]
    [InlineData("0xZZ")]
    [InlineData("0x1FF")]
    [InlineData("not_a_byte")]
    [InlineData("256")]
    public void ParseByte_InvalidValue_ThrowsEdsParseException(string input)
    {
        var act = () => ValueConverter.ParseByte(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithInnerException<Exception>();
    }

    [Theory]
    [InlineData("0x10000", "*hexadecimal literal*", "*outside the representable range*")]
    [InlineData("0200000", "*octal literal*", "*outside the representable range*")]
    public void ParseUInt16_InvalidValueWithOverflow_ProvidesActionableContext(string input, string expectedFragment1, string expectedFragment2)
    {
        var act = () => ValueConverter.ParseUInt16(input);
        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedFragment1)
            .WithMessage(expectedFragment2);
    }

    [Theory]
    [InlineData("0x", "*hexadecimal literal has no digits after the 0x prefix*")]
    [InlineData("0x-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x -1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0x\t-1", "*hexadecimal literal contains non-hex characters*")]
    [InlineData("0xGGGG", "*hexadecimal literal contains non-hex characters*")]
    public void ParseUInt16_InvalidLiteral_ProvidesActionableContext(string input, string expectedMessageFragment)
    {
        var act = () => ValueConverter.ParseUInt16(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithMessage(expectedMessageFragment)
            .WithInnerException<Exception>();
    }

    [Theory]
    [InlineData("0xZZZZ")]
    [InlineData("0x1FFFF")]
    [InlineData("not_a_ushort")]
    [InlineData("65536")]
    public void ParseUInt16_InvalidValue_ThrowsEdsParseException(string input)
    {
        var act = () => ValueConverter.ParseUInt16(input);

        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{input}'*")
            .WithInnerException<Exception>();
    }

    #endregion

    #region $NODEID Formula Overflow/Underflow Tests

    [Theory]
    [InlineData("$NODEID+0xFFFFFFFF", 255)]  // 255 + 4294967295 > uint.MaxValue
    [InlineData("$NODEID+0xFFFFFFFE", 2)]    // 2 + 4294967294 > uint.MaxValue
    public void ParseInteger_NodeIdFormulaAdditionOverflows_ThrowsEdsParseException(string formula, byte nodeId)
    {
        // Act
        var act = () => ValueConverter.ParseInteger(formula, nodeId);

        // Assert
        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{formula}'*overflows*")
            .WithInnerException<OverflowException>();
    }

    [Theory]
    [InlineData("$NODEID-0x100", 5)]    // 5 - 256: negative result not representable as uint
    [InlineData("$NODEID-0xFF", 10)]    // 10 - 255: negative result not representable as uint
    public void ParseInteger_NodeIdFormulaSubtractionUnderflows_ThrowsEdsParseException(string formula, byte nodeId)
    {
        // Act
        var act = () => ValueConverter.ParseInteger(formula, nodeId);

        // Assert
        act.Should().Throw<EdsParseException>()
            .WithMessage($"*'{formula}'*underflows*")
            .WithInnerException<OverflowException>();
    }

    #endregion

    [Fact]
    public void ParseInteger_AnyTextAfterHexPrefix_ParsesOrThrowsEdsParseException()
    {
        const string Characters = "-+ \t\u00A00x1Gg.$";
        foreach (var first in Characters)
        {
            foreach (var second in Characters)
            {
                foreach (var tail in new[] { string.Empty, "1", "-1" })
                {
                    var text = "0x" + first + second + tail;

                    var exception = Record.Exception(() => ValueConverter.ParseInteger(text));

                    if (exception is not null)
                    {
                        exception.Should().BeOfType<EdsParseException>("'{0}' is no other kind of failure", text);
                    }
                }
            }
        }
    }
}
