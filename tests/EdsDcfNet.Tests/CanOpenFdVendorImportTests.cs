namespace EdsDcfNet.Tests;

using System.Globalization;
using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Models;

/// <summary>Optional local corpus. Vendor files are not redistributed with this project.</summary>
public class CanOpenFdVendorImportTests
{
    public static TheoryData<string, int, int> Samples => new()
    {
        { "PEAK/Digital1_DR_CiA401.xdd", 53, 150 },
        { "PEAK/PCAN-MicroMod-FD-Analog1_CiA401.xdd", 54, 181 },
        { "PEAK/PCAN-MicroMod-FD-Digital1-2_CiA401.xdd", 61, 190 },
        { "PEAK/PCAN-MicroMod-FD-Evaluation-Board_CiA401.xdd", 59, 188 },
        { "NXP-SDK/CANopenFDNXPSDK_Mgr.xdd", 34, 122 },
        { "NXP-SDK/CANopenFD_NXP_SDK_CiA401-BF.xdd", 38, 115 },
        { "CANopenMagic/Basic FD.xdc", 27, 58 },
        { "CANopenMagic/Minimal FD.xdc", 6, 13 },
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void ReadFile_ImportsAllAddressesAndValues_StrictRejectsLegacyFormat(string name, int objects, int entries)
    {
        var root = Environment.GetEnvironmentVariable("EDS_DCF_FD_SAMPLES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(root), "Set EDS_DCF_FD_SAMPLES to the legacy FD sample directory.");
        var file = Path.Combine(root!, name);
        var strict = new CanOpenFileOptions { StrictParsing = true };
        ICanOpenFileModel model;
        IReadOnlyList<ParseDiagnostic> diagnostics;
        if (name.EndsWith(".xdc", StringComparison.Ordinal))
        {
            Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadFile(file, strict)).Code
                .Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
            var read = CanOpenFile.Xdc.ReadFileWithDiagnostics(file);
            read.Model.DeviceCommissioning.FdBitrateIndex.Should().Be(21);
            read.Model.DeviceCommissioning.NodeId.Should().Be(0);
            model = read.Model;
            diagnostics = read.Diagnostics;
        }
        else
        {
            Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadFile(file, strict)).Code
                .Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
            var read = CanOpenFile.Xdd.ReadFileWithDiagnostics(file);
            model = read.Model;
            diagnostics = read.Diagnostics;
        }

        diagnostics.Should().Contain(d => d.Code == ParseDiagnosticCodes.XddLegacyAttribute);
        diagnostics.Should().Contain(d => d.Code == ParseDiagnosticCodes.XddObjFlagsOddHexLength);
        XNamespace ns = "http://www.canopenfd.org/xml/1.0";
        var xml = XDocument.Load(file);
        var dictionary = model.ObjectDictionary.Objects;
        dictionary.Should().HaveCount(objects);
        dictionary.Values.Sum(o => o.SubObjects.Count + (o.FdAccess == null ? 0 : 1)).Should().Be(entries);
        model.DeviceInfo.ProductName.Should().Be(xml.Descendants(ns + "deviceName").Single().Element(ns + "label")!.Value);
        var rates = xml.Descendants(ns + "supportedBitrates").Select(e =>
            new CanOpenFdBitrate(e.Attribute("bitratesIndex")!.Value.PadLeft(2, '0'), (byte)(int)e.Attribute("clockVal")!,
                (string?)e.Attribute("bitratesIndexInfo")));
        model.DeviceInfo.Fd!.Bitrates.Should().Equal(rates);
        foreach (var item in xml.Descendants(ns + "CANopenFDDataObject"))
        {
            var obj = dictionary[ushort.Parse(item.Attribute("index")!.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)];
            obj.ParameterName.Should().Be((string?)item.Attribute("name"));
            foreach (var element in item.Elements(ns + "CANopenFDDataElement"))
            {
                var key = byte.Parse(element.Attribute("subIndex")!.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var sub = key == 0 && obj.FdAccess != null ? null : obj.SubObjects[key];
                var type = ushort.Parse(element.Attribute("dataType")!.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var flags = uint.Parse(element.Attribute("objFlags")!.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                (sub == null ? obj.DataType : sub.DataType).Should().Be(type);
                (sub == null ? obj.ObjFlags : sub.ObjFlags).Should().Be(flags);
                (sub == null ? obj.DefaultValue : sub.DefaultValue).Should().Be((string?)element.Attribute("defaultValue"));
                (sub == null ? obj.ParameterValue : sub.ParameterValue).Should().Be((string?)element.Attribute("actualValue"));
                if ((string?)element.Attribute("defaultValue") is { } value && value.StartsWith("$NODEID+0x", StringComparison.Ordinal))
                {
                    var offset = uint.Parse(value["$NODEID+0x".Length..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    model.ObjectDictionary.GetParameterValue<uint>(obj.Index, key, nodeId: 7).Should().Be(offset + 7);
                }
            }
        }
    }
}
