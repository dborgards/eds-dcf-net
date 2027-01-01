namespace EdsDcfNet.Tests;

using System.Globalization;
using EdsDcfNet.Compatibility;
using static CanOpenFdReaderTests;

public class CanOpenFdGranularityComparisonTests
{
    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 16)]
    [InlineData(3, 24)]
    [InlineData(4, 32)]
    [InlineData(5, 40)]
    [InlineData(6, 48)]
    [InlineData(7, 56)]
    [InlineData(8, 64)]
    [InlineData(2, 8)]
    [InlineData(8, 16)]
    [InlineData(0, 9)]
    [InlineData(9, 16)]
    [InlineData(64, 255)]
    public void EquivalentOrUncertainWidths_RequireReviewInBothDirections(byte first, byte second)
    {
        Check(first, second, "CMP021");
        Check(second, first, "CMP021");
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 24)]
    [InlineData(16, 3)]
    [InlineData(16, 64)]
    [InlineData(7, 64)]
    [InlineData(1, 0)]
    [InlineData(8, 0)]
    [InlineData(64, 0)]
    public void DefiniteChanges_RespectWidthAndFixedMapping(byte finer, byte coarser)
    {
        Check(finer, coarser, "CMP020");
        Check(coarser, finer, "CMP027");
    }

    private static void Check(byte before, byte after, string code)
    {
        var baseline = CanOpenFile.Xdd.ReadString(Description);
        var candidate = CanOpenFile.Xdd.ReadString(Description);
        baseline.DeviceInfo.Granularity = before;
        candidate.DeviceInfo.Granularity = after;
        var first = CanOpenFile.Xdc.ReadString(Probe);
        var second = CanOpenFile.Xdc.ReadString(Probe);
        first.DeviceInfo.Granularity = before;
        second.DeviceInfo.Granularity = after;

        AssertChange(CanOpenCompatibility.Compare(baseline, candidate));
        AssertChange(CanOpenCompatibility.Compare(first, second));
        AssertChange(CanOpenCompatibility.CompareFor(baseline, candidate, first));
        baseline.DeviceInfo.Granularity.Should().Be(before);
        candidate.DeviceInfo.Granularity.Should().Be(after);
        first.DeviceInfo.Granularity.Should().Be(before);
        second.DeviceInfo.Granularity.Should().Be(after);

        void AssertChange(IReadOnlyList<CompatibilityFinding> changes)
        {
            var change = changes.Should().ContainSingle().Which;
            change.Rule.Id.Should().Be(code);
            change.Attribute.Should().Be("Granularity");
            change.Baseline.Should().Be(before.ToString(CultureInfo.InvariantCulture));
            change.Candidate.Should().Be(after.ToString(CultureInfo.InvariantCulture));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(64)]
    public void UnchangedDeclarations_RoundTripWithoutFindings(byte value)
    {
        var field = FormattableString.Invariant($"granularity=\"{value}\"");
        var sheet = CanOpenFile.Xdd.ReadString(Description.Replace("granularity=\"0\"", field));
        var device = CanOpenFile.Xdc.ReadString(Probe.Replace("granularity=\"0\"", field));
        var xdd = CanOpenFile.Xdd.WriteToString(sheet, CanOpenWriteOptions.Validated);
        var xdc = CanOpenFile.Xdc.WriteToString(device);
        xdd.Should().Contain(field);
        xdc.Should().Contain(field);
        CanOpenCompatibility.Compare(sheet, CanOpenFile.Xdd.ReadString(xdd)).Should().BeEmpty();
        CanOpenCompatibility.Compare(device, CanOpenFile.Xdc.ReadString(xdc)).Should().BeEmpty();
    }

    [Fact]
    public void MixedProtocols_KeepTheProtocolFindingAndOriginalOrdering()
    {
        var classic = CanOpenFile.Xdd.ReadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd"));
        var fd = CanOpenFile.Xdd.ReadString(Description);
        fd.DeviceInfo.Granularity = 1;
        var changes = CanOpenCompatibility.Compare(fd, classic);
        changes.Single(c => c.Attribute == "Protocol").Rule.Id.Should().Be("CMP020");
        changes.Single(c => c.Attribute == "Granularity").Rule.Id.Should().Be("CMP020");
        CanOpenCompatibility.Compare(classic, fd).Single(c => c.Attribute == "Granularity").Rule.Id.Should().Be("CMP027");
    }

    [Theory]
    [InlineData("sample_device.eds")]
    [InlineData("minimal.dcf")]
    [InlineData("sample_device.xdd")]
    [InlineData("minimal.xdc")]
    public void ClassicFiles_KeepBitCounts(string name)
    {
        var original = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
        var finer = original.Replace("Granularity=8", "Granularity=1").Replace("granularity=\"8\"", "granularity=\"1\"");
        IReadOnlyList<CompatibilityFinding> Compare(string from, string to) => Path.GetExtension(name) switch
        {
            ".eds" => CanOpenCompatibility.Compare(CanOpenFile.Eds.ReadString(from), CanOpenFile.Eds.ReadString(to)),
            ".dcf" => CanOpenCompatibility.Compare(CanOpenFile.Dcf.ReadString(from), CanOpenFile.Dcf.ReadString(to)),
            ".xdd" => CanOpenCompatibility.Compare(CanOpenFile.Xdd.ReadString(from), CanOpenFile.Xdd.ReadString(to)),
            _ => CanOpenCompatibility.Compare(CanOpenFile.Xdc.ReadString(from), CanOpenFile.Xdc.ReadString(to))
        };
        Compare(finer, original).Should().ContainSingle().Which.Rule.Id.Should().Be("CMP020");
        Compare(original, finer).Should().ContainSingle().Which.Rule.Id.Should().Be("CMP027");
    }
}
