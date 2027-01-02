namespace EdsDcfNet.Validation;

using System.Collections.ObjectModel;
using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;
using EdsDcfNet.Utilities;
using static EdsDcfNet.Parsers.CanOpenFdReader;
using static ValidationIssueCodes;

/// <summary>CiA 1301 communication profile checks, independent of the XML grammar.</summary>
internal static class CanOpenFdValidator
{
    private static readonly (ushort Index, byte Code, ushort Type)[] Required =
    {
        (0x1000, 8, 7), (0x1001, 7, 5), (0x1017, 7, 6), (0x1018, 9, 0x23), (0x1030, 8, 7), (0x1032, 8, 7)
    };

    internal static ReadOnlyCollection<ValidationIssue> Validate(ICanOpenFileModel model, CanOpenFdProfile fd,
        DeviceCommissioning? node, CanOpenValidationOptions options, CancellationToken token)
    {
        var issues = new List<ValidationIssue>();
        var dictionary = model.ObjectDictionary;
        var info = model.DeviceInfo;
        var objects = dictionary.Objects;
        var assignedId = node?.NodeId ?? 0;
        var (firstId, lastId) = CanOpenNodeId.IsInRange(assignedId)
            ? (assignedId, assignedId) : (CanOpenNodeId.MinValue, CanOpenNodeId.MaxValue);
        foreach (var (index, code, type) in Required)
        {
            if (!objects.TryGetValue(index, out var item))
                Add(index, null, FdMandatory, "Missing mandatory CANopen FD object.");
            else if (item.ObjectType != code || item.DataType != type)
                Add(index, null, FdType, FormattableString.Invariant($"Expected object type {code} and data type {type:X4}h."));
            else if (code != 7)
            {
                if (!item.SubObjects.TryGetValue(0, out var count) || count.DataType != 5)
                    Add(index, 0, FdType, "Expected an UNSIGNED8 count.");
                // Tables 168, 193 and 204. The active error count at 1032h
                // is independent of the number of entries in the file.
                if (index != 0x1000 && !item.SubObjects.ContainsKey(1))
                    Add(index, 1, FdMandatory, "Missing mandatory communication entry.");
                if (index is 0x1018 or 0x1030)
                    Highest(index, item, 1, index == 0x1018 ? 4 : 254);
                if (index == 0x1018)
                    foreach (var key in item.SubObjects.Keys)
                        if (key is > 4 and < 0xFF)
                            Add(index, key, FdReserved, "Identity entries end at sub-index 04h.");
                foreach (var (key, entry) in item.SubObjects)
                    if (key is not (0 or 0xFF) && (code == 8 || key <= 4) && entry.DataType != 7)
                        Add(index, key, FdType, "Expected an UNSIGNED32 entry.");
            }
        }

        // CiA 1301 Table 126. A configured value cannot hide a bad default.
        if (objects.TryGetValue(0x1001, out var errorRegister) &&
            ((Value(errorRegister.DefaultValue, null).GetValueOrDefault() |
              Value(null, errorRegister.ParameterValue).GetValueOrDefault()) & 0x40) != 0)
            Add(0x1001, null, ValidationIssueCodes.FdValue, "Error register bit 6 is reserved and must be zero.");

        void Highest(ushort index, CanOpenObject record, int minimum, int maximum, bool generic = false)
        {
            if (!record.SubObjects.TryGetValue(0, out var count))
                return;
            var highest = record.SubObjects.Keys.Where(k => k <= maximum && (generic || index < 0x1400 || k != 4)).Max();
            bool Invalid(uint? value) => value is uint n &&
                (n < minimum || n > maximum || n != highest);
            // 1030h:00 is variable. A constant count must be known, including
            // XDCs that supply it only as an actual value.
            if ((!generic || index < 0x40 && record.ObjectType == CanOpenObjectType.DefStruct) &&
                index != 0x1030 && string.IsNullOrWhiteSpace(count.DefaultValue) &&
                (node == null || string.IsNullOrWhiteSpace(count.ParameterValue)))
                Add(index, 0, FdMandatory, "Missing highest supported sub-index value.");
            else if (Invalid(Value(count.DefaultValue, null)) || Invalid(Value(null, count.ParameterValue)))
                Add(index, 0, ValidationIssueCodes.FdValue, FormattableString.Invariant(
                    $"Highest supported sub-index must be {minimum} to {maximum} and match the last implemented entry (0x{highest:X2})."));
        }

        // CiA 1301 §§9.6.6–8, 9.6.15, 9.6.17, 9.6.22 and 9.6.48.
        // Bit 30 of 1005h declares generation independently of the current
        // valid bit. Check the factory setting even when the XDC overrides it.
        var roles = options.FdRoles;
        if (fd.MasterCapable || info.FlyingMaster || node?.CANopenManager == true)
            roles |= CanOpenFdRoles.NmtManager;
        // A node-relative template may violate the same rule for many node IDs.
        var serviceFindings = new HashSet<(ushort Index, byte? Key, string Message)>();
        ServiceValues(0x1005, (value, source) =>
        {
            if ((value & 0x40000000) != 0)
                roles |= CanOpenFdRoles.SyncProducer;
            CheckIdentifier(0x1005, value, source);
        });
        ServiceValues(0x1019, (counter, source) =>
        {
            if (counter is >= 1 and <= 240)
                return;
            bool legacy = counter == 0 && options.FdCompatibility && node == null &&
                objects.TryGetValue(0x1030, out var versions) && LegacyXddEdition(versions);
            ServiceIssue(0x1019,
                source + "SYNC counter overflow must be 1 to 240 (CiA 1301 v1.1.0, Table 169)." +
                (legacy ? " Historical XDD 51500100h, v1.0.0 rule unverified." : ""),
                severity: legacy ? ValidationSeverity.Warning : ValidationSeverity.Error);
        }, CanOpenDataType.Unsigned8);
        ServiceValues(0x1012, (value, source) =>
        {
            if ((value & 0xC0000000) == 0xC0000000)
                ServiceIssue(0x1012, source + "TIME cannot consume and produce simultaneously (CiA 1301 Table 152).");
            CheckIdentifier(0x1012, value, source);
        });
        ServiceValues(0x1014, (value, source) =>
        {
            if ((value & 0x40000000) != 0)
                ServiceIssue(0x1014, source + "EMCY COB-ID bit 30 is reserved (CiA 1301 Table 157).");
            CheckIdentifier(0x1014, value, source);
        });

        Conditional(0x1005, CanOpenFdRoles.SyncProducer | CanOpenFdRoles.SyncConsumer, "SYNC");
        Conditional(0x1006, CanOpenFdRoles.SyncProducer, "SYNC producer");
        Conditional(0x1007, CanOpenFdRoles.None, "SYNC window");
        Conditional(0x1019, CanOpenFdRoles.SyncProducer, "SYNC counter", CanOpenDataType.Unsigned8);
        Conditional(0x1012, CanOpenFdRoles.Time, "TIME");
        Conditional(0x1014, CanOpenFdRoles.EmcyProducer, "EMCY producer");
        Conditional(0x1F80, CanOpenFdRoles.NmtManager, "NMT manager");

        void Conditional(ushort index, CanOpenFdRoles mask, string service, ushort type = CanOpenDataType.Unsigned32)
        {
            if (!objects.TryGetValue(index, out var obj))
            {
                if ((roles & mask) != 0)
                    Add(index, null, FdMandatory, "Missing required object for " + service + ".");
            }
            else if (obj.ObjectType != CanOpenObjectType.Var || obj.DataType != type)
                Add(index, null, FdType, "Expected VAR " + (type == 5 ? "UNSIGNED8" : "UNSIGNED32") + " for " + service + ".");
        }

        void ServiceValues(ushort index, Action<uint, string> check, ushort type = CanOpenDataType.Unsigned32)
        {
            if (!objects.TryGetValue(index, out var obj) || obj.DataType.GetValueOrDefault() != type)
                return;
            var end = options.FdCompatibility && Relative(obj.DefaultValue) ? lastId : firstId;
            for (var id = firstId; id <= end; id++)
                if (LogicalValue(obj.DefaultValue, null, id) is uint factory)
                    check(factory, "Default value. ");
            if (Value(null, obj.ParameterValue) is uint actual)
                check(actual, "Configured value. ");
        }

        void ServiceIssue(ushort index, string message, byte? key = null, ValidationSeverity severity = ValidationSeverity.Error)
        {
            if (serviceFindings.Add((index, key, message)))
                Add(index, key, ValidationIssueCodes.FdValue, message, severity);
        }

        void CheckIdentifier(ushort index, uint cob, string source, byte? key = null)
        {
            var id = cob & 0x1FFFFFFF;
            if ((cob & 0x20000000) == 0 && id > 0x7FF)
                ServiceIssue(index, source + "COB-ID exceeds the selected 11-bit frame format.", key);
            // TIME exists only when a consumer or producer is selected (§9.6.15).
            // For SYNC and EMCY, bit 31 instead marks an invalid identifier.
            var used = index == 0x1012 ? (cob & 0xC0000000) != 0 : (cob & 0x80000000) == 0;
            if (used && Restricted(id))
                ServiceIssue(index, source + "Restricted CAN-ID (CiA 1301 Table 51).", key);
        }

        // CiA 1301 Tables 162–164. A commissioned override can introduce a
        // collision with an inherited value, or eliminate a factory collision.
        if (objects.TryGetValue(0x1016, out var consumers))
        {
            CheckArray(0x1016, consumers, 7, 127);
            var slots = consumers.SubObjects.Where(p => p.Key is >= 1 and <= 127 && p.Value.DataType == 7)
                .OrderBy(p => p.Key).ToArray();
            var reported = new HashSet<(byte Key, bool Configured, string Message)>();
            var end = options.FdCompatibility && slots.Any(p => Relative(p.Value.DefaultValue)) ? lastId : firstId;
            var defaults = new Dictionary<uint, byte>();
            var configured = new Dictionary<uint, byte>();
            for (var id = firstId; id <= end; id++)
            {
                defaults.Clear();
                configured.Clear();
                foreach (var (key, slot) in slots)
                {
                    uint? factory = LogicalValue(slot.DefaultValue, null, id);
                    uint? effective = LogicalValue(slot.DefaultValue, slot.ParameterValue, id);
                    CheckConsumer(key, factory, defaults, false);
                    CheckConsumer(key, effective, configured, true);
                }
            }

            void CheckConsumer(byte key, uint? value, Dictionary<uint, byte> producers, bool effective)
            {
                if (value is not uint packed || packed == 0)
                    return;
                uint producer = packed >> 16;
                bool actual = effective && node != null && !string.IsNullOrWhiteSpace(consumers.SubObjects[key].ParameterValue);
                if (producer is < 1 or > 127 || (packed & 0xFFFF) == 0)
                {
                    Report("Use zero or a heartbeat with high byte zero, producer 1 to 127 and time 1 to 65535 ms.", actual);
                    return;
                }
                if (effective && producer == assignedId)
                    Report("A commissioned node cannot consume its own heartbeat.", actual);
                if (producers.TryGetValue(producer, out var previous))
                {
                    // An inherited producer was just checked in the factory view. Compare
                    // its first slot for this node ID, not findings for earlier node IDs.
                    if (!effective || actual || defaults[producer] != previous)
                        Report(FormattableString.Invariant($"Duplicate heartbeat producer {producer} at sub-index {previous:X2}h."), effective);
                }
                else
                    producers.Add(producer, key);

                void Report(string message, bool configuredValue)
                {
                    if (reported.Add((key, configuredValue, message)))
                        Add(0x1016, key, ValidationIssueCodes.FdValue,
                            (configuredValue ? "Configured value. " : "Default value. ") + message);
                }
            }
        }

        void CheckArray(ushort index, CanOpenObject array, ushort type, byte maximum)
        {
            if (array.ObjectType != CanOpenObjectType.Array || array.DataType != type)
                Add(index, null, FdType, FormattableString.Invariant($"Expected ARRAY of data type 0x{type:X2}."));
            if (!array.SubObjects.TryGetValue(0, out var count) || count.DataType != CanOpenDataType.Unsigned8)
                Add(index, 0, FdType, "Expected an UNSIGNED8 count.");
            if (index == 0x1027)
            {
                if (count != null)
                    CheckModuleCount(array, Value(count.DefaultValue, null), Value(null, count.ParameterValue));
            }
            else
            {
                if (!array.SubObjects.ContainsKey(1))
                    Add(index, 1, FdMandatory, "Missing first array entry.");
                Highest(index, array, index is 0x1020 or 0x1026 ? 2 : 1, maximum);
            }
            foreach (var (key, entry) in array.SubObjects)
            {
                if (key is 0 or 0xFF)
                    continue;
                if (key > maximum)
                    Add(index, key, FdReserved, FormattableString.Invariant($"Array entries end at sub-index {maximum:X2}h."));
                else if (entry.DataType != type)
                    Add(index, key, FdType, FormattableString.Invariant($"Expected array element of data type 0x{type:X2}."));
            }
        }

        void CheckModuleCount(CanOpenObject modules, uint? factory, uint? configured)
        {
            // §9.6.31 describes an empty list despite Table 184 starting at one.
            if (factory == null && configured == null)
                Add(0x1027, 0, FdMandatory, "Missing connected module count.");
            else if (!modules.SubObjects.ContainsKey(1))
            {
                if (factory.GetValueOrDefault() > 0 || configured.GetValueOrDefault() > 0)
                    Add(0x1027, 1, FdMandatory, "Missing first module entry.");
            }
            else
            {
                CheckSequence(factory.GetValueOrDefault(), "Default value. ");
                CheckSequence(configured.GetValueOrDefault(), "Configured value. ");
            }

            void CheckSequence(uint count, string source)
            {
                for (int slot = 2; slot <= count; slot++)
                    if (slot > 254 || !modules.SubObjects.ContainsKey((byte)slot))
                    {
                        ServiceIssue(0x1027, source + "Module count requires consecutive entries 01h through FEh.", 0);
                        break;
                    }
            }
        }

        void CheckOptional(ushort index, CanOpenObject obj)
        {
            if (CanOpenFdOptional.Variables.TryGetValue(index, out var type))
            {
                if (obj.ObjectType != CanOpenObjectType.Var || obj.DataType != type)
                    Add(index, null, FdType, FormattableString.Invariant($"Expected VAR of data type 0x{type:X2}."));
                return;
            }
            if (CanOpenFdOptional.Arrays.TryGetValue(index, out var array))
            {
                CheckArray(index, obj, array.Type, array.Maximum);
                if (index is 0x1020 or 0x1026 && !obj.SubObjects.ContainsKey(2))
                    Add(index, 2, FdMandatory, "Missing mandatory second entry.");
            }
            else if (CanOpenFdOptional.Records.TryGetValue(index, out var record))
            {
                if (obj.ObjectType != CanOpenObjectType.Record || obj.DataType != record.Type)
                {
                    bool placeholder = index == 0x1031 && options.FdCompatibility && node == null &&
                        obj.ObjectType == CanOpenObjectType.Record && obj.DataType == 0 &&
                        objects.TryGetValue(0x1030, out var versions) && LegacyXddEdition(versions) &&
                        record.Members.Select((type, slot) => obj.SubObjects.TryGetValue((byte)slot, out var entry)
                            && entry.DataType == type).All(matches => matches);
                    Add(index, null, FdType, FormattableString.Invariant($"Expected RECORD of data type 0x{record.Type:X2}.") +
                        (placeholder ? " Historical XDD 51500100h uses type 00h, v1.0.0 rule unverified." : ""),
                        placeholder ? ValidationSeverity.Warning : ValidationSeverity.Error);
                }
                int last = record.Members.Length - 1;
                Highest(index, obj, last, last);
                for (byte key = 0; key <= last; key++)
                {
                    if (!obj.SubObjects.TryGetValue(key, out var entry))
                        Add(index, key, FdMandatory, "Missing mandatory record entry.");
                    else if (entry.DataType != record.Members[key])
                        Add(index, key, FdType, FormattableString.Invariant($"Expected data type 0x{record.Members[key]:X2}."));
                }
                foreach (var key in obj.SubObjects.Keys)
                    if (key > last && key != 0xFF)
                        Add(index, key, FdReserved, "Entry beyond the defined record.");
            }
            else
                return;

            foreach (var (key, entry) in obj.SubObjects)
            {
                if (key is 0 or 0xFF)
                    continue;
                var end = options.FdCompatibility && Relative(entry.DefaultValue) ? lastId : firstId;
                for (var id = firstId; id <= end; id++)
                    if (LogicalValue(entry.DefaultValue, null, id) is uint factory)
                        Inspect(factory, false);
                if (Value(null, entry.ParameterValue) is uint actual)
                    Inspect(actual, true);

                void Inspect(uint value, bool configured)
                {
                    string source = configured ? "Configured value. " : "Default value. ";
                    if (index == 0x1028)
                        CheckIdentifier(index, value, source, key);
                    if (CanOpenFdOptional.ValueProblem(index, key, value, configured) is string problem)
                        ServiceIssue(index, source + problem, key);
                }
            }
        }

        // CiA 1311-1 Tables 10 and 27. The XML template distinguishes
        // explicitly supplied zeroes from omitted optional numeric fields.
        var identity = fd.Source == null ? null : Body(fd.Source, Device).Element(Ns + "DeviceIdentity");
        var management = fd.Source == null ? null : Body(fd.Source, Network).Element(Ns + "NetworkManagement");
        var general = management?.Element(Ns + "CANopenFDGeneralProperties");
        // Table 10 calls vendorID required even though Annex A permits
        // omission. Do not equate omission with an explicitly declared zero.
        // A model without an XML template writes the required field even for zero.
        var newIdentity = fd.Source == null;
        if (!newIdentity && info.VendorNumber == 0 && identity?.Element(Ns + "vendorID") == null)
            issues.Add(new("DeviceInfo.VendorNumber", "Missing DeviceIdentity/vendorID.", FdMandatory));
        if (objects.TryGetValue(0x1018, out var record))
        {
            Identity(1, "vendorID", info.VendorNumber);
            Identity(2, "productCode", info.ProductNumber);
            Identity(3, "revisionNumber", info.RevisionNumber);
            Identity(4, "serial number", 0);

            void Identity(byte key, string name, uint expected)
            {
                var compare = key != 4 && (expected != 0 || newIdentity && key == 1 || identity?.Element(Ns + name) != null);
                if (!record.SubObjects.TryGetValue(key, out var entry))
                    return;
                if (key == 1 && string.IsNullOrWhiteSpace(entry.DefaultValue) &&
                    (node == null || string.IsNullOrWhiteSpace(entry.ParameterValue)))
                {
                    Add(0x1018, key, FdMandatory, "Missing constant vendor ID value (CiA 1301 Table 168).");
                    return;
                }
                // A node-relative factory value is monotonic. Matching a fixed
                // identity for every legal ID requires both endpoints to agree.
                var factory = LogicalValue(entry.DefaultValue, null, firstId);
                var actual = node == null ? null : CanOpenFdPdoLayout.Number(entry.ParameterValue);
                if (compare && (factory.HasValue && (factory != expected || LogicalValue(entry.DefaultValue, null, lastId) != expected)
                    || actual.HasValue && actual != expected))
                    Add(0x1018, key, ValidationIssueCodes.FdValue, "Identity entry disagrees with DeviceIdentity/" + name + ".");
                else if (factory == 0 || actual == 0 || key == 1 && compare && expected == 0)
                    Add(0x1018, key, ValidationIssueCodes.FdValue,
                        "Zero is " + (key == 1 ? "invalid for vendorID" : "reserved for " + name) + " (CiA 1301 §9.6.21).",
                        options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error);
            }
        }

        if (info.DynamicChannelsSupported != fd.Channels.Count)
            issues.Add(new("DeviceInfo.DynamicChannelsSupported", "networkVariableChannelNumber defaults to zero and must match the number of channel definitions (CiA 1311-1, Table 27).", FdChannel));
        CheckCapacity("nrOfRxPDO", nameof(info.NrOfRxPdo), info.NrOfRxPdo, 0x1400);
        CheckCapacity("nrOfTxPDO", nameof(info.NrOfTxPdo), info.NrOfTxPdo, 0x1800);

        void CheckCapacity(string attribute, string property, ushort capacity, int first)
        {
            // CiA 1301 Table 44. Count communication records, including disabled
            // ones. A sparse dictionary need not list every supported PDO.
            if (capacity == 0 && general?.Attribute(attribute) == null)
                return;
            if (capacity > 512 || capacity < objects.Keys.Count(k => k >= first && k < first + 512))
                issues.Add(new("DeviceInfo." + property, attribute + " must cover the declared PDOs and cannot exceed 512.", FdAttribute));
        }

        var name = model.FileInfo.FileName;
        if (!Writers.CanOpenFdWriter.IsValidFileName(name, info, node != null))
            issues.Add(new("FileInfo.FileName", node == null
                ? "Expected an XDD fileName containing the eight-digit vendor ID."
                : "Expected a valid XDC fileName.",
                FdAttribute, options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error));

        else if (!options.WritingXml && model.FileInfo.RetainInvalidFdNetworkName && fd.Source != null)
            issues.Add(new("NetworkProfile.FileName", "Invalid communication network profile fileName. A full write uses FileInfo.FileName.",
                FdAttribute, options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error));

        if (fd.InvalidMetadata() is { } field)
            issues.Add(new("DeviceInfo.Fd." + char.ToUpperInvariant(field[0]) + field[1..], "Invalid XML " + field + " value.", FdAttribute));
        if (fd.Bitrates.Count == 0)
            issues.Add(new("DeviceInfo.Fd.Bitrates", "Declare at least one FD bitrate combination.", FdBitrate));
        if (node != null && (node.FdBitrateIndex != null || !DeviceCommissioningSemantics.IsOmitted(node))
            && !CanOpenNodeId.IsInRange(node.NodeId))
        {
            if (options.FdCompatibility && node.NodeId == 0)
                issues.Add(new("DeviceCommissioning.NodeId", "Unassigned node-ID 0. Assign 1..127 before commissioning.",
                    ValidationIssueCodes.FdValue, ValidationSeverity.Warning));
            else
                issues.Add(new("DeviceCommissioning.NodeId", "Configured CANopen FD node-ID must be in 1..127.", ValidationIssueCodes.FdValue));
        }
        if (node != null)
        {
            // CiA 1311-1 Table 29 limits XML characters, not UTF-16 code units.
            CheckText(node.NodeName, nameof(node.NodeName), CanOpenValidationRules.MaxNodeNameLength);
            CheckText(node.NetworkName, nameof(node.NetworkName), CanOpenValidationRules.MaxNetworkNameLength);
            CheckText(node.NodeRefd, nameof(node.NodeRefd), CanOpenValidationRules.MaxReferenceNameLength);
            CheckText(node.NetRefd, nameof(node.NetRefd), CanOpenValidationRules.MaxReferenceNameLength);
            if (node.NetNumber > byte.MaxValue)
                issues.Add(new("DeviceCommissioning.NetNumber", "networkID must be in 0..255.", FdAttribute));
        }

        void CheckText(string? value, string name, int maximum)
        {
            if (value == null || value.Length <= maximum)
                return;
            var count = 0;
            for (var i = 0; i < value.Length; i++)
            {
                if (++count > maximum)
                {
                    issues.Add(new("DeviceCommissioning." + name,
                        FormattableString.Invariant($"Maximum length is {maximum} XML characters."), FdAttribute));
                    return;
                }
                if (char.IsSurrogatePair(value, i))
                    i++;
            }
        }

        if (node?.FdBitrateIndex is { } selected)
        {
            if (!fd.Bitrates.Any(r => CanOpenFdBitrate.Matches(r.Index, selected)))
                issues.Add(new("DeviceCommissioning.FdBitrateIndex", "Selected actualBitrates is not advertised.", FdBitrate));
        }
        else if (node != null && !DeviceCommissioningSemantics.IsOmitted(node))
            issues.Add(new("DeviceCommissioning.FdBitrateIndex", "Specify actualBitrates for the configured node.", FdBitrate));

        CanOpenFdCapabilities.Check(info, fd, objects, node != null, issues, token);

        // Table 233 ignores the other bits when bit 0 is clear, including
        // the startup-only exceptions in Table 234.
        var master = management?.Element(Ns + "CANopenFDMasterFeatures");
        var denied = !fd.MasterCapable && master?.Attribute("masterCapable") != null;
        if (denied && (node?.CANopenManager == true || info.FlyingMaster))
            issues.Add(new("DeviceInfo.Fd.MasterCapable", "Manager functionality conflicts with masterCapable=false.", FdAttribute));
        if (objects.TryGetValue(0x1F80, out var startup))
        {
            var initial = Value(startup.DefaultValue, null);
            var actual = Value(null, startup.ParameterValue);
            var reserved = ReservedManagerBits(initial) | ReservedManagerBits(actual);
            if (reserved != 0)
                Add(0x1F80, null, ValidationIssueCodes.FdValue,
                    "Reserved NMT manager startup bits must be zero (CiA 1301 Table 233)." +
                    ((reserved & 0x20) != 0 ? " With bit 0 set, bit 5 is reserved for flying manager negotiation, even on a flyingMaster-capable device." : ""));
            if (denied && ((initial.GetValueOrDefault() | actual.GetValueOrDefault()) & 1) != 0)
                Add(0x1F80, null, FdAttribute, "NMT manager enabled despite masterCapable=false.");
        }

        static uint ReservedManagerBits(uint? value) =>
            value is uint bits && (bits & 1) != 0 ? bits & ~0x0Bu : 0;

        // CiA 1301 §§9.4.2–3 constrain dictionary names, not identity labels.
        void CheckName(ushort index, byte? sub, string? name)
        {
            foreach (var c in name ?? "")
            {
                token.ThrowIfCancellationRequested();
                if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '+' or '-' ||
                    char.IsWhiteSpace(c) ||
                    c is >= '\u00C0' and <= '\u024F' or >= '\u1E00' and <= '\u1EFF' && char.IsLetter(c))
                    continue;
                Add(index, sub, FdAttribute, "Dictionary name permits Latin letters, digits, whitespace, + and - only.",
                    options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error);
                break;
            }
        }

