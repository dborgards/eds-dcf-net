namespace EdsDcfNet.Tests;

using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using EdsDcfNet.Compatibility;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

/// <summary>Each named counterexample is derived from one redistributable positive fixture.</summary>
public class CanOpenFdConformanceTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));

    [Theory]
    [InlineData("Probe", "0x20000040", "0x20000020", FdMapping, "0x1A00:01")]
    [InlineData("Probe", "0x187", "0x40000187", FdPdoParameter, "0x1800:01")]
    [InlineData("Joystick2D", "0x60000408", "0x60000108", FdProfile, "0x1A00:03")]
    [InlineData("Joystick3D", "0x64010310", "0x64010110", FdProfile, "0x1A00:03")]
    [InlineData("Gateway", "0x00000180", "0x00000181", FdProfile, "0x0060")]
    [InlineData("GatewayDual", "0x60110208", "0x60100208", FdMapping, "0x1600:01")]
    [InlineData("Inputs", "0x60000108", "0x60000208", FdProfile, "0x1A00:01")]
    [InlineData("Inverter", "0x60440010", "0x60430010", FdProfile, "0x1A00:03")]
    [InlineData("Axes", "0x687A0020", "0x607A0020", FdProfile, "0x1601:04")]
    [InlineData("Encoder", "0x60040020", "0x65010020", FdProfile, "0x1A01:01")]
    [InlineData("Slope", "0x60200010", "0x60100010", FdProfile, "0x1A00:02")]
    [InlineData("Valve", "0x63000110", "0x63010110", FdProfile, "0x1600:02")]
    [InlineData("HydraulicDrive", "0x65010120", "0x65000120", FdProfile, "0x1A00:02")]
    public void SemanticPair(string name, string original, string wrong, string code, string path)
    {
        var xml = Fixture(name);
        var positive = CanOpenFile.Xdc.ReadString(xml, Strict);
        CanOpenFile.Validate(positive, Profiles).Should().BeEmpty();
        CanOpenFile.Xdc.UpdateCompatibleString(xml, positive).Should().Be(xml);
        var output = CanOpenFile.Xdc.WriteToString(positive, CanOpenWriteOptions.Validated);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(output, Strict), Profiles).Should().BeEmpty();
        var negative = CanOpenFile.Xdc.ReadString(xml.Replace(original, wrong), Strict);
        CanOpenFile.Validate(negative, Profiles).Should().ContainSingle(i =>
            i.Code == code && i.Path == path && i.Severity == ValidationSeverity.Error);
        if (code == FdProfile)
            CanOpenFile.Validate(negative).Should().NotContain(i => i.Code == FdProfile);
    }

    [Theory]
    [InlineData("clockValActual", "40")]
    [InlineData("bitratesIndexActualInfo", "diagnostic")]
    public void LegacyCommissioning(string field, string value)
    {
        var xml = Probe.Replace("actualBitrates=", $"{field}='{value}' actualBitrates=");
        var path = "deviceCommissioning/" + field;
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(xml);
        read.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
        read.Diagnostics.Single().Path.Should().EndWith("/" + path);
        var failure = Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xml, Strict));
        failure.Code.Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
        failure.Message.Should().Contain(path);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, read.Model).Should().Be(xml);
        read.Model.ObjectDictionary.Objects[0x1017].ParameterValue = "251";
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(xml, read.Model);
        edited.Should().Be(xml.Replace("actualValue=\"250\"", "actualValue=\"251\""));
        var exported = CanOpenFile.Xdc.ExportCanonicalString(edited, "Probe.xdc");
        var loss = exported.Losses.Should().ContainSingle().Which;
        loss.Path.Should().Be(path);
        loss.Kind.Should().Be(WriteDiagnosticKind.Omitted);
        CanOpenFile.Xdc.ReadString(exported.Xml, Strict).ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("251");
        var again = CanOpenFile.Xdc.ExportCanonicalString(exported.Xml, "Probe.xdc");
        again.Losses.Should().BeEmpty();
        again.Xml.Should().Be(exported.Xml);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HeaderPair(bool configured)
    {
        var xml = configured ? Probe : Description;
        var missing = xml.Replace("<ProfileSource>EdsDcfNet</ProfileSource>", "");
        void Read(string input)
        {
            if (configured)
                CanOpenFile.Xdc.ReadString(input, Strict);
            else
                CanOpenFile.Xdd.ReadString(input, Strict);
        }
        Read(xml);
        Assert.Throws<EdsParseException>(() => Read(missing)).Message.Should().Contain("ProfileHeader").And.Contain("ProfileSource");
    }

    private static string InvalidLanguage() => Fixture("Languages")
        .Replace("lang=\"en\">Counter and status", "lang=\"not_a_language\">Counter and status");

    [Fact]
    public void LanguagePair_SeparatesBuiltInStructureFromXmlSchema()
    {
        // Independent, synthetic XSD language check for CI. Full Annex A is tested separately.
        var language = XmlSchemaType.GetBuiltInSimpleType(new XmlQualifiedName("language", XmlSchema.Namespace))!.Datatype!;
        string Read(string xml)
        {
            var device = CanOpenFile.Xdc.ReadString(xml, Strict);
            return CanOpenFdMetadata.GetTexts(device.DeviceInfo, CanOpenFdTextGroup.Capabilities)[0].Language;
        }
        var text = Fixture("Languages");
        language.ParseValue(Read(text), new NameTable(), null).Should().Be("en");
        Assert.Throws<EdsParseException>(() => Read(InvalidLanguage())).Message.Should().Contain("lang");
        var tolerant = CanOpenFile.Xdc.ReadString(InvalidLanguage());
        var invalid = CanOpenFdMetadata.GetTexts(tolerant.DeviceInfo, CanOpenFdTextGroup.Capabilities)[0].Language;
        Assert.Throws<XmlSchemaException>(() => language.ParseValue(invalid, new NameTable(), null));
    }

    [Theory]
    [InlineData("granularity=\"0\"", "granularity=\"9\"", FdAttribute, "DeviceInfo.Granularity")]
    [InlineData("bitratesIndex=\"22\"", "bitratesIndex=\"23\"", FdBitrate, "DeviceInfo.Fd.Bitrates")]
    [InlineData("defaultValue=\"0x1234ABCD\"", "", FdMandatory, "0x1018:01")]
    public void ModelPair_StrictXmlDoesNotGuaranteeStrictExport(string from, string to, string code, string path)
    {
        foreach (var configured in new[] { true, false })
        {
            var original = configured ? Probe : Description;
            var negative = original.Replace(from, to);
            negative.Should().NotBe(original);
            CanOpenFdStrictExport Export(string text) => configured
                ? CanOpenFile.Xdc.ExportStrictString(text, "Probe.xdc")
                : CanOpenFile.Xdd.ExportStrictString(text, "1234ABCD_Probe.xdd");
            Export(original).Blockers.Should().BeEmpty();
            var issues = configured ? CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(negative, Strict))
                : CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(negative, Strict));
            issues.Should().ContainSingle(i => i.Code == code && i.Path == path && i.Severity == ValidationSeverity.Error);
            var result = Export(negative);
            result.Xml.Should().BeNull();
            result.Blockers.Should().ContainSingle(b => b.Stage == CanOpenFdExportStage.Model && b.Code == code && b.Path == path);
        }
    }

    [Theory]
    [InlineData("0x80000180", "0x00000180", FdValue, "0x1005")]
    [InlineData("0x80000100", "0xC0000100", FdValue, "0x1012")]
    [InlineData("0x87", "0x40000087", FdValue, "0x1014")]
    [InlineData("0x007FFFFF", "0x00070001", FdValue, "0x1016:01")]
    [InlineData("0x00010001", "0x00010000", FdValue, "0x1016:01")]
    [InlineData("name=\"Module count\"", "name=\"Module count\" actualValue=\"1\"", FdMandatory, "0x1027:01")]
    public void ServicePair(string from, string to, string code, string path)
    {
        var source = Fixture("Services");
        var device = CanOpenFile.Xdc.ReadString(source, Strict);
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Xdc.UpdateCompatibleString(source, device).Should().Be(source);
        var original = CanOpenFile.Xdc.ExportStrictString(source, "Services.xdc");
        original.Blockers.Should().BeEmpty();
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(original.Xml!, Strict)).Should().BeEmpty();

        source.Split(new[] { from }, StringSplitOptions.None).Should().HaveCount(2);
        var xml = source.Replace(from, to);
        var negative = CanOpenFile.Xdc.ReadString(xml, Strict);
        var error = CanOpenFile.Validate(negative).Should().ContainSingle().Which;
        error.Code.Should().Be(code);
        error.Path.Should().Be(path);
        error.Severity.Should().Be(ValidationSeverity.Error);
        var blocked = CanOpenFile.Xdc.ExportStrictString(xml, "Services.xdc");
        blocked.Xml.Should().BeNull();
        blocked.Blockers.Should().ContainSingle(b => b.Stage == CanOpenFdExportStage.Model && b.Code == code && b.Path == path);
    }

    [Fact]
    public void UnitPair_ValidFilesStillNeedCompatibilityReview()
    {
        var xml = Fixture("Services");
        var before = CanOpenFile.Xdc.ReadString(xml, Strict);
        var after = CanOpenFile.Xdc.ReadString(xml.Replace("unit=\"ms\"", "unit=\"s\""), Strict);
        CanOpenFile.Validate(before).Should().BeEmpty();
        CanOpenFile.Validate(after).Should().BeEmpty();
        CanOpenCompatibility.Compare(before, before).Should().BeEmpty();
        var change = CanOpenCompatibility.Compare(before, after).Should().ContainSingle().Which;
        change.Rule.Id.Should().Be("CMP021");
        change.Impact.Should().Be(CompatibilityImpact.Review);
        change.Index.Should().Be(0x1017);
        change.Attribute.Should().Be("unit");
    }

    [Fact]
    public void IdentityPair_PreserveBooleanFlagAcrossEdits()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe, Strict);
        CanOpenFdMetadata.SetIdentityReadOnly(device.DeviceInfo, "vendorID", false);
        var xml = CanOpenFile.Xdc.UpdateCompatibleString(Probe, device);
        xml.Should().Be(Probe.Replace("<vendorID>", "<vendorID readOnly=\"false\">"));
        var exported = CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc");
        exported.Blockers.Should().BeEmpty();
        CanOpenFdMetadata.GetIdentityReadOnly(CanOpenFile.Xdc.ReadString(exported.Xml!, Strict).DeviceInfo, "vendorID")
            .Should().BeFalse();

        // Strict structural reading does not interpret this optional UI hint.
        // Its typed accessor must still reject an invalid flag without Annex A.
        var invalid = CanOpenFile.Xdc.ReadString(InvalidIdentityFlag(), Strict);
        CanOpenFile.Validate(invalid).Should().BeEmpty();
        Assert.Throws<EdsParseException>(() => CanOpenFdMetadata.GetIdentityReadOnly(invalid.DeviceInfo, "vendorID"));
    }

    private static string InvalidIdentityFlag() => Probe.Replace("<vendorID>", "<vendorID readOnly=\"maybe\">");

    [Theory]
    [InlineData("Valve", "6044")]
    [InlineData("Encoder", "6000")]
    public void AccessPair_OnlyProfileValidationRejectsReadOnlyOperatingParameters(string fixture, string index)
    {
        var original = Fixture(fixture);
        var positive = CanOpenFile.Xdc.ReadString(original, Strict);
        CanOpenFile.Validate(positive, Profiles).Should().BeEmpty();
        var xml = XDocument.Parse(original);
        var ns = xml.Root!.Name.Namespace;
        var operating = xml.Descendants(ns + "CANopenFDDataObject").Single(o => (string?)o.Attribute("index") == index)
            .Elements(ns + "CANopenFDDataElement").Single(e => (string?)e.Attribute("subIndex") == "00");
        operating.Attribute("accessUSDO")!.Value.Should().Be("rw");
        operating.SetAttributeValue("accessUSDO", "ro");
        var changed = xml.ToString();
        var exported = CanOpenFile.Xdc.ExportStrictString(changed, fixture + ".xdc");
        exported.Blockers.Should().BeEmpty();
        var device = CanOpenFile.Xdc.ReadString(exported.Xml!, Strict);
        device.ObjectDictionary.Objects[0x1017].FdAccess.Should().Be(positive.ObjectDictionary.Objects[0x1017].FdAccess);
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x" + index && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void ConversionPair_DroppingSoleVendorValueRequiresRepairBeforeStrictExport()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe.Replace("defaultValue=\"0x1234ABCD\"", "actualValue=\"0x1234ABCD\""), Strict);
        CanOpenFile.Validate(model).Should().BeEmpty();
        const string name = "1234ABCD_Probe.xdd";
        CanOpenFdConverter.GetDescriptionLosses(model).Should().Contain("0x1018:01.actualValue");
        Assert.Throws<InvalidOperationException>(() => CanOpenFdConverter.ToDescription(model, name));
        var sheet = CanOpenFdConverter.ToDescription(model, name, discardConfiguration: true);
        var vendor = sheet.ObjectDictionary.Objects[0x1018].SubObjects[1];
        vendor.DefaultValue.Should().BeNull();
        vendor.ParameterValue.Should().BeNull();
        CanOpenFdStrictExport Export() => CanOpenFile.Xdd.ExportStrictString(CanOpenFile.Xdd.WriteToString(sheet), name);
        Export().Blockers.Should().ContainSingle(b => b.Code == FdMandatory && b.Path == "0x1018:01");
        vendor.DefaultValue = "0x1234ABCD";
        Export().Blockers.Should().BeEmpty();
        model.ObjectDictionary.Objects[0x1018].SubObjects[1].ParameterValue.Should().Be("0x1234ABCD");
    }

    [Theory]
    [InlineData("0x1CF40200")]
    [InlineData("0x1CF30100")]
    public void UnknownOrClassicGatewayEdition_IsUnsupportedInBothFormats(string edition)
    {
        // A synthetic selector only. Inputs.xdc is not an IO-Link gateway example.
        var text = Fixture("Inputs").Replace("0x00010191", "0x000001CF").Replace("0x19140100", edition);
        var configuration = CanOpenFile.Xdc.ReadString(text, Strict);
        var sheet = CanOpenFdConverter.ToDescription(configuration, "1234ABCD_Gateway.xdd", discardConfiguration: true);
        var description = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(sheet), Strict);
        foreach (var issues in new[] { CanOpenFile.Validate(configuration, Profiles), CanOpenFile.Validate(description, Profiles) })
        {
            issues.Should().NotContain(i => i.Code == FdProfile);
            var warning = issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported).Which;
            warning.Path.Should().Be("0x1000:01");
            warning.Severity.Should().Be(ValidationSeverity.Warning);
            warning.Message.Should().Contain("463");
        }
    }

    [Fact]
    public void AnnexA_IndependentOfSemanticErrors()
    {
        var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(directory), "Supply the Annex A schemas for this integration test.");
        var schema = CanOpenFdSchema.Load(directory!);
        foreach (var name in new[] { "Probe", "Inputs", "Inverter", "Axes", "Encoder", "Slope", "Valve", "HydraulicDrive", "Languages", "Services", "Joystick2D", "Joystick3D", "Gateway", "GatewayDual" })
            schema.Validate(Fixture(name));
        schema.Validate(Description);
        schema.Validate(Probe.Replace("<vendorID>", "<vendorID readOnly=\"false\">"));
        Assert.Throws<EdsParseException>(() => schema.Validate(InvalidIdentityFlag())).Message.Should().Contain("readOnly");
        schema.Validate(Fixture("Services").Replace("0x80000100", "0xC0000100"));
        schema.Validate(Fixture("Joystick2D").Replace("0x60000408", "0x60000108"));
        foreach (var original in new[] { Probe, Description })
        {
            schema.Validate(original.Replace("granularity=\"0\"", "granularity=\"9\""));
            schema.Validate(original.Replace("bitratesIndex=\"22\"", "bitratesIndex=\"23\""));
            schema.Validate(original.Replace("defaultValue=\"0x1234ABCD\"", ""));
        }
        var invalidLanguage = InvalidLanguage();
        CanOpenFile.Xdc.ExportStrictString(invalidLanguage, "Languages.xdc").Blockers.Should()
            .ContainSingle(b => b.Stage == CanOpenFdExportStage.Syntax);
        var blocked = CanOpenFile.Xdc.ExportStrictString(invalidLanguage, "Languages.xdc", schema);
        blocked.Xml.Should().BeNull();
        blocked.Blockers.Should().ContainSingle(b => b.Stage == CanOpenFdExportStage.Schema);
        schema.Validate(Probe.Replace("0x20000040", "0x20000020"));
        Assert.Throws<EdsParseException>(() => schema.Validate(invalidLanguage))
            .Message.Should().Contain("lang");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DictionaryPairs_DistinguishSyntaxModelAndProfileChecks(bool xdc)
    {
        var name = FdDictionaryMatrix.Name(xdc);
        var good = FdDictionaryMatrix.Positive(xdc);
        CanOpenFdStrictExport Export(string text) => xdc
            ? CanOpenFile.Xdc.ExportStrictString(text, name) : CanOpenFile.Xdd.ExportStrictString(text, name);
        IReadOnlyList<ValidationIssue> Validate(string text) => xdc
            ? CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(text, Strict), Profiles)
            : CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(text, Strict), Profiles);

        Validate(good).Should().BeEmpty();
        Export(good).Blockers.Should().BeEmpty();
        foreach (var (id, xml, code, path) in FdDictionaryMatrix.Mutations(good))
        {
            var result = Export(xml);
            if (id == 55)
            {
                Assert.Throws<EdsParseException>(() => Validate(xml)).Message.Should().Contain("ProfileName");
                result.Xml.Should().BeNull();
                var syntax = result.Blockers.Should().ContainSingle().Which;
                syntax.Stage.Should().Be(CanOpenFdExportStage.Syntax);
                syntax.Message.Should().Contain("ProfileName");
                continue;
            }

            var failure = Validate(xml).Should().ContainSingle("FD-{0}", id).Which;
            failure.Code.Should().Be(code);
            failure.Severity.Should().Be(ValidationSeverity.Error);
            failure.Path.Should().Be(path);
            if (id == 56)
            {
                // Strict export does not opt in to profile validation.
                result.Blockers.Should().BeEmpty();
                result.Xml.Should().NotBeNull();
                continue;
            }
            result.Xml.Should().BeNull();
            var blocker = result.Blockers.Should().ContainSingle("FD-{0}", id).Which;
            blocker.Stage.Should().Be(CanOpenFdExportStage.Model);
            blocker.Code.Should().Be(code);
            blocker.Path.Should().Be(path);
        }
    }
}
