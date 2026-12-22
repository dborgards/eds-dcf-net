namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;

public class CompactXmlCountTests
{
    private static string Source(string file)
    {
        var text = File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", file));
        return text[..text.IndexOf("[2000]", StringComparison.Ordinal)] +
            "[2000]\nParameterName=Table\nObjectType=8\nCompactSubObj=2\n" +
            "DataType=5\nAccessType=rw\nDefaultValue=0\nPDOMapping=0\n";
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpandedTemplate_WritesCountAndValidatesAfterReadBack(bool dcf)
    {
        var checks = new CanOpenValidationOptions { CheckSubNumberCount = true };
        CanOpenObject before;
        CanOpenObject after;
        if (dcf)
        {
            var source = CanOpenFile.Dcf.ReadString(Source("lf.dcf"));
            before = source.ObjectDictionary.Objects[0x2000];
            var xml = CanOpenFile.Xdc.WriteToString(source, CanOpenWriteOptions.Validated);
            var result = CanOpenFile.Xdc.ReadString(xml);
            after = result.ObjectDictionary.Objects[0x2000];
            CanOpenModelValidator.Validate(result, checks).Should().BeEmpty();
        }
        else
        {
            var source = CanOpenFile.Eds.ReadString(Source("lf.eds"));
            before = source.ObjectDictionary.Objects[0x2000];
            var xml = CanOpenFile.Xdd.WriteToString(source, CanOpenWriteOptions.Validated);
            var result = CanOpenFile.Xdd.ReadString(xml);
            after = result.ObjectDictionary.Objects[0x2000];
            CanOpenModelValidator.Validate(result, checks).Should().BeEmpty();
        }

        before.SubNumber.Should().BeNull();
        before.CompactSubObj.Should().Be(2);
        after.SubNumber.Should().Be(3);
        after.SubObjects.Keys.Should().BeEquivalentTo(new byte[] { 0, 1, 2 });
    }

    [Fact]
    public void ExpandedTemplate_CountsZeroAndExcludesFfEvenWithExplicitIniCount()
    {
        var model = CanOpenFile.Eds.ReadString(Source("lf.eds").Replace("CompactSubObj=2", "CompactSubObj=254"));
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.SubNumber = 1;
        obj.SubObjects[255] = new CanOpenSubObject { SubIndex = 255, ParameterName = "Reserved", DataType = 5 };

        var result = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(model));

        obj.SubNumber.Should().Be(1);
        result.ObjectDictionary.Objects[0x2000].SubNumber.Should().Be(255);
    }

    [Fact]
    public void EmptyCompactTemplate_DoesNotInventMembers()
    {
        var model = CanOpenFile.Eds.ReadString(Source("lf.eds"));
        model.ObjectDictionary.Objects[0x2000].SubObjects.Clear();
        var result = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(model));
        result.ObjectDictionary.Objects[0x2000].SubNumber.Should().BeNull();
    }
}
