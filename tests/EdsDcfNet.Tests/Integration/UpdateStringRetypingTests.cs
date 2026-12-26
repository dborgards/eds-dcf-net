namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Tests.Utilities;
using EdsDcfNet.Utilities;
using EdsDcfNet.Writers;

public class UpdateStringRetypingTests
{
    private const ushort Index = 0x2000;
    private const string Compact = "[2000]\nParameterName=V\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\nCompactSubObj=2\n\n[2000Name]\nNrOfEntries=1\n1=One\n";
    private const string Control = "\n[VendorNotes]\n  Keep =  unchanged  \n; vendor comment\n";

    private static string Source(bool dcf, string body)
    {
        var baseline = dcf
            ? CanOpenFile.Dcf.WriteToString(ValidCanOpenModelBuilder.CreateValidDcf())
            : CanOpenFile.Eds.WriteToString(ValidCanOpenModelBuilder.CreateValidEds());
        // Empty object lists are omitted by the writer; add the test object as a real dictionary member.
        return baseline + "\n[ManufacturerObjects]\nSupportedObjects=1\n1=0x2000\n\n" + body + Control;
    }

    private static ICanOpenFileModel Read(bool dcf, string text) => dcf
        ? CanOpenFile.Dcf.ReadString(text) : CanOpenFile.Eds.ReadString(text);

    private static string Update(bool dcf, string source, ICanOpenFileModel model, CanOpenWriteOptions? options = null) => dcf
        ? CanOpenFile.Dcf.UpdateString(source, (DeviceConfigurationFile)model, options)
        : CanOpenFile.Eds.UpdateString(source, (ElectronicDataSheet)model, options);

