namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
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

    [Theory]
    [InlineData(2, "8")]
    [InlineData(8, "32")]
    [InlineData(9, "0")]
    [InlineData(12, "48")]
    [InlineData(15, "0")]
    [InlineData(27, "64")]
    public void DefType_DescribesWidthInBits(ushort index, string width)
    {
        Accept(Item(5, 7, Element(0, 7, width), index));
        Reject(Item(5, 7, Element(0, 7, "9"), index), FdValue, $"0x{index:X4}");
    }

    [Fact]
    public void TypeAreas_RequireAppropriateObjectCodeWidthAndAccess()
    {
        Reject(Item(5, 7, Element(0, 7, "32")), FdType, "0x2002");
        Reject(Item(6, 6, Element(0, 5, "0")), FdType, "0x2002");
        Reject(Item(5, 7, Element(0, 7), 2), FdMandatory, "0x0002");
        Reject(Item(5, 7, Element(0, 7, "8").Replace("false", "true"), 2), FdAttribute, "0x0002");
        Reject(Item(6, 7, Element(0, 5, "1") + Element(1, 7, "5"), 0x40), FdType, "0x0040");
        Reject(Item(6, 6, Element(0, 5, "1") + Element(1, 7, "5"), 0x40), FdType, "0x0040:01");
        Accept(Item(6, 7, Element(0, 5, "1") + Element(1, 7, "5"), 0x80));
    }

    [Fact]
    public void PredefinedStructures_CheckRequiredOptionalAndReservedMembers()
    {
        Reject(Item(6, 6, Element(0, 5) + Element(1, 6, "7"), 0x23), FdMandatory, "0x0023:00");
        var pdo = Element(0, 5, "5") + Element(1, 6, "7") + Element(2, 6, "5") + Element(5, 6, "6");
        Accept(Item(6, 6, pdo + Element(255, 7, "0x606"), 0x20));
        Reject(Item(6, 6, pdo + Element(4, 6, "6"), 0x20), FdReserved, "0x0020:04");
        Reject(Item(6, 6, pdo.Replace(Element(2, 6, "5"), ""), 0x20), FdMandatory, "0x0020:02");
        Reject(Item(6, 6, pdo.Replace(Element(5, 6, "6"), Element(5, 6, "7")), 0x20), FdValue, "0x0020:05");
        Reject(Item(6, 6, Element(0, 5, "1") + Element(1, 6), 0x23), FdMandatory, "0x0023:01");
        Accept(Item(6, 6, Element(0, 5, "64") + Element(1, 6, "7") + Element(2, 6, "7") + Element(64, 6, "7"), 0x21));
        Reject(Item(6, 6, Element(0, 5, "65") + Element(1, 6, "7") + Element(2, 6, "7") + Element(65, 6, "7"), 0x21),
            FdReserved, "0x0021:41");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("14")]
    [InlineData("32")]
    [InlineData("0x260")]
    public void DefStruct_RequiresSimpleTypeReference(string reference)
        => Reject(Item(6, 6, Element(0, 5, "1") + Element(1, 6, reference), 0x40), FdValue, "0x0040:01");

    [Theory]
    [InlineData(0, FdType)]
    [InlineData(0x20, FdType)]
    [InlineData(0x0E, FdReserved)]
    [InlineData(0x22, FdReserved)]
    [InlineData(1, FdReserved)]
    [InlineData(6, FdType)]
    public void Record_InvalidMemberProducesOneDiagnosticEvenWithDescriptor(ushort type, string code)
    {
        var descriptor = Item(6, 6, Element(0, 5, "1") + Element(1, 6, "5"), 0x40);
        var record = Item(9, 0x40, Element(0, 5, "1") + Element(1, type));
        var xml = Insert(Probe, descriptor + record);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var issue = CanOpenFile.Validate(model).Should().ContainSingle().Which;
        issue.Path.Should().Be("0x2002:01");
        issue.Code.Should().Be(code);
        issue.Severity.Should().Be(ValidationSeverity.Error);
        CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc").Blockers.Should()
            .ContainSingle(b => b.Path == "0x2002:01").Which.Code.Should().Be(code);

        // A legacy BOOLEAN warning must not mask a real conflict with UNSIGNED8.
        if (type == 1)
            CanOpenFile.Validate(model, new() { FdCompatibility = true }).Should().ContainSingle(i =>
                i.Code == FdType && i.Path == "0x2002:01" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Record_UsesDescriptorOnlyIfDeclared()
    {
        var record = Item(9, 0x40, Element(0, 5, "1") + Element(1, 5) + Element(255, 7, "0x4009"));
        var count = Element(0, 5, "1");
        Accept(record);
        Accept(record + Item(6, 6, count + Element(1, 6, "5"), 0x40));
        Reject(record + Item(6, 6, count + Element(1, 6, "6"), 0x40), FdType, "0x2002:01");
        Reject(record + Item(6, 6, Element(0, 5, "0"), 0x40), FdType, "0x2002:01");
        var bad = record + Item(6, 6, count + Element(1, 6, "5", "32"), 0x40);
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, bad));
        var issues = CanOpenFile.Validate(model);
        issues.Should().ContainSingle(i => i.Code == FdType && i.Path == "0x2002:01");
        issues.Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x0040:01")
            .Which.Message.Should().Contain("Configured");
        model.ObjectDictionary.Objects[0x40].SubObjects[1].ParameterValue = "5";
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Fact]
    public void LegacyDummies_RequireEmptySelfTypedVariableAndHistoricalEdition()
    {
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var legacy = Description.Replace("0x51500110", "0x51500100");
        var dummy = Item(7, 2, Element(0, 2), 2);
        Reject(dummy, FdType, "0x0002");
        void Check(string xml, string extra, ValidationSeverity expected) =>
            CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(Insert(xml, extra)), options).Should()
                .ContainSingle(i => i.Code == FdType && i.Severity == expected);
        Check(legacy, dummy, ValidationSeverity.Warning);
        Check(Description, dummy, ValidationSeverity.Error);
        Check(legacy, Item(7, 3, Element(0, 3), 2), ValidationSeverity.Error);
        Check(legacy, Item(7, 2, Element(0, 2, "1"), 2), ValidationSeverity.Error);
        Check(legacy, Item(7, 8, Element(0, 8), 8), ValidationSeverity.Error);
        Check(legacy, Item(8, 2, Element(0, 5, "0"), 2), ValidationSeverity.Error);
    }

    [Fact]
    public void DefType_ValidatesAccessAndActualOnlyWidth()
    {
        var extra = Item(5, 7, Element(0, 7, null, "8"), 2);
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, extra));
        CanOpenFile.Validate(model).Should().BeEmpty();
        var entry = model.ObjectDictionary.Objects[2];
        var access = entry.FdAccess!;
        foreach (var invalid in new CanOpenFdAccess?[]
        {
            access with { Usdo = UsdoAccess.ReadWrite },
            access with { Pdo = ProcessDataAccess.Transmit },
            access with { Srdo = ProcessDataAccess.Receive },
            null
        })
        {
            entry.FdAccess = invalid;
            CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdAttribute && i.Path == "0x0002");
        }
    }

    [Fact]
    public void TypeWidth_NodeRelativeTemplateMustMatchForAllIds()
    {
        var extra = Item(5, 7, Element(0, 7, "$NODEID+0x7"), 2);
        CanOpenFile.Validate(CanOpenFile.Xdd.ReadString(Insert(Description, extra)), new() { FdCompatibility = true })
            .Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x0002");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("4")]
    [InlineData("9")]
    [InlineData("24")]
    public void ProfileDefType_AcceptsBitFieldWidths(string width)
        => Accept(Item(5, 7, Element(0, 7, width), 0x60));

    [Fact]
    public void Mailbox_UsesDeclaredDescriptorWithoutProfileChecks()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Gateway.xdc");
        var xml = File.ReadAllText(path).Replace("name=\"Request\" dataType=\"0A\"", "name=\"Request\" dataType=\"06\"");
        var gateway = CanOpenFile.Xdc.ReadString(xml);
        var objects = gateway.ObjectDictionary.Objects;
        var field = objects[0x83].SubObjects[1];
        void RejectConflict() => CanOpenFile.Validate(gateway).Should().ContainSingle(i =>
            i.Path == "0x6100:01" && i.Code == FdType && i.Severity == ValidationSeverity.Error)
            .Which.Message.Should().Contain("DEFSTRUCT");

        RejectConflict();
        CanOpenFile.Xdc.ExportStrictString(xml, "Gateway.xdc").Blockers.Should()
            .ContainSingle(i => i.Code == FdType && i.Path == "0x6100:01");
        field.DefaultValue = "6";
        CanOpenFile.Validate(gateway).Should().BeEmpty();
        field.ParameterValue = "10";
        RejectConflict();
        objects[0x83].SubObjects.Remove(1);
        RejectConflict();
        objects.Remove(0x83);
        CanOpenFile.Validate(gateway).Should().BeEmpty();
    }

    [Theory]
    [InlineData("1", null)]
    [InlineData(null, "1")]
    public void BooleanReference_FollowsCompatibilityButStillChecksAgreement(string? initial, string? actual)
    {
        var descriptor = Item(6, 6, Element(0, 5, "1") + Element(1, 6, initial, actual), 0x40);
        var record = Item(9, 0x40, Element(0, 5, "1") + Element(1, 1));
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, descriptor + record));
        CanOpenFile.Validate(model).Should().ContainSingle(i =>
            i.Path == "0x0040:01" && i.Code == FdValue && i.Severity == ValidationSeverity.Error);
        var compatible = new CanOpenValidationOptions { FdCompatibility = true };
        var findings = CanOpenFile.Validate(model, compatible);
        findings.Should().OnlyContain(i => i.Severity == ValidationSeverity.Warning);
        findings.Should().ContainSingle(i => i.Path == "0x0040:01" && i.Code == FdValue);
        findings.Should().ContainSingle(i => i.Path == "0x2002:01" && i.Code == FdReserved);
        model.ObjectDictionary.Objects[0x2002].SubObjects[1].DataType = 5;
        CanOpenFile.Validate(model, compatible).Should().ContainSingle(i =>
            i.Path == "0x2002:01" && i.Code == FdType && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void BooleanCompatibility_CannotOverridePredefinedFieldsOrWidths()
    {
        var descriptor = Item(6, 6, Element(0, 5, "1") + Element(1, 6, "1"), 0x23);
        var model = CanOpenFile.Xdc.ReadString(Insert(Probe, descriptor + Item(5, 7, Element(0, 7, "1"), 2)));
        var issues = CanOpenFile.Validate(model, new() { FdCompatibility = true });
        foreach (var path in new[] { "0x0023:01", "0x0002" })
            issues.Should().ContainSingle(i => i.Path == path && i.Code == FdValue && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void BooleanCompatibility_RelativeReferenceMustNotHideOtherReservedTypes()
    {
        var extra = Item(6, 7, Element(0, 5, "1") + Element(1, 7, "$NODEID+0x0"), 0x80);
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var gateway = CanOpenFile.Xdc.ReadString(Insert(Probe, extra));
        gateway.DeviceCommissioning.NodeId = 1;
        CanOpenFile.Validate(gateway, options).Should().ContainSingle(i =>
            i.Path == "0x0080:01" && i.Code == FdValue && i.Severity == ValidationSeverity.Warning);
        var description = CanOpenFile.Xdd.ReadString(Insert(Description, extra));
        CanOpenFile.Validate(description, options).Should().ContainSingle(i =>
            i.Path == "0x0080:01" && i.Code == FdValue && i.Severity == ValidationSeverity.Error);
    }
}
