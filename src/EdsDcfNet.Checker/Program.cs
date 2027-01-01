namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Text;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Validation;
using Finding = EdsDcfNet.Validation.IniValidationIssue;
using Severity = EdsDcfNet.Validation.IniValidationSeverity;

/// <summary>
/// edsdcf-check — validates CiA 306 EDS/DCF files and prints every problem found.
/// </summary>
/// <remarks>
/// Exit codes: 0 = no errors, 1 = errors found (or warnings with --warnings-as-errors),
/// 2 = usage or I/O problem, including when every given file is skipped or the EDS that a DCF
/// is to be checked against is not available. An unreadable file
/// does not stop the run: the remaining files are still checked and exit code 2 is returned
/// at the end (it takes precedence over 1, because the result is incomplete).
/// </remarks>
public static class Program
{
    private const string Usage =
        """
        edsdcf-check - validate CiA 306 EDS/DCF files and XDD/XDC profiles

        Usage:
          edsdcf-check [options] <file|directory>...
          edsdcf-check network [--json] <directory|file>...
          edsdcf-check --list-rules [--format text|json]
          edsdcf-check compatibility --baseline <file> --candidate <file> [options]
                                       (see edsdcf-check compatibility --help)
          edsdcf-check archive <file>  Write a JSON device snapshot to standard output.
          edsdcf-check pdo-test <file> [--tests <file>] [options]
                                       (see edsdcf-check pdo-test --help)

        Directories are searched recursively for *.eds, *.dcf, *.xdd and *.xdc files.

        Options:
          --format <text|json|sarif>   Report format (default text).
          --json                       Same as --format json.
          -o, --output <file>          Write the report to a file instead of stdout.
          --severity <ID>=<level>      Set a rule to error, warning or none (repeatable).
          --config <file>              JSON file with severity overrides and path globs.
          --list-rules                 Print every rule with its default severity.
          -q, --quiet                  Only report errors (hide warnings).
          --warnings-as-errors         Exit with code 1 when warnings are found.
          --no-library                 Skip the reader/model validation pass for INI files.
          --fd-strict                  Reject legacy syntax and incomplete CANopen FD XML.
          --fd-schema <directory>      Validate against local CiA 1311-1 schemas (implies --fd-strict).
          --fd-roles <list>            Comma-separated sync-producer, sync-consumer, time, emcy-producer, nmt-manager.
          --fd-compatibility           Accept legacy CANopen FD XDD/XDC conventions during validation.
          --profiles                   Check supported device profiles (CiA 401, 402, 404, 406, 408, 410 and 450).
          --profile <number>           Override profile number (1..65535); enables --profiles.
          --eds <file>                 Check every DCF against this EDS.
          --last-eds                   Check every DCF against the EDS its LastEDS names, in its folder.
          --version                    Print the checker version and exit.
          -h, --help                   Show this help.

        Exit codes: 0 = valid, 1 = errors found, 2 = usage or I/O problem.
        An unreadable file or directory is reported and skipped; the rest is still checked.
        Exit code 2 is also used when every given file is skipped (unsupported extension).
        """;

