namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

public class CanOpenFdModelTests
{
    [Fact]
    public void Clone_PreservesIndependentPermissionsAndProtocol()
    {
        var device = new ElectronicDataSheet();
        device.DeviceInfo.Protocol.Should().Be(CanOpenProtocol.CanOpenCc);
        device.DeviceInfo.Fd = new();
        var copy = ModelCloner.CloneDeviceInfo(device.DeviceInfo);
        copy.Protocol.Should().Be(CanOpenProtocol.CanOpenFd);
        copy.Fd.Should().NotBeSameAs(device.DeviceInfo.Fd);
        copy.Fd!.FormatVersion.Should().Be("1.0");
        var access = new CanOpenFdAccess(UsdoAccess.None, ProcessDataAccess.Transmit, ProcessDataAccess.Receive, true, "ms");
        var obj = new CanOpenObject { FdAccess = access, ParameterValue = "7" };
        ModelCloner.CloneObject(obj).FdAccess.Should().Be(access);
        var sub = new CanOpenSubObject { FdAccess = access };
        ModelCloner.CloneSubObject(sub).FdAccess.Should().Be(access);
    }

    [Fact]
    public void ClassicWriters_RejectFdModels()
    {
        var eds = new ElectronicDataSheet { DeviceInfo = { Fd = new() } };
        var dcf = new DeviceConfigurationFile { DeviceInfo = { Fd = new() } };
        Assert.Throws<EdsWriteException>(() => CanOpenFile.Eds.WriteToString(eds));
        Assert.Throws<DcfWriteException>(() => CanOpenFile.Dcf.WriteToString(dcf));
        Assert.Throws<InvalidOperationException>(() => CanOpenFile.Eds.ConvertToDcf(eds, 7));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(eds));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(dcf));
    }
}
