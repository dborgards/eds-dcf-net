namespace EdsDcfNet.Mcp;

using System.Globalization;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;
using EdsDcfNet.Utilities;

/// <summary>
/// Decodes the PDO communication (0x1400/0x1800) and mapping (0x1600/0x1A00) parameter objects
/// of CiA 301 into a readable description.
/// </summary>
internal static class PdoExplainer
{
    private const int MaxPdos = 512;
    private const int MaxFrameBits = 64;

    public static IEnumerable<PdoInfo> Explain(ObjectDictionary od, bool transmit, byte? nodeId, bool fd = false, bool configured = false)
    {
        var communicationBase = transmit ? 0x1800 : 0x1400;
        var mappingBase = transmit ? 0x1A00 : 0x1600;
        var prefix = transmit ? "TPDO" : "RPDO";

        for (var n = 0; n < MaxPdos; n++)
        {
            od.Objects.TryGetValue((ushort)(communicationBase + n), out var communication);
            od.Objects.TryGetValue((ushort)(mappingBase + n), out var mapping);
            if (communication is null && mapping is null)
            {
                continue;
            }

            yield return Describe(od, prefix + (n + 1).ToString(CultureInfo.InvariantCulture), transmit, communication, mapping, nodeId, fd, configured);
        }
    }

    private static PdoInfo Describe(
        ObjectDictionary od, string name, bool transmit, CanOpenObject? communication, CanOpenObject? mapping, byte? nodeId, bool fd, bool configured)
    {
        var notes = new List<string>();
        string? cobIdText = null, canId = null, transmission = null, inhibit = null, timer = null;
        bool? enabled = null;

        if (communication is null)
        {
            notes.Add("No communication parameter object; the mapping cannot be used on its own.");
        }
        else
        {
            cobIdText = Value(communication, 1);
            if (cobIdText is null)
            {
                notes.Add("COB-ID (sub-index 01) has no value.");
            }
            else if (TryInteger(cobIdText, nodeId, out var cobId, out var problem))
            {
                enabled = (cobId & 0x80000000u) == 0;
                var extended = (cobId & 0x20000000u) != 0;
                var id = extended ? cobId & 0x1FFFFFFFu : cobId & 0x7FFu;
                canId = "0x" + id.ToString(extended ? "X8" : "X3", CultureInfo.InvariantCulture) + (extended ? " (29-bit)" : " (11-bit)");
                if (enabled == false)
                {
                    notes.Add("Bit 31 of the COB-ID is set: the PDO is disabled (not valid).");
                }

                if (!extended && (cobId & 0x1FFFF800u) != 0)
                {
                    notes.Add("COB-ID has bits 11..28 set without the 29-bit frame flag (bit 29).");
                }
            }
            else
            {
                notes.Add(problem);
            }

            var type = Value(communication, 2);
            if (type is not null)
            {
                transmission = TryInteger(type, nodeId, out var t, out _) ? type + " = " + TransmissionType(t, transmit, fd) : type;
            }

            var inhibitText = Value(communication, 3);
            if (inhibitText is not null && TryInteger(inhibitText, nodeId, out var inhibitValue, out _))
            {
                inhibit = inhibitText + " = " + (inhibitValue == 0
                    ? "no inhibit time"
                    : (inhibitValue / 10.0).ToString("0.#", CultureInfo.InvariantCulture) + " ms minimum between two transmissions");
            }

            var timerText = Value(communication, 5);
            if (timerText is not null && TryInteger(timerText, nodeId, out var timerValue, out _))
            {
                timer = timerText + " = " + (timerValue == 0
                    ? "no event timer"
                    : timerValue.ToString(CultureInfo.InvariantCulture) + " ms");
            }
        }

        var entries = new List<PdoEntry>();
        var bits = 0;
        if (mapping is null)
        {
            notes.Add("No mapping parameter object.");
        }
        else if (fd)
        {
            var layout = CanOpenFdPdoLayout.Read(od, mapping.Index, configured);
            if (layout.Problem != null)
                notes.Add(layout.Problem);
            else if (layout.FrameBytes == 0)
                notes.Add("Mapping disabled.");
            foreach (var e in layout.Entries)
            {
                od.Objects.TryGetValue(e.Index, out var target);
                var targetName = target?.SubObjects.TryGetValue(e.SubIndex, out var sub) == true
                    ? sub.ParameterName : target?.ParameterName ?? "dummy";
                // The layout emits entries only after reading a valid numeric mapping value.
                entries.Add(new(Value(mapping, e.MappingSubIndex)!, Hex.Address(e.Index, e.SubIndex),
                    targetName, CanOpenDataType.GetName(e.DataType), e.StartBit, e.BitLength));
                bits += e.BitLength;
            }
        }
        else
        {
            bits = DescribeMapping(od, mapping, nodeId, transmit, entries, notes);
        }

        return new PdoInfo(
            name,
            transmit ? "transmit" : "receive",
            communication is null ? null : Hex.Index(communication.Index),
            mapping is null ? null : Hex.Index(mapping.Index),
            cobIdText,
            canId,
            enabled,
            transmission,
            inhibit,
            timer,
            entries,
            bits,
            notes);
    }

