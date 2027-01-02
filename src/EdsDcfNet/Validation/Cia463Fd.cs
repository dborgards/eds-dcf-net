namespace EdsDcfNet.Validation;

using EdsDcfNet.Models;
using static CanOpenDataType;
using static CanOpenObjectType;
using static EdsDcfNet.Models.ProcessDataAccess;
using static EdsDcfNet.Models.UsdoAccess;

/// <summary>CiA 463-B and 463-F 1.0, clauses 7–8. File declarations only.</summary>
internal static class Cia463Fd
{
    private sealed record Rights(UsdoAccess Service, ProcessDataAccess Direction, string Text);
    private static readonly Rights Read = new(ReadOnly, ProcessDataAccess.None, "ro/no/no");
    private static readonly Rights Write = new(ReadWrite, ProcessDataAccess.None, "rw/no/no");
    private static readonly Rights Command = new(WriteOnly, ProcessDataAccess.None, "wo/no/no");
    private static readonly Rights Input = new(ReadOnly, Transmit, "ro/t/(tx or no)");
    private static readonly Rights Output = new(WriteOnly, Receive, "wo/r/(rx or no)");
    private static readonly Rights Setting = new(ReadWrite, Receive, "rw/r/(rx or no)");
    private static readonly Rights DeviceId = new(ReadWrite, Transmit, "rw/t/(tx or no)");

    // Share member types between the DEFSTRUCT values (B Tables 4–10) and the
    // corresponding application elements. Access below is for the latter only.
    private sealed record Layout(byte Minimum, byte Maximum, Func<byte, (ushort Type, Rights Access)> Member);
    private static readonly Layout Information = new(11, 12, sub => sub switch
    {
        3 => (Unsigned8, Read),
        4 => (Unsigned16, Input),
        5 => (Unsigned32, DeviceId),
        6 => (VisibleString, Read),
        10 or 12 => (Unsigned8, Setting),
        _ => (Unsigned8, Input)
    });
    private static readonly Layout Diagnostics = new(13, 69, sub => sub switch
    {
        <= 4 => (Unsigned8, Input),
        5 => (Unsigned16, Write),
        _ => (Unsigned64, Input)
    });
    private static readonly Layout Configuration = new(9, 9, sub => sub switch
    {
        4 => (Unsigned16, Setting),
        5 => (Unsigned32, Setting),
        6 => (VisibleString, Write),
        9 => (OctetString, Write),
        _ => (Unsigned8, Setting)
    });
    private static readonly Layout Mailbox = new(4, 4, sub => sub switch
    {
        1 => (OctetString, Command),
        2 => (Unsigned8, Input),
        3 => (Unsigned16, Input),
        _ => (OctetString, Read)
    });
    private static readonly Layout Inputs = new(33, 33, _ => (Unsigned8, Input));
    private static readonly Layout Outputs = new(33, 33, _ => (Unsigned8, Output));

