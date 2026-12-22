namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.CanOpenProfileRequirement;
using static IniProfileValidationTests;

public sealed class CanOpenDeviceProfilesTests
{
    [Fact]
    public void Supported_UsesDecimalProfileNumbersAndReadOnlySnapshots()
    {
        CanOpenDeviceProfiles.Supported.Should().Equal((ushort)401, 402, 404, 406, 408);
        Action change = () => ((IList<ushort>)CanOpenDeviceProfiles.Supported)[0] = 999;
        change.Should().Throw<NotSupportedException>();
        var objects = CanOpenDeviceProfiles.DescribeString(Device("401"), isDcf: false);
        Action clear = () => ((IList<CanOpenProfileObject>)objects).Clear();
        clear.Should().Throw<NotSupportedException>();
    }

    [Theory]
    [InlineData("0x000F0191", "[6401]\n[1800]\n[6200]")]
    [InlineData("0x00010192", "[6502]\nDefaultValue=0x3FF\n[1400]\n[1800]")]
    [InlineData("0x00310194", "[7400]\n[6100]")]
    [InlineData("0x00020196", "[650E]\nDefaultValue=3\n[6504]\nDefaultValue=1\n[1800]")]
    [InlineData("0x20800198", "[6043]\nDefaultValue=2\n[6040]")]
    [InlineData("0xFFFF0191", "[67FF]\nDefaultValue=0x00010191\n[6FFF]\nDefaultValue=0x00010192\n[6840]")]
    [InlineData("0xFFFF0196", "[67FF]\nDefaultValue=0x00010196\n[9FFF]\nDefaultValue=0x00020196\n[9D0E]\nDefaultValue=3")]
    [InlineData("408", "[6041]")]
    public void AbsentRequirements_MatchTheActualChecker(string device, string entries)
    {
        var text = Device(device) + "\n[DeviceInfo]\nNrOfTXPDO=2\nNrOfRXPDO=2\n" + entries;
        foreach (var format in new[] { CanOpenIniFormat.Eds, CanOpenIniFormat.Dcf })
        {
            var descriptions = CanOpenDeviceProfiles.DescribeString(text, format);
            descriptions.Should().NotBeEmpty().And.BeInAscendingOrder(d => d.Index);
            descriptions.Select(d => (d.Index, d.Profile)).Should().OnlyHaveUniqueItems();
            var expected = descriptions.Where(d => d.Requirement == Required && !d.IsPresent)
                .Select(d => FormattableString.Invariant($"Required profile object {d.Index:X}h is missing."));
            Check(text, format).Where(i => i.Cause == "PRF001.object-missing").Select(i => i.Message)
                .Should().BeEquivalentTo(expected);
        }
    }

