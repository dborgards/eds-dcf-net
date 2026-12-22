namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet;

/// <summary>
/// A present but empty <c>Line&lt;n&gt;</c> is part of the numbered comments.
/// </summary>
public class EmptyCommentLineTests
{
    // Built from single lines so the fixture does not depend on the checkout's line endings.
    private static readonly string Eds = string.Join(
        "\n",
        "[DeviceInfo]",
        "VendorName=Vendor",
        "",
        "[MandatoryObjects]",
        "SupportedObjects=1",
        "1=0x1000",
        "",
        "[1000]",
        "ParameterName=Device type",
        "ObjectType=0x7",
        "DataType=0x0007",
        "AccessType=ro",
        "DefaultValue=0",
        "PDOMapping=0",
        "",
        "[Comments]",
        "Lines=1",
        "Line1=",
        "") + "\n";

    [Fact]
    public void WriteString_EmptyCommentLine_IsKeptOnRoundTrip()
    {
        // Act
        var eds = CanOpenFile.Eds.ReadString(Eds);
        var written = CanOpenFile.Eds.WriteToString(eds);

        // Assert
        eds.Comments!.CommentLines[1].Should().BeEmpty();
        eds.Comments.RemainingEntries.Should().BeEmpty();
        SectionLines(written, "Comments").Should().Equal("Lines=1", "Line1=");
    }

    private static List<string> SectionLines(string ini, string section)
    {
        var result = new List<string>();
        var inSection = false;
        foreach (var line in ini.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith("[", StringComparison.Ordinal))
            {
                inSection = line.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (inSection && line.Length > 0)
                result.Add(line);
        }

        return result;
    }
}
