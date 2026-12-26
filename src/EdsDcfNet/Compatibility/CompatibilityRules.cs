namespace EdsDcfNet.Compatibility;

using static CompatibilityAudience;
using static CompatibilityImpact;

/// <summary>The rules that rate the changes between two revisions of a device description.</summary>
public static class CompatibilityRules
{
    private const CompatibilityAudience Users = ControlProgram | ExistingConfigurations | Commissioning | Service;

    internal static readonly CompatibilityRule Removed = new(
        "CMP001", Breaking, "Object or sub-object removed",
        "Every access to it now ends with an SDO abort.", Users);

    internal static readonly CompatibilityRule ObjectTypeChanged = new(
        "CMP002", Breaking, "Object type changed",
        "The object has another structure, so its sub-indices no longer mean the same.", Users);

    internal static readonly CompatibilityRule ArrayOrRecord = new(
        "CMP003", Review, "ARRAY and RECORD exchanged",
        "The access on the bus stays the same, but tools may present or generate the object differently.", ControlProgram | Manufacturer);

    internal static readonly CompatibilityRule DataTypeChanged = new(
        "CMP004", Breaking, "Data type changed",
        "Length or meaning of the bytes differs, so existing reads and writes fail or give wrong values.", Users);

    internal static readonly CompatibilityRule ReadLost = new(
        "CMP005", Breaking, "Read access lost",
        "Reading the value now ends with an SDO abort.", ControlProgram | Commissioning | Service);

    internal static readonly CompatibilityRule WriteLost = new(
        "CMP006", Breaking, "Write access lost",
        "Writing the value now ends with an SDO abort, also while a stored configuration is downloaded.", Users);

    internal static readonly CompatibilityRule AccessKindChanged = new(
        "CMP007", Review, "Kind of access changed",
        "Reading and writing still work, but a constant may now change or a value may have become constant.", ControlProgram);

