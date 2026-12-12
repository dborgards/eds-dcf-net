namespace EdsDcfNet.Tests.Models;

using EdsDcfNet.Models;

public sealed class SrdoMappingPresenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SrdoMapping_AssignmentAndReset_PreserveExplicitIntent(bool permission)
    {
        var obj = new CanOpenObject();
        var sub = new CanOpenSubObject();
        obj.SrdoMappingSpecified.Should().BeFalse();
        sub.SrdoMappingSpecified.Should().BeFalse();

        obj.SrdoMapping = permission;
        sub.SrdoMapping = permission;
        obj.SrdoMappingSpecified.Should().BeTrue();
        sub.SrdoMappingSpecified.Should().BeTrue();
        obj.SrdoMapping.Should().Be(permission);
        sub.SrdoMapping.Should().Be(permission);

        obj.SrdoMappingSpecified = true;
        sub.SrdoMappingSpecified = true;
        obj.SrdoMapping.Should().Be(permission);
        sub.SrdoMapping.Should().Be(permission);

        obj.SrdoMappingSpecified = false;
        sub.SrdoMappingSpecified = false;
        obj.SrdoMappingSpecified.Should().BeFalse();
        sub.SrdoMappingSpecified.Should().BeFalse();
        obj.SrdoMapping.Should().BeFalse();
        sub.SrdoMapping.Should().BeFalse();

        obj.SrdoMappingSpecified = true;
        sub.SrdoMappingSpecified = true;
        obj.SrdoMapping.Should().BeFalse();
        sub.SrdoMapping.Should().BeFalse();
        obj.SrdoMappingSpecified.Should().BeTrue();
        sub.SrdoMappingSpecified.Should().BeTrue();
    }
}
