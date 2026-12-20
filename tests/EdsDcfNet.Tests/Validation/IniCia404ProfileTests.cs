namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia404ProfileTests
{
    [Theory]
    [InlineData("6130", 8)]
    [InlineData("7130", 3)]
    [InlineData("8130", 16)]
    [InlineData("9130", 4)]
    public void ValidateString_AnalogInput_UsesIndexBank(string index, int type)
    {
        Check(Device("0x80020194", Array(index, type, "ro"))).Should().BeEmpty();
        var issue = Check(Device("0x00020194", Array(index, 7, "ro"))).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF002");
        issue.Section.Should().Be(index + "sub1");
        issue.Key.Should().Be("DataType");
        issue.Line.Should().BePositive();
    }

    [Theory]
    [InlineData("0x00010194", "6000")]
    [InlineData("0x00100194", "x402")]
    [InlineData("0x00100194", "6427")]
    [InlineData("0x00200194", "x500")]
    [InlineData("0x00200194", "x50A")]
    [InlineData("0x00200194", "6600")]
    public void ValidateString_FunctionBlock_RequiresObjectsFromDetailedTables(string type, string index)
        => Check(Device(type)).Should().Contain(i => i.Code == "PRF001" && i.Message.Contains(index, StringComparison.Ordinal));

    [Theory]
    [InlineData("0x01820194")]
    [InlineData("0x40020194")]
    [InlineData("404")]
    public void ValidateString_ReservedOrEmptyFlags_ReportDeviceType(string type)
        => Check(Device(type)).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "1000");

    [Fact]
    public void ValidateString_Alarm16_UsesSameConstraintsAndAllowsMixedBanks()
    {
        var text = Device("0x00200194", Array("7500", 3, "rw", "0"), Compact("850A", "16", "rw", "0"),
            Array("6600", 5, "ro"), Compact("95FB", "4", "rw", "1"), Compact("65F8", "5", "rw", "0"));
        Check(text).Should().BeEmpty();
        Check(text + "\n[65F8Value]\n1=0x11\n", CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "65F8Value" && i.Key == "1");
    }

    [Fact]
    public void ValidateString_Euromap75_SeparatesConfigurationAndFactoryDefaults()
    {
        var text = Device("0x81020194", Scalar("6E00", 7, "ro", "0x0100014B", 0) + "ParameterValue=0x0205024B\n",
            Compact("61E3", "5", "rw", "1"), Array("6152", 6, "ro"));
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(text.Replace("0205024B", "0005024B"), CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Key == "ParameterValue");
        Check(text.Replace("8102", "8082")).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "6E00");
        Check(text.Replace("0100014B", "0100024B")).Should().ContainSingle(i => i.Code == "PRF002" && i.Key == "DefaultValue");
    }

    [Theory]
    [InlineData("6F30", "wo")]
    [InlineData("6F31", "ro")]
    public void ValidateString_PdoCheckArray_AllowsZeroThroughSixteenMembers(string index, string access)
    {
        var empty = Device("0x80020194", Array(index, 5, access, count: 0));
        Check(empty).Should().BeEmpty();
        Check(empty + "ParameterValue=0\n", CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(Device("0x80020194", Array(index, 5, access, count: 16))).Should().BeEmpty();
        Check(Device("0x80020194", Array(index, 5, access, count: 17)))
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == index + "sub0")
            .And.ContainSingle(i => i.Code == "PRF003" && i.Section == index + "sub11");
    }

    [Fact]
    public void ValidateString_EmptyMeasurementArray_StillRequiresFirstChannel()
    {
        var issues = Check(Device("0x80020194", Array("6130", 8, "ro", count: 0)));
        issues.Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "6130sub0")
            .And.ContainSingle(i => i.Code == "PRF001" && i.Section == "6130");
    }

    [Fact]
    public void ValidateString_ChannelBoundary_AtMaxValue()
    {
        var text = Device("0x00020194", Compact("6132", "5", "rw", "9").Replace("Obj=1", "Obj=199"));
        Check(text).Should().BeEmpty();
        Check(text.Replace("Obj=199", "Obj=200")).Should().ContainSingle(i => i.Code == "PRF003" && i.Key == "CompactSubObj");
        Check(text + Scalar("6132subC8", 5, "rw", "0", 0)).Should().ContainSingle(i => i.Section == "6132subC8");
        Check(text + Scalar("6132subFF", 6, "ro", null, 0)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_ExplicitMemberAndValueList_OverrideTemplateAndParameter()
    {
        var text = Device("0x00020194", Compact("6112", "6", "ro", "2") + Scalar("6112sub1", 5, "rw", "0", 0)
            + "ParameterValue=2\n[6112Value]\n1=10\n");
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(text.Replace("1=10", "1=9"), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Key == "1");
        Check(text.Replace("Obj=1", "Obj=3")).Count(i => i.Key == "DataType").Should().Be(1);
    }

    [Fact]
    public void ValidateString_ReservedAndInconsistentObjects_AreLocated()
    {
        var text = Device("0x00020194", Array("6000", 5, "ro"), Array("6113", 5, "ro"), Array("9701", 4, "ro"));
        Check(text).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "6000")
            .And.Contain(i => i.Code == "PRF002" && i.Section == "6113")
            .And.Contain(i => i.Code == "PRF002" && i.Section == "9701");
    }

    [Fact]
    public void ValidateString_LegacyPdo_CheckedOnlyForFactoryGenericMapping()
    {
        var text = Device("0x00020194", "[1A00]\nObjectType=9\n" + Scalar("1A00sub0", 5, "ro", "2", 0)
            + Scalar("1A00sub1", 7, "rw", "0x91300120", 0) + "ParameterValue=1\n"
            + Scalar("1A00sub2", 7, "rw", "0x61500108", 0) + Scalar("1A00sub3", 7, "rw", "0", 0));
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        var bad = text.Replace("91300120", "61300120");
        Check(bad).Should().ContainSingle(i => i.Code == "PRF002" && i.Section == "1A00sub1");
        Check(bad.Replace("0x00020194", "0x80020194")).Should().BeEmpty();
        Check(bad.Replace("0x00020194", "0x00020194\nParameterValue=0x80020194"), CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Section == "1A00sub1");
    }

    [Fact]
    public void ValidateString_Communication_ChecksDisabledPdoRegisterAndErrorBehavior()
    {
        var text = Device("0x80020194", Scalar("1001", 5, "ro", "32", 0), Compact("1029", "5", "rw", "0"),
            "[1800]\nObjectType=9\n" + Scalar("1800sub1", 7, "rw", "$NODEID+0x180", 0));
        Check(text + "\n[1029Value]\n1=3", CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Section == "1001")
            .And.Contain(i => i.Section == "1800sub1").And.Contain(i => i.Section == "1029Value");
    }

    [Fact]
    public void ValidateString_MixedNode_DoesNotTreatNeighbourAsAnotherBank()
    {
        var text = Device("0xFFFF0191", Scalar("67FF", 7, "ro", "0x00010191", 0), Array("6000", 5, "ro"),
            Scalar("6FFF", 7, "ro", "0x00020194", 0), Array("6930", 8, "ro"));
        Check(text).Should().BeEmpty();
        Check(text.Replace("00020194", "00010194")).Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("6800", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_ControllerAndAlarm_ValidateIndependentRepresentationsAndDefaults()
    {
        var text = Device("0x80300194",
            Compact("6400", "8", "rw", "0.0"), Array("7401", 3, "ro"), Compact("8402", "16", "rw", "0"),
            Compact("9403", "4", "rw", "0"), Compact("6406", "7", "rw", "0"), Compact("6407", "5", "rw", "9"),
            Array("6410", 6, "ro", "0xFC18"), Compact("6412", "6", "rw", "0"), Compact("6415", "7", "rw", "0"),
            Compact("6420", "1", "rw", "false"), Compact("6421", "1", "rw", "0x0"), Compact("6422", "1", "rw", "0"),
            Compact("6423", "5", "rw", "0xFF"), Compact("6425", "5", "rw", "0"), Array("6427", 6, "ro"),
            Compact("6434", "7", "rw", "0x30000"), Compact("6459", "5", "rw", "1"), Compact("6500", "8", "rw", "0"),
            Compact("650A", "8", "rw", "0"), Array("650D", 1, "ro"), Compact("650E", "1", "wo", "0"),
            Array("6600", 5, "ro"), Scalar("6610", 1, "wo", null, 1));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0xFC18", "0xFC17")).Should().ContainSingle(i => i.Section == "6410sub1");
        Check(text.Replace("0xFF", "0x7F")).Should().Contain(i => i.Code == "PRF003" && i.Section == "6423");
    }

    [Fact]
    public void ValidateString_SensorAndOutputSettings_CheckMixedObjectTypes()
    {
        var text = Device("0x800F0194", Array("6000", 5, "ro"), Array("6020", 1, "const"),
            Compact("6030", "1", "rw", "false"), Compact("6110", "6", "rw", "0"), Compact("6111", "7", "wo", "1"),
            Compact("6114", "7", "ro", "1"), Compact("6115", "9", "ro", "Sensor"), Compact("6119", "11", "ro", "Name"),
            Compact("611A", "12", "ro"), Compact("611B", "13", "ro"), Compact("611C", "5", "rw", "2"),
            Compact("611D", "10", "ro"), Compact("6126", "8", "rw", "1.0"), Compact("6127", "8", "rw", "0"),
            Compact("6122", "8", "rw", "2.0"), Compact("6160", "5", "wo", "0"), Compact("61A1", "6", "rw", "1"),
            Compact("61A2", "8", "rw", "10"), Compact("61B0", "9", "rw", "Temp"), Compact("6206", "5", "rw", "255"),
            Compact("6250", "1", "rw", "true"), Compact("6340", "5", "rw", "1"));
        Check(text).Should().BeEmpty();
        Check(text.Replace("DefaultValue=true", "DefaultValue=no")).Should().ContainSingle(i => i.Section == "6250");
    }

    [Theory]
    [InlineData("6131", "7", "1")]
    [InlineData("6132", "5", "10")]
    [InlineData("611C", "5", "1")]
    [InlineData("61A0", "5", "99")]
    [InlineData("6340", "5", "2")]
    [InlineData("6160", "5", "16")]
    public void ValidateString_NumberedDcfValue_ReportsReservedValueAtList(string index, string type, string invalid)
    {
        var text = Device("0x800A0194", Compact(index, type, index == "6160" ? "wo" : "rw"))
            + "\n[" + index + "Value]\n1=" + invalid;
        Check(text).Should().BeEmpty();
        Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Section == index + "Value" && i.Key == "1");
    }

    [Fact]
    public void ValidateString_Euromap66_ChecksAlarmAndSensorExtensions()
    {
        var text = Device("0x80A20194", Compact("611E", "7", "const"), Compact("6162", "6", "ro"),
            Scalar("61E0", 5, "const", "0", 0), Compact("61E1", "7", "const"), Compact("61E2", "5", "ro"),
            Compact("61E4", "15", "ro"), Compact("6500", "8", "rw"), Compact("650A", "8", "rw"),
            Array("6600", 5, "ro"), Compact("760A", "3", "rw"), Compact("860B", "16", "ro"),
            Compact("660C", "5", "rw", "0"), Scalar("6622", 1, "ro", null, 0), Scalar("6623", 5, "ro", null, 1),
            Scalar("6630", 1, "wo", null, 1));
        Check(text).Should().BeEmpty();
        Check(text + "\n[660CValue]\n1=9", CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Section == "660CValue");
    }

    [Fact]
    public void ValidateString_CommunicationDefaults_CheckLegacyTimingAndMultiplexedMapping()
    {
        var text = Device("0x00020194", "[1800]\nObjectType=9\n" + Scalar("1800sub5", 6, "rw", "1000", 0),
            "[1604]\nObjectType=9\n" + Scalar("1604sub0", 5, "rw", "255", 0));
        Check(text).Should().BeEmpty();
        Check(text.Replace("DefaultValue=1000", "DefaultValue=0")).Should().ContainSingle(i => i.Section == "1800sub5");
    }

    [Fact]
    public void ValidateString_LogicalAlarmAndTpdo_UseOnlyLocalObjectsAndShiftedTargets()
    {
        var text = Device("0xFFFF0194", Scalar("67FF", 7, "ro", "0x00020194", 0),
            Scalar("6FFF", 7, "ro", "0x00200194", 0), Compact("6D00", "8", "rw"), Compact("6D0A", "8", "rw"),
            Array("6E00", 5, "ro"), "[1A42]\nObjectType=9\n" + Scalar("1A42sub0", 5, "rw", "3", 0)
            + Scalar("1A42sub1", 7, "rw", "0x6E000108", 0));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0x6E000108", "0x66000108")).Should().ContainSingle(i => i.Section == "1A42sub1");
        Check(text.Replace("DefaultValue=3", "DefaultValue=0")).Should().ContainSingle(i => i.Section == "1A42sub0");
    }

    private static string Compact(string index, string type, string access, string? value = null)
        => "[" + index + "]\nObjectType=8\nCompactSubObj=1\nDataType=" + type + "\nAccessType=" + access + "\n"
            + (value is null ? "" : "DefaultValue=" + value + "\n");
}
