namespace EdsDcfNet.Tests.Writers;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Writers;

/// <summary>
/// Engine tests of <see cref="IniTextUpdater"/>: (original text, canonical A, canonical B) in, text out.
/// The canonical texts are hand-written here; the engine knows no models.
/// </summary>
public class IniTextUpdaterTests
{
    private static string Update(string original, string a, string b, string? newLine = null)
        => IniTextUpdater.Update(original, a, b, newLine);

    // ---------------------------------------------------------------- empty delta

    [Theory]
    [InlineData("M1Fixed6000", "SubNumber", true)]
    [InlineData("M1SubExt6000", "CompactSubObj", true)]
    [InlineData("M1SubExt6000", "SubNumber", true)]
    [InlineData("6000sub1", "SubNumber", false)]
    [InlineData("M1Fixed6000sub0", "CompactSubObj", false)]
    public void Update_CountsOnlyBecomeWritableOnObjects(string name, string key, bool removed)
    {
        var section = "[" + name + "]\n";
        var before = section + "ObjectType=0x7\n";
        var after = section + "ObjectType=0x8\n";
        Update(before + key + "=1\n", before, after).Should().Be(removed ? after : after + key + "=1\n");
    }

    [Fact]
    public void Update_SubObjectValueBecomesWritable()
    {
        const string before = "[6000sub1]\nObjectType=0x8\n";
        const string after = "[6000sub1]\nObjectType=0x7\n";
        Update(before + "DefaultValue=7\n", before, after).Should().Be(after);
    }

    [Theory]
    [InlineData("ObjectType=0x8", "ObjectType=0x9")]
    [InlineData("ObjectType=0x8", "ObjectType=0x2")]
    [InlineData("ObjectType=0x8", "Key=Other")]
    [InlineData("ObjectType=0x8\nCompactSubObj=1", "ObjectType=0x7")]
    [InlineData("ObjectType=vendor", "ObjectType=0x7")]
    [InlineData("ObjectType=0xZZ", "ObjectType=0x7")]
    [InlineData("Key=Vendor", "Key=Other")]
    public void Update_NoNewlyWritableKey_LeavesUnmodelledLineAlone(string before, string after)
    {
        var a = "[2000]\n" + before + "\n";
        var b = "[2000]\n" + after + "\n";
        Update(a + "LowLimit=1\n", a, b).Should().Contain("LowLimit=1\n");
    }

    [Fact]
    public void Update_ExpandedToCompact_RemovesStaleValueAndRewritesReplacement()
    {
        const string a = "[2000]\nObjectType=0x8\n";
        const string b = a + "CompactSubObj=2\nDefaultValue=7\n";
        var updated = Update(a + "DefaultValue = 5\nLowLimit=1\n", a, b);
        updated.Should().EndWith("DefaultValue = 7\n").And.NotContain("LowLimit");
    }

