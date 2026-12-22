namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfilePdoTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia401ProfileTests
{
    [Theory]
    [InlineData(CanOpenIniFormat.Eds, "const")]
    [InlineData(CanOpenIniFormat.Dcf, "CoNsT")]
    [InlineData(CanOpenIniFormat.Eds, "ro")]
    [InlineData(CanOpenIniFormat.Dcf, "RO")]
    public void ArrayCounts_AcceptConstantAndReadOnlyAcrossIoFunctions(CanOpenIniFormat format, string access)
    {
        var text = Device("0x000F0191", Array("6000", 5, "ro"), Array("6200", 5, "rw", "0"),
            Array("6401", 3, "ro"), Array("6411", 3, "rw", "0"), Scalar("6423", 1, "rw", "0", 0));
        foreach (var index in new[] { "6000", "6200", "6401", "6411" })
            text = text.Replace(Scalar(index + "sub0", 5, "ro", "1", 0), Scalar(index + "sub0", 5, access, "1", 0));

        Check(text, format).Should().BeEmpty();
    }

    [Theory]
    [InlineData("rw")]
    [InlineData("wo")]
    [InlineData("")]
    public void ArrayCount_InvalidAccessReportsTheCountMember(string access)
    {
        var array = Array("6000", 5, "ro").Replace(Scalar("6000sub0", 5, "ro", "1", 0),
            Scalar("6000sub0", 5, access, "1", 0));

        var issue = Check(Device("0x00010191", array)).Should().ContainSingle().Which;
        issue.Cause.Should().Be("PRF002.access-type");
        issue.Section.Should().Be("6000sub0");
        issue.Key.Should().Be("AccessType");
        issue.Line.Should().BePositive();
        issue.Message.Should().Contain("ro").And.Contain("const");
    }

    [Fact]
    public void ArrayCount_ConstantAccessDoesNotRelaxChannelRules()
    {
        var array = Array("6000", 5, "ro").Replace("AccessType=ro", "AccessType=const");
        var issue = Check(Device("0x00010191", array)).Should().ContainSingle().Which;
        issue.Section.Should().Be("6000sub1");
        issue.Cause.Should().Be("PRF002.access-type");
    }

    [Theory]
    [InlineData("6001")]
    [InlineData("61ff")]
    [InlineData("6230")]
    [InlineData("6420")]
    [InlineData("6440")]
    [InlineData("67FD")]
    public void ReservedIndices_AreScopedToGenericIoModules(string index)
    {
        var unknown = Scalar(index, 5, "rw", "0", 0);
        var text = Device("0x00010191", Array("6000", 5, "ro"), unknown,
            Scalar("67FE", 7, "ro", null, 0), Scalar("5000", 5, "rw", "0", 0));
        Check(text).Should().ContainSingle().Which.Section.Should().Be(index);
        Check(text.Replace("0x00010191", "0x01010191")).Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }

    [Theory]
    [InlineData("0x00110191")]
    [InlineData("0x00410191")]
    [InlineData("0x08010191")]
    [InlineData("0x80010191")]
    public void ReservedFunctionBits_AreReportedAtDeviceType(string type)
        => Check(Device(type, Array("6000", 5, "ro"))).Should().ContainSingle().Which.Value.Should().Be(type);

    [Fact]
    public void MultipleIoModules_CheckNodeOnceAndApplyLocalReservedRanges()
    {
        var text = Device("0xFFFF0191",
            Scalar("67FF", 7, "ro", "0x00010191", 0), Array("6000", 5, "ro"),
            Scalar("6FFF", 7, "ro", "0x00020191", 0), Array("6A00", 5, "rw", "0"),
            Scalar("6801", 5, "ro", null, 0), Scalar("1001", 5, "ro", "32", 0), Scalar("1019", 5, "rw", "241", 0));
        Check(text).Select(i => i.Section).Should().Equal("6801", "1001", "1019");
    }

    [Fact]
    public void ErrorBehaviour_ValidatesOptionalIoMembersAndCompactOverrides()
    {
        const string errors = "[1029]\nObjectType=8\nCompactSubObj=3\nDataType=5\nAccessType=rw\nDefaultValue=0\n";
        var text = Device("0x00010191", Array("6000", 5, "ro"),
            errors + Scalar("1029sub2", 5, "const", "0\nParameterValue=2", 0)
            + "[1029Value]\nNrOfEntries=2\n1=4\n3=2\n");
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        var bad = text.Replace("ParameterValue=2", "ParameterValue=3").Replace("3=2", "3=255");
        Check(bad).Should().BeEmpty();
        Check(bad, CanOpenIniFormat.Dcf).Select(i => i.Key).Should().Equal("ParameterValue", "3");
        Check(text.Replace("AccessType=const", "AccessType=wo")).Should().ContainSingle().Which.Section.Should().Be("1029sub2");
        Check(text.Replace(errors, errors.Replace("DefaultValue=0", "DefaultValue=1")))
            .Should().ContainSingle().Which.Section.Should().Be("1029");
    }

    [Fact]
    public void ErrorBehaviour_SharedTemplateAndOptionalMissingMembers()
    {
        const string errors = "[1029]\nObjectType=8\nCompactSubObj=3\nDataType=5\nAccessType=rw\nDefaultValue=0\n";
        var text = Device("0x00010191", Array("6000", 5, "ro"),
            errors + "[1029Value]\nNrOfEntries=2\n2=\n3=3\n");
        Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Key.Should().Be("3");
        Check(text.Replace("CompactSubObj=3", "CompactSubObj=1"), CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ChannelRanges_CheckConfiguredValuesSeparatelyFromFixedDefaults()
    {
        var text = Device("0x000C0191", Array("6401", 3, "ro"), Scalar("6423", 1, "rw", "0", 0),
            Array("6411", 3, "rw", "0"), Array("6421", 5, "rw", "7\nParameterValue=31"),
            Array("6443", 5, "rw", "1") + "[6443Value]\nNrOfEntries=1\n1=0\n",
            Array("6430", 7, "rw", "0x10203000"), Array("6450", 7, "rw", null) + "ParameterValue=0\n");
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        var bad = text.Replace("ParameterValue=31", "ParameterValue=32").Replace("1=0\n", "1=2\n")
            .Replace("0x10203000", "0x10203001").Replace("ParameterValue=0", "ParameterValue=1");
        Check(bad, CanOpenIniFormat.Dcf).Select(i => i.Section).Should().Equal("6421sub1", "6443Value", "6430sub1", "6450sub1");
    }

    [Theory]
    [InlineData("2", "0", "0", null, null)]
    [InlineData("0", "2", "2", "6443Value", "1")]
    [InlineData("2", "", "2", "6443sub1", "ParameterValue")]
    public void ConfiguredChannel_UsesTheSameCompactOverrideAsDcfReader(
        string explicitValue, string listedValue, string effectiveValue, string? section, string? key)
    {
        var text = Device("0x00080191", Array("6411", 3, "rw", "0"),
            Array("6443", 5, "rw", "1") + $"ParameterValue={explicitValue}\n"
            + $"[6443Value]\nNrOfEntries=1\n1={listedValue}\n");

        new EdsDcfNet.Parsers.DcfReader().ReadString("[DeviceInfo]\nVendorName=Example\n" + text).ObjectDictionary.Objects[0x6443]
            .SubObjects[1].ParameterValue.Should().Be(effectiveValue);
        var issues = Check(text, CanOpenIniFormat.Dcf);
        if (section is null)
        {
            issues.Should().BeEmpty();
        }
        else
        {
            var issue = issues.Should().ContainSingle().Which;
            issue.Code.Should().Be("PRF003");
            issue.Section.Should().Be(section);
            issue.Key.Should().Be(key);
            issue.Line.Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public void ErrorBehaviour_CompactOverrideWinsOnlyForMaterializedMembers()
    {
        const string errors = "[1029]\nObjectType=8\nDataType=5\nAccessType=rw\nDefaultValue=0\n";
        var text = Device("0x00010191", Array("6000", 5, "ro"),
            errors + Scalar("1029sub2", 5, "rw", "0\nParameterValue=3", 0)
            + "[1029Value]\nNrOfEntries=2\n2=0\n3=255\n");
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        var issue = Check(text.Replace("2=0\n", "2=3\n"), CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Section.Should().Be("1029Value");
        issue.Key.Should().Be("2");
    }

    [Theory]
    [InlineData("1001", "32", "0")]
    [InlineData("1019", "1", "2")]
    public void NodeValues_ValidateFactoryAndConfiguredValuesIndependently(
        string index, string invalid, string valid)
    {
        var input = Device("0x00010191", Array("6000", 5, "ro"),
            Scalar(index, 5, "rw", invalid + "\nParameterValue=" + valid, 0));
        Check(input, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Key.Should().Be("DefaultValue");
        var swap = input.Replace("DefaultValue=" + invalid, "DefaultValue=" + valid)
            .Replace("ParameterValue=" + valid, "ParameterValue=" + invalid);
        Check(swap, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Key.Should().Be("ParameterValue");
        Check(swap, CanOpenIniFormat.Eds).Should().BeEmpty();
    }

    [Fact]
    public void ArrayCountOverrides_CannotMaskInvalidCompactOrFactoryCounts()
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"),
            "[6020]\nObjectType=8\nCompactSubObj=129\nDataType=1\nAccessType=ro\n"
            + Scalar("6020sub0", 5, "ro", "129\nParameterValue=1", 0));
        Check(text, CanOpenIniFormat.Dcf).Select(i => i.Key).Should().Equal("CompactSubObj", "DefaultValue");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(8, 2)]
    [InlineData(9, 3)]
    public void GenericAnalogPdos_DependOnChannelsAndCompactDeclaration(int channels, int expected)
    {
        var text = Device("0x00080191", Array("6411", 3, "rw", "0", channels)) + "[DeviceInfo]\nNrOfRXPDO=3\n";
        Check(text).Should().HaveCount(expected).And.OnlyContain(i => i.Code == "PRF001" && i.Section == "6411");
        Check(text + "CompactPDO=3\n").Should().BeEmpty();
        Check(text.Replace("0x00080191", "0x00880191")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("$NODEID+0x180")]
    [InlineData("0x40000180+$NODEID")]
    [InlineData("$NODEID+0x200-128")]
    [InlineData("0x181")]
    [InlineData("0x400001FF")]
    public void TransmitCommunication_AcceptsNodeRelativeAndAbsoluteIds(string id)
    {
        var record = Communication("1800", id, "6") + Scalar("1800sub3", 6, "rw", "0", 0)
            + Scalar("1800sub5", 6, "rw", "0", 0) + Scalar("1800sub6", 5, "const", null, 0);
        var text = Device("0x00010191", Array("6000", 5, "ro"), record, Mapping("1A00", "0x60000108"));
        Check(text).Should().BeEmpty();
        Check(text.Replace(id, "$NODEID+0x280")).Should().ContainSingle().Which.Section.Should().Be("1800sub1");
    }

    [Fact]
    public void Communication_FindsMissingMembersAndReservedSubIndex()
    {
        var record = "[1800]\nObjectType=9\n" + Scalar("1800sub0", 5, "rw", "7", 0)
            + Scalar("1800sub4", 5, "rw", "0", 0) + Scalar("1800sub5", 6, "rw", "50", 0);
        var issues = Check(Device("0x00010191", Array("6000", 5, "ro"), record));
        issues.Where(i => i.Code == "PRF001").Should().HaveCount(3);
        issues.Where(i => i.Code == "PRF002").Select(i => i.Section).Should().Equal("1800sub0", "1800sub0", "1800sub4", "1800sub5");
    }

    [Fact]
    public void ReceiveCommunication_ValidatesFactoryAttributesAndMappingMembers()
    {
        var text = Device("0x00020191", Array("6200", 5, "rw", "0"), Communication("1400", "$NODEID+0x200"),
            Mapping("1600", "0x62000108"));
        Check(text.Replace("DefaultValue=255", "DefaultValue=255\nParameterValue=1"), CanOpenIniFormat.Dcf).Should().BeEmpty();
        var bad = text.Replace("$NODEID+0x200", "0x40000201").Replace("DefaultValue=255", "DefaultValue=254")
            .Replace(Scalar("1600sub1", 7, "rw", "0x62000108", 0), Scalar("1600sub1", 6, "wo", null, 1));
        Check(bad).Select(i => i.Key).Should().Equal("DefaultValue", "DefaultValue", "DataType", "AccessType", "PDOMapping");
        Check(text.Replace(Scalar("1600sub1", 7, "rw", "0x62000108", 0), "")).Should().ContainSingle().Which.Code.Should().Be("PRF001");
    }

    [Fact]
    public void AdditionalPdos_MustBeDisabledByDefaultWithinTheirOwnSlot()
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"), Communication("1404", "$NODEID+0x80000200"),
            Communication("19FF", "0x80000000"), Communication("1A04", "0x180"));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0x80000200", "0x200").Replace("0x80000000", "0x180"))
            .Select(i => i.Section).Should().Equal("1404sub1", "19FFsub1");
    }

    [Theory]
    [InlineData("1400", "$NODEID+0x200")]
    [InlineData("1801", "0x281")]
    public void MissingFunction_LeavesItsGenericPdoDisabledUntilConfigured(string index, string id)
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"), Communication(index, id));
        Check(text).Should().ContainSingle().Which.Section.Should().Be(index + "sub1");
        Check(text.Replace(id, "0x80000000\nParameterValue=" + id), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(text.Replace("0x00010191", "0x00810191")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("$NODEID+invalid")]
    [InlineData("$NODEID-128")]
    [InlineData("$NODEID+0xFFFFFFFF+1")]
    public void UnresolvedCobId_DoesNotInventADefault(string id)
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"), Communication("1800", id), Mapping("1A00", "0x60000108"));
        Check(text).Should().BeEmpty();
    }

    [Fact]
    public void ScalarTypeMismatch_ProducesOneDiagnostic()
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"),
            Scalar("6005", 1, "rw", "1", 0).Replace("ObjectType=7", "ObjectType=8"));
        Check(text).Should().ContainSingle().Which.Key.Should().Be("ObjectType");
    }

    [Fact]
    public void PartialPdoDeclarations_UseCompactChannelCountsAndDoNotInventMissingPrimary()
    {
        const string compact = "[6411]\nObjectType=8\nCompactSubObj=5\nDataType=3\nAccessType=rw\nDefaultValue=0\nPDOMapping=1\n";
        const string info = "[DeviceInfo]\nNrOfRXPDO=3\n";
        Check(Device("0x00080191", compact) + info).Should().HaveCount(2)
            .And.OnlyContain(i => i.Code == "PRF001" && i.Section == "6411");
        Check(Device("0x00080191") + info).Should().ContainSingle().Which.Code.Should().Be("PRF001");
    }

    [Fact]
    public void UndeclaredChannelCount_OnlyRequiresTheFirstGenericPdo()
    {
        var noCount = Array("6411", 3, "rw", "0").Replace("DefaultValue=1\n", "");
        var text = Device("0x00080191", noCount) + "[DeviceInfo]\nNrOfRXPDO=3\n";
        Check(text).Should().ContainSingle().Which.Message.Should().Contain("1401");
    }

    [Fact]
    public void CommunicationWithoutCountOrIdentifierDefault_ReportsOnlyTheMissingCount()
    {
        const string header = "[1800]\nObjectType=9\n";
        var record = header + Scalar("1800sub1", 7, "rw", null, 0)
            + Scalar("1800sub2", 5, "rw", "255", 0);
        var text = Device("0x00010191", Array("6000", 5, "ro"), record, Mapping("1A00", "0x60000108"));
        Check(text).Should().ContainSingle().Which.Code.Should().Be("PRF001");
        var badAccess = record.Replace("AccessType=rw\n", "");
        Check(text.Replace(record, badAccess)).Where(i => i.Key == "AccessType").Should().HaveCount(2);
    }

    [Fact]
    public void ModularCommunication_AcceptsItsOwnCobId()
    {
        var text = Device("0xFFFF0191",
            Scalar("67FF", 7, "ro", "0x00010191", 0), Array("6000", 5, "ro"),
            Scalar("6FFF", 7, "ro", "0x00010191", 0), Array("6800", 5, "ro"),
            Communication("1840", "0x2F3"), Mapping("1A40", "0x68000108"));
        Check(text).Should().BeEmpty();
    }

    [Fact]
    public void ManufacturerFunctionRange_IsNotTheReservedRange()
    {
        var issues = Check(Device("0x81010191", Array("6000", 5, "ro")));
        issues.Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }

    [Theory]
    [InlineData("1400", "3", "0x201", "sub0")]
    [InlineData("1400", "1", "0x201", "sub0")]
    [InlineData("1400", null, "0x201", null)]
    [InlineData("1400", "2", "0x200", "sub1")]
    [InlineData("1400", "2", "0x280", "sub1")]
    public void ReceiveCommunication_ValidatesDeclaredCountAndAbsoluteId(
        string index, string? count, string id, string? failingMember)
    {
        var record = "[" + index + "]\nObjectType=9\n" + Scalar(index + "sub0", 5, "const", count, 0)
            + Scalar(index + "sub1", 7, "rw", id, 0) + Scalar(index + "sub2", 5, "rw", "255", 0);
        var issues = Check(Device("0x00020191", Array("6200", 5, "rw", "0"),
            record, Mapping("1600", "0x62000108")));
        if (failingMember is null)
            issues.Should().BeEmpty();
        else
            issues.Should().ContainSingle().Which.Section.Should().Be(index + failingMember);
    }

    [Fact]
    public void AdditionalPdo_WithNoDefaultDoesNotInventOne()
    {
        var record = Communication("1804", "0x180").Replace("DefaultValue=0x180\n", "");
        Check(Device("0x00010191", Array("6000", 5, "ro"), record)).Should().BeEmpty();
    }

    [Fact]
    public void CompactSiUnits_CheckTheTemplateDefaultAndEachConfiguredMember()
    {
        const string unit = "[6430]\nObjectType=8\nCompactSubObj=2\nDataType=7\nAccessType=rw\nDefaultValue=0x10203001\nPDOMapping=1\n"
            + "[6430Value]\nNrOfEntries=1\n2=1\n";
        var text = Device("0x00040191", Array("6401", 3, "ro", count: 2), Scalar("6423", 1, "rw", "0", 0), unit);
        Check(text, CanOpenIniFormat.Dcf).Where(i => i.Code == "PRF003").Select(i => i.Key)
            .Should().Equal("DefaultValue", "2");
    }

    private static string Communication(string index, string id, string count = "2")
        => "[" + index + "]\nObjectType=9\n" + Scalar(index + "sub0", 5, "const", count, 0)
            + Scalar(index + "sub1", 7, "rw", id, 0) + Scalar(index + "sub2", 5, "rw", "255", 0);
}
