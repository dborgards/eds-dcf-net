namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

public sealed class SrdoMappingPresenceRoundTripTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadString_EmptyMixedCaseKey_IsStillAnExplicitDeclaration(bool dcf)
    {
        var source = Source("", dcf).Replace("SRDOMapping", "sRdOmApPiNg");
        var objects = Read(source, dcf);
        AssertState(objects.Objects[0x2000], "0");
        AssertState(objects.Objects[0x2001].SubObjects[1], "0");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadString_InvalidPermission_RetainsExistingStrictAndLenientDiagnostics(bool dcf)
    {
        var source = Source("invalid", dcf);
        var result = dcf
            ? CanOpenFile.Dcf.ReadStringWithDiagnostics(source).Diagnostics
            : CanOpenFile.Eds.ReadStringWithDiagnostics(source).Diagnostics;
        result.Should().Contain(d => d.Code == ParseDiagnosticCodes.UnknownBooleanToken && d.Path == "2000.SRDOMapping");
        AssertState(Read(source, dcf).Objects[0x2000], "0");
        var options = new CanOpenFileOptions { StrictParsing = true };
        Action read = () =>
        {
            if (dcf) CanOpenFile.Dcf.ReadString(source, options);
            else CanOpenFile.Eds.ReadString(source, options);
        };
        read.Should().Throw<EdsParseException>();
    }

    public static IEnumerable<object?[]> States()
    {
        foreach (var dcf in new[] { false, true })
            foreach (var value in new string?[] { null, "0", "1" })
                yield return new object?[] { dcf, value };
    }

    [Theory]
    [MemberData(nameof(States))]
    public void ReadString_SrdoDeclaration_PreservesValueAndPresence(bool dcf, string? value)
    {
        var objects = Read(Source(value, dcf), dcf);
        AssertState(objects.Objects[0x2000], value);
        AssertState(objects.Objects[0x2001].SubObjects[1], value);
        objects.Objects[0x2000].PdoMapping.Should().BeTrue();
        objects.Objects[0x2000].RemainingEntries.Should().NotContainKey("SRDOMapping");
        objects.Objects[0x2001].SubObjects[1].RemainingEntries.Should().NotContainKey("SRDOMapping");
    }

    [Theory]
    [MemberData(nameof(States))]
    public void ReadFile_SrdoDeclaration_PreservesValueAndPresence(bool dcf, string? value)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + (dcf ? ".dcf" : ".eds"));
        try
        {
            File.WriteAllText(path, Source(value, dcf));
            var objects = dcf ? CanOpenFile.Dcf.ReadFile(path).ObjectDictionary : CanOpenFile.Eds.ReadFile(path).ObjectDictionary;
            AssertState(objects.Objects[0x2000], value);
            AssertState(objects.Objects[0x2001].SubObjects[1], value);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [MemberData(nameof(States))]
    public void WriteToString_SrdoDeclaration_ValidatedRoundTrip(bool dcf, string? value)
    {
        foreach (var options in new[] { CanOpenWriteOptions.Default, CanOpenWriteOptions.Validated })
        {
            var source = Source(value, dcf);
            var text = dcf
                ? CanOpenFile.Dcf.WriteToString(CanOpenFile.Dcf.ReadString(source), options)
                : CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(source), options);
            var sections = IniParser.ParseString(text);
            sections["2000"].ContainsKey("SRDOMapping").Should().Be(value is not null);
            sections["2001sub1"].ContainsKey("SRDOMapping").Should().Be(value is not null);
            if (value is not null)
            {
                sections["2000"]["SRDOMapping"].Should().Be(value);
                sections["2001sub1"]["SRDOMapping"].Should().Be(value);
            }
            AssertState(Read(text, dcf).Objects[0x2000], value);
            AssertState(Read(text, dcf).Objects[0x2001].SubObjects[1], value);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("1")]
    public void ConvertToDcf_SrdoDeclaration_PreservesIndependentCopy(string? value)
    {
        var eds = CanOpenFile.Eds.ReadString(Source(value, false));
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 17, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc));
        AssertState(dcf.ObjectDictionary.Objects[0x2000], value);
        AssertState(dcf.ObjectDictionary.Objects[0x2001].SubObjects[1], value);
        dcf.ObjectDictionary.Objects[0x2000].SrdoMappingSpecified = false;
        dcf.ObjectDictionary.Objects[0x2001].SubObjects[1].SrdoMappingSpecified = false;
        AssertState(eds.ObjectDictionary.Objects[0x2000], value);
        AssertState(eds.ObjectDictionary.Objects[0x2001].SubObjects[1], value);
    }

    [Theory]
    [MemberData(nameof(States))]
    public void WriteToString_ModuleFixedObjects_PreserveDeclaration(bool dcf, string? value)
    {
        var eds = CanOpenFile.Eds.ReadString(Source(value, false));
        var module = new ModuleInfo { ModuleNumber = 1, ProductName = "Safety", OrderCode = "M1" };
        foreach (var index in new ushort[] { 0x2000, 0x2001 })
        {
            module.FixedObjects.Add(index);
            module.FixedObjectDefinitions[index] = eds.ObjectDictionary.Objects[index];
        }
        eds.SupportedModules.Add(module);
        var configured = CanOpenFile.Eds.ConvertToDcf(eds, 17, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc));
        var text = dcf ? CanOpenFile.Dcf.WriteToString(configured) : CanOpenFile.Eds.WriteToString(eds);
        var parsed = dcf ? CanOpenFile.Dcf.ReadString(text).SupportedModules : CanOpenFile.Eds.ReadString(text).SupportedModules;
        AssertState(parsed[0].FixedObjectDefinitions[0x2000], value);
        AssertState(parsed[0].FixedObjectDefinitions[0x2001].SubObjects[1], value);
    }

    internal static string Source(string? value, bool dcf)
    {
        var baseline = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia401-digital.eds"));
        var permission = value is null ? "" : "SRDOMapping=" + value + "\n";
        var source = baseline + "\n[ManufacturerObjects]\nSupportedObjects=2\n1=0x2000\n2=0x2001\n"
            + "[2000]\nParameterName=Value\nObjectType=7\nDataType=5\nAccessType=rw\nDefaultValue=0\nPDOMapping=1\n" + permission
            + "[2001]\nParameterName=Array\nObjectType=8\nSubNumber=2\n"
            + "[2001sub0]\nParameterName=Count\nObjectType=7\nDataType=5\nAccessType=ro\nDefaultValue=1\nPDOMapping=0\n"
            + "[2001sub1]\nParameterName=Element\nObjectType=7\nDataType=5\nAccessType=rw\nDefaultValue=0\nPDOMapping=1\n" + permission;
        return dcf ? source + "\n[DeviceComissioning]\nNodeID=17\nNodeName=Node\nBaudrate=250\nNetNumber=0\nNetworkName=Test\n" : source;
    }

    internal static ObjectDictionary Read(string source, bool dcf)
        => dcf ? CanOpenFile.Dcf.ReadString(source).ObjectDictionary : CanOpenFile.Eds.ReadString(source).ObjectDictionary;

    internal static void AssertState(CanOpenObject obj, string? value)
    {
        obj.SrdoMapping.Should().Be(value == "1");
        obj.SrdoMappingSpecified.Should().Be(value is not null);
    }

    internal static void AssertState(CanOpenSubObject sub, string? value)
    {
        sub.SrdoMapping.Should().Be(value == "1");
        sub.SrdoMappingSpecified.Should().Be(value is not null);
    }
}
