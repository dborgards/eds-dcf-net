namespace EdsDcfNet.Checker;

using EdsDcfNet.Exceptions;
using EdsDcfNet.PdoTesting;

/// <summary>
/// <c>edsdcf-check pdo-test</c> — runs the PDO test cases of a device, so that a build notices when a
/// new revision of its description reads the same frame another way.
/// </summary>
/// <remarks>Exit codes: 0 = every test case passed, 1 = at least one failed, 2 = usage or I/O problem or no test case.</remarks>
public static class PdoTestCommand
{
    /// <summary>The first argument that selects this command.</summary>
    public const string Name = "pdo-test";

    private const string Usage =
        """
        edsdcf-check pdo-test - does a device description still read its PDOs the same way?

        Usage:
          edsdcf-check pdo-test <file> [--tests <file>] [options]

        Reads the CAN frame of every test case as the device description (.eds, .xdd) or
        configuration (.dcf, .xdc) says and compares the values with the expected ones.
        EdsDcf Studio records such test cases in its PDO simulator.

        Options:
          --tests <file>               The test cases. Without it, the file beside the device
                                       description: device.pdotests.json for device.eds.
          --format <text|json|sarif>   Report format (default text).
          --json                       Same as --format json.
          -o, --output <file>          Write the report to a file instead of stdout.
          -q, --quiet                  Only list test cases that failed.
          -h, --help                   Show this help.

        A test case fails when an expected object has another value, is no longer in the PDO,
        or the PDO is gone. An object that was added to the PDO does not fail it.

        Exit codes: 0 = all passed, 1 = at least one failed, 2 = usage or I/O problem, or a
        file without any test case.
        A value the reader had to replace, such as a malformed number, is a warning on stderr (not with -q).
        """;

    /// <summary>Runs the command with the arguments behind its name.</summary>
    public static int Run(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? device = null;
        string? tests = null;
        string? output = null;
        var format = "text";
        var quiet = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--json": format = "json"; break;
                case "-q" or "--quiet": quiet = true; break;
                case "-h" or "--help" or "/?":
                    Console.WriteLine(Usage);
                    return 0;
                case "--tests" or "--format" or "-o" or "--output":
                    if (i + 1 >= args.Length)
                    {
                        return UsageError("Option '" + arg + "' needs a value.");
                    }

                    var value = args[++i];
                    switch (arg)
                    {
                        case "--tests": tests = value; break;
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
                    if (arg.StartsWith('-'))
                    {
                        return UsageError("Unknown option '" + arg + "'.");
                    }

                    if (device is not null)
                    {
                        return UsageError("Only one device description can be tested at a time.");
                    }

                    device = arg;
                    break;
            }
        }

        if (device is null)
        {
            return UsageError("A device description is needed.");
        }

        if (Path.GetExtension(device).ToLowerInvariant() is not (".eds" or ".xdd" or ".dcf" or ".xdc"))
        {
            return UsageError("Only .eds, .xdd, .dcf and .xdc files can be tested.");
        }

        tests ??= CanOpenPdoTests.PathFor(device);
        if (Read(device, tests, quiet) is not { } results)
        {
            return 2;
        }

        // A build that tests nothing must not look like one that passed.
        if (results.Count == 0)
        {
            Console.Error.WriteLine("'" + tests + "' has no test cases.");
            return 2;
        }

        var run = new PdoTestRun(device, tests, results);
        var written = Program.Emit(output, writer =>
        {
            switch (format)
            {
                case "json": PdoTestReports.WriteJson(writer, run, quiet); break;
                case "sarif": PdoTestReports.WriteSarif(writer, run, Directory.GetCurrentDirectory()); break;
                default: PdoTestReports.WriteText(writer, run, quiet); break;
            }
        });

        return written != 0 ? written : run.Failed > 0 ? 1 : 0;
    }

    // Null when a file cannot be read, which is then said on stderr.
    private static IReadOnlyList<PdoTestResult>? Read(string device, string tests, bool quiet)
    {
        var reading = device;
        try
        {
            if (Path.GetExtension(device).ToLowerInvariant() is ".dcf" or ".xdc")
            {
                var node = CompatibilityCommand.ReadConfiguration(device, quiet);
                reading = tests;
                return CanOpenPdoTests.Run(node, CanOpenPdoTests.LoadFile(tests, node.DeviceInfo.Protocol));
            }
            var description = CompatibilityCommand.ReadDescription(device, quiet);
            reading = tests;
            return CanOpenPdoTests.Run(description, CanOpenPdoTests.LoadFile(tests, description.DeviceInfo.Protocol));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or EdsParseException)
        {
            Console.Error.WriteLine("Cannot read '" + reading + "': " + ex.Message);
            return null;
        }
    }

    private static int UsageError(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine(Usage);
        return 2;
    }
}
