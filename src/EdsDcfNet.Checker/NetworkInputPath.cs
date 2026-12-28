namespace EdsDcfNet.Checker;

using System.Runtime.InteropServices;

/// <summary>
/// A network input after walking its path. Entry retains the final alias in its
/// resolved parent. Target and Attributes describe the end of the link chain,
/// including a missing last hop.
/// </summary>
internal readonly record struct NetworkInputPath(string Entry, string Target, FileAttributes? Attributes)
{
    internal const int MaxLinkDepth = 32;

    internal bool IsLink => Entry != Target;
    internal bool Exists => Attributes.HasValue;
    internal bool IsDirectory => (Attributes & FileAttributes.Directory) == FileAttributes.Directory;

    internal static NetworkInputPath Resolve(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var remaining = MaxLinkDepth;
        return Walk(Qualify(path, null), ref remaining);
    }

    // Only for entries enumerated from an already resolved directory.
    internal static NetworkInputPath FromDirectoryEntry(string path)
    {
        var remaining = MaxLinkDepth;
        return ResolveEntry(path, ref remaining);
    }

    // Walk the raw link text. ResolveLinkTarget(returnFinalTarget: true) can
    // rewrite a UNC target as a malformed local path on Windows.
    internal static string NextLinkPath(string linkPath, string rawTarget) =>
        Qualify(rawTarget, Path.GetDirectoryName(linkPath));

    // Qualify only the root. GetFullPath on the whole input would discard "link/.."
    // before we have a chance to follow the link or reject a nonexistent parent.
    private static string Qualify(string path, string? directory)
    {
        if (Path.IsPathFullyQualified(path))
        {
            return path;
        }

        if (!Path.IsPathRooted(path))
        {
            return Path.Join(directory ?? Directory.GetCurrentDirectory(), path);
        }

        // Windows root-relative (\path) and drive-relative (C:path) inputs.
        var root = Path.GetPathRoot(path)!;
        var anchor = directory is null ? Path.GetFullPath(root) : Path.GetFullPath(root, directory);
        return Path.Join(anchor, path[root.Length..]);
    }

    private void EnsureDirectory()
    {
        if (!IsDirectory)
        {
            throw new IOException("Invalid path: " + Target);
        }
    }

    private static NetworkInputPath Walk(string full, ref int remaining)
    {
        var root = Path.GetPathRoot(full)!;
        // A bare UNC share need not support attribute queries. Let the first
        // child lookup (or enumeration of the root itself) report access failures.
        var current = new NetworkInputPath(root, root, FileAttributes.Directory);
        foreach (var segment in full[root.Length..].Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            // Even "." and ".." require an existing directory.
            current.EnsureDirectory();
            if (segment is "." or "..")
            {
                EnsureSearchable(current.Target, OperatingSystem.IsWindows(), Access);
                if (segment == "..")
                {
                    var parent = Path.GetDirectoryName(current.Target) ?? current.Target;
                    current = new NetworkInputPath(parent, parent, FileAttributes.Directory);
                }

                continue;
            }

            current = ResolveEntry(Path.Join(current.Target, segment), ref remaining);
        }

        if (Path.EndsInDirectorySeparator(full))
        {
            current.EnsureDirectory();
        }

        return current;
    }

    // Looking up a child checks search permission implicitly. Dot segments
    // skip that lookup and GetAttributes normalizes them away.
    internal static void EnsureSearchable(string directory, bool windows, Func<string, int, int> access)
    {
        const int search = 1; // POSIX X_OK
        if (!windows && access(directory, search) != 0)
        {
            throw new IOException(Marshal.GetLastPInvokeErrorMessage() + ": " + directory);
        }
    }

    private static NetworkInputPath ResolveEntry(string path, ref int remaining)
    {
        var attributes = ReadAttributes(path);
        if (attributes is { } flags && (flags & FileAttributes.ReparsePoint) != 0)
        {
            FileSystemInfo info = (flags & FileAttributes.Directory) != 0
                ? new DirectoryInfo(path)
                : new FileInfo(path);
            if (info.LinkTarget is { } rawTarget)
            {
                if (remaining-- == 0)
                {
                    throw new IOException("Too many levels of symbolic links: " + path);
                }

                var target = Walk(NextLinkPath(path, rawTarget), ref remaining);
                return target with { Entry = path };
            }
        }

        return new NetworkInputPath(path, path, attributes);
    }

    private static FileAttributes? ReadAttributes(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    [DllImport("libc", EntryPoint = "access", SetLastError = true)]
    private static extern int Access([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);
}
