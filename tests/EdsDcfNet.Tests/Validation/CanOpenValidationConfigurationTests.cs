namespace EdsDcfNet.Tests.IniValidation;

using System.Text;
using EdsDcfNet.Validation;

public sealed class CanOpenValidationConfigurationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "edsdcf-cfg-" + Guid.NewGuid().ToString("N"));

    public CanOpenValidationConfigurationTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string P(params string[] parts) => Path.Combine(new[] { _root }.Concat(parts).ToArray());

    private CanOpenValidationConfiguration Config(string json) => CanOpenValidationConfiguration.Parse(json, _root);

    private static string ExcludeJson(string glob) => "{ \"exclude\": [ " + "\"" + glob.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" + " ] }";

    // ---- format errors -------------------------------------------------------------------

    [Theory]
    [InlineData("[]", "The config must be a JSON object.")]
    [InlineData("\"x\"", "The config must be a JSON object.")]
    [InlineData("null", "The config must be a JSON object.")]
    [InlineData("{ \"rules\": {} }", "Unknown property 'rules'.")]
    [InlineData("{ \"severity\": [] }", "'severity' must map rule ids to error, warning or none.")]
    [InlineData("{ \"severity\": { \"VAL005\": 1 } }", "Severity of 'VAL005' must be error, warning or none.")]
    [InlineData("{ \"severity\": { \"VAL005\": \"loud\" } }", "Severity of 'VAL005' must be error, warning or none, got 'loud'.")]
    [InlineData("{ \"severity\": { \"XYZ\": \"none\" } }", "Unknown rule 'XYZ'.")]
    [InlineData("{ \"exclude\": \"a\" }", "'exclude' must be an array of globs.")]
    [InlineData("{ \"exclude\": [ 1 ] }", "'exclude' must contain non-empty strings.")]
    [InlineData("{ \"exclude\": [ \"  \" ] }", "'exclude' must contain non-empty strings.")]
    [InlineData("{ \"overrides\": {} }", "'overrides' must be an array.")]
    [InlineData("{ \"overrides\": [ 1 ] }", "Each override needs 'files' and 'severity'.")]
    [InlineData("{ \"overrides\": [ { \"files\": [] } ] }", "Each override needs 'files' and 'severity'.")]
    [InlineData("{ \"overrides\": [ { \"severity\": {} } ] }", "Each override needs 'files' and 'severity'.")]
    [InlineData("{ \"overrides\": [ { \"files\": [], \"severity\": {}, \"x\": 1 } ] }", "Unknown override property 'x'.")]
    [InlineData("{ \"overrides\": [ { \"files\": \"a\", \"severity\": {} } ] }", "'overrides[].files' must be an array of globs.")]
    [InlineData("{ \"overrides\": [ { \"files\": [ \"\" ], \"severity\": {} } ] }", "'overrides[].files' must contain non-empty strings.")]
    [InlineData("{ \"overrides\": [ { \"files\": [], \"severity\": [] } ] }", "'overrides[].severity' must map rule ids to error, warning or none.")]
    [InlineData("{ \"overrides\": [ { \"files\": [], \"severity\": { \"NOPE\": \"none\" } } ] }", "Unknown rule 'NOPE'.")]
    public void Parse_FormatError_ThrowsFormatExceptionWithMessage(string json, string message)
    {
        var act = () => Config(json);

        act.Should().Throw<FormatException>().Which.Message.Should().StartWith(message);
    }

    [Fact]
    public void Parse_UnknownRule_DoesNotMentionListRulesOption()
    {
        var act = () => Config("{ \"severity\": { \"XYZ\": \"none\" } }");

        act.Should().Throw<FormatException>().WithMessage("Unknown rule 'XYZ'.");
    }

    [Fact]
    public void Parse_InvalidJson_ThrowsInvalidJsonMessage()
    {
        var act = () => Config("{ \"severity\": ");

        act.Should().Throw<FormatException>().Which.Message.Should().StartWith("Invalid JSON: ").And.Contain("(line 1, column ");
    }

    [Theory]
    [InlineData("tru")]
    [InlineData("fals")]
    [InlineData("nul")]
    [InlineData("{ \"severity\": tru }")]
    [InlineData("{ \"exclude\": [ fals ] }")]
    [InlineData("{ \"overrides\": nul }")]
    public void Parse_TruncatedJsonLiteral_ThrowsFormatException(string json)
    {
        var act = () => Config(json);

        act.Should().Throw<FormatException>().Which.Message.Should().StartWith("Invalid JSON: ");
    }

    // ---- accepted syntax -----------------------------------------------------------------

    [Fact]
    public void Parse_CommentsAndTrailingCommas_AreAccepted()
    {
        var config = Config(@"
// header
{
  /* severity */ ""severity"": { ""VAL005"": ""none"", },
  ""exclude"": [ ""vendor/**"", ],
}");

        config.GetSeverityOverrides(P("a.eds")).Should().ContainKey("VAL005").WhoseValue.Should().BeNull();
        config.IsExcluded(P("vendor", "x.eds")).Should().BeTrue();
    }

    [Fact]
    public void Parse_LeadingBom_IsAccepted()
    {
        var config = Config("\uFEFF{ \"exclude\": [ \"*.eds\" ] }");

        config.IsExcluded(P("a.eds")).Should().BeTrue();
    }

    [Fact]
    public void Parse_DuplicateKeys_LaterWins()
    {
        var config = Config("{ \"severity\": { \"VAL005\": \"error\", \"val005\": \"warning\" }, \"severity\": { \"INI003\": \"none\" } }");

        var map = config.GetSeverityOverrides(P("a.eds"));

        map["VAL005"].Should().Be(IniValidationSeverity.Warning);
        map.Should().ContainKey("INI003").WhoseValue.Should().BeNull();
    }

    [Fact]
    public void Parse_DuplicateFilesAndSeverityInOverride_LastValueIsUsed()
    {
        var config = Config("{ \"overrides\": [ { \"files\": [ \"x.eds\" ], \"severity\": { \"VAL005\": \"error\" }, \"files\": [ \"a.eds\" ], \"severity\": { \"VAL005\": \"none\" } } ] }");

        config.GetSeverityOverrides(P("a.eds")).Should().ContainKey("VAL005").WhoseValue.Should().BeNull();
        config.GetSeverityOverrides(P("x.eds")).Should().BeEmpty();
    }

    [Fact]
    public void Parse_EscapesInGlobAndRuleId_AreDecoded()
    {
        var config = Config("{ \"exclude\": [ \"a\\u0062.eds\" ], \"severity\": { \"VAL\\u0030\\u0030\\u0035\": \"error\" } }");

        config.IsExcluded(P("ab.eds")).Should().BeTrue();
        config.GetSeverityOverrides(P("ab.eds")).Should().ContainKey("VAL005");
    }

    [Fact]
    public void Parse_NestingBeyondLimit_Throws()
    {
        var json = "{ \"x\": " + new string('[', 70) + new string(']', 70) + " }";

        var act = () => Config(json);

        act.Should().Throw<FormatException>().Which.Message.Should().StartWith("Invalid JSON: nesting is deeper than 64");
    }

    [Fact]
    public void Parse_UnknownPropertyAfterValidContent_Throws()
    {
        var act = () => Config("{ \"exclude\": [], \"extra\": 1 }");

        act.Should().Throw<FormatException>().WithMessage("Unknown property 'extra'.");
    }

    [Fact]
    public void Parse_RuleIdsInAnyCase_StoredAsCanonicalId()
    {
        var config = Config("{ \"severity\": { \"val005\": \"WARNING\", \"Ini003\": \"None\" } }");

        var map = config.GetSeverityOverrides(P("a.eds"));

        map.Keys.Should().BeEquivalentTo(new[] { "VAL005", "INI003" });
        map["VAL005"].Should().Be(IniValidationSeverity.Warning);
        map["val005"].Should().Be(IniValidationSeverity.Warning);
        map["INI003"].Should().BeNull();
    }

    // ---- globs ---------------------------------------------------------------------------

    [Theory]
    [InlineData("*.eds", "a.eds", true)]
    [InlineData("*.eds", "dir/a.eds", false)]
    [InlineData("**/*.eds", "a.eds", true)]
    [InlineData("**/*.eds", "x/y/a.EDS", true)]
    [InlineData("vendor/**", "vendor/x/a.eds", true)]
    [InlineData("vendor/**", "other/a.eds", false)]
    [InlineData("a?.dcf", "ab.dcf", true)]
    [InlineData("a?.dcf", "a/.dcf", false)]
    [InlineData("a?.dcf", "a.dcf", false)]
    [InlineData("a+b(1).eds", "a+b(1).eds", true)]
    [InlineData("dir\\*.eds", "dir/a.eds", true)]
    [InlineData("a/**/b.eds", "a/b.eds", true)]
    [InlineData("a/**/b.eds", "a/x/b.eds", true)]
    [InlineData("a/**/b.eds", "a/x/y/b.eds", true)]
    [InlineData("a/**/b.eds", "ax/b.eds", false)]
    [InlineData("a/**/b.eds", "a/x/c.eds", false)]
    [InlineData("a**b.eds", "a/x/b.eds", true)]
    [InlineData("**", "any/thing/at/all.eds", true)]
    [InlineData("src/*/gen/*.eds", "src/m/gen/a.eds", true)]
    [InlineData("src/*/gen/*.eds", "src/m/n/gen/a.eds", false)]
    [InlineData("a.b.eds", "aXb.eds", false)]
    [InlineData("[a].eds", "[a].eds", true)]
    [InlineData("[a].eds", "a.eds", false)]
    [InlineData("a{1,2}.eds", "a{1,2}.eds", true)]
    [InlineData("a{1,2}.eds", "a1.eds", false)]
    [InlineData("a^b$.eds", "a^b$.eds", true)]
    // "|" is only tried as a pattern: it is not allowed in a Windows file name.
    [InlineData("a|b.eds", "a.eds", false)]
    [InlineData("A*.EDS", "abc.eds", true)]
    [InlineData("***.eds", "a.eds", true)]
    public void IsExcluded_Glob_MatchesRelativePath(string glob, string relativePath, bool expected)
    {
        var config = Config(ExcludeJson(glob));

        config.IsExcluded(Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar))).Should().Be(expected);
    }

    [Fact]
    public void IsExcluded_PathologicalGlob_CompletesQuickly()
    {
        var config = Config(ExcludeJson("**/**/**/**/**/**/**/**/**/**/x.eds"));
        var file = Path.Combine(_root, string.Join(Path.DirectorySeparatorChar.ToString(), Enumerable.Repeat("a", 200)), "y.eds");

        config.IsExcluded(file).Should().BeFalse();
    }

    [Fact]
    public void IsExcluded_FileOutsideBaseDirectory_MatchesFullPath()
    {
        var outside = Path.Combine(Path.GetTempPath(), "edsdcf-else-" + Guid.NewGuid().ToString("N"), "dev.eds");
        var config = Config("{ \"exclude\": [ \"**/edsdcf-else-*/*.eds\" ] }");

        config.IsExcluded(outside).Should().BeTrue();
        config.IsExcluded(P("dev.eds")).Should().BeFalse();
    }

    [Fact]
    public void IsExcluded_FullPathGlobForFileBelowBase_DoesNotMatchBecausePathIsRelative()
    {
        var config = Config("{ \"exclude\": [ \"**/edsdcf-cfg-*/dev.eds\" ] }");

        config.IsExcluded(P("dev.eds")).Should().BeFalse();
    }

    [Fact]
    public void IsExcluded_RelativeFileArgument_IsResolvedAgainstCurrentDirectory()
    {
        var file = Path.Combine(Directory.GetCurrentDirectory(), "rel.eds");
        var config = CanOpenValidationConfiguration.Parse("{ \"exclude\": [ \"rel.eds\" ] }", Directory.GetCurrentDirectory());

        config.IsExcluded("rel.eds").Should().BeTrue();
        config.IsExcluded(file).Should().BeTrue();
    }

    [Fact]
    public void IsExcluded_BaseDirectoryWithTrailingSeparator_Works()
    {
        var config = CanOpenValidationConfiguration.Parse("{ \"exclude\": [ \"a.eds\" ] }", _root + Path.DirectorySeparatorChar);

        config.IsExcluded(P("a.eds")).Should().BeTrue();
        config.BaseDirectory.Should().Be(_root + Path.DirectorySeparatorChar);
    }

    [Fact]
    public void BaseDirectory_Relative_IsMadeFull()
    {
        var config = CanOpenValidationConfiguration.Parse("{}", "some-dir");

        config.BaseDirectory.Should().Be(Path.GetFullPath("some-dir"));
    }

    // ---- precedence ----------------------------------------------------------------------

    private const string PrecedenceJson = @"{
  ""severity"": { ""VAL005"": ""error"", ""INI003"": ""warning"" },
  ""overrides"": [
    { ""files"": [ ""legacy/*.eds"" ], ""severity"": { ""VAL005"": ""warning"", ""OBJ010"": ""none"" } },
    { ""files"": [ ""legacy/old*.eds"" ], ""severity"": { ""VAL005"": ""none"" } },
    { ""files"": [ ""other/*.eds"" ], ""severity"": { ""INI003"": ""error"" } }
  ]
}";

    [Fact]
    public void GetSeverityOverrides_NoOverrideMatches_ReturnsTopLevelSeverity()
    {
        var map = Config(PrecedenceJson).GetSeverityOverrides(P("x.eds"));

        map.Should().HaveCount(2);
        map["VAL005"].Should().Be(IniValidationSeverity.Error);
        map["INI003"].Should().Be(IniValidationSeverity.Warning);
    }

    [Fact]
    public void GetSeverityOverrides_OneOverrideMatches_OverridesTopLevel()
    {
        var map = Config(PrecedenceJson).GetSeverityOverrides(P("legacy", "new.eds"));

        map["VAL005"].Should().Be(IniValidationSeverity.Warning);
        map["OBJ010"].Should().BeNull();
        map["INI003"].Should().Be(IniValidationSeverity.Warning);
    }

    [Fact]
    public void GetSeverityOverrides_SeveralOverridesMatch_LaterWins()
    {
        var map = Config(PrecedenceJson).GetSeverityOverrides(P("legacy", "old1.eds"));

        map.Should().ContainKey("VAL005").WhoseValue.Should().BeNull();
        map.Should().ContainKey("OBJ010").WhoseValue.Should().BeNull();
    }

    [Fact]
    public void GetSeverityOverrides_ReturnsIndependentDictionary()
    {
        var config = Config(PrecedenceJson);
        var first = (Dictionary<string, IniValidationSeverity?>)config.GetSeverityOverrides(P("x.eds"));

        first["VAL005"] = null;

        config.GetSeverityOverrides(P("x.eds"))["VAL005"].Should().Be(IniValidationSeverity.Error);
    }

    [Fact]
    public void Apply_OptionsOwnOverrides_WinOverConfiguration()
    {
        var config = Config(PrecedenceJson);
        var options = new CanOpenIniValidationOptions
        {
            SeverityOverrides = new Dictionary<string, IniValidationSeverity?>
            {
                ["val005"] = IniValidationSeverity.Error,
                ["DCF002"] = null,
            },
        };

        var result = config.Apply(P("legacy", "old1.eds"), options);

        result.SeverityOverrides["VAL005"].Should().Be(IniValidationSeverity.Error);
        result.SeverityOverrides.Should().ContainKey("DCF002").WhoseValue.Should().BeNull();
        result.SeverityOverrides["INI003"].Should().Be(IniValidationSeverity.Warning);
        result.SeverityOverrides.Should().ContainKey("OBJ010");
    }

    [Fact]
    public void Apply_KeepsOtherOptionProperties_AndDoesNotChangeInput()
    {
        var input = new Dictionary<string, IniValidationSeverity?> { ["DCF002"] = null };
        var options = new CanOpenIniValidationOptions
        {
            IncludeProfileValidation = true,
            ProfileNumberOverride = 408,
            IncludeReaderDiagnostics = true,
            IncludeModelValidation = true,
            DataSheet = new EdsDcfNet.Models.ElectronicDataSheet(),
            DataSheetName = "device.eds",
            SeverityOverrides = input,
        };

        var result = Config(PrecedenceJson).Apply(P("x.eds"), options);

        result.Should().NotBeSameAs(options);
        result.IncludeProfileValidation.Should().BeTrue();
        result.ProfileNumberOverride.Should().Be((ushort)408);
        result.IncludeReaderDiagnostics.Should().BeTrue();
        result.IncludeModelValidation.Should().BeTrue();
        result.DataSheet.Should().BeSameAs(options.DataSheet);
        result.DataSheetName.Should().Be("device.eds");
        input.Should().HaveCount(1);
        options.SeverityOverrides.Should().BeSameAs(input);
    }

    [Fact]
    public void Apply_OptionsType_HasOnlyThePropertiesThatApplyCopies()
    {
        // Apply copies the options property by property. A new property must be copied there too.
        var names = typeof(CanOpenIniValidationOptions)
            .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Select(p => p.Name);

        names.Should().BeEquivalentTo(
            nameof(CanOpenIniValidationOptions.IncludeProfileValidation),
            nameof(CanOpenIniValidationOptions.ProfileNumberOverride),
            nameof(CanOpenIniValidationOptions.SeverityOverrides),
            nameof(CanOpenIniValidationOptions.IncludeReaderDiagnostics),
            nameof(CanOpenIniValidationOptions.IncludeModelValidation),
            nameof(CanOpenIniValidationOptions.DataSheet),
            nameof(CanOpenIniValidationOptions.DataSheetName));
    }

    [Fact]
    public void Apply_DefaultOptions_OnlyAddsConfigurationOverrides()
    {
        var result = Config(PrecedenceJson).Apply(P("x.eds"), CanOpenIniValidationOptions.Default);

        result.SeverityOverrides.Keys.Should().BeEquivalentTo(new[] { "VAL005", "INI003" });
        result.IncludeReaderDiagnostics.Should().BeFalse();
        CanOpenIniValidationOptions.Default.SeverityOverrides.Should().BeEmpty();
    }

    [Fact]
    public void Apply_ChangesValidationResult_ForMatchingFile()
    {
        var text = "[FileInfo]\nFileName=a.dcf\nFileName=b.dcf\n";
        var config = Config("{ \"severity\": { \"INI003\": \"error\" } }");

        var plain = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Dcf, "a.dcf");
        var judged = CanOpenIniValidator.ValidateString(
            text, CanOpenIniFormat.Dcf, "a.dcf", config.Apply(P("a.dcf"), CanOpenIniValidationOptions.Default));

        plain.Should().Contain(i => i.Code == "INI003" && i.Severity == IniValidationSeverity.Warning);
        judged.Should().Contain(i => i.Code == "INI003" && i.Severity == IniValidationSeverity.Error);
    }

    // ---- Empty ---------------------------------------------------------------------------

    [Fact]
    public void Empty_HasNoRules()
    {
        var empty = CanOpenValidationConfiguration.Empty;

        empty.BaseDirectory.Should().BeEmpty();
        empty.IsExcluded(P("a.eds")).Should().BeFalse();
        empty.IsExcluded("a.eds").Should().BeFalse();
        empty.GetSeverityOverrides(P("a.eds")).Should().BeEmpty();
        empty.Apply(P("a.eds"), CanOpenIniValidationOptions.Default).SeverityOverrides.Should().BeEmpty();
        CanOpenValidationConfiguration.Empty.Should().BeSameAs(empty);
    }

    // ---- LoadFile ------------------------------------------------------------------------

    [Fact]
    public void LoadFile_WithoutBom_ReadsFileAndUsesItsDirectoryAsBase()
    {
        Directory.CreateDirectory(P("cfg"));
        var path = P("cfg", "c.json");
        File.WriteAllText(path, "{ \"exclude\": [ \"a.eds\" ], \"severity\": { \"VAL005\": \"none\" } }", new UTF8Encoding(false));

        var config = CanOpenValidationConfiguration.LoadFile(path);

        config.BaseDirectory.Should().Be(P("cfg"));
        config.IsExcluded(P("cfg", "a.eds")).Should().BeTrue();
        config.IsExcluded(P("a.eds")).Should().BeFalse();
        config.GetSeverityOverrides(P("cfg", "a.eds")).Should().ContainKey("VAL005");
    }

    [Fact]
    public void LoadFile_WithBomAndNonAsciiGlob_ReadsFileAsUtf8()
    {
        var path = P("c.json");
        File.WriteAllText(path, "{ \"exclude\": [ \"ger\u00e4te/*.eds\" ] }", new UTF8Encoding(true));

        var config = CanOpenValidationConfiguration.LoadFile(path);

        config.IsExcluded(P("ger\u00e4te", "a.eds")).Should().BeTrue();
    }

    [Fact]
    public void LoadFile_InvalidContent_ThrowsFormatException()
    {
        var path = P("c.json");
        File.WriteAllText(path, "{ \"nope\": 1 }");

        var act = () => CanOpenValidationConfiguration.LoadFile(path);

        act.Should().Throw<FormatException>().WithMessage("Unknown property 'nope'.");
    }

    [Fact]
    public void LoadFile_TruncatedJsonLiteral_ThrowsFormatException()
    {
        var path = P("c.json");
        File.WriteAllText(path, "{ \"severity\": tru }");

        var act = () => CanOpenValidationConfiguration.LoadFile(path);

        act.Should().Throw<FormatException>().Which.Message.Should().StartWith("Invalid JSON: ");
    }

    [Fact]
    public void LoadFile_MissingFile_LetsIoExceptionThrough()
    {
        var act = () => CanOpenValidationConfiguration.LoadFile(P("missing.json"));

        act.Should().Throw<IOException>();
    }

    // ---- FindFile ------------------------------------------------------------------------

    private string Touch(params string[] parts)
    {
        var path = P(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");
        return path;
    }

    [Fact]
    public void FindFile_SameDirectory_ReturnsIt()
    {
        var expected = Touch(CanOpenValidationConfiguration.DefaultFileName);

        CanOpenValidationConfiguration.FindFile(P("dev.eds")).Should().Be(expected);
    }

    [Fact]
    public void FindFile_InParentDirectory_ReturnsIt()
    {
        var expected = Touch(CanOpenValidationConfiguration.DefaultFileName);
        Directory.CreateDirectory(P("a", "b"));

        CanOpenValidationConfiguration.FindFile(P("a", "b", "dev.eds")).Should().Be(expected);
    }

    [Fact]
    public void FindFile_NearestWins()
    {
        Touch(CanOpenValidationConfiguration.DefaultFileName);
        var nearest = Touch("a", CanOpenValidationConfiguration.DefaultFileName);

        CanOpenValidationConfiguration.FindFile(P("a", "b", "dev.eds")).Should().Be(nearest);
    }

    [Fact]
    public void FindFile_DirectoryArgument_StartsInThatDirectory()
    {
        Touch(CanOpenValidationConfiguration.DefaultFileName);
        var inner = Touch("a", CanOpenValidationConfiguration.DefaultFileName);

        CanOpenValidationConfiguration.FindFile(P("a")).Should().Be(inner);
        CanOpenValidationConfiguration.FindFile(P("a") + Path.DirectorySeparatorChar).Should().Be(inner);
    }

    [Fact]
    public void FindFile_NothingFound_ReturnsNullOrAFileAboveTheTempDirectory()
    {
        // The temp directory's own ancestors are outside this test's control, so only a file
        // inside the test directory is ruled out.
        var found = CanOpenValidationConfiguration.FindFile(P("a", "dev.eds"));

        (found == null || !found.StartsWith(_root, StringComparison.OrdinalIgnoreCase)).Should().BeTrue();
    }

    [Fact]
    public void FindFile_NotAConfigurationName_IsIgnored()
    {
        File.WriteAllText(P("other.json"), "{}");
        Directory.CreateDirectory(P(CanOpenValidationConfiguration.DefaultFileName));

        var found = CanOpenValidationConfiguration.FindFile(P("dev.eds"));

        (found == null || !found.StartsWith(_root, StringComparison.OrdinalIgnoreCase)).Should().BeTrue();
    }

    [Fact]
    public void DefaultFileName_IsEdsdcfCheckJson() =>
        CanOpenValidationConfiguration.DefaultFileName.Should().Be("edsdcf-check.json");

    // ---- null arguments ------------------------------------------------------------------

    [Fact]
    public void NullArguments_ThrowArgumentNullException()
    {
        var config = CanOpenValidationConfiguration.Empty;

        ((Action)(() => CanOpenValidationConfiguration.Parse(null!, _root))).Should().Throw<ArgumentNullException>().WithParameterName("json");
        ((Action)(() => CanOpenValidationConfiguration.Parse("{}", null!))).Should().Throw<ArgumentNullException>().WithParameterName("baseDirectory");
        ((Action)(() => CanOpenValidationConfiguration.LoadFile(null!))).Should().Throw<ArgumentNullException>().WithParameterName("path");
        ((Action)(() => CanOpenValidationConfiguration.FindFile(null!))).Should().Throw<ArgumentNullException>().WithParameterName("deviceFilePath");
        ((Action)(() => config.IsExcluded(null!))).Should().Throw<ArgumentNullException>().WithParameterName("file");
        ((Action)(() => config.GetSeverityOverrides(null!))).Should().Throw<ArgumentNullException>().WithParameterName("file");
        ((Action)(() => config.Apply(null!, CanOpenIniValidationOptions.Default))).Should().Throw<ArgumentNullException>().WithParameterName("file");
        ((Action)(() => config.Apply("a.eds", null!))).Should().Throw<ArgumentNullException>().WithParameterName("options");
    }
}