    public static int Main(string[] args)
    {
        if (args is ["network", ..])
        {
            return NetworkCommand.Run(args[1..]);
        }

        if (args.Length > 0 && args[0] == CompatibilityCommand.Name)
        {
            return CompatibilityCommand.Run(args[1..]);
        }

        if (args is ["archive", ..])
        {
            return ArchiveCommand.Run(args[1..]);
        }

        if (args.Length > 0 && args[0] == PdoTestCommand.Name)
        {
            return PdoTestCommand.Run(args[1..]);
        }

        var format = "text";
        string? output = null;
        string? configPath = null;
        var severities = new List<string>();
        var listRules = false;
        var quiet = false;
        var warningsAsErrors = false;
        var runLibrary = true;
        var profiles = false;
        var fdCompatibility = false;
        var fdStrict = false;
        string? fdSchema = null;
        var fdRoles = CanOpenFdRoles.None;
        ushort? profileNumber = null;
        string? edsPath = null;
        var lastEds = false;
        var inputs = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--json": format = "json"; break;
                case "--fd-schema" or "--fd-roles" or "--format" or "-o" or "--output" or "--severity" or "--config" or "--profile" or "--eds":
                    if (i + 1 >= args.Length)
                    {
                        return UsageError("Option '" + arg + "' needs a value.");
                    }

                    var value = args[++i];
                    switch (arg)
                    {
                        case "--format":
                            if (value is not ("text" or "json" or "sarif"))
                            {
                                return UsageError("Unknown format '" + value + "'. Use text, json or sarif.");
                            }

                            format = value;
                            break;
                        case "--severity": severities.Add(value); break;
                        case "--config": configPath = value; break;
                        case "--eds": edsPath = value; break;
                        case "--fd-schema":
                            if (string.IsNullOrWhiteSpace(value))
                                return UsageError("Expected a local schema directory.");
                            fdSchema = value;
                            fdStrict = true;
                            break;
                        case "--fd-roles":
                            if (!CanOpenValidationOptions.TryParseFdRoles(value, out var roles))
                                return UsageError("Invalid --fd-roles list.");
                            fdRoles |= roles;
                            break;
                        case "--profile":
                            if (!ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number == 0)
                                return UsageError("Profile number must be a decimal integer in 1..65535.");
                            profileNumber = number;
                            break;
                        default: output = value; break;
                    }

                    break;
                case "--list-rules": listRules = true; break;
                case "-q" or "--quiet": quiet = true; break;
                case "--warnings-as-errors": warningsAsErrors = true; break;
                case "--no-library": runLibrary = false; break;
                case "--profiles": profiles = true; break;
                case "--fd-strict": fdStrict = true; break;
                case "--fd-compatibility": fdCompatibility = true; break;
                case "--last-eds": lastEds = true; break;
                case "--version":
                    Console.WriteLine(Reports.ToolVersion);
                    return 0;
                case "-h" or "--help" or "/?":
                    Console.WriteLine(Usage);
                    return 0;
                default:
                    if (arg.StartsWith('-'))
                    {
                        return UsageError("Unknown option '" + arg + "'.");
                    }

                    inputs.Add(arg);
                    break;
            }
        }

        if (listRules)
        {
            return Emit(output, writer => Reports.WriteRules(writer, format == "json"));
        }

        if (inputs.Count == 0)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (edsPath is not null && lastEds)
        {
            return UsageError("Use either --eds or --last-eds.");
        }

        if (fdStrict && fdCompatibility)
            return UsageError("Cannot combine --fd-compatibility with --fd-strict or --fd-schema.");
        CanOpenFdReadOptions? read = null;
        if (fdStrict)
        {
            try
            {
                read = new()
                {
                    StrictParsing = true, ApplyToFdOnly = true,
                    Schema = fdSchema == null ? null : CanOpenFdSchema.Load(fdSchema)
                };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                or System.Xml.XmlException or System.Xml.Schema.XmlSchemaException or NotSupportedException)
            {
                return UsageError("Cannot load FD schema. " + ex.Message);
            }
        }

        CheckerConfig config;
        try
        {
            config = configPath is null ? new CheckerConfig() : CheckerConfig.Load(configPath, File.ReadAllText(configPath));
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Invalid config '" + configPath + "': " + ex.Message);
            return 2;
        }

        try
        {
            foreach (var severity in severities)
            {
                config.AddCommandLineOverride(severity);
            }
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine("Invalid --severity: " + ex.Message);
            return 2;
        }

        var dataSheets = new DataSheets(edsPath, lastEds);
        if (edsPath is not null && !dataSheets.TryLoadGiven(out var edsError))
        {
            Console.Error.WriteLine("Cannot read '" + edsPath + "': " + edsError);
            return 2;
        }

        var files = new List<string>();
        var unreadable = 0;
        var withoutEds = 0;
        foreach (var input in inputs)
        {
            if (Directory.Exists(input))
            {
                var errors = new List<string>();
                WalkDirectory(input, Directory.EnumerateFiles, Directory.EnumerateDirectories, files, errors);
                foreach (var error in errors)
                {
                    Console.Error.WriteLine("Cannot read " + error);
                    unreadable++;
                }
            }
            else if (File.Exists(input))
            {
                files.Add(input);
            }
            else
            {
                Console.Error.WriteLine("File or directory not found: " + input);
                return 2;
            }
        }

        var results = new List<FileResult>();
        var skipped = 0;
        foreach (var file in files)
        {
            if (!IsEds(file) && !IsDcf(file) && !IsXml(file))
            {
                skipped++;
                Console.Error.WriteLine("Skipping '" + file + "': expected .eds, .dcf, .xdd or .xdc.");
                continue;
            }

            if (config.IsExcluded(file))
            {
                continue;
            }

            try
            {
                DataSheet? dataSheet = null;
                if (IsDcf(file) && !dataSheets.TryFind(file, out dataSheet, out var problem, out var isIncomplete))
                {
                    Console.Error.WriteLine("'" + file + "' was not checked against its EDS: " + problem);
                    withoutEds += isIncomplete ? 1 : 0;
                }

                results.Add(new FileResult(file, CheckFile(file, config.OptionsFor(file, runLibrary, profiles, profileNumber, dataSheet), fdCompatibility, fdRoles, read)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep sweeping: one unreadable file must not hide the findings of the others.
                Console.Error.WriteLine("Cannot read '" + file + "': " + ex.Message);
                unreadable++;
            }
        }

        // A wrong-type path must not look like a clean pass to CI. Directories that
        // simply contain no EDS/DCF files are unchanged (zero files checked, exit 0).
        if (results.Count == 0 && skipped > 0 && unreadable == 0)
        {
            Console.Error.WriteLine("No supported device files were checked.");
            return 2;
        }

        var minimum = quiet ? Severity.Error : Severity.Warning;
        var written = Emit(output, writer =>
        {
            switch (format)
            {
                case "json": Reports.WriteJson(writer, results, minimum); break;
                case "sarif": Reports.WriteSarif(writer, results, minimum, Directory.GetCurrentDirectory()); break;
                default: Reports.WriteText(writer, results, minimum, color: output is null && !Console.IsOutputRedirected); break;
            }
        });

        var all = results.SelectMany(r => r.Findings).ToList();
        var failed = all.Any(f => f.Severity == Severity.Error) ||
                     (warningsAsErrors && all.Any(f => f.Severity == Severity.Warning));
        if (unreadable > 0)
        {
            Console.Error.WriteLine(unreadable.ToString(CultureInfo.InvariantCulture) + " file or directory input(s) could not be read.");
        }

        if (withoutEds > 0)
        {
            Console.Error.WriteLine(withoutEds.ToString(CultureInfo.InvariantCulture) + " DCF file(s) could not be checked against their EDS.");
        }

        if (unreadable > 0 || withoutEds > 0)
        {
            return 2;
        }

        return written != 0 ? written : failed ? 1 : 0;
    }

    /// <summary>
    /// Adds the EDS/DCF files of a (lazy) enumeration to <paramref name="files"/>, sorted. When the
    /// enumeration throws an I/O error midway, the files yielded before it are kept and
    /// <see langword="false"/> is returned.
    /// </summary>
    public static bool CollectSweepFiles(IEnumerable<string> enumeration, List<string> files, out string? error)
    {
        var found = new List<string>();
        error = null;
        try
        {
            foreach (var f in enumeration)
            {
                if (IsEds(f) || IsDcf(f) || IsXml(f))
                {
                    found.Add(f);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
        }

        found.Sort(StringComparer.OrdinalIgnoreCase);
        files.AddRange(found);
        return error is null;
    }

    /// <summary>
    /// Walks <paramref name="root"/> recursively and adds its EDS/DCF files to <paramref name="files"/>.
    /// A directory that cannot be listed is described in <paramref name="errors"/> and its siblings
    /// are still visited, so an inaccessible subtree never makes the sweep look complete.
    /// </summary>
    public static void WalkDirectory(
        string root,
        Func<string, IEnumerable<string>> listFiles,
        Func<string, IEnumerable<string>> listDirectories,
        List<string> files,
        List<string> errors)
    {
        var start = files.Count;
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            if (!CollectSweepFiles(Defer(() => listFiles(dir)), files, out var fileError))
            {
                errors.Add("'" + dir + "': " + fileError);
            }

            try
            {
                foreach (var sub in listDirectories(dir))
                {
                    pending.Push(sub);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add("'" + dir + "': " + ex.Message);
            }
        }

        files.Sort(start, files.Count - start, StringComparer.OrdinalIgnoreCase);

        static IEnumerable<string> Defer(Func<IEnumerable<string>> source)
        {
            // Lets CollectSweepFiles catch a failure raised by the listing call itself.
            foreach (var item in source())
            {
                yield return item;
            }
        }
    }

    public static List<Finding> CheckFile(string file, bool runLibrary) =>
        CheckFile(file, new CanOpenIniValidationOptions
        {
            IncludeReaderDiagnostics = runLibrary,
            IncludeModelValidation = runLibrary,
        });

    public static List<Finding> CheckFile(string file, CanOpenIniValidationOptions options) =>
        CheckFile(file, options, false, CanOpenFdRoles.None, null);

    private static List<Finding> CheckFile(string file, CanOpenIniValidationOptions options, bool fdCompatibility, CanOpenFdRoles roles, CanOpenFdReadOptions? read) =>
        IsXml(file) ? CheckXml(file, options, fdCompatibility, roles, read) : CanOpenIniValidator.ValidateFile(
            file,
            IsDcf(file) ? CanOpenIniFormat.Dcf : CanOpenIniFormat.Eds,
            options).ToList();

    private static bool IsXml(string file) => Path.GetExtension(file).ToLowerInvariant() is ".xdd" or ".xdc";

    private static List<Finding> CheckXml(string file, CanOpenIniValidationOptions options, bool fdCompatibility, CanOpenFdRoles roles, CanOpenFdReadOptions? read)
    {
        var overrides = new Dictionary<string, Severity?>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in options.SeverityOverrides)
            overrides[pair.Key] = pair.Value;
        var validation = new CanOpenValidationOptions
        {
            FdRoles = roles,
            FdCompatibility = fdCompatibility,
            CheckFdProfiles = options.IncludeProfileValidation,
            FdProfileOverride = options.ProfileNumberOverride
        };
        var results = new List<Finding>();
        IReadOnlyList<ValidationIssue> issues;
        try
        {
            issues = file.EndsWith(".xdc", StringComparison.OrdinalIgnoreCase)
                ? CanOpenFile.Validate(WithDiagnostics(CanOpenFile.Xdc.ReadFileWithDiagnostics(file, read)), validation)
                : CanOpenFile.Validate(WithDiagnostics(CanOpenFile.Xdd.ReadFileWithDiagnostics(file, read)), validation);
        }
        catch (Exceptions.EdsParseException ex)
        {
            issues = [new ValidationIssue("File", ex.Message, "LIB002")];
        }

        foreach (var issue in issues)
        {
            var code = issue.Code ?? "LIB003";
            Severity? level = issue.Severity == ValidationSeverity.Error ? Severity.Error : Severity.Warning;
            if (overrides.TryGetValue(code, out var configured))
                level = configured;
            if (level != null)
                results.Add(new(level.Value, code, file, null, issue.Path, null, null, issue.Message));
        }
        return results;

        T WithDiagnostics<T>(CanOpenReadResult<T> input) where T : class
        {
            foreach (var diagnostic in input.Diagnostics)
                if (XmlReaderFinding(file, diagnostic, overrides) is { } finding)
                    results.Add(finding);
            return input.Model;
        }
    }

    internal static Finding? XmlReaderFinding(string file, ParseDiagnostic diagnostic,
        IReadOnlyDictionary<string, Severity?> overrides)
    {
        var code = string.IsNullOrEmpty(diagnostic.Code) ? "LIB001" : diagnostic.Code;
        if (!overrides.TryGetValue(code, out var severity))
            severity = diagnostic.Severity == ParseSeverity.Error ? Severity.Error : Severity.Warning;
        return severity.HasValue
            ? new(severity.Value, code, file, diagnostic.Line, diagnostic.Path, null, diagnostic.RawValue, diagnostic.Message)
            : null;
    }

    private static bool IsEds(string file) => file.EndsWith(".eds", StringComparison.OrdinalIgnoreCase);

    private static bool IsDcf(string file) => file.EndsWith(".dcf", StringComparison.OrdinalIgnoreCase);

    private static int UsageError(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine(Usage);
        return 2;
    }

    /// <summary>Writes a report to stdout or, with <paramref name="output"/>, to a UTF-8 file. Returns 2 on an I/O error.</summary>
    internal static int Emit(string? output, Action<TextWriter> write)
    {
        if (output is null)
        {
            write(Console.Out);
            return 0;
        }

        try
        {
            using var writer = new StreamWriter(output, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            write(writer);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Cannot write '" + output + "': " + ex.Message);
            return 2;
        }
    }
}
