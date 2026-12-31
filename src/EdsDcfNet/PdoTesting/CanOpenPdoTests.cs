namespace EdsDcfNet.PdoTesting;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>
/// Regression tests for PDOs: a frame and the values that have to come out of it. They show whether
/// a new revision of a device description still reads the same bytes the same way.
/// </summary>
/// <remarks>
/// <para>
/// The test cases are kept in a JSON file, usually beside the device description. EdsDcf Studio
/// writes the same format.
/// </para>
/// <code>
/// {
///   "pdoTests": 1,
///   "tests": [
///     {
///       "name": "Enabled",
///       "pdo": "RPDO1",
///       "frame": "0F 00 E8 03 00 00",
///       "expected": [
///         { "object": "0x6040:00", "value": "15" },
///         { "object": "0x607A:00", "value": "1000" }
///       ]
///     }
///   ]
/// }
/// </code>
/// <para>
/// Bytes are read as CiA 301 packs them: the first mapped object starts at the lowest bit of byte 0,
/// the lowest byte goes first. Values are raw, without scaling or unit. An object that was added to
/// the PDO does not fail a test case.
/// </para>
/// </remarks>
public static class CanOpenPdoTests
{
    /// <summary>What the name of a file with test cases ends with.</summary>
    public const string FileExtension = ".pdotests.json";

    private const string Version = "1";
    private const int MaxFrameLength = 8;
    private const int MaxPdoNumber = 512;
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly char[] ByteSeparators = { ' ', '\t', ',', ';', '-', ':' };

    /// <summary>Gets where the test cases of a device description are looked for: beside it, under its name.</summary>
    /// <param name="deviceFilePath">The path of the device description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="deviceFilePath"/> is <see langword="null"/>.</exception>
    public static string PathFor(string deviceFilePath)
    {
        ThrowIfNull(deviceFilePath, nameof(deviceFilePath));
        return Path.ChangeExtension(deviceFilePath, null) + FileExtension;
    }

    /// <summary>Reads test cases from a file.</summary>
    /// <param name="path">The file to read, UTF-8 with or without a byte order mark.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The content is invalid.</exception>
    /// <exception cref="IOException">The file cannot be read; I/O exceptions such as <see cref="FileNotFoundException"/> are not caught.</exception>
    public static IReadOnlyList<PdoTestCase> LoadFile(string path) => LoadFile(path, CanOpenProtocol.CanOpenCc);

    /// <summary>Reads a JSON test file with the frame lengths of the selected protocol.</summary>
    public static IReadOnlyList<PdoTestCase> LoadFile(string path, CanOpenProtocol protocol)
    {
        ThrowIfNull(path, nameof(path));
        return Parse(File.ReadAllText(path, new UTF8Encoding(false)), protocol);
    }

    /// <summary>Reads test cases from JSON text.</summary>
    /// <param name="json">The JSON text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The text is not valid JSON or does not hold test cases.</exception>
    public static IReadOnlyList<PdoTestCase> Parse(string json) => Parse(json, CanOpenProtocol.CanOpenCc);

    /// <summary>Parses test cases with protocol-specific physical frame lengths.</summary>
    public static IReadOnlyList<PdoTestCase> Parse(string json, CanOpenProtocol protocol)
    {
        ThrowIfNull(json, nameof(json));

        var root = ReadObject(JsonText.Parse(json), "The file", "pdoTests", "tests");
        if (root[0] is not JsonNumber version)
            throw new FormatException("'pdoTests' must be the number " + Version + ".");
        if (version.Text != Version)
            throw new FormatException("'pdoTests' is " + version.Text + ", only version " + Version + " is supported.");

        return ReadArray(root[1], "tests").Select(t => ReadTest(t, protocol)).ToList();
    }

    /// <summary>Reads the frame of each test case as an EDS or XDD describes it, with the default mapping.</summary>
    /// <param name="device">The device description.</param>
    /// <param name="tests">The test cases.</param>
    /// <returns>One result for each test case, in the same order.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IReadOnlyList<PdoTestResult> Run(ElectronicDataSheet device, IReadOnlyList<PdoTestCase> tests)
    {
        ThrowIfNull(device, nameof(device));
        ThrowIfNull(tests, nameof(tests));
        return tests.Select(t => Run(t, PdoFrameLayout.ForFrame(device.ObjectDictionary, t, false, null, device.DeviceInfo.Protocol, out var fd)) with { FdLayout = fd }).ToList();
    }

    /// <summary>Reads the frame of each test case as a DCF or XDC describes it, with the configured mapping.</summary>
    /// <param name="device">The configuration.</param>
    /// <param name="tests">The test cases.</param>
    /// <returns>One result for each test case, in the same order.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IReadOnlyList<PdoTestResult> Run(DeviceConfigurationFile device, IReadOnlyList<PdoTestCase> tests)
    {
        ThrowIfNull(device, nameof(device));
        ThrowIfNull(tests, nameof(tests));
        var commissioning = device.DeviceCommissioning;
        byte? nodeId = !commissioning.IsNodeIdAssumed && CanOpenNodeId.IsInRange(commissioning.NodeId) ? commissioning.NodeId : null;
        return tests.Select(t => Run(t, PdoFrameLayout.ForFrame(device.ObjectDictionary, t, true, nodeId, device.DeviceInfo.Protocol, out var fd)) with { FdLayout = fd }).ToList();
    }

