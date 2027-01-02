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

    [Theory]
    [InlineData("vendorID", "readOnly", "maybe")]
    [InlineData("ProfileBody", "fileModificationDate", "2025-02-29")]
    [InlineData("ProfileBody", "fileModificationTime", "25:00:00")]
    [InlineData("ProfileName", "lang", "de")]
    [InlineData("label", "URI", "urn:link")]
    [InlineData("ProfileHeader", "extra", "true")]
    public void Layout_InvalidAttributesInTheTemplate(string element, string field, string text)
        => Reject(doc => doc.Descendants(doc.Root!.Name.Namespace + element).Last()
            .SetAttributeValue(field, text), field);

    [Fact]
    public void Layout_RejectsStrayElementsOrderAndDuplicates()
    {
        Reject(doc => Header(doc).Add(new XElement(doc.Root!.Name.Namespace + "Typo")), "Typo");
        Reject(doc => Header(doc).Add(new XElement("ProfileName")), "ProfileName");
        Reject(doc => Header(doc).Add("unexpected"), "text");
        Reject(doc => Header(doc).SetAttributeValue(doc.Root!.Name.Namespace + "unexpected", "1"), "unexpected");
        Reject(doc => Header(doc).AddFirst(new XElement(doc.Root!.Name.Namespace + "AdditionalInformation")), "order");
        Reject(doc => Header(doc).Element(doc.Root!.Name.Namespace + "ProfileClassID")!
            .AddAfterSelf(new XElement(doc.Root.Name.Namespace + "ProfileDate", "2025-02-29")), "ProfileDate");
        Reject(doc => Header(doc).Element(doc.Root!.Name.Namespace + "ProfileClassID")!.AddAfterSelf(
            new XElement(doc.Root.Name.Namespace + "ProfileDate", "2024-02-29"),
            new XElement(doc.Root.Name.Namespace + "ProfileDate", "2024-02-29")), "duplicate");

        static XElement Header(XDocument doc) => doc.Descendants(doc.Root!.Name.Namespace + "ProfileHeader").Last();
    }

    [Theory]
    [InlineData("DeviceIdentity", "vendorInfo", "vendorID")]
    [InlineData("ApplicationLayers", "dummyUsage", "CANopenFDObjectList")]
    [InlineData("ApplicationLayers", "networkVariableChannels", "CANopenFDObjectList")]
    public void Layout_RejectsEmptyOptionalContainers(string parent, string container, string preceding)
    {
        var doc = XDocument.Parse(Description);
        var ns = doc.Root!.Name.Namespace;
        doc.Descendants(ns + parent).Single().Element(ns + preceding)!.AddAfterSelf(new XElement(ns + container));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString(), Strict)).Message.Should().Contain(container);
    }

    [Fact]
    public void Layout_RejectsUnknownBodyAndMisorderedNetwork()
    {
        var doc = XDocument.Parse(Probe);
        var ns = doc.Root!.Name.Namespace;
        var extra = new XElement(doc.Root.Elements().First());
        extra.Element(ns + "ProfileBody")!.SetAttributeValue(XNamespace.Get("http://www.w3.org/2001/XMLSchema-instance") + "type", "Other");
        doc.Root.Add(extra);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(doc.ToString(), Strict))
            .Message.Should().Contain("body type");
        extra.Remove();
        var body = doc.Descendants(ns + "ProfileBody").Last();
        var transport = body.Element(ns + "TransportLayers")!;
        transport.Remove();
        body.AddFirst(transport);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(doc.ToString(), Strict))
            .Message.Should().Contain("ApplicationLayers");
    }

    [Fact]
    public void Layout_EnforcesAnnexACountOnlyForStrictInput()
    {
        var doc = XDocument.Parse(Description);
        var ns = doc.Root!.Name.Namespace;
        var obj = doc.Descendants(ns + "CANopenFDDataObject").First();
        var member = obj.Elements().Last();
        for (var i = 2; i <= 254; i++)
        {
            var next = new XElement(member);
            next.SetAttributeValue("subIndex", $"{i:X2}");
            obj.Add(next);
        }
        CanOpenFile.Xdd.ReadString(doc.ToString(), Strict).ObjectDictionary.Objects[0x1000].SubObjects.Should().HaveCount(255);
        var last = new XElement(member);
        last.SetAttributeValue("subIndex", "FF");
        obj.Add(last);
        var input = doc.ToString();
        CanOpenFile.Xdd.ReadString(input).ObjectDictionary.Objects[0x1000].SubObjects.Should().HaveCount(256);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(input, Strict)).Message.Should().Contain("255");
    }

    [Fact]
    public void Layout_PreservesOpaqueExtensionsAndRepeatedOptionalInterfaceTypes()
    {
        var xml = Probe.Replace("</ProfileHeader>", """
            <IASInterfaceType>API</IASInterfaceType><IASInterfaceType>CSI</IASInterfaceType>
            <v:extra xmlns:v="urn:vendor"><Unknown/></v:extra></ProfileHeader>
            """);
        var model = CanOpenFile.Xdc.ReadString(xml, Strict);
        CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated).Should().Contain("Unknown");
    }

    [Fact]
    public void Layout_AnnexAAlsoRejectsMisorderedHeadersAndStrayAttributes()
    {
        var dir = Environment.GetEnvironmentVariable("CIA1311_DIR");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(dir), "Provide local Annex A for an independent grammar check.");
        var schema = Validation.CanOpenFdSchema.Load(dir!);
        foreach (var original in new[] { Probe, Description })
        {
            schema.Validate(original);
            foreach (var xml in new[]
            {
                original.Replace("<ProfileHeader>", "<ProfileHeader typo='1'>"),
                original.Replace("<ProfileHeader>", "<ProfileHeader><ProfileDate>2024-02-29</ProfileDate>"),
                original.Replace("<vendorID>", "<vendorID readOnly='maybe'>")
            })
                Assert.Throws<EdsParseException>(() => schema.Validate(xml));
        }
    }
}
