namespace EdsDcfNet.Tests;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;
using static CanOpenFdReaderTests;

public class CanOpenFdPdoTests
{
    [Fact]
    public void PhysicalLengths_MatchAllSixteenDlcValues()
    {
        Enumerable.Range(-1, 68).Where(CanOpenFdPdoLayout.IsFrameLength)
            .Should().Equal(0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 16, 20, 24, 32, 48, 64);
        Assert.Throws<ArgumentNullException>(() => CanOpenFdPdoLayout.Read(null!, 0x1600, false));
    }

    [Fact]
    public void InvalidOrDisabledMappings_CannotDecodeAFrame()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var od = device.ObjectDictionary;
        var tests = CanOpenPdoTests.Parse(Cases, CanOpenProtocol.CanOpenFd);
        foreach (var index in new[] { -1, 0x15FF, 0x1800, 0x1C00, 0x11A00 })
            CanOpenFdPdoLayout.Read(od, index, true).Problem.Should().Contain("record");
        var count = od.Objects[0x1A00].SubObjects[0];
        count.DefaultValue = null;
        CanOpenPdoTests.Run(device, tests).Single().IsPdoMissing.Should().BeTrue();
        count.ParameterValue = "bogus";
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).InvalidEntry.Should().Be(0);
        count.ParameterValue = "0";
        CanOpenPdoTests.Run(device, tests).Single().IsPdoMissing.Should().BeTrue();
        CanOpenPdoTests.Run(new ElectronicDataSheet(), tests).Single().IsPdoMissing.Should().BeTrue();
    }

    [Fact]
    public void PayloadBounds_DistinguishMissingAndInvalidValues()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var payload = od.Objects[0x1042] = new() { DataType = 6 };
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).MaximumFrameBytes.Should().Be(64);
        foreach (var value in new[] { "65", "bad", "0xGG" })
        {
            payload.ParameterValue = value;
            CanOpenFdPdoLayout.Read(od, 0x1A00, true).Problem.Should().Contain("1042h");
        }
    }

    [Theory]
    [InlineData("0x00050108", false)]
    [InlineData("0x00000008", false)]
    [InlineData("0x00050009", false)]
    [InlineData("0x00050048", false)]
    [InlineData("0x00100018", true)]
    [InlineData("0x00110040", false)]
    [InlineData("0x00120028", true)]
    [InlineData("0x00160018", true)]
    [InlineData("0x00170020", false)]
    [InlineData("0x00180028", true)]
    [InlineData("0x001B0040", true)]
    [InlineData("0x001C0040", false)]
    public void ReceiveDummy_RequiresAnIntegerTypeAndZeroSubindex(string code, bool valid)
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var map = od.Objects[0x17FF] = od.Objects[0x1A00];
        map.SubObjects[0].DefaultValue = "1";
        map.SubObjects[1].DefaultValue = code;
        var layout = CanOpenFdPdoLayout.Read(od, 0x17FF, false);
        (layout.Problem == null).Should().Be(valid);
    }

    [Fact]
    public void RecordMapping_UsesTheRequestedElementAndItsOwnDirection()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var map = od.Objects[0x1600] = od.Objects[0x1A00];
        map.SubObjects[0].DefaultValue = "1";
        map.SubObjects[1].DefaultValue = "0x10000120";
        var slot = od.Objects[0x1000].SubObjects[1];
        slot.FdAccess = new(null, ProcessDataAccess.Receive);
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Entries.Single().SubIndex.Should().Be(1);
        CanOpenFdPdoLayout.Read(od, 0x1A00, false).Problem.Should().Contain("TPDO");
        slot.FdAccess = null;
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Problem.Should().Contain("RPDO");
        map.SubObjects[1].DefaultValue = "0x10000220";
        CanOpenFdPdoLayout.Read(od, 0x1600, false).InvalidEntry.Should().Be(1);
        map.SubObjects[1].DefaultValue = "0x10000008";
        CanOpenFdPdoLayout.Read(od, 0x1600, false).InvalidEntry.Should().Be(1);
    }

    [Fact]
    public void ScalarMapping_RequiresAKnownFixedWidthType()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var target = od.Objects[0x2000];
        target.ObjectType = CanOpenObjectType.DefType;
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).Problem.Should().BeNull();
        target.ObjectType = CanOpenObjectType.Domain;
        target.DataType = null;
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).Problem.Should().Contain("fixed-width");
        target.DataType = 1;
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).Problem.Should().Contain("fixed-width");
    }

    private static string Cases => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.pdotests.json"));

    [Fact]
    public void Frame_UsesAllMappedBytesAndIgnoresPadding()
    {
        Assert.Throws<FormatException>(() => CanOpenPdoTests.Parse(Cases));
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var description = CanOpenFile.Xdd.ReadString(Description);
        var layout = CanOpenFdPdoLayout.Read(device.ObjectDictionary, 0x1A00, true);
        layout.Entries.Select(x => x.StartBit).Should().Equal(0, 64);
        layout.FrameBytes.Should().Be(12);
        foreach (var padding in new[] { "AA 55", "00 FF" })
        {
            var tests = CanOpenPdoTests.Parse(Cases.Replace("AA 55", padding), CanOpenProtocol.CanOpenFd);
            CanOpenPdoTests.Run(device, tests).Single().Passed.Should().BeTrue();
            CanOpenPdoTests.Run(description, tests).Single().Passed.Should().BeTrue();
        }
        var shortFrame = CanOpenPdoTests.Parse(Cases.Replace(" 34 12 AA 55", ""), CanOpenProtocol.CanOpenFd);
        var result = CanOpenPdoTests.Run(device, shortFrame).Single();
        result.Passed.Should().BeFalse();
        result.IsPdoMissing.Should().BeFalse();
        result.IsFrameTooShort.Should().BeTrue();
        result.Deviations.Should().ContainSingle();
        Assert.Throws<FormatException>(() => CanOpenPdoTests.Parse(Cases.Replace(" AA 55", ""), CanOpenProtocol.CanOpenFd));
        device.ObjectDictionary.Objects[0x1A00].SubObjects[0].ParameterValue = "0";
        CanOpenFdPdoLayout.Read(device.ObjectDictionary, 0x1A00, true).Entries.Should().BeEmpty();
        CanOpenFdPdoLayout.Read(device.ObjectDictionary, 0x1A00, false).Entries.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(64, 8, 64, true)]
    [InlineData(8, 64, 64, true)]
    [InlineData(65, 8, 64, false)]
    [InlineData(9, 64, 64, false)]
    [InlineData(1, 7, 64, false)]
    [InlineData(5, 64, 32, false)]
    [InlineData(5, 64, 40, false)]
    public void MappingLimits(int count, int bits, int limit, bool valid)
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        od.Objects[0x1042] = new() { DataType = 6, DefaultValue = limit.ToString(CultureInfo.InvariantCulture) };
        var entries = od.Objects[0x1A00].SubObjects;
        entries[0].DefaultValue = count.ToString(CultureInfo.InvariantCulture);
        for (byte i = 1; i <= count; i++)
            entries[i] = new() { DefaultValue = bits == 7 ? "0x10010007" : bits == 8 || i == 9 ? "0x10010008" : "0x20000040" };
        var layout = CanOpenFdPdoLayout.Read(od, 0x1A00, false);
        (layout.Problem == null).Should().Be(valid);
        if (valid)
            layout.FrameBytes.Should().Be(64);
    }

    [Fact]
    public void SuppliedFrame_CannotExceedTheDeviceLimitThroughPadding()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x1042] = new() { DataType = 6, DefaultValue = "32" };
        var test = CanOpenPdoTests.Parse(Cases, CanOpenProtocol.CanOpenFd).Single();
        var unpadded = test with { Frame = test.Frame.Take(10).ToArray() };
        var invalid = CanOpenPdoTests.Run(device, new[] { unpadded }).Single();
        invalid.IsPdoMissing.Should().BeFalse();
        invalid.IsFrameLengthInvalid.Should().BeTrue();
        invalid.Passed.Should().BeFalse();
        var padded = test with { Frame = test.Frame.Concat(new byte[36]).ToArray() };
        var result = CanOpenPdoTests.Run(device, new[] { padded }).Single();
        result.Passed.Should().BeFalse();
        result.IsPdoMissing.Should().BeFalse();
        result.IsFrameTooLong.Should().BeTrue();
        CanOpenPdoTests.Run(device, new[] { test }).Single().Passed.Should().BeTrue();
    }

    [Fact]
    public void Layout_ReportsMissingRecordsTargetsAndInvalidPayloads()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        CanOpenFdPdoLayout.Read(od, 0x1600, true).Problem.Should().Contain("record");
        od.Objects[0x1042] = new() { DataType = 6, DefaultValue = "20" };
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).Problem.Should().Contain("1042h");
        od.Objects.Remove(0x1042);
        od.Objects.Remove(0x2001);
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).InvalidEntry.Should().Be(2);
        od.Objects[0x1A00].SubObjects.Remove(1);
        CanOpenFdPdoLayout.Read(od, 0x1A00, true).InvalidEntry.Should().Be(1);
    }

    [Fact]
    public void BlankOverridesUseDefaultsAndBareHexPrefixesAreRejected()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var od = device.ObjectDictionary;
        od.Objects[0x1A00].SubObjects[1].ParameterValue = " ";
        od.Objects[0x1042] = new() { DataType = 6, ParameterValue = "", DefaultValue = "32" };
        od.Objects[0x2001].SubObjects[255] = new() { DataType = 7 };
        var cases = CanOpenPdoTests.Parse(Cases, CanOpenProtocol.CanOpenFd);
        CanOpenPdoTests.Run(device, cases).Single().Passed.Should().BeTrue();
        const string frame = "2A 00 00 00 00 00 00 00 34 12 AA 55";
        Assert.Throws<FormatException>(() => CanOpenPdoTests.Parse(Cases.Replace(frame, "0x"), CanOpenProtocol.CanOpenFd));
        CanOpenPdoTests.Parse(Cases.Replace(frame, ""), CanOpenProtocol.CanOpenFd).Single().Frame.Should().BeEmpty();
    }

    [Fact]
    public void Dummies_RequireReceiveDirectionAndFixedWidths()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var mapping = od.Objects[0x1600] = od.Objects[0x1A00];
        mapping.SubObjects[0].DefaultValue = "1";
        mapping.SubObjects[1].DefaultValue = "0x00050008";
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Problem.Should().BeNull();
        CanOpenFdPdoLayout.Read(od, 0x1A00, false).Problem.Should().NotBeNull();
        od.DummyUsage[5] = false;
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Problem.Should().Contain("dummyUsage");
        od.DummyUsage[5] = true;
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Problem.Should().BeNull();
        mapping.SubObjects[1].DefaultValue = "0x00080020";
        CanOpenFdPdoLayout.Read(od, 0x1600, false).Problem.Should().NotBeNull();
        mapping.SubObjects[1].DefaultValue = "0x20000040";
        od.Objects[0x2000].DataType = CanOpenDataType.Domain;
        CanOpenFdPdoLayout.Read(od, 0x1A00, false).Problem.Should().NotBeNull();
    }
}
