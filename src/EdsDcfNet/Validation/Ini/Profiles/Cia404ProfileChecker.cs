namespace EdsDcfNet.Validation;

using static ProfileCheckContext;

/// <summary>Measuring devices and closed-loop controllers, CiA 404-1 §§5, 8, 9 and 404-2 §4.</summary>
internal sealed class Cia404ProfileChecker(ProfileCheckContext context)
{
    private const ushort Profile = 404;
    private readonly ProfileObjectChecks _checks = new(context, "CiA 404");
    private static readonly int[] Controller = { 0x6406, 0x6407, 0x6410, 0x6415, 0x6420, 0x6421, 0x6422, 0x6423, 0x6425, 0x6427 };

    internal void Check(uint? functions, int offset, RawSection? source)
    {
        context.Token.ThrowIfCancellationRequested();
        // A standalone 404 uses the whole 6000h..9FFFh range. Never read a neighbouring
        // logical device as an alternative numeric representation of this one.
        var multiple = source is not null && source.Name != "1000";
        if (functions is { } flags)
        {
            if ((flags & 0x7800) != 0 || ((flags >> 7) & 15) > 2)
                context.Add("PRF003.cia404-reserved-functions", source, context.ValueKey(source), "CiA 404 device type uses reserved bits or a reserved specific function.");
            if ((flags & 0x7F) == 0)
                context.Add("PRF003.cia404-no-function", source, context.ValueKey(source), "CiA 404 declares no function block.");
            if ((flags & 1) != 0)
                Require(0x6000);
            if ((flags & 0x10) != 0)
            {
                for (var index = 0x6400; index <= 0x6403; index++)
                    RequireTyped(index);
                foreach (var index in Controller)
                    Require(index);
            }
            if ((flags & 0x20) != 0)
            {
                RequireTyped(0x6500);
                RequireTyped(0x650A);
                Require(0x6600);
            }
        }

        var last = multiple ? 0x67FD + offset : 0x9FFF;
        if (context.IsDescribing)
            Allow(functions, offset, last);
        foreach (var (index, section) in context.Objects(0x6000 + offset, last))
            CheckObject(index - offset, offset, section, functions);

        var factory = source is null ? null : FactoryFunctions(source, functions);
        Cia404PdoMappings.Check(context, offset, multiple, factory);

        void Require(int index) => context.Require(Profile, index + offset, source);

        void RequireTyped(int index)
        {
            if (multiple)
            {
                Require(index);
                return;
            }
            var banks = new[] { (ushort)index, (ushort)(index + 0x1000), (ushort)(index + 0x2000), (ushort)(index + 0x3000) };
            if (context.RequireOneOf(Profile, banks))
                return;
            context.Add("PRF001.cia404-representation-missing", source, null, "CiA 404 requires one representation of x" + Hex(index & 0xFFF)
                + "h (" + Hex(index) + "h, " + Hex(index + 0x1000) + "h, " + Hex(index + 0x2000) + "h or " + Hex(index + 0x3000) + "h).");
        }
    }

    // An object the file has is described even when the device type does not declare its function.
    private void Allow(uint? functions, int offset, int last)
    {
        for (var index = 0x6000; index + offset <= last; index++)
        {
            context.Token.ThrowIfCancellationRequested();
            if (Cia404Profile.Entry(index) is null)
                continue;
            var undeclared = functions is { } flags && (IsOtherEuromap(index, flags) || IsFunctionClear(index, flags));
            if (!undeclared || context.Document.Get(Hex(index + offset)) is not null)
                context.Allow(Profile, index + offset);
        }
    }

    private static bool IsOtherEuromap(int index, uint flags)
    {
        var specific = (flags >> 7) & 15;
        var euromap = index is 0x611E or 0x6152 or 0x6162 or >= 0x61E0 and <= 0x61E4 or 0x660C
            or 0x6622 or 0x6623 or 0x6630 or 0x6E00 || (index & 0xFFF) is 0x60A or 0x60B;
        return euromap && (specific is not (1 or 2) || index == 0x6E00 && specific != 2);
    }

    // The legacy edition defines device objects without a device FB bit.
    private static bool IsFunctionClear(int index, uint flags)
    {
        var family = (index >> 8) & 15;
        var block = family == 6 ? 5 : family;
        return block <= 5 && (flags & (1u << block)) == 0;
    }

    private void CheckObject(int index, int offset, RawSection section, uint? functions)
    {
        var family = (index >> 8) & 15;
        if (Cia404Profile.Entry(index) is not { } entry)
        {
            if (index is 0x6113 or 0x6416 || family is >= 6 and <= 14 && index is not (0x67FE or 0x67FF))
                context.Add("PRF002.reserved-index", section, null, "CiA 404 reserves object index " + section.Name + "h.");
            return;
        }
        context.CheckListing(index + offset, section);
        if (functions is { } flags)
        {
            if (IsOtherEuromap(index, flags))
                context.Add("PRF003.cia404-euromap-selector", section, null, "CiA 404-2 object disagrees with the EUROMAP selector in the device type.");
            if (IsFunctionClear(index, flags))
                context.Add("PRF003.cia404-function-clear", section, null, "CiA 404 object is present but its function block bit is clear.");
        }
        if (index is 0x61E0 or 0x6602 or 0x6603 or 0x6610 or 0x6622 or 0x6623 or 0x6630 or 0x6E00 or 0x6F60)
        {
            _checks.Value(section, entry);
            _checks.Values(section, value => Cia404Profile.Problem(index, value));
            return;
        }
        var pdoCheck = index is 0x6F30 or 0x6F31;
        _checks.Array(section, entry, pdoCheck ? 16 : index == 0x61E2 ? 128 : 199, pdoCheck ? 0 : 1,
            value => Cia404Profile.Problem(index, value), requireFirst: Cia404Profile.Canonical(index) != 0x6507,
            allowCountMapping: index == 0x660C, signedWord: index is >= 0x6410 and <= 0x6414);
    }

    internal void CheckNode()
    {
        if (context.Document.Get("1001") is { } errors)
            _checks.Values(errors, value => (value & 0x20) != 0 ? new("PRF003.cia404-error-register", "reserves error register bit 5.") : null);
        context.Allow(Profile, 0x1029);
        if (context.Document.Get("1029") is { } behaviour)
        {
            context.CheckListing(0x1029, behaviour);
            _checks.Array(behaviour, new(5, "rw", false, "0"), 7,
                problem: value => value > 2 ? new("PRF003.cia404-error-behaviour", "error behaviour must be in 0..2.") : null);
        }
    }
}
