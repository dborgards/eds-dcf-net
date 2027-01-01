namespace EdsDcfNet.Tests;

using EdsDcfNet.Compatibility;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;

public class CanOpenFdChannelComparisonTests
{
    private static readonly CanOpenFdChannel Channel = new(5, 0xA000, 0xA00F, 16, 0x0100, 4,
        new(UsdoAccess.ReadWrite, ProcessDataAccess.Both, ProcessDataAccess.Both));

    [Fact]
    public void EquivalentModificationSpellingsCompareEqual()
    {
        var before = CanOpenFile.Xdc.ReadString(Probe);
        var numeric = Probe.Replace("modification=\"true\"", "modification=\"1\"")
            .Replace("modification=\"false\"", "modification=\"0\"");
        CanOpenCompatibility.Compare(before, CanOpenFile.Xdc.ReadString(numeric)).Should().BeEmpty();
    }

    [Fact]
    public void DataElementChangesIncludeUnitsAndTriStateModification()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var interval = after.ObjectDictionary.Objects[0x1017];
        interval.FdAccess = interval.FdAccess! with { Unit = "s", Modification = false };
        var vendor = after.ObjectDictionary.Objects[0x1018].SubObjects[1];
        vendor.FdAccess = vendor.FdAccess! with { Unit = "id", Modification = null };
        var xdc = CanOpenFile.Xdc.ReadString(Probe);
        var other = CanOpenFile.Xdc.ReadString(Probe);
        other.ObjectDictionary.Objects[0x1017].FdAccess = interval.FdAccess;
        other.ObjectDictionary.Objects[0x1018].SubObjects[1].FdAccess = vendor.FdAccess;
        Check(CanOpenCompatibility.Compare(before, after));
        Check(CanOpenCompatibility.Compare(xdc, other));
        Check(CanOpenCompatibility.CompareFor(before, after, xdc));

