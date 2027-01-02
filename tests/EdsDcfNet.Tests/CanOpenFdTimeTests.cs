namespace EdsDcfNet.Tests;

using EdsDcfNet.Compatibility;
using EdsDcfNet.Extensions;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdTimeTests
{
    private static string WithTime(string xml, ushort type, string attributes = "") =>
        xml.Replace("</CANopenFDObjectList>", $"""
          <CANopenFDDataObject index="2002" name="Stamp" objectType="7" dataType="{type:X4}">
            <CANopenFDDataElement subIndex="00" name="Stamp" dataType="{type:X4}" modification="true"
              accessUSDO="rw" accessPDO="no" defaultValue="000123" {attributes}/>
          </CANopenFDDataObject></CANopenFDObjectList>
          """);

    [Theory]
    [InlineData(CanOpenDataType.TimeOfDay)]
    [InlineData(CanOpenDataType.TimeDifference)]
    public void Time_OpaqueTextSurvivesEditingComparisonAndStrictExport(ushort type)
    {
        CanOpenDataType.TryGetBitLength(type).Should().Be(48);
        var xml = WithTime(Probe, type, "actualValue='opaque'");
        var before = CanOpenFile.Xdc.ReadString(xml, new() { StrictParsing = true });
        var after = CanOpenFile.Xdc.ReadString(xml);
        var od = after.ObjectDictionary;
        od.GetParameterValueAsObject(0x2002).Should().Be("opaque");
        Assert.Throws<NotSupportedException>(() => od.SetParameterValue(0x2002, TimeSpan.Zero));
        od.SetParameterValue(0x2002, " opaque ").Should().BeTrue();
        CanOpenCompatibility.Compare(before, after).Should().ContainSingle().Which.Candidate.Should().Be(" opaque ");
        var edit = CanOpenFile.Xdc.UpdateCompatibleString(xml, after);
        var result = CanOpenFile.Xdc.ExportStrictString(edit, "Probe.xdc");
        result.Blockers.Should().BeEmpty();
        CanOpenFile.Xdc.ReadString(result.Xml!).ObjectDictionary.GetParameterValueAsObject(0x2002).Should().Be(" opaque ");

        var xdd = WithTime(Description, type);
        var exported = CanOpenFile.Xdd.ExportStrictString(xdd, "1234ABCD_Probe.xdd");
        exported.Blockers.Should().BeEmpty();
        var original = CanOpenFile.Xdd.ReadString(exported.Xml!, new() { StrictParsing = true });
        original.ObjectDictionary.Objects[0x2002].DefaultValue.Should().Be("000123");
        CanOpenCompatibility.Compare(original, CanOpenFile.Xdd.ReadString(xdd.Replace("000123", "123")))
            .Should().ContainSingle().Which.Baseline.Should().Be("000123");
    }

    [Theory]
    [InlineData(CanOpenDataType.TimeOfDay, "lowLimit='0'")]
    [InlineData(CanOpenDataType.TimeDifference, "highLimit='281474976710655'")]
    public void Time_BinaryWidthDoesNotPermitNumericLimits(ushort type, string field)
    {
        var xml = WithTime(Probe, type, field);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(xml)).Should()
            .ContainSingle(i => i.Code == ValidationIssueCodes.FdValue && i.Path == "0x2002");
        CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc").Xml.Should().BeNull();
        CanOpenFile.Xdd.ExportStrictString(WithTime(Description, type, field), "1234ABCD_Probe.xdd").Xml.Should().BeNull();
    }
}