    [Fact]
    public void PresentObjects_KeepRequirementsEvenWhenOptionalOrMalformed()
    {
        var text = Device("0x00010192") + "\n[6040]\n[6502]\nDefaultValue=2\n[6046]\n[6084]\n[2ABC]\n";
        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds);
        objects.Should().OnlyContain(o => o.Profile == 402);
        objects.Should().ContainSingle(o => o.Index == 0x6040 && o.Requirement == Required && o.IsPresent);
        objects.Should().ContainSingle(o => o.Index == 0x6046 && o.Requirement == Required && o.IsPresent);
        objects.Should().ContainSingle(o => o.Index == 0x6084 && o.Requirement == Optional && o.IsPresent);
        objects.Should().ContainSingle(o => o.Index == 0x6099 && o.Requirement == Optional && !o.IsPresent);
        objects.Should().NotContain(o => o.Index == 0x2ABC);
    }

    [Fact]
    public void Dcf_UsesConfiguredProfileAndEvaluatesModeDependencies()
    {
        const string text = "[1000]\nDefaultValue=0x00010191\nParameterValue=0x20800198\n[6043]\nDefaultValue=1\nParameterValue=2\n";
        CanOpenDeviceProfiles.DescribeString(text, isDcf: false).Should().OnlyContain(o => o.Profile == 401);
        var objects = CanOpenDeviceProfiles.DescribeString(text, isDcf: true);
        objects.Should().OnlyContain(o => o.Profile == 408);
        objects.Should().ContainSingle(o => o.Index == 0x6301 && o.Requirement == Required && !o.IsPresent);
    }

    [Fact]
    public void LogicalDevices_UseDistinctProfilesAndPdoStrides()
    {
        var text = Device("0xFFFF0191") + "\n[67FF]\nDefaultValue=0x00010191\n[6FFF]\nDefaultValue=0x00010192\n" +
            "[6840]\n[DeviceInfo]\nNrOfTXPDO=1\n[1840]\n";
        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds);
        objects.Should().ContainSingle(o => o.Profile == 401 && o.Index == 0x6000 && o.Requirement == Required);
        objects.Should().ContainSingle(o => o.Profile == 402 && o.Index == 0x6840 && o.Requirement == Required && o.IsPresent);
        objects.Should().ContainSingle(o => o.Profile == 402 && o.Index == 0x1A40 && o.Requirement == Required && !o.IsPresent);
        objects.Should().NotContain(o => o.Profile == 402 && o.Index == 0x6040);
    }

    [Fact]
    public void FdEncoder_UsesConfiguredTypeAndExcludesSafetyObjects()
    {
        const string text = "[1000]\n[1000sub0]\nDefaultValue=1\n[1000sub1]\nDefaultValue=0x00010196\n" +
            "[1000Value]\n1=0x000B0196\n[650E]\nDefaultValue=3\n";
        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Dcf);
        objects.Should().ContainSingle(o => o.Profile == 406 && o.Index == 0x6008 && o.Requirement == Required);
        objects.Should().ContainSingle(o => o.Index == 0x650E && o.Requirement == Optional && o.IsPresent);
        objects.Should().NotContain(o => o.Index == 0x61FF);
    }

    [Fact]
    public void MultiDevice404_DoesNotClaimTheNextDevicesTypeBank()
    {
        var text = Device("0xFFFF0194") + "\n[67FF]\nDefaultValue=0x00100194\n[6FFF]\nDefaultValue=0x00010191\n";
        var objects = CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds);
        objects.Should().ContainSingle(o => o.Index == 0x6400 && o.Requirement == Required);
        objects.Should().NotContain(o => o.Profile == 404 && o.Index >= 0x6800);
    }

    [Fact]
    public void FunctionBits_ExcludeDisabledFamiliesWithoutHidingDependencies()
    {
        var inputs = CanOpenDeviceProfiles.DescribeString(Device("0x00010191"), false);
        inputs.Should().ContainSingle(o => o.Index == 0x6002 && o.Requirement == Optional);
        inputs.Should().NotContain(o => o.Index == 0x6200 || o.Index == 0x6202);
        CanOpenDeviceProfiles.DescribeString("", false, 401).Should().Contain(o => o.Index == 0x6200);
        var dependency = CanOpenDeviceProfiles.DescribeString(Device("0x00010191") + "\n[6202]", false);
        dependency.Should().ContainSingle(o => o.Index == 0x6200 && o.Requirement == Required);

        var device = CanOpenDeviceProfiles.DescribeString(Device("0x00010194"), false);
        device.Should().NotContain(o => o.Index == 0x611E || o.Index == 0x6401);
        CanOpenDeviceProfiles.DescribeString("", false, 404).Should().Contain(o => o.Index == 0x6401);
    }

    [Fact]
    public void UnknownProfile_OnlyReturnsObjectsForAnExplicitSupportedOverride()
    {
        CanOpenDeviceProfiles.DescribeString(Device("999"), false).Should().BeEmpty();
        CanOpenDeviceProfiles.DescribeString("", false).Should().BeEmpty();
        CanOpenDeviceProfiles.DescribeString("", false, 402).Should()
            .ContainSingle(o => o.Profile == 402 && o.Index == 0x6041 && !o.IsPresent && o.Requirement == Required);
    }

    [Fact]
    public void DescribeString_RejectsInvalidInputAndObservesCancellation()
    {
        Action missing = () => CanOpenDeviceProfiles.DescribeString(null!, false);
        Action unknown = () => CanOpenDeviceProfiles.DescribeString("", (CanOpenIniFormat)42);
        Action cancelled = () => CanOpenDeviceProfiles.DescribeString("", false, cancellationToken: new CancellationToken(true));
        missing.Should().Throw<ArgumentNullException>().WithParameterName("content");
        unknown.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("format");
        cancelled.Should().Throw<OperationCanceledException>();
    }
}
