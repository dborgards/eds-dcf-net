namespace EdsDcfNet.Checker;

using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

/// <summary>What is known about an input after comparing it with the inputs before it.</summary>
internal enum InputIdentity
{
    /// <summary>Not seen before.</summary>
    New,

    /// <summary>The same file or directory was seen before.</summary>
    Known,

    /// <summary>A different path, but it may lead to a file or directory that was seen before.</summary>
    PossiblyKnown,

    /// <summary>The path of an earlier input in another case; it may still be a different file.</summary>
    PossiblyNew,
}

/// <summary>
/// Windows identities of a file or directory; <see langword="null"/> where none is available.
/// </summary>
/// <param name="Id">Volume and 128-bit file ID. Equal exactly for the same file.</param>
/// <param name="LegacyId">
/// Volume and 64-bit file index. Different for different files on most file systems, but two files
/// can share one (ReFS, some network redirectors).
/// </param>
internal readonly record struct WindowsFileKey(string? Id, string? LegacyId)
{
    internal static WindowsFileKey Read(string path)
    {
        const uint shareAll = 0x00000007;
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000;
        const int fileIdInfo = 18;
        using var handle = CreateFile(path, 0, shareAll, IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return default;
        }

        var hasId = GetFileInformationByHandleEx(handle, fileIdInfo, out var full, (uint)Marshal.SizeOf<FileIdInfo>());
        var hasLegacyId = GetFileInformationByHandle(handle, out var info);
        return new WindowsFileKey(
            FormatId(hasId, full.VolumeSerialNumber, full.FileIdHigh, full.FileIdLow),
            FormatLegacyId(hasLegacyId, info.VolumeSerialNumber, ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow));
    }

    // The call can fail (available is false). A file system without file IDs reports zero, or all bits set for a file it has no ID for.
    internal static string? FormatId(bool available, ulong volume, ulong high, ulong low) =>
        !available || (high | low) == 0 || (high & low) == ulong.MaxValue
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{volume:X16}:{high:X16}{low:X16}");

    internal static string? FormatLegacyId(bool available, uint volume, ulong index) =>
        !available || index is 0 or ulong.MaxValue
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{volume:X8}:{index:X16}");

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out ByHandleFileInformation lpFileInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandleEx(
        SafeFileHandle hFile, int fileInformationClass, out FileIdInfo lpFileInformation, uint dwBufferSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileIdInfo
    {
        public ulong VolumeSerialNumber;
        public ulong FileIdLow;
        public ulong FileIdHigh;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public uint CreationTimeLow;
        public uint CreationTimeHigh;
        public uint LastAccessTimeLow;
        public uint LastAccessTimeHigh;
        public uint LastWriteTimeLow;
        public uint LastWriteTimeHigh;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}

/// <summary>
/// The files or directories visited so far. A verified path (its stored spelling was read) is its
/// own identity. For an unverified Windows path the file IDs decide; where they cannot, the
/// result says so instead of dropping an input silently.
/// </summary>
internal sealed class InputIdentities(bool windows, Func<string, WindowsFileKey> readKey)
{
    private readonly record struct Entry(string Path, WindowsFileKey Key);

    private readonly HashSet<string> _paths = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Entry>> _byPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Entry>> _byLegacyId = new(StringComparer.Ordinal);

    internal InputIdentity Add(string path, bool verified)
    {
        if (!_paths.Add(path))
        {
            return InputIdentity.Known;
        }

        if (verified || !windows)
        {
            return InputIdentity.New;
        }

        var entry = new Entry(path, readKey(path));
        var identity = Compare(entry);
        if (identity is InputIdentity.PossiblyNew)
        {
            // It is skipped, so a later path to the same file must not count as known.
            return identity;
        }

        if (entry.Key.Id is { } id)
        {
            _ids.Add(id);
        }

        Remember(_byPath, entry.Path, entry);
        if (entry.Key.LegacyId is { } legacyId)
        {
            Remember(_byLegacyId, legacyId, entry);
        }

        return identity;
    }

    private InputIdentity Compare(Entry entry)
    {
        var key = entry.Key;
        if (key.Id is { } id && _ids.Contains(id))
        {
            return InputIdentity.Known;
        }

        // Entries that both have a full ID are known to differ at this point.
        var spellings = Undecided(_byPath, entry.Path, key).ToArray();
        if (spellings.Any(e => e.Key.LegacyId is { } legacyId && legacyId == key.LegacyId))
        {
            return InputIdentity.Known;
        }

        // Case-sensitive siblings have different indexes. Without them the case may be all that differs.
        if (spellings.Any(e => e.Key.LegacyId is null || key.LegacyId is null))
        {
            return InputIdentity.PossiblyNew;
        }

        if (key.LegacyId is null)
        {
            return InputIdentity.New;
        }

        var sameIndex = Undecided(_byLegacyId, key.LegacyId, key).ToArray();

        // A directory below two others with its own index is a cycle, not a third collision.
        // Two spellings of one directory are one level.
        var levels = sameIndex.Select(e => e.Path).Where(p => IsBelow(entry.Path, p))
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return sameIndex.Length == 0 ? InputIdentity.New
            : levels > 1 ? InputIdentity.PossiblyNew
            : InputIdentity.PossiblyKnown;
    }

    private static IEnumerable<Entry> Undecided(Dictionary<string, List<Entry>> entries, string name, WindowsFileKey key) =>
        entries.TryGetValue(name, out var found) ? found.Where(e => e.Key.Id is null || key.Id is null) : [];

    private static bool IsBelow(string path, string directory) =>
        path.Length > directory.Length
        && path.StartsWith(directory, StringComparison.OrdinalIgnoreCase)
        && (Path.EndsInDirectorySeparator(directory) || path[directory.Length] == Path.DirectorySeparatorChar);

    private static void Remember(Dictionary<string, List<Entry>> entries, string name, Entry entry)
    {
        if (!entries.TryGetValue(name, out var list))
        {
            entries.Add(name, list = []);
        }

        list.Add(entry);
    }
}