        bool InvalidDefault(string? text, Func<uint, bool> valid)
        {
            var end = options.FdCompatibility && Relative(text) ? lastId : firstId;
            for (var id = firstId; id <= end; id++)
                if (LogicalValue(text, null, id) is uint number && !valid(number))
                    return true;
            return false;
        }

        var legacyTypes = options.FdCompatibility && node == null &&
            objects.TryGetValue(0x1030, out var typeVersions) && LegacyXddEdition(typeVersions);
        foreach (var (index, obj) in objects)
        {
            token.ThrowIfCancellationRequested();
            CheckName(index, null, obj.ParameterName);
            if (obj.ObjectType is CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType)
                CheckName(index, 0, obj.FdAccess?.ElementName);
            if (obj.ObjectType == CanOpenObjectType.Null || !CanOpenObjectType.IsValid(obj.ObjectType))
                Add(index, null, FdType, "Invalid CANopen object code.");
            if (FdDictionary.Reserved(index) || index is 0 or 1 or >= 0x0260 and <= 0x0FFF or >= 0x1003 and <= 0x1004
                or >= 0x100B and <= 0x100F or >= 0x101A and <= 0x101F or 0x1021 or 0x1022
                or >= 0x102A and <= 0x102F or >= 0x1033 and <= 0x103F or >= 0x1043 and <= 0x13FF
                or >= 0x1C00 and <= 0x1F7F or >= 0x1F81 and <= 0x1FFF or >= 0xC000)
                Add(index, null, FdReserved, "Reserved CANopen FD object index (CiA 1301 v1.1.0, Table A.1).");
            if (obj.DataType == null)
                Add(index, null, FdAttribute, "Missing CANopenFDDataObject dataType.");
            if (obj.ObjectType is CanOpenObjectType.Var or CanOpenObjectType.DefType or CanOpenObjectType.Domain)
                CheckAttributes(index, null, obj.ObjectType == CanOpenObjectType.Domain, obj.FdAccess, obj.ObjFlags, obj.DefaultValue, obj.ParameterValue,
                    obj.LowLimit ?? obj.HighLimit, obj.Denotation ?? obj.ParamRefd);
            // CiA 1301 §9.3.2 and Table 55. Communication objects have their
            // own count semantics and diagnostics (e.g. active PDO entries).
            var generic = FdDictionary.UsesGenericRules(index);
            var mailbox = obj.ObjectType == CanOpenObjectType.Array &&
                FdDictionary.Mailbox(index, obj.DataType.GetValueOrDefault(), IsGateway);
            if (generic && obj.DataType is ushort declared && !FdDictionary.Reserved(declared) &&
                !FdDictionary.Matches(index, obj.ObjectType, declared, mailbox))
            {
                // Older PEAK XDDs describe structured manufacturer data without a type ID.
                var anonymous = declared == 0 && obj.ObjectType == CanOpenObjectType.Record &&
                    index is >= 0x2000 and <= 0x5FFF && legacyTypes;
                // Early XDDs spell out RPDO dummies as empty, self-typed variables.
                var dummy = legacyTypes && index is >= 2 and <= 7 && obj.ObjectType == CanOpenObjectType.Var &&
                    declared == index && string.IsNullOrWhiteSpace(obj.DefaultValue) && string.IsNullOrWhiteSpace(obj.ParameterValue);
                Add(index, null, FdType, "FD object index, object code and data type do not match.",
                    anonymous || dummy ? ValidationSeverity.Warning : ValidationSeverity.Error);
            }
            if (generic && CanOpenObjectType.HasSubObjects(obj.ObjectType))
            {
                if (!obj.SubObjects.TryGetValue(0, out var count))
                    Add(index, 0, FdMandatory, "Missing highest supported sub-index.");
                else if (count.DataType != CanOpenDataType.Unsigned8)
                    Add(index, 0, FdType, "Expected an UNSIGNED8 count.");
                else
                    Highest(index, obj, 0, 254, generic: true);
            }
            CheckValue(index, null, obj.DataType, obj.FdAccess, obj.DefaultValue, obj.ParameterValue, obj.LowLimit, obj.HighLimit);
            foreach (var (key, sub) in obj.SubObjects)
            {
                token.ThrowIfCancellationRequested();
                CheckName(index, key, sub.ParameterName);
                if (generic && obj.ObjectType == CanOpenObjectType.Array && key is not (0 or 0xFF)
                    && obj.DataType is ushort type && sub.DataType != type && !mailbox)
                    Add(index, key, FdType, "ARRAY element must match the declared data type.");
                if (generic && (obj.ObjectType == CanOpenObjectType.Record || mailbox) && key is not (0 or 0xFF) &&
                    !FdDictionary.Reserved(sub.DataType) && !FdDictionary.Simple(sub.DataType))
                    Add(index, key, FdType, "RECORD and mailbox members require a simple data type.");
                if (key == 0xFF && sub.DataType == CanOpenDataType.Unsigned32 && obj.DataType is ushort parent)
                {
                    // CiA 1301 Figure 44. Checking both ends also covers a linear
                    // node-relative legacy default for an uncommissioned device.
                    var word = ((uint)parent << 8) | obj.ObjectType;
                    if (LogicalValue(sub.DefaultValue, null, firstId) is uint initial &&
                        (initial != word || LogicalValue(sub.DefaultValue, null, lastId) != word))
                        Add(index, key, ValidationIssueCodes.FdValue, FormattableString.Invariant(
                            $"Factory default. Expected structure word 0x{word:X8}."));
                    if (Value(null, sub.ParameterValue) is uint actual && actual != word)
                        Add(index, key, ValidationIssueCodes.FdValue, FormattableString.Invariant(
                            $"Configured value. Expected structure word 0x{word:X8}."));
                }
                CheckAttributes(index, key, false, sub.FdAccess, sub.ObjFlags, sub.DefaultValue, sub.ParameterValue,
                    sub.LowLimit ?? sub.HighLimit, sub.Denotation ?? sub.ParamRefd);
                CheckValue(index, key, sub.DataType, sub.FdAccess, sub.DefaultValue, sub.ParameterValue, sub.LowLimit, sub.HighLimit);
            }
            FdTypeDefinitions.Check(index, obj, objects, mailbox, options.FdCompatibility, InvalidDefault, Add, token);
            CheckOptional(index, obj);
            if (index == 0x1000)
            {
                var profiles = options.CheckFdProfiles || options.FdProfileOverride.HasValue;
                var relative = options.FdCompatibility && (obj.SubObjects.Values.Any(s => Relative(s.DefaultValue))
                    || profiles && objects.Values.Any(o => Relative(o.DefaultValue)));
                var checkDefaults = node != null && obj.SubObjects.Values.Any(s => s.ParameterValue != null && s.DefaultValue != null);
                var reported = new HashSet<(ushort Index, byte? Sub, string Message)>();
                var endId = relative ? lastId : firstId;
                for (var id = firstId; id <= endId; id++)
                {
                    LogicalDevices(obj, false, id, reported);
                    if (checkDefaults)
                        LogicalDevices(obj, true, id, reported);
                }

                if (profiles)
                {
                    // Deduplication must prefer a configured finding at any possible node ID
                    // over the same finding from an earlier factory default.
                    CheckProfiles(false);
                    if (node != null)
                        CheckProfiles(true);
                }

                void CheckProfiles(bool defaults)
                {
                    foreach (var (slot, entry) in obj.SubObjects)
                    {
                        if (slot is < 1 or > 8)
                            continue;
                        // An actual-only type identifies the device in both passes.
                        // Still read the factory mode and layout in the default pass.
                        var factoryType = defaults && !string.IsNullOrWhiteSpace(entry.DefaultValue);
                        var actual = node == null || factoryType ? null : entry.ParameterValue;
                        var variableProfile = firstId != endId && !options.FdProfileOverride.HasValue &&
                            Relative(Utilities.FdValue.Resolve(actual, entry.DefaultValue, CanOpenDataType.Unsigned32));
                        for (var id = firstId; id <= endId; id++)
                        {
                            var declaration = LogicalValue(entry.DefaultValue, actual, id);
                            Profile(slot, declaration, defaults, factoryType, id, variableProfile, reported);
                        }
                    }
                }
            }
            if (index is >= 0x1400 and <= 0x1BFF)
                Pdo(index, obj);
            if (index == 0x1042 && (Value(obj.DefaultValue, obj.ParameterValue) is < 32 or > 64
                || CanOpenFdPdoLayout.Number(obj.DefaultValue) is < 32 or > 64
                || obj.ObjectType != 7 || obj.DataType != 6))
                Add(index, null, ValidationIssueCodes.FdValue, "Expected an UNSIGNED16 payload size of 32 to 64 bytes.");
        }