    [Fact]
    public void Update_EmptyDelta_ReturnsOriginalInstance()
    {
        var original = "; head\r\n[a]\r\nx = 0x00000001 ; kept\r\n\r\n[B]\r\ny=2";
        var canonical = "[A]\nx=0x1\n[B]\ny=2\n";

        var result = Update(original, canonical, canonical);

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void Update_OnlyOrderAndCaseDiffer_IsNoDifference()
    {
        var original = "[A]\nx=1\ny=2\n[B]\nz=3\n";

        var result = Update(original, "[A]\nx=1\ny=2\n[B]\nz=3\n", "[b]\nZ=3\n[a]\nY=2\nX=1\n");

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void Update_ChangeToTheSpellingAlreadyInTheText_ReturnsOriginalInstance()
    {
        // The model value differs from A, but the text already spells exactly that value.
        var original = "[A]\nx=2\n";

        var result = Update(original, "[A]\nx=1\n", "[A]\nx=2\n");

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void Update_EmptyText_NoDelta_ReturnsEmptyText()
    {
        Update(string.Empty, string.Empty, string.Empty).Should().BeEmpty();
    }

    // ---------------------------------------------------------------- changed value

    [Fact]
    public void Update_ChangedValue_ReplacesOnlyTheValuePart()
    {
        var original = "[Dev]\r\n  ProductName  =   Old Name   \r\nOther=1\r\n";

        var result = Update(original, "[Dev]\nProductName=Old Name\nOther=1\n", "[Dev]\nProductName=New Name\nOther=1\n");

        result.Should().Be("[Dev]\r\n  ProductName  =   New Name   \r\nOther=1\r\n");
    }

    [Fact]
    public void Update_ChangedValue_KeepsKeyAndSectionCasing()
    {
        var original = "[dEvIcEiNfO]\nproductNAME=x\n";

        var result = Update(original, "[DeviceInfo]\nProductName=x\n", "[DeviceInfo]\nProductName=y\n");

        result.Should().Be("[dEvIcEiNfO]\nproductNAME=y\n");
    }

    [Fact]
    public void Update_ChangedValue_EmptyValueWithTrailingWhitespace_KeepsWhitespace()
    {
        var result = Update("[A]\nk=  \nj=1\n", "[A]\nk=\nj=1\n", "[A]\nk=v\nj=1\n");

        result.Should().Be("[A]\nk=v  \nj=1\n");
    }

    [Fact]
    public void Update_ChangedValue_ToEmpty_LeavesKeyAndEquals()
    {
        var result = Update("[A]\nk = old\n", "[A]\nk=old\n", "[A]\nk=\n");

        result.Should().Be("[A]\nk = \n");
    }

    [Fact]
    public void Update_ChangedValue_ValueContainingEqualsAndSemicolon_OnlyValueReplaced()
    {
        var result = Update("[A]\nk=a=b;c\n", "[A]\nk=a=b;c\n", "[A]\nk=z\n");

        result.Should().Be("[A]\nk=z\n");
    }

    [Fact]
    public void Update_ChangedValue_NoFinalTerminator_StaysWithout()
    {
        var result = Update("[A]\nk=1", "[A]\nk=1\n", "[A]\nk=2\n");

        result.Should().Be("[A]\nk=2");
    }

    [Fact]
    public void Update_ChangedValue_LineEndingsStayPerLine()
    {
        var original = "[A]\r\nk=1\nj=2\rl=3\r\n";

        var result = Update(original, "[A]\nk=1\nj=2\nl=3\n", "[A]\nk=1\nj=9\nl=3\n");

        result.Should().Be("[A]\r\nk=1\nj=9\rl=3\r\n");
    }

    [Fact]
    public void Update_ChangedValue_CommentsAndBlankLinesStay()
    {
        var original = "; top\n\n[A]\n; about k\nk=1\n\n  ; indented\n# hash\n[B]\nj=1\n";

        var result = Update(original, "[A]\nk=1\n[B]\nj=1\n", "[A]\nk=2\n[B]\nj=1\n");

        result.Should().Be("; top\n\n[A]\n; about k\nk=2\n\n  ; indented\n# hash\n[B]\nj=1\n");
    }

    [Fact]
    public void Update_ChangedValue_KeyMissingInText_IsInsertedAsAddedKey()
    {
        // The writer emits a default (b=0) that the file leaves out; the model now changes it.
        var original = "[A]\na=1\nc=3\n";

        var result = Update(original, "[A]\na=1\nb=0\nc=3\n", "[A]\na=1\nb=5\nc=3\n");

        result.Should().Be("[A]\na=1\nb=5\nc=3\n");
    }

    [Fact]
    public void Update_DefaultKeyMissingInText_Unchanged_StaysMissing()
    {
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\nb=0\n", "[A]\na=1\nb=0\n");

        result.Should().BeSameAs(original);
    }

    // ---------------------------------------------------------------- removed key

    [Fact]
    public void Update_RemovedKey_DeletesItsLineOnly()
    {
        var original = "[A]\r\na=1\r\n; about b\r\nb=2\r\nc=3\r\n";

        var result = Update(original, "[A]\na=1\nb=2\nc=3\n", "[A]\na=1\nc=3\n");

        result.Should().Be("[A]\r\na=1\r\n; about b\r\nc=3\r\n");
    }

    [Fact]
    public void Update_RemovedKey_MissingInText_ChangesNothing()
    {
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\nb=2\n", "[A]\na=1\n");

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void Update_RemovedKey_LastLineWithoutTerminator_PreviousLineKeepsItsTerminator()
    {
        var result = Update("[A]\na=1\nb=2", "[A]\na=1\nb=2\n", "[A]\na=1\n");

        result.Should().Be("[A]\na=1\n");
    }

    // ---------------------------------------------------------------- added key

    [Fact]
    public void Update_AddedKey_GoesAfterNearestPrecedingKeyOfTheText()
    {
        var original = "[A]\na=1\n; note\nc=3\n";

        var result = Update(original, "[A]\na=1\nc=3\n", "[A]\na=1\nb=2\nc=3\n");

        result.Should().Be("[A]\na=1\nb=2\n; note\nc=3\n");
    }

    [Fact]
    public void Update_AddedKeys_InSequence_KeepTheirOrder()
    {
        var original = "[A]\na=1\nz=9\n";

        var result = Update(original, "[A]\na=1\nz=9\n", "[A]\na=1\nb=2\nc=3\nz=9\n");

        result.Should().Be("[A]\na=1\nb=2\nc=3\nz=9\n");
    }

    [Fact]
    public void Update_AddedKey_NoPrecedingKeyInText_GoesDirectlyAfterHeader()
    {
        var original = "[A] ; the header\r\n; comment\r\nz=9\r\n";

        var result = Update(original, "[A]\nz=9\n", "[A]\na=1\nz=9\n");

        result.Should().Be("[A] ; the header\r\na=1\r\n; comment\r\nz=9\r\n");
    }

    [Fact]
    public void Update_AddedKey_PrecedingKeyOfBIsItselfNotInText_SkipsToEarlierKey()
    {
        // b is in A and B but not in the text; c is new and follows b in B: anchor is a.
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\nb=0\n", "[A]\na=1\nb=0\nc=3\n");

        result.Should().Be("[A]\na=1\nc=3\n");
    }

    [Fact]
    public void Update_AddedKey_AfterLastLineWithoutTerminator_StaysWithout()
    {
        var result = Update("[A]\r\na=1", "[A]\na=1\n", "[A]\na=1\nb=2\n");

        result.Should().Be("[A]\r\na=1\r\nb=2");
    }

    [Fact]
    public void Update_AddedKey_TakesTerminatorOfTheLineItFollows()
    {
        var original = "[A]\r\na=1\nc=3\r";

        var result = Update(original, "[A]\na=1\nc=3\n", "[A]\na=1\nb=2\nc=3\nd=4\n");

        result.Should().Be("[A]\r\na=1\nb=2\nc=3\rd=4\r");
    }

    [Fact]
    public void Update_AddedKey_SingleLineTextWithoutTerminator_UsesNewLineArgument()
    {
        var result = Update("[A]", "[A]\n", "[A]\na=1\n", "\r\n");

        result.Should().Be("[A]\r\na=1");
    }

    [Fact]
    public void Update_AddedKey_SingleLineTextWithoutTerminator_DefaultsToEnvironmentNewLine()
    {
        var result = Update("[A]", "[A]\n", "[A]\na=1\n");

        result.Should().Be("[A]" + Environment.NewLine + "a=1");
    }

    [Fact]
    public void Update_AddedKey_OnlyLastLineLacksTerminator_UsesTerminatorOfLineBefore()
    {
        var result = Update("[A]\r\na=1", "[A]\na=1\n", "[A]\na=1\nb=2\n", "\n");

        result.Should().Be("[A]\r\na=1\r\nb=2");
    }

    [Fact]
    public void Update_AddedKeyWithEmptyValue_WritesKeyAndEquals()
    {
        var result = Update("[A]\na=1\n", "[A]\na=1\n", "[A]\na=1\nb=\n");

        result.Should().Be("[A]\na=1\nb=\n");
    }

    // ---------------------------------------------------------------- removed section

    [Fact]
    public void Update_RemovedSection_DeletesHeaderKeysCommentsAndTrailingBlankLines()
    {
        var original = "[A]\na=1\n\n[B]\n; inside b\nb=2\n\n[C]\nc=3\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n", "[A]\na=1\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_RemovedSection_DropsOnlyAttachedCommentsIncludingDuplicateHeaders()
    {
        const string text = "; preamble\n\n; first\n[A]\na=1\n\n; kept\n[B]\nb=2\n# second\n[A]\na=3\n";
        Update(text, "[A]\na=3\n[B]\nb=2\n", "[B]\nb=2\n").Should()
            .Be("; preamble\n\n; kept\n[B]\nb=2\n");
    }

    [Fact]
    public void Update_RemovedSection_CommentsDirectlyBeforeNextHeaderStay()
    {
        var original = "[A]\na=1\n\n[B]\nb=2\n\n; about c\n# also about c\n[C]\nc=3\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n", "[A]\na=1\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n; about c\n# also about c\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_RemovedSection_CommentSeparatedByBlankLine_GoesWithTheSection()
    {
        var original = "[A]\na=1\n[B]\nb=2\n; trailing of b\n\n[C]\nc=3\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n", "[A]\na=1\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_RemovedSection_ThatIsLast_TakesTrailingCommentsToo()
    {
        var original = "[A]\na=1\n\n[B]\nb=2\n; end of file\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[A]\na=1\n");

        result.Should().Be("[A]\na=1\n\n");
    }

    [Fact]
    public void Update_RemovedSection_FirstSection_KeepsPreambleComment()
    {
        var original = "; preamble\n\n[A]\na=1\n\n[B]\nb=2\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[B]\nb=2\n");

        result.Should().Be("; preamble\n\n[B]\nb=2\n");
    }

    [Fact]
    public void Update_RemovedSection_MissingInText_ChangesNothing()
    {
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[A]\na=1\n");

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void Update_RemovedSection_BeforeMalformedHeader_StopsAtTheMalformedHeader()
    {
        var original = "[A]\na=1\n[broken\nx=1\n[B]\nb=2\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[B]\nb=2\n");

        result.Should().Be("[broken\nx=1\n[B]\nb=2\n");
    }

    // ---------------------------------------------------------------- added section

    [Fact]
    public void Update_AddedSection_GoesAfterNearestPrecedingSectionOfTheText()
    {
        var original = "[A]\na=1\n\n[C]\nc=3\n";

        var result = Update(original, "[A]\na=1\n[C]\nc=3\n", "[A]\na=1\n[B]\nb=2\nb2=\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n[B]\nb=2\nb2=\n\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_AddedSection_NoPrecedingSection_GoesToEndOfText()
    {
        var original = "[B]\nb=2\n\n";

        var result = Update(original, "[B]\nb=2\n", "[A]\na=1\n[B]\nb=2\n");

        // A single section shows no blank-line style, so the new one follows directly.
        result.Should().Be("[B]\nb=2\n[A]\na=1\n\n");
    }

    [Fact]
    public void Update_AddedSection_AfterLastSectionWithoutBlankSeparation_FollowsDirectly()
    {
        var original = "[A]\na=1\n[B]\nb=2\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_AddedSection_AfterLastLineWithoutTerminator_StaysWithout()
    {
        var original = "[A]\r\na=1";

        var result = Update(original, "[A]\na=1\n", "[A]\na=1\n[B]\nb=2\n");

        result.Should().Be("[A]\r\na=1\r\n[B]\r\nb=2");
    }

    [Fact]
    public void Update_AddedSection_BlankSeparatedText_AddsOneBlankLine()
    {
        var original = "[A]\na=1\n\n[B]\nb=2";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n[B]\nb=2\n\n[C]\nc=3");
    }

    [Fact]
    public void Update_AddedSection_CommentBeforeNextHeaderStaysWithNextHeader()
    {
        var original = "[A]\na=1\n\n; about c\n[C]\nc=3\n";

        var result = Update(original, "[A]\na=1\n[C]\nc=3\n", "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n[B]\nb=2\n\n; about c\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_AddedSections_InSequence_KeepTheirOrder()
    {
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\n", "[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n[B]\nb=2\n[C]\nc=3\n");
    }

    [Fact]
    public void Update_AddedSection_AfterKeyAddedToTheSameSection_KeysComeFirst()
    {
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\n", "[A]\na=1\nz=0\n[B]\nb=2\n");

        result.Should().Be("[A]\na=1\nz=0\n[B]\nb=2\n");
    }

    [Fact]
    public void Update_AddedSection_ToEmptyText_NoLeadingBlankLine()
    {
        var result = Update(string.Empty, string.Empty, "[A]\na=1\n", "\n");

        result.Should().Be("[A]\na=1\n");
    }

    [Fact]
    public void Update_AddedSection_ToBlankOnlyText_GoesInFront()
    {
        var result = Update("\r\n\r\n", string.Empty, "[A]\na=1\n");

        result.Should().Be("[A]\r\na=1\r\n\r\n\r\n");
    }

    [Fact]
    public void Update_AddedSection_DefaultSectionMissingInTextAndChanged_AddedWithAllKeysOfB()
    {
        // [D] is in A and B but not in the text; it changes, so the whole section of B is written.
        var original = "[A]\na=1\n";

        var result = Update(original, "[A]\na=1\n[D]\nx=0\ny=0\n", "[A]\na=1\n[D]\nx=0\ny=5\n");

        result.Should().Be("[A]\na=1\n[D]\nx=0\ny=5\n");
    }

    [Fact]
    public void Update_AddedSection_AlreadyInText_AppliesKeyDeltaInstead()
    {
        // The reader dropped [X] (not in A); B has it with a key that the text already holds.
        var original = "[A]\na=1\n[X]\nk=old\n";

        var result = Update(original, "[A]\na=1\n", "[A]\na=1\n[X]\nk=new\nj=2\n");

        result.Should().Be("[A]\na=1\n[X]\nk=new\nj=2\n");
    }

    [Fact]
    public void Update_AddedSection_EmptySection_WritesHeaderOnly()
    {
        var result = Update("[A]\na=1\n", "[A]\na=1\n", "[A]\na=1\n[E]\n");

        result.Should().Be("[A]\na=1\n[E]\n");
    }

    [Fact]
    public void Update_RemovedLastSectionAndAddedSection_NewSectionFollowsItsPredecessor()
    {
        var original = "[A]\na=1\n\n[B]\nb=2\n";

        var result = Update(original, "[A]\na=1\n[B]\nb=2\n", "[A]\na=1\n[C]\nc=3\n");

        result.Should().Be("[A]\na=1\n\n[C]\nc=3\n\n");
    }

    [Fact]
    public void Update_AllSectionsReplaced_NewSectionTakesTheDeletedPlace()
    {
        // Nothing precedes [C]: it goes to the end of the text, whose last line is deleted with [A].
        var result = Update("[A]\na=1\n", "[A]\na=1\n", "[C]\nc=3\n");

        result.Should().Be("[C]\nc=3\n");
    }

    [Fact]
    public void Update_AllSectionsReplaced_TextWithoutTerminator_StaysWithout()
    {
        var result = Update("[A]\r\na=1", "[A]\na=1\n", "[C]\nc=3\n");

        result.Should().Be("[C]\r\nc=3");
    }

    // ---------------------------------------------------------------- duplicates and rules of the reader

    [Fact]
    public void Update_DuplicateKey_ChangedValueEditsTheLastOccurrence()
    {
        // The reader lets the last occurrence win; the model (and A) carry x=2.
        var original = "[A]\nx=1\nx=2\n";

        var result = Update(original, "[A]\nx=2\n", "[A]\nx=3\n");

        result.Should().Be("[A]\nx=1\nx=3\n");
    }

    [Fact]
    public void Update_DuplicateKey_RemovedDeletesEveryOccurrence()
    {
        var result = Update("[A]\nx=1\ny=0\nX=2\n", "[A]\nx=2\ny=0\n", "[A]\ny=0\n");

        result.Should().Be("[A]\ny=0\n");
    }

    [Fact]
    public void Update_DuplicateKey_InsertionAnchorsAfterLastOccurrenceOfPrecedingKey()
    {
        var result = Update("[A]\nx=1\ny=0\nx=2\nz=9\n", "[A]\nx=2\ny=0\nz=9\n", "[A]\nx=2\nn=1\ny=0\nz=9\n");

        result.Should().Be("[A]\nx=1\ny=0\nx=2\nn=1\nz=9\n");
    }

    [Fact]
    public void Update_DuplicateSections_AreOneSection_KeyEditedWhereTheReaderTakesIt()
    {
        // [A] twice: the reader merges them; x is defined in both, the later wins.
        var original = "[A]\nx=1\n[B]\nb=1\n[a]\nx=2\ny=3\n";

        var result = Update(original, "[A]\nx=2\ny=3\n[B]\nb=1\n", "[A]\nx=7\ny=3\n[B]\nb=1\n");

        result.Should().Be("[A]\nx=1\n[B]\nb=1\n[a]\nx=7\ny=3\n");
    }

    [Fact]
    public void Update_DuplicateSections_RemovedSectionDeletesEveryOccurrence()
    {
        var original = "[A]\nx=1\n\n[B]\nb=1\n\n[a]\ny=2\n";

        var result = Update(original, "[A]\nx=1\ny=2\n[B]\nb=1\n", "[B]\nb=1\n");

        result.Should().Be("[B]\nb=1\n\n");
    }

    [Fact]
    public void Update_DuplicateSections_AddedKeyWithoutAnchorGoesAfterFirstHeader()
    {
        var original = "[A]\nx=1\n[B]\n[a]\ny=2\n";

        var result = Update(original, "[A]\nx=1\ny=2\n[B]\n", "[A]\nn=0\nx=1\ny=2\n[B]\n");

        result.Should().Be("[A]\nn=0\nx=1\n[B]\n[a]\ny=2\n");
    }

    [Fact]
    public void Update_KeysBelowMalformedHeader_AreNotAttributedToThePreviousSection()
    {
        // "[bad" starts a discarded region: its "x=1" is not the x of [A].
        var original = "[A]\nx=0\n[bad\nx=1\n";

        var result = Update(original, "[A]\nx=0\n", "[A]\nx=5\n");

        result.Should().Be("[A]\nx=5\n[bad\nx=1\n");
    }

    [Fact]
    public void Update_SectionMissingInTextWithKeyRemovedInB_AddsTheSectionOfB()
    {
        var result = Update("[A]\na=1\n", "[A]\na=1\n[D]\nx=0\ny=0\n", "[A]\na=1\n[D]\nx=0\n");

        result.Should().Be("[A]\na=1\n[D]\nx=0\n");
    }

    [Fact]
    public void Update_HeaderWithTrailingTextThatIsNoComment_IsMalformedAndEndsTheSection()
    {
        var original = "[A]\nx=0\n[B] junk\nx=1\n[C] ; fine\nc=1\n";

        var result = Update(original, "[A]\nx=0\n[C]\nc=1\n", "[A]\nx=5\n[C]\nc=2\n");

        result.Should().Be("[A]\nx=5\n[B] junk\nx=1\n[C] ; fine\nc=2\n");
    }

    [Fact]
    public void Update_LinesWithoutEqualsAndHashLines_AreLeftAlone()
    {
        var original = "[A]\nnoise\n#c\n=novalue\nx=1\n";

        var result = Update(original, "[A]\nx=1\n", "[A]\nx=2\n");

        result.Should().Be("[A]\nnoise\n#c\n=novalue\nx=2\n");
    }

    [Fact]
    public void Update_KeyLineBeforeAnySection_IsIgnored()
    {
        // The reader would reject such a text; the engine does not crash on it.
        var original = "x=1\n[A]\na=1\n";

        var result = Update(original, "[A]\na=1\n", "[A]\na=2\n");

        result.Should().Be("x=1\n[A]\na=2\n");
    }

    [Fact]
    public void Update_WhitespaceAroundHeaderAndKey_IsMatchedLikeTheReader()
    {
        var original = "  [ Dev ]  \n\t key \t=\t v \n";

        var result = Update(original, "[Dev]\nkey=v\n", "[Dev]\nkey=w\n");

        result.Should().Be("  [ Dev ]  \n\t key \t=\t w \n");
    }

    // ---------------------------------------------------------------- line terminators

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void Update_UniformTerminator_IsUsedForInsertedLines(string eol)
    {
        var original = "[A]" + eol + "a=1" + eol + "[C]" + eol + "c=3" + eol;

        var result = Update(original, "[A]\na=1\n[C]\nc=3\n", "[A]\na=1\nb=2\n[B]\nb=1\n[C]\nc=3\n");

        result.Should().Be("[A]" + eol + "a=1" + eol + "b=2" + eol + "[B]" + eol + "b=1" + eol + "[C]" + eol + "c=3" + eol);
    }

    [Fact]
    public void Update_LfCrPair_IsTwoLineEndings()
    {
        // "\n\r" is an LF line end followed by an empty line ended by CR, as IniParser splits it.
        var original = "[A]\n\ra=1\n\r";

        var result = Update(original, "[A]\na=1\n", "[A]\na=2\n");

        result.Should().Be("[A]\n\ra=2\n\r");
    }

    // ---------------------------------------------------------------- spellings the reader accepts

    [Fact]
    public void Update_KeyAlias_RemovedKey_DeletesTheLineOfTheTextsSpelling()
    {
        var original = "[DummyUsage]\nDummy1=1\nDummy0002=1\n";

        var result = IniTextUpdater.Update(
            original,
            "[DummyUsage]\nDummy0001=1\nDummy0002=1\n",
            "[DummyUsage]\nDummy0002=1\n",
            null,
            IniNameAliases.Eds);

        result.Should().Be("[DummyUsage]\nDummy0002=1\n");
    }

    [Fact]
    public void Update_KeyAlias_ChangedKey_KeepsTheTextsSpelling_AndAddedKeyIsCanonical()
    {
        var original = "[DummyUsage]\nDummy1=1\n";

        var result = IniTextUpdater.Update(
            original,
            "[DummyUsage]\nDummy0001=1\n",
            "[DummyUsage]\nDummy0001=0\nDummy0002=1\n",
            null,
            IniNameAliases.Eds);

        result.Should().Be("[DummyUsage]\nDummy1=0\nDummy0002=1\n");
    }

    [Fact]
    public void Update_KeyAlias_TwoSpellingsOfOneKey_ValueFromTheSpellingTheReaderReadsLast()
    {
        // Keys are read in the order of their first occurrence: Dummy1, then Dummy0001 wins (a later line of
        // Dummy1 does not change that).
        var original = "[DummyUsage]\nDummy1=1\nDummy0001=0\nDummy1=1\n";

        var result = IniTextUpdater.Update(
            original,
            "[DummyUsage]\nDummy0001=0\n",
            "[DummyUsage]\nDummy0001=1\n",
            null,
            IniNameAliases.Eds);

        result.Should().Be("[DummyUsage]\nDummy1=1\nDummy0001=1\nDummy1=1\n");
    }

    [Fact]
    public void Update_KeyAlias_WithoutAliases_DoesNotFindTheLine()
    {
        var original = "[DummyUsage]\nDummy1=1\n";

        var result = IniTextUpdater.Update(
            original, "[DummyUsage]\nDummy0001=1\n", "[DummyUsage]\nDummy0001=0\n", null);

        result.Should().Be("[DummyUsage]\nDummy0001=0\nDummy1=1\n");
    }

    [Fact]
    public void Update_KeyAlias_OnlyInTheSectionOfTheAlias()
    {
        var original = "[Other]\nDummy1=1\n";

        var result = IniTextUpdater.Update(
            original, "[Other]\nDummy1=1\n", "[Other]\nDummy1=0\n", null, IniNameAliases.Eds);

        result.Should().Be("[Other]\nDummy1=0\n");
    }

    [Fact]
    public void Update_SectionAlias_ChangedKey_EditsTheSectionUnderItsOwnHeader()
    {
        var original = "[DeviceCommissioning]\nNodeID=5\nNodeName=Old\n";

        var result = IniTextUpdater.Update(
            original,
            "[DeviceComissioning]\nNodeID=5\nNodeName=Old\n",
            "[DeviceComissioning]\nNodeID=5\nNodeName=New\n",
            null,
            IniNameAliases.Dcf);

        result.Should().Be("[DeviceCommissioning]\nNodeID=5\nNodeName=New\n");
    }

    [Fact]
    public void Update_SectionAlias_RemovedSection_DeletesItUnderItsOwnHeader()
    {
        var original = "[A]\nx=1\n\n[DeviceCommissioning]\nNodeID=5\n\n[B]\ny=2\n";

        var result = IniTextUpdater.Update(
            original,
            "[A]\nx=1\n[DeviceComissioning]\nNodeID=5\n[B]\ny=2\n",
            "[A]\nx=1\n[B]\ny=2\n",
            null,
            IniNameAliases.Dcf);

        result.Should().Be("[A]\nx=1\n\n[B]\ny=2\n");
    }

    [Fact]
    public void Update_SectionAlias_BothSpellingsInTheCanonicalOriginal_AreTwoSections()
    {
        var original = "[DeviceComissioning]\nNodeID=5\n[DeviceCommissioning]\nNodeID=9\n";

        var result = IniTextUpdater.Update(
            original,
            "[DeviceComissioning]\nNodeID=5\n[DeviceCommissioning]\nNodeID=9\n",
            "[DeviceComissioning]\nNodeID=5\n[DeviceCommissioning]\nNodeID=8\n",
            null,
            IniNameAliases.Dcf);

        result.Should().Be("[DeviceComissioning]\nNodeID=5\n[DeviceCommissioning]\nNodeID=8\n");
    }

    [Fact]
    public void Update_SectionAlias_ModuleSectionWithLeadingZeros_IsFoundAndKeepsItsName()
    {
        var original = "[M01SubExt06100]\nParameterName=Ext\n";

        var result = IniTextUpdater.Update(
            original,
            "[M1SubExt6100]\nParameterName=Ext\n",
            "[M1SubExt6100]\nParameterName=New\n",
            null,
            IniNameAliases.Eds);

        result.Should().Be("[M01SubExt06100]\nParameterName=New\n");
    }

    [Fact]
    public void Update_SectionAlias_AliasOfAnUnreadSection_IsNotRenamed()
    {
        // The canonical original has the section under the name of the text (additional section): identity wins.
        var original = "[M01SubExt06100]\nx=1\n";

        var result = IniTextUpdater.Update(
            original, "[M01SubExt06100]\nx=1\n", "[M01SubExt06100]\nx=2\n", null, IniNameAliases.Eds);

        result.Should().Be("[M01SubExt06100]\nx=2\n");
    }

    // ---------------------------------------------------------------- aliases of the readers

    [Theory]
    [InlineData("DeviceCommissioning", "DeviceComissioning")]
    [InlineData("devicecommissioning", "DeviceComissioning")]
    [InlineData("M01SubExt06100", "M1SubExt6100")]
    [InlineData("m2subext00ab", "M2SubExtAB")]
    [InlineData("M1Fixed06000", "M1Fixed6000")]
    [InlineData("M1Fixed06000sub01", "M1Fixed6000sub1")]
    public void NameAliases_Dcf_Section_MapsToTheWrittenName(string name, string written)
        => IniNameAliases.Dcf.Section(name).Should().Be(written);

    [Theory]
    [InlineData("DeviceComissioning")]
    [InlineData("M1ModuleInfo")]
    [InlineData("M1SubExt")]
    [InlineData("1000sub01")]
    [InlineData("Topology01")]
    public void NameAliases_Dcf_Section_HasNoAlias(string name)
        => IniNameAliases.Dcf.Section(name).Should().BeNull();

    [Fact]
    public void NameAliases_Eds_And_None_KnowOnlyTheirOwnAliases()
    {
        IniNameAliases.Eds.Section("DeviceCommissioning").Should().BeNull();
        IniNameAliases.Eds.Section("M01SubExt06100").Should().Be("M1SubExt6100");
        IniNameAliases.None.Section("M01SubExt06100").Should().BeNull();
        IniNameAliases.None.Key("DummyUsage", "Dummy1").Should().BeNull();
    }

    [Theory]
    [InlineData("Dummy1", "Dummy0001")]
    [InlineData("dummy00ab", "Dummy00AB")]
    [InlineData("Dummy00001", "Dummy0001")]
    public void NameAliases_Key_DummyUsage_MapsToTheWrittenKey(string key, string written)
        => IniNameAliases.Eds.Key("DummyUsage", key).Should().Be(written);

    [Theory]
    [InlineData("DummyUsage", "DummyXYZ")]
    [InlineData("DummyUsage", "Line1")]
    [InlineData("Comments", "Dummy1")]
    [InlineData("MandatoryObjects", "01")]
    public void NameAliases_Key_HasNoAlias(string section, string key)
        => IniNameAliases.Eds.Key(section, key).Should().BeNull();

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\r\n")]
    public void Update_BlankText_InsertsWithTheTerminatorOfTheFirstLine(string terminator)
        => Update(terminator, string.Empty, "[A]\nx=1\n", newLine: "|")
            .Should().Be("[A]" + terminator + "x=1" + terminator + terminator);

    // ---------------------------------------------------------------- semantic comparison

    [Fact]
    public void FirstDifference_OrderAndCaseOnly_IsNull()
        => IniTextUpdater.FirstDifference("[A]\nx=1\ny=2\n[B]\nz=3\n", "[b]\nZ=3\n[a]\nY=2\nX=1\n").Should().BeNull();

    [Theory]
    [InlineData("[A]\nx=1\n", "[B]\nx=1\n", "section [A] is missing")]
    [InlineData("[A]\nx=1\n", "[A]\nx=1\n[B]\nx=1\n", "section [B] is unexpected")]
    [InlineData("[A]\nx=1\ny=2\n", "[A]\nx=1\n", "key y of section [A] is missing")]
    [InlineData("[A]\nx=1\n", "[A]\nx=1\ny=2\n", "key y of section [A] is unexpected")]
    [InlineData("[A]\nx=1\n", "[A]\nx=2\n", "key x of section [A] is '2' instead of '1'")]
    public void FirstDifference_Names_TheFirstDifferingSectionOrKey(string expected, string actual, string message)
        => IniTextUpdater.FirstDifference(expected, actual).Should().Be(message);

    // ---------------------------------------------------------------- the final check

    private static WriteException Create(string message, Exception? inner)
        => inner == null ? new EdsWriteException(message) : new EdsWriteException(message, inner);

    private const string EdsText =
        "[DeviceInfo]\nVendorName=Vendor\n\n[DummyUsage]\nDummy1=1\nDummy0002=1\n";

    private static string Canonicalize(string text)
        => CanOpenFile.Eds.WriteToString(CanOpenFile.Eds.ReadString(text));

    private static string UpdateDummies(IniNameAliases aliases)
    {
        var original = CanOpenFile.Eds.ReadString(EdsText);
        var edited = CanOpenFile.Eds.ReadString(EdsText);
        edited.ObjectDictionary.DummyUsage.Remove(1);

        return IniTextUpdater.UpdateAndVerify(
            EdsText,
            CanOpenFile.Eds.WriteToString(original),
            CanOpenFile.Eds.WriteToString(edited),
            null,
            aliases,
            Canonicalize,
            Create);
    }

    [Fact]
    public void UpdateAndVerify_ChangeTheTextCannotExpress_ThrowsWithTheFirstDifferingKey()
    {
        // Without the alias the engine does not find Dummy1; the text would still carry the removed entry.
        var act = () => UpdateDummies(IniNameAliases.None);

        act.Should().Throw<EdsWriteException>()
            .Which.Message.Should().Contain("key Dummy0001 of section [DummyUsage] is unexpected")
            .And.Contain("could not be applied to the text in place")
            .And.Contain("WriteToString writes the model in canonical form");
    }

    [Fact]
    public void UpdateAndVerify_ChangeTheTextCanExpress_ReturnsTheUpdatedText()
        => UpdateDummies(IniNameAliases.Eds).Should().Be(EdsText.Replace("Dummy1=1\n", string.Empty));

    [Fact]
    public void UpdateAndVerify_EmptyDelta_ReturnsTheOriginalInstanceWithoutReading()
    {
        var original = "[A]\nx=1\n";

        var result = IniTextUpdater.UpdateAndVerify(
            original,
            "[A]\nx=1\n",
            "[A]\nx=1\n",
            null,
            IniNameAliases.None,
            _ => throw new InvalidOperationException("the check must not run"),
            Create);

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void UpdateAndVerify_CanonicalTextsThatDifferInOrderOnly_ReturnsTheOriginalInstanceWithoutReading()
    {
        var original = "[A]\nx=1\ny=2\n";

        var result = IniTextUpdater.UpdateAndVerify(
            original,
            "[A]\nx=1\ny=2\n",
            "[A]\ny=2\nx=1\n",
            null,
            IniNameAliases.None,
            _ => throw new InvalidOperationException("the check must not run"),
            Create);

        result.Should().BeSameAs(original);
    }

    [Fact]
    public void UpdateAndVerify_UpdatedTextTheReaderRejects_ThrowsWithTheReaderExceptionAsInner()
    {
        var act = () => IniTextUpdater.UpdateAndVerify(
            "[A]\nx=1\n",
            "[A]\nx=1\n",
            "[A]\nx=2\n",
            null,
            IniNameAliases.None,
            _ => throw new EdsParseException("rejected"),
            Create);

        var thrown = act.Should().Throw<EdsWriteException>().Which;
        thrown.Message.Should().Contain("rejected by the reader (rejected)");
        thrown.InnerException.Should().BeOfType<EdsParseException>();
    }
}
