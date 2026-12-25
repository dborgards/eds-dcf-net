namespace EdsDcfNet.Checker;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;

/// <summary>An EDS that DCF files are checked against.</summary>
/// <param name="Model">The loaded EDS.</param>
/// <param name="Name">Its file name, for the messages.</param>
internal sealed record DataSheet(ElectronicDataSheet Model, string Name);

/// <summary>Finds the EDS for a DCF: the one given with <c>--eds</c>, or with <c>--last-eds</c> the one the DCF names.</summary>
/// <remarks>
/// Only the file name in <c>LastEDS</c> counts, looked up in the folder of the DCF. A path in it was
/// valid where the DCF was made, and following it would let a file choose what the tool reads.
/// </remarks>
internal sealed class DataSheets
{
    private readonly string? _given;
    private readonly bool _followLastEds;

    // A sweep reads the EDS of many nodes of one device once.
    private readonly Dictionary<string, (DataSheet? Sheet, string Error)> _loaded = new(StringComparer.Ordinal);

    public DataSheets(string? given, bool followLastEds)
    {
        _given = given;
        _followLastEds = followLastEds;
    }

    /// <summary>Loads the EDS given with <c>--eds</c>.</summary>
    public bool TryLoadGiven(out string error)
    {
        (var sheet, error) = Load(_given!);
        return sheet is not null;
    }

    /// <summary>Finds the EDS for <paramref name="dcf"/>. Returns <see langword="true"/> with no EDS when none was asked for.</summary>
    /// <param name="dcf">Path of the DCF.</param>
    /// <param name="sheet">The EDS.</param>
    /// <param name="problem">Why there is none although it was asked for.</param>
    /// <param name="isIncomplete">
    /// <see langword="true"/> when the DCF names an EDS that is not available, so that the requested
    /// check did not run; <see langword="false"/> when it names none.
    /// </param>
    public bool TryFind(string dcf, out DataSheet? sheet, out string problem, out bool isIncomplete)
    {
        sheet = null;
        problem = string.Empty;
        isIncomplete = false;
        if (_given is not null)
        {
            sheet = Load(_given).Sheet;
            return true;
        }

        if (!_followLastEds)
        {
            return true;
        }

        string? lastEds;
        try
        {
            lastEds = CanOpenFile.Dcf.ReadFile(dcf).FileInfo.LastEds?.Trim();
        }
        catch (EdsParseException ex)
        {
            problem = ex.Message;
            isIncomplete = true;
            return false;
        }

        if (string.IsNullOrEmpty(lastEds))
        {
            problem = "LastEDS is empty.";
            return false;
        }

        isIncomplete = true;
        var name = lastEds[(lastEds.LastIndexOfAny(new[] { '/', '\\' }) + 1)..];
        if (Find(Path.GetDirectoryName(Path.GetFullPath(dcf))!, name) is not { } path)
        {
            problem = "'" + name + "', named in LastEDS, is not an EDS file in the folder of the DCF.";
            return false;
        }

        (sheet, problem) = Load(path);
        isIncomplete = sheet is null;
        return sheet is not null;
    }

    private static string? Find(string directory, string name)
    {
        if (!name.EndsWith(".eds", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var exact = Path.Combine(directory, name);
        return File.Exists(exact)
            ? exact
            : Directory.EnumerateFiles(directory)
                .Where(file => Path.GetFileName(file).Equals(name, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .FirstOrDefault();
    }

    private (DataSheet? Sheet, string Error) Load(string path)
    {
        if (_loaded.TryGetValue(path, out var known))
        {
            return known;
        }

        (DataSheet?, string) result;
        try
        {
            result = (new DataSheet(CanOpenFile.Eds.ReadFile(path), Path.GetFileName(path)), string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EdsParseException)
        {
            result = (null, ex.Message);
        }

        _loaded[path] = result;
        return result;
    }
}
