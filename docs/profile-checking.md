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
16 bits (I/O functions for 401, drive type and mapping variant for 402, capabilities and
parameter resolution for 408).
DCF uses `ParameterValue` when available, otherwise `DefaultValue`. An additional-information
value of `FFFFh` (also legacy `0FFFh` for 402) selects the logical-device type objects `67FFh` through `9FFFh`, applying
`0800h` per slot to profile objects. Missing, malformed and non-contiguous descriptions are
reported, not silently treated as a successful profile check.

| Rule | Default | Meaning |
| --- | --- | --- |
| PRF001 | warning | Required profile object or sub-index is missing |
| PRF002 | warning | Reserved index or incorrect type, access, mapping flag, fixed default or object-list placement |
| PRF003 | warning | Conflicting declarations, reserved values or inconsistent channel counts |
| PRF004 | warning | Profile/function selection cannot be resolved, or the selected profile has no implemented rule set |

Warnings allow inspection of existing vendor files without changing the default exit contract.
Use `--warnings-as-errors` or explicit severity overrides to gate profile findings. Exit zero
with warnings, a disabled rule or an unsupported profile is not a conformance claim.

Profile objects belong in `[OptionalObjects]` under the CiA 306 list convention, even where
the profile conditionally requires them. This is distinct from the communication objects
`1000h`, `1001h`, `1018h` in `[MandatoryObjects]`. Existing raw rules continue to check list
counts, duplicate entries and sub-index structure (`SubNumber`/`CompactSubObj`).

## CiA 401 generic I/O

The static EDS tests follow CiA 312-2 **v1.0.0 (2008-04-11)**, referencing CiA 401 v3.0:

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
- Tables 3, 6, 9 and 12 reserve gaps in the generic I/O catalogue from `6000h` through
  `67FDh`. The checker reports reserved function bits and limits the index test to generic
  modules. A joystick or operator interface gets a coverage warning for its additional functions.
- CiA 401-1 **v3.1.0** §§6.2, 8.6 and 8.7 add checks for the error register, SYNC counter,
  input and output error behaviour (`1029h:02h` and `:03h`), analogue interrupt triggers,
  output error modes and the reserved byte in SI units. Node-wide I/O rules apply once on
  homogeneous nodes. Mixed-profile devices can assign different meanings to `1029h`.
  DCF ranges apply to explicit members and numbered entries in `[xxxxValue]`.

CiA 312-2 Table 8 gives `6430h` type UNSIGNED32 alongside signed limits. The checker
follows the listed type and leaves those limits unspecified. The checks cover static
declarations. Electrical behaviour, interrupts on the bus and dynamic tests need a device.

## Factory PDO mappings

A mapping can reference a valid, mappable object of the correct width and still use the
wrong process data. For example, a digital input TPDO that maps polarity instead of the
second input group can pass the generic PDO checks. With `--profiles`, `PRF002` identifies
the offending `DefaultValue` and gives the expected mapping word at `1A00h:02h`.

The profile pass reads the factory count from sub-index 0 and checks only active slots
with explicit factory defaults. A compact template supplies generated members and the
count unless an explicit section overrides it. An omitted default gives no evidence for
that entry. The factory device type supplies the mapping flags when present. DCF
`ParameterValue` and `[xxxxValue]` lists never replace the mapping defaults in this pass.
The generic PDO rules still evaluate the configured mapping independently.

For **CiA 401**, CiA 312-2 Tables 14, 17 and 19 and CiA 401-1 v3.1.0 Tables 2, 8, 12, 16,
20, 24, 28, 32 and 36 define the selected checks. Each declared I/O function with
generic mapping uses the following defaults where the mapping records exist.

| PDO | RPDO target | TPDO target | Active count and order |
| --- | --- | --- | --- |
| 1 | `6200h` | `6000h` | 1–8 byte groups starting at sub-index 1 |
| 2–4 | `6411h` | `6401h` | 1–4 sixteen-bit channels per PDO starting at sub-index 1, 5 or 9 |

CiA 312-2 §5.2.5 treats the communication objects as optional and defines their required
members. For descriptions declaring the PDO counts in `[DeviceInfo]`, CiA 401-1 §6.2 also
requires the corresponding communication records for each declared function. Analogue
PDOs 3 and 4 start at five and nine channels. A nonzero `CompactPDO` allows implicit
records. Present records are checked for structure, access, mapping flags, mandatory
members and declared defaults, including transmission type, inhibit time and event timer.
The first logical device uses the predefined COB-ID bases. Both node-ID formulas and
absolute IDs for nodes 1–127 are accepted. TPDO sub-index 4 is reserved. The newer
definition allows SYNC start at sub-index 6.

