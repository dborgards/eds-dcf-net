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
    [InlineData(false, "PDOMapping=1\n", true, "", "")]
    [InlineData(true, "PDOMapping=1\n", true, "", "")]
    [InlineData(false, "LowLimit=1\n", false, "1", "")]
    [InlineData(true, "LowLimit=1\n", false, "1", "")]
    [InlineData(false, "HighLimit=9\n", false, "", "9")]
    [InlineData(true, "HighLimit=9\n", false, "", "9")]
    public void WriteToString_CompactDomainWithSuppressedTemplateFields_PreservesMemberValues(
        bool dcf, string fields, bool pdo, string low, string high)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\n" + fields);
        var model = Read(dcf, source);
        var member = model.ObjectDictionary.Objects[Index].SubObjects[1];
        member.PdoMapping.Should().Be(pdo);
        (member.LowLimit ?? "").Should().Be(low);
        (member.HighLimit ?? "").Should().Be(high);
        var canonical = Write(dcf, model);
        var reread = Read(dcf, canonical).ObjectDictionary.Objects[Index];
        reread.CompactSubObj.Should().Be(1);
        reread.SubObjects[1].PdoMapping.Should().Be(pdo);
        (reread.SubObjects[1].LowLimit ?? "").Should().Be(low);
        (reread.SubObjects[1].HighLimit ?? "").Should().Be(high);
        reread.SubObjects[1].DefaultValue.Should().Be("3");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_CompactDomainTemplateEdited_PreservesSuppressedFieldsAndMemberDefault(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\nPDOMapping=1\nLowLimit=1\nHighLimit=9\n");
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.DefaultValue = "4";
        var updated = Update(dcf, source, model);
        updated.Should().Contain(Control);
        var reread = Read(dcf, updated).ObjectDictionary.Objects[Index];
        reread.DefaultValue.Should().Be("4");
        reread.SubObjects[1].DefaultValue.Should().Be("3");
        reread.SubObjects[1].PdoMapping.Should().BeTrue();
        reread.SubObjects[1].LowLimit.Should().Be("1");
        reread.SubObjects[1].HighLimit.Should().Be("9");
        Update(dcf, updated, Read(dcf, updated)).Should().Be(updated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WriteToString_CompactDomainMalformedDataType_PreservesSynthesizedMemberType(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=invalid\nAccessType=rw\nCompactSubObj=1\n");
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.DataType.Should().BeNull();
        obj.SubObjects[1].DataType.Should().Be(0);
        var canonical = Write(dcf, model);
        var reread = Read(dcf, canonical).ObjectDictionary.Objects[Index];
        reread.DataType.Should().Be(CanOpenDataType.Domain);
        reread.SubObjects[1].DataType.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_CompactDomainUnrelatedEdit_DoesNotExpandMembers(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\nPDOMapping=1\nLowLimit=1\nHighLimit=9\n");
        var model = Read(dcf, source);
        Update(dcf, source, model).Should().BeSameAs(source);
        model.ObjectDictionary.Objects[Index].ObjFlags = 1;
        var updated = Update(dcf, source, model);
        updated.Should().Contain(Control).And.NotContain("[2000sub1]");
        var reread = Read(dcf, updated).ObjectDictionary.Objects[Index];
        reread.ObjFlags.Should().Be(1);
        reread.SubObjects[1].PdoMapping.Should().BeTrue();
        reread.SubObjects[1].LowLimit.Should().Be("1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_CompactDomainMemberChangedToEmittedDefaults_OverridesRawTemplate(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\nPDOMapping=1\nLowLimit=1\nHighLimit=9\n");
        var model = Read(dcf, source);
        var member = model.ObjectDictionary.Objects[Index].SubObjects[1];
        member.PdoMapping = false;
        member.LowLimit = null;
        member.HighLimit = null;
        var updated = Update(dcf, source, model);
        var reread = Read(dcf, updated).ObjectDictionary.Objects[Index];
        reread.SubObjects[1].PdoMapping.Should().BeFalse();
        reread.SubObjects[1].LowLimit.Should().BeNullOrEmpty();
        reread.SubObjects[1].HighLimit.Should().BeNullOrEmpty();
        updated.Should().Contain("[2000sub1]").And.Contain(Control);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_CompactDomainParentAndMemberCleared_PreservesMemberOverrides(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\nPDOMapping=1\nLowLimit=1\nHighLimit=9\n");
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.PdoMapping = false;
        obj.LowLimit = null;
        obj.HighLimit = null;
        var member = obj.SubObjects[1];
        member.PdoMapping = false;
        member.LowLimit = null;
        member.HighLimit = null;
        var updated = Update(dcf, source, model);
        var reread = Read(dcf, updated).ObjectDictionary.Objects[Index];
        reread.SubObjects[1].PdoMapping.Should().BeFalse();
        reread.SubObjects[1].LowLimit.Should().BeNullOrEmpty();
        reread.SubObjects[1].HighLimit.Should().BeNullOrEmpty();
        updated.Should().Contain(Control);
        Update(dcf, updated, Read(dcf, updated)).Should().Be(updated);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UpdateString_CompactDomainWithListOverrides_ChangedExplicitMemberSurvives(bool dcf, bool clear)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=2\nPDOMapping=1\nLowLimit=1\nHighLimit=9\n\n[2000Name]\nNrOfEntries=2\n1=One\n2=Two\n" +
            (dcf ? "\n[2000Value]\nNrOfEntries=2\n1=4\n2=8\n\n[2000Denotation]\nNrOfEntries=2\n1=Old\n2=Other\n" : ""));
        var model = Read(dcf, source);
        var member = model.ObjectDictionary.Objects[Index].SubObjects[1];
        member.ParameterName = "New";
        if (dcf)
        {
            member.ParameterValue = clear ? null : "0";
            member.Denotation = clear ? null : "Changed";
        }
        var updated = Update(dcf, source, model);
        var reread = Read(dcf, updated);
        var obj = reread.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("New");
        obj.SubObjects[2].ParameterName.Should().Be("Two");
        updated.Should().Contain("2=Two").And.Contain(Control);
        if (dcf)
        {
            (obj.SubObjects[1].ParameterValue ?? "").Should().Be(clear ? "" : "0");
            (obj.SubObjects[1].Denotation ?? "").Should().Be(clear ? "" : "Changed");
            obj.SubObjects[2].ParameterValue.Should().Be("8");
            obj.SubObjects[2].Denotation.Should().Be("Other");
            updated.Should().Contain("2=8").And.Contain("2=Other");
        }
        reread.DeviceInfo.ProductName = "Unrelated";
        var again = Update(dcf, updated, reread);
        Read(dcf, again).ObjectDictionary.Objects[Index].SubObjects[1].ParameterName.Should().Be("New");
        again.Should().Contain(Control);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_RemoveCompactDomain_RemovesConsumedLists(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=1\n1=One\n" +
            (dcf ? "\n[2000Value]\nNrOfEntries=1\n1=0\n\n[2000Denotation]\nNrOfEntries=1\n1=Label\n" : ""));
        var model = Read(dcf, source);
        model.ObjectDictionary.Objects.Remove(Index);
        model.ObjectDictionary.ManufacturerObjects.Remove(Index);
        var updated = Update(dcf, source, model, CanOpenWriteOptions.Validated);
        updated.Should().NotContain("[2000Name]").And.NotContain("[2000Value]").And.NotContain("[2000Denotation]").And.Contain(Control);
        Read(dcf, updated).ObjectDictionary.Objects.Should().NotContainKey(Index);
    }

    [Fact]
    public void UpdateString_CompactDomainNameList_PreservesAdjacentAndOrphanEntries()
    {
        var source = Source(false, "[2000]\nParameterName=D\nObjectType=0x2\nCompactSubObj=2\n\n[2000Name]\nNrOfEntries=3\n01=Shadowed\n1=One\n 2 = Two  \n7=Orphan\nVendorTag=Keep\n\n[2000Value]\nVendorKey=Unrelated\n");
        var model = Read(false, source);
        model.ObjectDictionary.Objects[Index].SubObjects[1].ParameterName = "New";
        var updated = Update(false, source, model);
        updated.Should().Contain("NrOfEntries=2\n 2 = Two  \n7=Orphan\nVendorTag=Keep").And.Contain("[2000Value]\nVendorKey=Unrelated");
        updated.Should().NotContain("01=Shadowed").And.NotContain("1=One");
        var read = Read(false, updated);
        read.ObjectDictionary.Objects[Index].SubObjects[1].ParameterName.Should().Be("New");
        read.ObjectDictionary.Objects[Index].SubObjects[2].ParameterName.Should().Be("Two");
    }

    [Fact]
    public void UpdateString_CompactDomainEmptyNameEntry_UnrelatedEditKeepsText()
    {
        var source = Source(false, "[2000]\nParameterName=D\nObjectType=0x2\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=0\n1=\n");
        var model = Read(false, source);
        model.DeviceInfo.ProductName = "Changed";
        var updated = Update(false, source, model);
        updated.Should().Contain("[2000Name]\nNrOfEntries=0\n1=\n").And.Contain(Control);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_CompactDomainToArray_RemovesConsumedNameList(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=1\n1=One\n" +
            (dcf ? "\n[2000Value]\nNrOfEntries=1\n1=0\n" : ""));
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.ObjectType = CanOpenObjectType.Array;
        obj.CompactSubObj = null;
        obj.SubNumber = 2;
        obj.DataType = null;
        var updated = Update(dcf, source, model, CanOpenWriteOptions.Validated);
        updated.Should().NotContain("[2000Name]").And.Contain(Control);
        var read = Read(dcf, updated).ObjectDictionary.Objects[Index];
        read.SubObjects[1].ParameterName.Should().Be("One");
        if (dcf)
            read.SubObjects[1].ParameterValue.Should().Be("0");
    }

    [Theory]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, false)]
    public void UpdateString_RetypeCompactDomainThenEditMember_PreservesSecondSave(bool dcf, bool keepCompact, bool clear, bool validated)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=2\n\n[2000Name]\nNrOfEntries=2\n1=One\n2=Two\nVendorTag=Keep\n" +
            (dcf ? "\n[2000Value]\nNrOfEntries=2\n1=4\n2=8\nVendorTag=Keep\n\n[2000Denotation]\nNrOfEntries=2\n1=Old\n2=Other\nVendorTag=Keep\n" : ""));
        var model = Read(dcf, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.ObjectType = CanOpenObjectType.Array;
        if (!keepCompact)
        {
            obj.CompactSubObj = null;
            obj.SubNumber = 3;
            obj.DataType = null;
        }
        // Force member 1 to be explicit even if the new ARRAY remains compact.
        obj.SubObjects[1].DefaultValue = "7";
        var options = validated ? CanOpenWriteOptions.Validated : null;
        var first = Update(dcf, source, model, options);
        first.Should().Contain(Control).And.Contain("VendorTag=Keep");
        var reopened = Read(dcf, first);
        obj = reopened.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("One");
        obj.SubObjects[1].DefaultValue.Should().Be("7");
        if (dcf)
        {
            obj.SubObjects[1].ParameterValue.Should().Be("4");
            obj.SubObjects[1].Denotation.Should().Be("Old");
            obj.SubObjects[1].ParameterValue = clear ? null : "0";
            obj.SubObjects[1].Denotation = clear ? null : "Changed";
        }
        obj.SubObjects[1].ParameterName = "Renamed";
        var second = Update(dcf, first, reopened, options);
        second.Should().Contain(Control).And.Contain("VendorTag=Keep");
        var again = Read(dcf, second);
        obj = again.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("Renamed");
        obj.SubObjects[1].DefaultValue.Should().Be("7");
        obj.SubObjects[2].ParameterName.Should().Be("Two");
        if (dcf)
        {
            (obj.SubObjects[1].ParameterValue ?? "").Should().Be(clear ? "" : "0");
            (obj.SubObjects[1].Denotation ?? "").Should().Be(clear ? "" : "Changed");
            obj.SubObjects[2].ParameterValue.Should().Be("8");
            obj.SubObjects[2].Denotation.Should().Be("Other");
        }
        Update(dcf, second, again).Should().Be(second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateString_RetypeCompactDomainThenEditGeneratedList_AliasCannotOverride(bool dcf)
    {
        var source = Source(dcf, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nDefaultValue=3\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=1\n1=One\n01=One\nVendorTag=Keep\n" +
            (dcf ? "\n[2000Value]\nNrOfEntries=1\n1=4\n01=4\nVendorTag=Keep\n\n[2000Denotation]\nNrOfEntries=1\n1=Old\n01=Old\nVendorTag=Keep\n" : ""));
        var model = Read(dcf, source);
        model.ObjectDictionary.Objects[Index].ObjectType = CanOpenObjectType.Array;
        var first = Update(dcf, source, model);
        var reopened = Read(dcf, first);
        reopened.DeviceInfo.ProductName = "Unrelated";
        first = Update(dcf, first, reopened);
        first.Should().Contain("01=One");
        reopened = Read(dcf, first);
        var obj = reopened.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("One");
        obj.SubObjects[1].ParameterName = "Changed";
        if (dcf)
        {
            obj.SubObjects[1].ParameterValue = "0";
            obj.SubObjects[1].Denotation = null;
        }
        var second = Update(dcf, first, reopened);
        second.Should().Contain(Control).And.Contain("VendorTag=Keep");
        var again = Read(dcf, second);
        obj = again.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterName.Should().Be("Changed");
        if (dcf)
        {
            obj.SubObjects[1].ParameterValue.Should().Be("0");
            obj.SubObjects[1].Denotation.Should().BeNullOrEmpty();
        }
        Update(dcf, second, again).Should().Be(second);
    }

    [Fact]
    public void UpdateString_NonCompactDcfNameList_IsNotConsumed()
    {
        const string extra = "[2000Name]\nNrOfEntries=1\n1=IgnoredName\n";
        var source = Source(true, "[2000]\nParameterName=D\nObjectType=0x8\nSubNumber=2\n\n[2000sub0]\nParameterName=NrOfObjects\nObjectType=0x7\nDataType=0x5\nAccessType=ro\nDefaultValue=1\n\n[2000sub1]\nParameterName=One\nObjectType=0x7\nDataType=0x5\nAccessType=rw\n\n" + extra);
        var model = Read(true, source);
        var member = model.ObjectDictionary.Objects[Index].SubObjects[1];
        member.ParameterName.Should().Be("One");
        member.ParameterName = "Changed";
        var updated = Update(true, source, model);
        updated.Should().Contain(extra).And.Contain(Control);
        Read(true, updated).ObjectDictionary.Objects[Index].SubObjects[1].ParameterName.Should().Be("Changed");
    }

    [Fact]
    public void UpdateString_ExpandedDcfMemberRemoved_OnlyConsumedListEntriesDisappear()
    {
        var source = Source(true, "[2000]\nParameterName=D\nObjectType=0x8\nSubNumber=2\n\n[2000sub0]\nParameterName=NrOfObjects\nObjectType=0x7\nDataType=0x5\nAccessType=ro\nDefaultValue=1\n\n[2000sub1]\nParameterName=One\nObjectType=0x7\nDataType=0x5\nAccessType=rw\n\n[2000Value]\nNrOfEntries=2\n01=4\n7=Orphan\nVendorTag=Keep\n\n[2000Denotation]\nNrOfEntries=1\n1=Old\nVendorTag=Keep\n");
        var model = Read(true, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.SubObjects[1].ParameterValue.Should().Be("4");
        obj.SubObjects[1].Denotation.Should().Be("Old");
        obj.SubObjects.Remove(1);
        obj.SubNumber = 1;
        obj.SubObjects[0].DefaultValue = "0";
        var updated = Update(true, source, model);
        updated.Should().NotContain("01=4").And.NotContain("1=Old").And.Contain("7=Orphan").And.Contain("VendorTag=Keep");
        var again = Read(true, updated);
        again.ObjectDictionary.Objects[Index].SubObjects.Should().NotContainKey(1);
        Update(true, updated, again).Should().Be(updated);
    }

    [Fact]
    public void UpdateString_ExpandedDcfEmptyListEntries_StayIgnoredWhenMemberChanges()
    {
        var source = Source(true, "[2000]\nParameterName=D\nObjectType=0x8\nSubNumber=2\n\n[2000sub0]\nParameterName=NrOfObjects\nObjectType=0x7\nDataType=0x5\nAccessType=ro\nDefaultValue=1\n\n[2000sub1]\nParameterName=One\nObjectType=0x7\nDataType=0x5\nAccessType=rw\n\n[2000Value]\nNrOfEntries=0\n1=\n\n[2000Denotation]\nNrOfEntries=0\n1=\n");
        var model = Read(true, source);
        var sub = model.ObjectDictionary.Objects[Index].SubObjects[1];
        sub.ParameterValue.Should().BeNullOrEmpty();
        sub.Denotation.Should().BeNullOrEmpty();
        sub.ParameterValue = "0";
        sub.Denotation = "New";
        var updated = Update(true, source, model);
        updated.Should().Contain("[2000Value]\nNrOfEntries=0\n1=\n").And.Contain("[2000Denotation]\nNrOfEntries=0\n1=\n");
        var reread = Read(true, updated).ObjectDictionary.Objects[Index].SubObjects[1];
        reread.ParameterValue.Should().Be("0");
        reread.Denotation.Should().Be("New");
    }

    [Fact]
    public void CompactListChange_IgnoresNonexistentObjectsAndMembersAndNonCompactNames()
    {
        var original = Read(true, Source(true, "[2000]\nParameterName=D\nObjectType=0x8\nSubNumber=2\n\n[2000sub1]\nParameterName=One\nObjectType=0x7\nDataType=0x5\nAccessType=rw\n"));
        IniUpdateRules.GetCompactListChange(original, original, 0x2001, 1, "Value").Should().BeNull();
        IniUpdateRules.GetCompactListChange(original, original, Index, 7, "Value").Should().BeNull();
        IniUpdateRules.GetCompactListChange(original, original, Index, 1, "Name").Should().BeNull();
    }

    [Fact]
    public void UpdateString_CompactDomainShadowedListAlias_UnrelatedEditKeepsBothSpellings()
    {
        var source = Source(false, "[2000]\nParameterName=D\nObjectType=0x2\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=1\n01=Shadowed\n1=One\n");
        var model = Read(false, source);
        model.DeviceInfo.ProductName = "Changed";
        var updated = Update(false, source, model);
        updated.Should().Contain("[2000Name]\nNrOfEntries=1\n01=Shadowed\n1=One\n");
        Read(false, updated).ObjectDictionary.Objects[Index].SubObjects[1].ParameterName.Should().Be("One");
    }

    [Theory]
    [InlineData("OldAlias", false)]
    [InlineData("New", true)]
    [InlineData("", false)]
    public void UpdateString_CompactDomainToCompactArray_StaleAlternateListSpellingDoesNotOverrideNewName(string alias, bool keepAlias)
    {
        var source = Source(false, "[2000]\nParameterName=D\nObjectType=0x2\nDataType=0x5\nAccessType=rw\nCompactSubObj=1\n\n[2000Name]\nNrOfEntries=1\n1=Old\n01=" + alias + "\n");
        var model = Read(false, source);
        var obj = model.ObjectDictionary.Objects[Index];
        obj.ObjectType = CanOpenObjectType.Array;
        obj.SubObjects[1].ParameterName = "New";
        var updated = Update(false, source, model, CanOpenWriteOptions.Validated);
        updated.Should().Contain("1=New");
        updated.Contains("01=" + alias + "\n", StringComparison.Ordinal).Should().Be(keepAlias);
        Read(false, updated).ObjectDictionary.Objects[Index].SubObjects[1].ParameterName.Should().Be("New");
    }

    [Theory]
    [InlineData("2000subGG", "[2000]\nCompactSubObj=1\n", "[2000]\nCompactSubObj=2\n")]
    [InlineData("VendorSub1", "[2000]\nCompactSubObj=1\n", "[2000]\nCompactSubObj=2\n")]
    [InlineData("2000sub1", "", "")]
    [InlineData("2000sub1", "[2000]\nParameterName=Old\n", "[2000]\nParameterName=New\n")]
    [InlineData("2000sub1", "[2000]\nCompactSubObj=1\n", "")]
    public void Update_DoesNotMaterializeUnrelatedOrOrphanedSections(string section, string before, string after)
    {
        const string header = "[DeviceInfo]\nVendorName=Old\n";
        const string changedHeader = "[DeviceInfo]\nVendorName=New\n";
        var canonicalOnly = "[" + section + "]\nDefaultValue=1\n";
        var source = header + before;
        IniTextUpdater.Update(source, source + canonicalOnly, changedHeader + after + canonicalOnly, "\n")
            .Should().Be(changedHeader + after);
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
