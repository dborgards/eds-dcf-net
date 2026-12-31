namespace EdsDcfNet.Tests.IniValidation;

using System.Text.RegularExpressions;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Tests.Infrastructure;
using EdsDcfNet.Validation;

public class CanOpenValidationRuleCatalogTests
{
    private static readonly Regex RuleCode = new("\"([A-Z]{3}[0-9]{3})\"", RegexOptions.CultureInvariant);

    [Fact]
    public void All_HasUniqueIdsAndTitles()
    {
        var rules = CanOpenValidationRuleCatalog.All;

        rules.Should().NotBeEmpty();
        rules.Select(r => r.Id).Should().OnlyHaveUniqueItems();
        rules.Should().OnlyContain(r => !string.IsNullOrWhiteSpace(r.Title) && r.HelpUri == null);
    }

    [Fact]
    public void All_MatchesEveryCodeTheIniValidatorEmits()
    {
        var source = Path.Combine(FindRepoRoot(), "src", "EdsDcfNet", "Validation", "Ini");
        var files = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Select(text => Regex.Replace(text, @"(?m)^\s*///.*$", string.Empty))
            .ToArray();

        // Raw checks pass a fully qualified identifier. Only the optional library
        // pass uses bare fallback codes. Catch a missing suffix even if another
        // emission of the same rule does have one.
        var bare = files.SelectMany(text => RuleCode.Matches(text).Cast<Match>())
            .Select(m => m.Groups[1].Value).ToArray();
        bare.Should().BeEquivalentTo(new[] { "LIB001", "LIB002", "LIB003" });
        var qualified = new Regex("\"([A-Z]{3}[0-9]{3}\\.[a-z0-9]+(?:-[a-z0-9]+)*)\"", RegexOptions.CultureInvariant);
        var causes = files.SelectMany(text => qualified.Matches(text).Cast<Match>())
            .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var catalog = CanOpenValidationRuleCatalog.All;
        catalog.SelectMany(rule => rule.Causes).Should().BeEquivalentTo(causes);
        var emitted = causes.Select(c => c.Substring(0, 6)).Concat(bare).Concat(DeviceReaderCodes().Values).ToHashSet(StringComparer.Ordinal);
        var fdCodes = typeof(ValidationIssueCodes).GetFields()
            .Where(f => f.IsLiteral && f.Name.StartsWith("Fd", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!);
        catalog.Select(r => r.Id).Should().BeEquivalentTo(emitted.Concat(fdCodes));
    }

    [Fact]
    public void GetCauses_SupportsModelRulesAndUnknownIds()
    {
        CanOpenValidationRuleCatalog.GetCauses("ini_text_not_round_trippable")
            .Should().Contain("INI_TEXT_NOT_ROUND_TRIPPABLE.key-comment");
        CanOpenValidationRuleCatalog.GetCauses(ValidationIssueCodes.XddLexicalValueInvalid)
            .Should().Contain("XDD_LEXICAL_VALUE_INVALID.enumeration");
        CanOpenValidationRuleCatalog.GetCauses("unknown").Should().BeEmpty();
        CanOpenValidationRuleCatalog.GetCauses(null!).Should().BeEmpty();
        CanOpenValidationRuleCatalog.GetCauses("prf004").Should().HaveCount(9);
    }

    [Theory]
    [InlineData("", "device-type-unreadable")]
    [InlineData("[1000]\nDefaultValue=0xFFFF0191\n[67FF]\nDefaultValue=bad", "logical-functions-unreadable")]
    [InlineData("[1000]\nDefaultValue=0xFFFF0191", "no-usable-logical-device")]
    [InlineData("[1000]\n[1000sub0]\nDefaultValue=2\n[1000sub1]\nDefaultValue=406\n[1000sub2]\nDefaultValue=401", "fd-encoder-unresolved")]
    [InlineData("[1000]\nDefaultValue=999", "profile-unsupported")]
    [InlineData("[1000]\nDefaultValue=0x01010191", "cia401-generic-only")]
    [InlineData("[1000]\nDefaultValue=408", "cia408-resolution-reserved")]
    [InlineData("[1000]\nDefaultValue=0x42000198", "cia408-pq-conflict")]
    [InlineData("[1000]\nDefaultValue=0x20000198", "cia408-control-mode-unknown")]
    public void ValidateString_ProfileGap_KeepsCauseAcrossOverride(string text, string suffix)
    {
        var options = new CanOpenIniValidationOptions
        {
            IncludeProfileValidation = true,
            SeverityOverrides = new Dictionary<string, IniValidationSeverity?> { ["prf004"] = IniValidationSeverity.Error },
        };

        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds, null, options);

        issues.Should().Contain(i => i.Code == "PRF004" && i.Cause == "PRF004." + suffix && i.Severity == IniValidationSeverity.Error);
        foreach (var issue in issues)
        {
            CanOpenValidationRuleCatalog.GetCauses(issue.Code).Should().Contain(issue.Cause!);
        }
    }