Bit 23 exempts manufacturer-specific layouts from the generic defaults. Each logical slot
advances the mapping record by `40h` and the target by `800h`. A generic PDO for an absent
I/O function must start disabled (§6.1). Additional PDOs from number 5 must also start
disabled. Their mapping contents are manufacturer-specific.

For **CiA 408**, see [factory PDO mapping recognition](cia408-profile-checking.md#factory-pdo-mapping-recognition).

## CiA 402 drives

Use `edsdcf-check --profile 402 drive.eds` to select the drive checks explicitly.
The rules target **CiA 402-2 and CiA 402-3 v5.0.0**. Each logical drive requires a
controlword (`6040h`), statusword (`6041h`) and supported drive modes (`6502h`).
The checker validates object-list placement, object and data type and access.
More than one supported mode also requires `6060h` and `6061h`.

### Drive modes and object requirements

The capability mask determines the following requirements, independently of the currently
selected mode (CiA 402-2 §§9.4, 11–18 and the commutation angle definition).

| Capability | Required objects checked |
| --- | --- |
| Profile position | `6064h`, `607Ah`, `6081h`, `6083h` |
| Velocity (vl) | `6042h`–`6044h`, `6046h`, `6048h` |
| Profile velocity | `606Ch`, `6083h`, `60FFh` |
| Torque | `6071h`, `6087h` |
| Homing | `6098h`, `6099h` |
| Interpolated position | `6064h`, `60C2h` |
| Cyclic synchronous position | `6064h`, `607Ah`, `60C2h` |
| Cyclic synchronous velocity | `606Ch`, `60C2h`, `60FFh` |
| Cyclic synchronous torque | `6071h`, `6077h`, `60C2h` |
| Cyclic synchronous torque with commutation angle | `60EAh` |

For example, mode 3 in `6060h` with only bit 0 set in `6502h` gives `PRF003` at
the mode declaration. Tables 54 and 59 assign modes 1–4 and 6–13 to bit number
mode minus one. Modes 14, 15 and 16 use bits 4, 13 and 14 respectively. Mode 5,
modes 17–127 and mask bit 15 are reserved. Zero and negative modes do not identify
a standard capability. The checker compares explicit factory and configured values
of `6060h` and `6061h` separately. A configured mode uses the configured mask if
present, otherwise the factory mask. The factory mask takes precedence for required
objects. Additional-feedback modes have mask checks only.

### PDOs and compatibility

CiA 402-3 §5.2.1 distinguishes frequency converters, servo drives and stepper motors.
For generic layouts, §6.2 defines the first eight RPDO and TPDO mappings. The checker
compares factory counts and active mapping words where declared, including the 64-bit
TPDO 8. The first RPDO and TPDO are required when PDO counts are declared, unless
`CompactPDO` supplies implicit records. Type-specific layouts (bit 22 set) are outside
these mapping checks. Custom defaults declared as generic can produce warnings.

- The checker also validates `603Fh`, `6084h`, `6112h`, `67FEh` and `67FFh` when present.
  `6064h` and `607Ah` are INTEGER32. The 64-bit feedback object is `6112h`. The checker
  does not infer a 64-bit implementation from the mode mask alone.
- §31.1.1 Table 380 marks `67FEh` mandatory, while the object overview lists it as
  optional. The checker validates its reserved byte without forcing a version number.
- Drive commands accept directional `rww`. The capability mask also accepts `const`.
  For delta time at `6048h:02h`, both INTEGER16 (Table 5) and legacy UNSIGNED16 are accepted.

This subset does not test the drive state machine, transitions, timing or physical behaviour.

## CiA 408 core and process objects

The hydraulic device checks target **CiA 408 v2.2.0 (2024-09-12)**. They check device-type fields,
core objects, identity/error behaviour and selected process-value records with conditions
based on declared capabilities, resolution and control mode. See the
[408 coverage and interpretation record](cia408-profile-checking.md) for exact objects,
source clauses, ambiguities and remaining work. `--profile 408` also selects this pass.

Unimplemented profiles report `PRF004` and do not inherit CiA 401 requirements.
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
`ProfileChecker` selects logical devices, separate `Cia401ProfileChecker`, `Cia402ProfileChecker`
and `Cia408ProfileChecker` classes evaluate their rules, and `ProfileCheckContext` shares source
access and diagnostics. No JSON runtime dependency or public
plugin API is needed for the initial suite. Add another versioned profile definition and its
selection branch with independently authored good/bad fixtures, source references and tests.
Keep profile-specific coherence separate from shared attribute checks.

The fixtures under `tests/EdsDcfNet.Tests/Fixtures/Profiles/` are original synthetic examples:
a valid digital-input EDS, the same declaration missing its required input object, a
CiA 402 drive EDS and a CiA 408 valve EDS.
No CiA specification text or vendor file is redistributed.