        static void Check(IReadOnlyList<CompatibilityFinding> changes)
        {
            changes.Should().HaveCount(4).And.OnlyContain(f => f.Rule.Id == "CMP021");
            changes.Should().Contain(f => f.Index == 0x1017 && f.SubIndex == null &&
                f.Attribute == "unit" && f.Baseline == "ms" && f.Candidate == "s");
            changes.Should().Contain(f => f.Index == 0x1017 && f.Attribute == "modification" &&
                f.Baseline == "true" && f.Candidate == "false");
            changes.Should().Contain(f => f.Index == 0x1018 && f.SubIndex == 1 &&
                f.Attribute == "unit" && f.Baseline == "" && f.Candidate == "id");
            changes.Should().Contain(f => f.Index == 0x1018 && f.SubIndex == 1 &&
                f.Attribute == "modification" && f.Baseline == "false" && f.Candidate == "");
        }
    }

    [Fact]
    public void EqualCountChangesAreVisibleInAllComparisons()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var xdc = CanOpenFile.Xdc.ReadString(Probe);
        var other = CanOpenFile.Xdc.ReadString(Probe);
        var changed = Channel with { MaxNumber = 15 };
        before.DeviceInfo.Fd!.Channels.Add(Channel);
        after.DeviceInfo.Fd!.Channels.Add(changed);
        xdc.DeviceInfo.Fd!.Channels.Add(Channel);
        other.DeviceInfo.Fd!.Channels.Add(changed);
        var roundTrip = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(after));
        CanOpenCompatibility.Compare(after, roundTrip).Should().BeEmpty();
        Check(CanOpenCompatibility.Compare(before, roundTrip));
        Check(CanOpenCompatibility.Compare(xdc, other));
        Check(CanOpenCompatibility.CompareFor(before, after, xdc));

        static void Check(IReadOnlyList<CompatibilityFinding> findings)
        {
            var change = findings.Should().ContainSingle().Which;
            change.Attribute.Should().Be("networkVariableChannel_A000");
            change.Rule.Id.Should().Be("CMP021");
            change.Baseline.Should().Be("A000-A00F dataType=0005 maxNumber=16 addressOffset=00000100 byteAlignment=4 accessUSDO=rw accessPDO=tr accessSRDO=trx");
            change.Candidate.Should().Be(change.Baseline.Replace("maxNumber=16", "maxNumber=15"));
        }
    }

    [Fact]
    public void EveryChannelFieldIsComparedIndependently()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        before.DeviceInfo.Fd!.Channels.Add(Channel);
        var channels = after.DeviceInfo.Fd!.Channels;
        channels.Add(Channel);
        Check(Channel with { DataType = 6 }, "dataType=0006");
        Check(Channel with { EndIndex = 0xAFFF }, "A000-AFFF");
        Check(Channel with { MaxNumber = uint.MaxValue }, "maxNumber=4294967295");
        Check(Channel with { AddressOffset = uint.MaxValue }, "addressOffset=FFFFFFFF");
        Check(Channel with { ByteAlignment = null }, "byteAlignment= ");
        Check(Channel with { ByteAlignment = 0 }, "byteAlignment=0");
        Check(Channel with { Access = Channel.Access with { Usdo = UsdoAccess.ReadOnly } }, "accessUSDO=ro");
        Check(Channel with { Access = Channel.Access with { Usdo = UsdoAccess.WriteOnly } }, "accessUSDO=wo");
        Check(Channel with { Access = Channel.Access with { Pdo = ProcessDataAccess.Transmit } }, "accessPDO=t ");
        Check(Channel with { Access = Channel.Access with { Pdo = ProcessDataAccess.Receive } }, "accessPDO=r ");
        Check(Channel with { Access = Channel.Access with { Srdo = ProcessDataAccess.Transmit } }, "accessSRDO=tx");
        Check(Channel with { Access = Channel.Access with { Srdo = ProcessDataAccess.Receive } }, "accessSRDO=rx");
        Check(Channel with { Access = new(null, null) }, "accessUSDO= accessPDO= accessSRDO=");
        Check(Channel with { Access = new(UsdoAccess.None, ProcessDataAccess.None, ProcessDataAccess.None) },
            "accessUSDO=no accessPDO=no accessSRDO=no");

        void Check(CanOpenFdChannel candidate, string expected)
        {
            channels[0] = candidate;
            CanOpenCompatibility.Compare(before, after).Should().ContainSingle().Which.Candidate.Should().Contain(expected);
        }
    }

    [Fact]
    public void ReorderingAndDuplicateStartsCannotHideOrCreateChanges()
    {
        var before = CanOpenFile.Xdd.ReadString(Description);
        var after = CanOpenFile.Xdd.ReadString(Description);
        var other = Channel with { StartIndex = 0xA010, EndIndex = 0xA01F };
        var left = before.DeviceInfo.Fd!.Channels;
        var right = after.DeviceInfo.Fd!.Channels;
        left.AddRange(new[] { Channel, other });
        right.AddRange(new[] { other, Channel });
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();
        left[1].Should().Be(other);
        right[0].Should().Be(other);
        right[0] = other with { StartIndex = 0xA011 };
        var moves = CanOpenCompatibility.Compare(before, after);
        moves.Select(f => f.Attribute).Should().Equal("networkVariableChannel_A010", "networkVariableChannel_A011");
        moves[0].Candidate.Should().BeEmpty();
        moves[1].Baseline.Should().BeEmpty();
        left[1] = right[0] = Channel with { MaxNumber = 1 };
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();
        right.RemoveAt(0);
        CanOpenCompatibility.Compare(before, after).Should().ContainSingle().Which.Baseline.Should().Contain(" | ");
    }

    [Fact]
    public void ClassicDynamicSegmentsRemainOutOfScope()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.eds");
        var before = CanOpenFile.Eds.ReadFile(path);
        var after = CanOpenFile.Eds.ReadFile(path);
        after.DynamicChannels = new() { Segments = { new() { Type = 5, Range = "A000-A00F" } } };
        CanOpenCompatibility.Compare(before, after).Should().BeEmpty();
    }
}
