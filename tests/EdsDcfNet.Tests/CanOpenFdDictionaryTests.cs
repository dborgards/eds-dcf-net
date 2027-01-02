namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdDictionaryTests
{
    private static string Element(byte sub, ushort type, string? value = null, string? actual = null)
    {
        var initial = value == null ? "" : $" defaultValue='{value}'";
        var configured = actual == null ? "" : $" actualValue='{actual}'";
        return $"<CANopenFDDataElement subIndex='{sub:X2}' name='Entry' dataType='{type:X4}' " +
            $"modification='false' accessUSDO='ro' accessPDO='no'{initial}{configured}/>";
    }

    private static string Item(byte code, ushort type, string entries, ushort index = 0x2002) =>
        $"<CANopenFDDataObject index='{index:X4}' name='Extra' objectType='{code}' dataType='{type:X4}'>" +
        entries + "</CANopenFDDataObject>";

    private static string Insert(string source, string extra) =>
        source.Replace("</CANopenFDObjectList>", extra + "</CANopenFDObjectList>");

    private static void Reject(string extra, string code, string path)
    {
        var xdc = Insert(Probe, extra);
        var xdd = Insert(Description, extra);
        var model = CanOpenFile.Xdc.ReadString(xdc);
        CanOpenFile.Validate(model).Should().ContainSingle(i =>
            i.Code == code && i.Path == path && i.Severity == ValidationSeverity.Error);
        foreach (var result in new[] { CanOpenFile.Xdc.ExportStrictString(xdc, "Probe.xdc"),
                     CanOpenFile.Xdd.ExportStrictString(xdd, "1234ABCD_Probe.xdd") })
        {
            result.Xml.Should().BeNull();
            result.Blockers.Should().ContainSingle(b => b.Code == code && b.Path == path);
        }
    }

    private static void Accept(string extra)
    {
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, extra));
        CanOpenFile.Validate(model).Should().BeEmpty();
        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml, new() { StrictParsing = true })).Should().BeEmpty();
        CanOpenFile.Xdd.ExportStrictString(Insert(Description, extra), "1234ABCD_Probe.xdd").Blockers.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0x0E)]
    [InlineData(0x17)]
    [InlineData(0x1C)]
    [InlineData(0x1F)]
    [InlineData(0x22)]
    [InlineData(0x27)]
    [InlineData(0x3F)]
    public void ReservedCodes_AreInvalidAsIndicesAndTypes(ushort code)
    {
        Reject(Item(5, 7, Element(0, 7), code), FdReserved, $"0x{code:X4}");
        Reject(Item(7, code, Element(0, code)), FdReserved, "0x2002");
        Reject(Item(9, 0x40, Element(0, 5, "1") + Element(1, code)), FdReserved, "0x2002:01");
    }

    [Fact]
    public void NeighbouringSimpleAndImplementationTypes_RemainAvailable()
    {
        foreach (var type in new ushort[] { 0x0D, 0x10, 0x16, 0x18, 0x1B, 0x60 })
            Accept(Item(7, type, Element(0, type)));
        Accept(Item(9, 0x40, Element(0, 5, "1") + Element(1, 7)));
    }

    [Theory]
    [InlineData(6, 6)]
    [InlineData(8, 5)]
    [InlineData(9, 0x40)]
    public void Composites_RequireUnsigned8CountAndHighestImplementedMember(byte code, ushort type)
    {
        var member = Element(4, code == 6 ? (ushort)6 : (ushort)5, "5");
        ushort address = code == 6 ? (ushort)0x0040 : (ushort)0x2002;
        var path = $"0x{address:X4}:00";
        Reject(Item(code, type, member, address), FdMandatory, path);
        Reject(Item(code, type, Element(0, 6, "4") + member, address), FdType, path);
        Reject(Item(code, type, Element(0, 5, "3") + member, address), FdValue, path);
        Reject(Item(code, type, Element(0, 5, "5") + member, address), FdValue, path);
    }

    [Fact]
    public void GenericArray_UsesDeclaredMemberTypeAndIgnoresStructureWord()
    {
        Reject(Item(8, 5, Element(0, 5, "1") + Element(1, 6)), FdType, "0x2002:01");
        Accept(Item(8, 5, Element(0, 5, "254") + Element(254, 5) + Element(255, 7, "0x508")));
        Accept(Item(9, 0x40, Element(0, 5, "4") + Element(1, 5) + Element(4, 6)));
        Accept(Item(8, 5, Element(0, 5, "0")));
        Accept(Item(8, 5, Element(0, 5) + Element(1, 5)));
    }

    [Theory]
    [InlineData("2", "1")]
    [InlineData("1", "2")]
    public void GenericArray_ChecksFactoryAndConfiguredHighest(string initial, string actual)
    {
        var xml = Insert(Probe, Item(8, 5, Element(0, 5, initial, actual) + Element(1, 5)));
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml)).Should()
            .ContainSingle(i => i.Code == FdValue && i.Path == "0x2002:00");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0x191")]
    public void MailboxException_UsesTheSelectedProfileForImplementedSlots(string declaration)
    {
        var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc"))
            .Replace("0x000001CF", declaration);
        var gateway = CanOpenFile.Xdc.ReadString(xml);
        var options = new CanOpenValidationOptions { FdProfileOverride = 463 };
        CanOpenFile.Validate(gateway).Should().Contain(i => i.Code == FdType && i.Path == "0x6100:01");
        CanOpenFile.Validate(gateway, options).Should().BeEmpty();

        var device = gateway.ObjectDictionary.Objects[0x1000].SubObjects[1];
        device.DefaultValue = null;
        device.ParameterValue = declaration;
        CanOpenFile.Validate(gateway, options).Should().NotContain(i => i.Code == FdType);
        device.DefaultValue = "463";
        device.ParameterValue = null;
        CanOpenFile.Validate(gateway, new() { FdProfileOverride = 401 }).Should()
            .Contain(i => i.Code == FdType && i.Path == "0x6100:01");
    }

    [Fact]
    public void MailboxException_OverrideCannotCreateASlot()
    {
        var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc"));
        var second = Item(8, 0xC3, Element(0, 5, "1") + Element(1, 10), 0x6900);
        var gateway = CanOpenFile.Xdc.ReadString(Insert(xml, second));
        var options = new CanOpenValidationOptions { FdProfileOverride = 463 };
        var slots = gateway.ObjectDictionary.Objects[0x1000].SubObjects;
        void ExpectOrdinaryArray() => CanOpenFile.Validate(gateway, options).Should()
            .Contain(i => i.Code == FdType && i.Path == "0x6900:01");
        ExpectOrdinaryArray();
        slots[2] = new() { SubIndex = 2, DataType = 7, DefaultValue = "1" };
        ExpectOrdinaryArray();
        slots[2].DefaultValue = null;
        ExpectOrdinaryArray();
        slots[2].ParameterValue = "0x191";
        slots[0].ParameterValue = "2";
        CanOpenFile.Validate(gateway, options).Should().NotContain(i => i.Code == FdType && i.Path == "0x6900:01");
    }

    [Fact]
    public void MailboxException_ResolvesRelativeGatewayTypesForApplicableIds()
    {
        var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc"))
            .Replace("0x000001CF", "$NODEID+0x1CE");
        var gateway = CanOpenFile.Xdc.ReadString(xml);
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        gateway.DeviceCommissioning.NodeId = 1;
        CanOpenFile.Validate(gateway, options).Should().NotContain(i => i.Code == FdType);
        CanOpenFile.Validate(gateway).Should().Contain(i => i.Code == FdType && i.Path == "0x6100:01");
        gateway.DeviceCommissioning.NodeId = 2;
        CanOpenFile.Validate(gateway, options).Should().Contain(i => i.Code == FdType && i.Path == "0x6100:01");
        gateway.ObjectDictionary.Objects[0x1000].SubObjects[1].DefaultValue = "$NODEID+0x150";
        var sheet = CanOpenFdConverter.ToDescription(gateway, "1234ABCD_Gateway.xdd", discardConfiguration: true);
        CanOpenFile.Validate(sheet, options).Should().NotContain(i => i.Code == FdType);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0x20)]
    [InlineData(0x40)]
    [InlineData(0x83)]
    [InlineData(0x260)]
    [InlineData(0xFFFF)]
    public void HeterogeneousMailbox_StillRequiresSimpleMembers(ushort type)
    {
        var gateway = CanOpenFile.Xdc.ReadString(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc")));
        var field = gateway.ObjectDictionary.Objects[0x6100].SubObjects[1];
        field.DataType = type;
        foreach (var compatible in new[] { false, true })
        {
            CanOpenFile.Validate(gateway, new() { FdCompatibility = compatible }).Should()
                .ContainSingle(i => i.Path == "0x6100:01" && i.Code == FdType && i.Severity == ValidationSeverity.Error);
        }
        field.DataType = 0x0E;
        CanOpenFile.Validate(gateway).Should().ContainSingle(i => i.Path == "0x6100:01").Which.Code.Should().Be(FdReserved);
    }

    [Fact]
    public void MailboxException_RequiresBothSlotAddressAndType()
    {
        var fields = Element(0, 5, "1") + Element(1, 10);
        var gateway = CanOpenFile.Xdc.ReadString(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc")));
        CanOpenFile.Validate(gateway).Should().BeEmpty();
        Reject(Item(8, 0x83, fields, 0x61F0), FdType, "0x61F0:01");
        Reject(Item(8, 0xC3, fields, 0x69F0), FdType, "0x69F0:01");
        gateway.ObjectDictionary.Objects[0x1000].SubObjects[1].DefaultValue = null;
        gateway.ObjectDictionary.Objects[0x1000].SubObjects[1].ParameterValue = "463";
        CanOpenFile.Validate(gateway).Should().BeEmpty();
        gateway.ObjectDictionary.Objects.Remove(0x1000);
        CanOpenFile.Validate(gateway).Should().Contain(i => i.Code == FdType && i.Path == "0x6100:01");
        Reject(Item(8, 0x83, fields, 0x69F0), FdType, "0x69F0:01");
        Reject(Item(8, 0x83, fields, 0x61F1), FdType, "0x61F1:01");
        Reject(Item(8, 0x83, fields, 0xA100), FdType, "0xA100:01");
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(2, 5)]
    [InlineData(5, 6)]
    [InlineData(6, 5)]
    [InlineData(7, 0)]
    [InlineData(7, 0x20)]
    [InlineData(7, 0x40)]
    [InlineData(7, 0x80)]
    [InlineData(7, 0x25F)]
    [InlineData(7, 0x260)]
    [InlineData(8, 0x23)]
    [InlineData(9, 0x7F)]
    [InlineData(9, 0xFFFF)]
    public void CodeMustMatchType(byte code, ushort type)
    {
        var entries = Element(0, code is 2 or 5 or 7 ? type : (ushort)5);
        Reject(Item(code, type, entries), FdType, "0x2002");
    }

    [Theory]
    [InlineData(0x20)]
    [InlineData(0x80)]
    [InlineData(0x25F)]
    [InlineData(0x260)]
    [InlineData(0)]
    public void RecordMembers_CannotNestCompositeOrInvalidTypes(ushort type)
        => Reject(Item(9, 0x40, Element(0, 5, "1") + Element(1, type)), FdType, "0x2002:01");

    [Fact]
    public void ProfileTypes_RespectTheLastLogicalSlot()
    {
        Accept(Item(9, 0x25F, Element(0, 5, "1") + Element(1, 0x23F)));
        Accept(Item(7, 0xA0, Element(0, 0xA0)));
        Accept(Item(9, 0x40, Element(0, 5, "1") + Element(1, 15)));
    }

    [Fact]
    public void AnonymousManufacturerRecord_RequiresHistoricalXddForCompatibility()
    {
        var extra = Item(9, 0, Element(0, 5, "1") + Element(1, 6));
        Reject(extra, FdType, "0x2002");
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var xml = Insert(Description, extra);
        var legacy = xml.Replace("0x51500110", "0x51500100");
        var missing = CanOpenFile.Xdd.ReadString(legacy);
        missing.ObjectDictionary.Objects.Remove(0x1030);
        CanOpenFile.Validate(missing, options).Should().Contain(i => i.Code == FdType && i.Path == "0x2002" &&
            i.Severity == ValidationSeverity.Error);
        Reject(Item(9, 0, Element(0, 5, "1") + Element(1, 6), 0x6000), FdType, "0x6000");
        Reject(Item(9, 0, Element(0, 5, "1") + Element(1, 6), 0x40), FdType, "0x0040");
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(legacy), options).Should()
            .ContainSingle(i => i.Code == FdType && i.Path == "0x2002" && i.Severity == ValidationSeverity.Warning);
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(xml), options).Should()
            .ContainSingle(i => i.Code == FdType && i.Severity == ValidationSeverity.Error);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(Insert(Probe, extra)), options).Should()
            .ContainSingle(i => i.Code == FdType && i.Severity == ValidationSeverity.Error);
    }

    [Theory]
    [InlineData("0x01000507")]
    [InlineData("0x80000507")]
    [InlineData("0x00000607")]
    [InlineData("0x00000509")]
    [InlineData("0x00010507")]
    public void StructureWord_ValidatesAllFields(string word)
        => Reject(Item(7, 5, Element(0, 5) + Element(255, 7, word)), FdValue, "0x2002:FF");

    [Fact]
    public void StructureWord_UsesFullTypeAndIsOptional()
    {
        Accept(Item(7, 0x23F, Element(0, 0x23F) + Element(255, 7, "0x00023F07")));
        Accept(Item(9, 0x40, Element(0, 5, "0") + Element(255, 7)));
        Reject(Item(7, 5, Element(0, 5) + Element(255, 6, "0x507")), FdType, "0x2002:FF");
    }

    [Theory]
    [InlineData("0x507", "0x607", "Configured")]
    [InlineData("0x607", "0x507", "Factory")]
    public void StructureWord_ChecksBothValues(string initial, string actual, string source)
    {
        var extra = Item(7, 5, Element(0, 5) + Element(255, 7, initial, actual));
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, extra));
        CanOpenFile.Validate(model).Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x2002:FF")
            .Which.Message.Should().Contain(source);
        var obj = model.ObjectDictionary.Objects[0x2002];
        obj.DataType = null;
        CanOpenFile.Validate(model).Should().NotContain(i => i.Code == FdValue && i.Path == "0x2002:FF");
    }

    [Fact]
    public void StructureWord_NodeRelativeDefaultMustMatchForEveryApplicableNode()
    {
        var extra = Item(7, 5, Element(0, 5) + Element(255, 7, "$NODEID+0x500"));
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(Insert(Probe, extra)), options).Should().BeEmpty();
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(Insert(Description, extra)), options)
            .Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x2002:FF");
    }
}
