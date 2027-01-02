namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;
using static CanOpenDataType;
using static CanOpenObjectType;
using static ValidationIssueCodes;

/// <summary>CiA 1301 §9.5. Type descriptions are optional, but declarations must agree.</summary>
internal static class FdTypeDefinitions
{
    // Member types from Tables 111–121. Required counts mandatory fields from
    // sub-index 01h. The PDO communication descriptor reserves slot 04h.
    private sealed record Structure(byte Required, ushort[] Types);

    private static readonly Dictionary<ushort, Structure> Predefined = new()
    {
        [0x20] = new(2, [0, Unsigned32, Unsigned8, Unsigned16, 0, Unsigned16, Unsigned8]),
        [0x21] = new(1, Enumerable.Repeat(Unsigned32, 65).ToArray()),
        [0x23] = new(1, [0, Unsigned32, Unsigned32, Unsigned32, Unsigned32]),
        [0x24] = new(3, [0, OctetString, Unsigned8, OctetString]),
        [0x25] = new(3, [0, OctetString, Unsigned8, OctetString]),
        [0x26] = new(5, [0, Unsigned32, Unsigned16, Unsigned16, CanOpenDataType.Domain, Unsigned32])
    };

    internal static void Check(ushort index, CanOpenObject obj, Dictionary<ushort, CanOpenObject> objects,
        Func<string?, Func<uint, bool>, bool> invalidDefault,
        Action<ushort, byte?, string, string, ValidationSeverity> add,
        CancellationToken token)
    {
        if (index is >= 2 and <= 0x25F && !FdDictionary.Reserved(index))
        {
            if (FdDictionary.Simple(index))
            {
                if (obj.ObjectType != DefType)
                    return;
                if (index < 0x20)
                    Rights(null, obj.FdAccess);
                var bits = CanOpenDataType.TryGetBitLength(index) ?? 0;
                CheckValues(null, obj.DefaultValue, obj.ParameterValue, n => index < 0x20 ? n == bits : n % 8 == 0,
                    index < 0x20 ? FormattableString.Invariant($"Expected DEFTYPE width {bits} bits.") :
                        "Expected a whole-byte DEFTYPE width in bits.");
                return;
            }

            if (obj.ObjectType != DefStruct)
                return;
            // Profile-specific declarations can use UNSIGNED32 (e.g. 463-B).
            if (index < 0x60 && obj.DataType.GetValueOrDefault() == Unsigned32)
                Error(null, FdType, "Expected UNSIGNED16 for the DEFSTRUCT declaration.");
            Predefined.TryGetValue(index, out var layout);
            if (layout != null)
            {
                for (byte key = 1; key <= layout.Required; key++)
                    if (!obj.SubObjects.ContainsKey(key))
                        Error(key, FdMandatory, "Missing predefined type descriptor member.");
            }
            foreach (var (sub, member) in obj.SubObjects)
            {
                token.ThrowIfCancellationRequested();
                if (sub == 0xFF)
                    continue;
                if (layout != null)
                    Rights(sub, member.FdAccess);
                if (sub == 0)
                    continue;
                if (layout != null && (sub >= layout.Types.Length || layout.Types[sub] == 0))
                {
                    Error(sub, FdReserved, "Reserved predefined type descriptor member.");
                    continue;
                }
                if (member.DataType != obj.DataType.GetValueOrDefault())
                    Error(sub, FdType, "Member must use the declared DEFSTRUCT reference width.");
                CheckValues(sub, member.DefaultValue, member.ParameterValue,
                    n => layout != null ? n == layout.Types[sub] : ValidReference(n),
                    "Expected the simple type index of the described member.");
            }
            return;
        }

        if (obj.ObjectType == Record && obj.DataType is ushort type && FdDictionary.Complex(type) &&
            objects.TryGetValue(type, out var descriptor) && descriptor.ObjectType == DefStruct)
        {
            foreach (var (sub, member) in obj.SubObjects)
            {
                token.ThrowIfCancellationRequested();
                if (sub is 0 or 0xFF)
                    continue;
                if (!descriptor.SubObjects.TryGetValue(sub, out var field))
                    Error(sub, FdType, "RECORD member has no matching DEFSTRUCT field.");
                else if (invalidDefault(field.DefaultValue, n => n == member.DataType) ||
                    CanOpenFdPdoLayout.Number(field.ParameterValue) is uint actual && actual != member.DataType)
                    Error(sub, FdType, "RECORD member type differs from its DEFSTRUCT field.");
            }
        }

        void Error(byte? sub, string code, string message) => add(index, sub, code, message, ValidationSeverity.Error);

        void Rights(byte? sub, CanOpenFdAccess? access)
        {
            if (access != null && (access.Usdo.GetValueOrDefault(UsdoAccess.ReadOnly) != UsdoAccess.ReadOnly ||
                access.Pdo.GetValueOrDefault() != ProcessDataAccess.None ||
                access.Srdo.GetValueOrDefault() != ProcessDataAccess.None || access.Modification.GetValueOrDefault()))
                Error(sub, FdAttribute, "Predefined type descriptions require constant ro/no/no access.");
        }

        void CheckValues(byte? sub, string? initial, string? actual, Func<uint, bool> valid, string message)
        {
            if (index < 0x60 && string.IsNullOrWhiteSpace(initial) && string.IsNullOrWhiteSpace(actual))
                Error(sub, FdMandatory, "Missing type description value.");
            if (invalidDefault(initial, valid))
                Error(sub, FdValue, "Factory default. " + message);
            if (CanOpenFdPdoLayout.Number(actual) is uint configured && !valid(configured))
                Error(sub, FdValue, "Configured value. " + message);
        }
    }

    private static bool ValidReference(uint type) =>
        type is > 1 and <= 0x25F && FdDictionary.Simple((ushort)type) && !FdDictionary.Reserved((ushort)type);
}
