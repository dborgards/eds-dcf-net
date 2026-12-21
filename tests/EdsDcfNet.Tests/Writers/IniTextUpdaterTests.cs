namespace EdsDcfNet.Tests.Writers;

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
}
