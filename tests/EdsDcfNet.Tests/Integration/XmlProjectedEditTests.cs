namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;

public sealed class XmlProjectedEditTests
{
    private static string Load(string name = "lf.xdd")
        => File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", name));

    [Fact]
    public void ScalarEdits_KeepOtherIdentityEntriesAndCallerLists()
    {
        var text = Load().Replace("<co:orderNumber>", "<co:orderNumber readOnly='false'>")
            .Replace("</co:orderNumber>", "</co:orderNumber><co:orderNumber>Other</co:orderNumber>")
            .Replace("</co:version>", "</co:version><co:version versionType='HW'>H</co:version>");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.OrderCode = "OC&2";
        model.DeviceInfo.RevisionNumber = 7;

        var result = CanOpenFile.Xdd.UpdateString(text, model, CanOpenWriteOptions.Validated);

        result.Should().Be(text.Replace("SVC-100", "OC&amp;2").Replace(">65538<", ">7<"));
        model.DeviceInfo.OrderNumbers[0].Value.Should().Be("SVC-100");
        model.DeviceInfo.Versions[0].Value.Should().Be("65538");
        var read = CanOpenFile.Xdd.ReadString(result);
        read.DeviceInfo.OrderCode.Should().Be("OC&2");
        read.DeviceInfo.RevisionNumber.Should().Be(7);
        CanOpenFile.Xdd.UpdateString(result, model).Should().BeSameAs(result);
        model.DeviceInfo.OrderCode = "Another";
        CanOpenFile.Xdd.UpdateString(result, model).Should().Be(result.Replace("OC&amp;2", "Another"));
    }

    [Fact]
    public void RebuiltModel_UsesSuppliedSourceAsBaselineAndKeepsNewSubObjects()
    {
        var text = Load();
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.XmlIdentityBaseline = null;
        model.DeviceInfo.OrderCode = "Changed";
        var record = new CanOpenObject { Index = 0x2001, ObjectType = 9, ParameterName = "Added", SubNumber = 1 };
        record.SubObjects.Add(0, new CanOpenSubObject { SubIndex = 0, ParameterName = "Count", DataType = 5, DefaultValue = "0" });
        model.ObjectDictionary.Objects.Add(record.Index, record);
        model.ObjectDictionary.ManufacturerObjects.Add(record.Index);
        var updated = CanOpenFile.Xdd.UpdateString(text, model);
        updated.Should().Contain("Changed").And.Contain("Added").And.Contain("Count");
    }

    [Fact]
    public void TabIndentedSource_NewRecordsAndTheirMembersFollowAdjacentDepth()
    {
        var text = Load("comments.xdd");
        var model = CanOpenFile.Xdd.ReadString(text);
        foreach (var index in new ushort[] { 0x2001, 0x2002 })
        {
            var record = new CanOpenObject { Index = index, ObjectType = 9, ParameterName = "Added", SubNumber = 1 };
            record.SubObjects.Add(0, new CanOpenSubObject { SubIndex = 0, ParameterName = "Count", DataType = 5, DefaultValue = "0" });
            model.ObjectDictionary.Objects.Add(index, record);
            model.ObjectDictionary.ManufacturerObjects.Add(index);
        }
        var updated = CanOpenFile.Xdd.UpdateString(text, model);
        foreach (var index in new[] { "2001", "2002" })
            updated.Should().Contain("\n\t\t\t\t\t<CANopenObject index=\"" + index + "\"");
        updated.Should().Contain("\n\t\t\t\t\t\t<CANopenSubObject subIndex=\"00\" name=\"Count\"")
            .And.Contain("\n\t\t\t\t\t</CANopenObject>");
    }

    [Fact]
    public void Verification_FlagsLostRevisionAndMissingTargets()
    {
        var original = new ElectronicDataSheet();
        var edited = new ElectronicDataSheet();
        var saved = new ElectronicDataSheet();
        Action verify = () => XmlUpdateRules.Verify(original, edited, saved, (message, inner) => new XddWriteException(message, inner!));
        edited.DeviceInfo.RevisionNumber = 5;
        verify.Should().Throw<XddWriteException>().WithMessage("*RevisionNumber*");
        saved.DeviceInfo.RevisionNumber = 5;
        var obj = new CanOpenObject();
        edited.ObjectDictionary.Objects.Add(0x2000, obj);
        verify.Should().Throw<XddWriteException>().WithMessage("*0x2000*");
        saved.ObjectDictionary.Objects.Add(0x2000, new CanOpenObject());
        obj.SubObjects.Add(1, new CanOpenSubObject());
        verify.Should().Throw<XddWriteException>().WithMessage("*0x2000:01*");
    }

    [Fact]
    public void XdcScalarEdits_KeepCommissioningAndApplyZeroRevision()
    {
        var text = Load("crlf.xdc");
        var model = CanOpenFile.Xdc.ReadString(text);
        model.DeviceInfo.OrderCode = "OC-2";
        model.DeviceInfo.RevisionNumber = 0;
        var updated = CanOpenFile.Xdc.UpdateString(text, model);
        updated.Should().Be(text.Replace("SVC-100", "OC-2").Replace(">65538<", ">0<"));
    }

