namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using static CanOpenFdReaderTests;
using static CanOpenFdMetadata;
using static CanOpenFdProfileKind;

public class CanOpenFdHeaderTests
{
    [Theory]
    [InlineData("ProfileIdentification")]
    [InlineData("ProfileRevision")]
    [InlineData("ProfileName")]
    [InlineData("ProfileSource")]
    public void HeaderText_IndependentOfOrderAndBodyMetadata(string field)
    {
        var doc = XDocument.Parse(Description);
        var network = doc.Root!.Elements().Last();
        network.Remove();
        doc.Root.AddFirst(network);
        var input = doc.ToString();
        var model = CanOpenFile.Xdd.ReadString(input);
        var info = model.DeviceInfo;
        var original = GetHeaderText(info, CommunicationNetwork, field);
        SetHeaderText(info, CommunicationNetwork, field, original);
        CanOpenFile.Xdd.UpdateCompatibleString(input, model).Should().Be(input);
        SetHeaderText(info, Device, field, "A & B");
        GetHeaderText(info, CommunicationNetwork, field).Should().Be(original);
        SetHeaderText(info, CommunicationNetwork, field, "Network");
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(input, model);
        var canonical = CanOpenFile.Xdd.ExportCanonicalString(edited, "1234ABCD_Probe.xdd");
        canonical.Losses.Should().BeEmpty();
        foreach (var xml in new[] { edited, canonical.Xml, CanOpenFile.Xdd.WriteToString(model) })
        {
            var copy = CanOpenFile.Xdd.ReadString(xml, new() { StrictParsing = true });
            GetHeaderText(copy.DeviceInfo, Device, field).Should().Be("A & B");
            GetHeaderText(copy.DeviceInfo, CommunicationNetwork, field).Should().Be("Network");
            copy.DeviceInfo.ProductName.Should().Be("Counter");
            copy.FileInfo.CreatedBy.Should().Be("EdsDcfNet");
        }
    }

    [Fact]
    public void HeaderText_PreservesLocalBindingsAnnotationsAndExtensions()
    {
        var input = Probe.Replace("Probe network", "Probe<!--keep--><?v test?>network")
            .Replace("<ProfileIdentification>Probe<!--", "<ProfileIdentification xmlns:v='urn:local' v:key='v:id'>Probe<!--")
            .Replace("Probe device</ProfileIdentification>", "Probe device</ProfileIdentification><v:ProfileName xmlns:v='urn:other'>other</v:ProfileName>")
            .Replace("<deviceName>Counter", "<deviceName><label lang='en'>Counter</label><label lang='de'>Zähler</label>");
        var model = CanOpenFile.Xdc.ReadString(input);
        SetHeaderText(model.DeviceInfo, CommunicationNetwork, "ProfileIdentification", "N");
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        edit.Should().Be(input.Replace("Probe<!--keep--><?v test?>network", "N<!--keep--><?v test?>"));
        var result = CanOpenFile.Xdc.ExportCanonicalString(edit, "Probe.xdc");
        result.Losses.Should().ContainSingle().Which.Path.Should().Be("DeviceIdentity/deviceName");
        foreach (var xml in new[] { edit, CanOpenFile.Xdc.WriteToString(model), result.Xml })
        {
            var doc = XDocument.Parse(xml);
            var field = doc.Descendants().Single(e => e.Attribute(XName.Get("key", "urn:local")) != null);
            field.Value.Should().Be("N");
            field.GetNamespaceOfPrefix("v")!.NamespaceName.Should().Be("urn:local");
            doc.Descendants(XName.Get("ProfileName", "urn:other")).Single().Value.Should().Be("other");
            xml.Should().Contain("<!--keep-->").And.Contain("<?v test?>");
        }
    }

