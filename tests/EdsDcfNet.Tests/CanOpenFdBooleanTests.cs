namespace EdsDcfNet.Tests;

using EdsDcfNet.Extensions;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;

public class CanOpenFdBooleanTests
{
    [Theory]
    [InlineData(true, "1")]
    [InlineData(false, "0")]
    public void MarkedScalar_UsesUnsigned8AndRetainsRawReads(bool flag, string encoded)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var od = device.ObjectDictionary;
        var item = od.Objects[0x2002] = new()
        {
            Index = 0x2002, ParameterName = "Enable", ObjectType = CanOpenObjectType.Var,
            DataType = CanOpenDataType.Unsigned8,
            FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true) { IsBoolean = true }
        };
        od.SetParameterValue(0x2002, flag).Should().BeTrue();
        item.ParameterValue.Should().Be(encoded);
        od.GetParameterValue<bool>(0x2002).Should().Be(flag);
        od.GetParameterValue<bool>(0x2002, 0).Should().Be(flag);
        od.GetParameterValue<byte>(0x2002).Should().Be(flag ? (byte)1 : (byte)0);
        od.GetParameterValueAsObject(0x2002).Should().BeOfType<byte>();
        var copy = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(device, new() { ValidateBeforeWrite = true }));
        var saved = copy.ObjectDictionary.Objects[0x2002];
        saved.DataType.Should().Be(CanOpenDataType.Unsigned8);
        saved.FdAccess!.IsBoolean.Should().BeFalse();
        Assert.Throws<InvalidCastException>(() => copy.ObjectDictionary.GetParameterValue<bool>(0x2002));
        saved.FdAccess = saved.FdAccess with { IsBoolean = true };
        copy.ObjectDictionary.GetParameterValue<bool>(0x2002).Should().Be(flag);
    }

    [Fact]
    public void MarkedSubobject_UsesItsOwnHintAndRejectsOtherBytes()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var entry = od.Objects[0x1018].SubObjects[5] = new()
        {
            DataType = CanOpenDataType.Unsigned8, DefaultValue = "0x01", FdAccess = new(null, null) { IsBoolean = true }
        };
        od.GetParameterValue<bool>(0x1018, 5).Should().BeTrue();
        od.SetParameterValue(0x1018, 5, false).Should().BeTrue();
        entry.ParameterValue.Should().Be("0");
        od.SetParameterValue(0x1018, 5, (byte)0).Should().BeTrue();
        od.SetParameterValue(0x1018, 5, (byte)1).Should().BeTrue();
        Assert.Throws<ArgumentOutOfRangeException>(() => od.SetParameterValue(0x1018, 5, (byte)2));
        entry.ParameterValue.Should().Be("1");
        entry.ParameterValue = "2";
        Assert.Throws<FormatException>(() => od.GetParameterValue<bool>(0x1018, 5));
        od.GetParameterValue<byte>(0x1018, 5).Should().Be(2);
    }

    [Fact]
    public void ReservedTypeAndOrdinaryNumbers_AreNotBooleanFlags()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var item = od.Objects[0x1001];
        item.ParameterValue = "1";
        Assert.Throws<InvalidCastException>(() => od.GetParameterValue<bool>(0x1001));
        Assert.Throws<ArgumentException>(() => od.SetParameterValue(0x1001, true));
        item.FdAccess = item.FdAccess! with { IsBoolean = true };
        item.DataType = CanOpenDataType.Unsigned16;
        Assert.Throws<InvalidOperationException>(() => od.SetParameterValue(0x1001, true));
        item.DataType = CanOpenDataType.Boolean;
        Assert.Throws<NotSupportedException>(() => od.SetParameterValue(0x1001, true));
        item.FdAccess = null;
        od.GetParameterValue<bool>(0x1001).Should().BeTrue();
        item.DataType = CanOpenDataType.Unsigned8;
        Assert.Throws<InvalidCastException>(() => od.GetParameterValue<bool>(0x1001));
    }
}