        token.ThrowIfCancellationRequested();
        return issues.AsReadOnly();

        // CiA 1311-1 Tables 15 and 16 impose conditions beyond the XML schema.
        void CheckAttributes(ushort index, byte? key, bool domainPayload, CanOpenFdAccess? access,
            uint flags, string? initial, string? actual, string? limit, string? reference)
        {
            if (access != null)
                CheckCommunicationAccess(index, key, access);
            if (access?.Modification == null)
                Add(index, key, FdAttribute, "Missing modification attribute.");
            if (access?.Usdo == null)
                Add(index, key, FdAttribute, "Missing accessUSDO attribute.");
            if ((flags & ~7u) != 0)
                Add(index, key, FdAttribute, "Reserved objFlags bits 3 to 31 must be zero.");

            if (node == null && (actual != null || reference != null))
                Add(index, key, FdAttribute, "Only XDC permits actualValue, denotation and paramRefd.");
            if (domainPayload)
            {
                if (access?.Pdo != null || access?.Unit != null || initial != null || actual != null || limit != null)
                    Add(index, key, FdAttribute, "DOMAIN objects cannot declare accessPDO, unit, limits, defaultValue or actualValue.");
            }
            else if (access?.Pdo == null)
                Add(index, key, FdAttribute, "Missing accessPDO attribute.");
        }

