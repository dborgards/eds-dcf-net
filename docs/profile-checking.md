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
16 bits (I/O functions for 401, drive type and mapping variant for 402, function blocks and
EUROMAP selection for 404, encoder type and mapping flags for 406, capabilities and parameter
resolution for 408, inclinometer class and mapping flags for 410, pump type
and profile version for 450). CiA 406-F and 410-F also
support an expanded logical-device list in `1000h` as described [below](#cia-406-encoders).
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
- For array counts at sub-index `00h`, the checker accepts `const` (CiA 401-1 v3.1.0
  Tables 39, 89 and 131) and the existing `ro` spelling. The count remains an
  unmapped UNSIGNED8. Each data channel keeps its own access rule.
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
count unless an explicit section overrides it. An active slot without a section or
template is reported as `PRF001`. An omitted default gives no evidence for that entry. The factory device type supplies the mapping flags when present. DCF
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

## CiA 404 measuring devices and controllers

`edsdcf-check --profile 404 measurement.eds` selects the DS404 checks. Automatic detection
uses profile number `0194h`. The generic rules use **CiA 404-1 v2.1.0** §§5, 8 and 9.
**CiA 404-2 v2.0.0** §4 supplies the EUROMAP objects. The checker uses **CiA 404 v1.2.0**
§6.3 for the legacy mapping selected by bit 31. The device type does not identify the edition.

| Declaration | Checks |
| --- | --- |
| `1000h` | Bits 16–22 describe the seven function blocks. The checker flags empty declarations, reserved bits 27–30, reserved specific functions and objects that contradict an I/O, controller or alarm declaration. Older devices can have device-block objects without bit 22. |
| Digital inputs | Bit 16 requires `6000h`. The individual 404-1 object tables leave the analogue input, digital output and analogue output arrays optional. The checker does not impose the older conditional requirements on those arrays. |
| Controller | Bit 20 requires one representation each of `x400h`–`x403h`, plus `6406h`, `6407h`, `6410h`, `6415h`, `6420h`–`6423h`, `6425h` and `6427h`. |
| Alarms | Bit 21 requires `x500h`, `x50Ah` and `6600h`. The same attribute checks repeat for alarms 2–16 at intervals of `10h`. |
| EUROMAP | Bits 23–26 select none (0), EUROMAP 66 (1) or EUROMAP 75 (2). The optional part 2 objects cover sensor and range data, alarm snapshots, grouping and the EUROMAP 75 declaration at `6E00h`. Its code, profile code, version and explicit factory default are checked separately. |
| Communication | On homogeneous nodes, error register bit 5 is reserved and optional `1029h` supports sub-indices 1–7. Declared PDO COB-IDs must start disabled. With bit 31 clear, the checker compares the first five RPDO and four TPDO factory mappings and their timing defaults. |

In an `x` index, 6 selects REAL32, 7 INTEGER16, 8 INTEGER24 and 9 INTEGER32.
For example, `7130h` contains INTEGER16 process values. Fixed indices such as `6150h`
keep their own data types. The checker validates ARRAY or VAR, sub-index zero and the first
required channel, access, prohibited mapping, explicit fixed defaults and selected ranges.
Channel arrays generally allow 1–199 channels. `C8h`–`FEh` are reserved, and `FFh` is optional
type information. The PDO check arrays at `6F30h` and `6F31h` allow 0 to 16 entries.
Sub-index 1 is required if the factory or configured count is positive.
The count limit for `61E2h` follows its explicit `80h` upper bound.

CiA 404-1 Tables 207–217 define `6410h`–`6414h` as `UNSIGNED16` words with a signed
output range of −1000 to +1000. The range check treats `-1001` and `0xFC17` alike.
The declared data type and the validity of the literal are checked separately.

The detailed tables take precedence over the informative summary where their categories
differ. The checker accepts both `ro` and `const` for the channel count. It recognises both
documented counts for TPDO 1 and the multiplexed count 255 at the duplicated `1604h` index.
In a multiple-device description only indices in the current `0800h` slot are checked.
Alternative type banks and mapping targets outside that slot could belong to another device.

## CiA 406 encoders

`edsdcf-check --profile 406 encoder.dcf` selects the DS406 checks. The rules use **CiA 406
v4.1.0** §§7–8, **CiA 406-B v1.1.0** §§5–6 and Annex A, and the CANopen CC and FD mappings
in **CiA 406-C and 406-F v1.1.0** §7 and Annex A.

For classic CANopen, the low word of the device type is `0196h`. Encoder codes 1–5 and
11 are rotary. CiA 406-B §1 and Table A.1 group types 6–9 and the multi-sensor
interface (type 10) under linear encoders. The checker validates PDO and SRDO
selectors and reserved bits. The optional capability word `650Eh`
declares class C1, C2 or C3, resolution and safety support. Without a usable class the
checker applies common and type-specific requirements only.

| Condition | Required objects checked |
| --- | --- |
| All classes | `1010h:01h`, `6000h`, `6004h`, `6500h`–`6502h`. Types 6–10 require `6005h`. Type 10 additionally requires `6020h` and type 11 requires `6008h`. A rotary revolution count of zero requires `6510h`. |
| C2 and C3 | `6002h`, `6003h`, `6504h`, `6506h`–`650Bh`, plus `6001h` on rotary encoders and `6200h` for classic linear and rotary encoders. Nonzero support masks require `6503h` or `6505h`. Speed, acceleration and jerk arrays require their corresponding parameter records. Type 10 also requires `6010h` and all three motion arrays. |
| C3 | Heartbeat, identity members 1–4, `600Ch`, `6503h`, `6505h` and `650Dh`. Additional requirements include linear speed, multi-sensor offsets, rotary `6510h`, type 11 offsets and the high-resolution position and work-area objects when capability bit 3 is set. |

The checker compares alarm and warning bits with their support masks, and `650Bh` with
`1018h:04h`. It validates selected limits, operating bits, motion source selectors, CAM
arrays, work areas, safety sequence pairs and configuration records. The individual
multi-sensor descriptions determine when `6020h` and `650Ch` apply. The sub-index tables
and access annexes establish `6004h` as a scalar and `650Ch` as an array. Signed and
unsigned linear position declarations are accepted where §5.4 and the object tables differ.

CiA 406-C §7.4.1 and 406-F §7.3.1 require TPDO 1 and 2 for every encoder.
The checker also expects TPDO 3 for type 11. It checks records that are present
even in partial descriptions. A nonempty `NrOfTXPDO` enables missing-record checks
unless a positive `CompactPDO` supplies the records implicitly. Thus an explicit
`NrOfTXPDO=0` with no TPDO records produces `PRF001` for `1800h` and `1801h`.
Omitting the count suppresses those missing-record checks for a partial description.
Generic defaults map `6004h:00h` or `6020h:01h`, and TPDO 3 maps 64-bit `6008h`.
The profile pass accepts both the v4.1.0 sub-index 0 and the C/F tables' sub-index 1 for
that last mapping. Generic PDO validation still checks the actual target.

For classic CANopen the checker follows **CiA 406 v4.1.0** for two edition-dependent
rules. Tables 163 and 169 allow both PDO mapping choices for alarms (`6503h`) and
warnings (`6505h`). Tables A.1 and A.3 require the cyclic timer (`6200h`) for linear
and rotary C2 and C3 encoders. Part B Annex A also lists it, although §6.4.20 and
the newer access tables reserve it. For **CANopen FD**, 406-F Table A.1 applies.
The checker does not require the timer and retains the transmit mapping check.

An explicit zero factory support mask in `6504h` or `6506h` produces a `PRF003`
warning (v4.1.0 §§8.7.6 and 8.7.8, 406-B §§6.7.6 and 6.7.8). An omitted default
says nothing about support. In a DCF the configured mask still determines which
diagnostic objects C2 requires, independently of the check on the factory default.

The factory disablement rule applies to **both RPDOs and TPDOs 5–512**
(CiA 406-C §7.4.8 and 406-F §7.3.8). For a single encoder, it starts at
`1404h` and `1804h`. An enabled factory COB-ID there triggers `PRF002.pdo-enabled`.
This rule alone places no constraint on RPDOs 1–4 or TPDOs 1–4. The separate
encoder TPDO communication and mapping checks still apply.

For **CANopen FD**, the profile pass recognises an expanded `1000h` with a count at
sub-index 0 and a 406 or 410 declaration at sub-index 1 (Table 4 of 406-F and 410-F). It
checks up to eight slots with the profile each one declares, including the zero
specific-function field and the prohibition on CANopen Safety.
Other FD profiles in the list produce a coverage warning. This selection does not change
the generic CiA 306 and CiA 301 checks.

On a single classic encoder, explicit generic SRDO defaults at `1381h` and `1382h` are
compared with the position and speed layouts. For a single sensor the checker uses the
high-resolution position layout only for type 11 or when the factory value of `650Eh`
sets bit 3. These static checks cannot establish safety integrity, validate signatures
or test real-time behaviour. **CiA 406-J v1.3.0** §7.4
uses the shared application dictionary. The checker has no J1939 transport selection,
PGN validation or bus-level tests.

## CiA 408 core and process objects

The hydraulic device checks target **CiA 408 v2.2.0 (2024-09-12)**. They check device-type fields,
core objects, identity/error behaviour and selected process-value records with conditions
based on declared capabilities, resolution and control mode. See the
[408 coverage and interpretation record](cia408-profile-checking.md) for exact objects,
source clauses, ambiguities and remaining work. `--profile 408` also selects this pass.

## CiA 410 inclinometers

`edsdcf-check --profile 410 inclinometer.dcf` selects these checks. They follow **CiA 410-B**,
**410-C** and **410-F v1.1.0 (2024-08-20)**. The low word of the device type is `019Ah`. Its high
word declares the class: C1 and C3 measure one axis, C2 and C4 two, with 16-bit values in
C1 and C2 and 32-bit values in C3 and C4.

| Condition | Required objects checked |
| --- | --- |
| All classes | `1005h`, `1010h:01h`, `1018h:01h`–`04h`, `6000h`. CANopen FD also requires `1014h`. |
| C1 and C2 | `6010h` and `6011h`, on C2 also `6020h` and `6021h`. A preset at `6012h` or `6022h` requires the offset next to it. |
| C3 and C4 | `6110h` and `6111h`, on C4 also `6120h` and `6121h`. A preset at `6112h` or `6122h` requires the offset next to it. |
| Declared SRDO selection (classic) | `6200h` with the members the class signs, `63FEh`, `63FFh` and the byte sequences of each axis. A single logical device also requires `1301h`, `1381h`, `13FEh` and `13FFh`. |

The checker validates types, access, mapping permission and fixed defaults of these objects and
of the optional ones when present. The resolution must be 1, 10, 100 or 1000, and operating
parameter bits 2–4 are reserved. TPDO 3 and TPDO 4 are reserved, and PDOs from number 5 must be
disabled by default.

Factory mappings are compared for the default selection and for special mapping 1 (temperature
and 16-bit slopes, C1 and C2) and 2 (32-bit slopes in TPDO 1, C3 and C4). Other combinations
and manufacturer-specific mappings stay open. The default SRDO 1 mapping at `1381h` alternates
plain and inverted bytes. COB-IDs of the SRDO are not checked because they are
manufacturer-specific above node-ID 40h.

The documents disagree in places. The checker accepts both readings there:

- Annex A of 410-B marks the safety sequences as mandatory for a class, while §5.1 makes
  CANopen Safety optional. Only a declared SRDO selection requires them.
- 410-C Table 24 gives transmission type 254 for TPDO 1. §6.4.1 and **CiA 410 v1.3.0** transmit it
  synchronously. The factory default may be 1 or 254.
- 410-F maps the 32-bit defaults into TPDO 1 (Table 9) or TPDO 2 (§6.3.1 and Table 20). One of
  them has to be present. The mapping that carries `6110h` is checked, `1A01h` first.
- For one-axis devices the special mappings may state the count of 410-C Tables 27 and 28 or omit
  the lateral entry as in Tables 20 and 22. An additional entry has to be the lateral slope.
- v1.3.0 leaves the PDO mapping of `6110h`, `6120h`, `6121h`, `6123h` and `6124h` open and allows a
  manufacturer-specific SYNC start value. Classic files may use either. For FD, 410-F applies.
- 410-B lists `6110h`, `6121h` and `63FEh` as ARRAY but defines a value at sub-index 0 only. The
  checker expects VAR, as v1.3.0 does.

Static checks cannot verify the configuration signature at `63FFh` or `13FFh`. **CiA 410-J v1.2.0** uses the
shared application dictionary; J1939 parameter groups are not checked.

## CiA 450 pumps

`edsdcf-check --profile 450 pump.dcf` selects these checks. They follow **CiA 450 v1.0.1
(2022-07-22)**, which maps VDMA 24223 to classic CANopen. The low word of the device type is
`01C2h`. Its highest byte selects a generic pump (`00h`), a rotodynamic pump (`03h`) or a
manufacturer-specific type (`80h`–`FFh`). The byte below it is the profile version, 0 or 1.

| Condition | Required objects checked |
| --- | --- |
| Every pump type | `1014h`, `1016h:01h`, `1017h`, `6000h`–`6003h`, `6005h`, `6007h`, `6026h` and `6027h` |
| Measurement of a rotodynamic pump present | The physical unit of that quantity in `6003h` |
| Declared PDO counts | RPDO 1 for generic and rotodynamic pumps, TPDO 1 for rotodynamic pumps |

The rule set describes all 136 objects from `6000h` to `63B0h`. Present objects are checked for
object type, the mandatory members of each record or array, data type, access, mapping permission,
fixed defaults and the highest sub-index. Writable control and mode entries are checked for
reserved values and bits. `[DeviceInfo]` must not rule out 125 kbit/s, and bit 5 of the error
register is reserved. RPDO 2 is reserved, as is TPDO 2 on rotodynamic pumps.

Manufacturer-specific pump types leave the PDOs open. Interpretations of the text:

- Clause 9.1 requires emergency messages, so `1014h` is required.
- The default PDOs of a rotodynamic pump are mandatory, while the objects they map, such as `600Dh`
  and `63B0h`, are optional in their tables. The profile pass checks the mapping words. The generic
  PDO rules report a mapped object that is missing.
- The printed count ranges of `600Bh`, `6020h`, `6301h` and `639Ch` do not match their members. The
  checker accepts the larger limit.
- The tables of `633Ah` and `633Dh` name the pressure unit. The checker expects the frequency and
  torque units of their counterparts `633Bh` and `633Ch`.
- The description of `632Ah` is printed with index `632Bh`.
- Units of the generic configuration objects and the members of `6302h` that depend on a control
  mode are not derived, because the file does not state which modes a pump implements.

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
`ProfileChecker` selects logical devices and delegates to a checker for each profile.
`ProfileCheckContext` shares source access and diagnostics. The 404, 406, 410 and 450 checkers use
`ProfileObjectChecks` to validate scalars, arrays and record members. No JSON runtime dependency or public
plugin API is needed for the initial suite. Add another versioned profile definition and its
selection branch with independently authored good/bad fixtures, source references and tests.
Keep profile-specific coherence separate from shared attribute checks.

The fixtures under `tests/EdsDcfNet.Tests/Fixtures/Profiles/` are original synthetic examples:
a valid digital-input EDS, the same declaration missing its required input object, a
CiA 402 drive, a CiA 404 measurement with an alarm, a CiA 406 rotary encoder, a CiA 408 valve,
a CiA 410 two-axes inclinometer and a CiA 450 rotodynamic pump.
No CiA specification text or vendor file is redistributed.
