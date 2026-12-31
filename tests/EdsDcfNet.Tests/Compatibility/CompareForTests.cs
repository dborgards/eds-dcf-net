namespace EdsDcfNet.Tests.Compatibility;

using EdsDcfNet.Compatibility;
using EdsDcfNet.Models;

public class CompareForTests
{
    private const string Off = "0x80000181";
    private const string On = "$NODEID+0x180";

    private static ElectronicDataSheet Device(params CanOpenObject[] objects)
    {
        var eds = new ElectronicDataSheet();
        foreach (var entry in objects)
        {
            eds.ObjectDictionary.Objects[entry.Index] = entry;
        }

        return eds;
    }

    private static DeviceConfigurationFile Node(params CanOpenObject[] objects)
    {
        var node = new DeviceConfigurationFile { ObjectDictionary = Device(objects).ObjectDictionary };
        node.DeviceCommissioning.NodeId = 5;
        node.DeviceCommissioning.Baudrate = 250;
        return node;
    }

    private static CanOpenObject Var(ushort index = 0x2000, string? standard = null, string? value = null, Action<CanOpenObject>? change = null)
    {
        var entry = new CanOpenObject
        {
            Index = index,
            ParameterName = "Var",
            DataType = CanOpenDataType.Unsigned16,
            AccessType = AccessType.ReadWrite,
            PdoMappingMode = PdoMappingMode.Optional,
            DefaultValue = standard,
            ParameterValue = value,
        };
        change?.Invoke(entry);
        return entry;
    }

    private static CanOpenObject Record(ushort index, params string[] defaults)
    {
        var entry = new CanOpenObject { Index = index, ParameterName = "Record", ObjectType = CanOpenObjectType.Record };
        for (byte i = 0; i < defaults.Length; i++)
        {
            entry.SubObjects[i] = new CanOpenSubObject
            {
                SubIndex = i,
                ParameterName = "Sub",
                DataType = i == 0 ? CanOpenDataType.Unsigned8 : CanOpenDataType.Unsigned32,
                AccessType = AccessType.ReadWrite,
                PdoMappingMode = PdoMappingMode.Optional,
                DefaultValue = defaults[i],
            };
        }

        return entry;
    }

    // The same record as the configuration has it.
    private static CanOpenObject Values(CanOpenObject record, params string?[] values)
    {
        for (byte i = 0; i < values.Length; i++)
        {
            record.SubObjects[i].ParameterValue = values[i];
        }

        return record;
    }

    private static string[] Rate(ElectronicDataSheet before, ElectronicDataSheet after, DeviceConfigurationFile node)
        => CanOpenCompatibility.CompareFor(before, after, node).Select(f => f.Rule.Id).ToArray();

    // The device with a PDO that carries the object 0x2000, which the change replaces.
    private static string[] RateCarried(ushort mapping, Action<CanOpenObject> change, string cobId = On, string count = "1", ushort distance = 0x200, bool safety = false)
    {
        CanOpenObject[] Frame() => [Record((ushort)(mapping - distance), "2", cobId), Record(mapping, count, "0x20000010")];
        return Rate(
            Device([Var(change: v => v.SrdoMapping = safety), .. Frame()]),
            Device([Var(change: v => { v.SrdoMapping = safety; change(v); }), .. Frame()]),
            Node());
    }

