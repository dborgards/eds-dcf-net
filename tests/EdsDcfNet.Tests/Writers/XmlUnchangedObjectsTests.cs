namespace EdsDcfNet.Tests.Writers;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Writers;

public class XmlUnchangedObjectsTests
{
    private const string A = "<CANopenObject index=\"1000\" name=\"a\" />";
    private const string B = "<CANopenObject index=\"1001\" name=\"b\"><CANopenSubObject subIndex=\"00\" /></CANopenObject>";
    private const string ShortA = "<CANopenObject index=\"1000\" />";
    private const string ShortB = "<CANopenObject index=\"1001\" />";

    private static string List(string content) => "<r><co:CANopenObjectList n=\"1\"> " + content + " </co:CANopenObjectList></r>";

    [Theory]
    [InlineData(A + " " + B, A + "\n" + B, ShortA + " " + ShortB, ShortA + "\n" + ShortB)]
    [InlineData(B + A, A + B, ShortB + ShortA, ShortA + ShortB)] // another order
    [InlineData(A, A + B, ShortA, ShortA + B)] // added
    [InlineData(A, A + A, ShortA, ShortA + A)] // a second one with the same index
    [InlineData(A + B, B, A + ShortB, ShortB)] // removed
    [InlineData(A + "<v>" + B + "</v>", A + "<v>" + B + "</v>", ShortA + "<v>" + B + "</v>", ShortA + "<v>" + B + "</v>")]
    public void Shorten_EqualObjects_KeepsOnlyTheirIndex(string before, string after, string shortBefore, string shortAfter)
    {
        var (first, second) = (List(before), List(after));

        XmlUnchangedObjects.Shorten(ref first, ref second).Should().BeTrue();

        first.Should().Be(List(shortBefore));
        second.Should().Be(List(shortAfter));
    }

    [Theory]
    [InlineData("<r/>")]
    [InlineData("<r><CANopenObjectList /></r>")]
    [InlineData("<r><!-- <CANopenObjectList>" + A + "</CANopenObjectList> --></r>")]
    [InlineData("<r><![CDATA[<CANopenObjectList>" + A + "</CANopenObjectList>]]></r>")]
    [InlineData("<r><?p <CANopenObjectList>" + A + "</CANopenObjectList>?></r>")]
    [InlineData("<r><CANopenObjectList><CANopenObject index=\"1\"><!--x--></CANopenObject></CANopenObjectList></r>")]
    [InlineData("<r><CANopenObjectList><CANopenObject index=\"1\"><?x?></CANopenObject></CANopenObjectList></r>")]
    [InlineData("<r><CANopenObjectList><CANopenObject index=\"1\"><v>" + A + "</v></CANopenObject></CANopenObjectList></r>")]
    public void Shorten_NoPlainObjects_LeavesTheText(string text)
    {
        var (before, after) = (text, text);

        XmlUnchangedObjects.Shorten(ref before, ref after).Should().BeFalse();

        before.Should().Be(text);
        after.Should().Be(text);
    }

    [Fact]
    public void Shorten_IndexTwiceInTheOldText_LeavesTheText()
    {
        var before = List(A + B + A);
        var after = before;

        XmlUnchangedObjects.Shorten(ref before, ref after).Should().BeFalse();

        after.Should().Be(List(A + B + A));
    }

    [Theory]
    [InlineData("name=\"b\"", "name=\"c\"")]
    [InlineData("name=\"b\"", "name=\"longer\"")]
    public void Shorten_ChangedObject_IsKept(string old, string changed)
    {
        var before = List(A + B);
        var after = List(A + B.Replace(old, changed));

        XmlUnchangedObjects.Shorten(ref before, ref after).Should().BeTrue();

        before.Should().Be(List(ShortA + B));
        after.Should().Be(List(ShortA + B.Replace(old, changed)));
    }

    [Fact]
    public void UpdateAndVerify_ShortComparisonIsNotConfirmed_UsesTheFullOne()
    {
        var before = List(A + B).Replace("co:", string.Empty);
        var after = before.Replace("name=\"b\"", "name=\"c\"");
        var reads = 0;

        var updated = XmlTextUpdater.UpdateAndVerify(before, before, after, "\n",
            text => ++reads == 1 ? throw new EdsParseException() : text,
            (message, inner) => new XddWriteException(message, inner!), XDocument.Parse(before));

        updated.Should().Be(after);
        reads.Should().Be(2);
    }
}
