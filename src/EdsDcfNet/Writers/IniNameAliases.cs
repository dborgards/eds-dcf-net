namespace EdsDcfNet.Writers;

using EdsDcfNet.Models;
using EdsDcfNet.Parsers;

/// <summary>
/// The spellings of section names and keys that a format's reader accepts and the canonical writer
/// renames. <see cref="IniTextUpdater"/> finds an original line by the canonical name only; for a
/// name that the canonical text does not contain it asks here for the canonical spelling the
/// reader would have mapped the name to.
/// </summary>
/// <remarks>
/// The rules are those of the readers and are taken from the same helpers:
/// <list type="bullet">
/// <item><description><b>Keys of <c>[DummyUsage]</c></b> (EDS, DCF): <c>DummyXXXX</c> takes its index from any
/// hexadecimal spelling (<see cref="SectionEntryKeys.TryParseDummyUsageKey"/>); the writer emits
/// <c>Dummy{index:X4}</c>.</description></item>
/// <item><description><b>Module sections</b> (EDS, DCF): <c>[M{n}SubExtxxxx]</c>, <c>[M{n}Fixedxxxx]</c> and
/// <c>[M{n}Fixedxxxxsubx]</c> are matched by module number and hexadecimal index, so leading zeros are accepted
/// (<see cref="CanOpenSectionParsers.TryGetWrittenModuleSectionName"/>); the writer emits <c>M{n}SubExt{index:X}</c>.</description></item>
/// <item><description><b><c>[DeviceCommissioning]</c></b> (DCF only, <see cref="DcfReader"/>): read as the normative
/// <c>[DeviceComissioning]</c> when the file has no section of that name; the writer emits the normative spelling.</description></item>
/// </list>
/// Everything else the readers look up by an exact name (case-insensitively): numbered keys (<c>1=</c>,
/// <c>Line1</c>, <c>Node1Present</c>, <c>Type1</c>) are not read with leading zeros, object, sub-object and companion
/// sections are loaded only under the name the writer emits (any other spelling is kept as an additional
/// section under its own name), and CPJ topology sections keep the name they were read with.
/// </remarks>
internal sealed class IniNameAliases
{
    private readonly bool _commissioning;
    private readonly bool _dummyAndModules;

    private IniNameAliases(bool dummyAndModules, bool commissioning)
    {
        _dummyAndModules = dummyAndModules;
        _commissioning = commissioning;
    }

    /// <summary>No alias: the text uses the canonical spelling or the reader keeps names as they are (CPJ).</summary>
    internal static IniNameAliases None { get; } = new(dummyAndModules: false, commissioning: false);

    /// <summary>The aliases of the EDS reader.</summary>
    internal static IniNameAliases Eds { get; } = new(dummyAndModules: true, commissioning: false);

    /// <summary>The aliases of the DCF reader.</summary>
    internal static IniNameAliases Dcf { get; } = new(dummyAndModules: true, commissioning: true);

    /// <summary>The canonical spelling of the section <paramref name="name"/>, or <see langword="null"/> when it has none.</summary>
    internal string? Section(string name)
    {
        if (_commissioning
            && string.Equals(name, DcfReader.CommonCommissioningSection, StringComparison.OrdinalIgnoreCase))
        {
            return DcfReader.NormativeCommissioningSection;
        }

        if (_dummyAndModules && CanOpenSectionParsers.TryGetWrittenModuleSectionName(name, out var written))
            return written;

        return null;
    }

    /// <summary>
    /// The canonical spelling of <paramref name="key"/> in the section that the canonical text calls
    /// <paramref name="canonicalSection"/>, or <see langword="null"/> when it has none.
    /// </summary>
    internal string? Key(string canonicalSection, string key)
    {
        if (_dummyAndModules
            && string.Equals(canonicalSection, "DummyUsage", StringComparison.OrdinalIgnoreCase)
            && SectionEntryKeys.TryGetWrittenDummyUsageKey(key, out var written))
        {
            return written;
        }

        return null;
    }
}
