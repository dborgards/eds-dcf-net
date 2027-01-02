namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;

public class CanOpenFdXmlRulesTests
{
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };

    private static void Reject(Action<XDocument> change, string field)
    {
        string Change(string source)
        {
            var doc = XDocument.Parse(source);
            change(doc);
            return doc.ToString();
        }

        var xdc = Change(Probe);
        var xdd = Change(Description);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xdc, Strict)).Message.Should().Contain(field);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xdd, Strict)).Message.Should().Contain(field);
        foreach (var result in new[] { CanOpenFile.Xdc.ExportStrictString(xdc, "Probe.xdc"),
                     CanOpenFile.Xdd.ExportStrictString(xdd, "1234ABCD_Probe.xdd") })
        {
            result.Xml.Should().BeNull();
            result.Blockers.Should().Contain(b => b.Stage == CanOpenFdExportStage.Syntax && b.Message.Contains(field));
        }

        var model = CanOpenFile.Xdc.ReadString(xdc);
        CanOpenFile.Xdc.UpdateCompatibleString(xdc, model).Should().Be(xdc);
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated))
            .ToString().Should().Contain(field);
    }

    [Theory]
    [InlineData(0, "ProfileTechnology", "EtherCAT")]
    [InlineData(1, "ProfileTechnology", "CANopen")]
    [InlineData(0, "ProfileClassID", "CommunicationNetwork")]
    [InlineData(1, "ProfileClassID", "AIP")]
    [InlineData(0, "formatName", "CANopenFD")]
    [InlineData(1, "formatName", "Other")]
    [InlineData(0, "ISO15745Part", "0")]
    [InlineData(1, "ISO15745Edition", "-1")]
    [InlineData(1, "ISO15745Part", "1.5")]
    public void Identity_RejectsContradictoryOrMalformedReferences(int body, string field, string value)
        => Reject(doc =>
        {
            var profile = doc.Root!.Elements().ElementAt(body);
            var ns = profile.Name.Namespace;
            if (field == "formatName")
                profile.Element(ns + "ProfileBody")!.SetAttributeValue(field, value);
            else
                profile.Descendants(ns + field).Single().Value = value;
        }, field);

    [Fact]
    public void Identity_AnnexBSpellingAndPositiveIntegersSurvive()
    {
        var xml = Probe.Replace("CANopen FD</", "CANopenFD</").Replace("CommunicationNetwork</", "Device</")
            .Replace("fileCreator=", "formatName='CANopen FD' fileCreator=")
            .Replace("<ISO15745Part>1", "<ISO15745Part> +001 ");
        CanOpenFile.Xdc.UpdateCompatibleString(xml, CanOpenFile.Xdc.ReadString(xml, Strict)).Should().Be(xml);
        CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc").Blockers.Should().BeEmpty();
    }

    [Theory]
    [InlineData("label", "eng")]
    [InlineData("description", "garbage")]
    [InlineData("label", "en-123")]
    [InlineData("description", "en-US-extra")]
    [InlineData("label", "")]
    [InlineData("description", null)]
    public void Language_RequiresAlphaTwoTags(string field, string? language)
        => Reject(doc => doc.Descendants(doc.Root!.Name.Namespace + field).First()
            .SetAttributeValue("lang", language), "lang");

    [Theory]
    [InlineData("123 456")]
    [InlineData("en de-1")]
    [InlineData("de")]
    [InlineData("en-US")]
    public void Language_InvalidOrIncompleteDeviceList(string list)
        => Reject(doc => doc.Descendants(doc.Root!.Name.Namespace + "ProfileBody").First()
            .SetAttributeValue("supportedLanguages", list), "supportedLanguages");

    [Theory]
    [InlineData(null, "en")]
    [InlineData("de", "de")]
    [InlineData(" \tde-AT\r\n fr en ", "de-AT")]
    public void Language_NewDocumentUsesFirstDeclaredLanguageForBothLabels(string? languages, string expected)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var info = model.DeviceInfo;
        info.Fd!.Source = null;
        info.Fd.SupportedLanguages = languages;
        info.VendorName = "Firma";
        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        var copy = CanOpenFile.Xdc.ReadString(xml, Strict).DeviceInfo;
        CanOpenFdMetadata.GetTexts(copy, CanOpenFdTextGroup.Vendor).Should().Equal(new CanOpenFdText(expected, "Firma"));
        CanOpenFdMetadata.GetTexts(copy, CanOpenFdTextGroup.Capabilities).Should().Equal(new CanOpenFdText(expected, info.ProductName));
    }

    [Theory]
    [InlineData("de", "de")]
    [InlineData("fr-CA de", "fr-CA")]
    public void Language_NewVendorLabelPreservesExistingCapabilityLanguage(string languages, string expected)
    {
        var input = Probe.Replace("lang=\"en\"", "lang=\"de\"")
            .Replace("ProfileBody_Device_CANopenFD\"", "ProfileBody_Device_CANopenFD\" supportedLanguages=\"" + languages + "\"");
        var model = CanOpenFile.Xdc.ReadString(input, Strict);
        model.DeviceInfo.VendorName = "Firma";
        var xml = CanOpenFile.Xdc.UpdateString(input, model, CanOpenWriteOptions.Validated);
        var copy = CanOpenFile.Xdc.ReadString(xml, Strict).DeviceInfo;
        CanOpenFdMetadata.GetTexts(copy, CanOpenFdTextGroup.Vendor).Should().Equal(new CanOpenFdText(expected, "Firma"));
        CanOpenFdMetadata.GetTexts(copy, CanOpenFdTextGroup.Capabilities).Should().OnlyContain(t => t.Language == "de");
    }

    [Fact]
    public void Language_ValidatesVendorLabelsDuringEditsAndKeepsForeignContent()
    {
        var input = Description.Replace("</DeviceIdentity>",
            "<v:label xmlns:v='urn:vendor' lang='legacy'/></DeviceIdentity>");
        var model = CanOpenFile.Xdd.ReadString(input);
        model.DeviceInfo.Fd!.SupportedLanguages = "EN  de-at";
        CanOpenFdMetadata.SetText(model.DeviceInfo, CanOpenFdTextGroup.Vendor, 0, new("de-AT", "Firma"));
        CanOpenFdMetadata.SetText(model.DeviceInfo, CanOpenFdTextGroup.Capabilities, 0, new("en-GB", "Name"));
        var xml = CanOpenFile.Xdd.UpdateCompatibleString(input, model);
        CanOpenFile.Xdd.ReadString(xml, Strict).DeviceInfo.VendorName.Should().Be("Firma");
        CanOpenFile.Xdd.ExportStrictString(xml, "1234ABCD_Probe.xdd").Blockers.Should().BeEmpty();
        model.DeviceInfo.Fd.SupportedLanguages = "en de-DE";
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model, CanOpenWriteOptions.Validated))
            .ToString().Should().Contain("de-AT");
    }
}
