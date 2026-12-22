namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;

public class IniEditTests
{
    private static string Load(string name)
        => File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", name));

    [Theory]
    [InlineData("lf.eds", false)]
    [InlineData("lf.eds", true)]
    [InlineData("lf.dcf", false)]
    [InlineData("lf.dcf", true)]
    public void DeleteOrReindex_OnlyKeepsCommentsOutsideTheRemovedSection(string file, bool reindex)
    {
        var source = Load(file).Replace("[6000]", "; apart\n\n; in front\n[6000]\n; inside")
            .Replace("[6040]", "; after\n\n; next\n[6040]");
        string updated;
        if (file == "lf.dcf")
        {
            var model = CanOpenFile.Dcf.ReadString(source);
            Edit(model.ObjectDictionary);
            updated = CanOpenFile.Dcf.UpdateString(source, model);
        }
        else
        {
            var model = CanOpenFile.Eds.ReadString(source);
            Edit(model.ObjectDictionary);
            updated = CanOpenFile.Eds.UpdateString(source, model);
        }

        updated.Should().Contain("; apart").And.Contain("; next\n[6040]")
            .And.NotContain("[6000]").And.NotContain("; in front").And.NotContain("; inside").And.NotContain("; after");
        updated.Contains("[6001]", StringComparison.Ordinal).Should().Be(reindex);

        void Edit(ObjectDictionary dictionary)
        {
            var obj = dictionary.Objects[0x6000];
            dictionary.Objects.Remove(0x6000);
            dictionary.OptionalObjects.Remove(0x6000);
            if (reindex)
            {
                obj.Index = 0x6001;
                dictionary.Objects.Add(obj.Index, obj);
                dictionary.OptionalObjects.Add(obj.Index);
            }
        }
    }

    [Theory]
    [InlineData("DeviceComissioning", "0x05", "0x2F")]
    [InlineData("DeviceCommissioning", "0X005", "0X02F")]
    [InlineData("DeviceComissioning", "0x0a", "0x2f")]
    [InlineData("DeviceComissioning", "05", "057")]
    [InlineData("DeviceComissioning", "0005", "0057")]
    [InlineData("DeviceComissioning", "+5", "+47")]
    [InlineData("DeviceComissioning", "5", "47")]
    public void DcfCommissioning_KeepsNotationAndWhitespace(string name, string before, string after)
    {
        var source = Load("lf.dcf").Replace("DeviceComissioning", name)
            .Replace("NodeID=5", "  nodeID = " + before + "\t ")
            .Replace("Baudrate=250", "Baudrate=0x00fa")
            .Replace("NetNumber=1", "NetNumber=0X01\nLSS_SerialNumber=01")
            .Replace("NodeName=Valve 5", "NodeName=0x05");
        var model = CanOpenFile.Dcf.ReadString(source);
        var dc = model.DeviceCommissioning;
        dc.NodeId = 47;
        dc.Baudrate = 500;
        dc.NetNumber = uint.MaxValue;
        dc.LssSerialNumber = 8;
        dc.NodeName = "20";

        CanOpenFile.Dcf.UpdateString(source, model).Should().Be(source
            .Replace("nodeID = " + before, "nodeID = " + after)
            .Replace("Baudrate=0x00fa", "Baudrate=0x01f4")
            .Replace("NetNumber=0X01", "NetNumber=0XFFFFFFFF")
            .Replace("LSS_SerialNumber=01", "LSS_SerialNumber=010")
            .Replace("NodeName=0x05", "NodeName=20"));
    }

    [Theory]
    [InlineData("lf.eds")]
    [InlineData("lf.dcf")]
    public void ObjectLinks_RespectEachLinesRadixAndCase(string file)
    {
        var source = Load(file) + "\n[2000ObjectLinks]\nObjectLinks=0x03\n1 = 4096\n2=0X000a\n3=010\n";
        string result;
        if (file == "lf.dcf")
        {
            var model = CanOpenFile.Dcf.ReadString(source);
            Change(model.ObjectDictionary);
            result = CanOpenFile.Dcf.UpdateString(source, model);
        }
        else
        {
            var model = CanOpenFile.Eds.ReadString(source);
            Change(model.ObjectDictionary);
            result = CanOpenFile.Eds.UpdateString(source, model);
        }

        result.Should().Contain("[2000ObjectLinks]\nObjectLinks=0x04\n1 = 4097\n2=0X00af\n3=077\n4=0x2001");

        static void Change(ObjectDictionary dictionary)
        {
            var links = dictionary.Objects[0x2000].ObjectLinks;
            links[0] = 4097;
            links[1] = 0xaf;
            links[2] = 63;
            links.Add(0x2001);
        }
    }

