namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdServiceTests
{
    [Theory]
    [InlineData("128", "0x20000800", 0)]
    [InlineData("0x80000000", "0x80000180", 0)]
    [InlineData("0x80000180", "0x180", 1)]
    [InlineData("0x180", "0x80000800", 2)]
    [InlineData("0x20000000", "0x7FF", 2)]
    public void SyncChecksBothIdentifiers(string factory, string actual, int count)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.ObjectDictionary.Objects[0x1005] = new()
            { ObjectType = 7, DataType = 7, DefaultValue = factory, ParameterValue = actual };
        CanOpenFile.Validate(config).Count(i => i.Code == FdValue && i.Path == "0x1005").Should().Be(count);
    }

    [Theory]
    [InlineData("0", "1", 1)]
    [InlineData("1", "240", 0)]
    [InlineData("241", "255", 2)]
    public void ProducerChecksBothCounters(string factory, string actual, int count)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        var objects = config.ObjectDictionary.Objects;
        objects[0x1005] = new() { ObjectType = 7, DataType = 7, DefaultValue = "0x40000080" };
        objects[0x1019] = new() { ObjectType = 7, DataType = 5, DefaultValue = factory, ParameterValue = actual };
        foreach (ushort index in new ushort[] { 0x1006, 0x1007 })
            objects[index] = new() { ObjectType = 7, DataType = 7, DefaultValue = "0", ParameterValue = "0xFFFFFFFF" };
        var findings = CanOpenFile.Validate(config, new() { FdCompatibility = true });
        findings.Should().NotContain(i => i.Code == FdMandatory || i.Code == FdType);
        findings.Count(i => i.Code == FdValue && i.Severity == ValidationSeverity.Error).Should().Be(count);
        objects[0x1019].DataType = 7;
        objects[0x1007].ObjectType = 8;
        CanOpenFile.Validate(config).Where(i => i.Code == FdType).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1019", "0x1007");
    }

    [Theory]
    [InlineData(0x1012, "0", "0x180", 0)]
    [InlineData(0x1012, "0x800", "0x20000800", 1)]
    [InlineData(0x1012, "0x80000100", "0x40000100", 0)]
    [InlineData(0x1012, "0x80000180", "0x40000180", 2)]
    [InlineData(0x1014, "0x80000000", "0x80000180", 0)]
    [InlineData(0x1012, "0xC0000100", "0x20000800", 1)]
    [InlineData(0x1012, "0x100", "0xC0000101", 2)]
    [InlineData(0x1014, "0x81", "0x800000FF", 0)]
    [InlineData(0x1014, "0xC0000081", "0x800", 2)]
    [InlineData(0x1014, "0x20000180", "0x40000081", 2)]
    public void TimeAndEmergencyKeepFlagAndIdentifierErrors(ushort index, string factory, string actual, int count)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.ObjectDictionary.Objects[index] = new()
            { ObjectType = 7, DataType = 7, DefaultValue = factory, ParameterValue = actual };
        var findings = CanOpenFile.Validate(config).Where(i => i.Code == FdValue && i.Path == $"0x{index:X4}").ToList();
        findings.Should().HaveCount(count).And.NotContain(i => i.Severity != ValidationSeverity.Error);
        if (count > 0)
            findings.Last().Message.Should().StartWith(count == 1 ? "Default" : "Configured");
    }

    [Fact]
    public void InactiveTimeSurvivesValidatedExport()
    {
        var config = CanOpenFile.Xdc.ReadString(Probe.Replace("<CANopenFDDataObject index=\"1017\"", """
            <CANopenFDDataObject index="1012" name="TIME" objectType="7" dataType="07">
              <CANopenFDDataElement subIndex="00" name="COB-ID" dataType="07" modification="true"
                  accessUSDO="rw" accessPDO="no" defaultValue="0x00000000" actualValue="0x180"/>
            </CANopenFDDataObject>
            <CANopenFDDataObject index="1017"
            """));
        var xml = CanOpenFile.Xdc.WriteToString(config, CanOpenWriteOptions.Validated);
        var roundTrip = CanOpenFile.Xdc.ReadString(xml, new CanOpenFdReadOptions { StrictParsing = true });
        CanOpenFile.Validate(roundTrip, CanOpenValidationOptions.Strict).Should().BeEmpty();
        roundTrip.ObjectDictionary.Objects[0x1012].DefaultValue.Should().Be("0x00000000");
        roundTrip.ObjectDictionary.Objects[0x1012].ParameterValue.Should().Be("0x180");
    }

    [Theory]
    [InlineData("$NODEID+0x80", 0)]
    [InlineData("$NODEID+0x82", 1)]
    public void EmergencyChecksAllTemplateIds(string factory, int restricted)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.ObjectDictionary.Objects[0x1014] = new() { ObjectType = 7, DataType = 7, DefaultValue = factory };
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Count(i => i.Path == "0x1014" && i.Message.Contains("Restricted")).Should().Be(restricted);
    }

    [Fact]
    public void RelativeIdentifierReportsEachProblemOnce()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.ObjectDictionary.Objects[0x1005] = new() { ObjectType = 7, DataType = 7, DefaultValue = "$NODEID+0x100" };
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Should().ContainSingle(i => i.Path == "0x1005" && i.Message.Contains("Restricted"));
    }

    [Fact]
    public void ZeroCounterWarningIsLimitedToHistoricalDescriptions()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        var counter = objects[0x1019] = new() { ObjectType = 7, DataType = 5, DefaultValue = "0" };
        ValidationSeverity Severity(bool compatible = true) => CanOpenFile.Validate(model, new() { FdCompatibility = compatible })
            .Single(i => i.Path == "0x1019" && i.Code == FdValue).Severity;
        Severity().Should().Be(ValidationSeverity.Error);
        objects[0x1030].SubObjects[1].DefaultValue = "0x51500100";
        Severity(false).Should().Be(ValidationSeverity.Error);
        Severity().Should().Be(ValidationSeverity.Warning);
        counter.DefaultValue = "241";
        Severity().Should().Be(ValidationSeverity.Error);
        counter.DefaultValue = "0";
        objects.Remove(0x1030);
        Severity().Should().Be(ValidationSeverity.Error);
    }
}
