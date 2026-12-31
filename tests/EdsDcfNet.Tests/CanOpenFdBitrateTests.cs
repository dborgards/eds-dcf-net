namespace EdsDcfNet.Tests;

using EdsDcfNet.Compatibility;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using static CanOpenFdReaderTests;

public class CanOpenFdBitrateTests
{
    [Fact]
    public void Compare_LeadingZerosInFdIntegersAreDecimal()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var old = before.ObjectDictionary.Objects[0x1017];
        var current = after.ObjectDictionary.Objects[0x1017];
        old.DefaultValue = "010";
        current.DefaultValue = "8";
        CanOpenCompatibility.Compare(before, after).Should().Contain(f =>
            f.Index == 0x1017 && f.Rule == CompatibilityRules.CommunicationSettingChanged);
        current.DefaultValue = "10";
        old.LowLimit = "0002";
        current.LowLimit = "2";
        old.HighLimit = "0300";
        current.HighLimit = "300";
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();

        node.ObjectDictionary.Objects[0x1017].ParameterValue = "0250";
        current.HighLimit = "200";
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f =>
            f.Index == 0x1017 && f.Rule == CompatibilityRules.ConfiguredValueNotAllowed);

        node.ObjectDictionary.Objects[0x1017].ParameterValue = "150";
        current.HighLimit = "0200";
        CanOpenCompatibility.CompareFor(before, after, node).Should().NotContain(f =>
            f.Index == 0x1017 && f.Rule == CompatibilityRules.ConfiguredValueNotAllowed);

        old.DataType = current.DataType = CanOpenDataType.Integer16;
        old.DefaultValue = "-010";
        current.DefaultValue = "-10";
        CanOpenCompatibility.Compare(before, after).Should().NotContain(f => f.Attribute == "DefaultValue");
        old.DataType = current.DataType = CanOpenDataType.VisibleString;
        CanOpenCompatibility.Compare(before, after).Should().Contain(f => f.Attribute == "DefaultValue");
        old.DataType = current.DataType = null;
        CanOpenCompatibility.Compare(before, after).Should().Contain(f => f.Attribute == "DefaultValue");
    }

    [Fact]
    public void CompareFor_UsesDecimalFdCommunicationAndMappingEntries()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var objects = before.ObjectDictionary.Objects;
        objects[0x1800].SubObjects[1].DefaultValue = "0391";
        after.ObjectDictionary.Objects[0x1800].SubObjects[1].DefaultValue = "0x187";
        objects[0x1A00].SubObjects[0].DefaultValue = "002";
        objects[0x1A00].SubObjects[2].DefaultValue = "0536936464";
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();
        node.ObjectDictionary.Objects[0x1800].SubObjects[1].ParameterValue = "0391";
        after.ObjectDictionary.Objects[0x2001].FdAccess = new(UsdoAccess.None, ProcessDataAccess.None);
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f =>
            f.Index == 0x2001 && f.Rule == CompatibilityRules.FrameBroken);
    }

    [Theory]
    [InlineData("TransportLayers")]
    [InlineData("PhysicalLayer")]
    [InlineData("Bitrates")]
    public void MissingTransportDetails_DoNotInventABitrate(string tag)
    {
        var xml = Probe.Replace("<" + tag + ">", "<Other>").Replace("</" + tag + ">", "</Other>")
            .Replace("nodeName=\"Counter\"", "").Replace("networkName=\"Lab\"", "");
        var node = CanOpenFile.Xdc.ReadString(xml);
        node.DeviceInfo.Fd!.Bitrates.Should().BeEmpty();
        node.DeviceCommissioning.NodeName.Should().BeEmpty();
        node.DeviceCommissioning.NetworkName.Should().BeEmpty();
    }

    [Fact]
    public void UnknownSelection_AndChangedClockDoNotConcealLossOfCapability()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description.Replace("baseClock=\"40\"", "baseClock=\"80\""));
        var node = CanOpenFile.Xdc.ReadString(Probe);
        node.DeviceCommissioning.FdBitrateIndex = 99;
        var changes = CanOpenCompatibility.CompareFor(before, after, node);
        changes.Should().Contain(f => f.Attribute == "FdBitrate_21" && f.Rule == CompatibilityRules.FeatureLost);
        CanOpenFdBitrate.Matches("invalid", 0).Should().BeFalse();
        before.DeviceInfo.Fd = null;
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f => f.Attribute == "Protocol");
    }

    [Fact]
    public void OptionalServiceRights_AreComparedOnScalarsWithStructure()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var old = before.ObjectDictionary.Objects[0x2001];
        var current = after.ObjectDictionary.Objects[0x2001];
        old.SubObjects[0xFF] = new() { DataType = 7, SubIndex = 0xFF };
        current.SubObjects[0xFF] = new() { DataType = 7, SubIndex = 0xFF };
        old.FdAccess = new(null, ProcessDataAccess.Both);
        current.FdAccess = new(UsdoAccess.None, ProcessDataAccess.Receive);
        var changes = CanOpenCompatibility.CompareFor(before, after, node);
        changes.Should().Contain(f => f.Rule == CompatibilityRules.FrameBroken);
        CanOpenCompatibility.Compare(after, before).Should().Contain(f =>
            f.Attribute == "accessUSDO" && f.Rule == CompatibilityRules.NoEffect);
        old.FdAccess = new(UsdoAccess.WriteOnly, ProcessDataAccess.Both);
        current.FdAccess = new(null, null);
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f =>
            f.Attribute == "accessUSDO" && f.Rule != CompatibilityRules.FrameBroken);
        current.FdAccess = null;
        current.ObjectType = CanOpenObjectType.Record;
        CanOpenCompatibility.Compare(before, after).Should().Contain(f => f.Rule == CompatibilityRules.ObjectTypeChanged);
    }

    [Fact]
    public void Compare_DetectsIndependentAccessLossAndConfiguredLimits()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var objects = after.ObjectDictionary.Objects;
        // The optional structure entry must not hide a scalar's value or access.
        foreach (var dictionary in new[] { before.ObjectDictionary, after.ObjectDictionary, node.ObjectDictionary })
            foreach (ushort index in new ushort[] { 0x1017, 0x2001 })
                dictionary.Objects[index].SubObjects[0xFF] = new() { SubIndex = 0xFF, DataType = 7 };
        objects[0x1017].HighLimit = "100";
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f =>
            f.Index == 0x1017 && f.Rule == CompatibilityRules.ConfiguredValueNotAllowed);
        objects[0x1017].FdAccess = new(UsdoAccess.None, ProcessDataAccess.None);
        objects[0x2001].FdAccess = new(UsdoAccess.None, ProcessDataAccess.None);
        var changes = CanOpenCompatibility.Compare(before, after);
        changes.Should().Contain(f => f.Index == 0x1017 && f.Rule == CompatibilityRules.ReadLost);
        changes.Should().Contain(f => f.Index == 0x1017 && f.Rule == CompatibilityRules.WriteLost);
        changes.Should().Contain(f => f.Index == 0x2001 && f.Rule == CompatibilityRules.MappingLost);
        CanOpenCompatibility.CompareFor(before, after, node).Should().Contain(f =>
            f.Index == 0x2001 && f.Rule == CompatibilityRules.FrameBroken);
        CanOpenCompatibility.Compare(after, before).Should().Contain(f => f.Rule == CompatibilityRules.AccessExtended);
    }

    [Fact]
    public void NumericLabelWinsOverAnAliasedVendorIndex()
    {
        var before = CanOpenFile.Xdd.ReadString(Description.Replace("bitratesIndex=\"21\"", "bitratesIndex=\"1E\""));
        var after = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe.Replace("actualBitrates=\"21\"", "actualBitrates=\"30\""));
        CanOpenCompatibility.CompareFor(before, after, node).Single(f => f.Attribute == "FdBitrate_1E")
            .Rule.Should().Be(CompatibilityRules.NotUsedByNode);
    }

    [Fact]
    public void Read_SeparatesPairClockAndSelection()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe.Replace("master=\"false\"", "master=\"true\" nodeRefd=\"N\" networkRefd=\"L\""));
        var fd = model.DeviceInfo.Fd!;
        fd.Bitrates.Select(r => r.Index).Should().Equal("21", "22", "30", "31");
        fd.Bitrates.Should().OnlyContain(r => r.BaseClock == 40);
        fd.Bitrates.Select(r => r.BaseRates!.Value).Should().Equal((500, 2000), (500, 4000), (250, 1000), (250, 2000));
        var c = model.DeviceCommissioning;
        c.FdBitrateIndex.Should().Be(21);
        c.NodeId.Should().Be(7);
        c.NetNumber.Should().Be(1);
        c.NodeRefd.Should().Be("N");
        c.NetRefd.Should().Be("L");
        c.CANopenManager.Should().BeTrue();
        ModelCloner.CloneDeviceInfo(model.DeviceInfo).Fd!.Bitrates.Clear();
        fd.Bitrates.Should().HaveCount(4);
    }

    [Fact]
    public void UnknownAndAbsentCodes_DoNotFallBack()
    {
        var doc = Probe.Replace("bitratesIndex=\"21\"", "bitratesIndex=\"FE\" bitratesIndexInfo=\"custom\"");
        var rate = CanOpenFile.Xdc.ReadString(doc).DeviceInfo.Fd!.Bitrates[0];
        rate.BaseRates.Should().BeNull();
        rate.Info.Should().Be("custom");
        CanOpenFile.Xdc.ReadString(doc).DeviceCommissioning.FdBitrateIndex.Should().Be(21);
        CanOpenFile.Xdc.ReadString(doc.Replace("actualBitrates=\"21\"", "")).DeviceCommissioning.FdBitrateIndex.Should().BeNull();
    }

    [Fact]
    public void CompareFor_MatchesVendorCodeAndIgnoresDescriptiveText()
    {
        var before = CanOpenFile.Xdd.ReadString(Description.Replace("bitratesIndex=\"21\"", "bitratesIndex=\"FE\""));
        var after = CanOpenFile.Xdd.ReadString(Description.Replace("bitratesIndex=\"21\"", "bitratesIndex=\"FE\" bitratesIndexInfo=\"info\""));
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();
        after.DeviceInfo.Fd!.Bitrates.RemoveAt(0);
        var node = CanOpenFile.Xdc.ReadString(Probe.Replace("actualBitrates=\"21\"", "actualBitrates=\"254\""));
        CanOpenCompatibility.CompareFor(before, after, node).Single(x => x.Attribute == "FdBitrate_FE")
            .Rule.Should().Be(CompatibilityRules.FeatureLost);
    }

    [Fact]
    public void UncommissionedDevice_CanGainAPairWithoutSelectingIt()
    {
        var before = CanOpenFile.Xdc.ReadString(Description);
        before.DeviceCommissioning.FdBitrateIndex.Should().BeNull();
        var after = CanOpenFile.Xdc.ReadString(Description);
        after.DeviceInfo.Fd!.Bitrates.Add(new("FE", 40));
        CanOpenCompatibility.Compare(before, after).Should().Contain(x =>
            x.Attribute == "FdBitrate_FE" && x.Rule == CompatibilityRules.FeatureGained);
    }

    [Fact]
    public void CompareFor_RecognizesRemovalOfSelectedPair()
    {
        var after = CanOpenFile.Xdd.ReadString(Description);
        after.DeviceInfo.Fd!.Bitrates.RemoveRange(0, 2);
        var changes = CanOpenCompatibility.CompareFor(CanOpenFile.Xdd.ReadString(Description), after, CanOpenFile.Xdc.ReadString(Probe));
        changes.Single(x => x.Attribute == "FdBitrate_21").Rule.Should().Be(CompatibilityRules.FeatureLost);
        changes.Single(x => x.Attribute == "FdBitrate_22").Rule.Should().Be(CompatibilityRules.NotUsedByNode);
    }
}
