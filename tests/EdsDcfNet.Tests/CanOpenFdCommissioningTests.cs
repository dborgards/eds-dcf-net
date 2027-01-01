namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdCommissioningTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commissioning_LimitsCountXmlCharacters(bool compatibility)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var node = device.DeviceCommissioning;
        var options = new CanOpenValidationOptions { FdCompatibility = compatibility };
        node.NodeName = new string('a', 245) + "🔧";
        node.NetworkName = new string('b', 243);
        node.NodeRefd = new string('c', 249);
        node.NetRefd = new string('d', 249);
        node.NetNumber = 255;
        CanOpenFile.Validate(device, options).Should().BeEmpty();
        node.NodeName += "x";
        node.NetworkName += "y";
        node.NodeRefd += "z";
        node.NetRefd += "w";
        var copy = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(device));
        var findings = CanOpenFile.Validate(copy, options);
        findings.Should().OnlyContain(i => i.Code == ValidationIssueCodes.FdAttribute);
        findings.Select(i => i.Path).Should().BeEquivalentTo("DeviceCommissioning.NodeName",
            "DeviceCommissioning.NetworkName", "DeviceCommissioning.NodeRefd", "DeviceCommissioning.NetRefd");
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(copy,
            new() { ValidateBeforeWrite = true, ValidationOptions = options }));
        node.NodeName = node.NetworkName = "";
        node.NodeRefd = null;
        node.NetRefd = "";
        node.NetNumber = 256;
        CanOpenFile.Validate(device, options).Should().ContainSingle().Which.Path.Should().Be("DeviceCommissioning.NetNumber");
        device.DeviceCommissioning = new();
        CanOpenFile.Validate(device, options).Should().BeEmpty();
    }
}
