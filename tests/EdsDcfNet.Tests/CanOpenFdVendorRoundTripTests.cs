namespace EdsDcfNet.Tests;

using System.Xml;
using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Tests.Infrastructure;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdVendorRoundTripTests
{
    private const string DeviceName = "DeviceIdentity/deviceName";
    private const string Dummy = "dummyUsage/Dummy0001";
    private const string Clock = "deviceCommissioning/clockValActual";
    private const string RateInfo = "deviceCommissioning/bitratesIndexActualInfo";

    [Theory]
    [MemberData(nameof(CanOpenFdVendorImportTests.Samples), MemberType = typeof(CanOpenFdVendorImportTests))]
    public void OriginalAndEdit_RoundTrip(string name, int objects, int entries)
    {
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(root), "Set EDS_DCF_FD_SAMPLES to the legacy FD sample directory.");
        var file = Path.Combine(root!, name);
        var original = File.ReadAllText(file);
        var configured = name.EndsWith(".xdc", StringComparison.Ordinal);
        string[] losses = name switch
        {
            "NXP-SDK/CANopenFDNXPSDK_Mgr.xdd" => [DeviceName, Dummy],
            _ when configured => [DeviceName, Clock, RateInfo],
            _ => [DeviceName]
        };
        Verify(original, configured, losses, objects, entries);
        File.ReadAllText(file).Should().Be(original);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SyntheticLegacyEdits_RunWithoutExternalFiles(bool configured)
    {
        var input = configured ? Probe.Replace("Probe.xdc", "Old file.xdc")
            : Description.Replace("1234ABCD_Probe.xdd", "Old file.xdd");
        input = input.Replace("baseClock=", "bitratesIndexInfo=\"5M\" clockVal=")
            .Replace("CANopenFDGeneralProperties", "CANopenFDGeneralFeatures")
            .Replace("</ApplicationLayers>", "<dummyUsage><!--note--><dummy entry='Dummy0001=1'/></dummyUsage></ApplicationLayers>")
            .Replace("<deviceName>Counter</deviceName>", """
                <productCode>0x00000001</productCode>
                <vendorInfo><label lang="en">Example</label></vendorInfo>
                <deviceName><label lang="en">Counter</label><label lang="de">Zähler</label></deviceName>
                """);
        if (configured)
            input = input.Replace("networkName=", "netName=").Replace("networkID=", "netNumber=")
                .Replace("actualBitrates=", "clockValActual='40' bitratesIndexActualInfo='note' bitratesIndexActual=");
        Verify(input, configured, configured ? [DeviceName, Dummy, Clock, RateInfo] : [DeviceName, Dummy]);
    }

    [Fact]
    public void UnsetCommissioning_RequiresExplicitLossWhenElementDisappears()
    {
        var doc = XDocument.Parse(Probe.Replace("baseClock=", "clockVal="));
        var ns = doc.Root!.Name.Namespace;
        doc.Descendants(ns + "deviceCommissioning").Single().ReplaceWith(XElement.Parse($"""
            <deviceCommissioning xmlns="{ns}" nodeID="0" nodeName="" networkID="0" networkName=""
                master="false" xmlns:v="urn:vendor" v:note="keep"><v:extra/></deviceCommissioning>
            """));
        Verify(doc.ToString(), true, ["deviceCommissioning"]);
    }

    private static bool HasCommissioning(string xml)
    {
        XNamespace ns = "http://www.canopenfd.org/xml/1.0";
        return XDocument.Parse(xml).Descendants(ns + "NetworkManagement").Elements(ns + "deviceCommissioning").Any();
    }

    private static IEnumerable<(string? Code, string Path)> Errors(ICanOpenFileModel model)
    {
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var findings = model is DeviceConfigurationFile node
            ? CanOpenFile.Validate(node, options)
            : CanOpenFile.Validate((ElectronicDataSheet)model, options);
        return findings.Where(i => i.Severity == ValidationSeverity.Error).Select(i => (i.Code, i.Path));
    }

    private static void Verify(string original, bool configured, string[] expectedLosses, int? objects = null, int? entries = null)
    {
        var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
        var schema = string.IsNullOrWhiteSpace(directory) ? null : CanOpenFdSchema.Load(directory!);
        var schemas = schema == null ? null : XmlSchemaFixture.Compile(directory!, "CANopenFD_Base.xsd");
        if (schema != null)
            Assert.Throws<EdsParseException>(() => schema.Validate(original));

        ICanOpenFileModel Read(string xml, CanOpenFileOptions? options = null) => configured
            ? CanOpenFile.Xdc.ReadString(xml, options) : CanOpenFile.Xdd.ReadString(xml, options);

        var source = Read(original);
        var fileName = configured ? "Device.xdc" : $"{source.DeviceInfo.VendorNumber:X8}_Device.xdd";
        CanOpenFdExport Export(string xml) => configured
            ? CanOpenFile.Xdc.ExportCanonicalString(xml, fileName) : CanOpenFile.Xdd.ExportCanonicalString(xml, fileName);
        string Update() => source is DeviceConfigurationFile node
            ? CanOpenFile.Xdc.UpdateCompatibleString(original, node)
            : CanOpenFile.Xdd.UpdateCompatibleString(original, (ElectronicDataSheet)source);

        Update().Should().Be(original);
        CheckExport(original);

        var heartbeat = source.ObjectDictionary.Objects[0x1017];
        if (configured)
            heartbeat.ParameterValue = "501";
        else
            heartbeat.DefaultValue = "501";
        var edited = Update();

        // The fixtures use one scalar 1017h with a double-quoted value. Compare
        // every character outside that value, including whitespace and comments.
        var start = original.IndexOf("index=\"1017\"", StringComparison.Ordinal);
        var field = configured ? "actualValue=\"" : "defaultValue=\"";
        start.Should().BeGreaterThanOrEqualTo(0);
        var attribute = original.IndexOf(field, start, StringComparison.Ordinal);
        attribute.Should().BeGreaterThan(start);
        var value = attribute + field.Length;
        var end = original.IndexOf('"', value);
        edited.Should().Be(original[..value] + "501" + original[end..]);
        Read(edited).ObjectDictionary.Should().BeEquivalentTo(source.ObjectDictionary);
        CheckExport(edited);

        CanOpenFdMetadata.SetOptionalHeaderText(source.DeviceInfo, CanOpenFdProfileKind.Device,
            "ProfileDate", "2024-02-29Z");
        CanOpenFdMetadata.SetOptionalHeaderText(source.DeviceInfo, CanOpenFdProfileKind.CommunicationNetwork,
            "AdditionalInformation", "manual.xml?ref=1&lang=en");
        var metadata = Update();
        CheckExport(metadata);
        foreach (var text in new[] { metadata, Export(metadata).Xml })
        {
            var info = Read(text).DeviceInfo;
            CanOpenFdMetadata.GetOptionalHeaderText(info, CanOpenFdProfileKind.Device,
                "ProfileDate").Should().Be("2024-02-29Z");
            CanOpenFdMetadata.GetOptionalHeaderText(info, CanOpenFdProfileKind.CommunicationNetwork,
                "AdditionalInformation").Should().Be("manual.xml?ref=1&lang=en");
        }

        void CheckExport(string text)
        {
            var export = Export(text);
            var result = configured ? CanOpenFile.Xdc.ExportStrictString(text, fileName, schema)
                : CanOpenFile.Xdd.ExportStrictString(text, fileName, schema);
            result.ImportDiagnostics.Should().BeEquivalentTo(export.ImportDiagnostics);
            result.Losses.Should().BeEquivalentTo(export.Losses);
            result.Blockers.Should().NotContain(b => b.Stage == CanOpenFdExportStage.Schema);
            if (objects.HasValue)
            {
                result.Xml.Should().BeNull();
                result.Blockers.Should().Contain(b => b.Stage == CanOpenFdExportStage.Model);
            }
            else if (result.Xml != null)
                Read(result.Xml, new CanOpenFdReadOptions { StrictParsing = true, Schema = schema });
            export.ImportDiagnostics.Should().NotBeEmpty();
            export.Losses.Select(loss => loss.Path).Should().BeEquivalentTo(expectedLosses);
            // A missing element and an explicitly unset one produce the same model.
            var omitted = expectedLosses.Contains("deviceCommissioning");
            HasCommissioning(text).Should().Be(configured);
            HasCommissioning(export.Xml).Should().Be(configured && !omitted);
            export.Xml.Should().NotContain("clockValActual=").And.NotContain("Dummy0001=");
            if (schemas != null)
            {
                using var reader = new StringReader(export.Xml);
                XmlSchemaFixture.Validate(schemas, settings => XmlReader.Create(reader, settings)).Should().BeEmpty();
            }

            var copy = Read(export.Xml, new CanOpenFdReadOptions { Schema = schema });
            copy.FileInfo.FileName.Should().Be(fileName);
            copy.DeviceInfo.Should().BeEquivalentTo(source.DeviceInfo);
            var dictionary = copy.ObjectDictionary;
            dictionary.Objects.Should().BeEquivalentTo(source.ObjectDictionary.Objects);
            dictionary.DummyUsage.Should().BeEquivalentTo(source.ObjectDictionary.DummyUsage.Where(p => p.Key != 1)
                .ToDictionary(p => p.Key, p => p.Value));
            if (source is DeviceConfigurationFile node)
                ((DeviceConfigurationFile)copy).DeviceCommissioning.Should().BeEquivalentTo(node.DeviceCommissioning);
            if (objects.HasValue)
            {
                dictionary.Objects.Should().HaveCount(objects.Value);
                dictionary.Objects.Values.Sum(o => o.SubObjects.Count + (o.FdAccess == null ? 0 : 1)).Should().Be(entries!.Value);
            }
            Errors(copy).Should().BeEquivalentTo(Errors(source));
            var again = Export(export.Xml);
            again.Losses.Should().BeEmpty();
            again.Xml.Should().Be(export.Xml);
        }
    }
}
