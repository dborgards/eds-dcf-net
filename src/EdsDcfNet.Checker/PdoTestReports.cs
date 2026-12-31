namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Text;
using System.Text.Json;
using EdsDcfNet.PdoTesting;

/// <summary>The outcome of the test cases of one device description.</summary>
/// <param name="Device">Path of the device description as given on the command line.</param>
/// <param name="Tests">Path of the file with the test cases.</param>
/// <param name="Results">One result for each test case.</param>
public sealed record PdoTestRun(string Device, string Tests, IReadOnlyList<PdoTestResult> Results)
{
    /// <summary>How many test cases failed.</summary>
    public int Failed => Results.Count(r => !r.Passed);
}

/// <summary>Writes the text, JSON and SARIF reports of <c>edsdcf-check pdo-test</c>.</summary>
public static class PdoTestReports
{
    private const string InvalidLength = "Frame length cannot be encoded by a CAN FD DLC.";
    private const string PayloadExceeded = "Frame exceeds the payload limit at 1042h.";
    private const string PdoMissing = "The file has no such PDO, or none whose mapping describes a CAN frame.";

    // In the order of RuleIndex.
    private static readonly (string Id, string Title, string Description)[] Rules =
    [
        ("PDT001", "Value differs", "The device description reads another value out of the frame than the test case expects."),
        ("PDT002", "Object not in the PDO", "The PDO no longer carries an object the test case expects."),
        ("PDT003", "Frame too short", "The frame of the test case ends before an object it expects."),
        ("PDT004", "PDO missing", PdoMissing),
        ("PDT005", "Frame too long", PayloadExceeded),
        ("PDT006", "Invalid frame length", InvalidLength),
    ];

