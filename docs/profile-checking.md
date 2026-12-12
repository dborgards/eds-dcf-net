# Static device-profile checking

`edsdcf-check --profiles device.eds` adds profile-aware checks to the existing CiA 306/CiA 301
source validation. No CAN adapter or device is needed. The pass is opt-in; existing commands,
model validation and `CanOpenWriteOptions.Validated` retain their existing behaviour.

```sh
edsdcf-check --profiles device.eds
edsdcf-check --profiles --warnings-as-errors --format sarif -o profiles.sarif devices/
edsdcf-check --profile 401 --severity PRF001=error device.dcf
```

`--profile` takes a decimal number in `1..65535` and enables the pass itself. It overrides the
profile number, retaining the declared function bits; a contradictory declaration produces
`PRF003`. With multiple logical devices, the explicit override applies to each described slot.
Use automatic detection for mixed-profile devices. `--no-library` does not disable raw profile
checks. All `PRF` diagnostics participate in severity overrides, quiet mode, JSON and SARIF.

## Selection and diagnostics

Detection reads the low 16 bits of object `1000h`; the selected profile interprets its high
16 bits (I/O functions for 401, capabilities and parameter resolution for 408).
DCF uses `ParameterValue` when available, otherwise `DefaultValue`. An additional-information
value of `FFFFh` selects the logical-device type objects `67FFh` through `9FFFh`, applying
`0800h` per slot to profile objects. Missing, malformed and non-contiguous descriptions are
reported, not silently treated as a successful profile check.

| Rule | Default | Meaning |
| --- | --- | --- |
| PRF001 | warning | Required profile object or array sub-index is missing |
| PRF002 | warning | Known profile object has an incorrect type, access, mapping flag, fixed default or object-list placement |
| PRF003 | warning | Function bits, logical-device identity or related channel counts disagree |
| PRF004 | warning | Profile/function selection cannot be resolved, or the selected profile has no implemented rule set |

Warnings allow inspection of existing vendor files without changing the default exit contract.
Use `--warnings-as-errors` or explicit severity overrides to gate profile findings. Exit zero
with warnings, a disabled rule or an unsupported profile is not a conformance claim.

Profile objects belong in `[OptionalObjects]` under the CiA 306 list convention, even where
the profile conditionally requires them. This is distinct from the communication objects
`1000h`, `1001h`, `1018h` in `[MandatoryObjects]`. Existing raw rules continue to check list
counts, duplicate entries and sub-index structure (`SubNumber`/`CompactSubObj`).

## Initial CiA 401 rule set

The initial numeric baseline is CiA 312-2 **v1.0.0 (2008-04-11)**, referencing CiA 401 v3.0:

- Function bits require the corresponding `6000h`, `6200h`, `6401h`, `6411h` objects.
  Analogue inputs additionally require `6423h` (§5.2.3.2.1/Table 9).
- Declarative definitions cover the digital and analogue object families in Tables 2, 5, 8
  and 11. Check present objects and mandatory sub-indices; absence of optional objects is
  allowed. Expanded and compact arrays use the same attribute rules; generated compact
  entries retain the template's source location, explicit entries take precedence.
- Check object/data type, access type, fixed mapping flags and explicitly declared fixed defaults. Numeric defaults
  are compared semantically, including Boolean spellings and real numbers. Manufacturer-specific
  types/defaults and unspecified defaults are left to the generic validator, not invented.
- Compare counts of related arrays of the same representation as a static coherence warning.
  This is a plausibility check, not a claim that every optional per-channel array must implement
  the same channel set. Review intentional partial-channel descriptions before making it fatal.
- DCF configured values are not compared to profile factory defaults. Profile defaults are
  checked against `DefaultValue`; configured values still undergo the generic value checks.
  An omitted `DefaultValue` is not a mismatch: EDS/DCF permits this optional field to be absent.
  Its absence supplies no evidence of the device's actual factory default. Explicit empty or
  incompatible values are still reported.

This is a **CiA 312-style static pass**, not a complete CiA 312 test implementation. Reserved
profile indices, full communication/PDO-default tables (§5.2.5), physical/device behaviour,
state machines and dynamic/upper tests are not covered by this pass. Existing generic PDO
rules still check mapping validity. CiA 401-1 v3.1.0 is a different edition: this initial pass
does not assert equivalence. In particular, Table 8 gives `6430h` type UNSIGNED32 alongside
signed limits; the checker follows the listed type and does not infer a profile limit rule.
Review such draft/edition differences before interpreting warnings as a device defect.

## CiA 408 core and process objects

The second rule set targets **CiA 408 v2.2.0 (2024-09-12)**. It checks device-type fields,
core objects, identity/error behaviour and selected process-value records with conditions
based on declared capabilities, resolution and control mode. See the
[408 coverage and interpretation record](cia408-profile-checking.md) for exact objects,
source clauses, ambiguities and remaining work. `--profile 408` also selects this pass.

CiA 402 and other unimplemented profiles report `PRF004`; they do not inherit CiA 401 requirements.
XDD/XDC and runtime checks remain outside this pass. The complementary runtime strategy is
[CanKit.Pro #653](https://github.com/dborgards/CanKit.Pro/pull/653).

## Library API and extensions

```csharp
var options = new CanOpenIniValidationOptions
{
    IncludeProfileValidation = true,
    // ProfileNumberOverride = 401, // also enables the pass; normally prefer detection
};
var issues = CanOpenIniValidator.ValidateFile("device.eds", CanOpenIniFormat.Eds, options);
```

The validator retains cancellation and line/section/key diagnostics. The pass reads source
text without modifying the model or file. `Cia401Profile` holds typed declarative constraints;
`ProfileChecker` selects logical devices, separate `Cia401ProfileChecker` and
`Cia408ProfileChecker` classes evaluate their rules, and `ProfileCheckContext` shares source
access and diagnostics. No JSON runtime dependency or public
plugin API is needed for the initial suite. Add another versioned profile definition and its
selection branch with independently authored good/bad fixtures, source references and tests.
Keep profile-specific coherence separate from shared attribute checks.

The fixtures under `tests/EdsDcfNet.Tests/Fixtures/Profiles/` are original synthetic examples:
a valid digital-input EDS, the same declaration missing its required input object, and a
clean CiA 408 valve EDS.
No CiA specification text or vendor file is redistributed.