        // CiA 1301 Tables 125, 128, 133, 135, 154, 159, 166, 168, 193, 204, 212 and 236.
        // Missing mandatory attributes are diagnosed separately in CheckAttributes.
        void CheckCommunicationAccess(ushort index, byte? key, CanOpenFdAccess access)
        {
            if (key == 0xFF)
                return;
            bool? variable;
            UsdoAccess? required;
            switch (index)
            {
                case 0x1000 or 0x1001 or 0x1018 or 0x1030 or 0x1032 or 0x1042:
                    required = UsdoAccess.ReadOnly;
                    variable = index is not (0x1018 or 0x1042) && !(index == 0x1030 && key == 1);
                    break;
                case 0x1016 when key == 0:
                    required = UsdoAccess.ReadOnly;
                    variable = false;
                    break;
                case 0x1006 or 0x1007 or 0x1012 or 0x1016:
                    required = UsdoAccess.ReadWrite;
                    variable = true;
                    break;
                // Tables 217 and 227 require a constant highest sub-index.
                case >= 0x1400 and <= 0x1BFF when (index & 0x200) == 0 && key == 0:
                    required = UsdoAccess.ReadOnly;
                    variable = false;
                    break;
                case >= 0x1400 and <= 0x1BFF: // Includes mapping entries (Tables 222 and 232).
                case 0x1005 or 0x1014 or 0x1017 or 0x1019 or 0x1F80:
                    required = null;
                    variable = null;
                    break;
                default:
                    if (CanOpenFdOptional.Access(index, key) is not { } optional)
                        return;
                    (required, variable) = optional;
                    break;
            }

            if (index == 0x1013)
            {
                if (access.Usdo == UsdoAccess.None)
                    Add(index, key, FdAttribute, "Expected accessUSDO=ro, rw or wo.");
            }
            else if (index is 0x1023 or 0x1025 && key == 1)
            {
                if (access.Usdo is UsdoAccess.None or UsdoAccess.ReadOnly)
                    Add(index, key, FdAttribute, "Expected accessUSDO=rw or wo.");
            }
            else if (access.Usdo is UsdoAccess usdo && (required is UsdoAccess exact
                ? usdo != exact : usdo is not (UsdoAccess.ReadOnly or UsdoAccess.ReadWrite)))
                Add(index, key, FdAttribute, required switch
                {
                    UsdoAccess.ReadOnly => "Expected accessUSDO=ro.",
                    UsdoAccess.ReadWrite => "Expected accessUSDO=rw.",
                    UsdoAccess.WriteOnly => "Expected accessUSDO=wo.",
                    _ => "Expected accessUSDO=ro or rw."
                });
            if (access.Srdo is not (null or ProcessDataAccess.None))
                Add(index, key, FdAttribute, "Expected accessSRDO=no when specified.");

            var legacy = options.FdCompatibility ? ValidationSeverity.Warning : ValidationSeverity.Error;
            var expected = (index, key) switch
            {
                (0x1001 or 0x1002, _) or (0x1026, 2 or 3) => ProcessDataAccess.Transmit,
                (0x1026, 1) => ProcessDataAccess.Receive,
                (0x1013, _) => ProcessDataAccess.Both,
                _ => ProcessDataAccess.None
            };
            if (access.Pdo is ProcessDataAccess pdo && pdo != expected &&
                !(index == 0x1013 && pdo is ProcessDataAccess.Transmit or ProcessDataAccess.Receive))
                Add(index, key, FdAttribute, expected switch
                {
                    ProcessDataAccess.Transmit => "Expected accessPDO=t.",
                    ProcessDataAccess.Receive => "Expected accessPDO=r.",
                    ProcessDataAccess.Both => "Expected accessPDO=t, r or tr.",
                    _ => "Expected accessPDO=no."
                },
                    pdo == ProcessDataAccess.None ? legacy : ValidationSeverity.Error);
            if (variable is bool flag && access.Modification is bool actual && actual != flag)
                Add(index, key, FdAttribute, flag ? "Expected modification=true." : "Expected modification=false.", legacy);
            // Tables 59 and 60. A variable may change internally despite read-only
            // access. For entries offering either mode, rw conflicts with constancy.
            else if (variable == null && required == null && access.Modification == false && access.Usdo == UsdoAccess.ReadWrite)
                Add(index, key, FdAttribute, "Expected modification=true for accessUSDO=rw or accessUSDO=ro for a constant.", legacy);
        }