    /// <summary>Writes the test cases with what differs, and a summary.</summary>
    /// <param name="writer">Target.</param>
    /// <param name="run">The outcome.</param>
    /// <param name="onlyFailed">Whether to leave out the test cases that passed.</param>
    public static void WriteText(TextWriter writer, PdoTestRun run, bool onlyFailed)
    {
        writer.WriteLine(run.Device + ": " + (run.Failed > 0 ? "FAILED" : "PASSED") + " (" + run.Tests + ")");
        PdoTestResult[] listed = [.. run.Results.Where(r => !onlyFailed || !r.Passed)];
        foreach (var result in listed)
        {
            writer.WriteLine("  " + (result.Passed ? "passed " : "failed ") + result.Case.PdoName + " " + result.Case.Name);
            if (result.FdLayout is { } layout)
            {
                foreach (var e in layout.Entries)
                    writer.WriteLine(FormattableString.Invariant($"    0x{e.Index:X4}:{e.SubIndex:X2} at bit {e.StartBit}, {e.BitLength} bits"));
                if (result.IsFrameLengthInvalid)
                    writer.WriteLine("    " + InvalidLength);
                if (result.IsFrameTooLong)
                    writer.WriteLine("    " + PayloadExceeded);
                if (result.IsPdoMissing || result.IsFrameTooShort)
                    writer.WriteLine("    " + (layout.Problem ?? (layout.FrameBytes == 0 ? "Mapping disabled."
                        : FormattableString.Invariant($"Frame too short. Expected at least {layout.FrameBytes} bytes."))));
            }
            else if (result.IsPdoMissing)
            {
                writer.WriteLine("    " + PdoMissing);
            }

            foreach (var deviation in result.Deviations)
            {
                writer.WriteLine("    " + deviation.ToDisplayString());
            }
        }

        writer.WriteLine();
        writer.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0} test case(s): {1} passed, {2} failed.",
            run.Results.Count,
            run.Results.Count - run.Failed,
            run.Failed));
    }

    /// <summary>Writes the JSON report: both files, the counts and the listed test cases.</summary>
    /// <param name="writer">Target.</param>
    /// <param name="run">The outcome.</param>
    /// <param name="onlyFailed">Whether to leave out the test cases that passed.</param>
    public static void WriteJson(TextWriter writer, PdoTestRun run, bool onlyFailed)
    {
        var payload = new
        {
            device = run.Device,
            tests = run.Tests,
            passed = run.Results.Count - run.Failed,
            failed = run.Failed,
            results = run.Results.Where(r => !onlyFailed || !r.Passed).Select(r => new
            {
                name = r.Case.Name,
                pdo = r.Case.PdoName,
                frame = FrameOf(r.Case),
                passed = r.Passed,
                pdoMissing = r.IsPdoMissing,
                fdLayout = r.FdLayout,
                frameLengthInvalid = r.FdLayout == null ? (bool?)null : r.IsFrameLengthInvalid,
                frameTooLong = r.FdLayout == null ? (bool?)null : r.IsFrameTooLong,
                frameTooShort = r.FdLayout == null ? (bool?)null : r.IsFrameTooShort,
                deviations = r.Deviations.Select(d => new
                {
                    code = Rules[RuleIndex(d)].Id,
                    @object = d.Expected.Address,
                    expected = d.Expected.Value,
                    actual = d.Actual,
                }),
            }),
        };

        writer.WriteLine(JsonSerializer.Serialize(payload, Reports.JsonOptions));
    }

    /// <summary>
    /// Writes a SARIF 2.1.0 log with one run and one result for each value that differs. Every result
    /// lies in the device description, the file a pull request changes; in an EDS or DCF at the line
    /// of the mapping entry, with the object itself as related location.
    /// </summary>
    /// <param name="writer">Target.</param>
    /// <param name="run">The outcome.</param>
    /// <param name="baseDirectory">Paths below this directory are written as relative URIs.</param>
    public static void WriteSarif(TextWriter writer, PdoTestRun run, string baseDirectory)
    {
        var uri = Reports.ToArtifactUri(run.Device, baseDirectory);
        var lines = CompatibilityCommand.IsXml(run.Device) ? null : EntryLines.Of(File.ReadLines(run.Device));

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, Reports.WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("$schema", Reports.SarifSchema);
            json.WriteString("version", "2.1.0");
            json.WriteStartArray("runs");
            json.WriteStartObject();
            json.WriteStartObject("tool");
            json.WriteStartObject("driver");
            json.WriteString("name", "edsdcf-check");
            json.WriteString("version", Reports.ToolVersion);
            json.WriteString("informationUri", Reports.InformationUri);
            json.WriteStartArray("rules");
            foreach (var (id, title, description) in Rules)
            {
                json.WriteStartObject();
                json.WriteString("id", id);
                WriteText(json, "shortDescription", title);
                WriteText(json, "fullDescription", description);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndObject();
            json.WriteStartArray("results");
            foreach (var result in run.Results)
            {
                if (result.IsPdoMissing)
                {
                    WriteResult(json, result.Case, null, uri, lines);
                }

                if (result.IsFrameLengthInvalid)
                    WriteResult(json, result.Case, null, uri, lines, frameRule: 5);
                if (result.IsFrameTooLong)
                    WriteResult(json, result.Case, null, uri, lines, frameRule: 4);
                if (result.IsFrameTooShort && result.Deviations.All(d => RuleIndex(d) != 2))
                    WriteResult(json, result.Case, null, uri, lines, frameRule: 2);
                foreach (var deviation in result.Deviations)
                {
                    WriteResult(json, result.Case, deviation, uri, lines);
                }
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndArray();
            json.WriteEndObject();
        }

        writer.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }

    private static void WriteResult(Utf8JsonWriter json, PdoTestCase test, PdoDeviation? deviation, string uri, EntryLines? lines, int? frameRule = null)
    {
        var rule = frameRule ?? (deviation is null ? 3 : RuleIndex(deviation));
        json.WriteStartObject();
        json.WriteString("ruleId", Rules[rule].Id);
        json.WriteNumber("ruleIndex", rule);
        json.WriteString("level", "error");
        WriteText(json, "message", "Test case '" + test.Name + "', " + test.PdoName + " with " + FrameOf(test) + ": " + (rule == 2 && deviation is null ? "Frame too short for the complete mapping." : deviation is null ? Rules[rule].Description : deviation.ToDisplayString() + "."));

        json.WriteStartArray("locations");
        WriteLocation(json, uri, lines?.Find(test.MappingIndex, deviation?.MappingSubIndex, "ParameterValue"), test.PdoName, null);
        json.WriteEndArray();

        // The cause can lie in the mapping or in the data type of the object.
        if (deviation is not null && lines?.Find(deviation.Expected.Index, deviation.Expected.SubIndex, "DataType") is { } line)
        {
            json.WriteStartArray("relatedLocations");
            WriteLocation(json, uri, line, deviation.Expected.Address, "The object " + deviation.Expected.Address + ".");
            json.WriteEndArray();
        }

        json.WriteEndObject();
    }

    private static void WriteLocation(Utf8JsonWriter json, string uri, int? line, string name, string? message)
    {
        json.WriteStartObject();
        json.WriteStartObject("physicalLocation");
        json.WriteStartObject("artifactLocation");
        json.WriteString("uri", uri);
        json.WriteEndObject();
        if (line is { } number)
        {
            json.WriteStartObject("region");
            json.WriteNumber("startLine", number);
            json.WriteEndObject();
        }

        json.WriteEndObject();
        json.WriteStartArray("logicalLocations");
        json.WriteStartObject();
        json.WriteString("name", name);
        json.WriteString("kind", "object");
        json.WriteEndObject();
        json.WriteEndArray();
        if (message is not null)
        {
            WriteText(json, "message", message);
        }

        json.WriteEndObject();
    }

    private static void WriteText(Utf8JsonWriter json, string name, string text)
    {
        json.WriteStartObject(name);
        json.WriteString("text", text);
        json.WriteEndObject();
    }

    private static int RuleIndex(PdoDeviation deviation)
        => deviation.Actual is not null ? 0 : deviation.MappingSubIndex is null ? 1 : 2;

    private static string FrameOf(PdoTestCase test) => string.Join(' ', test.Frame.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
}
