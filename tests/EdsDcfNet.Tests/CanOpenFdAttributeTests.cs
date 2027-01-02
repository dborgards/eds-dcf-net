namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdAttributeTests
{
    [Theory]
    [InlineData("modification")]
    [InlineData("accessUSDO")]
    [InlineData("accessPDO")]
    public void MissingAttribute_RemainsEditableUntilValidated(string name)
    {
        var doc = XDocument.Parse(Description);
        var element = doc.Descendants().Single(e => (string?)e.Attribute("name") == "Interval");
        element.Attribute(name)!.Remove();
        var model = CanOpenFile.Xdd.ReadString(doc.ToString());
        var issue = CanOpenFile.Validate(model).Should().ContainSingle().Which;
        issue.Code.Should().Be(FdAttribute);
        issue.Message.Should().Contain(name);
        issue.Path.Should().Be("0x1017");
        var copy = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(model));
        CanOpenFile.Validate(copy).Should().ContainSingle(i => i.Code == FdAttribute);
        Assert.Throws<ModelValidationException>(() =>
            CanOpenFile.Xdd.WriteToString(model, new() { ValidateBeforeWrite = true }));
        model.ObjectDictionary.Objects[0x1017].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false);
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0u, true)]
    [InlineData(7u, true)]
    [InlineData(8u, false)]
    [InlineData(0x80000000u, false)]
    [InlineData(uint.MaxValue, false)]
    public void ObjFlags_ValidateReservedBitsOnScalarsAndRecordMembers(uint flags, bool valid)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1017].ObjFlags = flags;
        objects[0x1018].SubObjects[1].ObjFlags = flags;
        var xml = CanOpenFile.Xdc.UpdateString(Probe, model);
        var issues = CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml));
        foreach (var address in new[] { "0x1017", "0x1018:01" })
            issues.Any(i => i.Code == FdAttribute && i.Path == address && i.Message.Contains("objFlags")).Should().Be(!valid);
    }

    [Fact]
    public void Record_RequiresElementPermissionsOnlyOnSubobjects()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var record = model.ObjectDictionary.Objects[0x1018];
        record.DataType = null;
        record.SubObjects[1].FdAccess = null;
        var issues = CanOpenFile.Validate(model).Where(i => i.Code == FdAttribute);
        issues.Should().ContainSingle(i => i.Path == "0x1018" && i.Message.Contains("dataType"));
        issues.Count(i => i.Path == "0x1018:01").Should().Be(3);
    }

    [Fact]
    public void Description_CannotContainConfigurationAttributesOrInvalidMetadata()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.DeviceInfo.Fd!.DeviceClass = "invalid";
        var scalar = eds.ObjectDictionary.Objects[0x1017];
        scalar.Denotation = "Heartbeat";
        scalar.LowLimit = "0";
        var entry = eds.ObjectDictionary.Objects[0x1018].SubObjects[1];
        entry.ParamRefd = "Vendor";
        entry.LowLimit = "0";
        var issues = CanOpenFile.Validate(eds);
        issues.Should().Contain(i => i.Code == FdAttribute && i.Path == "DeviceInfo.Fd.DeviceClass");
        issues.Should().Contain(i => i.Code == FdAttribute && i.Path == "0x1017");
        issues.Should().Contain(i => i.Code == FdAttribute && i.Path == "0x1018:01");
        entry.ParamRefd = null;
        entry.Denotation = "";
        scalar.Denotation = null;
        scalar.ParameterValue = "0";
        CanOpenFile.Validate(eds).Count(i => i.Code == FdAttribute).Should().Be(3);
    }

    [Fact]
    public void DomainStructure_UsesUnsigned32AttributesIndependentlyOfPayload()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var domain = model.ObjectDictionary.Objects[0x2002] = new()
        {
            Index = 0x2002, ParameterName = "Payload", ObjectType = CanOpenObjectType.Domain,
            DataType = CanOpenDataType.Domain, FdAccess = new(UsdoAccess.ReadWrite, null, Modification: false)
        };
        var structure = domain.SubObjects[0xFF] = new()
        {
            SubIndex = 0xFF, ParameterName = "Structure", DataType = CanOpenDataType.Unsigned32,
            DefaultValue = "0x00000F02", FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false)
        };
        CanOpenFile.Validate(model).Should().BeEmpty();
        var xml = CanOpenFile.Xdc.WriteToString(model, new() { ValidateBeforeWrite = true });
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml)).Should().BeEmpty();

        structure.FdAccess = structure.FdAccess! with { Pdo = null };
        CanOpenFile.Validate(model).Should().ContainSingle(i =>
            i.Code == FdAttribute && i.Path == "0x2002:FF" && i.Message.Contains("accessPDO"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("lowLimit")]
    [InlineData("highLimit")]
    [InlineData("accessPDO")]
    [InlineData("unit")]
    [InlineData("defaultValue")]
    [InlineData("actualValue")]
    public void DomainObject_RestrictsAttributesByObjectCode(string? attribute)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var domain = model.ObjectDictionary.Objects[0x2002] = new()
        {
            Index = 0x2002, ParameterName = "Payload", ObjectType = CanOpenObjectType.Domain,
            DataType = CanOpenDataType.Domain, FdAccess = new(UsdoAccess.ReadWrite, null, Modification: false)
        };
        switch (attribute)
        {
            case "accessPDO": domain.FdAccess = domain.FdAccess! with { Pdo = ProcessDataAccess.None }; break;
            case "lowLimit": domain.LowLimit = ""; break;
            case "highLimit": domain.HighLimit = ""; break;
            case "unit": domain.FdAccess = domain.FdAccess! with { Unit = "" }; break;
            case "defaultValue": domain.DefaultValue = ""; break;
            case "actualValue": domain.ParameterValue = ""; break;
        }
        var copy = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(model));
        CanOpenFile.Validate(copy).Any(i => i.Code == FdAttribute && i.Path == "0x2002").Should().Be(attribute != null);
        domain.FdAccess = null;
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdAttribute && i.Message.Contains("accessUSDO"));
    }
}
