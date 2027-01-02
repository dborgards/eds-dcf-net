namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdNameTests
{
    [Theory]
    [InlineData("Error register", "I/O", "0x1001")]
    [InlineData("Errors", "DIn_0", "0x1001:00")]
    [InlineData("Logical devices", "Bad★Name", "0x1000:00")]
    [InlineData("Logical devices", "Вход", "0x1000:00")]
    public void Names_PreserveSpellingAndDiagnoseTheOwningField(string before, string after, string path)
    {
        string Change(string xml) => xml.Replace($"name=\"{before}\"", $"name=\"{after}\"");
        var xml = Change(Probe);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var legacy = new CanOpenValidationOptions { FdCompatibility = true };
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Path.Should().Be(path);
        CanOpenFile.Validate(model, legacy).Should().ContainSingle().Which.Severity.Should().Be(ValidationSeverity.Warning);
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(Change(Description)), CanOpenValidationOptions.Strict)
            .Should().ContainSingle(i => i.Code == ValidationIssueCodes.FdAttribute &&
                i.Severity == ValidationSeverity.Error && i.Path == path);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
        model.ObjectDictionary.Objects[0x2001].ParameterValue = "7";
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Contain($"name=\"{after}\"");
        CanOpenFile.Xdc.WriteToString(model).Should().Contain($"name=\"{after}\"");
        foreach (var export in new[] { CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc"),
                     CanOpenFile.Xdd.ExportStrictString(Change(Description), "1234ABCD_Probe.xdd") })
            export.Blockers.Should().ContainSingle(b => b.Code == ValidationIssueCodes.FdAttribute && b.Path == path);
    }

    [Fact]
    public void Names_AcceptLatinLettersDigitsWhitespaceAndSigns()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var obj = model.ObjectDictionary.Objects[0x1001];
        obj.ParameterName = "Öl + Łódź-9";
        obj.FdAccess = obj.FdAccess! with { ElementName = null };
        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml)).Should().BeEmpty();
        obj.ParameterName = "I/O";
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Path.Should().Be("0x1001");
    }
}
