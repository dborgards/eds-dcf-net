namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniProfileMappingSpellingTests
{
    private const string Sub1Mappable = "[6000sub1]\nParameterName=Entry\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=1";
    private const string Sub0NotMappable = "[6000sub0]\nParameterName=Entry\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=0";

    public static TheoryData<string> TrueSpellings => new() { "1", "true", "TRUE", "yes", "0x1", "0X1" };

    public static TheoryData<string> FalseSpellings => new() { "0", "false", "FALSE", "no", "0x0", "0X0" };

    private static string Inputs(string sub1Spelling)
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"));
        return text.Replace(Sub1Mappable, Sub1Mappable.Replace("PDOMapping=1", "PDOMapping=" + sub1Spelling));
    }

    private static string CountEntry(string spelling)
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"));
        return text.Replace(Sub0NotMappable, Sub0NotMappable.Replace("PDOMapping=0", "PDOMapping=" + spelling));
    }

    [Theory]
    [MemberData(nameof(TrueSpellings))]
    public void ValidateString_Cia401RequiredMapping_AcceptsBooleanTrueSpellings(string spelling)
        => Check(Inputs(spelling)).Should().BeEmpty();

    [Theory]
    [MemberData(nameof(FalseSpellings))]
    public void ValidateString_Cia401RequiredMapping_RejectsBooleanFalseSpellings(string spelling)
        => Check(Inputs(spelling)).Should().ContainSingle(i => i.Code == "PRF002" && i.Key == "PDOMapping").Which.Section.Should().Be("6000sub1");

    [Theory]
    [MemberData(nameof(FalseSpellings))]
    public void ValidateString_Cia401CountSubIndex_AcceptsBooleanFalseSpellings(string spelling)
        => Check(CountEntry(spelling)).Should().BeEmpty();

    [Theory]
    [MemberData(nameof(TrueSpellings))]
    public void ValidateString_Cia401CountSubIndex_RejectsBooleanTrueSpellings(string spelling)
        => Check(CountEntry(spelling)).Should().ContainSingle(i => i.Code == "PRF002" && i.Key == "PDOMapping").Which.Section.Should().Be("6000sub0");

    [Theory]
    [MemberData(nameof(FalseSpellings))]
    public void ValidateString_Cia401FixedMapping_AcceptsBooleanFalseSpellings(string spelling)
    {
        // 6005h fixes PDOMapping to 0.
        var text = Device("0x00010191", Array("6000", 5, "ro"), Scalar("6005", 1, "rw", "1", 0))
            .Replace("[6005]\nParameterName=Entry\nObjectType=7\nDataType=1\nAccessType=rw\nPDOMapping=0",
                "[6005]\nParameterName=Entry\nObjectType=7\nDataType=1\nAccessType=rw\nPDOMapping=" + spelling);
        Check(text).Should().BeEmpty();
    }

    [Theory]
    [InlineData("maybe")]
    [InlineData("2")]
    public void ValidateString_Cia401UnknownMappingToken_IsStillAMismatch(string token)
        => Check(CountEntry(token)).Should().Contain(i => i.Code == "PRF002" && i.Key == "PDOMapping" && i.Section == "6000sub0");

    [Theory]
    [MemberData(nameof(TrueSpellings))]
    public void ValidateString_Cia408RequiredMapping_AcceptsBooleanTrueSpellings(string spelling)
    {
        var entries = Core();
        Set(entries, "6040", "PDOMapping", spelling);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(FalseSpellings))]
    public void ValidateString_Cia408ForbiddenMapping_AcceptsBooleanFalseSpellings(string spelling)
    {
        var entries = Core();
        Set(entries, "6042", "PDOMapping", spelling);
        Check(Text(entries)).Should().BeEmpty();
    }
}