    private static PdoTestResult Run(PdoTestCase test, IReadOnlyList<PdoSignal>? layout)
    {
        var deviations = new List<PdoDeviation>();
        if (layout is null)
            return new PdoTestResult(test, true, deviations);

        // An object that is mapped twice is told apart by its order.
        var left = layout.ToList();
        foreach (var expected in test.Expected)
        {
            var signal = left.Find(s => s.Index == expected.Index && s.SubIndex == expected.SubIndex);
            var value = signal?.Read(test.Frame);
            if (value is null || !value.Matches(expected.Value))
                deviations.Add(new PdoDeviation(expected, signal?.MappingSubIndex, value?.ToString()));
            if (signal is not null)
                left.Remove(signal);
        }

        return new PdoTestResult(test, false, deviations)
        {
            IsFrameTooShort = layout.Any(s => s.IsFd && s.StartBit + s.BitLength > test.Frame.Count * 8)
        };
    }

    private static PdoTestCase ReadTest(object? json, CanOpenProtocol protocol)
    {
        var properties = ReadObject(json, "A test case", "name", "pdo", "frame", "expected");
        var name = ReadString(properties[0], "name");
        var expected = ReadArray(properties[3], "expected").Select(ReadExpectation).ToList();
        if (expected.Count == 0)
            throw new FormatException("The test case '" + name + "' expects no value.");

        var text = ReadString(properties[1], "pdo");
        var pdo = Regex.Match(text, @"^([RT])PDO ?([1-9][0-9]{0,2})\z", Options);
        var number = pdo.Success ? int.Parse(pdo.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        if (number is 0 or > MaxPdoNumber)
            throw new FormatException("'" + text + "' is no PDO, such as 'TPDO1'.");

        return new PdoTestCase(
            name,
            text.StartsWith("R", StringComparison.OrdinalIgnoreCase) ? PdoDirection.Receive : PdoDirection.Transmit,
            number,
            ReadFrame(ReadString(properties[2], "frame"), protocol),
            expected);
    }

    private static PdoExpectation ReadExpectation(object? json)
    {
        var properties = ReadObject(json, "An expected value", "object", "value");
        var text = ReadString(properties[0], "object");
        var address = Regex.Match(text, @"^0x([0-9A-F]{4}):([0-9A-F]{1,2})\z", Options);
        if (!address.Success)
            throw new FormatException("'" + text + "' is no object, such as '0x6041:00'.");

        return new PdoExpectation(
            ushort.Parse(address.Groups[1].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
            byte.Parse(address.Groups[2].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
            ReadString(properties[1], "value"));
    }

    // "01 02 0A", "0x01, 0x02" or "01020A".
    private static List<byte> ReadFrame(string text, CanOpenProtocol protocol)
    {
        var parts = text.Split(ByteSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? p.Substring(2) : p)
            .ToList();
        if (parts.Count == 1 && parts[0].Length != 0 && parts[0].Length % 2 == 0)
            parts = Enumerable.Range(0, parts[0].Length / 2).Select(i => parts[0].Substring(2 * i, 2)).ToList();

        if ((parts.Count == 0 && protocol != CanOpenProtocol.CanOpenFd) || parts.Exists(p => p.Length is 0 or > 2 || !HexDigits.IsHexDigitsOnly(p)))
            throw new FormatException("'" + text + "' is no frame, such as '01 02 0A'.");
        if (protocol == CanOpenProtocol.CanOpenFd && !CanOpenFdPdoLayout.IsFrameLength(parts.Count))
            throw new FormatException("CAN FD frames require 0–8, 12, 16, 20, 24, 32, 48 or 64 bytes.");
        if (protocol != CanOpenProtocol.CanOpenFd && parts.Count > MaxFrameLength)
            throw new FormatException("The frame '" + text + "' has more than 8 bytes.");

        return parts.ConvertAll(p => byte.Parse(p, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
    }

    // The values of the properties in the given order. A name that is not known is likely a typing error.
    private static object?[] ReadObject(object? json, string what, params string[] names)
    {
        if (json is not JsonObject document)
            throw new FormatException(what + " must be a JSON object.");

        foreach (var property in document.Properties)
        {
            if (Array.IndexOf(names, property.Key) < 0)
                throw new FormatException("Unknown property '" + property.Key + "'.");
        }

        return Array.ConvertAll(names, name => document.TryGetLast(name, out var value)
            ? value
            : throw new FormatException(what + " has no '" + name + "'."));
    }

    private static List<object?> ReadArray(object? json, string name)
        => json as List<object?> ?? throw new FormatException("'" + name + "' must be an array.");

    private static string ReadString(object? json, string name)
        => json as string ?? throw new FormatException("'" + name + "' must be a string.");

    private static void ThrowIfNull(object? value, string parameterName)
    {
        if (value == null)
            throw new ArgumentNullException(parameterName);
    }
}