    [Fact]
    public void HeaderText_EmptyStringIsAValueAndInvalidEditsAreAtomic()
    {
        var input = Probe.Replace("<ProfileName>Counter</ProfileName>", "<ProfileName/>");
        var model = CanOpenFile.Xdc.ReadString(input);
        var info = model.DeviceInfo;
        Assert.Throws<ArgumentNullException>(() => SetHeaderText(info, Device, "ProfileName", null!));
        Assert.Throws<System.Xml.XmlException>(() => SetHeaderText(info, Device, "ProfileName", "\0"));
        Assert.Throws<ArgumentException>(() => SetHeaderText(info, Device, "ProfileClassID", "bad"));
        Assert.Throws<ArgumentOutOfRangeException>(() => GetHeaderText(info, (CanOpenFdProfileKind)99, "ProfileName"));
        CanOpenFile.Xdc.UpdateCompatibleString(input, model).Should().Be(input);
        SetHeaderText(info, Device, "ProfileName", "Name");
        SetHeaderText(info, CommunicationNetwork, "ProfileSource", "");
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        var result = CanOpenFile.Xdc.ExportStrictString(edited, "Probe.xdc");
        result.Blockers.Should().BeEmpty();
        var copy = CanOpenFile.Xdc.ReadString(result.Xml!).DeviceInfo;
        GetHeaderText(copy, Device, "ProfileName").Should().Be("Name");
        GetHeaderText(copy, CommunicationNetwork, "ProfileSource").Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("<ProfileName/><ProfileName/>")]
    [InlineData("<ProfileName><extension xmlns='urn:v'/></ProfileName>")]
    [InlineData("</ProfileHeader><ProfileHeader><ProfileName/>")]
    public void HeaderText_RefusesAmbiguousOrComplexFields(string replacement)
    {
        var input = Probe.Replace("<ProfileName>Counter</ProfileName>", replacement);
        var model = CanOpenFile.Xdc.ReadString(input);
        Assert.Throws<InvalidOperationException>(() => SetHeaderText(model.DeviceInfo, Device, "ProfileName", "Name"));
        CanOpenFile.Xdc.UpdateCompatibleString(input, model).Should().Be(input);
    }

    [Theory]
    [InlineData("<!--keep-->")]
    [InlineData("<?vendor keep?>old")]
    public void HeaderText_LeadingAnnotationDoesNotIntroduceWhitespace(string content)
    {
        var input = Probe.Replace("<ProfileName>Counter", $"<ProfileName>{content}");
        var model = CanOpenFile.Xdc.ReadString(input);
        SetHeaderText(model.DeviceInfo, CommunicationNetwork, "ProfileName", "Name");
        var full = CanOpenFile.Xdc.WriteToString(model);
        GetHeaderText(CanOpenFile.Xdc.ReadString(full).DeviceInfo, CommunicationNetwork, "ProfileName").Should().Be("Name");
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        var canonical = CanOpenFile.Xdc.ExportCanonicalString(edit, "Probe.xdc").Xml;
        foreach (var xml in new[] { full, edit, canonical })
        {
            xml.Should().Contain($"<ProfileName>{content}</ProfileName>");
            xml.Should().Contain($"<ProfileName>{content.Replace("old", "")}Name</ProfileName>");
        }
    }