        void CheckValue(ushort index, byte? key, ushort? type, CanOpenFdAccess? access, string? initial, string? actual, string? low, string? high)
        {
            if (key == 0xFF && type != CanOpenDataType.Unsigned32)
                Add(index, key, FdType, "Structure element FFh requires UNSIGNED32.");
            var legacyBoolean = type == CanOpenDataType.Boolean && options.FdCompatibility;
            if (type == CanOpenDataType.Boolean)
                Add(index, key, FdReserved, "Type 0001h is reserved. Use UNSIGNED8 for Boolean data.",
                    legacyBoolean ? ValidationSeverity.Warning : ValidationSeverity.Error);
            if (access?.IsBoolean == true && type != 5 && !legacyBoolean)
                Add(index, key, ValidationIssueCodes.FdValue, "A Boolean requires UNSIGNED8.");
            if (type == null)
                return;
            if (FdDictionary.Reserved(type.Value))
                Add(index, key, FdReserved, FormattableString.Invariant($"Reserved CANopen FD data type {type.Value:X4}h (CiA 1301 Table 63)."));
            var numeric = CanOpenDataType.IsSigned(type.Value) || CanOpenDataType.IsUnsigned(type.Value)
                || type is CanOpenDataType.Real32 or CanOpenDataType.Real64;
            // CiA 1310-1 6.4.2 restricts lowLimit and highLimit to numeric types.
            // Legacy exporters include empty placeholders (CiA 1311-1 Table 16).
            // DOMAIN attribute presence is checked separately by CheckAttributes.
            bool HasLimit(string? value) => options.FdCompatibility ? !string.IsNullOrWhiteSpace(value) : value != null;
            if (!numeric && (HasLimit(low) || HasLimit(high)))
                Add(index, key, ValidationIssueCodes.FdValue, "Only numeric FD data elements support limits.");
            var minimum = Bound(low);
            var maximum = Bound(high);
            if (minimum != null && maximum != null && minimum.CompareTo(maximum) > 0)
                Add(index, key, ValidationIssueCodes.FdValue, "LowLimit exceeds HighLimit.");

            object? ParseLiteral(string literal)
            {
                try { return Utilities.FdValue.ParseChecked(literal, type.Value); }
                catch (FormatException) when (options.FdCompatibility &&
                    (numeric || Utilities.FdValue.IsLegacyText(literal, type.Value)))
                {
                    // The ordinary reader still enforces the declared type and range.
                    var parsed = Utilities.FdValue.Parse(literal, type.Value);
                    var message = numeric ? "Legacy numeric spelling outside CiA 1311-1 Annex C."
                        : type == CanOpenDataType.VisibleString ? "Legacy VISIBLE_STRING contains non-ASCII text."
                        : "Legacy file reference contains unescaped spaces or non-ASCII characters.";
                    Add(index, key, ValidationIssueCodes.FdValue, message, ValidationSeverity.Warning);
                    return parsed;
                }
            }

            IComparable? Bound(string? text)
            {
                if (!numeric || string.IsNullOrWhiteSpace(text))
                    return null;
                try { return ParseLiteral(text!) as IComparable; }
                catch (Exception ex) when (ex is OverflowException or FormatException or ArgumentException)
                {
                    Add(index, key, ValidationIssueCodes.FdValue, "Invalid FD numeric limit.");
                    return null;
                }
            }

            if (options.FdCompatibility && type == CanOpenDataType.Unsigned32 && initial != null
                && Utilities.FdValue.NodeIdOffset(initial) is { } offset)
            {
                // Addition is monotonic. The shared parser bounds the offset for every legal ID.
                if (minimum?.CompareTo(offset + firstId) > 0 || maximum?.CompareTo(offset + lastId) < 0)
                    Add(index, key, ValidationIssueCodes.FdValue, "Node-relative default outside the declared FD limits.");

                // Restricted identifiers are discontinuous. Check every possible ID for a template,
                // even when an actualValue overrides the factory default.
                if (key == 1 && index is >= 0x1400 and <= 0x15FF or >= 0x1800 and <= 0x19FF)
                {
                    for (var id = firstId; id <= lastId; id++)
                    {
                        if (CobProblem(offset + id, index < 0x1800) is not { } reason)
                            continue;
                        var legacy = LegacyTpdoTemplate(index, offset);
                        if (legacy)
                            reason += " Compatibility warning for an observed 51500100h XDD template. CiA 1301 v1.0.0 rule unverified.";
                        Add(index, key, FdPdoParameter, FormattableString.Invariant(
                            $"Invalid default PDO COB-ID for node-ID {id}. {reason}"),
                            severity: legacy ? ValidationSeverity.Warning : ValidationSeverity.Error);
                        break;
                    }
                }
                initial = null;
            }

            foreach (var text in new[] { initial, actual })
            {
                if (text is not { Length: > 0 } || (numeric || legacyBoolean) && string.IsNullOrWhiteSpace(text))
                    continue;
                if (legacyBoolean)
                {
                    if (!bool.TryParse(text, out _) && CanOpenFdPdoLayout.Number(text) is not (0 or 1))
                        Add(index, key, ValidationIssueCodes.FdValue, "Expected a legacy Boolean value of 0, 1, false or true.");
                    continue;
                }
                try
                {
                    var parsed = ParseLiteral(text);
                    if (minimum?.CompareTo(parsed) > 0 || maximum?.CompareTo(parsed) < 0)
                        Add(index, key, ValidationIssueCodes.FdValue, "Value outside the declared FD limits.");
                    if (access?.IsBoolean == true && type == 5 && CanOpenFdPdoLayout.Number(text) is not (0 or 1))
                        Add(index, key, ValidationIssueCodes.FdValue, "A Boolean requires UNSIGNED8 with value 0 or 1.");
                }
                catch (Exception ex) when (ex is OverflowException or FormatException or ArgumentException)
                {
                    Add(index, key, ValidationIssueCodes.FdValue, "Invalid value for the declared FD data type.");
                }
            }
        }

