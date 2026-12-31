namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Validation;

/// <summary>
/// A DCF without a readable <c>Baudrate</c> is read as 250 kbit/s (0 for an empty value), which nobody
/// configured (CiA 306-1 v1.4.0 § 7.3.5): the mark is public, and the number is never written for it.
/// </summary>
public class AssumedBaudrateTests
{
    private const string None = "-";

    private static string Dcf(string baudrateLine, string newLine = "\n")
        => string.Join(newLine, new[]
        {
            "[DeviceInfo]",
            "VendorName=Vendor",
            "",
            "[DeviceComissioning]",
            "NodeID=5",
            "NodeName=Pump",
            "; the bus",
            baudrateLine,
            "NetNumber=1",
            "",
            "[MandatoryObjects]",
            "SupportedObjects=1",
            "1=0x1000",
            "",
            "[1000]",
            "ParameterName=Device type",
            "ObjectType=0x7",
            "DataType=0x0007",
            "AccessType=ro",
            "PDOMapping=0",
        }.Where(line => line != None)) + newLine;

    private static string[] Lines(string text, string newLine, bool baudrate)
        => text.Split(new[] { newLine }, StringSplitOptions.None)
            .Where(l => l.StartsWith("Baudrate", StringComparison.Ordinal) == baudrate).ToArray();

    [Theory]
    [InlineData(None, 250, true)]
    [InlineData("Baudrate=", 0, true)]
    [InlineData("Baudrate=fast", 250, true)]
    [InlineData("Baudrate=65536", 250, true)]
    [InlineData("Baudrate=0", 0, false)]
    [InlineData("Baudrate=250", 250, false)]
    [InlineData("Baudrate=0x3E8", 1000, false)]
    [InlineData("Baudrate=65535", 65535, false)]
    public void ReadString_BaudrateLine_TellsAssumedFromStated(string line, ushort baudrate, bool assumed)
    {
        var node = CanOpenFile.Dcf.ReadString(Dcf(line)).DeviceCommissioning;

        node.Baudrate.Should().Be(baudrate);
        node.IsBaudrateAssumed.Should().Be(assumed);
    }

    [Theory]
    [InlineData(None, 250)]
    [InlineData("Baudrate=", 250)]
    [InlineData("Baudrate=fast", 250)]
    [InlineData(None, 500)]
    [InlineData("Baudrate=", 500)]
    [InlineData("Baudrate=fast", 500)]
    [InlineData("Baudrate=1000", 250)]
    [InlineData("Baudrate=", 0)]
    public void UpdateString_BaudrateSet_WritesIt(string line, ushort baudrate)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var text = Dcf(line, newLine);
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.DeviceCommissioning.Baudrate = baudrate;

            var updated = CanOpenFile.Dcf.UpdateString(text, dcf);

            Lines(updated, newLine, baudrate: true).Should().Equal("Baudrate=" + baudrate);
            Lines(updated, newLine, baudrate: false).Should().Equal(Lines(text, newLine, baudrate: false));
            CanOpenFile.Dcf.ReadString(updated).DeviceCommissioning.IsBaudrateAssumed.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(None)]
    [InlineData("Baudrate=")]
    [InlineData("Baudrate=fast")]
    public void UpdateString_AssumedBaudrate_LeavesItsLineAlone(string line)
    {
        var text = Dcf(line);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        CanOpenFile.Dcf.UpdateString(text, dcf).Should().BeSameAs(text);

        dcf.DeviceCommissioning.NodeName = "Valve";

        CanOpenFile.Dcf.UpdateString(text, dcf).Should().Be(text.Replace("NodeName=Pump", "NodeName=Valve"));
    }

    [Theory]
    [InlineData("Baudrate=250")]
    [InlineData("Baudrate=500")]
    public void UpdateString_StatedBaudrateTakenBack_RemovesItsLine(string line)
    {
        var text = Dcf(line);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.Baudrate = 250;
        dcf.DeviceCommissioning.IsBaudrateAssumed = true;

        CanOpenFile.Dcf.UpdateString(text, dcf).Should().Be(Dcf(None));
    }

    [Theory]
    [InlineData(None)]
    [InlineData("Baudrate=")]
    [InlineData("Baudrate=fast")]
    public void WriteToString_AssumedBaudrate_KeepsItMissing_ValidatedRoundTrip(string line)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        var written = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);

        written.Should().NotContain("Baudrate");
        var again = CanOpenFile.Dcf.ReadString(written);
        again.DeviceCommissioning.IsBaudrateAssumed.Should().BeTrue();
        CanOpenFile.Dcf.WriteToString(again, CanOpenWriteOptions.Validated).Should().Be(written);
    }

    [Theory]
    [InlineData(None, true)]
    [InlineData("Baudrate=250", false)]
    public void Validate_MandatoryEntries_ReportsAnAssumedBaudrate(string line, bool reported)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        var issues = CanOpenFile.Validate(dcf, new CanOpenValidationOptions { RequireMandatoryEntries = true });

        issues.Any(i => i.Path == "DeviceCommissioning").Should().Be(reported);
    }

    [Theory]
    [InlineData(None, 250, true)]
    [InlineData("Baudrate=", 0, false)]
    [InlineData("Baudrate=250", 250, false)]
    public void XdcWriteDiagnostics_AssumedBaudrate_IsReported(string line, ushort baudrate, bool reported)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        CanOpenFile.Xdc.GetWriteDiagnostics(dcf)
            .Any(d => d.Path == "DeviceCommissioning.Baudrate" && d.Kind == WriteDiagnosticKind.Reduced)
            .Should().Be(reported);
        CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(dcf)).DeviceCommissioning.Baudrate.Should().Be(baudrate);
    }
}