    [Theory]
    [InlineData("New & <value>")]
    [InlineData("After ]]> end")]
    [InlineData("")]
    public void HeaderText_UpdatesCDataWithoutLosingAnnotations(string value)
    {
        var input = Probe.Replace("Probe device", "<![CDATA[Probe]]><!--keep--> device");
        var model = CanOpenFile.Xdc.ReadString(input);
        SetHeaderText(model.DeviceInfo, Device, "ProfileIdentification", value);
        var expected = input.Replace("<![CDATA[Probe]]><!--keep--> device",
            "<![CDATA[" + value.Replace("]]>", "]]]]><![CDATA[>") + "]]><!--keep-->");
        CanOpenFile.Xdc.UpdateCompatibleString(input, model).Should().Be(expected);
        CanOpenFile.Xdc.UpdateString(input, model).Should().Be(expected);
        var full = CanOpenFile.Xdc.WriteToString(model);
        GetHeaderText(CanOpenFile.Xdc.ReadString(full).DeviceInfo, Device, "ProfileIdentification").Should().Be(value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OptionalHeaderText_IndependentInsertEditAndRemove(bool configured)
    {
        var input = configured ? Probe : Description;
        var name = configured ? "Probe.xdc" : "1234ABCD_Probe.xdd";
        var xdc = configured ? CanOpenFile.Xdc.ReadString(input) : null;
        var xdd = configured ? null : CanOpenFile.Xdd.ReadString(input);
        var info = configured ? xdc!.DeviceInfo : xdd!.DeviceInfo;
        string Update() => configured ? CanOpenFile.Xdc.UpdateCompatibleString(input, xdc!)
            : CanOpenFile.Xdd.UpdateCompatibleString(input, xdd!);
        GetOptionalHeaderText(info, Device, "ProfileDate").Should().BeNull();
        SetOptionalHeaderText(info, CommunicationNetwork, "AdditionalInformation", null);
        Update().Should().Be(input);

        const string link = "manual.xml?x=1&y=2";
        SetOptionalHeaderText(info, Device, "AdditionalInformation", link);
        SetOptionalHeaderText(info, Device, "ProfileDate", "2024-02-29Z");
        SetOptionalHeaderText(info, CommunicationNetwork, "ProfileDate", "2024-01-02+01:00");
        SetOptionalHeaderText(info, CommunicationNetwork, "AdditionalInformation", "");
        var edit = Update();
        var full = configured ? CanOpenFile.Xdc.WriteToString(xdc!, CanOpenWriteOptions.Validated)
            : CanOpenFile.Xdd.WriteToString(xdd!, CanOpenWriteOptions.Validated);
        var schema = Environment.GetEnvironmentVariable("CIA1311_DIR") is { Length: > 0 } dir
            ? Validation.CanOpenFdSchema.Load(dir) : null;
        var strict = configured ? CanOpenFile.Xdc.ExportStrictString(edit, name, schema)
            : CanOpenFile.Xdd.ExportStrictString(edit, name, schema);
        strict.Blockers.Should().BeEmpty();
        strict.Losses.Should().BeEmpty();
        foreach (var xml in new[] { edit, full, strict.Xml! })
        {
            var copy = configured ? CanOpenFile.Xdc.ReadString(xml).DeviceInfo : CanOpenFile.Xdd.ReadString(xml).DeviceInfo;
            GetOptionalHeaderText(copy, Device, "ProfileDate").Should().Be("2024-02-29Z");
            GetOptionalHeaderText(copy, Device, "AdditionalInformation").Should().Be(link);
            GetOptionalHeaderText(copy, CommunicationNetwork, "ProfileDate").Should().Be("2024-01-02+01:00");
            GetOptionalHeaderText(copy, CommunicationNetwork, "AdditionalInformation").Should().BeEmpty();
        }

        input = edit;
        SetOptionalHeaderText(info, Device, "AdditionalInformation", null);
        SetOptionalHeaderText(info, CommunicationNetwork, "ProfileDate", null);
        SetOptionalHeaderText(info, Device, "ProfileDate", "2026-03-01");
        Update().Should().NotContain("manual.xml").And.NotContain("2024-01-02").And.Contain("2026-03-01");
    }

    [Fact]
    public void OptionalHeaderText_ProtectsAnnotationsAndValidatesBeforeChangingEitherHeader()
    {
        var xml = Probe.Replace("<ISO15745Reference>", """
            <AdditionalInformation xmlns:v="urn:vendor" v:hint="v:item"><!--keep--><![CDATA[old]]></AdditionalInformation>
            <ISO15745Reference>
            """);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        Assert.Throws<ArgumentException>(() => SetOptionalHeaderText(info, Device, "ProfileDate", "2025-02-29"));
        Assert.Throws<ArgumentException>(() => SetOptionalHeaderText(info, Device, "ProfileClassID", null));
        Assert.Throws<InvalidOperationException>(() => SetOptionalHeaderText(info, Device, "AdditionalInformation", null));
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
        SetOptionalHeaderText(info, Device, "AdditionalInformation", "old");
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
        SetOptionalHeaderText(info, Device, "AdditionalInformation", "info.html");
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        edit.Should().Contain("<!--keep--><![CDATA[info.html]]>").And.Contain("v:hint=\"v:item\"");
        var canonical = CanOpenFile.Xdc.ExportCanonicalString(edit, "Probe.xdc");
        canonical.Losses.Should().BeEmpty();
        GetOptionalHeaderText(CanOpenFile.Xdc.ReadString(canonical.Xml).DeviceInfo, Device, "AdditionalInformation")
            .Should().Be("info.html");
    }

    [Theory]
    [InlineData("<AdditionalInformation>old<!--keep--></AdditionalInformation>")]
    [InlineData("<AdditionalInformation><ext/></AdditionalInformation>")]
    [InlineData("<AdditionalInformation/><AdditionalInformation/>")]
    public void OptionalHeaderText_RefusesLossyRemoval(string fields)
    {
        var input = Probe.Replace("<ISO15745Reference>", fields + "<ISO15745Reference>");
        var model = CanOpenFile.Xdc.ReadString(input);
        Assert.Throws<InvalidOperationException>(() =>
            SetOptionalHeaderText(model.DeviceInfo, Device, "AdditionalInformation", null));
        CanOpenFile.Xdc.UpdateCompatibleString(input, model).Should().Be(input);
    }

    [Theory]
    [InlineData("<ProfileDate xmlns='http://www.canopenfd.org/xml/1.0'>2024-01-02</ProfileDate>", "ProfileDate")]
    [InlineData("<fd:AdditionalInformation xmlns:fd='http://www.canopenfd.org/xml/1.0'>manual.xml</fd:AdditionalInformation>", "AdditionalInformation")]
    public void OptionalHeaderText_LocalNamespaceDeclarationsDoNotBlockRemoval(string content, string field)
    {
        var input = Probe.Replace("<ISO15745Reference>", content + "<ISO15745Reference>");
        var model = CanOpenFile.Xdc.ReadString(input);
        SetOptionalHeaderText(model.DeviceInfo, Device, field, null);
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        var copy = CanOpenFile.Xdc.ReadString(edit, new() { StrictParsing = true });
        GetOptionalHeaderText(copy.DeviceInfo, Device, field).Should().BeNull();
        GetOptionalHeaderText(copy.DeviceInfo, CommunicationNetwork, field).Should().NotBeNull();
        edit.Should().Contain(content);
    }

    [Theory]
    [InlineData("<AdditionalInformation>manual.xml</AdditionalInformation>")]
    [InlineData("<AdditionalInformation>manual.xml</AdditionalInformation><ISO15745Reference xmlns=''/>")]
    [InlineData("<AdditionalInformation>manual.xml</AdditionalInformation><ISO15745Reference/><ISO15745Reference/>")]
    [InlineData("<IASInterfaceType>CANopen</IASInterfaceType>")]
    [InlineData("")]
    public void OptionalHeaderText_LegacyDateInsertionDoesNotRequireUniqueReference(string suffix)
    {
        const string end = "</ISO15745Reference>";
        var start = Probe.IndexOf("<ISO15745Reference>", StringComparison.Ordinal);
        var after = Probe.IndexOf(end, StringComparison.Ordinal) + end.Length;
        var input = Probe[..start] + suffix + Probe[after..];
        var model = CanOpenFile.Xdc.ReadString(input);
        SetOptionalHeaderText(model.DeviceInfo, Device, "ProfileDate", "2024-01-02");
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        var doc = XDocument.Parse(edit);
        var ns = doc.Root!.Name.Namespace;
        var date = doc.Descendants(ns + "ProfileClassID").First().ElementsAfterSelf().First();
        date.Name.Should().Be(ns + "ProfileDate");
        date.Value.Should().Be("2024-01-02");
        if (suffix.Length != 0)
            edit.Should().Contain(suffix);
    }

    [Fact]
    public void OptionalHeaderText_InsertBeforeReferenceEvenWhenLegacyLinkFollowsIt()
    {
        const string reference = "</ISO15745Reference>";
        const string legacy = reference + "<AdditionalInformation>manual.xml</AdditionalInformation>";
        var input = Description.Replace(reference, legacy);
        var model = CanOpenFile.Xdd.ReadString(input);
        SetOptionalHeaderText(model.DeviceInfo, Device, "ProfileDate", "2024-01-02");
        var edit = CanOpenFile.Xdd.UpdateCompatibleString(input, model);
        edit.Should().Contain(legacy);
        var doc = XDocument.Parse(edit);
        var ns = doc.Root!.Name.Namespace;
        var header = doc.Descendants(ns + "ProfileHeader").First();
        header.Element(ns + "ProfileDate")!.IsBefore(header.Element(ns + "ISO15745Reference")!).Should().BeTrue();
    }
}
