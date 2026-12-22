namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Models;

public sealed class CompactExpansionTests
{
    private static string Source(string file)
    {
        var text = File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", file));
        return text[..text.IndexOf("[2000]", StringComparison.Ordinal)] +
            "[2000]\nParameterName=Compact\nObjectType=0x8\nDataType=0x0007\n" +
            "AccessType=rw\nPDOMapping=0\nLowLimit=1\nHighLimit=9\nCompactSubObj=2\n";
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpandedMembers_RetainLimitsOnReadAndUpdate(bool dcf)
    {
        var text = Source(dcf ? "lf.dcf" : "lf.eds");
        if (dcf)
        {
            var model = CanOpenFile.Dcf.ReadString(text);
            CanOpenFile.Dcf.WriteToString(model).Should().NotContain("[2000sub");
            CanOpenFile.Dcf.UpdateString(text, model).Should().BeSameAs(text);
            Expand(model.ObjectDictionary.Objects[0x2000]);
            var updated = CanOpenFile.Dcf.UpdateString(text, model, CanOpenWriteOptions.Validated);
            Check(CanOpenFile.Dcf.ReadString(updated).ObjectDictionary.Objects[0x2000]);
        }
        else
        {
            var model = CanOpenFile.Eds.ReadString(text);
            CanOpenFile.Eds.WriteToString(model).Should().NotContain("[2000sub");
            CanOpenFile.Eds.UpdateString(text, model).Should().BeSameAs(text);
            Expand(model.ObjectDictionary.Objects[0x2000]);
            var updated = CanOpenFile.Eds.UpdateString(text, model, CanOpenWriteOptions.Validated);
            Check(CanOpenFile.Eds.ReadString(updated).ObjectDictionary.Objects[0x2000]);
        }

        static void Check(CanOpenObject obj)
        {
            obj.CompactSubObj.Should().BeNull();
            obj.LowLimit.Should().BeNullOrEmpty();
            obj.HighLimit.Should().BeNullOrEmpty();
            obj.SubNumber.Should().Be(3);
            CheckLimits(obj);
        }
    }

    private static void Expand(CanOpenObject obj)
    {
        CheckLimits(obj);
        obj.CompactSubObj = null;
        obj.SubNumber = 3;
    }

    private static void CheckLimits(CanOpenObject obj)
    {
        obj.SubObjects[0].LowLimit.Should().BeNullOrEmpty();
        obj.SubObjects[0].HighLimit.Should().BeNullOrEmpty();
        foreach (byte index in new byte[] { 1, 2 })
        {
            obj.SubObjects[index].LowLimit.Should().Be("1");
            obj.SubObjects[index].HighLimit.Should().Be("9");
        }
    }

    [Fact]
    public void ExplicitSectionsAndOverrides_KeepIndependentLimitsAtMaxValue()
    {
        var text = Source("lf.eds").Replace("CompactSubObj=2", "CompactSubObj=255") +
            "[2000sub1]\nParameterName=Compact1\nObjectType=7\nDataType=7\nAccessType=rw\nPDOMapping=0\n";
        var model = CanOpenFile.Eds.ReadString(text);
        var members = model.ObjectDictionary.Objects[0x2000].SubObjects;
        members.Should().NotContainKey(255);
        members[254].HighLimit.Should().Be("9");
        members[254].HighLimit = null;
        members[2].LowLimit = "2";

        var written = CanOpenFile.Eds.WriteToString(model);
        written.Should().Contain("[2000sub1]").And.Contain("[2000sub2]").And.Contain("[2000subFE]")
            .And.NotContain("[2000sub3]");
        var saved = CanOpenFile.Eds.ReadString(written).ObjectDictionary.Objects[0x2000].SubObjects;
        saved[1].LowLimit.Should().BeNullOrEmpty();
        saved[1].HighLimit.Should().BeNullOrEmpty();
        saved[2].LowLimit.Should().Be("2");
        saved[254].HighLimit.Should().BeNullOrEmpty();
        saved[254].LowLimit.Should().Be("1");
    }

    [Theory]
    [InlineData("Value")]
    [InlineData("Denotation")]
    public void Expansion_CountsOnlyPopulatedRemainingIndexes(string suffix)
    {
        var section = "[2000" + suffix + "]\n";
        var text = Source("lf.dcf") + section + "NrOfEntries=2\n1=4\n9=1\n" +
            "0=zero\n255=reserved\nVendor=test\n8=\n";
        var model = CanOpenFile.Dcf.ReadString(text);
        Expand(model.ObjectDictionary.Objects[0x2000]);

        var updated = CanOpenFile.Dcf.UpdateString(text, model);

        updated.Should().Contain(section + "NrOfEntries=1\n9=1\n0=zero\n255=reserved\nVendor=test\n8=");
        var saved = CanOpenFile.Dcf.ReadString(updated);
        var member = saved.ObjectDictionary.Objects[0x2000].SubObjects[1];
        (suffix == "Value" ? member.ParameterValue : member.Denotation).Should().Be("4");
        CanOpenFile.Dcf.UpdateString(updated, saved).Should().BeSameAs(updated);
    }
}
