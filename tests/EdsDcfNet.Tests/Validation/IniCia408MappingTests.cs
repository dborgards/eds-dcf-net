namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfilePdoTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia408MappingTests
{
    // Independent wire values from CiA 408 v2.2.0 §§8.4 and 8.5. Only mapping
    // diagnostics are asserted here. These excerpts omit unrelated device objects.
    [Theory]
    [InlineData("0x20800198", "1", "1600", "0x60400010", "0x63000110")]
    [InlineData("0x40800198", "2", "1BFF", "0x60450020", "0x63090120")]
    [InlineData("0x61000198", "3", "17FF", "0x60400010", "0x63800110")]
    [InlineData("0x21000198", "4", "1A07", "0x60410010", "0x63810110")]
    [InlineData("0x41000198", "4", "1608", "0x60440020", "0x63880120")]
    [InlineData("0x40010198", "6", "1602", "0x60440020", "0x64800120")]
    [InlineData("0x60020198", "7", "1A0A", "0x60450020", "0x65010120")]
    [InlineData("0x40040198", "8", "16FF", "0x60440020", "0x65800120")]
    [InlineData("0x40080198", "9", "1A00", "0x60450020", "0x66010120")]
    [InlineData("0x40100198", "10", "1600", "0x60440020", "0x66000120")]
    [InlineData("0x24000198", "13", "1A00", "0x60410010", "0x67010110")]
    [InlineData("0x44000198", "13", "1600", "0x60440020", "0x67080120")]
    public void ValidateString_RecognisedFamilies_EnforceOrder(string type, string mode, string index, string word, string value)
    {
        Issues(type, mode, index, word, value).Should().BeEmpty();
        Issues(type, mode, index, value, word).Select(i => i.Section).Should().Equal(index + "sub1", index + "sub2");
        Issues(type, mode, index, word, word).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x28000198", "1600", "0x60400010", "0x67000110", "0x63800110")]
    [InlineData("0x68000198", "1A00", "0x60410010", "0x67010110", "0x63810110")]
    [InlineData("0x48000198", "1A00", "0x60450020", "0x67010110", "0x63810110")]
    public void ValidateString_PFlow_HasTwoNarrowProcessValues(string type, string index, string first, string flow, string pressure)
    {
        Issues(type, "14", index, first, flow, pressure).Should().BeEmpty();
        Issues(type, "14", index, first, pressure, flow).Should().HaveCount(2);
    }

    [Fact]
    public void ValidateString_SingleWord_ChecksDirectionWithoutAssumingSlot()
    {
        Issues("0x30000198", "15", "1BFF", "0x60400010").Should().ContainSingle().Which.Message.Should().Contain("0x60410010");
        Issues("0x30000198", "15", "1BFF", "0x67000110").Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x20800198", "1", "1A00", "0x63010110", "0x60410010")]
    [InlineData("0x21000198", "3", "1A00", "0x63810110", "0x60410010")]
    [InlineData("0x20800198", "4", "1600", "0x63800110", "0x60400010")]
    [InlineData("0x00800198", "1", "1600", "0x63000110", "0x60400010")]
    [InlineData("0x40010198", "6", "1A00", "0x64810120", "0x60450020")]
    public void ValidateString_UnsupportedDirectionOrMode_SkipsLayout(string type, string mode, string index, string first, string second)
        => Issues(type, mode, index, first, second).Should().BeEmpty();

    [Theory]
    [InlineData("6501", "0xA1", "-3")]
    [InlineData("6581", "0x4E", "-3")]
    [InlineData("6601", "1", "-6")]
    public void ValidateString_DriveFeedback_ChecksTypeUnitAndPrefix(string index, string unit, string prefix)
    {
        var entries = Core();
        Record(entries, index, 4, "ro", null);
        Set(entries, index + "sub0", "DefaultValue", "3");
        Set(entries, index, "SubNumber", "4");
        Add(entries, index + "sub2", 5, "ro", unit, 0);
        Add(entries, index + "sub3", 2, "ro", prefix, 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, index + "sub1", "DataType", "3");
        Set(entries, index + "sub2", "DefaultValue", "0");
        Set(entries, index + "sub3", "DefaultValue", "0");
        Check(Text(entries)).Should().HaveCount(3);
    }

    [Fact]
    public void ValidateString_ReservedIndices_DoNotIncludePowerRecords()
    {
        var entries = Core();
        foreach (var index in new[] { "605F", "6280", "63A4", "63C0", "63C6", "63E0", "63E2", "6460", "6462" })
            Add(entries, index, 5, "ro", null, 0);
        IniCia408ProcessTests.AddProcess(entries, "6780");
        Check(Text(entries)).Should().HaveCount(9).And.OnlyContain(i => i.Code == "PRF002" && i.Section != "6780");
    }

    private static IniValidationIssue[] Issues(string type, string mode, string index, params string[] words)
    {
        var text = Device(type, Scalar("6043", 2, "ro", mode, 0), Mapping(index, words));
        return Check(text).Where(i => i.Section?.StartsWith(index, StringComparison.Ordinal) == true).ToArray();
    }
}
