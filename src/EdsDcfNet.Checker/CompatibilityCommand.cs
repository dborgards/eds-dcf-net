namespace EdsDcfNet.Checker;

using System.Globalization;
using EdsDcfNet.Compatibility;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;

/// <summary>
/// <c>edsdcf-check compatibility</c> — rates the changes between two revisions of a device
/// description, so that a build can stop a change that breaks existing machines.
/// </summary>
/// <remarks>Exit codes: 0 = no change as severe as <c>--fail-on</c>, 1 = at least one, 2 = usage or I/O problem.</remarks>
public static class CompatibilityCommand
{
    /// <summary>The first argument that selects this command.</summary>
    public const string Name = "compatibility";

    private const string Usage =
        """
        edsdcf-check compatibility - is a new revision of a device description compatible?

        Usage:
          edsdcf-check compatibility --baseline <file> --candidate <file> [options]
          edsdcf-check compatibility --baseline <file> --candidate <file> --configuration <file>
          edsdcf-check compatibility --list-rules [--format text|json]

        Compares two device descriptions (.eds, .xdd) or two configurations (.dcf, .xdc) and
        rates every change of the object dictionary and of [DeviceInfo]:

          breaking   Something that worked with the baseline no longer works.
          review     It depends on the use of the device whether the change matters.
          extension  The device can do more than before.
          editorial  Text or structure only; the device behaves the same.

        Options:
          --baseline <file>            The revision that is in use.
          --candidate <file>           The revision that is to replace it.
          --configuration <file>       Also rate the changes for a node that uses the device (.dcf,
                                       .xdc): its values, PDOs, node-ID and bit rate. Can be given
                                       more than once; --fail-on then looks at the configurations.
          --fail-on <level>            Exit with code 1 from this level on: breaking (default),
                                       review, or never.
          --format <text|json|sarif>   Report format (default text).
          --json                       Same as --format json.
          -o, --output <file>          Write the report to a file instead of stdout.
          -q, --quiet                  Only list breaking changes and those to review.
          --list-rules                 Print every rule with its rating.
          -h, --help                   Show this help.

        Exit codes: 0 = compatible, 1 = a change as severe as --fail-on, 2 = usage or I/O problem.
        A value the reader had to replace, such as a malformed number, is a warning on stderr (not with -q).
        The result is what the files say. File information, comments, modules, dynamic channels,
        tools, commissioning data and unknown entries are not compared.
        """;

