namespace EdsDcfNet.Tests;

using System.Xml;
using EdsDcfNet.Tests.Infrastructure;
using static CanOpenFdReaderTests;

public class CanOpenFdSchemaTests
{
    private static string Thermal => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "00ABC123_Thermal.xdd"));

    [Fact]
    public void PrefixedDescription_RoundTripsAsDescriptionAndConfiguration()
    {
        var input = Thermal;
        var eds = CanOpenFile.Xdd.ReadString(input);
        CanOpenFile.Validate(eds).Should().BeEmpty();
        eds.DeviceInfo.Fd!.Capabilities.Should().Equal("Sensor", "Temperaturfühler");
        eds.ObjectDictionary.Objects.Should().HaveCount(8);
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
