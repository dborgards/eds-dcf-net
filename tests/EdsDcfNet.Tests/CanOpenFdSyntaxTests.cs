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
    [InlineData(9, "ü")]
    [InlineData(10, "file:%")]
    public void TypedWrite_InvalidTextIsAnArgumentError(ushort type, string text)
    {
        var dictionary = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        dictionary.Objects[0x1017].DataType = type;
        var error = Assert.Throws<ArgumentException>(() => dictionary.SetParameterValue(0x1017, (object)text));
        error.ParamName.Should().Be("value");
        error.InnerException.Should().BeOfType<FormatException>();
        dictionary.Objects[0x1017].ParameterValue.Should().Be("250");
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
    public void DescriptionName_MustMatchItsVendor()
    {
        var xml = Description.Replace("1234ABCD_Probe.xdd", "00112233_Probe.xdd");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, new() { StrictParsing = true }));
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(xml)).Should().ContainSingle().Which.Path.Should().Be("FileInfo.FileName");
    }
}
