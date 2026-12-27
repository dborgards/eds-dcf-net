namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;

public sealed class ConfiguredNetworkNodeTests
{
    [Fact]
    public void From_NullConfiguration_Throws()
    {
        Assert.Throws<ArgumentNullException>("configuration", () => ConfiguredNetworkNode.From(null!));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(128, false)]
    [InlineData(255, false)]
    [InlineData(1, true)]
    public void From_InvalidOrAssumedNodeId_RejectsNode(byte id, bool assumed)
    {
        var file = new DeviceConfigurationFile();
        file.DeviceCommissioning.NodeId = id;
        file.DeviceCommissioning.IsNodeIdAssumed = assumed;
        ConfiguredNetworkNode.From(file).Should().BeNull();
    }

    [Fact]
    public void From_ExplicitSettings_ReplaceAssumptionsAndOriginalXdcNumber()
    {
        var file = new DeviceConfigurationFile();
        var dc = file.DeviceCommissioning;
        dc.NodeId = 127;
        dc.NodeName = "Drive";
        dc.NetworkNumberLexical = "18446744073709551615";
        dc.Baudrate = 250;
        dc.IsBaudrateAssumed = true;
        var original = ConfiguredNetworkNode.From(file)!;
        original.NodeId.Should().Be(127);
        original.NodeName.Should().Be("Drive");
        original.BitRate.Should().BeNull();
        original.NetNumber.Should().Be(ulong.MaxValue);

        dc.NetNumber = 12;
        dc.Baudrate = 500;
        var updated = ConfiguredNetworkNode.From(file)!;
        updated.NetNumber.Should().Be(12);
        updated.BitRate.Should().Be(500);
        dc.Baudrate = 0;
        ConfiguredNetworkNode.From(file)!.BitRate.Should().BeNull();
    }

    [Fact]
    public void From_CommunicationObjects_ResolvesDefaultsAndOverridesInIndexOrder()
    {
        var file = new DeviceConfigurationFile();
        file.DeviceCommissioning.NodeId = 5;
        var objects = file.ObjectDictionary.Objects;
        objects[0x1800] = new CanOpenObject { Index = 0x1800 };
        objects[0x1800].SubObjects[1] = new CanOpenSubObject { DefaultValue = "0x185", ParameterValue = "0x3FFFFFFF" };
        objects[0x1200] = new CanOpenObject { Index = 0x1200 };
        objects[0x1200].SubObjects[2] = new CanOpenSubObject { DefaultValue = "$NODEID+0x580" };
        objects[0x1014] = new CanOpenObject { Index = 0x1014, DefaultValue = "$NODEID+0x80" };
        objects[0x1005] = new CanOpenObject { Index = 0x1005, DefaultValue = "0x80", ParameterValue = "0x40000080" };

        var node = ConfiguredNetworkNode.From(file)!;
        node.NetNumber.Should().Be(0);
        node.Producers.Should().Equal(
            new ConfiguredProducer(0x1005, 0, 0x80, false),
            new ConfiguredProducer(0x1014, 0, 0x85, false),
            new ConfiguredProducer(0x1200, 2, 0x585, false),
            new ConfiguredProducer(0x1800, 1, 0x1FFFFFFF, true));
    }

    [Theory]
    [InlineData(0x1400, "0x185")]
    [InlineData(0x1800, "0x80000185")]
    [InlineData(0x1800, "0x800")]
    [InlineData(0x1800, "bad")]
    [InlineData(0x1800, "")]
    [InlineData(0x1800, "  ")]
    [InlineData(0x1800, null)]
    public void From_ReceiverDisabledOrInvalidPdo_OmitsProducer(ushort index, string? value)
    {
        var file = new DeviceConfigurationFile();
        file.DeviceCommissioning.NodeId = 1;
        var pdo = new CanOpenObject { Index = index };
        file.ObjectDictionary.Objects.Add(index, pdo);
        pdo.SubObjects[1] = new CanOpenSubObject { DefaultValue = value };
        ConfiguredNetworkNode.From(file)!.Producers.Should().BeEmpty();
    }

    [Fact]
    public void From_EmptyValues_OnlyExplicitZeroProducesCanIdZero()
    {
        var file = new DeviceConfigurationFile();
        file.DeviceCommissioning.NodeId = 1;
        var objects = file.ObjectDictionary.Objects;
        objects[0x1014] = new CanOpenObject { Index = 0x1014, ParameterValue = " ", DefaultValue = "" };
        objects[0x1301] = new CanOpenObject { Index = 0x1301 };
        var sub = objects[0x1301].SubObjects;
        sub[1] = new CanOpenSubObject { DefaultValue = "1" };
        sub[5] = new CanOpenSubObject { DefaultValue = " " };
        sub[6] = new CanOpenSubObject { DefaultValue = "0x102", ParameterValue = " " };
        ConfiguredNetworkNode.From(file)!.Producers.Should().Equal(new ConfiguredProducer(0x1301, 6, 0x102, false));

        objects[0x1014].ParameterValue = "0";
        ConfiguredNetworkNode.From(file)!.Producers.Should().Equal(
            new ConfiguredProducer(0x1014, 0, 0, false), new ConfiguredProducer(0x1301, 6, 0x102, false));
    }

    [Theory]
    [InlineData(0x1301)]
    [InlineData(0x1340)]
    public void From_Srdo_OnlyTransmittedValidIdentifiers(ushort index)
    {
        var file = new DeviceConfigurationFile();
        file.DeviceCommissioning.NodeId = 1;
        var srdo = new CanOpenObject { Index = index };
        file.ObjectDictionary.Objects.Add(index, srdo);
        srdo.SubObjects[1] = new CanOpenSubObject { ParameterValue = "1" };
        srdo.SubObjects[5] = new CanOpenSubObject { DefaultValue = "0x101" };
        ConfiguredNetworkNode.From(file)!.Producers.Should().Equal(new ConfiguredProducer(index, 5, 0x101, false));
        srdo.SubObjects[6] = new CanOpenSubObject { DefaultValue = "0x102" };
        ConfiguredNetworkNode.From(file)!.Producers.Should().Equal(
            new ConfiguredProducer(index, 5, 0x101, false), new ConfiguredProducer(index, 6, 0x102, false));

        srdo.SubObjects[6].ParameterValue = "bad";
        srdo.SubObjects[5].ParameterValue = "0x800";
        ConfiguredNetworkNode.From(file)!.Producers.Should().BeEmpty();
        srdo.SubObjects[1].ParameterValue = "2";
        srdo.SubObjects[5].ParameterValue = "0x101";
        ConfiguredNetworkNode.From(file)!.Producers.Should().BeEmpty();
    }
}
