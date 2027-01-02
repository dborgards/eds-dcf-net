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
}
