namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Models;
using EdsDcfNet.Parsers;
using static EdsDcfNet.Tests.Integration.SrdoMappingPresenceRoundTripTests;

public sealed class SrdoMappingPresenceCompactTests
{
    [Theory]
    [MemberData(nameof(States), MemberType = typeof(SrdoMappingPresenceRoundTripTests))]
    public void ReadString_CompactTemplate_AtMaxValue(bool dcf, string? value)
    {
        var source = CompactSource(value, dcf).Replace("CompactSubObj=2", "CompactSubObj=254");
        var obj = Read(source, dcf).Objects[0x2001];
        AssertState(obj.SubObjects[254], value);
        AssertState(obj.SubObjects[0], null);
        obj.SubObjects.Should().NotContainKey(255);
    }

    [Theory]
    [MemberData(nameof(States), MemberType = typeof(SrdoMappingPresenceRoundTripTests))]
    public void ReadString_CompactTemplate_PreservesInheritedDeclaration(bool dcf, string? value)
    {
        var source = CompactSource(value, dcf);
        var obj = Read(source, dcf).Objects[0x2001];
        AssertState(obj, value);
        AssertState(obj.SubObjects[1], value);
        AssertState(obj.SubObjects[2], value);
        AssertState(obj.SubObjects[0], null);

        var written = dcf
            ? CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(source), CanOpenWriteOptions.Validated)
            : CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(source), CanOpenWriteOptions.Validated);
        written.Should().NotContain("[2001sub1]").And.NotContain("[2001sub2]");
        AssertState(Read(written, dcf).Objects[0x2001].SubObjects[1], value);
    }

    public static IEnumerable<object?[]> ReplacementStates()
    {
        foreach (var state in States())
            foreach (var replacement in new string?[] { null, "0", "1" })
                yield return new[] { state[0], state[1], replacement };
    }

    [Theory]
    [MemberData(nameof(ReplacementStates))]
    public void WriteToString_ReplacementSubObject_PreservesOverrideOrOmission(bool dcf, string? template, string? replacement)
    {
        var source = CompactSource(template, dcf);
        var eds = dcf ? null : CanOpenFile.Eds.ReadString(source);
        var configured = dcf ? CanOpenFile.Dcf.ReadString(source) : null;
        var obj = (eds?.ObjectDictionary ?? configured!.ObjectDictionary).Objects[0x2001];
        var child = new CanOpenSubObject
        {
            SubIndex = 1,
            ParameterName = "Replaced",
            ObjectType = 7,
            DataType = 5,
            AccessType = AccessType.ReadWrite,
            DefaultValue = "0",
            PdoMapping = true,
        };
        if (replacement is not null)
            child.SrdoMapping = replacement == "1";
        obj.SubObjects[1] = child;
        obj.SubObjects[0].SrdoMapping = false;

        var written = dcf
            ? CanOpenFile.Dcf.WriteToString(configured!, CanOpenWriteOptions.Validated)
            : CanOpenFile.Eds.WriteToString(eds!, CanOpenWriteOptions.Validated);
        var parsed = Read(written, dcf).Objects[0x2001];
        AssertState(parsed.SubObjects[0], "0");
        AssertState(parsed.SubObjects[1], replacement);
        AssertState(parsed.SubObjects[2], template);
        if (replacement is null && template is not null)
            IniParser.ParseString(written)["2001sub1"].Should().NotContainKey("SRDOMapping");
    }

    private static string CompactSource(string? value, bool dcf)
    {
        var source = Source(value, dcf);
        var arrayStart = source.IndexOf("[2001]\n", StringComparison.Ordinal);
        var commissioning = source.IndexOf("[DeviceComissioning]", StringComparison.Ordinal);
        return source[..arrayStart]
            + "[2001]\nParameterName=Compact\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=rw\nDefaultValue=0\nPDOMapping=1\n"
            + (value is null ? "" : "SRDOMapping=" + value + "\n")
            + (commissioning < 0 ? "" : source[commissioning..]);
    }
}
