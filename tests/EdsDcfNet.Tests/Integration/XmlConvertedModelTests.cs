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
}