    /// <summary>Runs the command with the arguments behind its name.</summary>
    public static int Run(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? baseline = null;
        string? candidate = null;
        string? output = null;
        var configurations = new List<string>();
        var format = "text";
        var failOn = "breaking";
        var quiet = false;
        var listRules = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--json": format = "json"; break;
                case "-q" or "--quiet": quiet = true; break;
                case "--list-rules": listRules = true; break;
                case "-h" or "--help" or "/?":
                    Console.WriteLine(Usage);
                    return 0;
                case "--baseline" or "--candidate" or "--configuration" or "--fail-on" or "--format" or "-o" or "--output":
                    if (i + 1 >= args.Length)
                    {
                        return UsageError("Option '" + arg + "' needs a value.");
                    }

                    var value = args[++i];
                    switch (arg)
                    {
                        case "--baseline": baseline = value; break;
                        case "--candidate": candidate = value; break;
                        case "--configuration": configurations.Add(value); break;
                        case "--fail-on":
                            if (value is not ("breaking" or "review" or "never"))
                            {
                                return UsageError("Unknown level '" + value + "'. Use breaking, review or never.");
                            }

                            failOn = value;
                            break;
                        case "--format":
                            if (value is not ("text" or "json" or "sarif"))
                            {
                                return UsageError("Unknown format '" + value + "'. Use text, json or sarif.");
                            }

                            format = value;
                            break;
                        default: output = value; break;
                    }

                    break;
                default:
                    return UsageError("Unknown argument '" + arg + "'.");
            }
        }

        if (listRules)
        {
            return Program.Emit(output, writer => CompatibilityReports.WriteRules(writer, format == "json"));
        }

        if (baseline is null || candidate is null)
        {
            return UsageError("Both --baseline and --candidate are needed.");
        }

        if (KindOf(baseline) is not { } kind || KindOf(candidate) is not { } other)
        {
            return UsageError("Only .eds, .xdd, .dcf and .xdc files can be compared.");
        }

        if (kind != other)
        {
            return UsageError("A device description (.eds, .xdd) and a configuration (.dcf, .xdc) cannot be compared for compatibility.");
        }

        if (configurations.Count > 0 && (kind == Kind.Configuration || configurations.Exists(c => KindOf(c) != Kind.Configuration)))
        {
            return UsageError("--configuration takes a .dcf or .xdc file and needs two device descriptions (.eds, .xdd) to compare.");
        }

        if (Read(baseline, candidate, kind, configurations, quiet) is not { } result)
        {
            return 2;
        }

        var minimum = quiet ? CompatibilityImpact.Review : CompatibilityImpact.Editorial;
        var written = Program.Emit(output, writer =>
        {
            switch (format)
            {
                case "json": CompatibilityReports.WriteJson(writer, result, minimum); break;
                case "sarif": CompatibilityReports.WriteSarif(writer, result, minimum, Directory.GetCurrentDirectory()); break;
                default: CompatibilityReports.WriteText(writer, result, minimum); break;
            }
        });

        // With configurations, the question is whether they still work.
        var worst = (result.Configurations.Count == 0 ? result.Findings : result.Configurations.SelectMany(c => c.Findings))
            .Select(f => f.Impact).DefaultIfEmpty().Max();
        var failed = failOn switch
        {
            "breaking" => worst == CompatibilityImpact.Breaking,
            "review" => worst >= CompatibilityImpact.Review,
            _ => false,
        };
        return written != 0 ? written : failed ? 1 : 0;
    }

    private enum Kind
    {
        Description,
        Configuration,
    }

    private static Kind? KindOf(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".eds" or ".xdd" => Kind.Description,
        ".dcf" or ".xdc" => Kind.Configuration,
        _ => null,
    };

    // Null when a file cannot be read, which is then said on stderr.
    private static CompatibilityResult? Read(string baseline, string candidate, Kind kind, List<string> configurations, bool quiet)
    {
        var reading = baseline;
        try
        {
            if (kind == Kind.Configuration)
            {
                var first = ReadConfiguration(baseline, quiet);
                reading = candidate;
                return new CompatibilityResult(baseline, candidate, CanOpenCompatibility.Compare(first, ReadConfiguration(candidate, quiet)), []);
            }

            var before = ReadDescription(baseline, quiet);
            reading = candidate;
            var after = ReadDescription(candidate, quiet);
            var rated = new List<RatedConfiguration>();
            foreach (var file in configurations)
            {
                reading = file;
                var configuration = ReadConfiguration(file, quiet);
                if (!quiet && IsOtherDevice(before.DeviceInfo, configuration.DeviceInfo))
                {
                    Console.Error.WriteLine("Warning: '" + file + "' is the configuration of another device than '" + baseline + "'.");
                }

                rated.Add(new RatedConfiguration(file, CanOpenCompatibility.CompareFor(before, after, configuration)));
            }

            return new CompatibilityResult(baseline, candidate, CanOpenCompatibility.Compare(before, after), rated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EdsParseException)
        {
            Console.Error.WriteLine("Cannot read '" + reading + "': " + ex.Message);
            return null;
        }
    }

    private static bool IsOtherDevice(Models.DeviceInfo device, Models.DeviceInfo configured)
        => device.VendorNumber != configured.VendorNumber || device.ProductNumber != configured.ProductNumber;

    internal static Models.ElectronicDataSheet ReadDescription(string file, bool quiet)
        => ModelOf(file, IsXml(file) ? CanOpenFile.Xdd.ReadFileWithDiagnostics(file) : CanOpenFile.Eds.ReadFileWithDiagnostics(file), quiet);

    internal static Models.DeviceConfigurationFile ReadConfiguration(string file, bool quiet)
        => ModelOf(file, IsXml(file) ? CanOpenFile.Xdc.ReadFileWithDiagnostics(file) : CanOpenFile.Dcf.ReadFileWithDiagnostics(file), quiet);

    // The result rests on what the reader took for a value it could not read, so say where that happened.
    private static TModel ModelOf<TModel>(string file, CanOpenReadResult<TModel> result, bool quiet)
        where TModel : class
    {
        foreach (var diagnostic in quiet ? [] : result.Diagnostics)
        {
            Console.Error.WriteLine("Warning: '" + file + "'" + (diagnostic.Line is { } line ? " line " + line.ToString(CultureInfo.InvariantCulture) : string.Empty) + ": " + diagnostic.Message);
        }

        return result.Model;
    }

    internal static bool IsXml(string file) => Path.GetExtension(file).StartsWith(".x", StringComparison.OrdinalIgnoreCase);

    private static int UsageError(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine(Usage);
        return 2;
    }
}