    internal static readonly CompatibilityRule MappingLost = new(
        "CMP008", Breaking, "No longer mappable",
        "A PDO or SRDO that carries the object can no longer be configured.", ControlProgram | ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule LimitsNarrowed = new(
        "CMP009", Review, "Limits narrowed",
        "Values that were allowed may now be refused.", Users);

    internal static readonly CompatibilityRule DefaultChanged = new(
        "CMP010", Review, "Default value changed",
        "A device that was never configured for this value now behaves differently.", Users);

    internal static readonly CompatibilityRule IdentityChanged = new(
        "CMP011", Breaking, "Identity of the device changed",
        "A master that checks the device type, vendor or product refuses the device.", Users | Manufacturer);

    internal static readonly CompatibilityRule RevisionChanged = new(
        "CMP012", Review, "Revision number changed",
        "A master that checks the exact revision refuses the device; otherwise the new number is expected.", ControlProgram | Service | Manufacturer);

    internal static readonly CompatibilityRule PdoLayoutChanged = new(
        "CMP013", Breaking, "PDO or SRDO layout changed",
        "The bytes of the frame no longer carry what the other side expects.", ControlProgram | ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule PdoGrown = new(
        "CMP014", Review, "Transmit PDO carries more",
        "The known objects stay in place, but the frame is longer than a receiver may expect.", ControlProgram | Commissioning);

    internal static readonly CompatibilityRule CobIdChanged = new(
        "CMP015", Breaking, "COB-ID changed",
        "The message is sent or expected under another CAN-ID, so it no longer reaches the other side.", ControlProgram | ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule CommunicationSettingChanged = new(
        "CMP016", Review, "Communication setting changed",
        "Messages may come at other times or another number of them.", ControlProgram | Commissioning);

    internal static readonly CompatibilityRule ConfiguredValueChanged = new(
        "CMP017", Review, "Configured value changed",
        "The node is set up differently.", ControlProgram | Commissioning | Service);

    internal static readonly CompatibilityRule SpecialHandlingChanged = new(
        "CMP018", Review, "Special handling changed",
        "A tool may now skip the object while it downloads or reads a configuration, or no longer skip it.", ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule SafetySettingChanged = new(
        "CMP019", Review, "Safety-related attribute changed",
        "The assignment of the inverted data differs; check the safety configuration.", ControlProgram | ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule FeatureLost = new(
        "CMP020", Breaking, "Capability of the device dropped",
        "A network that uses it no longer works with the device.", Users);

    internal static readonly CompatibilityRule FeatureChanged = new(
        "CMP021", Review, "Capability of the device changed",
        "It depends on the use of the capability whether the change matters.", ControlProgram | Commissioning);

    internal static readonly CompatibilityRule Added = new(
        "CMP022", Extension, "Object, sub-object or entry added",
        "Existing accesses are not affected.", ControlProgram);

    internal static readonly CompatibilityRule AccessExtended = new(
        "CMP023", Extension, "Access extended",
        "What was possible stays possible.", ControlProgram);

    internal static readonly CompatibilityRule MappingGained = new(
        "CMP024", Extension, "Now mappable",
        "The object can be carried in a PDO or SRDO it could not be carried in before.", ControlProgram);

    internal static readonly CompatibilityRule LimitsWidened = new(
        "CMP025", Extension, "Limits widened",
        "All values that were allowed stay allowed.", ControlProgram | Commissioning);

    internal static readonly CompatibilityRule UnusedPdoEntryChanged = new(
        "CMP026", Extension, "Unused PDO or SRDO entry changed",
        "The frame did not carry this entry before.", ControlProgram);

    internal static readonly CompatibilityRule FeatureGained = new(
        "CMP027", Extension, "Capability of the device added",
        "What was possible stays possible.", ControlProgram | Commissioning);

    internal static readonly CompatibilityRule TextChanged = new(
        "CMP028", Editorial, "Text changed",
        "Only text for people differs.", Manufacturer);

    internal static readonly CompatibilityRule NoEffect = new(
        "CMP029", Editorial, "No effect on the bus",
        "The description is organised differently, the device behaves the same.", Manufacturer);

    // The rules from here on rate a change for one configuration of the device.
    internal static readonly CompatibilityRule ConfiguredValueLost = new(
        "CMP030", Breaking, "Configured value can no longer be written",
        "The configuration sets this value, and its download now ends with an SDO abort.", ExistingConfigurations | Commissioning | Service);

    internal static readonly CompatibilityRule ConfiguredValueNotAllowed = new(
        "CMP031", Breaking, "Configured value no longer allowed",
        "The value of the configuration is outside the new limits, so the device may refuse it.", ExistingConfigurations | Commissioning | Service);

    internal static readonly CompatibilityRule FrameBroken = new(
        "CMP032", Breaking, "Used PDO or SRDO no longer works",
        "A PDO or SRDO this configuration uses can no longer be set up, or its bytes mean something else.", ControlProgram | ExistingConfigurations | Commissioning);

    internal static readonly CompatibilityRule NotConfigured = new(
        "CMP033", Review, "Not used by the configuration",
        "The configuration does not depend on it; only a program that accesses the object by SDO is affected.", ControlProgram | Service);

    internal static readonly CompatibilityRule SetByConfiguration = new(
        "CMP034", Editorial, "Set by the configuration",
        "The configuration writes its own value, which works as before.", None);

    internal static readonly CompatibilityRule NotUsedByNode = new(
        "CMP035", Editorial, "Not used by the node",
        "Neither the PDOs and SRDOs of the configuration nor its bit rate depend on it.", None);

    internal static readonly CompatibilityRule ConfiguredDefaultChanged = new(
        "CMP036", Review, "Configured value was the default",
        "The configuration still writes the old default value; decide whether the node is to use the new one.", ExistingConfigurations | Commissioning);

    /// <summary>All rules, sorted by code.</summary>
    public static IReadOnlyList<CompatibilityRule> All { get; } = new[]
    {
        Removed, ObjectTypeChanged, ArrayOrRecord, DataTypeChanged, ReadLost, WriteLost, AccessKindChanged, MappingLost,
        LimitsNarrowed, DefaultChanged, IdentityChanged, RevisionChanged, PdoLayoutChanged, PdoGrown, CobIdChanged,
        CommunicationSettingChanged, ConfiguredValueChanged, SpecialHandlingChanged, SafetySettingChanged, FeatureLost,
        FeatureChanged, Added, AccessExtended, MappingGained, LimitsWidened, UnusedPdoEntryChanged, FeatureGained,
        TextChanged, NoEffect, ConfiguredValueLost, ConfiguredValueNotAllowed, FrameBroken, NotConfigured, SetByConfiguration,
        NotUsedByNode, ConfiguredDefaultChanged,
    };
}
