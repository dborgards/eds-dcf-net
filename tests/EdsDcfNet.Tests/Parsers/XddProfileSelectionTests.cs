namespace EdsDcfNet.Tests.Parsers;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

public class XddProfileSelectionTests
{
    private const string FdDocument = """
        <ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                                  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
          <ISO15745Profile>
            <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD">
              <ApplicationLayers>
                <CANopenFDObjectList>
                  <CANopenFDDataObject index="1017" name="Heartbeat" objectType="7" dataType="06"/>
                </CANopenFDObjectList>
              </ApplicationLayers>
            </ProfileBody>
          </ISO15745Profile>
        </ISO15745ProfileContainer>
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_CanOpenFd_RejectsBothFormatsBeforeReturningAnEmptyDictionary(bool strict)
    {
        var options = new CanOpenFileOptions { StrictParsing = strict };
        var readXdd = () => CanOpenFile.Xdd.ReadStringWithDiagnostics(FdDocument, options);
        var readXdc = () => CanOpenFile.Xdc.ReadStringWithDiagnostics(FdDocument, options);

        readXdd.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*not supported*");
        readXdc.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*not supported*");
    }

    [Fact]
    public void UpdateString_CanOpenFd_RejectsBothFormatsBeforeEditing()
    {
        var updateXdd = () => CanOpenFile.Xdd.UpdateString(FdDocument, new ElectronicDataSheet());
        var updateXdc = () => CanOpenFile.Xdc.UpdateString(FdDocument, new DeviceConfigurationFile());

        updateXdd.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
        updateXdc.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
    }

    [Theory]
    [InlineData("ProfileBody_CommunicationNetwork_CANopenFD")]
    [InlineData("ProfileBody_Device_CANopenFD")]
    [InlineData("fd:ProfileBody_CommunicationNetwork_CANopenFD")]
    [InlineData("fd:ProfileBody_CommunicationNetwork_CANopen")]
    public void Read_ConflictingFdAndClassicProfiles_RejectsMixedInput(string type)
    {
        var xml = WithExtraProfile(type, "http://www.canopenfd.org/xml/1.0");
        var read = () => CanOpenFile.Xdc.ReadString(xml);

        read.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
    }

    [Theory]
    [InlineData("f:ISO15745Profile", "ProfileBody")]
    [InlineData("ISO15745Profile", "f:ProfileBody")]
    public void Read_PrefixedFdProfileOrBodyWithClassicType_RejectsMixedInput(string profile, string body)
    {
        var xml = $"""
            <ISO15745ProfileContainer xmlns:f="http://www.canopenfd.org/xml/1.0"
                                      xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
              <{profile}>
                <{body} xsi:type="ProfileBody_CommunicationNetwork_CANopen"/>
              </{profile}>
            </ISO15745ProfileContainer>
            """;

        var read = () => CanOpenFile.Xdd.ReadString(xml);

        read.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
    }

    [Fact]
    public void ProfileBodyType_StandaloneBody_ResolvesLocallyDeclaredFdPrefix()
    {
        var body = XElement.Parse("""
            <ProfileBody xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                         xmlns:q="http://www.canopenfd.org/xml/1.0"
                         xsi:type="q:ProfileBody_CommunicationNetwork_CANopen"/>
            """);

        var resolve = () => XddParsingPrimitives.ProfileBodyType(body);

        resolve.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
    }

    [Fact]
    public void Read_LegacyUnqualifiedType_KeepsCaseInsensitiveMatching()
    {
        var xml = File.ReadAllText("Fixtures/minimal.xdc").Replace(
            "xsi:type=\"ProfileBody_CommunicationNetwork_CANopen\"",
            "type=\"profilebody_communicationnetwork_canopen\"");

        CanOpenFile.Xdc.ReadString(xml).DeviceCommissioning.NodeId.Should().Be(5);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://www.canopenfd.org/xml/1.0")]
    [InlineData("http://www.canopen.org/xml/1.1")]
    public void Read_ClassicBodyWithFdObjectList_RejectsMixedInput(string listNamespace)
    {
        var xml = FdDocument.Replace("xmlns=\"http://www.canopenfd.org/xml/1.0\"", "")
            .Replace("ProfileBody_CommunicationNetwork_CANopenFD", "ProfileBody_CommunicationNetwork_CANopen")
            .Replace("<CANopenFDObjectList>", $"<CANopenFDObjectList xmlns=\"{listNamespace}\">");

        var read = () => CanOpenFile.Xdd.ReadString(xml);

        read.Should().Throw<EdsParseException>().WithMessage("*CANopen FD*");
    }

    [Fact]
    public void Read_VendorElementNamedLikeFdList_PreservesExtensionAndClassicDictionary()
    {
        var xml = File.ReadAllText("Fixtures/minimal.xdc").Replace("</ApplicationLayers>",
            "<v:CANopenFDObjectList xmlns:v=\"urn:vendor\"/></ApplicationLayers>");

        var model = CanOpenFile.Xdc.ReadString(xml);

        model.ObjectDictionary.Objects.Should().HaveCount(2);
        var written = XDocument.Parse(CanOpenFile.Xdc.WriteToString(model));
        written.Descendants(XName.Get("CANopenFDObjectList", "urn:vendor")).Should().ContainSingle();
    }

    [Fact]
    public void Read_ClassicProfileWithAlternatePrefix_UsesXsiTypeEvenAfterVendorTypeAttribute()
    {
        var xml = File.ReadAllText("Fixtures/minimal.xdc").Replace(
            "xsi:type=\"ProfileBody_CommunicationNetwork_CANopen\"", """
            xmlns:v="urn:vendor" v:type="ProfileBody_Device_CANopenFD"
            xmlns:c="http://www.canopen.org/xml/1.1" xsi:type=" c:ProfileBody_CommunicationNetwork_CANopen "
            """);

        var model = CanOpenFile.Xdc.ReadString(xml);

        model.DeviceCommissioning.NodeId.Should().Be(5);
        model.ObjectDictionary.Objects.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("CustomProfileBody_CommunicationNetwork_CANopen")]
    [InlineData("ProfileBody_CommunicationNetwork_CANopenExtension")]
    [InlineData("unbound:ProfileBody_CommunicationNetwork_CANopen")]
    [InlineData("fd:ProfileBody_CommunicationNetwork_CANopen")]
    [InlineData("fd:ProfileBody_CommunicationNetwork_CANopenFD")]
    public void Read_AdditionalVendorProfile_PreservesItWithoutSelectingItsNetwork(string type)
    {
        var xml = WithExtraProfile(type, "urn:vendor");
        var options = new CanOpenFileOptions { StrictParsing = true };
        var xdc = CanOpenFile.Xdc.ReadString(xml, options);

        xdc.ObjectDictionary.Objects.Should().HaveCount(2);
        xdc.DeviceCommissioning.NodeId.Should().Be(5);
        var written = CanOpenFile.Xdc.WriteToString(xdc);
        written.Should().Contain(type);
        CanOpenFile.Xdc.ReadString(written, options).DeviceCommissioning.NodeId.Should().Be(5);

        xdc.DeviceCommissioning.NodeId = 12;
        var updated = CanOpenFile.Xdc.UpdateString(xml, xdc);
        updated.Should().Contain("nodeID=\"99\"");
        CanOpenFile.Xdc.ReadString(updated).DeviceCommissioning.NodeId.Should().Be(12);
    }

    private static string WithExtraProfile(string type, string ns)
        => File.ReadAllText("Fixtures/minimal.xdc").Replace("</ISO15745ProfileContainer>", $"""
              <ISO15745Profile>
                <ProfileBody xmlns:fd="{ns}" xsi:type="{type}">
                  <NetworkManagement><deviceCommissioning nodeID="99"/></NetworkManagement>
                </ProfileBody>
              </ISO15745Profile>
            </ISO15745ProfileContainer>
            """);
}
