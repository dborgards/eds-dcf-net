namespace EdsDcfNet.Tests;

using System.Xml;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Tests.Infrastructure;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdVendorRoundTripTests
{
    [Theory]
    [MemberData(nameof(CanOpenFdVendorImportTests.Samples), MemberType = typeof(CanOpenFdVendorImportTests))]
    public void OriginalAndEdit_RoundTrip(string name, int objects, int entries)
    {
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(root), "Set EDS_DCF_FD_SAMPLES to the legacy FD sample directory.");
        var file = Path.Combine(root!, name);
        var original = File.ReadAllText(file);
        Verify(original, name.EndsWith(".xdc", StringComparison.Ordinal), objects, entries);
        File.ReadAllText(file).Should().Be(original);
    }

    [Fact]
    public void SyntheticLegacyEdits_RunWithoutExternalFiles()
    {
        Verify(Probe.Replace("Probe.xdc", "Old file.xdc").Replace("baseClock=", "clockVal="), true);
        Verify(Description.Replace("1234ABCD_Probe.xdd", "Old file.xdd").Replace("baseClock=", "clockVal="), false);
    }

    private static IEnumerable<(string? Code, string Path)> Errors(ICanOpenFileModel model)
    {
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var findings = model is DeviceConfigurationFile node
            ? CanOpenFile.Validate(node, options)
            : CanOpenFile.Validate((ElectronicDataSheet)model, options);
        return findings.Where(i => i.Severity == ValidationSeverity.Error).Select(i => (i.Code, i.Path));
    }

    private static void Verify(string original, bool configured, int? objects = null, int? entries = null)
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

        void CheckExport(string text)
        {
            var export = Export(text);
            export.ImportDiagnostics.Should().NotBeEmpty();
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