    internal static void Check(byte slot, Dictionary<ushort, CanOpenObject> objects,
        Func<string?, string?, uint?> read, Action<ushort, byte?, string> report, CancellationToken token)
    {
        var offset = (slot - 1) * 0x800;
        var types = (slot - 1) * 0x40;
        var block = (ushort)(types + 0x60);
        Scalar(block, DefType, Unsigned32, Read);
        Group(types + 0x80, DefStruct, Unsigned32, Information);
        Group(types + 0x81, DefStruct, Unsigned32, Diagnostics);
        Group(types + 0x82, DefStruct, Unsigned32, Configuration);
        Group(types + 0x83, DefStruct, Unsigned32, Mailbox);

        // B Tables 11–13 give the port number by address. Neither a count in
        // 1000h nor a requirement to populate gaps is specified.
        var ports = new SortedSet<int>();
        foreach (var address in objects.Keys)
        {
            token.ThrowIfCancellationRequested();
            var index = address - offset;
            if (index is < 0x6000 or > 0x64FF)
                continue;
            var function = index & 0xFF0F;
            if (function <= 0x6005 || function is 0x6100 or 0x6400)
                ports.Add(index & 0xF0);
            else
                report(address, null, "Reserved CiA 463 port index.");
        }
        if (ports.Count == 0)
            report(0x1000, slot, "CiA 463 requires at least one IO-Link master port.");

        foreach (var port in ports)
        {
            token.ThrowIfCancellationRequested();
            var start = offset + 0x6000 + port;
            Group(start + 2, Record, types + 0x80, Information);
            Group(start + 3, Record, types + 0x81, Diagnostics);
            Group(start + 0x400, Record, types + 0x82, Configuration);
            // B Table 42 says ARRAY despite the heterogeneous mailbox in Table 43.
            Group(start + 0x100, CanOpenObjectType.Array, types + 0x83, Mailbox);
            // F §8.3.2.6–7 makes both block objects mandatory even on inactive ports.
            Scalar((ushort)(start + 4), Var, block, Input);
            Scalar((ushort)(start + 5), Var, block, Output);

            var link = LinkMode(start + 2) || LinkMode(start + 0x400);
            Group(start, CanOpenObjectType.Array, Unsigned8, Inputs, link);
            Group(start + 1, CanOpenObjectType.Array, Unsigned8, Outputs, link);
        }

        bool LinkMode(int index) => objects.TryGetValue((ushort)index, out var item)
            && item.SubObjects.TryGetValue(1, out var mode) && Value(mode) == 3;

        uint? Value(CanOpenSubObject member) => read(member.DefaultValue, member.ParameterValue);

        void Scalar(ushort index, byte code, ushort type, Rights access)
        {
            if (!objects.TryGetValue(index, out var item))
                report(index, null, "Missing mandatory CiA 463-F data object.");
            else if (item.ObjectType != code || item.DataType.GetValueOrDefault() != type)
                report(index, null, "Unexpected CiA 463-F scalar code or data type.");
            else
            {
                Access(index, null, item.FdAccess, access, code == Var);
                if (code == DefType && read(item.DefaultValue, item.ParameterValue) is uint bits && bits != 384)
                    report(index, null, "IO_LINK_DATA requires 384 bits (48 bytes).");
            }
        }

        void Group(int address, byte code, int type, Layout layout, bool required = true)
        {
            var index = (ushort)address;
            if (!objects.TryGetValue(index, out var item))
            {
                if (required)
                    report(index, null, "Missing mandatory CiA 463 port object or type descriptor.");
                return;
            }
            // The heterogeneous 61n0h fields also fit RECORD under 1301 Table 55.
            var mailboxRecord = code == CanOpenObjectType.Array && layout == Mailbox && item.ObjectType == Record;
            if (item.ObjectType != code && !mailboxRecord || item.DataType.GetValueOrDefault() != type)
            {
                report(index, null, "Unexpected CiA 463 object code or data type.");
                return;
            }

            var descriptor = code == DefStruct;
            var highest = layout.Minimum;
            foreach (var sub in item.SubObjects.Keys)
            {
                token.ThrowIfCancellationRequested();
                if (sub == 0xFF)
                    continue;
                if (sub > layout.Maximum || Reserved(sub))
                    report(index, sub, "Reserved CiA 463 sub-index.");
                else if (sub > highest)
                    highest = sub;
            }
            // A port may use a shorter prefix than the shared type, but cannot
            // declare optional data for which the type provides no description.
            if (code == Record && highest > layout.Minimum &&
                objects.TryGetValue((ushort)type, out var definition) && !definition.SubObjects.ContainsKey(highest))
                report(index, highest, "Missing matching CiA 463 type descriptor member.");

            bool Reserved(byte sub) => layout == Information && sub is >= 7 and <= 9;

            for (byte sub = 0; sub <= highest; sub++)
            {
                token.ThrowIfCancellationRequested();
                if (Reserved(sub))
                    continue;
                if (!item.SubObjects.TryGetValue(sub, out var member))
                {
                    report(index, sub, "Missing CiA 463 data element.");
                    continue;
                }
                var value = Value(member);
                if (sub == 0)
                {
                    var configuration = !descriptor && layout == Configuration;
                    // F Table 12 gives rw even though B Table 38 specifies a constant.
                    Access(index, sub, member.FdAccess, configuration ? Write : Read, false);
                    if (member.DataType != Unsigned8 || value is uint count && count != highest)
                        report(index, sub, FormattableString.Invariant($"Expected UNSIGNED8 highest sub-index {highest}."));
                    continue;
                }
                var (expected, access) = layout.Member(sub);
                if (descriptor)
                {
                    // B Table 6 gives different flags at 06h and 0Dh and omits the rows between them.
                    bool? variable = layout == Diagnostics
                        ? sub switch { <= 6 => false, >= 13 => true, _ => null }
                        : layout == Information || layout == Configuration && sub == 4 || layout == Mailbox && sub == 4;
                    Access(index, sub, member.FdAccess, Read, variable);
                    if (member.DataType != Unsigned32 || value is uint declared && declared != expected)
                        report(index, sub, FormattableString.Invariant($"Expected CiA 463 type descriptor 0x{expected:X4}."));
                    continue;
                }
                Access(index, sub, member.FdAccess, access, true);
                if (member.DataType != expected)
                    report(index, sub, FormattableString.Invariant($"Expected CiA 463 data type 0x{expected:X4}."));
                if (value is not uint number)
                    continue;
                if (layout == Information && sub is 10 or 11 && number > 32)
                    report(index, sub, "IO-Link process data length exceeds 32 octets.");
                if ((layout == Configuration || layout == Information) && sub == 1 && number > 3)
                    report(index, sub, "Reserved IO-Link port mode.");
                if (layout == Configuration && sub is 7 or 8 && number > 2)
                    report(index, sub, "Reserved IO-Link validation or data storage command.");
                if (layout == Diagnostics && sub == 1 && number != highest - 5)
                    report(index, sub, "Diagnostic buffer size must match the declared diagnostic slots.");
                // B Table 25 reserves bits 6–15 of the diagnostic control word.
                if (layout == Diagnostics && sub == 5 && (number & 0xFFC0u) != 0)
                    report(index, sub, "Reserved IO-Link diagnostic control bits.");
                if (sub == 1 && (layout == Inputs && number > 3 || layout == Outputs && (number & ~2u) != 0))
                    report(index, sub, "Reserved IO-Link port qualifier bits.");
            }
        }

        void Access(ushort index, byte? sub, CanOpenFdAccess? actual, Rights expected, bool? variable)
        {
            if (actual is not { Usdo: { } service, Pdo: { } pdo })
                return; // FD_ATTRIBUTE owns missing attributes.
            // F Tables 6–13 constrain the direction if safety mapping is enabled.
            if (service != expected.Service || pdo != expected.Direction ||
                actual.Srdo is { } srdo && srdo != ProcessDataAccess.None && srdo != expected.Direction)
                report(index, sub, $"CiA 463-F expects accessUSDO/accessPDO/accessSRDO {expected.Text}.");
            if (variable is bool required && actual.Modification is bool change && change != required)
                report(index, sub, required ? "Expected modification=true." : "Expected modification=false.");
        }
    }
}
