namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Writers;

public sealed class XmlConvertedModelTests
{
    private static string Source(string file)
        => File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", file)).Replace("\r\n", "\n");

    [Fact]
    public void EdsToXdd_AbsentDefaultsAndDirectionalAccess_AllowRepeatedSaves()
    {
        var model = CanOpenFile.Eds.ReadString(Source("lf.eds"));
        var xml = CanOpenFile.Xdd.WriteToString(model);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1018].DefaultValue.Should().BeEmpty();
        objects[0x6040].AccessType.Should().Be(AccessType.ReadWriteOutput);
        CanOpenFile.Xdd.ReadString(xml).ObjectDictionary.Objects[0x6040].AccessType.Should().Be(AccessType.ReadWrite);

        CanOpenFile.Xdd.UpdateString(xml, model).Should().BeSameAs(xml);
        objects[0x2000].DefaultValue = "";
        var updated = CanOpenFile.Xdd.UpdateString(xml, model, CanOpenWriteOptions.Validated);
        CanOpenFile.Xdd.ReadString(updated).ObjectDictionary.Objects[0x2000].DefaultValue.Should().BeNull();
        CanOpenFile.Xdd.UpdateString(updated, model).Should().BeSameAs(updated);
        objects[0x6040].AccessType.Should().Be(AccessType.ReadWriteOutput);
    }

    [Theory]
    [InlineData("rwr", AccessType.ReadWriteOutput)]
    [InlineData("rww", AccessType.ReadWriteInput)]
    public void DcfToXdc_ImportedSubAccess_AllowsCommissioningEditButRejectsDirectionChange(
        string access, AccessType edit)
    {
        var ini = Source("lf.dcf").Replace("AccessType=ro\nDefaultValue=0x00000001", "AccessType=" + access);
        var model = CanOpenFile.Dcf.ReadString(ini);
        var xml = CanOpenFile.Xdc.WriteToString(model);
        CanOpenFile.Xdc.UpdateString(xml, model).Should().BeSameAs(xml);

        model.DeviceCommissioning.NodeId = 127;
        var updated = CanOpenFile.Xdc.UpdateString(xml, model, CanOpenWriteOptions.Validated);
        CanOpenFile.Xdc.ReadString(updated).DeviceCommissioning.NodeId.Should().Be(127);

        model.ObjectDictionary.Objects[0x1018].SubObjects[1].AccessType = edit;
        Action update = () => CanOpenFile.Xdc.UpdateString(updated, model);
        update.Should().Throw<XdcWriteException>().WithMessage("*AccessType*0x1018:01*");
    }

    [Fact]
    public void ImportedDirection_RequiresAnExistingReadWriteProjection()
    {
        var text = Source("lf.eds");
        var model = CanOpenFile.Eds.ReadString(text);
        var different = CanOpenFile.Eds.ReadString(text.Replace("AccessType=rww", "AccessType=ro"));
        var xml = CanOpenFile.Xdd.WriteToString(different);

        Action update = () => CanOpenFile.Xdd.UpdateString(xml, model);
        update.Should().Throw<XddWriteException>().WithMessage("*AccessType*");
    }

    [Fact]
    public void ImportedDirection_DoesNotExcuseALostTarget()
    {
        var model = CanOpenFile.Eds.ReadString(Source("lf.eds"));
        var xml = CanOpenFile.Xdd.WriteToString(model);
        var original = CanOpenFile.Xdd.ReadString(xml);
        var saved = CanOpenFile.Xdd.ReadString(xml);
        saved.ObjectDictionary.Objects.Remove(0x6040);

        Action verify = () => XmlUpdateRules.Verify(original, model, saved,
            (message, inner) => new XddWriteException(message, inner!));
        verify.Should().Throw<XddWriteException>().WithMessage("*AccessType*0x6040*");
    }

    [Fact]
    public void ClearingEmptyOverride_CannotRestoreAnInheritedDefault()
    {
        var text = Source("lf.xdd").Replace("</co:DeviceFunction>", "</co:DeviceFunction>" +
            "<co:ApplicationProcess><parameterList><parameter uniqueID='P1' access='readWrite'>" +
            "<INT/><defaultValue value='5'/></parameter></parameterList></co:ApplicationProcess>")
            .Replace("defaultValue=\"0\" lowLimit", "uniqueIDRef='P1' defaultValue='' lowLimit");
        var model = CanOpenFile.Xdd.ReadString(text);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.DefaultValue.Should().BeEmpty();
        obj.DefaultValue = null;

        Action update = () => CanOpenFile.Xdd.UpdateString(text, model);
        update.Should().Throw<XddWriteException>().WithMessage("*DefaultValue*0x2000*");
    }

    [Fact]
    public void EdsExport_OriginalGroupCountsSurviveAnUnrelatedEdit()
    {
        var model = CanOpenFile.Eds.ReadFile(Path.Combine("Fixtures", "sample_device.eds"));
        var text = CanOpenFile.Xdd.WriteToString(model);
        CanOpenFile.Xdd.UpdateString(text, model).Should().BeSameAs(text);
        var old = model.DeviceInfo.VendorName;
        model.DeviceInfo.VendorName = "Changed vendor";

        var updated = CanOpenFile.Xdd.UpdateString(text, model);

        updated.Should().Be(text.Replace(old, "Changed vendor"));
        CanOpenFile.Xdd.UpdateString(updated, model).Should().BeSameAs(updated);
    }

    [Fact]
    public void DcfExport_OriginalGroupCountsSurviveCommissioningChanges()
    {
        var model = CanOpenFile.Dcf.ReadFile(Path.Combine("Fixtures", "full_features.dcf"));
        var text = CanOpenFile.Xdc.WriteToString(model);
        CanOpenFile.Xdc.UpdateString(text, model).Should().BeSameAs(text);
        model.DeviceCommissioning.NodeId = 127;
        var updated = CanOpenFile.Xdc.UpdateString(text, model);
        updated.Should().Contain("mandatoryObjects=\"2\" optionalObjects=\"3\" manufacturerObjects=\"2\"");
        CanOpenFile.Xdc.ReadString(updated).DeviceCommissioning.NodeId.Should().Be(127);
    }

    [Fact]
    public void StaleGroupCounts_CannotHideAnObjectRemoval()
    {
        var model = CanOpenFile.Eds.ReadFile(Path.Combine("Fixtures", "sample_device.eds"));
        var text = CanOpenFile.Xdd.WriteToString(model);
        model.ObjectDictionary.Objects.Remove(0x1000).Should().BeTrue();
        Action update = () => CanOpenFile.Xdd.UpdateString(text, model);
        update.Should().Throw<XddWriteException>();
    }
}
