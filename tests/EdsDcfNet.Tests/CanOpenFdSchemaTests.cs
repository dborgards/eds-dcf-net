namespace EdsDcfNet.Tests;

using System.Xml;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using EdsDcfNet.Tests.Infrastructure;
using static CanOpenFdReaderTests;

public class CanOpenFdSchemaTests
{
    private static string Thermal => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "00ABC123_Thermal.xdd"));

    [Fact]
    public void StrictRead_AllowsAbsentNetworkManagementAndUsesBuiltInChecksWithoutSchema()
    {
        var doc = XDocument.Parse(Description);
        doc.Descendants(doc.Root!.Name.Namespace + "NetworkManagement").Remove();
        var input = doc.ToString();
        var eds = CanOpenFile.Xdd.ReadString(input, new CanOpenFdReadOptions { StrictParsing = true });
        eds.DeviceInfo.Fd.Should().NotBeNull();
        var original = CanOpenFile.Xdd.ReadString(Description);
        var write = new CanOpenFdWriteOptions { ValidateBeforeWrite = true };
        CanOpenFile.Xdd.WriteToString(original, write).Should().Contain("ProfileHeader");
    }

    [Theory]
    [InlineData("ProfileHeader")]
    [InlineData("ProfileTechnology")]
    [InlineData("DeviceFunction")]
    [InlineData("capabilities")]
    [InlineData("supportedBitrates")]
    public void MissingElement_FailsStrictReadBeforeProjection(string field)
    {
        var doc = XDocument.Parse(Probe);
        doc.Descendants(doc.Root!.Name.Namespace + field).Remove();
        var input = doc.ToString();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input, new() { StrictParsing = true }))
            .Message.Should().Contain(field);
        if (field == "supportedBitrates")
            return;
        var model = CanOpenFile.Xdc.ReadString(input);
        CanOpenFile.Xdc.WriteToString(model).Should().NotBeEmpty();
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateString(input, model, CanOpenWriteOptions.Validated));
    }

    [Theory]
    [InlineData("master")]
    [InlineData("nodeName")]
    [InlineData("networkName")]
    [InlineData("actualBitrates")]
    [InlineData("nodeID")]
    [InlineData("networkID")]
    [InlineData("fileCreator")]
    public void MissingAttribute_FailsStrictReadBeforeDefaults(string field)
    {
        var doc = XDocument.Parse(Probe);
        doc.Descendants().Attributes(field).Remove();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(doc.ToString(), new() { StrictParsing = true }))
            .Message.Should().Contain(field);
    }

    [Fact]
    public void StrictRead_RejectsWrongOrderAndEmptyCapabilities()
    {
        var strict = new CanOpenFileOptions { StrictParsing = true };
        var xml = Description.Replace("</deviceName>", "</deviceName><productCode>0x1</productCode>");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, strict));
        var doc = XDocument.Parse(Description);
        var ns = doc.Root!.Name.Namespace;
        doc.Descendants(ns + "capabilities").Single().RemoveNodes();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString(), strict));
        doc = XDocument.Parse(Description);
        var header = doc.Descendants(ns + "ProfileHeader").First();
        var parent = header.Parent!;
        header.Remove();
        parent.Add(header);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString(), strict));
    }

    [Fact]
    public void PrefixedDescription_RoundTripsAsDescriptionAndConfiguration()
    {
        var input = Thermal;
        var eds = CanOpenFile.Xdd.ReadString(input);
        CanOpenFile.Validate(eds).Should().BeEmpty();
        eds.DeviceInfo.Fd!.Capabilities.Should().Equal("Sensor", "Temperaturfühler");
        eds.ObjectDictionary.Objects.Should().HaveCount(9);
        eds.DeviceInfo.Fd.VersionInfo = "Rev B";
        eds.ObjectDictionary.Objects[0x2100].DefaultValue = "-20";
        foreach (var xml in new[] { CanOpenFile.Xdd.UpdateString(input, eds),
            CanOpenFile.Xdd.WriteToString(eds, new() { ValidateBeforeWrite = true }) })
        {
            var copy = CanOpenFile.Xdd.ReadString(xml);
            copy.DeviceInfo.Fd!.VersionInfo.Should().Be("Rev B");
            copy.DeviceInfo.Fd.MasterCapable.Should().BeTrue();
            copy.ObjectDictionary.Objects[0x2100].DefaultValue.Should().Be("-20");
            copy.ObjectDictionary.DummyUsage[5].Should().BeTrue();
            var node = CanOpenFile.Xdc.ReadString(Commission(xml));
            node.DeviceCommissioning.FdBitrateIndex.Should().Be(31);
            node.ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("0100");
            node.ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("500");
            CanOpenFile.Validate(node).Should().BeEmpty();
        }
    }

    [Fact]
    public void LocalAnnexA_ValidatesBothFormatsAndRejectsInvalidOutput()
    {
        var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(directory), "Set CIA1311_DIR to the local CiA 1311-1 Annex A schema directory.");
        var offline = CanOpenFdSchema.Load(directory!);
        var read = new CanOpenFdReadOptions { Schema = offline };
        var write = new CanOpenFdWriteOptions { Schema = offline, ValidateBeforeWrite = true };
        foreach (var xml in Documents())
            offline.Validate(xml);
        var eds = CanOpenFile.Xdd.ReadString(Thermal, read);
        offline.Validate(CanOpenFile.Xdd.WriteToString(eds, write));
        var node = CanOpenFile.Xdc.ReadString(Probe, read);
        offline.Validate(CanOpenFile.Xdc.WriteToString(node, write));
        var legacy = Probe.Replace("networkName=", "netName=");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(legacy, read));
        var imported = CanOpenFile.Xdc.ReadString(legacy);
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateString(legacy, imported, write));
        var unknown = Probe.Replace("nodeName=", "bad='1' nodeName=");
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(CanOpenFile.Xdc.ReadString(unknown), write));
        var schemas = XmlSchemaFixture.Compile(directory!, "CANopenFD_Base.xsd");
        foreach (var xml in Documents())
            Validate(xml).Should().BeEmpty();
        Validate(Thermal.Replace("granularity=\"0\"", "granularity=\"256\"")).Should().NotBeEmpty();
        Validate(Thermal.Replace("http://www.canopenfd.org/xml/1.0", "urn:unknown")).Should().NotBeEmpty();

        List<string> Validate(string xml)
        {
            using var text = new StringReader(xml);
            return XmlSchemaFixture.Validate(schemas, settings => XmlReader.Create(text, settings));
        }
    }

    private static IEnumerable<string> Documents()
    {
        yield return Thermal;
        var eds = CanOpenFile.Xdd.ReadString(Thermal);
        eds.DeviceInfo.Fd!.BuildDate = "2024-02-29+03:00";
        eds.DeviceInfo.Fd.VersionInfo = null;
        yield return CanOpenFile.Xdd.UpdateString(Thermal, eds);
        yield return CanOpenFile.Xdd.WriteToString(eds);
        yield return Commission(Thermal);
        yield return Probe;
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.ObjectDictionary.Objects[0x1017].ParameterValue = "500";
        yield return CanOpenFile.Xdc.UpdateString(Probe, config);
        yield return CanOpenFile.Xdc.WriteToString(config);

        // Generate both file formats without an XML template.
        var rates = eds.DeviceInfo.Fd.Bitrates;
        eds.DeviceInfo.Fd = new() { MasterCapable = true, VersionInfo = "Rev C" };
        eds.DeviceInfo.Fd.Bitrates.AddRange(rates);
        yield return CanOpenFile.Xdd.WriteToString(eds);
        config.DeviceInfo.Fd = new();
        config.DeviceInfo.Fd.Bitrates.Add(new("21", 40));
        yield return CanOpenFile.Xdc.WriteToString(config);
    }

    private static string Commission(string xml)
    {
        var node = CanOpenFile.Xdc.ReadString(xml);
        node.FileInfo.FileName = "Thermal.xdc";
        node.DeviceCommissioning = new() { NodeId = 12, NetNumber = 2, FdBitrateIndex = 31 };
        node.ObjectDictionary.Objects[0x1017].ParameterValue = "500";
        return CanOpenFile.Xdc.WriteToString(node, new() { ValidateBeforeWrite = true });
    }
}
