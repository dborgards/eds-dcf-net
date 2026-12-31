namespace EdsDcfNet.Tests.Integration;

using System.Text;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;

public class XmlUpdateStringTests
{
    private static string Load(string name = "lf.xdd")
        => File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", name),
            name == "latin1.xdd" ? Encoding.GetEncoding(28591) : Encoding.UTF8);

    [Theory]
    [InlineData("lf.xdd")]
    [InlineData("crlf.xdd")]
    [InlineData("utf8-bom.xdd")]
    [InlineData("latin1.xdd")]
    [InlineData("comments.xdd")]
    public void UpdateString_StudioCorpus_PreservesEverythingExceptChangedAttribute(string name)
    {
        var text = Load(name);
        var model = CanOpenFile.Xdd.ReadString(text);
        var options = new CanOpenWriteOptions { NewLine = "\r\n" };

        CanOpenFile.Xdd.UpdateString(text, model, options).Should().BeSameAs(text);
        model.ObjectDictionary.Objects[0x2000].LowLimit = "-500";

        CanOpenFile.Xdd.UpdateString(text, model).Should().Be(text.Replace("lowLimit=\"-1000\"", "lowLimit=\"-500\""));
    }

    [Fact]
    public void UpdateString_XdcCommissioningAndActualValue_ValidatedRoundTrip()
    {
        var text = Load("crlf.xdc");
        var model = CanOpenFile.Xdc.ReadString(text);
        CanOpenFile.Xdc.UpdateString(text, model).Should().BeSameAs(text);
        model.DeviceCommissioning.NodeId = 127;
        model.ObjectDictionary.Objects[0x2000].ParameterValue = "453";

        var result = CanOpenFile.Xdc.UpdateString(text, model, CanOpenWriteOptions.Validated);

        result.Should().Contain("nodeID=\"127\"").And.Contain("actualValue=\"453\"");
        CanOpenFile.Xdc.WriteToString(CanOpenFile.Xdc.ReadString(result)).Should().Be(CanOpenFile.Xdc.WriteToString(model));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_ReorderedParameters_MoveSourceWithItsEdits(bool edit)
    {
        const string first = "<parameter uniqueID = 'A' offset='1' />";
        const string second = "<parameter uniqueID='B'/>";
        const string gap = "\n        ";
        var text = Load().Replace("</co:DeviceFunction>", "</co:DeviceFunction>" +
            "<co:ApplicationProcess><parameterList>" + first + gap + second +
            "</parameterList></co:ApplicationProcess>");
        var model = CanOpenFile.Xdd.ReadString(text);
        var parameters = model.ApplicationProcess!.ParameterList;
        parameters.Reverse();
        if (edit)
            parameters[1].Offset = "2";

        var updated = CanOpenFile.Xdd.UpdateString(text, model);

        var moved = edit ? first.Replace("'1'", "'2'") : first;
        updated.Should().Be(text.Replace(first + gap + second, second + gap + moved));
    }

    [Fact]
    public void UpdateString_QuotedAttribute_PreservesQuoteSpacesAndInlineMarkup()
    {
        var text = Load("comments.xdd").Replace("name=\"Valve Setpoint\"", "name \r\n = 'X &amp; > Y'")
            .Replace("<!-- header of the profile -->", "<?editor a='>'?><!-- 🛠 <x/> -->").TrimEnd();
        var model = CanOpenFile.Xdd.ReadString(text);
        model.ObjectDictionary.Objects[0x2000].ParameterName = "A's \"<B>\" & C\tD";

        var result = CanOpenFile.Xdd.UpdateString(text, model);

        result.Should().Be(text.Replace("X &amp; > Y", "A&apos;s &quot;&lt;B&gt;&quot; &amp; C&#x9;D"));
    }

    [Fact]
    public void UpdateString_AddAndRemoveAttributes_LeavesOtherTokensUntouched()
    {
        var text = Load().Replace(" highLimit=\"1000\"", "");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.ObjectDictionary.Objects[0x2000].LowLimit = null;
        model.ObjectDictionary.Objects[0x2000].HighLimit = "25";

        var result = CanOpenFile.Xdd.UpdateString(text, model);

        result.Should().Be(text.Replace(" lowLimit=\"-1000\" PDOmapping=\"optional\"", " PDOmapping=\"optional\" highLimit=\"25\""));
    }

    [Theory]
    [InlineData("Example Vendor", "New &amp; Co")]
    [InlineData("<![CDATA[Example Vendor]]>", "<![CDATA[New & Co]]>")]
    [InlineData("Example<!-- > --> Vendor", "New &amp; Co<!-- > -->")]
    public void UpdateString_Text_LeavesSurroundingMarkup(string old, string expected)
    {
        var text = Load().Replace(">Example Vendor<", ">" + old + "<");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.VendorName = "New & Co";

        var result = CanOpenFile.Xdd.UpdateString(text, model);

        result.Should().Be(text.Replace(old, expected));
    }

    [Theory]
    [InlineData("<co:vendorName/>")]
    [InlineData("<co:vendorName></co:vendorName>")]
    public void UpdateString_EmptyElement_UsesOriginalPrefix(string empty)
    {
        var text = Load().Replace("<co:vendorName>Example Vendor</co:vendorName>", empty);
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.VendorName = "New";

        CanOpenFile.Xdd.UpdateString(text, model).Should().Be(text.Replace(empty, "<co:vendorName>New</co:vendorName>"));
    }

    [Theory]
    [InlineData("lf.xdd", "2001")]
    [InlineData("crlf.xdd", "7000")]
    public void UpdateString_AddAndRemoveObject_UsesWriterOrder(string file, string hex)
    {
        var text = Load(file).Replace("index=\"2000\"", "index='0x2000'");
        var model = CanOpenFile.Xdd.ReadString(text);
        var index = Convert.ToUInt16(hex, 16);
        model.ObjectDictionary.Objects.Remove(0x2000);
        model.ObjectDictionary.ManufacturerObjects.Remove(0x2000);
        model.ObjectDictionary.Objects[index] = new CanOpenObject
        {
            Index = index, ParameterName = "Added", ObjectType = 7, DataType = 5, AccessType = AccessType.ReadWrite,
        };
        (index < 0x6000 ? model.ObjectDictionary.ManufacturerObjects : model.ObjectDictionary.OptionalObjects).Add(index);

        var result = CanOpenFile.Xdd.UpdateString(text, model);

        result.Should().NotContain("Valve Setpoint").And.Contain("index=\"" + hex + "\"");
        CanOpenFile.Xdd.WriteToString(CanOpenFile.Xdd.ReadString(result)).Should().Be(CanOpenFile.Xdd.WriteToString(model));
    }

    [Fact]
    public void UpdateString_RootComments_KeepOtherCommentsAndDeclaration()
    {
        var text = Load("comments.xdd").Replace("\n", "\r");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.Comments = new Comments { Lines = 1 };
        model.Comments.CommentLines[1] = "one";
        var first = CanOpenFile.Xdd.UpdateString(text, model);
        first.Should().Be(text.Replace("<co:ISO15745ProfileContainer", "<!--EdsDcfNet.Comment 1: one-->\r<co:ISO15745ProfileContainer"));
        model.Comments.CommentLines[1] = "two";

        CanOpenFile.Xdd.UpdateString(first, model).Should().Be(first.Replace("1: one", "1: two"));
    }

    [Theory]
    [InlineData("125 kbps")]
    [InlineData(" 125 KbPs ")]
    public void UpdateString_DisabledBaudRate_RemovesAcceptedSpelling(string spelling)
    {
        var text = Load().Replace("125 Kbps", spelling);
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.SupportedBaudRates.BaudRate125.Should().BeTrue();
        model.DeviceInfo.SupportedBaudRates.BaudRate125 = false;

        var updated = CanOpenFile.Xdd.UpdateString(text, model);

        updated.Should().NotContain("<supportedBaudRate value=\"" + spelling + "\"");
        CanOpenFile.Xdd.ReadString(updated).DeviceInfo.SupportedBaudRates.BaudRate125.Should().BeFalse();
    }

    [Fact]
    public void UpdateString_DuplicateObject_EditsTheLastOccurrence()
    {
        const string first = "<CANopenObject index='0x2000' name='First' objectType='7'/>";
        var text = Load().Replace("<CANopenObject index=\"2000\"", first + "<CANopenObject index=\"2000\"");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.ObjectDictionary.Objects[0x2000].ParameterName = "Last";

        CanOpenFile.Xdd.UpdateString(text, model).Should().Be(text.Replace("Valve Setpoint", "Last"));
    }

    [Fact]
    public void UpdateString_PreservedFragmentsAndNamespaces_EditOnlyTheSubObject()
    {
        var text = File.ReadAllText(Path.Combine("Fixtures", "preserved_content.xdd"));
        var model = CanOpenFile.Xdd.ReadString(text);
        var member = model.ObjectDictionary.Objects[0x1018].SubObjects[1];
        var old = member.ParameterName;
        member.ParameterName = "Renamed";

        CanOpenFile.Xdd.UpdateString(text, model).Should().Be(text.Replace("name=\"" + old + "\"", "name=\"Renamed\""));
    }

    [Fact]
    public void UpdateString_UnqualifiedLegacyDocument_KeepsVendorProcessingInstruction()
    {
        var text = File.ReadAllText(Path.Combine("Fixtures", "minimal.xdc"))
            .Replace("<TransportLayers>", "<?vendor config?>\n<TransportLayers>");
        var model = CanOpenFile.Xdc.ReadString(text);
        model.DeviceInfo.SupportedBaudRates.BaudRate125 = true;
        model.DeviceCommissioning.NodeName = "Edited";

        var updated = CanOpenFile.Xdc.UpdateString(text, model);

        updated.Should().Contain("<?vendor config?>").And.Contain("125 Kbps").And.Contain("nodeName=\"Edited\"");
    }

    [Theory]
    [InlineData("<root/>", "<root><child /></root>")]
    [InlineData("<root><a></a><b/></root>", "<root><a>new</a><b id='2'/></root>")]
    [InlineData("<root><a></a><b/></root>", "<root><b id='2'/></root>")]
    [InlineData("<root><a> </a></root>", "<root><a>new</a></root>")]
    [InlineData("<root/>", "<root /><?after ok?>")]
    [InlineData("<root><?vendor old?></root>", "<root><?vendor new?></root>")]
    [InlineData("<root>\n\t<a />\n</root>", "<root>\n\t<b />\n\t<a />\n</root>")]
    [InlineData("<root><a /></root>", "<root><b /><a /></root>")]
    [InlineData("<root><ISO15745Profile /></root>", "<root><ISO15745Profile v=\"1\" /></root>")]
    [InlineData("<root><CANopenObject /></root>", "<root><CANopenObject name=\"n\" /></root>")]
    [InlineData("<root><CANopenSubObject /></root>", "<root><CANopenSubObject name=\"n\" /></root>")]
    [InlineData("<root><supportedBaudRate /></root>", "<root><supportedBaudRate value=\"125 Kbps\" /></root>")]
    [InlineData("<root><label lang='en'>one</label></root>", "<root><label lang='en'>two</label></root>")]
    [InlineData("<root><a uniqueID=\"X\" /></root>", "<root><a uniqueID=\"X\" v=\"1\" /></root>")]
    [InlineData("<root/>\r", "<root a=\"1\" />")]
    [InlineData("<root/>", "<!--new--><root />")]
    public void UpdateAndVerify_SpellingVariants_PreserveXmlMeaning(string before, string after)
    {
        var updated = XmlTextUpdater.UpdateAndVerify(before, before, XDocument.Parse(after).ToString(), "\n",
            text => XDocument.Parse(text).ToString(),
            (message, inner) => new XddWriteException(message, inner!));
        XDocument.Parse(updated).ToString().Should().Be(XDocument.Parse(after).ToString());
    }

    [Fact]
    public void UpdateAndVerify_MixedTextAndChildrenInEmptyElement_FailsClosed()
    {
        Action update = () => XmlTextUpdater.UpdateAndVerify("<root/>", "<root/>", "<root>text<b/></root>", "\n",
            text => text, (message, inner) => new XddWriteException(message, inner!));

        update.Should().Throw<XddWriteException>().WithInnerException<EdsParseException>();
    }

    [Fact]
    public void UpdateString_NullArgumentsAndInvalidInput_KeepExceptionContracts()
    {
        var text = Load();
        var model = CanOpenFile.Xdd.ReadString(text);
        Action nullText = () => CanOpenFile.Xdd.UpdateString(null!, model);
        Action nullModel = () => CanOpenFile.Xdc.UpdateString(text, null!);
        Action invalid = () => CanOpenFile.Xdd.UpdateString("<!DOCTYPE x><x/>", model);
        model.FileInfo.CreationDate = string.Empty;
        Action validate = () => CanOpenFile.Xdd.UpdateString(text, model, CanOpenWriteOptions.Validated);

        nullText.Should().Throw<ArgumentNullException>().WithParameterName("originalText");
        nullModel.Should().Throw<ArgumentNullException>().WithParameterName("xdc");
        invalid.Should().Throw<EdsParseException>();
        validate.Should().Throw<ModelValidationException>();
    }

    [Fact]
    public void UpdateAndVerify_MismatchOrReadFailure_ThrowsFormatException()
    {
        const string before = "<root><a/></root>";
        const string after = "<root><b/></root>";
        Action mismatch = () => XmlTextUpdater.UpdateAndVerify(before, before, after, "\n",
            _ => before, (message, inner) => new XddWriteException(message, inner!));
        Action unreadable = () => XmlTextUpdater.UpdateAndVerify(before, before, after, "\n",
            _ => throw new EdsParseException(), (message, inner) => new XdcWriteException(message, inner!));

        Action compatible = () => XmlTextUpdater.UpdateAndVerify(before, before, after, "\n",
            _ => before, (message, inner) => new XddWriteException(message, inner!), compatibleFd: true);
        compatible.Should().Throw<XddWriteException>().Which.Message.Should().Contain("compatible").And.NotContain("WriteToString");
        mismatch.Should().Throw<XddWriteException>().Which.Message.Should().Contain("WriteToString");
        unreadable.Should().Throw<XdcWriteException>().WithInnerException<EdsParseException>();
    }
}
