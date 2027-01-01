namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Utilities;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdSyntaxTests
{
    [Theory]
    [InlineData(9, "Text🚀")]
    [InlineData(9, "Text\t")]
    [InlineData(9, "Text\u007F")]
    [InlineData(5, "+1")]
    [InlineData(5, " 5")]
    [InlineData(5, "0X01")]
    [InlineData(3, "-3 ")]
    [InlineData(8, "1e2")]
    [InlineData(17, ".1")]
    [InlineData(10, "file:")]
    [InlineData(10, "file://")]
    [InlineData(10, "file:bad%XZ")]
    [InlineData(10, "file:two words")]
    public void StrictAndModelChecks_RejectNonCanonicalValues(ushort type, string value)
    {
        var doc = XDocument.Parse(Description);
        var ns = doc.Root!.Name.Namespace;
        var obj = doc.Descendants(ns + "CANopenFDDataObject").Single(e => (string?)e.Attribute("index") == "1017");
        var entry = obj.Element(ns + "CANopenFDDataElement")!;
        obj.SetAttributeValue("index", "2005");
        obj.SetAttributeValue("dataType", type.ToString("X2"));
        entry.SetAttributeValue("dataType", type.ToString("X2"));
        entry.SetAttributeValue("defaultValue", value);
        var xml = doc.ToString();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, new() { StrictParsing = true }));
        var imported = CanOpenFile.Xdd.ReadString(xml);
        imported.ObjectDictionary.Objects[0x2005].DefaultValue.Should().Be(value);
        CanOpenFile.Validate(imported).Should().ContainSingle(i =>
            i.Path == "0x2005" && i.Code == ValidationIssueCodes.FdValue);
    }

    [Theory]
    [InlineData(9, "Gerät")]
    [InlineData(9, "22 °C")]
    [InlineData(10, "file:my file.bin")]
    [InlineData(10, "file:Gerät.bin")]
    [InlineData(10, "file:測定/Probe%20🚀.bin")]
    [InlineData(15, "FILE:Gerät 1.bin")]
    [InlineData(15, "file:a b")]
    [InlineData(8, "0")]
    public void LegacyLiterals_ValidatedWriteAndExportPreserveSpelling(ushort type, string value)
    {
        var xml = AddLiteral(Description, type, "defaultValue", value);
        var model = CanOpenFile.Xdd.ReadString(xml);
        var compatible = new CanOpenValidationOptions { FdCompatibility = true };
        foreach (var options in new[] { CanOpenValidationOptions.Default, CanOpenValidationOptions.Strict, compatible })
        {
            var issue = CanOpenFile.Validate(model, options).Should().ContainSingle().Which;
            issue.Path.Should().Be("0x2005");
            issue.Code.Should().Be(ValidationIssueCodes.FdValue);
            issue.Severity.Should().Be(options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error);
        }
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdd.WriteToString(model, CanOpenWriteOptions.Validated));
        var written = CanOpenFile.Xdd.WriteToString(model, new()
        {
            ValidateBeforeWrite = true, AllowWarnings = true, ValidationOptions = compatible
        });
        var export = CanOpenFile.Xdd.ExportCanonicalString(xml, "1234ABCD_Device.xdd");
        export.Losses.Should().BeEmpty();
        foreach (var result in new[] { xml, written, export.Xml })
        {
            CanOpenFile.Xdd.ReadString(result).ObjectDictionary.Objects[0x2005].DefaultValue.Should().Be(value);
            Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(result, new() { StrictParsing = true }));
        }
    }

    internal static string AddLiteral(string source, ushort type, string field, string value)
    {
        var doc = XDocument.Parse(source);
        var ns = doc.Root!.Name.Namespace;
        var sample = doc.Descendants(ns + "CANopenFDDataObject").Single(e => (string?)e.Attribute("index") == "1017");
        var obj = new XElement(sample);
        sample.AddAfterSelf(obj);
        obj.SetAttributeValue("index", "2005");
        obj.SetAttributeValue("dataType", type.ToString("X2"));
        var entry = obj.Element(ns + "CANopenFDDataElement")!;
        entry.SetAttributeValue("dataType", type.ToString("X2"));
        if (field == "actualValue")
            entry.SetAttributeValue("defaultValue", null);
        entry.SetAttributeValue(field, value);
        return doc.ToString();
    }

    [Fact]
    public void Configuration_UnicodeReferenceKeepsEscapesAndReportsTheRightIssue()
    {
        const string reference = "file:Gerät%20A.bin";
        var xml = AddLiteral(Probe, 10, "actualValue", reference);
        var device = CanOpenFile.Xdc.ReadString(xml);
        var warning = CanOpenFile.Validate(device, new() { FdCompatibility = true }).Should().ContainSingle().Which;
        warning.Severity.Should().Be(ValidationSeverity.Warning);
        warning.Message.Should().Contain("non-ASCII");
        CanOpenFile.Xdc.UpdateCompatibleString(xml, device).Should().Be(xml);
        var escaped = xml.Replace(reference, "file:Ger%C3%A4t%20A.bin");
        var strict = CanOpenFile.Xdc.ReadString(escaped, new() { StrictParsing = true });
        CanOpenFile.Validate(strict).Should().BeEmpty();
        CanOpenFile.Validate(strict, new() { FdCompatibility = true }).Should().BeEmpty();
    }

    [Fact]
    public void Configuration_LegacyActualTextNeedsBothWriteOptions()
    {
        var device = CanOpenFile.Xdc.ReadString(AddLiteral(Probe, 9, "actualValue", "Gerät"));
        var compatible = new CanOpenValidationOptions { FdCompatibility = true };
        CanOpenFile.Validate(device, compatible).Should().ContainSingle(i =>
            i.Path == "0x2005" && i.Code == ValidationIssueCodes.FdValue && i.Severity == ValidationSeverity.Warning);
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(device, new()
        {
            ValidateBeforeWrite = true, ValidationOptions = compatible
        }));
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(device, new()
        {
            ValidateBeforeWrite = true, AllowWarnings = true
        }));
        var result = CanOpenFile.Xdc.WriteToString(device, new()
        {
            ValidateBeforeWrite = true, AllowWarnings = true, ValidationOptions = compatible
        });
        CanOpenFile.Xdc.ReadString(result).ObjectDictionary.Objects[0x2005].ParameterValue.Should().Be("Gerät");
        Assert.Throws<ArgumentException>(() => device.ObjectDictionary.SetParameterValue(0x2005, "Gerät"));
    }

    [Theory]
    [InlineData(9, "Text\t")]
    [InlineData(9, "A\u007F")]
    [InlineData(9, "A\uFFFF")]
    [InlineData(10, "file:")]
    [InlineData(10, "file:   ")]
    [InlineData(10, "file:bad %XZ")]
    [InlineData(10, "file:Gerät%XZ.bin")]
    [InlineData(10, "file:Ger%ä1t.bin")]
    [InlineData(10, "file:Gerät\t.bin")]
    [InlineData(10, "file:Gerät\u0085.bin")]
    [InlineData(10, "file:Gerät\u202E.bin")]
    [InlineData(10, "file:Gerät\u2028.bin")]
    [InlineData(10, "file:Gerät\uFFFF.bin")]
    [InlineData(15, "file:Gerät?.bin")]
    [InlineData(10, "GG")]
    [InlineData(11, "00xy")]
    public void Compatibility_StillRejectsMalformedTextAndBinaryValues(ushort type, string value)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.ObjectDictionary.Objects[0x2005] = new() { DataType = type, ParameterValue = value };
        CanOpenFile.Validate(model, new() { FdCompatibility = true }).Should().ContainSingle(i =>
            i.Path == "0x2005" && i.Code == ValidationIssueCodes.FdValue && i.Severity == ValidationSeverity.Error);
    }

    [Theory]
    [InlineData(9, "ü")]
    [InlineData(10, "file:%")]
    [InlineData(10, "file:Gerät.bin")]
    [InlineData(15, "file:a b")]
    public void TypedWrite_InvalidTextIsAnArgumentError(ushort type, string text)
    {
        var dictionary = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        dictionary.Objects[0x1017].DataType = type;
        var error = Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1017, (object)text));
        error.ParamName.Should().Be("value");
        error.InnerException.Should().BeOfType<FormatException>();
        var direct = Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1017, text));
        direct.InnerException.Should().BeOfType<FormatException>();
        dictionary.Objects[0x1017].ParameterValue.Should().Be("250");
        dictionary.Objects[0x1018].SubObjects[1].DataType = type;
        Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1018, 1, text))
            .InnerException.Should().BeOfType<FormatException>();
        if (type != 9)
            dictionary.SetParameterValue(0x1018, 1, "FF").Should().BeTrue();
    }

    [Theory]
    [InlineData(8, "0")]
    [InlineData(8, "1")]
    [InlineData(8, "1e3")]
    [InlineData(8, ".5")]
    [InlineData(6, "0XFF")]
    [InlineData(6, "+5")]
    public void Compatibility_WarnsOnlyForRepresentableNumbers(ushort type, string value)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var entry = model.ObjectDictionary.Objects[0x2005] = new() { DataType = type, DefaultValue = value };
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        CanOpenFile.Validate(model).Should().ContainSingle(i => i.Code == ValidationIssueCodes.FdValue)
            .Which.Severity.Should().Be(ValidationSeverity.Error);
        CanOpenFile.Validate(model, options).Should().ContainSingle(i => i.Code == ValidationIssueCodes.FdValue)
            .Which.Severity.Should().Be(ValidationSeverity.Warning);
        entry.LowLimit = type == 8 ? "2000" : "+500";
        var issues = CanOpenFile.Validate(model, options).Where(i => i.Code == ValidationIssueCodes.FdValue).ToList();
        issues.Count(i => i.Severity == ValidationSeverity.Warning).Should().Be(2);
        issues.Should().ContainSingle(i => i.Severity == ValidationSeverity.Error);
        entry.LowLimit = null;
        entry.DefaultValue = "bogus";
        CanOpenFile.Validate(model, options).Should().ContainSingle(i => i.Code == ValidationIssueCodes.FdValue)
            .Which.Severity.Should().Be(ValidationSeverity.Error);
    }

    [Fact]
    public void WhitespaceNumericLimits_AreAbsentLikeWhitespaceValues()
    {
        var input = Probe.Replace("actualValue=\"250\"", "lowLimit=\"  \" highLimit=\"  \" actualValue=\"250\"");
        var device = CanOpenFile.Xdc.ReadString(input, new() { StrictParsing = true });
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Validate(device, new() { FdCompatibility = true }).Should().BeEmpty();
        CanOpenFile.Xdc.WriteToString(device, CanOpenWriteOptions.Validated).Should().Contain("lowLimit=\"  \"");
    }

    [Fact]
    public void TypedFormatting_ProducesRoundTrippableValues()
    {
        FdValue.ParseChecked("+12", 3).Should().Be((short)12);
        FdValue.ParseChecked("0x10", 5).Should().Be((byte)16);
        FdValue.ParseChecked("010", 5).Should().Be((byte)10);
        FdValue.ParseChecked("-1.0e+2", 8).Should().Be(-100f);
        FdValue.ParseChecked("file:///data%20bytes.bin", 15).Should().Be("file:///data%20bytes.bin");
        FdValue.ParseChecked("file://data.bin", 10).Should().Be("file://data.bin");
        FdValue.ParseChecked("004100FC", 11).Should().Be("Aü");
        FdValue.Format(1.0f, 8).Should().Be("1.0");
        FdValue.Format(1.5, 17).Should().Be("1.5");
        FdValue.Format(1e30, 17).Should().Be("1.0E+30");
        FdValue.Format(" Text~", 9).Should().Be(" Text~");
        FdValue.Format("file:sample", 10).Should().Be("file:sample");
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x1017].LowLimit = "+1";
        CanOpenFile.Validate(device).Should().ContainSingle(i => i.Code == ValidationIssueCodes.FdValue);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InvalidInternalNames_CanBePreservedOrRenamed(int body)
    {
        var doc = XDocument.Parse(Probe);
        doc.Descendants(doc.Root!.Name.Namespace + "ProfileBody").ElementAt(body).SetAttributeValue("fileName", "wrong name.xdd");
        var xml = doc.ToString();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xml, new() { StrictParsing = true }));
        var device = CanOpenFile.Xdc.ReadString(xml);
        CanOpenFile.Validate(device).Should().ContainSingle().Which.Path.Should().Be(body == 0 ? "FileInfo.FileName" : "NetworkProfile.FileName");
        if (body == 1)
        {
            foreach (var options in new[] { CanOpenWriteOptions.Default, CanOpenWriteOptions.Validated })
            {
                var repaired = CanOpenFile.Xdc.WriteToString(device, options);
                repaired.Should().NotContain("wrong name");
                CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(repaired, new() { StrictParsing = true })).Should().BeEmpty();
            }
        }
        CanOpenFile.Validate(device, new() { FdCompatibility = true }).Should().ContainSingle()
            .Which.Severity.Should().Be(ValidationSeverity.Warning);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, device).Should().Be(xml);
        device.FileInfo.FileName = "Valid.xdc";
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Xdc.WriteToString(device).Should().NotContain("wrong name");
    }

    [Fact]
    public void NetworkName_SameNameAssignmentRepairsOnlyTheInvalidBody()
    {
        var input = Probe.Replace("CommunicationNetwork_CANopenFD\" fileName=\"Probe.xdc",
            "CommunicationNetwork_CANopenFD\" fileName=\"wrong name.xdd");
        var device = CanOpenFile.Xdc.ReadString(input);
        CanOpenFile.Validate(device).Should().ContainSingle().Which.Message.Should().Contain("network profile");
        CanOpenFile.Xdc.UpdateCompatibleString(input, device).Should().Be(input);
        CanOpenFile.Xdc.UpdateString(input, device, CanOpenWriteOptions.Validated).Should().Be(Probe);
        var detached = CanOpenFile.Xdc.ReadString(input);
        detached.DeviceInfo.Fd!.Source = null;
        CanOpenFile.Validate(detached).Should().BeEmpty();

        device.FileInfo.FileName = "Probe.xdc";
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Xdc.UpdateCompatibleString(input, device).Should().Be(Probe);
        var output = CanOpenFile.Xdc.WriteToString(device, CanOpenWriteOptions.Validated);
        output.Should().NotContain("wrong name");
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(output, new() { StrictParsing = true })).Should().BeEmpty();

        var valid = input.Replace("wrong name.xdd", "Other.xdc");
        var independent = CanOpenFile.Xdc.ReadString(valid);
        independent.FileInfo.FileName = "Probe.xdc";
        CanOpenFile.Xdc.UpdateCompatibleString(valid, independent).Should().Be(valid);
    }

    [Fact]
    public void TypedWrite_NumericContractsAndCompatibilityOverflow()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var dictionary = device.ObjectDictionary;
        var item = dictionary.Objects[0x1017];
        item.ParameterValue = "+70000";
        CanOpenFile.Validate(device, new() { FdCompatibility = true }).Should().ContainSingle(i =>
            i.Code == ValidationIssueCodes.FdValue && i.Severity == ValidationSeverity.Error);
        item.DataType = 5;
        Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1017, 300));
        item.DataType = 8;
        Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1017, float.NaN));
        dictionary.SetParameterValue(0x1017, 1f).Should().BeTrue();
        item.ParameterValue.Should().Be("1.0");
        dictionary.SetParameterValue(0x1017, "1e3").Should().BeTrue();
        item.ParameterValue.Should().Be("1e3");
        item.DataType = null;
        dictionary.SetParameterValue(0x1017, "raw").Should().BeTrue();
        item.DataType = 9;
        dictionary.SetParameterValue(0x1017, (string)null!).Should().BeTrue();
        item.ParameterValue.Should().BeNull();
    }

    [Fact]
    public void DescriptionName_MustMatchItsVendor()
    {
        var xml = Description.Replace("1234ABCD_Probe.xdd", "00112233_Probe.xdd");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, new() { StrictParsing = true }));
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(xml)).Should().ContainSingle().Which.Path.Should().Be("FileInfo.FileName");
    }
}