    [Fact]
    public void NoFirmware_AddsOneAndPreservesHardware()
    {
        var text = Load().Replace("versionType=\"FW\"", "versionType=\"HW\"");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.RevisionNumber = uint.MaxValue;
        var updated = CanOpenFile.Xdd.UpdateString(text, model);
        var info = CanOpenFile.Xdd.ReadString(updated).DeviceInfo;
        info.Versions.Should().HaveCount(2);
        info.Versions[0].Type.Should().Be(DeviceVersionType.Hardware);
        info.RevisionNumber.Should().Be(uint.MaxValue);
    }

    [Fact]
    public void NoIdentityLists_UseNormalWriterFallback()
    {
        var text = Load().Replace("<co:orderNumber>SVC-100</co:orderNumber>", "")
            .Replace("<co:version versionType=\"FW\">65538</co:version>", "");
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.OrderCode = "New";
        model.DeviceInfo.RevisionNumber = 42;
        var info = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.UpdateString(text, model)).DeviceInfo;
        info.OrderCode.Should().Be("New");
        info.RevisionNumber.Should().Be(42);
    }

    [Fact]
    public void IndependentListEdits_ArePreservedEvenWithStaleMirrors()
    {
        var text = Load();
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.OrderNumbers[0].Value = "NEW";
        model.DeviceInfo.Versions[0].Value = "0009";
        var edited = CanOpenFile.Xdd.UpdateString(text, model);
        edited.Should().Be(text.Replace("SVC-100", "NEW").Replace(">65538<", ">0009<"));
        model.DeviceInfo.OrderCode = "NEW";
        model.DeviceInfo.RevisionNumber = 9;
        CanOpenFile.Xdd.UpdateString(text, model).Should().Be(edited);
    }

    [Theory]
    [InlineData("two", "RevisionNumber")]
    [InlineData("text", "RevisionNumber")]
    [InlineData("conflict", "RevisionNumber")]
    [InlineData("order", "OrderCode")]
    [InlineData("trim", "OrderCode")]
    public void AmbiguousOrLossyEdits_NameTheProperty(string scenario, string property)
    {
        var text = Load();
        var model = CanOpenFile.Xdd.ReadString(text);
        model.DeviceInfo.OrderCode = scenario == "trim" ? " value " : "NEW";
        model.DeviceInfo.RevisionNumber = 7;
        if (scenario == "two")
            model.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = "2" });
        if (scenario == "text") model.DeviceInfo.Versions[0].Value = "v1.0";
        if (scenario == "conflict") model.DeviceInfo.Versions[0].Value = "8";
        if (scenario == "order") model.DeviceInfo.OrderNumbers[0].Value = "different";
        Action update = () => CanOpenFile.Xdd.UpdateString(text, model);
        update.Should().Throw<XddWriteException>().WithMessage("*" + property + "*");
    }

    [Theory]
    [InlineData(AccessType.ReadWriteInput)]
    [InlineData(AccessType.ReadWriteOutput)]
    public void LostAccess_ThrowsEvenWhenCanonicalXmlIsUnchanged(AccessType access)
    {
        var text = Load();
        var model = CanOpenFile.Xdd.ReadString(text);
        model.ObjectDictionary.Objects[0x2000].AccessType = access;
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Should().Contain(d => d.Path.Contains("0x2000", StringComparison.Ordinal)
            && d.Path.EndsWith(".AccessType", StringComparison.Ordinal));
        Action update = () => CanOpenFile.Xdd.UpdateString(text, model);
        update.Should().Throw<XddWriteException>().WithMessage("*AccessType*0x2000*");
    }

    [Fact]
    public void XdcLostSubObjectAccess_ThrowsAlongsideAnotherEdit()
    {
        var text = Load("crlf.xdc");
        var model = CanOpenFile.Xdc.ReadString(text);
        model.DeviceCommissioning.NodeId = 7;
        model.ObjectDictionary.Objects[0x1018].SubObjects[1].AccessType = AccessType.ReadWriteInput;
        Action update = () => CanOpenFile.Xdc.UpdateString(text, model);
        update.Should().Throw<XdcWriteException>().WithMessage("*AccessType*0x1018:01*");
    }

    [Fact]
    public void InheritedDefault_RemovingOnlyTheProjectionWouldRestoreIt()
    {
        var text = Load().Replace("</co:DeviceFunction>", "</co:DeviceFunction>" +
            "<co:ApplicationProcess><parameterList><parameter uniqueID='P1' access='readWrite'>" +
            "<INT/><defaultValue value='5'/></parameter></parameterList></co:ApplicationProcess>")
            .Replace("defaultValue=\"0\" lowLimit", "uniqueIDRef='P1' lowLimit");
        var model = CanOpenFile.Xdd.ReadString(text);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.DefaultValue.Should().Be("5");
        obj.DefaultValue = null;
        Action update = () => CanOpenFile.Xdd.UpdateString(text, model);
        update.Should().Throw<XddWriteException>().WithMessage("*DefaultValue*0x2000*");
        model.ApplicationProcess!.ParameterList[0].DefaultValue = null;
        var updated = CanOpenFile.Xdd.UpdateString(text, model);
        CanOpenFile.Xdd.ReadString(updated).ObjectDictionary.Objects[0x2000].DefaultValue.Should().BeNull();
    }
}