    [Theory]
    [InlineData("VendorObjectLinks", "1")]
    [InlineData("02000ObjectLinks", "1")]
    [InlineData("2001ObjectLinks", "1")]
    [InlineData("2000ObjectLinks", "2")]
    [InlineData("2000ObjectLinks", "Vendor")]
    public void LookAlikeVendorKeys_AreNotInterpretedAsNumbers(string section, string key)
    {
        var model = CanOpenFile.Eds.ReadString(Load("lf.eds"));
        model.ObjectDictionary.Objects[0x2000].ObjectLinks.Add(0x1000);
        IniUpdateRules.IsNumber(model, section, key).Should().BeFalse();
    }

    [Fact]
    public void InvalidOldNumber_UsesCanonicalReplacement()
    {
        IniUpdateRules.FormatNumber("invalid", "0x1").Should().Be("0x1");
        IniUpdateRules.FormatNumber("12", "0x1").Should().Be("1");
        IniUpdateRules.FormatNumber("0-", "0x1").Should().Be("0x1");
    }

    private static string Compact(string file) => Load(file)
        .Replace("[2000]\nParameterName=Valve Setpoint\nObjectType=0x7",
            "[2000]\nParameterName=Compact\nObjectType=0x8\nCompactSubObj=3");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void EdsCompactRemoval_ExplainsWhyMemberWouldReturn(byte index)
    {
        var source = Compact("lf.eds");
        var model = CanOpenFile.Eds.ReadString(source);
        model.ObjectDictionary.Objects[0x2000].SubObjects.Remove(index).Should().BeTrue();
        Action action = () => CanOpenFile.Eds.UpdateString(source, model);
        action.Should().Throw<EdsWriteException>().WithMessage("*CompactSubObj*0x2000:*");
    }

    [Fact]
    public void DcfCompactRemoval_RejectsHoleButAcceptsShorterTemplate()
    {
        var source = Compact("lf.dcf");
        var model = CanOpenFile.Dcf.ReadString(source);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.SubObjects.Remove(3).Should().BeTrue();
        model.DeviceInfo.ProductName = "Also changed";
        Action action = () => CanOpenFile.Dcf.UpdateString(source, model);
        action.Should().Throw<DcfWriteException>().WithMessage("*CompactSubObj*0x2000:03*");

        obj.CompactSubObj = 2;
        obj.SubObjects[0].DefaultValue = "2";
        var result = CanOpenFile.Dcf.UpdateString(source, model);
        CanOpenFile.Dcf.ReadString(result).ObjectDictionary.Objects[0x2000].SubObjects.Should().NotContainKey(3);
    }

    [Fact]
    public void EdsClearingTemplate_AllowsGapAndPreservesSurvivingMembers()
    {
        var source = Compact("lf.eds");
        var model = CanOpenFile.Eds.ReadString(source);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.SubObjects.Remove(2).Should().BeTrue();
        obj.CompactSubObj = null;
        var result = CanOpenFile.Eds.UpdateString(source, model);
        result.Should().NotContain("CompactSubObj=");
        CanOpenFile.Eds.ReadString(result).ObjectDictionary.Objects[0x2000].SubObjects.Keys
            .Should().BeEquivalentTo(new byte[] { 0, 1, 3 });
    }

    [Fact]
    public void MaximumCompactRange_RejectsRemovalAtFeButAllowsRemovingExplicitFf()
    {
        var source = Compact("lf.eds").Replace("CompactSubObj=3", "CompactSubObj=254") +
            "\n[2000subFF]\nParameterName=Outside\nObjectType=7\nDataType=5\nAccessType=ro\n";
        var model = CanOpenFile.Eds.ReadString(source);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.SubObjects.Remove(255).Should().BeTrue();
        CanOpenFile.Eds.UpdateString(source, model).Should().NotContain("[2000subFF]");
        obj.SubObjects.Remove(254).Should().BeTrue();
        Action action = () => CanOpenFile.Eds.UpdateString(source, model);
        action.Should().Throw<EdsWriteException>().WithMessage("*0x2000:FE*");
    }