        uint? Value(string? initial, string? actual) => CanOpenFdPdoLayout.Number(Utilities.FdValue.Resolve(node == null ? null : actual, initial, CanOpenDataType.Unsigned32));
        uint? Entry(CanOpenObject obj, byte key) => obj.SubObjects.TryGetValue(key, out var s)
            ? Value(s.DefaultValue, s.ParameterValue) : null;

        // Observed in PEAK and NXP XDDs. The four predefined offsets cannot produce
        // a restricted identifier for any legal node ID. This is not a v1.0 conformance rule.
        bool LegacyTpdoTemplate(ushort index, uint offset) =>
            node == null && index is >= 0x1800 and <= 0x1803 &&
            (offset & 0x7FFFFFFFu) == 0x40000180u + (uint)(index - 0x1800) * 0x100u &&
            objects.TryGetValue(0x1030, out var versions) && LegacyXddEdition(versions);

        static bool LegacyXddEdition(CanOpenObject versions)
        {
            if (versions.ObjectType != CanOpenObjectType.Array || versions.DataType.GetValueOrDefault() != CanOpenDataType.Unsigned32)
                return false;
            if (!versions.SubObjects.TryGetValue(0, out var count) || count.DataType != CanOpenDataType.Unsigned8)
                return false;
            var highest = CanOpenFdPdoLayout.Number(count.DefaultValue).GetValueOrDefault();
            if (highest is < 1 or > 254)
                return false;
            if (!versions.SubObjects.TryGetValue(1, out var layer) ||
                CanOpenFdPdoLayout.Number(layer.DefaultValue).GetValueOrDefault() != 0x51500100u)
                return false;

            // The structure slot is not a version. Require a consistent highest
            // sub-index and no second declaration of the communication profile.
            if (!versions.SubObjects.ContainsKey((byte)highest))
                return false;
            foreach (var (key, entry) in versions.SubObjects)
            {
                if (key == 0xFF)
                    continue;
                if (key > highest || !string.IsNullOrWhiteSpace(entry.ParameterValue))
                    return false;
                if (key > 0 && entry.DataType != CanOpenDataType.Unsigned32)
                    return false;
                if (key > 1 && CanOpenFdPdoLayout.Number(entry.DefaultValue) >> 20 == 1301)
                    return false;
            }
            return true;
        }

        static bool Relative(string? value) => value != null && Utilities.FdValue.NodeIdOffset(value).HasValue;

        // A profile override changes the profile number, never the gap marker.
        uint ProfileNumber(uint word) => word == 1 ? 0u : options.FdProfileOverride ?? (word & 0xFFF);

        bool IsGateway(byte slot)
        {
            if (!objects.TryGetValue(0x1000, out var devices) || !devices.SubObjects.TryGetValue(slot, out var device))
                return false;
            // Accept the mailbox spelling when a factory or configured declaration
            // selects 463 for an applicable node ID. XDDs can have relative defaults.
            if (Value(null, device.ParameterValue) is uint actual && ProfileNumber(actual) == 463)
                return true;
            var end = options.FdCompatibility && Relative(device.DefaultValue) ? lastId : firstId;
            for (var id = firstId; id <= end; id++)
            {
                token.ThrowIfCancellationRequested();
                if (LogicalValue(device.DefaultValue, null, id) is uint word && ProfileNumber(word) == 463)
                    return true;
            }
            return false;
        }

        uint? LogicalValue(string? initial, string? actual, byte id)
        {
            if (options.FdCompatibility && (node == null || string.IsNullOrWhiteSpace(actual))
                && initial != null && Utilities.FdValue.NodeIdOffset(initial) is { } offset)
                return offset + id;
            return Value(initial, actual);
        }

        void LogicalDevices(CanOpenObject obj, bool defaults, byte id,
            HashSet<(ushort Index, byte? Sub, string Message)> reported)
        {
            uint? Slot(byte key) => obj.SubObjects.TryGetValue(key, out var item)
                ? LogicalValue(item.DefaultValue, defaults ? null : item.ParameterValue, id) : null;
            void Report(byte key, string message)
            {
                if (reported.Add((0x1000, key, message)))
                    Add(0x1000, key, FdLogicalDevice, message);
            }
            var count = Slot(0);
            if ((!defaults || count.HasValue) && (count is not (>= 1 and <= 8) || !obj.SubObjects.ContainsKey(1)))
                Report(0, "Declare 1 to 8 logical devices including slot 1.");
            var implemented = 0;
            var known = true;
            foreach (var key in obj.SubObjects.Keys.Where(k => k is not (0 or 0xFF)))
            {
                if (key > 8)
                    Report(key, "Only slots 1 to 8 are available.");
                if (Slot(key) is not { } word)
                {
                    known = false;
                    continue;
                }
                if ((word & 0xF000) != 0 || (word & 0xFFF) < 2 && !(key == 1 ? word == 0 : word == 1))
                    Report(key, "Invalid special device type or reserved function bits.");
                if (word != 1)
                    implemented++;
            }
            if (known && count is >= 1 and <= 8 && implemented != count)
                Report(0, "Count implemented logical devices only, excluding gaps.");
        }

