namespace EdsDcfNet.Tests.Utilities;

using EdsDcfNet;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Validation;

/// <summary>Formulas that multiply the node-ID, as EDS files of CANopen Safety devices state the COB-IDs of an SRDO (#817).</summary>
public class NodeIdFactorFormulaTests
{
    [Theory]
    [InlineData("0xFF+2*$NODEID", 1, 0x101)]
    [InlineData("0x100+2*$NODEID", 64, 0x180)]
    [InlineData("2*$NODEID+0xFF", 28, 0x137)]
    [InlineData("$NODEID*2+0xFF", 28, 0x137)]
    [InlineData("0xF0 + 0xF + 2 * $nodeid + 010", 1, 0x109)]
    [InlineData(" 2*$NODEID ", 127, 254)]
    [InlineData("0*$NODEID", 5, 0)]
    public void ParseInteger_And_Parse_FormulaWithFactor_Evaluate(string formula, byte nodeId, int expected)
    {
        ValueConverter.ParseInteger(formula, nodeId).Should().Be((uint)expected);
        CanOpenValueConverter.Parse(formula, CanOpenDataType.Unsigned32, nodeId).Should().Be((uint)expected);
        CanOpenValueConverter.Parse(formula, CanOpenDataType.Integer32, nodeId).Should().Be(expected);
    }

    [Fact]
    public void ParseInteger_And_Parse_FormulaWithFactorWithoutNodeId_ThrowNotSupportedException()
    {
        var integer = () => ValueConverter.ParseInteger("0xFF+2*$NODEID");
        var typed = () => CanOpenValueConverter.Parse("0xFF+2*$NODEID", CanOpenDataType.Unsigned32);

        integer.Should().Throw<NotSupportedException>();
        typed.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void ParseInteger_FormulaWithFactor_AtMaxValue()
    {
        ValueConverter.ParseInteger("0xFFFFFFFD+2*$NODEID", 1).Should().Be(uint.MaxValue);

        var sum = () => ValueConverter.ParseInteger("0xFFFFFFFE+2*$NODEID", 1);
        var product = () => ValueConverter.ParseInteger("0x80000000*$NODEID", 2);
        sum.Should().Throw<EdsParseException>().WithMessage("*overflows uint range*");
        product.Should().Throw<EdsParseException>().WithMessage("*overflows uint range*");
    }

    [Fact]
    public void Parse_FormulaWithFactor_Unsigned64_AtMaxValue()
    {
        CanOpenValueConverter.Parse("0xFFFFFFFFFFFFFFFD+2*$NODEID", CanOpenDataType.Unsigned64, 1).Should().Be(ulong.MaxValue);

        foreach (var formula in new[] { "0xFFFFFFFFFFFFFFFE+2*$NODEID", "0x8000000000000000*$NODEID+0", "0xFFFFFFFFFFFFFFFF+1+0*$NODEID" })
        {
            var act = () => CanOpenValueConverter.Parse(formula, CanOpenDataType.Unsigned64, 2);
            act.Should().Throw<OverflowException>(formula);
        }
    }

    [Fact]
    public void Parse_FormulaWithFactor_Integer64_AtMaxValue()
    {
        CanOpenValueConverter.Parse("0x7FFFFFFFFFFFFFFF*$NODEID", CanOpenDataType.Integer64, 1).Should().Be(long.MaxValue);

        var factor = () => CanOpenValueConverter.Parse("0x8000000000000000*$NODEID", CanOpenDataType.Integer64, 1);
        var sum = () => CanOpenValueConverter.Parse("1+0x7FFFFFFFFFFFFFFF*$NODEID", CanOpenDataType.Integer64, 1);
        factor.Should().Throw<OverflowException>();
        sum.Should().Throw<OverflowException>();
    }

    [Theory]
    [InlineData("0xFF+2*$NODEID", true)]
    [InlineData("$NODEID+1", true)]
    [InlineData("$NODEID/2", true)]
    [InlineData("0x180+$NODEID", false)]
    [InlineData("2*3", false)]
    [InlineData("0x101", false)]
    public void IsFormula_TellsFormulasFromLiterals(string value, bool expected)
        => NodeIdFormula.IsFormula(value).Should().Be(expected);

    [Fact]
    public void Validate_FormulaWithFactor_IsCheckedForEveryNodeId()
    {
        var eds = Safety("0xFF+2*$NODEID", "LowLimit=0x101\nHighLimit=0x17F\n");

        var findings = CanOpenIniValidator.ValidateString(eds, CanOpenIniFormat.Eds).Where(i => i.Code is "FRM006" or "VAL003").ToList();

        findings.Select(i => i.Code).Should().BeEquivalentTo("FRM006", "VAL003");
        findings.Single(i => i.Code == "VAL003").Message.Should().Contain("509").And.Contain("127");
    }

    [Theory]
    [InlineData("0x1G+2*$NODEID", "FRM001")]
    [InlineData("2x*$NODEID", "FRM001")]
    [InlineData("2*$NODEID-1", "FRM001")]
    [InlineData("0xFFFFFFFF+2*$NODEID", "FRM004")]
    public void Validate_FormulaWithFactorThatHasNoResult_IsAnError(string formula, string code)
        => CanOpenIniValidator.ValidateString(Safety(formula), CanOpenIniFormat.Eds).Select(i => i.Code).Should().Contain(code);

    [Fact]
    public void Eds_FormulaWithFactor_ValidatedRoundTrip()
    {
        var eds = CanOpenFile.Eds.ReadString(Safety("0xFF+2*$NODEID"));

        var written = CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated);
        var again = CanOpenFile.Eds.ReadString(written).ObjectDictionary;

        again.Objects[0x1301].SubObjects[5].DefaultValue.Should().Be("0xFF+2*$NODEID");
        again.GetParameterValue<uint>(0x1301, 5, nodeId: 28).Should().Be(0x137);
    }

    private static string Safety(string formula, string limits = "") =>
        "[FileInfo]\nFileName=safety.eds\nFileVersion=1\nFileRevision=0\nEDSVersion=4.0\n" +
        "[DeviceInfo]\nVendorName=Vendor\nVendorNumber=0x10\nProductName=Device\nProductNumber=1\nBaudRate_250=1\n" +
        "[OptionalObjects]\nSupportedObjects=1\n1=0x1301\n" +
        "[1301]\nParameterName=SRDO communication parameter\nObjectType=0x9\nSubNumber=2\n" +
        "[1301sub0]\nParameterName=Highest sub-index\nObjectType=0x7\nDataType=0x0005\nAccessType=ro\nDefaultValue=5\nPDOMapping=0\n" +
        "[1301sub5]\nParameterName=COB-ID 1\nObjectType=0x7\nDataType=0x0007\nAccessType=rw\nDefaultValue=" + formula + "\nPDOMapping=0\n" + limits;
}
