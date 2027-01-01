namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;

/// <summary>Exchange files with the independent XML checks in tools/check-fd-interop.py.</summary>
public class CanOpenFdInteropTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UncommissionedXdc_PreservesDefaultsWithoutLoss(bool keepManagement)
    {
        var doc = System.Xml.Linq.XDocument.Parse(CanOpenFdReaderTests.Description);
        if (!keepManagement)
            doc.Descendants(doc.Root!.Name.Namespace + "NetworkManagement").Single().Remove();
        var input = CanOpenFile.Xdc.ReadString(doc.ToString().Replace("1234ABCD_Probe.xdd", "Empty.xdc"));
        CanOpenFdConverter.GetDescriptionLosses(input).Should().BeEmpty();
        var eds = CanOpenFdConverter.ToDescription(input, "1234ABCD_Device.xdd");
        eds.ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("0");
    }

    [Fact]
    public void CommissionAndEdit_ExchangeWithExternalXmlReader()
    {
        var work = Environment.GetEnvironmentVariable("EDS_DCF_FD_EXCHANGE");
        Assert.SkipWhen(string.IsNullOrEmpty(work), "Run tools/check-fd-interop.py to prepare an independent XDC.");
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES")!;
        var schema = CanOpenFdSchema.Load(Environment.GetEnvironmentVariable("CIA1311_DIR")!);
        // Canonical XML can still contain legacy node-relative defaults.
        var read = new CanOpenFdReadOptions { Schema = schema };
        foreach (var sample in CanOpenFdVendorImportTests.Samples)
        {
            var name = sample.Data.Item1;
            var xml = File.ReadAllText(Path.Combine(root, name));
            if (name.EndsWith(".xdd", StringComparison.Ordinal))
            {
                var vendor = CanOpenFile.Xdd.ReadString(xml).DeviceInfo.VendorNumber;
                var export = CanOpenFile.Xdd.ExportCanonicalString(xml, $"{vendor:X8}_Device.xdd");
                CanOpenFile.Xdd.ReadString(export.Xml, read);
                Save(Path.GetFileName(name), export.Xml);
            }
            else
            {
                var export = CanOpenFile.Xdc.ExportCanonicalString(xml, "Device.xdc");
                CanOpenFile.Xdc.ReadString(export.Xml, read);
                Save(Path.GetFileName(name), export.Xml);
            }
        }

        var description = CanOpenFile.Xdd.ReadFile(Path.Combine(work!, "Digital1_DR_CiA401.xdd"), read);
        var device = CanOpenFdConverter.Commission(description, "Commissioned.xdc", 7, 21, 2);
        device.ObjectDictionary.Objects[0x1017].ParameterValue = "501";
        var commissioned = CanOpenFile.Xdc.WriteToString(device);
        Save("Commissioned.xdc", commissioned);

        var external = File.ReadAllText(Path.Combine(work!, "External.xdc"));
        var imported = CanOpenFile.Xdc.ReadString(external);
        imported.DeviceInfo.VendorNumber.Should().Be(description.DeviceInfo.VendorNumber);
        imported.DeviceInfo.ProductNumber.Should().Be(description.DeviceInfo.ProductNumber);
        imported.DeviceInfo.RevisionNumber.Should().Be(description.DeviceInfo.RevisionNumber);
        imported.DeviceCommissioning.NodeId.Should().Be(7);
        imported.DeviceCommissioning.FdBitrateIndex.Should().Be(21);
        imported.ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("501");
        imported.ObjectDictionary.Objects[0x1017].ParameterValue = "502";
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(external, imported);
        var result = CanOpenFile.Xdc.ExportCanonicalString(edit, "Edited.xdc");
        Save("Edited.xdc", result.Xml);
        foreach (var xml in new[] { commissioned, result.Xml })
        {
            var copy = CanOpenFile.Xdc.ReadString(xml, read);
            copy.DeviceCommissioning.NetNumber.Should().Be(2);
            copy.ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be(xml == commissioned ? "501" : "502");
        }

        void Save(string name, string text)
        {
            using var stream = File.Open(Path.Combine(work!, name), FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream);
            writer.Write(text);
        }
    }
}
