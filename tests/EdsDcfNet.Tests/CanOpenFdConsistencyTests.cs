namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdConsistencyTests
{
    [Fact]
    public void Identity_RequiresVendorValueButAcceptsConfiguredOnly()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var vendor = device.ObjectDictionary.Objects[0x1018].SubObjects[1];
        vendor.ParameterValue = vendor.DefaultValue;
        vendor.DefaultValue = null;
        CanOpenFile.Validate(device, CanOpenValidationOptions.Strict).Should().BeEmpty();

        vendor.ParameterValue = null;
        var issue = CanOpenFile.Validate(device, CanOpenValidationOptions.Strict).Should().ContainSingle().Which;
        issue.Code.Should().Be(FdMandatory);
        issue.Path.Should().Be("0x1018:01");
        issue.Severity.Should().Be(ValidationSeverity.Error);

        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.ObjectDictionary.Objects[0x1018].SubObjects[1].DefaultValue = " ";
        CanOpenFile.Validate(eds).Should().Contain(i => i.Code == FdMandatory && i.Path == "0x1018:01");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Identity_UsesBothFactoryAndConfiguredValues(bool compatible)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var entries = device.ObjectDictionary.Objects[0x1018].SubObjects;
        var options = new CanOpenValidationOptions { FdCompatibility = compatible };
        entries[1].ParameterValue = "305441741"; // 1234ABCDh
        device.DeviceInfo.ProductNumber = 10;
        device.DeviceInfo.RevisionNumber = 1;
        CanOpenFile.Validate(device, options).Should().BeEmpty();
        entries[1].DefaultValue = "0";
        entries[0].DefaultValue = "3";
        entries[2] = new() { DataType = 7, DefaultValue = "010", ParameterValue = "8" };
        entries[3] = new() { DataType = 7, DefaultValue = "2" };
        CanOpenFile.Validate(device, options).Where(i => i.Code == FdValue).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1018:01", "0x1018:02", "0x1018:03");
        entries[1].DefaultValue = null;
        entries[2].ParameterValue = null;
        entries[3].DefaultValue = "";
        CanOpenFile.Validate(device, options).Should().NotContain(i => i.Code == FdValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExplicitZero_IsDifferentFromAbsent(bool present)
    {
        var eds = CanOpenFile.Xdd.ReadString(present
            ? Description.Replace("</vendorID>", "</vendorID><productCode>0x00000000</productCode>") : Description);
        eds.ObjectDictionary.Objects[0x1018].SubObjects[0].DefaultValue = "2";
        eds.ObjectDictionary.Objects[0x1018].SubObjects[2] = new() { DataType = 7, DefaultValue = "8" };
        CanOpenFile.Validate(eds).Any(i => i.Code == FdValue).Should().Be(present);
    }

    [Theory]
    [InlineData(7, "0x1234ABC6", false)]
    [InlineData(7, "0x0", true)]
    [InlineData(0, "0x1234ABCC", true)]
    public void Identity_ResolvesFactoryFormulaDespiteMatchingOverride(byte nodeId, string offset, bool mismatch)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.NodeId = nodeId;
        var vendor = device.ObjectDictionary.Objects[0x1018].SubObjects[1];
        vendor.ParameterValue = vendor.DefaultValue;
        vendor.DefaultValue = "$NODEID+" + offset;
        CanOpenFile.Validate(device, new() { FdCompatibility = true })
            .Any(i => i.Code == FdValue && i.Path == "0x1018:01").Should().Be(mismatch);
    }

    [Fact]
    public void MissingVendor_IsNotAnExplicitZero()
    {
        var without = Probe.Replace("<vendorID>0x1234ABCD</vendorID>", "");
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(without)).Should().ContainSingle()
            .Which.Code.Should().Be(FdMandatory);
        var zero = Probe.Replace("0x1234ABCD", "0x00000000");
        var model = CanOpenFile.Xdc.ReadString(zero);
        var issue = CanOpenFile.Validate(model, CanOpenValidationOptions.Strict).Should().ContainSingle().Which;
        issue.Code.Should().Be(FdValue);
        issue.Severity.Should().Be(ValidationSeverity.Error);
        issue.Path.Should().Be("0x1018:01");
        CanOpenFile.Validate(model, new() { FdCompatibility = true }).Should().ContainSingle()
            .Which.Severity.Should().Be(ValidationSeverity.Warning);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(Probe.Replace(">0x1234ABCD<", ">0<")))
            .Should().ContainSingle().Which.Path.Should().Be("0x1018:01");
    }

    [Fact]
    public void TemplateFreeConfiguration_WritesAndChecksZeroVendor()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe.Replace("0x1234ABCD", "0x00000000"));
        device.DeviceInfo.Fd!.Source = null;
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(device, CanOpenWriteOptions.Validated));
        var xml = CanOpenFile.Xdc.WriteToString(device);
        xml.Should().Contain("<vendorID>0x00000000</vendorID>");
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml)).Should().ContainSingle().Which.Code.Should().Be(FdValue);
        device.ObjectDictionary.Objects[0x1018].SubObjects[1].DefaultValue = "42";
        CanOpenFile.Validate(device).Should().ContainSingle().Which.Path.Should().Be("0x1018:01");
    }

    [Fact]
    public void MissingManagement_DoesNotDeclareZeroCapacity()
    {
        var doc = System.Xml.Linq.XDocument.Parse(Description);
        doc.Descendants(doc.Root!.Name.Namespace + "NetworkManagement").Single().Remove();
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(doc.ToString())).Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" networkVariableChannelNumber=\"0\"")]
    public void ChannelCount_OmissionAndZeroDeclareNoChannels(string attribute)
    {
        var xml = Description.Replace("<CANopenFDGeneralProperties ", "<CANopenFDGeneralProperties" + attribute + " ");
        var strict = new CanOpenFileOptions { StrictParsing = true };
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(xml, strict)).Should().BeEmpty();
        var withChannel = xml.Replace("</ApplicationLayers>", """
            <networkVariableChannels>
              <networkVariableChannel dataType="05" startIndex="A000" endIndex="A00F" maxNumber="16" addressOffset="0100" accessUSDO="no" accessPDO="t"/>
            </networkVariableChannels></ApplicationLayers>
            """);
        var model = CanOpenFile.Xdd.ReadString(withChannel, strict);
        model.DeviceInfo.DynamicChannelsSupported.Should().Be(0);
        foreach (var options in new[] { CanOpenValidationOptions.Strict, new() { FdCompatibility = true } })
        {
            var issue = CanOpenFile.Validate(model, options).Should().ContainSingle().Which;
            issue.Code.Should().Be(FdChannel);
            issue.Severity.Should().Be(ValidationSeverity.Error);
            issue.Message.Should().Contain("defaults to zero");
            Assert.Throws<EdsDcfNet.Exceptions.ModelValidationException>(() =>
                CanOpenFile.Xdd.WriteToString(model, new() { ValidateBeforeWrite = true, AllowWarnings = true, ValidationOptions = options }));
        }
        model.DeviceInfo.DynamicChannelsSupported = 1;
        var written = CanOpenFile.Xdd.WriteToString(model, CanOpenWriteOptions.Validated);
        written.Should().Contain("networkVariableChannelNumber=\"1\"");
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(written, strict)).Should().BeEmpty();
    }

    [Fact]
    public void Counts_AreCheckedAgainstRepresentedRecords()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var info = eds.DeviceInfo;
        info.NrOfTxPdo = 0;
        info.NrOfRxPdo = 513;
        info.DynamicChannelsSupported = 1;
        CanOpenFile.Validate(eds).Select(i => i.Path).Should().BeEquivalentTo(
            "DeviceInfo.NrOfTxPdo", "DeviceInfo.NrOfRxPdo", "DeviceInfo.DynamicChannelsSupported");
        info.Fd!.Source = null;
        info.NrOfRxPdo = 512;
        info.Fd.Channels.Add(new(5, 0xA000, 0xA000, 1, 0, null, new(UsdoAccess.None, ProcessDataAccess.Transmit)));
        CanOpenFile.Validate(eds).Should().BeEmpty();
        info.NrOfTxPdo = 1;
        eds.ObjectDictionary.Objects[0x1801] = eds.ObjectDictionary.Objects[0x1800];
        CanOpenFile.Validate(eds).Should().ContainSingle(i => i.Path == "DeviceInfo.NrOfTxPdo");
    }
}