    [Fact]
    public void ValidateString_SameCode_DistinguishesMalformedHeaderFromMissingEquals()
    {
        var issues = CanOpenIniValidator.ValidateString("[bad\n[ok]\nvalue", CanOpenIniFormat.Eds);

        issues.Where(i => i.Code == "INI001").Select(i => i.Cause)
            .Should().Equal("INI001.malformed-section", "INI001.missing-equals");
    }

    [Fact]
    public void All_EveryRuleIsAssertedByAtLeastOneTest()
    {
        var tests = Path.Combine(FindRepoRoot(), "tests", "EdsDcfNet.Tests");
        var readerCodes = DeviceReaderCodes();
        var sources = Directory.GetFiles(tests, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.EndsWith(nameof(CanOpenValidationRuleCatalogTests) + ".cs", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToList();
        var asserted = sources
            .SelectMany(text => RuleCode.Matches(text).Cast<Match>())
            .Select(m => m.Groups[1].Value)
            .Concat(readerCodes
                .Where(code => sources.Any(text => text.Contains("ParseDiagnosticCodes." + code.Key, StringComparison.Ordinal)))
                .Select(code => code.Value))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var field in typeof(ValidationIssueCodes).GetFields().Where(f => f.IsLiteral && f.Name.StartsWith("Fd", StringComparison.Ordinal)))
            if (sources.Any(text => text.Contains("i.Code == " + field.Name, StringComparison.Ordinal)))
                asserted.Add((string)field.GetRawConstantValue()!);
        CanOpenValidationRuleCatalog.All.Select(r => r.Id).Should().BeSubsetOf(asserted);
    }

    [Theory]
    [InlineData("VAL001", IniValidationSeverity.Error)]
    [InlineData("val001", IniValidationSeverity.Error)]
    [InlineData("INI003", IniValidationSeverity.Warning)]
    public void TryGet_KnownId_ReturnsRule(string id, IniValidationSeverity severity)
    {
        CanOpenValidationRuleCatalog.TryGet(id, out var rule).Should().BeTrue();

        rule!.Id.Should().Be(id.ToUpperInvariant());
        rule.DefaultSeverity.Should().Be(severity);
        rule.SpecReference.Should().StartWith("CiA 306-1");
    }

    [Theory]
    [InlineData("XYZ999")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGet_UnknownId_ReturnsFalse(string? id)
    {
        CanOpenValidationRuleCatalog.TryGet(id!, out var rule).Should().BeFalse();

        rule.Should().BeNull();
    }

    [Fact]
    public void All_ReaderCodesAreWarnings()
    {
        foreach (var code in DeviceReaderCodes().Values)
        {
            CanOpenValidationRuleCatalog.TryGet(code, out var rule).Should().BeTrue(code);
            rule!.DefaultSeverity.Should().Be(IniValidationSeverity.Warning, code);
        }
    }

    /// <summary>Device reader codes include both INI and XML diagnostics.</summary>
    private static Dictionary<string, string> DeviceReaderCodes() =>
        typeof(ParseDiagnosticCodes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (Name: f.Name, Value: (string)f.GetRawConstantValue()!))
            .Where(f => !f.Value.StartsWith("CPJ_", StringComparison.Ordinal)
                && f.Value != ParseDiagnosticCodes.XddUniqueIdRefIndirect) // Legacy API constant, no longer emitted.
            .ToDictionary(f => f.Name, f => f.Value, StringComparer.Ordinal);

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(TestOutputDirectory.Value);
        while (current != null && !File.Exists(Path.Combine(current.FullName, "EdsDcfNet.slnx")))
        {
            current = current.Parent;
        }

        return current?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
