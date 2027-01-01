namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using EdsDcfNet.PdoTesting;
using EdsDcfNet.Utilities;
using static ValidationIssueCodes;

/// <summary>File-level consistency checks for CiA 1311-1 Tables 20, 25 and 27.</summary>
internal static class CanOpenFdCapabilities
{
    internal static void Check(DeviceInfo info, CanOpenFdProfile fd, Dictionary<ushort, CanOpenObject> objects,
        bool configured, List<ValidationIssue> issues, CancellationToken token)
    {
        // Table 27 specifies byte steps without an explicit unit for the XML
        // number. Allow both readings up to the Table 219 limit of 64 bits.
        if (info.Granularity > 8 && (info.Granularity > 64 || info.Granularity % 8 != 0))
            issues.Add(new("DeviceInfo.Granularity", "Expected fixed mapping (0), 1–8 bytes or 8–64 bits in byte steps.", FdAttribute));

        var pairs = new HashSet<(byte, byte)>();
        for (var i = 0; i < fd.Bitrates.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var rate = fd.Bitrates[i];
            var path = FormattableString.Invariant($"DeviceInfo.Fd.Bitrates[{i}]");
            if (rate.BaseClock == 0)
                issues.Add(new(path + ".BaseClock", "Expected a positive baseClock.", FdBitrate));
            if (rate.Index is not { Length: 2 } || !HexDigits.IsHexDigitsOnly(rate.Index))
                issues.Add(new(path + ".Index", "Expected two hexadecimal bitratesIndex digits.", FdBitrate));
            else if (!pairs.Add((Convert.ToByte(rate.Index, 16), rate.BaseClock)))
                issues.Add(new(path, "Duplicate bitratesIndex and baseClock combination.", FdBitrate));
        }

        // Annex C.5 allows profile overrides and does not specify other clocks.
        if (fd.Bitrates.Count > 0 && fd.Bitrates.All(b => b.BaseClock == 40) &&
            objects.TryGetValue(0x1030, out var versions) && Fixed(versions, 1, 0x51500110) &&
            objects.TryGetValue(0x1000, out var devices) && Fixed(devices, 0, 1) && Fixed(devices, 1, 0))
        {
            foreach (var label in new[] { "21", "22", "30", "31" })
                if (!pairs.Contains((Convert.ToByte(label, 16), 40)))
                    issues.Add(new("DeviceInfo.Fd.Bitrates", "Missing unprofiled 40 MHz bitrate pair " + label +
                        " (CiA 1301 v1.1.0, Table C.3).", FdBitrate));
        }

        bool Fixed(CanOpenObject record, byte key, uint expected)
        {
            if (!record.SubObjects.TryGetValue(key, out var entry))
                return false;
            var actual = configured ? entry.ParameterValue : null;
            if (string.IsNullOrWhiteSpace(entry.DefaultValue))
                return CanOpenFdPdoLayout.Number(actual) == expected;
            return CanOpenFdPdoLayout.Number(entry.DefaultValue) == expected &&
                (string.IsNullOrWhiteSpace(actual) || CanOpenFdPdoLayout.Number(actual) == expected);
        }

        // Sort by start but retain the input position for diagnostics. Compare with
        // the furthest endpoint so nested intervals cannot hide another overlap.
        var order = new (ushort Start, int Position)[fd.Channels.Count];
        for (var i = 0; i < order.Length; i++)
            order[i] = (fd.Channels[i].StartIndex, i);
        Array.Sort(order);
        var last = -1;
        foreach (var (_, i) in order)
        {
            token.ThrowIfCancellationRequested();
            var c = fd.Channels[i];
            var path = FormattableString.Invariant($"DeviceInfo.Fd.Channels[{i}]");
            if (c.Access.Usdo == null || c.Access.Pdo == null)
                issues.Add(new(path + ".Access", "Declare accessUSDO and accessPDO (CiA 1311-1 Table 20).", FdChannel));
            if (c.StartIndex < 0xA000 || c.EndIndex > 0xAFFF || c.EndIndex < c.StartIndex)
            {
                issues.Add(new(path, "Expected an ordered network variable range within A000h–AFFFh.", FdChannel));
                continue;
            }
            // Table 20 refers to objects. CiA 302-4 §§3.1 and 3.2.6 count
            // variables packed into 01h–FEh. Bound the more permissive case.
            var capacity = (c.EndIndex - c.StartIndex + 1) * 254;
            if (c.MaxNumber == 0 || c.MaxNumber > capacity)
                issues.Add(new(path + ".MaxNumber", FormattableString.Invariant(
                    $"Channel capacity must be in 1..{capacity} (up to 254 variables per index)."), FdChannel));
            if (c.StartIndex <= last)
                issues.Add(new(path, "Overlapping network variable channel index ranges.", FdChannel));
            last = Math.Max(last, (int)c.EndIndex);
        }
    }
}
