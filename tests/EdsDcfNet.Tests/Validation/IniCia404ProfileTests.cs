namespace EdsDcfNet.Tests;

using System.Globalization;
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
    public void ValidateString_NonEmptyPdoCheckArray_RequiresFirstMemberForEitherCount()
    {
        var empty = Device("0x80020194", Array("6F31", 5, "ro", count: 0));
        var nonEmpty = empty.Replace("DefaultValue=0\n", "DefaultValue=1\n");
        foreach (var text in new[] { nonEmpty, nonEmpty + "ParameterValue=0\n", empty + "ParameterValue=1\n" })
        {
            var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
            issue.Code.Should().Be("PRF001");
            issue.Section.Should().Be("6F31");
            issue.Message.Should().Contain("sub-index 1");
        }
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

    [Theory]
    [InlineData("-1001", true)]
    [InlineData("0xFC17", true)]
    [InlineData("-1000", false)]
    [InlineData("0xFC18", false)]
    [InlineData("64536", false)]
    [InlineData("1000", false)]
    [InlineData("1001", true)]
    [InlineData("-32768", true)]
    [InlineData("-32769", false)] // Generic validation owns values outside the data type.
    public void ValidateString_ControllerOutput_ChecksSignedAndEncodedLimits(string value, bool outside)
    {
        var input = Device("0x80100194", Array("6410", 3, "ro", value),
            Array("6411", 6, "ro", "0") + "ParameterValue=" + value + "\n",
            Compact("6412", "6", "rw", "0") + "[6412Value]\n1=" + value + "\n",
            Compact("6413", "6", "rw", value), Compact("6414", "6", "rw", "0") + "[6414Value]\n1=" + value + "\n");
        var issues = Check(input, CanOpenIniFormat.Dcf);
        issues.Should().ContainSingle(i => i.Code == "PRF002" && i.Section == "6410sub1" && i.Key == "DataType");
        var ranges = issues.Where(i => i.Code == "PRF003").ToArray();
        if (!outside)
        {
            ranges.Should().BeEmpty();
            return;
        }
        ranges.Select(i => i.Section).Should().BeEquivalentTo("6410sub1", "6411sub1", "6412Value", "6413", "6414Value");
        ranges.Should().OnlyContain(i => i.Value == value && i.Line > 0);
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
            Compact("6404", "8", "rw", "0"), Compact("6405", "8", "rw", "0"), Array("6411", 6, "ro", "0"),
            Compact("6413", "6", "rw", "0"), Compact("6414", "6", "rw", "0"), Compact("6424", "1", "rw", "0"),
            Compact("6426", "5", "rw", "0"), Compact("6430", "8", "rw", "0"), Compact("6435", "5", "rw", "0"),
            Compact("6440", "8", "rw", "0"), Compact("6450", "8", "rw", "0"), Compact("6458", "7", "rw", "0x30000"),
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
    public void ValidateString_EuromapAlarmGroup_AllowsMappedCount()
    {
        var groups = "[660C]\nObjectType=8\nSubNumber=2\n" + Scalar("660Csub0", 5, "ro", "1", 1)
            + Scalar("660Csub1", 5, "rw", "0", 0);
        var text = Device("0x80A20194", Compact("6500", "8", "rw"), Compact("650A", "8", "rw"),
            Array("6600", 5, "ro"), groups);
        Check(text).Should().BeEmpty();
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ValidateString_ActiveMappingEntryMissing_ReportsItsSubIndex(int missing)
    {
        var words = new[] { "0x91300120", "0x61500108" };
        var record = "[1A00]\nObjectType=9\n" + Scalar("1A00sub0", 5, "ro", "2", 0);
        for (var sub = 1; sub <= 2; sub++)
            if (sub != missing)
                record += Scalar("1A00sub" + sub.ToString(CultureInfo.InvariantCulture), 7, "rw", words[sub - 1], 0);

        var issue = Check(Device("0x00020194", record)).Should().ContainSingle().Which;

        (issue.Cause, issue.Section).Should().Be(("PRF001.sub-index-missing", "1A00"));
        issue.Message.Should().Contain("sub-index " + missing.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ValidateString_EntryForAnotherBankMissing_IsStillReported()
    {
        // The target 9130h could belong to another device, but the entry itself has to exist.
        var text = Device("0xFFFF0194", Scalar("67FF", 7, "ro", "0x00020194", 0), Scalar("6FFF", 7, "ro", "0x00020194", 0),
            "[1A40]\nObjectType=9\n" + Scalar("1A40sub0", 5, "ro", "2", 0) + Scalar("1A40sub2", 7, "rw", "0x69500108", 0));
        Check(text).Should().ContainSingle(i => i.Section == "1A40").Which.Message.Should().Contain("sub-index 1");
    }

    [Fact]
    public void ValidateString_LogicalAlarmAndTpdo_UseOnlyLocalObjectsAndShiftedTargets()
    {
        var text = Device("0xFFFF0194", Scalar("67FF", 7, "ro", "0x00020194", 0),
            Scalar("6FFF", 7, "ro", "0x00200194", 0), Compact("6D00", "8", "rw"), Compact("6D0A", "8", "rw"),
            Array("6E00", 5, "ro"), "[1A42]\nObjectType=9\n" + Scalar("1A42sub0", 5, "rw", "3", 0)
            + Scalar("1A42sub1", 7, "rw", "0x6E000108", 0) + Scalar("1A42sub2", 7, "rw", "0x6E010108", 0)
            + Scalar("1A42sub3", 7, "rw", "0x6E030108", 0));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0x6E000108", "0x66000108")).Should().ContainSingle(i => i.Section == "1A42sub1");
        Check(text.Replace("DefaultValue=3", "DefaultValue=0")).Should().ContainSingle(i => i.Section == "1A42sub0");
    }

    [Theory]
    [InlineData("6100 6140", "8", "ro", "0")]
    [InlineData("6150", "5", "ro", "0")]
    [InlineData("6120 6121 6320 6321", "8", "rw", "1")]
    [InlineData("6123 6322 6323", "8", "rw", "2")]
    [InlineData("6103 6124 6133 6136 6138 6143 6146 6148 6149 6300 6324 6330 6341 6342 6F50 6F51", "8", "rw", "0")]
    [InlineData("6101 6210 6280 6301 6303 6331", "7", "rw", "0")]
    [InlineData("6102 6161 6202 6207 6302 6312 6332 6F52 6F53", "5", "rw", "0")]
    [InlineData("6125 6139 6325", "7", "wo", "0")]
    [InlineData("6220 6240 6260", "1", "rw", "0")]
    [InlineData("61B1", "9", "rw", "Temperature")]
    [InlineData("6310", "6", "rw", "0")]
    [InlineData("6200", "5", "rw", "0")]
    [InlineData("6116 6117 6118", "9", "ro", "Probe")]
    public void ValidateString_OptionalIoArrays_CheckEachTemplate(string indices, string type, string access, string value)
    {
        var names = indices.Split(' ');
        var text = Device("0x800E0194", names.Select(i => Compact(i, type, access, value)).ToArray());
        Check(text).Should().BeEmpty();
        var issues = Check(text.Replace("DataType=" + type + "\n", "DataType=0\n"));
        issues.Should().OnlyContain(i => i.Code == "PRF002" && i.Key == "DataType");
        issues.Select(i => i.Section).Should().BeEquivalentTo(names);
    }

    [Fact]
    public void ValidateString_OptionalControlAndAlarmObjects_AcceptSpecifiedDefaults()
    {
        var text = Device("0x80220194", Compact("6500", "8", "rw"), Compact("650A", "8", "rw"),
            Compact("6503", "7", "rw", "0"), Compact("6504", "8", "rw", "0"), Compact("6505", "7", "rw", "0"),
            Compact("6506", "5", "rw", "1"), Compact("6507", "1", "rw", "0"), Compact("6508", "5", "rw", "0"),
            Compact("6509", "5", "rw", "0"), Compact("650B", "8", "rw", "1"), Compact("650C", "5", "rw", "0"),
            Array("6600", 5, "ro"), Array("6601", 5, "ro"), Scalar("6602", 1, "ro", "0", 1),
            Scalar("6603", 5, "ro", "0", 1), Compact("6611", "5", "wo"), Compact("6612", "5", "wo"),
            Compact("6F20", "5", "ro"), Scalar("6F60", 1, "rw", "0", 0), Scalar("1001", 5, "ro", "0", 0));
        Check(text).Should().BeEmpty();
        Check(text + "\n[6508Value]\n1=0x17\n", CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(text + "\n[6508Value]\n1=0x18\n", CanOpenIniFormat.Dcf)
            .Should().ContainSingle().Which.Section.Should().Be("6508Value");
    }

    [Theory]
    [InlineData("0x0100014A")]
    [InlineData("0x0100034B")]
    public void ValidateString_Euromap75_InvalidCodesPointToConfiguredValue(string value)
    {
        var text = Device("0x81020194", Scalar("6E00", 7, "ro", "0x0100014B", 0) + "ParameterValue=" + value + "\n");
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF003");
        issue.Key.Should().Be("ParameterValue");
    }

    [Fact]
    public void ValidateString_ReservedIndices_ExcludeLogicalDeviceDescriptionsAndUnassignedObjects()
    {
        var text = Device("0x80020194", Scalar("6416", 5, "ro", "0", 0), Scalar("67FE", 7, "ro", "0", 0),
            Scalar("67FF", 7, "ro", "0", 0), Scalar("6FFF", 7, "ro", "0", 0), Scalar("6EFF", 7, "ro", "0", 0),
            Scalar("6001", 5, "ro", "0", 0), Compact("61E2", "5", "ro"));
        var issues = Check(text);
        issues.Where(i => i.Code == "PRF002").Select(i => i.Section).Should().BeEquivalentTo("6416", "6EFF");
        issues.Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "61E2");
    }

    [Fact]
    public void ValidateString_LogicalPdo_SkipsOtherBanksAndChecksOnlyItsOwnSlot()
    {
        var text = Device("0xFFFF0194", Scalar("67FF", 7, "ro", "0x00020194", 0),
            Scalar("6FFF", 7, "ro", "0x00020194", 0),
            "[1800]\nObjectType=9\n" + Scalar("1800sub2", 5, "rw", null, 0),
            "[1840]\nObjectType=9\n" + Scalar("1840sub1", 7, "rw", "0x181", 0),
            "[1A00]\nObjectType=9\n" + Scalar("1A00sub0", 5, "ro", "2", 0)
            + Scalar("1A00sub1", 7, "rw", "0x61300120", 0) + Scalar("1A00sub2", 7, "rw", "0x61500108", 0));
        Check(text).Should().ContainSingle().Which.Section.Should().Be("1840sub1");
    }

    private static string Compact(string index, string type, string access, string? value = null)
        => "[" + index + "]\nObjectType=8\nCompactSubObj=1\nDataType=" + type + "\nAccessType=" + access + "\n"
            + (value is null ? "" : "DefaultValue=" + value + "\n");
}
