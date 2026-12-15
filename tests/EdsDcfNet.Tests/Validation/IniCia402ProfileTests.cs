namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia402ProfileTests
{
    [Fact]
    public void ValidateString_CorpusDrive_AcceptsDirectionalWritesAndConstantMask()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Corpus", "python-canopen", "e35.eds");
        var text = File.ReadAllText(path);
        Check(text).Should().BeEmpty();
        Check(text.Replace("DefaultValue=0x303EF", "DefaultValue=0x303EE"))
            .Should().ContainSingle().Which.Section.Should().Be("6060");
    }

    [Fact]
    public void ValidateString_DeclaredDriveWithoutWords_ReportsOnlyTheMissingPair()
    {
        var issues = Check(Device("402"));
        issues.Should().HaveCount(2).And.OnlyContain(i => i.Code == "PRF001" && i.Section == "1000");
        issues[0].Message.Should().Contain("6040");
        issues[1].Message.Should().Contain("6041");
    }

    [Theory]
    [InlineData("6040", "DataType=6", "DataType=3")]
    [InlineData("6040", "AccessType=rw", "AccessType=ro")]
    [InlineData("6041", "AccessType=ro", "AccessType=rww")]
    [InlineData("6041", "ObjectType=7", "ObjectType=8")]
    [InlineData("6060", "DataType=2", "DataType=5")]
    [InlineData("6502", "AccessType=ro", "AccessType=rw")]
    public void ValidateString_WrongDriveAttribute_PointsToOriginalLine(string index, string original, string replacement)
    {
        var text = Drive();
        var start = text.IndexOf(original, text.IndexOf("[" + index + "]", StringComparison.Ordinal), StringComparison.Ordinal);
        var issue = Check(text.Remove(start, original.Length).Insert(start, replacement)).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF002");
        issue.Section.Should().Be(index);
        issue.Line.Should().Be(text[..start].Count(c => c == '\n') + 1);
        issue.Key.Should().Be(original.Split('=')[0]);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-1", "0")]
    [InlineData("0xFF", "0")]
    [InlineData("1", "1")]
    [InlineData("15", "0x4000")]
    [InlineData("16", "0")]
    [InlineData("3", null)]
    [InlineData(null, "0")]
    public void ValidateString_SupportedOrIndeterminateModes_AreNotRejected(string? mode, string? mask)
        => Check(Drive(mode, mask)).Should().BeEmpty();

    [Fact]
    public void ValidateString_ConfiguredModeAndMask_DoNotHideFactoryMismatch()
    {
        var text = Drive("3\nParameterValue=8", "1\nParameterValue=0x80");
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Key.Should().Be("DefaultValue");
        issue.Value.Should().Be("3");
        var changed = Drive("1\nParameterValue=8");
        Check(changed).Should().BeEmpty();
        Check(changed, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Key.Should().Be("ParameterValue");
    }

    [Fact]
    public void ValidateString_MixedDeviceAtLastSlot_UsesLocalDriveMaskAtMaxValue()
    {
        var entries = new List<string>();
        for (var slot = 0; slot < 7; slot++)
        {
            entries.Add(Scalar(ProfileCheckContext.Hex(0x67FF + slot * 0x800), 7, "ro", "0x00010191", 0));
            entries.Add(Array(ProfileCheckContext.Hex(0x6000 + slot * 0x800), 5, "ro"));
        }
        entries.AddRange(new[] { Scalar("9FFF", 7, "ro", "402", 0), Scalar("9840", 6, "rww", "0", 1),
            Scalar("9841", 6, "ro", null, 1), Scalar("9860", 2, "rw", "15", 1), Scalar("9D02", 7, "const", "1", 0) });
        var issue = Check(Device("0xFFFF0191", entries.ToArray())).Should().ContainSingle().Which;
        issue.Section.Should().Be("9860");
        issue.Message.Should().Contain("9D02");
    }

    [Fact]
    public void ValidateString_OptionalWidePositionsAndLegacyVelocity_KeepTheirWidthsSeparate()
    {
        var text = Device("402", Scalar("6040", 6, "RWW", null, 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6064", 21, "ro", null, 1), Scalar("607A", 21, "rw", "0", 1), Scalar("6042", 3, "rw", "0", 1));
        Check(text).Should().BeEmpty();
        Check(text.Replace("DataType=3", "DataType=4")).Should().ContainSingle().Which.Section.Should().Be("6042");
    }

    [Fact]
    public void ValidateString_DriveFixture_ValidatedRoundTrip()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia402-drive.eds");
        var eds = CanOpenFile.Eds.ReadFile(path);
        Check(CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated)).Should().BeEmpty();
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 42, new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc));
        dcf.ObjectDictionary.Objects[0x6060].ParameterValue = "3";
        var text = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Section.Should().Be("6060");
        issue.Key.Should().Be("ParameterValue");
        issue.Code.Should().Be("PRF003");
    }

    private static string Drive(string? mode = "1", string? mask = "1")
        => Device("0x00020192", Scalar("6040", 6, "rw", "0", 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6060", 2, "rw", mode, 1), Scalar("6502", 7, "ro", mask, 0));
}