    private static string Write(bool dcf, ICanOpenFileModel model, CanOpenWriteOptions? options = null) => dcf
        ? CanOpenFile.Dcf.WriteToString((DeviceConfigurationFile)model, options)
        : CanOpenFile.Eds.WriteToString((ElectronicDataSheet)model, options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_ReaderExpandedCompactVarToArray_WritesExpandedMembers(bool dcf)
    {
        var source = Source(dcf, Compact);
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("One");
        obj.ObjectType = CanOpenObjectType.Array;
        obj.CompactSubObj = null;
        obj.SubNumber = 3;
        obj.DataType = null;
        obj.DefaultValue = null;
        var updated = Update(dcf, source, model, CanOpenWriteOptions.Validated);
        updated.Should().NotContain("CompactSubObj=").And.NotContain("[2000Name]").And.Contain("SubNumber=3").And.Contain(Control);
        var read = Read(dcf, updated).ObjectDictionary.Objects[Index];
        read.ObjectType.Should().Be(CanOpenObjectType.Array);
        read.SubObjects.Keys.Should().BeEquivalentTo(new byte[] { 0, 1, 2 });
        read.SubObjects[1].ParameterName.Should().Be("One");
        read.SubObjects[2].DefaultValue.Should().Be("1");
        Update(dcf, updated, Read(dcf, updated)).Should().Be(updated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_RemoveReaderExpandedCompactVar_RemovesNameSection(bool dcf)
    {
        var source = Source(dcf, Compact);
        var model = Read(dcf, source);
        model.ObjectDictionary.Objects.Remove(Index);
        model.ObjectDictionary.ManufacturerObjects.Remove(Index);
        var updated = Update(dcf, source, model, CanOpenWriteOptions.Validated);
        updated.Should().NotContain("[2000]").And.NotContain("[2000Name]").And.Contain(Control);
        Read(dcf, updated).ObjectDictionary.Objects.Should().NotContainKey(Index);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_ReaderExpandedCompactVarChangedDefault_PreservesMemberDefaults(bool dcf)
    {
        var source = Source(dcf, Compact);
        var model = Read(dcf, source);
        Update(dcf, source, model).Should().Be(source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.DefaultValue = "7";
        var updated = Update(dcf, source, model);
        updated.Should().Contain(Control);
        var read = Read(dcf, updated).ObjectDictionary.Objects[Index];
        read.DefaultValue.Should().Be("7");
        read.SubObjects[1].DefaultValue.Should().Be("1");
        read.SubObjects[2].DefaultValue.Should().Be("1");
        read.SubObjects[1].ParameterName.Should().Be("One");
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void UpdateString_RetypeWithImplicitAccessType_PreservesEffectiveAccess(bool dcf, bool fromDomain, bool empty)
    {
        var source = Source(dcf, "[2000]\nParameterName=V\nObjectType=" + (fromDomain ? "0x2" : "0x7\nDataType=0x7") + "\n" + (empty ? "AccessType=\n" : ""));
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        var expected = fromDomain ? AccessType.ReadWrite : AccessType.ReadOnly;
        obj.AccessType.Should().Be(expected);
        obj.ObjectType = fromDomain ? CanOpenObjectType.Var : CanOpenObjectType.Domain;
        obj.DataType = fromDomain ? (ushort)7 : (ushort)15;
        var updated = Update(dcf, source, model, CanOpenWriteOptions.Validated);
        updated.Should().Contain("AccessType=" + (fromDomain ? "rw" : "ro")).And.Contain(Control);
        Read(dcf, updated).ObjectDictionary.Objects[Index].AccessType.Should().Be(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WriteToString_ReaderExpandedCompactVarAtMaxValue_PreservesStorageButValidatedRejects(bool dcf)
    {
        var source = Source(dcf, Compact.Replace("CompactSubObj=2", "CompactSubObj=255"));
        var model = Read(dcf, source);
        var obj = ModelCloner.CloneObject(model.ObjectDictionary.Objects[Index]);
        model.ObjectDictionary.Objects[Index] = obj;
        obj.SubObjects.Should().HaveCount(255).And.NotContainKey(0xFF);
        obj.SubObjects[254].DefaultValue.Should().Be("1");
        var canonical = Write(dcf, model);
        canonical.Should().Contain("CompactSubObj=255").And.Contain("[2000Name]");
        var reread = Read(dcf, canonical).ObjectDictionary.Objects[Index];
        reread.CompactSubObj.Should().Be(255);
        reread.SubObjects.Should().HaveCount(255).And.NotContainKey(0xFF);
        reread.SubObjects[1].ParameterName.Should().Be("One");
        (dcf ? CanOpenFile.Dcf.SupportsObjectKey(obj, "CompactSubObj") : CanOpenFile.Eds.SupportsObjectKey(obj, "CompactSubObj")).Should().BeTrue();
        Action validated = () => Write(dcf, model, CanOpenWriteOptions.Validated);
        validated.Should().Throw<ModelValidationException>();
        obj.SubObjects.Clear();
        validated.Should().Throw<ModelValidationException>();
        Action remove = () => Update(dcf, source, model);
        remove.Should().Throw<WriteException>().WithMessage("*CompactSubObj would recreate removed sub-object*");
    }

    [Fact]
    public void UpdateString_CompactVarWithConfiguredZero_ValidatedRoundTrip()
    {
        var source = Source(true, Compact + "\n[2000Value]\nNrOfEntries=1\n1=0\n");
        var model = (DeviceConfigurationFile)Read(true, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterValue.Should().Be("0");
        obj.SubObjects[2].ParameterValue.Should().BeNullOrEmpty();
        obj.ObjectType = CanOpenObjectType.Array;
        obj.CompactSubObj = null;
        obj.SubNumber = 3;
        obj.DataType = null;
        obj.DefaultValue = null;
        var updated = Update(true, source, model, CanOpenWriteOptions.Validated);
        var reread = Read(true, updated).ObjectDictionary.Objects[Index];
        reread.SubObjects[1].ParameterValue.Should().Be("0");
        reread.SubObjects[2].ParameterValue.Should().BeNullOrEmpty();
        updated.Should().Contain(Control);
        Update(true, updated, Read(true, updated)).Should().Be(updated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_DomainToVarWithImplicitDataType_PreservesEffectiveDataType(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=V\nObjectType=0x2\n  AccessType = rw  \n");
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.DataType.Should().Be(0xF);
        obj.ObjectType = CanOpenObjectType.Var;
        var updated = Update(dcf, source, model);
        updated.Should().Contain("DataType=0xF").And.Contain("  AccessType = rw  \n").And.Contain(Control);
        Read(dcf, updated).ObjectDictionary.Objects[Index].DataType.Should().Be(0xF);
    }

    [Theory]
    [InlineData("vendor-type", "0x2")]
    [InlineData("0x2", "vendor-type")]
    public void Update_VendorSectionWithUnrecognisedType_DoesNotMaterializeDefaults(string before, string after)
    {
        var source = "[2ABC]\nObjectType=" + before + "\n  AccessType =  rw  \n";
        var canonicalBefore = "[2ABC]\nObjectType=" + before + "\nAccessType=rw\n";
        var canonicalAfter = "[2ABC]\nObjectType=" + after + "\nAccessType=rw\n";
        IniTextUpdater.Update(source, canonicalBefore, canonicalAfter, "\n").Should().Be(
            "[2ABC]\nObjectType=" + after + "\n  AccessType =  rw  \n");
    }
}