    private static int DescribeMapping(
        ObjectDictionary od, CanOpenObject mapping, byte? nodeId, bool transmit, List<PdoEntry> entries, List<string> notes)
    {
        int count;
        var countText = Value(mapping, 0);
        if (countText is not null && TryInteger(countText, nodeId, out var declared, out _) && declared <= 0x40)
        {
            count = (int)declared;
        }
        else
        {
            count = mapping.SubObjects.Keys.Where(k => k is > 0 and <= 0x40).DefaultIfEmpty((byte)0).Max();
            notes.Add(string.Format(CultureInfo.InvariantCulture,
                "{0} {1}; the {2} defined mapping entries are listed instead.",
                Hex.Address(mapping.Index, 0),
                countText is null ? "has no value" : "('" + countText + "') is not a valid count 0..64",
                count));
        }

        if (count == 0)
        {
            notes.Add("Mapping is empty (sub-index 00 is 0): the PDO carries no data.");
            return 0;
        }

        var offset = 0;
        for (var i = 1; i <= count; i++)
        {
            var raw = Value(mapping, (byte)i);
            if (raw is null)
            {
                notes.Add(string.Format(CultureInfo.InvariantCulture,
                    "Mapping entry {0} has no value in the file{1}.",
                    Hex.Address(mapping.Index, (byte)i),
                    mapping.CompactSubObj.GetValueOrDefault() > 0 ? " (CompactSubObj: the entries are defined by the device at run time)" : string.Empty));
                continue;
            }

            if (!TryInteger(raw, nodeId, out var value, out var problem))
            {
                notes.Add(Hex.Address(mapping.Index, (byte)i) + ": " + problem);
                continue;
            }

            var index = (ushort)(value >> 16);
            var sub = (byte)(value >> 8);
            var length = (int)(value & 0xFF);
            var target = Hex.Address(index, sub);
            string? targetName;
            string? dataType;

            // Dummy entries name a standard data type (0x0001..0x001F), like PDO001 of the INI validator.
            if (index is >= 0x0001 and < 0x0020 && CanOpenDataType.IsStandardType(index))
            {
                dataType = CanOpenDataType.GetName(index)!;
                targetName = "dummy entry (" + dataType + ")";
                if (sub != 0)
                {
                    notes.Add(target + ": a dummy entry must use sub-index 00.");
                }

                if (CanOpenDataType.TryGetBitLength(index) is { } dummyBits && dummyBits != length)
                {
                    notes.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: dummy entry of {1} is {2} bits, but the mapping says {3} bits.",
                        target, dataType, dummyBits, length));
                }
                if (transmit)
                {
                    notes.Add(target + ": dummy entry in a transmit PDO.");
                }

                if (!od.DummyUsage.TryGetValue(index, out var allowed) || !allowed)
                {
                    notes.Add(target + ": dummy mapping of " + Hex.Index(index) + " is not declared in [DummyUsage].");
                }
            }
            else
            {
                (targetName, dataType) = CheckTarget(od, index, sub, length, transmit, notes);
            }