        // CiA 1301 Figure 59. Part B and earlier unpartitioned editions are
        // independent declarations. Conflicting editions of part F are ambiguous.
        bool SupportsVersion(uint profile, bool defaults, bool factoryType)
        {
            // An actual-only device may also declare its edition only once.
            // Never let an override displace a declared factory count or edition.
            uint? Version(CanOpenSubObject entry) => Value(entry.DefaultValue,
                factoryType || defaults && !string.IsNullOrWhiteSpace(entry.DefaultValue) ? null : entry.ParameterValue);

            if (!objects.TryGetValue(0x1030, out var versions) || versions.ObjectType != CanOpenObjectType.Array
                || versions.DataType != CanOpenDataType.Unsigned32 || !versions.SubObjects.TryGetValue(0, out var count))
                return false;
            var highest = Version(count);
            if (highest is not (>= 2 and <= 0xFE))
                return false;
            var found = false;
            uint? baseEdition = null;
            foreach (var (key, entry) in versions.SubObjects)
            {
                if (key < 2 || key > highest.Value || entry.DataType != CanOpenDataType.Unsigned32)
                    continue;
                var value = Version(entry);
                if (value is not { } word)
                    continue;
                // 406-F cites 406-B 1.0. The audited subset also covers 1.1.
                // Two different active base editions leave the selection ambiguous.
                if (profile != 402 && word >> 16 == ((profile << 4) | 2u))
                {
                    var edition = word & 0xFFF0;
                    if (baseEdition.HasValue && baseEdition != edition)
                        return false;
                    if (profile switch
                    {
                        406 => edition is not (0x100 or 0x110),
                        410 => edition != 0x110,
                        _ => edition != 0x100
                    })
                        return false;
                    baseEdition = edition;
                }
                // CiA 402-6 uses the old-template part 1, subpart 6 (Table 191).
                if (word >> 16 != ((profile << 4) | (profile == 402 ? 1u : 4u)))
                    continue;
                if (profile == 402 && (word & 0xF000) != 0x6000)
                    continue;
                if ((word & 0xFFF0) != (profile switch { 401 or 463 => 0x100u, 402 => 0x6100u, _ => 0x110u }))
                    return false;
                found = true;
            }
            return found && (profile != 408 || baseEdition.HasValue);
        }

        void Profile(byte slot, uint? declaration, bool defaults, bool factoryType, byte id, bool variableProfile,
            HashSet<(ushort Index, byte? Sub, string Message)> reported)
        {
            if (declaration is not { } word)
                return;
            var profile = ProfileNumber(word);
            if (profile == 0)
                return;
            var supported = profile is 401 or 402 or 406 or 408 or 410 or 463;
            if (!supported || !SupportsVersion(profile, defaults, factoryType))
            {
                // Use a stable message per slot while still checking supported profiles at later IDs.
                var message = variableProfile
                    ? "The node-relative device type selects unsupported FD XML profiles for some node IDs."
                    : supported
                        ? FormattableString.Invariant($"CiA {profile} has no FD XML checks for the declared or missing version in 1030h.")
                        : FormattableString.Invariant($"CiA {profile} has no FD XML profile checks.");
                Report(0x1000, slot, FdProfileUnsupported, message, ValidationSeverity.Warning);
                return;
            }

            var offset = (slot - 1) * 0x800;
            var flags = word >> 16;
            var factory = defaults || node == null;
            void CheckDeclarations() => FdProfileAccess.Check(profile, flags, slot, objects,
                (index, sub, message) => Report(index, sub, FdProfile, message));
            if (profile == 463)
            {
                Cia463Fd.Check(slot, objects,
                    (initial, actual) => LogicalValue(initial, defaults ? null : actual, id),
                    (index, sub, message) => Report(index, sub, FdProfile, message), token);
                return;
            }
            if (profile == 401)
            {
                if (flags >> 8 is >= 5 and <= 7)
                {
                    Report(0x1000, slot, FdProfileUnsupported, "CiA 401-F Annex B does not define this joystick type.", ValidationSeverity.Warning);
                    return;
                }
                if ((flags & 4) != 0 && Read(0x64A3) > 1)
                    Report((ushort)(0x64A3 + offset), null, FdProfile, "CiA 401-B §6.6.24 permits only 0 or 1 for analog interrupt enable.");
                CheckDeclarations();
                Cia401Fd.Check(flags, slot, objects, factory,
                    entry => LogicalValue(entry.DefaultValue,
                        defaults && !string.IsNullOrWhiteSpace(entry.DefaultValue) ? null : entry.ParameterValue, id),
                    (index, sub, message) => Report(index, sub, FdProfile, message));
                return;
            }

            var pdo = new FdProfilePdo(objects, slot, (index, sub, message) => Report(index, sub, FdProfile, message));
            if (profile == 402)
            {
                // 402-6 §7.1 also permits the short 402-3/402-5 layouts on FD.
                if ((flags & 0x60) != 0x60)
                {
                    Report(0x1000, slot, FdProfileUnsupported, "CiA 402-6 PDO mapping is not selected.", ValidationSeverity.Warning);
                    return;
                }
                CheckDeclarations();
                // 402-6 Tables 9, 11 and 13 fix both the default and the value range.
                CheckPlaceholder(0x6104, byte.MaxValue);
                CheckPlaceholder(0x6105, ushort.MaxValue);
                CheckPlaceholder(0x6106, uint.MaxValue);

                void CheckPlaceholder(int index, uint expected)
                {
                    if (Read(index) is not uint value || value == expected)
                        return;
                    var address = (ushort)(index + offset);
                    var configured = !factory && !string.IsNullOrWhiteSpace(objects[address].ParameterValue);
                    var source = configured ? "Configured value. " : "";
                    Report(address, null, FdProfile, source + FormattableString.Invariant(
                        $"CiA 402-6 requires the predefined value 0x{expected:X}."));
                }

                var kind = flags & 255;
                if (factory && kind is 0x61 or 0x62 or 0x64)
                {
                    RequireDrive(0x6102);
                    RequireDrive(0x6103);
                    RequireDrive(0x6105);
                    if (kind != 0x61)
                    {
                        RequireDrive(0x6104);
                        RequireDrive(0x6106);
                    }
                }
                void RequireDrive(int index)
                {
                    if (!Has(index))
                        Report((ushort)(index + offset), null, FdProfile, "Missing CiA 402-6 §8.4 predefined mapping object.");
                }

                // Adjacent multi-axis declarations share the first slot's PDOs.
                // A gap ends the explicit group. A later drive starts its own set.
                var lastAxis = slot;
                if ((flags & 255) == 0x66)
                {
                    if (slot > 1 && SameDrive((byte)(slot - 1)))
                        return;
                    while (lastAxis < 8 && SameDrive((byte)(lastAxis + 1)))
                        lastAxis++;
                }
                // Selecting a single-axis layout does not remove other axes
                // described by a supported multi-axis factory declaration.
                var checkExtraModes = !factory && (flags & 255) != 0x66
                    && (LogicalValue(objects[0x1000].SubObjects[slot].DefaultValue, null, id) & 0x00FF0FFFu) == 0x00660192
                    && SupportsVersion(402, true, true);
                pdo.Drive(flags, Read, factory, checkExtraModes, lastAxis, OtherDevice, node == null ? null : ReportOverride);

                uint? DeviceType(byte key) => objects[0x1000].SubObjects.TryGetValue(key, out var other)
                    ? LogicalValue(other.DefaultValue,
                        defaults && !string.IsNullOrWhiteSpace(other.DefaultValue) ? null : other.ParameterValue, id) : 1;
                bool SameDrive(byte key) => (DeviceType(key) & 0x00FF0FFFu) == (word & 0x00FF0FFFu);
                bool OtherDevice(byte key) => DeviceType(key) != 1;

                void ReportOverride(ushort index, byte key, string message)
                {
                    if (reported.Add((index, key, message)))
                        Add(index, key, FdProfile, message);
                }
                return;
            }

            CheckDeclarations();
            if (profile == 408)
            {
                pdo.Hydraulic(flags, Read, factory, fd.DeviceClass?.Trim() == "modular");
                return;
            }

            if (profile == 410)
            {
                if (!Cia410Requirements.ValidDeviceType(flags, true))
                    Report(0x1000, slot, FdProfile, "Invalid CiA 410-F device type or reserved class or mapping bits.");
                else
                    pdo.Inclinometer(flags, factory, message =>
                        Report(0x1000, slot, FdProfileUnsupported, message, ValidationSeverity.Warning));
                // CiA 410-B Tables 3, 8, 19, 30 and 41 also apply to optional axes.
                foreach (var index in new[] { 0x6000, 0x6011, 0x6021, 0x6111, 0x6121 })
                    if (Read(index) is { } number && Cia410Profile.Problem(index, number) is { } issue)
                        Report((ushort)(index + offset), null, FdProfile, "CiA 410-B " + issue.Message);
                foreach (var required in Cia410Requirements.RequiredObjects(flags, true, Has))
                {
                    var address = (ushort)(required + offset);
                    if (!objects.ContainsKey(address))
                        Report(address, null, FdProfile, "Missing required CiA 410-F inclinometer object.");
                }
                return;
            }

            var type = flags & 255;
            var caps = Read(0x650E);
            if (!Cia406Requirements.ValidDeviceType(flags, true))
                Report(0x1000, slot, FdProfile, "Invalid CiA 406-F device type or reserved capability bits.");
            else
                pdo.Encoder(flags, factory);
            if (caps is { } value)
            {
                if (Cia406Profile.Problem(0x650E, value, type is >= 1 and <= 5 or 11) is { } problem)
                    Report((ushort)(0x650E + offset), null, FdProfile, problem.Message);
                if ((value & 32) != 0 || type == 11 && (value & 8) == 0)
                    Report((ushort)(0x650E + offset), null, FdProfile, "Inconsistent CiA 406-F encoder capabilities.");
            }
            foreach (var required in Cia406Requirements.RequiredObjects(type, caps, true, Has, Read))
            {
                var address = (ushort)(required + offset);
                if (!objects.ContainsKey(address))
                    Report(address, null, FdProfile, "Missing required CiA 406-F encoder object.");
            }

            bool Has(int index) => objects.ContainsKey((ushort)(index + offset));
            uint? Read(int index) => objects.TryGetValue((ushort)(index + offset), out var item)
                ? LogicalValue(item.DefaultValue, defaults ? null : item.ParameterValue, id) : null;

            void Report(ushort index, byte? sub, string code, string message, ValidationSeverity severity = ValidationSeverity.Error)
            {
                if (reported.Add((index, sub, message)))
                    Add(index, sub, code, defaults ? "Factory default. " + message : message, severity);
            }
        }

