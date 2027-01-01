namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Compatibility;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using static CanOpenFdReaderTests;

public class CanOpenFdMetadataTests
{
    [Theory]
    [InlineData("compact")]
    [InlineData("modular")]
    [InlineData("configurable")]
    public void Description_ValidatedRoundTripPreservesIdentityAndMasterFeatures(string deviceClass)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var fd = model.DeviceInfo.Fd!;
        fd.DeviceClass = deviceClass;
        fd.SupportedLanguages = "de-DE en fr";
        fd.DeviceType = "Counter";
        fd.VersionInfo = "";
        fd.BuildDate = "2024-02-29+03:00";
        model.ObjectDictionary.Objects[0x1F80] = new()
        {
            Index = 0x1F80, ParameterName = "NMT startup", DataType = 7, DefaultValue = "1",
            FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: false)
        };
        fd.MasterCapable = true;
        fd.MaxParallelSessionsUsdo = ushort.MaxValue;
        var clone = ModelCloner.CloneDeviceInfo(model.DeviceInfo);
        clone.Fd!.BuildDate.Should().Be(fd.BuildDate);
        clone.Fd.MasterCapable = false;
        fd.MasterCapable.Should().BeTrue();
        foreach (var xml in new[] { CanOpenFile.Xdd.WriteToString(model, new() { ValidateBeforeWrite = true }),
            CanOpenFile.Xdd.UpdateString(Description, model) })
        {
            var copy = CanOpenFile.Xdd.ReadString(xml).DeviceInfo;
            copy.SimpleBootUpMaster.Should().BeFalse();
            var profile = copy.Fd!;
            profile.MasterCapable.Should().BeTrue();
            profile.DeviceClass.Should().Be(deviceClass);
            profile.SupportedLanguages.Should().Be("de-DE en fr");
            profile.DeviceType.Should().Be("Counter");
            profile.VersionInfo.Should().BeEmpty();
            profile.BuildDate.Should().Be("2024-02-29+03:00");
            profile.MaxParallelSessionsUsdo.Should().Be(ushort.MaxValue);
        }
    }

    [Fact]
    public void Configuration_EditPreservesReadOnlyAttributeAndClearsOptionalFields()
    {
        var input = Probe.Replace("ProfileBody_Device_CANopenFD\"", "ProfileBody_Device_CANopenFD\" deviceClass=\"compact\" supportedLanguages=\"en\"")
            .Replace("</DeviceIdentity>", "<deviceType>Original</deviceType><versionInfo readOnly=\"false\">R1</versionInfo><buildDate>2024-01-02Z</buildDate></DeviceIdentity>")
            .Replace("<deviceCommissioning ", "<CANopenFDMasterFeatures masterCapable=\"1\" masterStartUpCapable=\"true\"/><deviceCommissioning ");
        var device = CanOpenFile.Xdc.ReadString(input);
        var fd = device.DeviceInfo.Fd!;
        fd.DeviceType.Should().Be("Original");
        fd.MasterCapable.Should().BeTrue();
        CanOpenFile.Xdc.UpdateString(input, device).Should().Be(input);
        fd.DeviceType = null;
        fd.VersionInfo = "R2";
        fd.BuildDate = null;
        fd.DeviceClass = null;
        fd.SupportedLanguages = null;
        fd.MasterCapable = false;
        foreach (var xml in new[] { CanOpenFile.Xdc.WriteToString(device), CanOpenFile.Xdc.UpdateString(input, device) })
        {
            var version = XDocument.Parse(xml).Descendants().Single(e => e.Name.LocalName == "versionInfo");
            version.Attribute("readOnly")!.Value.Should().Be("false");
            var copy = CanOpenFile.Xdc.ReadString(xml).DeviceInfo;
            copy.SimpleBootUpMaster.Should().BeTrue();
            copy.Fd!.MasterCapable.Should().BeFalse();
            copy.Fd.DeviceType.Should().BeNull();
            copy.Fd.VersionInfo.Should().Be("R2");
            copy.Fd.BuildDate.Should().BeNull();
            copy.Fd.SupportedLanguages.Should().BeNull();
            copy.Fd.DeviceClass.Should().BeNull();
        }
    }

    [Fact]
    public void Compare_ReportsMasterAndSessionChanges()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        before.DeviceInfo.Fd!.MasterCapable = true;
        before.DeviceInfo.Fd.MaxParallelSessionsUsdo = ushort.MaxValue;
        after.DeviceInfo.Fd!.MaxParallelSessionsUsdo = 0;
        var changes = CanOpenCompatibility.Compare(before, after);
        changes.Should().Contain(f => f.Attribute == "FdMasterCapable" && f.Rule == CompatibilityRules.FeatureLost);
        changes.Should().Contain(f => f.Attribute == "MaxParallelSessionsUSDO" && f.Rule == CompatibilityRules.FeatureLost);
        CanOpenCompatibility.Compare(after, before).Should().Contain(f =>
            f.Attribute == "MaxParallelSessionsUSDO" && f.Rule == CompatibilityRules.FeatureGained);
        after.DeviceInfo.Fd = null;
        CanOpenCompatibility.Compare(before, after).Should().Contain(f => f.Attribute == "Protocol");
    }

    [Theory]
    [InlineData("deviceClass", "invalid")]
    [InlineData("supportedLanguages", "de,fr")]
    [InlineData("buildDate", "2023-02-29")]
    public void InvalidMetadata_IsRejectedOnReadAndWrite(string field, string invalid)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var fd = model.DeviceInfo.Fd!;
        var xml = Description.Replace("ProfileBody_Device_CANopenFD\"", $"ProfileBody_Device_CANopenFD\" {field}=\"{invalid}\"");
        switch (field)
        {
            case "deviceClass": fd.DeviceClass = invalid; break;
            case "supportedLanguages": fd.SupportedLanguages = invalid; break;
            case "buildDate":
                fd.BuildDate = invalid;
                xml = Description.Replace("</DeviceIdentity>", $"<buildDate>{invalid}</buildDate></DeviceIdentity>");
                break;
        }
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml)).Message.Should().Contain(field);
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model)).Message.Should().Contain(field);
    }
}
