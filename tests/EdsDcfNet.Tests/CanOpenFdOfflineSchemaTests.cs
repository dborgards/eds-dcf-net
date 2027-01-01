namespace EdsDcfNet.Tests;

using System.Xml.Schema;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

/// <summary>Exercise schema plumbing in CI without distributing the licensed schemas.</summary>
public sealed class CanOpenFdOfflineSchemaTests : IDisposable
{
    private readonly string _directory = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

    private const string Root = """
        <xs:element name="ISO15745ProfileContainer">
          <xs:complexType>
            <xs:sequence>
              <xs:any minOccurs="2" maxOccurs="2" processContents="skip"/>
            </xs:sequence>
          </xs:complexType>
        </xs:element>
        """;

    public CanOpenFdOfflineSchemaTests()
    {
        foreach (var name in new[] { "CommonElements", "ISO15745ProfileContainer",
            "ProfileBody_Device_CANopenFD", "ProfileBody_Network_CANopenFD" })
            Schema(name, "");
        Schema("CANopenFD_Base", """<xs:include schemaLocation="ISO15745ProfileContainer.xsd"/>""");
        Schema("ISO15745ProfileContainer", Root);
    }

    private void Schema(string name, string content, string ns = "http://www.canopenfd.org/xml/1.0")
        => File.WriteAllText(Path.Combine(_directory, name + ".xsd"), $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="{ns}">
              {content}
            </xs:schema>
            """);

    [Fact]
    public void RootlessDocument_DoesNotEnterClassicParsing()
    {
        var document = new System.Xml.Linq.XDocument();
        using var options = FileEncodingScope.EnterReadSchema(new CanOpenFdReadOptions { ApplyToFdOnly = true });
        using var strict = StrictParsingScope.Enter(true);
        using var classic = XddReader.ClassicParsingScope(document);
        StrictParsingScope.IsEnabled.Should().BeTrue();
        Assert.Throws<EdsParseException>(() => XddReader.ParseDocument(document, false));
    }

    [Fact]
    public void DeferredSchema_OnlyLoadsForApplicableInput()
    {
        var schema = new Lazy<CanOpenFdSchema>(() => CanOpenFdSchema.Load(_directory));
        var options = new CanOpenFdReadOptions { ApplyToFdOnly = true, DeferredSchema = schema };
        CanOpenFile.Xdd.ReadString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd")), options);
        schema.IsValueCreated.Should().BeFalse();
        CanOpenFile.Xdc.ReadString(Probe, options);
        schema.IsValueCreated.Should().BeTrue();
        var invalid = new CanOpenFdReadOptions { DeferredSchema = new Lazy<CanOpenFdSchema>(() => null!) };
        Assert.Throws<InvalidOperationException>(() => CanOpenFile.Xdc.ReadString(Probe, invalid));
    }

    [Fact]
    public void MixedBatch_StrictFdOptionsLeaveClassicInputAlone()
    {
        var classic = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd"));
        var options = new CanOpenFdReadOptions
        {
            ApplyToFdOnly = true, StrictParsing = true, Schema = CanOpenFdSchema.Load(_directory)
        };
        CanOpenFile.Xdd.ReadString(classic, options).DeviceInfo.Fd.Should().BeNull();
        var configuration = classic.Replace("</NetworkManagement>",
            "<deviceCommissioning networkNumber='bad'/></NetworkManagement>");
        var normal = CanOpenFile.Xdc.ReadStringWithDiagnostics(configuration);
        normal.Diagnostics.Should().Contain(d => d.Path.Contains("networkNumber"));
        CanOpenFile.Xdc.ReadStringWithDiagnostics(configuration, options).Diagnostics.Should().BeEquivalentTo(normal.Diagnostics);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(configuration, new() { StrictParsing = true }));
        CanOpenFile.Xdc.ReadString(Probe, options).DeviceInfo.Fd.Should().NotBeNull();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(Probe.Replace("baseClock=", "clockVal="), options));
        CanOpenFile.Xdd.ReadString(classic, new CanOpenFdReadOptions()).DeviceInfo.Fd.Should().BeNull();
    }

    [Fact]
    public async Task ReadWriteAndUpdate_CheckTheRequestedDocumentAndRestoreTheScope()
    {
        var schema = CanOpenFdSchema.Load(_directory);
        var read = new CanOpenFdReadOptions { Schema = schema };
        var write = new CanOpenFdWriteOptions { Schema = schema };
        var path = Path.Combine(_directory, "Probe.xdc");
        File.WriteAllText(path, Probe);
        var node = await CanOpenFile.Xdc.ReadFileAsync(path, read);
        node.ObjectDictionary.Objects[0x1017].ParameterValue = "300";
        schema.Validate(CanOpenFile.Xdc.UpdateString(Probe, node, write));
        await CanOpenFile.Xdc.WriteFileAsync(node, path, write);
        var saved = File.ReadAllText(path);
        schema.Validate(saved);
        schema.Validate(CanOpenFile.Xdd.WriteToString(CanOpenFile.Xdd.ReadString(Description, read), write));

        Schema("ISO15745ProfileContainer", Root.Replace("2", "3"));
        var reject = CanOpenFdSchema.Load(_directory);
        var strict = CanOpenFile.Xdc.ExportStrictString(Probe, "Probe.xdc", reject);
        strict.Xml.Should().BeNull();
        strict.Blockers.Should().ContainSingle().Which.Stage.Should().Be(EdsDcfNet.Diagnostics.CanOpenFdExportStage.Schema);
        var blocked = new CanOpenFdWriteOptions { Schema = reject };
        await Assert.ThrowsAsync<EdsParseException>(() => CanOpenFile.Xdc.ReadFileAsync(path, new CanOpenFdReadOptions { Schema = reject }));
        await Assert.ThrowsAsync<XdcWriteException>(() => CanOpenFile.Xdc.WriteFileAsync(node, path, blocked));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateString(Probe, node, blocked));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(node, blocked));
        File.ReadAllText(path).Should().Be(saved);
        CanOpenFile.Xdc.ReadString(saved).ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("300");
        CanOpenFile.Xdc.WriteToString(node).Should().NotBeEmpty();
        schema.Validate(saved);
    }

    [Fact]
    public void Schema_DoesNotAcceptClassicDocumentsOrDocumentSuppliedDtd()
    {
        var schema = CanOpenFdSchema.Load(_directory);
        Assert.Throws<ArgumentNullException>(() => schema.Validate(null!));
        Assert.Throws<EdsParseException>(() => schema.Validate("<!DOCTYPE a><a/>"));
        Assert.Throws<EdsParseException>(() => schema.Validate("<other/>"));
        Assert.Throws<EdsParseException>(() => schema.Check(new System.Xml.Linq.XDocument()));
        var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd"));
        var model = CanOpenFile.Xdd.ReadString(xml);
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model, new CanOpenFdWriteOptions { Schema = schema }));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, new CanOpenFdReadOptions { Schema = schema }));
    }

    [Theory]
    [InlineData("https://example.invalid/remote.xsd")]
    [InlineData("../other.xsd")]
    [InlineData("CANopenFD_Base.xsd")]
    public void Schema_RejectsUnknownDependencies(string location)
    {
        Schema("CANopenFD_Base", $"""<xs:include schemaLocation="{location}"/>""");
        Assert.Throws<XmlSchemaException>(() => CanOpenFdSchema.Load(_directory));
    }

    [Fact]
    public void Schema_RejectsWrongNamespaceMissingRootAndInvalidDefinitions()
    {
        Schema("CANopenFD_Base", "", "urn:wrong");
        Assert.Throws<XmlSchemaException>(() => CanOpenFdSchema.Load(_directory));
        Schema("CANopenFD_Base", "");
        Assert.Throws<XmlSchemaException>(() => CanOpenFdSchema.Load(_directory));
        Schema("CANopenFD_Base", "<xs:invalid/>");
        Assert.Throws<XmlSchemaException>(() => CanOpenFdSchema.Load(_directory));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