    [Fact]
    public void ValidatedCommissioningAndLinks_KeepNotationAtMaximumValues()
    {
        var source = Load("lf.dcf").Replace("NodeID=5", "NodeID=0X05") + "\n[2000ObjectLinks]\nObjectLinks=1\n1=4096\n";
        var model = CanOpenFile.Dcf.ReadString(source);
        model.DeviceCommissioning.NodeId = 127;
        model.ObjectDictionary.Objects[0x2000].ObjectLinks[0] = ushort.MaxValue;
        var result = CanOpenFile.Dcf.UpdateString(source, model, CanOpenWriteOptions.Validated);
        result.Should().Contain("NodeID=0X7F").And.Contain("1=65535");
    }

    [Fact]
    public void NewCompactObject_DoesNotRequireAlreadyExpandedMembers()
    {
        var source = Load("lf.eds");
        var model = CanOpenFile.Eds.ReadString(source);
        model.ObjectDictionary.ManufacturerObjects.Add(0x2001);
        model.ObjectDictionary.Objects.Add(0x2001, new CanOpenObject
        {
            Index = 0x2001, ParameterName = "New", ObjectType = 8, DataType = 5, CompactSubObj = 2
        });
        CanOpenFile.Eds.UpdateString(source, model).Should().Contain("CompactSubObj=2");
    }

    [Fact]
    public void RebuiltCompactTemplate_CanOmitMembersAtAnExistingIndex()
    {
        var source = Compact("lf.eds");
        var model = CanOpenFile.Eds.ReadString(source);
        var previous = model.ObjectDictionary.Objects[0x2000];
        var replacement = new CanOpenObject
        {
            Index = previous.Index, ParameterName = previous.ParameterName, ObjectType = previous.ObjectType,
            CompactSubObj = previous.CompactSubObj, DataType = previous.DataType, AccessType = previous.AccessType,
            PdoMappingMode = previous.PdoMappingMode, DefaultValue = previous.DefaultValue,
            LowLimit = previous.LowLimit, HighLimit = previous.HighLimit
        };
        model.ObjectDictionary.Objects[0x2000] = replacement;
        CanOpenFile.Eds.UpdateString(source, model).Should().BeSameAs(source);

        replacement.SubObjects[1] = previous.SubObjects[1];
        replacement.SubObjects[1].ParameterName = "Override";
        var updated = CanOpenFile.Eds.UpdateString(source, model);
        var members = CanOpenFile.Eds.ReadString(updated).ObjectDictionary.Objects[0x2000].SubObjects;
        members[1].ParameterName.Should().Be("Override");
        members.Keys.Should().BeEquivalentTo(new byte[] { 0, 1, 2, 3 });
    }

    [Fact]
    public void ClonedCompactObject_StillDetectsRemovalOfAllMembers()
    {
        var source = Compact("lf.dcf");
        var model = CanOpenFile.Dcf.ReadString(source);
        var clone = ModelCloner.CloneObject(model.ObjectDictionary.Objects[0x2000]);
        model.ObjectDictionary.Objects[0x2000] = clone;
        clone.SubObjects.Clear();
        Action action = () => CanOpenFile.Dcf.UpdateString(source, model);
        action.Should().Throw<DcfWriteException>().WithMessage("*CompactSubObj*0x2000:00*");
    }

    [Fact]
    public void DcfBlankComment_CanBeEditedAndCleared()
    {
        var source = Load("lf.dcf").Replace("Lines=0", "Lines=2\nLine1=first\nLine2 =  \nLine3=extra");
        var model = CanOpenFile.Dcf.ReadString(source);
        var lines = model.Comments!.CommentLines;
        lines[2].Should().BeEmpty();
        lines.Should().NotContainKey(3);
        model.Comments.RemainingEntries.Should().ContainKey("Line3").And.NotContainKey("Line2");
        lines[1] = "";
        lines[2] = "second";
        var result = CanOpenFile.Dcf.UpdateString(source, model);
        result.Should().Contain("Line1=\nLine2 =second  \nLine3=extra");
    }
}