            entries.Add(new PdoEntry(raw, target, targetName, dataType, offset, length));
            offset += length;
        }

        if (offset > MaxFrameBits)
        {
            notes.Add(string.Format(CultureInfo.InvariantCulture,
                "The mapping needs {0} bits, more than the {1} bits of a classic CAN frame.", offset, MaxFrameBits));
        }

        return offset;
    }

    private static (string? Name, string? DataType) CheckTarget(
        ObjectDictionary od, ushort index, byte sub, int length, bool transmit, List<string> notes)
    {
        var target = Hex.Address(index, sub);
        if (!od.Objects.TryGetValue(index, out var obj))
        {
            notes.Add(target + ": the mapped object is not defined in this file.");
            return (null, null);
        }

        string name;
        ushort? type;
        PdoMappingMode mode;
        AccessType access;
        if (obj.SubObjects.Count == 0 && sub == 0)
        {
            (name, type, mode, access) = (obj.ParameterName, obj.DataType, obj.PdoMappingMode, obj.AccessType);
        }
        else if (obj.SubObjects.TryGetValue(sub, out var subObject))
        {
            (name, type, mode, access) = (obj.ParameterName + " / " + subObject.ParameterName, subObject.DataType, subObject.PdoMappingMode, subObject.AccessType);
        }
        else
        {
            notes.Add(target + ": the mapped sub-index is not defined in this file.");
            return (obj.ParameterName, null);
        }

        if (mode == PdoMappingMode.No)
        {
            notes.Add(target + " (" + name + ") is not PDO-mappable (PDOMapping=0).");
        }
        else if (mode == PdoMappingMode.Tpdo && !transmit)
        {
            notes.Add(target + " (" + name + ") may only be mapped into a transmit PDO (PDOmapping=TPDO).");
        }
        else if (mode == PdoMappingMode.Rpdo && transmit)
        {
            notes.Add(target + " (" + name + ") may only be mapped into a receive PDO (PDOmapping=RPDO).");
        }

        // Same direction rules as PDO002 of the INI validator: rww is process output (RPDO only),
        // rwr is process input (TPDO only).
        if (transmit && access is AccessType.WriteOnly)
        {
            notes.Add(target + " (" + name + ") is write-only but mapped into a transmit PDO.");
        }
        else if (transmit && access is AccessType.ReadWriteOutput)
        {
            notes.Add(target + " (" + name + ") is rww (process output) but mapped into a transmit PDO.");
        }
        else if (!transmit && access is AccessType.ReadOnly or AccessType.Constant)
        {
            notes.Add(target + " (" + name + ") is read-only but mapped into a receive PDO.");
        }
        else if (!transmit && access is AccessType.ReadWriteInput)
        {
            notes.Add(target + " (" + name + ") is rwr (process input) but mapped into a receive PDO.");
        }

        if (type is { } t && CanOpenDataType.TryGetBitLength(t) is { } expected && expected != length)
        {
            notes.Add(string.Format(CultureInfo.InvariantCulture,
                "{0} ({1}) is {2} with {3} bits, but the mapping says {4} bits.",
                target, name, CanOpenDataType.GetName(t), expected, length));
        }

        return (name, Hex.DataType(type));
    }

    // CiA 301: for an RPDO every type 0..240 means "apply the received data at the next SYNC";
    // only a TPDO distinguishes acyclic (0) from every n-th SYNC (1..240).
    private static string TransmissionType(uint type, bool transmit, bool fd) => type switch
    {
        <= 240 when !transmit => "synchronous (received data takes effect at the next SYNC)",
        0 => "synchronous, acyclic (sent on SYNC after an event)",
        <= 240 => string.Format(CultureInfo.InvariantCulture, "synchronous, cyclic every {0} SYNC", type),
        <= 253 when fd => "reserved",
        <= 251 => "reserved",
        252 => "RTR-only, synchronous",
        253 => "RTR-only, event-driven",
        254 => "event-driven (manufacturer-specific)",
        255 => "event-driven (device profile / application profile specific)",
        _ => "out of range (UNSIGNED8)",
    };

    /// <summary>The configured value of a sub-index, else its default value.</summary>
    private static string? Value(CanOpenObject obj, byte subIndex)
    {
        if (!obj.SubObjects.TryGetValue(subIndex, out var sub))
        {
            return null;
        }

        var value = string.IsNullOrWhiteSpace(sub.ParameterValue) ? sub.DefaultValue : sub.ParameterValue;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool TryInteger(string text, byte? nodeId, out uint value, out string problem)
    {
        problem = string.Empty;
        if (text.Contains("$NODEID", StringComparison.OrdinalIgnoreCase) && nodeId is null)
        {
            value = 0;
            problem = "'" + text + "' depends on the node-ID; pass nodeId to resolve it.";
            return false;
        }

        try
        {
            value = ValueConverter.ParseInteger(text, nodeId);
            return true;
        }
        catch (Exception ex) when (ex is EdsParseException or FormatException or OverflowException or NotSupportedException)
        {
            value = 0;
            problem = "'" + text + "' is not a valid integer: " + ex.Message;
            return false;
        }
    }
}