    [Theory]
    [InlineData("1", ProcessDataAccess.Transmit, "CMP035")]
    [InlineData("1", ProcessDataAccess.Receive, "CMP032")]
    [InlineData("2", ProcessDataAccess.Receive, "CMP035")]
    [InlineData("2", ProcessDataAccess.Transmit, "CMP032")]
    public void CanOpenFd_CompareFor_RatesOnlyTheActiveSrdoDirection(string direction, ProcessDataAccess remaining, string rule)
    {
        ElectronicDataSheet Revision(ProcessDataAccess pdo, ProcessDataAccess srdo) =>
            Device(Var(change: v => v.FdAccess = new(UsdoAccess.None, pdo, srdo)),
                Record(0x1301, "2", direction), Record(0x1381, "1", "0x20000010"));

        var before = Revision(ProcessDataAccess.Both, ProcessDataAccess.Both);
        Rate(before, Revision(ProcessDataAccess.None, ProcessDataAccess.Both), Node()).Should().Equal("CMP035");
        Rate(before, Revision(ProcessDataAccess.Both, remaining), Node()).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_NullModel_Throws()
    {
        Throws(() => CanOpenCompatibility.CompareFor(null!, Device(), Node()), "baseline");
        Throws(() => CanOpenCompatibility.CompareFor(Device(), null!, Node()), "candidate");
        Throws(() => CanOpenCompatibility.CompareFor(Device(), Device(), null!), "configuration");

        static void Throws(Action compare, string name) => compare.Should().Throw<ArgumentNullException>().WithParameterName(name);
    }

    [Fact]
    public void CompareFor_ChangesNoModel()
    {
        var before = Device(Var(value: "7"));
        var node = Node(Var(value: "9"));

        CanOpenCompatibility.CompareFor(before, before, node);

        before.ObjectDictionary.Objects[0x2000].ParameterValue.Should().Be("7");
        node.ObjectDictionary.Objects[0x2000].ParameterValue.Should().Be("9");
    }

    [Fact]
    public void CompareFor_HasTheChangesOfTheComparison()
    {
        var before = Device(Var(0x2000, "1"), Var(0x2001), Record(0x2002, "2", "1", "2"));
        var after = Device(Var(0x2000, "2", null, v => v.ParameterName = "New"), Record(0x2002, "1", "3"), Var(0x2003));

        CanOpenCompatibility.CompareFor(before, after, Node(Var(value: "5"))).Select(f => (f.Address, f.Attribute))
            .Should().Equal(CanOpenCompatibility.Compare(before, after).Select(f => (f.Address, f.Attribute)));
    }

    [Theory]
    [InlineData("7", "CMP030")]
    [InlineData(null, "CMP033")]
    [InlineData(" ", "CMP033")]
    public void CompareFor_RemovedObject_BreaksWhoeverSetsIt(string? value, string rule)
        => Rate(Device(Var()), Device(), Node(Var(value: value))).Should().Equal(rule);

    [Fact]
    public void CompareFor_RemovedRecord_BreaksWhoeverSetsASubObject()
    {
        Rate(Device(Record(0x2000, "1", "0")), Device(), Node(Values(Record(0x2000, "1", "0"), null, "3"))).Should().Equal("CMP030");
        Rate(Device(Record(0x2000, "1", "0")), Device(), Node(Record(0x2000, "1", "0"))).Should().Equal("CMP033");
        Rate(Device(Record(0x2000, "2", "0", "0")), Device(Record(0x2000, "1", "0")), Node(Values(Record(0x2000, "2", "0", "0"), null, null, "3")))
            .Should().Equal("CMP033", "CMP030");
    }

    [Fact]
    public void CompareFor_DownloadFile_IsAValue()
    {
        static void Domain(CanOpenObject entry) => (entry.ObjectType, entry.DataType) = (CanOpenObjectType.Domain, CanOpenDataType.Domain);

        Rate(Device(Var(change: Domain)), Device(), Node(Var(change: v => { Domain(v); v.DownloadFile = "a.bin"; }))).Should().Equal("CMP030");
    }

    [Theory]
    [InlineData(CanOpenDataType.VisibleString, " ", "CMP030")]
    [InlineData(CanOpenDataType.UnicodeString, " ", "CMP030")]
    [InlineData(CanOpenDataType.VisibleString, "", "CMP033")]
    [InlineData(CanOpenDataType.Unsigned16, " ", "CMP033")]
    public void CompareFor_SpacesInAString_AreAValue(ushort type, string value, string rule)
    {
        var record = Record(0x2001, "1", "");
        record.SubObjects[1].DataType = type;
        var before = Device(Var(change: v => v.DataType = type), record);

        Rate(before, Device(), Node(Var(value: value), Values(Record(0x2001, "1", ""), null, value))).Should().Equal(rule, rule);
    }

    [Fact]
    public void CompareFor_ValueOfReadOnlyObject_IsNotSet()
    {
        var device = Device(Var(change: v => v.AccessType = AccessType.ReadOnly));

        Rate(device, Device(), Node(Var(value: "7"))).Should().Equal("CMP033");
    }

    [Theory]
    [InlineData((ushort)0x1300, "CMP001")]
    [InlineData((ushort)0x1301, "CMP033")]
    [InlineData((ushort)0x1340, "CMP033")]
    [InlineData((ushort)0x1341, "CMP001")]
    [InlineData((ushort)0x13C1, "CMP001")]
    [InlineData((ushort)0x1400, "CMP033")]
    [InlineData((ushort)0x1BFF, "CMP032")]
    [InlineData((ushort)0x1C00, "CMP001")]
    public void CompareFor_LostObjectNobodyConfigures_DependsOnWhatItIsFor(ushort index, string rule)
        => Rate(Device(Var(index)), Device(), Node()).Should().Equal(rule);

    [Fact]
    public void CompareFor_UnusedSrdoMapping_IsNotNeeded()
        => Rate(Device(Record(0x1301, "1", "0"), Record(0x1381, "0")), Device(), Node()).Should().Equal("CMP033", "CMP033");

    [Fact]
    public void CompareFor_CommunicationObjectNobodyConfigures_StaysAsItIs()
    {
        // A heartbeat producer that is gone matters without any configuration.
        Rate(Device(Var(0x1017)), Device(), Node()).Should().Equal("CMP001");
        Rate(Device(Record(0x1018, "2", "1", "2")), Device(Record(0x1018, "1", "1")), Node()).Should().Equal("CMP001", "CMP001");
    }

    [Theory]
    [InlineData(AccessType.ReadOnly, "7", "CMP030")]
    [InlineData(AccessType.ReadOnly, null, "CMP033")]
    [InlineData(AccessType.WriteOnly, "7", "CMP033")]
    public void CompareFor_LostAccess_BreaksWhoeverNeedsIt(AccessType access, string? value, string rule)
        => Rate(Device(Var(change: v => v.PdoMappingMode = PdoMappingMode.No)), Device(Var(change: v => (v.AccessType, v.PdoMappingMode) = (access, PdoMappingMode.No))), Node(Var(value: value)))
            .Should().Equal(rule);

    [Theory]
    [InlineData(CanOpenDataType.Unsigned32, "7", "CMP030")]
    [InlineData(CanOpenDataType.Integer16, "7", "CMP034")]
    [InlineData(CanOpenDataType.Integer16, "40000", "CMP030")]
    [InlineData(CanOpenDataType.Boolean, "1", "CMP030")]
    [InlineData(CanOpenDataType.Unsigned32, null, "CMP033")]
    public void CompareFor_DataType_KeepsAValueOfTheSameBytes(int type, string? value, string rule)
        => Rate(Device(Var()), Device(Var(change: v => v.DataType = (ushort)type)), Node(Var(value: value))).Should().Equal(rule);

    [Fact]
    public void CompareFor_DataTypeOfRealOrSub_IsCompared()
    {
        Rate(Device(Var(change: v => v.DataType = CanOpenDataType.Real32)), Device(Var(change: v => v.DataType = CanOpenDataType.Unsigned32)), Node(Var(value: "1")))
            .Should().Equal("CMP030");

        var after = Record(0x2000, "1", "0");
        after.SubObjects[1].DataType = CanOpenDataType.Integer32;
        Rate(Device(Record(0x2000, "1", "0")), Device(after), Node(Values(Record(0x2000, "1", "0"), null, "3"))).Should().Equal("CMP034");
    }

    [Fact]
    public void CompareFor_ObjectType_BreaksWhoeverSetsIt()
        => Rate(Device(Var()), Device(Var(change: v => v.ObjectType = CanOpenObjectType.Domain)), Node(Var(value: "7"))).Should().Equal("CMP030");

    [Theory]
    [InlineData("7", "CMP034")]
    [InlineData("0x64", "CMP036")]
    [InlineData(null, "CMP010")]
    public void CompareFor_Default_MattersToWhoeverFollowsIt(string? value, string rule)
        => Rate(Device(Var(standard: "100")), Device(Var(standard: "150")), Node(Var(value: value))).Should().Equal(rule);

    [Theory]
    [InlineData("HighLimit", "1000", "500", "501", "CMP031")]
    [InlineData("HighLimit", "1000", "500", "500", "CMP034")]
    [InlineData("HighLimit", "1000", "500", null, "CMP033")]
    [InlineData("HighLimit", "1000", "500", "abc", "CMP009")]
    [InlineData("HighLimit", "1000", "abc", "5", "CMP034")]
    [InlineData("LowLimit", "0", "10", "9", "CMP031")]
    [InlineData("LowLimit", "0", "10", "10", "CMP034")]
    [InlineData("LowLimit", "0", "$NODEID", "4", "CMP031")]
    [InlineData("LowLimit", "0", "$NODEID", "5", "CMP034")]
    public void CompareFor_Limits_AreThoseForTheValue(string limit, string before, string after, string? value, string rule)
    {
        CanOpenObject With(string text) => Var(change: v => _ = limit == "HighLimit" ? v.HighLimit = text : v.LowLimit = text);

        Rate(Device(With(before)), Device(With(after)), Node(Var(value: value))).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_LimitThatIsNoNumber_StaysToReview()
    {
        static CanOpenObject Text(string limit, string? value = null) => Var(value: value, change: v => (v.DataType, v.HighLimit) = (CanOpenDataType.Real32, limit));

        Rate(Device(Text("9")), Device(Text("x")), Node(Text("9", "1"))).Should().Equal("CMP009");
    }

    [Fact]
    public void CompareFor_LimitsOfAnObjectAPdoWrites_StayToReview()
    {
        CanOpenObject[] frame = [Record(0x1400, "2", On), Record(0x1600, "1", "0x20000010")];
        var before = Device([Var(change: v => v.HighLimit = "1000"), .. frame]);
        var after = Device([Var(change: v => v.HighLimit = "500"), .. frame]);

        Rate(before, after, Node()).Should().Equal("CMP009");
        Rate(before, after, Node(Var(value: "7"))).Should().Equal("CMP009");
    }

    [Theory]
    [InlineData((ushort)0x1600, AccessType.ReadOnly, "CMP032")]
    [InlineData((ushort)0x1600, AccessType.WriteOnly, "CMP033")]
    [InlineData((ushort)0x1A00, AccessType.ReadOnly, "CMP033")]
    [InlineData((ushort)0x1A00, AccessType.WriteOnly, "CMP032")]
    [InlineData((ushort)0x1600, AccessType.ReadWriteInput, "CMP032")]
    [InlineData((ushort)0x1A00, AccessType.ReadWriteInput, "CMP035")]
    [InlineData((ushort)0x1600, AccessType.ReadWriteOutput, "CMP035")]
    [InlineData((ushort)0x1A00, AccessType.ReadWriteOutput, "CMP032")]
    public void CompareFor_AccessOfACarriedObject_CountsInItsDirection(ushort mapping, AccessType access, string rule)
        => RateCarried(mapping, v => v.AccessType = access).Last().Should().Be(rule);

    [Theory]
    [InlineData("1", AccessType.WriteOnly, "CMP032")]
    [InlineData("1", AccessType.ReadOnly, "CMP033")]
    [InlineData("2", AccessType.ReadOnly, "CMP032")]
    [InlineData("2", AccessType.WriteOnly, "CMP033")]
    [InlineData("0", AccessType.WriteOnly, "CMP033")]
    [InlineData("", AccessType.WriteOnly, "CMP032")]
    [InlineData("1", AccessType.ReadWriteOutput, "CMP032")]
    [InlineData("1", AccessType.ReadWriteInput, "CMP035")]
    [InlineData("2", AccessType.ReadWriteOutput, "CMP035")]
    [InlineData("2", AccessType.ReadWriteInput, "CMP032")]
    public void CompareFor_AccessOfAnObjectInAnSrdo_CountsInItsDirection(string direction, AccessType access, string rule)
        => RateCarried(0x1381, v => v.AccessType = access, direction, distance: 0x80).Last().Should().Be(rule);

    [Fact]
    public void CompareFor_SrdoMapping_MattersToAnSrdo()
    {
        RateCarried(0x1381, v => v.SrdoMapping = false, "1", distance: 0x80, safety: true).Should().Equal("CMP032");
        RateCarried(0x1381, v => v.PdoMappingMode = PdoMappingMode.No, "1", distance: 0x80, safety: true).Should().Equal("CMP035");
        RateCarried(0x1A00, v => v.SrdoMapping = false, safety: true).Should().Equal("CMP035");
    }

    [Theory]
    [InlineData(On, "1", "CMP032")]
    [InlineData(Off, "1", "CMP033")]
    [InlineData(On, "0", "CMP033")]
    [InlineData("", "1", "CMP032")]
    [InlineData(On, "", "CMP032")]
    [InlineData(On, "254", "CMP033")]
    [InlineData(On, "255", "CMP032")]
    public void CompareFor_OnlyAFrameInUse_CarriesAnything(string cobId, string count, string rule)
        => RateCarried(0x1A00, v => v.DataType = CanOpenDataType.Integer16, cobId, count).Should().Equal(rule);

    [Fact]
    public void CompareFor_ReceivedMultiplexedPdo_CarriesNothingItMaps()
        => RateCarried(0x1600, v => v.DataType = CanOpenDataType.Integer16, count: "255").Should().Equal("CMP033");

    [Fact]
    public void CompareFor_MappingOfTheConfiguration_CountsInsteadOfTheDefault()
    {
        CanOpenObject[] frame() => [Record(0x1800, "2", On), Record(0x1A00, "1", "0x20000010")];
        var before = Device([Var(), Var(0x2001), .. frame()]);
        var node = Node(Values(Record(0x1A00, "1", "0"), null, "0x20010010"));

        Rate(before, Device([Var(0x2001), .. frame()]), node).Should().Equal("CMP033");
        Rate(before, Device([Var(), .. frame()]), node).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_ObjectInTwoFrames_IsUsedByBoth()
    {
        CanOpenObject[] frames = [Record(0x1400, "1", On), Record(0x1600, "2", "0x20000010", "0"), Record(0x1800, "1", On), Record(0x1A00, "1", "0x20000010")];

        Rate(Device([Var(), .. frames]), Device([Var(change: v => v.AccessType = AccessType.ReadOnly), .. frames]), Node()).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_ParametersOfAFrameInUse_AreNeeded()
    {
        var before = Device(Record(0x1800, "2", On, "255"), Record(0x1A00, "1", "0x10000020", "0"));

        Rate(before, Device(), Node()).Should().Equal("CMP032", "CMP032");
        Rate(before, Device(Record(0x1800, "1", On), Record(0x1A00, "1", "0x10000020")), Node()).Should().Equal("CMP033", "CMP033", "CMP033");
        Rate(Device(Record(0x1800, "1", Off), Record(0x1A00, "1", "0")), Device(), Node()).Should().Equal("CMP033", "CMP033");
        Rate(Device(Record(0x1A00, "1", "0")), Device(), Node()).Should().Equal("CMP032");
        Rate(Device(Record(0x1A00, "1", null!)), Device(), Node()).Should().Equal("CMP032");
    }

    [Theory]
    [InlineData("1", 5, "CMP032")]
    [InlineData("2", 6, "CMP032")]
    [InlineData("1", 4, "CMP033")]
    [InlineData("0", 5, "CMP033")]
    public void CompareFor_AnSrdoInUse_NeedsItsCobIds(string direction, byte lost, string rule)
    {
        CanOpenObject Communication() => Record(0x1301, "6", direction, "25", "20", "254", "0x101", "0x102");
        var without = Communication();
        without.SubObjects.Remove(lost);

        Rate(Device(Communication(), Record(0x1381, "0")), Device(without, Record(0x1381, "0")), Node()).Should().Equal(rule);
    }

    [Theory]
    [InlineData(0x1800, 0x1A00, On, On, "CMP013")]
    [InlineData(0x1800, 0x1A00, Off, Off, "CMP033")]
    [InlineData(0x1400, 0x1600, Off, Off, "CMP033")]
    [InlineData(0x1800, 0x1A00, Off, On, "CMP013")]
    [InlineData(0x1800, 0x1A00, "", "", "CMP013")]
    [InlineData(0x1301, 0x1381, "1", "1", "CMP013")]
    [InlineData(0x1301, 0x1381, "0", "0", "CMP033")]
    public void CompareFor_DefaultMapping_MattersOnlyToAFrameInUse(int communication, int mapping, string first, string second, string rule)
    {
        ElectronicDataSheet With(string use, string entry) => Device(Record((ushort)communication, "1", use), Record((ushort)mapping, "1", entry));

        Rate(With(first, "0x20000010"), With(second, "0x20010010"), Node()).Should().Contain(rule).And.NotContain(rule == "CMP013" ? "CMP033" : "CMP013");
    }

    [Theory]
    [InlineData((ushort)0x1800, (ushort)0x1A00, Off, On, AccessType.WriteOnly, "CMP032")]
    [InlineData((ushort)0x1400, (ushort)0x1600, Off, On, AccessType.ReadOnly, "CMP032")]
    [InlineData((ushort)0x1301, (ushort)0x1381, "0", "1", AccessType.WriteOnly, "CMP032")]
    [InlineData((ushort)0x1301, (ushort)0x1381, "0", "1", AccessType.ReadOnly, "CMP033")]
    public void CompareFor_FrameTheNewRevisionSwitchesOn_NeedsItsObjects(ushort communication, ushort mapping, string first, string second, AccessType access, string rule)
    {
        // Only the new revision maps the object.
        var before = Device(Var(), Record(communication, "1", first), Record(mapping, "1", "0x20010010"));
        var after = Device(Var(change: v => v.AccessType = access), Record(communication, "1", second), Record(mapping, "1", "0x20000010"));

        CanOpenCompatibility.CompareFor(before, after, Node()).Where(f => f.Index == 0x2000 && f.Attribute == "AccessType")
            .Should().ContainSingle().Which.Rule.Id.Should().Be(rule);
    }

    [Fact]
    public void CompareFor_UnusedFrameThatCanNoLongerBeSwitchedOn_StaysUnused()
    {
        var before = Device(Record(0x1800, "1", Off), Record(0x1A00, "1", "0x20000010"));
        var mapping = Record(0x1A00, "1", "0x20010010");

        Rate(before, Device(mapping), Node()).Should().Equal("CMP033", "CMP033");
        Rate(before, Device(Record(0x1800, "0"), mapping), Node()).Should().OnlyContain(id => id == "CMP033");
    }

    [Theory]
    [InlineData("1", "2", null, "CMP032")]
    [InlineData("2", "0", null, "CMP032")]
    [InlineData("0", "1", null, "CMP016")]
    [InlineData("1", "2", "2", "CMP034")]
    public void CompareFor_DirectionOfAnSrdo_MattersToOneInUse(string first, string second, string? value, string rule)
        => Rate(Device(Record(0x1301, "1", first)), Device(Record(0x1301, "1", second)), Node(Values(Record(0x1301, "1", ""), null, value))).Should().Equal(rule);

    [Theory]
    [InlineData((byte)5, "0x185", "CMP036")]
    [InlineData((byte)5, "0x186", "CMP034")]
    [InlineData((byte)0, "0x186", "CMP036")]
    [InlineData((byte)0, "0x200", "CMP034")]
    public void CompareFor_OldDefaultOfANodeThatIsNotStated_CountsForAnyNode(byte nodeId, string value, string rule)
    {
        var node = Node(Values(Record(0x1800, "1", ""), null, value));
        node.DeviceCommissioning.NodeId = nodeId;

        Rate(Device(Record(0x1800, "1", On)), Device(Record(0x1800, "1", "$NODEID+0x280")), node).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_CobIdOfAnSrdo_MattersOnlyIfItIsInUse()
    {
        static ElectronicDataSheet With(string direction, string cobId) => Device(Record(0x1301, "6", direction, "25", "20", "254", cobId, "0x102"));

        Rate(With("1", "0x101"), With("1", "0x103"), Node()).Should().Equal("CMP015");
        Rate(With("0", "0x101"), With("0", "0x103"), Node()).Should().Equal("CMP033");
    }

    [Fact]
    public void CompareFor_DefaultOfACobId_MattersUnlessItIsConfigured()
    {
        var (before, after) = (Device(Record(0x1800, "1", On)), Device(Record(0x1800, "1", "$NODEID+0x280")));

        Rate(before, after, Node()).Should().Equal("CMP015");
        Rate(before, after, Node(Values(Record(0x1800, "1", On), null, "0x1FF"))).Should().Equal("CMP034");
        Rate(before, after, Node(Values(Record(0x1800, "1", On), null, "0x185"))).Should().Equal("CMP036");
    }

    [Theory]
    [InlineData((ushort)250, "CMP020")]
    [InlineData((ushort)500, "CMP035")]
    [InlineData((ushort)0, "CMP020")]
    public void CompareFor_LostBitRate_MattersToTheNodesThatUseIt(ushort bitRate, string rule)
    {
        var before = Device();
        before.DeviceInfo.SupportedBaudRates.BaudRate250 = true;
        var node = Node();
        node.DeviceCommissioning.Baudrate = bitRate;

        Rate(before, Device(), node).Should().Equal(rule);
    }

    [Theory]
    [InlineData("NodeID=5", "CMP020")]
    [InlineData("NodeID=5\nBaudrate=250", "CMP035")]
    [InlineData("NodeID=5\nBaudrate=1000", "CMP035")]
    [InlineData("NodeID=5\nBaudrate=500", "CMP020")]
    [InlineData("NodeID=5\nBaudrate=fast", "CMP020")]
    public void CompareFor_BitRateTheFileDoesNotState_IsNotKnown(string commissioning, string rule)
    {
        var before = Device();
        before.DeviceInfo.SupportedBaudRates.BaudRate500 = true;

        Rate(before, Device(), CanOpenFile.Dcf.ReadString("[DeviceInfo]\nVendorName=V\n[DeviceComissioning]\n" + commissioning + "\n")).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_OtherChangeOfTheDevice_StaysAsItIs()
    {
        var after = Device();
        after.DeviceInfo.VendorNumber = 7;

        Rate(Device(), after, Node()).Should().Equal("CMP011");
    }

    [Theory]
    [InlineData("0x00050008", "CMP032")]
    [InlineData("0x00060010", "CMP035")]
    public void CompareFor_LostDummy_MattersToAMappingWithIt(string entry, string rule)
    {
        CanOpenObject[] frame = [Record(0x1400, "1", On), Record(0x1600, "1", entry)];
        var before = Device(frame);
        before.ObjectDictionary.DummyUsage[5] = true;

        Rate(before, Device(frame), Node()).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_LostMappingOfASubObject_IsReadFromTheSubObject()
    {
        CanOpenObject[] frame = [Record(0x1800, "1", On), Record(0x1A00, "1", "0x20000120")];
        var after = Record(0x2000, "1", "0");
        after.SubObjects[1].PdoMappingMode = PdoMappingMode.Rpdo;

        Rate(Device([Record(0x2000, "1", "0"), .. frame]), Device([after, .. frame]), Node()).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_KindOfAccess_StaysToReview()
        => Rate(Device(Var(change: v => v.AccessType = AccessType.ReadOnly)), Device(Var(change: v => v.AccessType = AccessType.Constant)), Node()).Should().Equal("CMP007");

    [Theory]
    [InlineData(0, "CMP032")]
    [InlineData(1, "CMP033")]
    [InlineData(2, "CMP032")]
    [InlineData(127, "CMP033")]
    public void CompareFor_NodeWithoutNodeId_AccountsForAllFormulaMappedObjects(byte nodeId, string rule)
    {
        CanOpenObject[] Frame() => [Record(0x1800, "1", On), Record(0x1A00, "1", "0x20000010+65536*$NODEID")];
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Device([Var(0x2002), .. Frame()]), Device(Frame()), node).Should().Equal(rule);
    }

    [Theory]
    [InlineData(0, "CMP032")]
    [InlineData(1, "CMP033")]
    [InlineData(2, "CMP032")]
    public void CompareFor_NodeWithoutNodeId_AccountsForFormulaMappingCount(byte nodeId, string rule)
    {
        CanOpenObject[] Frame() => [Record(0x1800, "1", On), Record(0x1A00, "$NODEID", "0x20010010", "0x20020010")];
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Device([Var(0x2002), .. Frame()]), Device(Frame()), node).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_AssumedNodeId_DoesNotRestrictFrameUsage()
    {
        CanOpenObject[] Frame() => [Record(0x1800, "1", On), Record(0x1A00, "1", "0x20000010+65536*$NODEID")];
        var node = Node();
        node.DeviceCommissioning.NodeId = 1;
        node.DeviceCommissioning.IsNodeIdAssumed = true;
        Rate(Device([Var(0x207F), .. Frame()]), Device(Frame()), node).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_AccountsForFrameEnabledByNewRevision()
    {
        var before = Device(Var(0x2002), Record(0x1800, "1", Off), Record(0x1A00, "1", "0x20010010"));
        var after = Device(Record(0x1800, "1", "0x181"), Record(0x1A00, "1", "0x20000010+65536*$NODEID"));
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        CanOpenCompatibility.CompareFor(before, after, node).Single(f => f.Index == 0x2002).Rule.Id.Should().Be("CMP032");
    }

    [Theory]
    [InlineData(0, "CMP032")]
    [InlineData(1, "CMP033")]
    [InlineData(2, "CMP032")]
    public void CompareFor_NodeWithoutNodeId_AccountsForSrdoDirection(byte nodeId, string rule)
    {
        CanOpenObject[] Frame() => [Record(0x1301, "1", "$NODEID"), Record(0x1381, "1", "0x20000010")];
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Device([Var(), .. Frame()]), Device([Var(change: v => v.AccessType = AccessType.ReadOnly), .. Frame()]), node).Last().Should().Be(rule);
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_AccountsForSrdoDirectionChange()
    {
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device(Record(0x1301, "1", "1")), Device(Record(0x1301, "1", "$NODEID")), node).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_LiteralDisabledFrameStaysUnused()
    {
        CanOpenObject[] Frame() => [Record(0x1800, "1", Off), Record(0x1A00, "1", "0x20000010")];
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device([Var(), .. Frame()]), Device(Frame()), node).Should().Equal("CMP033");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_DoesNotCombineDifferentNodes()
    {
        // Only node 1 maps 2002h in entry 2, but its count is one. At every
        // node whose count includes entry 2, the entry maps a different object.
        CanOpenObject[] Frame() => [Record(0x1800, "1", On), Record(0x1A00, "$NODEID", "0x20010010", "0x20010010+65536*$NODEID")];
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device([Var(0x2002), .. Frame()]), Device(Frame()), node).Should().Equal("CMP033");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_UsesConfiguredMappingFormula()
    {
        CanOpenObject[] Frame() => [Record(0x1800, "1", "0x181"), Record(0x1A00, "1", "0x20010010")];
        var node = Node(Values(Record(0x1A00, "1", ""), null, "0x20000010+65536*$NODEID"));
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device([Var(0x2002), .. Frame()]), Device(Frame()), node).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_MissingCommunicationStillCountsMappedObject()
    {
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device(Var(), Record(0x1A00, "1", "0x20000010")), Device(Record(0x1A00, "1", "0x20000010")), node).Should().Equal("CMP032");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_IgnoresFormulaOutsideCommunicationCobId()
    {
        CanOpenObject[] Frame() => [Record(0x1800, "$NODEID"), Record(0x1A00, "1", "0x20000010")];
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Device([Var(), .. Frame()]), Device(Frame()), node).Should().Equal("CMP032");
    }

    [Theory]
    [InlineData(0, "CMP032")]
    [InlineData(1, "CMP033")]
    [InlineData(2, "CMP032")]
    public void CompareFor_NodeWithoutNodeId_AccountsForSrdoDisabledOnlyAtFirstNode(byte nodeId, string rule)
    {
        CanOpenObject[] Frame() => [Record(0x1301, "1", "$NODEID-1"), Record(0x1381, "1", "0x20000010")];
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Device([Var(), .. Frame()]), Device(Frame()), node).Should().Equal(rule);
    }

    [Theory]
    [InlineData(0, "CMP013")]
    [InlineData(1, "CMP026")]
    [InlineData(2, "CMP013")]
    [InlineData(127, "CMP013")]
    public void CompareFor_ChangedMappingEntryWithFormulaCount_UsesEveryPossibleNode(byte nodeId, string rule)
    {
        ElectronicDataSheet Frame(string second) => Device(Record(0x1800, "1", On),
            Record(0x1A00, "$NODEID", "0x20010010", second));
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Frame("0x20020010"), Frame("0x20030010"), node).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_AssumedNodeId_ChangedMappingEntryIsNotUnused()
    {
        ElectronicDataSheet Frame(string second) => Device(Record(0x1800, "1", On),
            Record(0x1A00, "$NODEID", "0x20010010", second));
        var node = Node();
        node.DeviceCommissioning.NodeId = 1;
        node.DeviceCommissioning.IsNodeIdAssumed = true;
        Rate(Frame("0x20020010"), Frame("0x20030010"), node).Should().Equal("CMP013");
    }

    [Fact]
    public void CompareFor_ChangedMappingEntryOnDisabledFrame_StaysUnusedByNode()
    {
        ElectronicDataSheet Frame(string second) => Device(Record(0x1800, "1", Off),
            Record(0x1A00, "$NODEID", "0x20010010", second));
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Frame("0x20020010"), Frame("0x20030010"), node).Should().Equal("CMP033");
    }

    [Theory]
    [InlineData(0, "CMP033")]
    [InlineData(1, "CMP026")]
    [InlineData(2, "CMP033")]
    [InlineData(127, "CMP033")]
    public void CompareFor_MappingChangeAndFrameActivity_MustReferToSameNode(byte nodeId, string rule)
    {
        // Only node 1 has bit 31 clear; its mapping count is 1. Entry 2 differs
        // for nodes 2..127, but their PDO is disabled.
        ElectronicDataSheet Frame(string second) => Device(Record(0x1800, "1", "$NODEID+0x7FFFFFFE"),
            Record(0x1A00, "$NODEID", "0x20010010", second));
        var node = Node();
        node.DeviceCommissioning.NodeId = nodeId;
        Rate(Frame("0x20020010"), Frame("0x20030010"), node).Should().Equal(rule);
    }

    [Fact]
    public void CompareFor_ActiveNodeGrowth_OverridesInactiveNodeLayoutChange()
    {
        // The only active node grows its transmit mapping. Nodes outside
        // the supported mapping-count range are inactive, so do not break it.
        ElectronicDataSheet Frame(string count) => Device(Record(0x1800, "1", "$NODEID+0x7FFFFFFE"),
            Record(0x1A00, count, "0x20010010", "0x20020010"));
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Frame("1"), Frame("$NODEID+1"), node).Should().Equal("CMP014");
    }

    [Fact]
    public void CompareFor_CommunicationFormulaAlone_CannotHideActiveMappingChange()
    {
        ElectronicDataSheet Frame(string entry) => Device(Record(0x1301, "1", "$NODEID-1"),
            Record(0x1381, "1", entry));
        var node = Node();
        node.DeviceCommissioning.NodeId = 0;
        Rate(Frame("0x20010010"), Frame("0x20020010"), node).Should().Equal("CMP013");
    }

    [Fact]
    public void CompareFor_NodeWithoutNodeId_TakesFormulasForAll()
    {
        var node = Node(Var(value: "$NODEID+1"));
        node.DeviceCommissioning.NodeId = 0;

        Rate(Device(Var(standard: "$NODEID+1")), Device(Var(standard: "$NODEID+2")), node).Should().Equal("CMP036");
    }
}
