namespace EdsDcfNet.Models;

using System.Xml.Linq;

/// <summary>A network variable channel in the FD process image.</summary>
public sealed record CanOpenFdChannel(ushort DataType, ushort StartIndex, ushort EndIndex,
    uint MaxNumber, uint AddressOffset, byte? ByteAlignment, CanOpenFdAccess Access);

/// <summary>The application protocol of a device, independent of the file extension.</summary>
public enum CanOpenProtocol
{
    /// <summary>Classic CANopen (CiA 301).</summary>
    CanOpenCc,
    /// <summary>CANopen FD (CiA 1301).</summary>
    CanOpenFd
}

/// <summary>USDO permissions on an FD data element.</summary>
public enum UsdoAccess
{
    /// <summary>No service access.</summary>
    None,
    /// <summary>Read only.</summary>
    ReadOnly,
    /// <summary>Write only.</summary>
    WriteOnly,
    /// <summary>Read and write.</summary>
    ReadWrite
}

/// <summary>Permitted process data directions, from the device's perspective.</summary>
[Flags]
public enum ProcessDataAccess
{
    /// <summary>No mapping.</summary>
    None = 0,
    /// <summary>Transmit.</summary>
    Transmit = 1,
    /// <summary>Receive.</summary>
    Receive = 2,
    /// <summary>Both directions.</summary>
    Both = Transmit | Receive
}

/// <summary>Independent CiA 1311-1 data element attributes. Null denotes an absent attribute.</summary>
public sealed record CanOpenFdAccess(
    UsdoAccess? Usdo, ProcessDataAccess? Pdo, ProcessDataAccess? Srdo = null,
    bool? Modification = null, string? Unit = null, string? ElementName = null);

/// <summary>Device properties specific to CANopen FD.</summary>
public sealed class CanOpenFdProfile
{
    /// <summary>CiA 1311-1 XML format version.</summary>
    public string FormatVersion { get; } = "1.0";

    /// <summary>Maximum simultaneous USDO sessions.</summary>
    public ushort MaxParallelSessionsUsdo { get; set; }

    /// <summary>Textual capabilities in document order, including translations.</summary>
    public IReadOnlyList<string> Capabilities { get; internal set; } = Array.Empty<string>();

    /// <summary>Network variable definitions, in declaration order.</summary>
    public List<CanOpenFdChannel> Channels { get; private set; } = new();

    // Immutable input template for preserving unmodelled profile content.
    internal XDocument? Source { get; set; }

    internal CanOpenFdProfile Clone()
    {
        var copy = (CanOpenFdProfile)MemberwiseClone();
        copy.Channels = Channels.ConvertAll(c => c with { Access = c.Access with { } });
        copy.Capabilities = Capabilities.ToArray();
        return copy;
    }
}
