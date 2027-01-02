namespace EdsDcfNet.Models;

using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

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
    bool? Modification = null, string? Unit = null, string? ElementName = null)
{
    /// <summary>Application hint for an Annex B Boolean stored as U8. XML has no Boolean discriminator.</summary>
    public bool IsBoolean { get; init; }
}

/// <summary>A supported arbitration and data rate combination. Index preserves the XML hexBinary digits.</summary>
public sealed record CanOpenFdBitrate(string Index, byte BaseClock, string? Info = null)
{
    // Numeric CiA labels retain their decimal spelling (21 is 21). A vendor code
    // containing A–F has no decimal spelling and is compared by byte value.
    internal static bool Matches(string index, byte selected)
        => (byte.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || byte.TryParse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            && value == selected;

    /// <summary>CiA 1301 base assignment in kbit/s. A device profile may override this assignment.</summary>
    public (int Nominal, int Data)? BaseRates => Index switch
    {
        "21" => (500, 2000),
        "22" => (500, 4000),
        "30" => (250, 1000),
        "31" => (250, 2000),
        _ => null
    };
}

/// <summary>Device properties specific to CANopen FD.</summary>
public sealed class CanOpenFdProfile
{
    /// <summary>CiA 1311-1 XML format version.</summary>
    public string FormatVersion { get; } = "1.0";

    /// <summary>Optional device class (compact, modular or configurable).</summary>
    public string? DeviceClass { get; set; }

    /// <summary>Optional XML list of language tokens, in declaration order.</summary>
    public string? SupportedLanguages { get; set; }

    private static readonly char[] XmlWhitespace = { ' ', '\t', '\r', '\n' };

    internal static string[] SplitLanguages(string list)
        => list.Split(XmlWhitespace, StringSplitOptions.RemoveEmptyEntries);

    internal string DefaultLabelLanguage => SplitLanguages(SupportedLanguages ?? "").FirstOrDefault() ?? "en";

    /// <summary>Optional device type text from DeviceIdentity.</summary>
    public string? DeviceType { get; set; }

    /// <summary>Optional manufacturer version text, independent of the file version.</summary>
    public string? VersionInfo { get; set; }

    /// <summary>Optional XML date, preserving the original time zone suffix.</summary>
    public string? BuildDate { get; set; }

    /// <summary>Whether the device can act as a master, independently of master startup support.</summary>
    public bool MasterCapable { get; set; }

    /// <summary>Maximum simultaneous USDO sessions.</summary>
    public ushort MaxParallelSessionsUsdo { get; set; }

    /// <summary>Textual capabilities in document order, including translations.</summary>
    public IReadOnlyList<string> Capabilities { get; internal set; } = Array.Empty<string>();

    /// <summary>Advertised bitrate indices and associated clock frequencies.</summary>
    public List<CanOpenFdBitrate> Bitrates { get; private set; } = new();

    /// <summary>Network variable definitions, in declaration order.</summary>
    public List<CanOpenFdChannel> Channels { get; private set; } = new();

    // Immutable input template for preserving unmodelled profile content.
    internal XDocument? Source { get; set; }
    internal CanOpenFdMetadata.TranslationPositions? Translations { get; set; }
    internal bool EditedLegacyNames { get; set; }

    internal string? InvalidMetadata()
    {
        if (DeviceClass?.Trim() is not (null or "compact" or "modular" or "configurable"))
            return "deviceClass";
        if (SupportedLanguages != null && !Valid(SupportedLanguages, "NMTOKENS"))
            return "supportedLanguages";
        if (BuildDate != null && !Valid(BuildDate, "date"))
            return "buildDate";
        return null;

        static bool Valid(string text, string type)
        {
            var schemaType = XmlSchemaType.GetBuiltInSimpleType(new XmlQualifiedName(type, XmlSchema.Namespace));
            try
            {
                schemaType!.Datatype!.ParseValue(text, new NameTable(), null);
                return true;
            }
            catch (XmlSchemaException)
            {
                return false;
            }
        }
    }

    // CiA 1311-1 Table 27 specifies byte steps without an explicit unit for
    // the XML number. Allow both readings up to the 1301 Table 219 limit.
    internal static bool IsValidGranularity(byte value) =>
        value <= 8 || (value <= 64 && value % 8 == 0);

    internal CanOpenFdProfile Clone()
    {
        var copy = (CanOpenFdProfile)MemberwiseClone();
        copy.Channels = Channels.ConvertAll(c => c with { Access = c.Access with { } });
        copy.Bitrates = Bitrates.ConvertAll(b => b with { });
        copy.Capabilities = Capabilities.ToArray();
        return copy;
    }
}