        void Pdo(ushort index, CanOpenObject obj)
        {
            var mapping = (index & 0x200) != 0;
            if (!objects.ContainsKey((ushort)(index ^ 0x200)))
                Add(index, null, FdPdoPair, "A PDO requires both a communication and a mapping record.");
            if (obj.ObjectType != 9 || obj.DataType != (mapping ? 0x21 : 0x20))
                Add(index, null, FdPdoPair, "Unexpected PDO record type.");
            foreach (var (key, entry) in obj.SubObjects)
            {
                if (key == 0xFF)
                    continue;
                var expected = key == 0 ? CanOpenDataType.Unsigned8
                    : mapping || key == 1 ? CanOpenDataType.Unsigned32
                    : key is 3 or 5 ? CanOpenDataType.Unsigned16
                    : CanOpenDataType.Unsigned8;
                if (entry.DataType != expected)
                    Add(index, key, FdType, "Expected " + CanOpenDataType.GetName(expected) + " for this PDO entry.");
            }
            if (mapping)
            {
                foreach (var key in obj.SubObjects.Keys)
                    if (key is > 0x40 and < 0xFF)
                        Add(index, key, FdReserved, "PDO mapping entries end at 40h.");

                var layout = CanOpenFdPdoLayout.Read(dictionary, index, node != null);
                var firstReported = layout.InvalidEntry == 1;
                if (layout.Problem != null)
                    Add(index, layout.InvalidEntry, FdMapping, layout.Problem);
                if (node != null && info.Granularity == 0 && Entry(obj, 0) is uint active)
                {
                    // Only compare declared defaults, including the count. Inactive slots do not remap a PDO.
                    foreach (var (slot, item) in obj.SubObjects)
                        if (slot <= 64 && slot <= active && Value(null, item.ParameterValue) is uint actual &&
                            Value(item.DefaultValue, null) is uint original && actual != original)
                            Add(index, slot, FdMapping, "A granularity of zero forbids PDO remapping.");
                }
                if (node != null && obj.SubObjects.TryGetValue(0, out var zero) && zero.DefaultValue != null
                    && obj.SubObjects.Values.Any(s => s.ParameterValue != null))
                {
                    var factory = CanOpenFdPdoLayout.Read(dictionary, index, false);
                    firstReported |= factory.InvalidEntry == 1;
                    if (factory.Problem != null && (factory.Problem != layout.Problem || factory.InvalidEntry != layout.InvalidEntry))
                        Add(index, factory.InvalidEntry, FdMapping, "Default mapping. " + factory.Problem);
                }
                if (!firstReported && !obj.SubObjects.ContainsKey(1))
                    Add(index, 1, FdMandatory, "Missing first PDO mapping entry.");
                return;
            }

            var receive = index < 0x1800;
            Highest(index, obj, 2, receive ? 5 : 6);
            for (byte key = 0; key <= 2; key++)
                if (!obj.SubObjects.ContainsKey(key))
                    Add(index, key, FdPdoParameter, "Missing mandatory PDO communication entry.");
            foreach (var key in obj.SubObjects.Keys)
                if (key == 4 || key != 0xFF && key > (receive ? 5 : 6))
                    Add(index, key, FdPdoParameter, "Reserved communication entry for this PDO direction.");
            List<uint> Values(byte key)
            {
                var values = new List<uint>(2);
                var current = Entry(obj, key);
                if (current.HasValue)
                    values.Add(current.Value);
                if (node != null && obj.SubObjects.TryGetValue(key, out var sub)
                    && CanOpenFdPdoLayout.Number(sub.DefaultValue) is { } initial && initial != current)
                    values.Add(initial);
                return values;
            }

            if (obj.SubObjects.TryGetValue(1, out var identifier))
            {
                var factory = CanOpenFdPdoLayout.Number(identifier.DefaultValue);
                var configured = node == null ? null : CanOpenFdPdoLayout.Number(identifier.ParameterValue);
                if (factory is { } initial && CobProblem(initial, receive) is { } reason)
                    Add(index, 1, FdPdoParameter, (configured == initial ? "Default and configured value. " : "Default value. ") + reason);
                if (configured is { } actual && actual != factory && CobProblem(actual, receive) is { } problem)
                    Add(index, 1, FdPdoParameter, "Configured value. " + problem);
            }
            if (Values(2).Any(t => t is >= 0xF1 and <= 0xFD or > 0xFF))
                Add(index, 2, FdPdoParameter, "Expected an 8-bit PDO transmission type outside the reserved range F1h–FDh.");
            if (!receive && Values(6).Any(t => t > 240))
                Add(index, 6, FdPdoParameter, "TPDO SYNC start must be 0 to 240.");
        }

        static bool Restricted(uint id) =>
            id is <= 0x7F or >= 0x101 and <= 0x180 or >= 0x581 and <= 0x5FF
                or >= 0x601 and <= 0x67F or >= 0x6E0 and <= 0x6FF or >= 0x701 and <= 0x7FF;

        static string? CobProblem(uint cob, bool receive)
        {
            // CiA 1301 Tables 213 and 223 ignore bit 30 for RPDOs and require zero for TPDOs.
            var extended = (cob & 0x20000000) != 0;
            var id = cob & 0x1FFFFFFF;
            // A disabled PDO uses no identifier, but the frame format still has to be valid.
            string? reason = null;
            if (!receive && (cob & 0x40000000) != 0)
                reason = "TPDO COB-ID bit 30 is reserved and must be zero (CiA 1301 v1.1.0, Table 223).";
            if (!extended && id > 0x7FF)
                Append("PDO COB-ID exceeds the selected 11-bit frame format.");
            if ((cob & 0x80000000) == 0 && Restricted(id))
                Append("Restricted CAN-ID for an enabled PDO (CiA 1301 v1.1.0, Table 51).");
            return reason;

            void Append(string detail) => reason = reason == null ? detail : reason + " " + detail;
        }

        void Add(ushort index, byte? sub, string code, string message, ValidationSeverity severity = ValidationSeverity.Error)
            => issues.Add(new("0x" + index.ToString("X4", CultureInfo.InvariantCulture)
                + (sub.HasValue ? ":" + sub.Value.ToString("X2", CultureInfo.InvariantCulture) : ""), message, code, severity));
    }
}
