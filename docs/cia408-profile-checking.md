# CiA 408 static profile checks

`edsdcf-check --profile 408 valve.eds` (or automatic selection with `--profiles`) uses
CiA 408 **v2.2.0, 2024-09-12**, the supplied draft specification. The version is the rule
baseline; an EDS profile number does not identify a specification edition.

This is a bounded static description check. It does not certify the device or implement a
complete CiA 408 conformance suite. PRF diagnostics remain opt-in warnings with existing
severity overrides, JSON/SARIF, cancellation and source locations. Default and validated
writers do not enable profile validation. No dependency on CanKit is introduced.

## Covered requirements

| Source in CiA 408 v2.2.0 | Implemented check |
| --- | --- |
| §8.6.2, Figure 3/Table 53 | Profile 408, reserved bit 31, parameter-resolution selector, and declared control mode versus capabilities. Drive capability bits are ignored at selector 01b as NOTE 1 requires. Selector 00b produces PRF004; no resolution-dependent objects are inferred. |
| §8.6.7 | 1018h product code and revision members are required, including compact templates and explicit overrides. Communication objects remain node-wide on mixed/multiple logical devices. |
| §8.6.8/Table 56 | Optional 1029h must provide count 2 and error members 1/2, their types/access, fixed declared defaults and configured values in 0..2. Expanded/compact arrays and DCF value-list overrides are supported. |
| §9.3.2–§9.3.9, Tables 74–95 | 6040h/6041h/6042h required; 6044h/6045h required at selectors 10b/11b. All eight known objects are checked when present, including optional 6043h, 604Eh and 604Fh. Types, allowed access alternatives, fixed mapping permissions, explicit fixed defaults and reserved mode/source values are checked. |
| §9.8.2/.3/.5/.6 | 6300h, 6301h, 6308h, 6309h: spool-position setpoint/actual-value records. |
| §9.12.2/.3/.5/.6 | 6380h, 6381h, 6388h, 6389h: pressure setpoint/actual-value records. In 32-bit mode, §9.12.6 requires the actual value for open as well as closed loop. |
| §9.16.2/.3 | 640Dh power-limit factor and 640Eh hydrostatic power, mandatory for 16-bit pQ. No unrelated setpoint is inferred from a PDO example. |
| §9.21.2/.3/.5/.6 | 6700h, 6701h, 6708h, 6709h: flow records for modes 13–15 at the relevant width. |
| §9.31.2/.3 | 6780h/6781h power-limit/power-actual records when mode 15 is supported. |
| §9.32.2, §9.37.2/.3, §9.42.2/.3, §9.47.2/.3 | 6480h/6500h/6580h/6600h drive setpoints for modes 6/7/8/9. Check drive feedback records at `6501h`, `6581h` and `6601h` when present. Their conditions name 16-bit parameters, so they are not required for 32-bit drives. |

All 22 covered process records require RECORD, count and value members. Expanded sections
and compact templates are checked alike; explicit members override their template. Count is in 1..3;
optional unit/prefix members have their own types, access, mapping and declared fixed
defaults. Sub-index types follow the individual chapter-9 entries. A generic DEFSTRUCT
declaration is not required in the EDS. Numeric values are compared semantically, including
negative prefixes encoded as decimal or two's-complement hexadecimal.

All covered entries forbid SRDO mapping: an explicit permission is reported. Omission does
not invent permission or a PDO fallback. EDS PDOMapping is a boolean. Direction can be
checked separately in a recognised mapping record.

## Factory PDO mapping recognition

The profile pass checks the explicit [factory defaults](profile-checking.md#factory-pdo-mappings)
of recognised mappings using the capabilities and resolution in `1000h` (or the logical
device type) and the factory control mode in `6043h`. Changing the DCF operating mode
does not change the expected factory layout.

CiA 408 §§8.4 and 8.5 leave the PDO number to the manufacturer. The checker recognises
a layout by the active count and complete set of object families, then checks direction,
order, sub-index and width. A wrong word produces `PRF002` on its own source entry.
Missing words, unrelated layouts and duplicate families do not identify a mapping.
For modular devices only the slot's receive mappings are checked (§8.4.1).

| Factory mode | Additional checks beyond the single control or status word |
| --- | --- |
| 1–4 | Spool position or pressure, feedback only in closed loop |
| 5 | 16-bit pQ with spool position followed by pressure |
| 6–10 | 32-bit drive setpoints and feedback where defined, receive only for mode 6 |
| 13 | Flow setpoint and feedback at the selected resolution |
| 14 | Flow followed by pressure. The 32-bit status word still precedes two 16-bit values in Table 31. Table 32 defines no corresponding wide receive layout. |

The checker follows Tables 13 and 32 and their individual entry descriptions. It leaves
modes 11, 12 and 15 at the single-word check. It makes no claim that every optional
mapping is present.

## Conditions and interpretations

- Capability bits require the unambiguous common process objects. Bit 23 cannot distinguish
  open/closed spool-position control; bit 24 cannot distinguish open/closed pressure control.
  Declared 6043h factory and configured values both add their closed-loop conditions and
  are checked against the capabilities. Device-type selection prefers DCF ParameterValue
  over DefaultValue. A missing, undefined, malformed or
  manufacturer-specific control mode produces PRF004 for incomplete condition coverage.
  The pass cannot establish every supported mode from a single selected mode.
- Tables 74/77/86/89 label both word pairs mandatory while Table 53 NOTE 2 ties words to
  resolution. The adopted interpretation retains the 16-bit pair and additionally requires
  the 32-bit pair at selectors 10b/11b. A 16-bit valve may omit the wide pair.
- 32-bit pQ conflicts between §9.8.5 and the conditional entries/PDO tables. It produces
  PRF004 rather than an invented mandatory record set or an assertion of conformance.
- §9.31 defines 6780h/6781h despite Figure 4 marking that area reserved. The detailed object
  definitions take precedence. The 16 explicitly reserved indices in §§9.4.9, 9.7.2, 9.14 and 9.18 produce `PRF002`. For `6280h`, §9.7.2 takes precedence over informative Annex A.
- Record count follows the individual object's 1..3 range. The fixed 3 in §8.7.1 describes
  the complex type, not a requirement to implement optional unit/prefix entries everywhere.
- `ir`/`ir32` is not converted into an invented SI-unit code. Manufacturer-/device-specific
  defaults are not fixed values. 6042h has default 1 only when writable; its read-only
  variant has no prescribed default. 604Fh's default is checked only when the device type
  identifies a valve-only or drive-only device, not for mixed capabilities.
- Omitted DefaultValue is allowed; an explicitly incorrect fixed DefaultValue is reported.
  DCF ParameterValue never substitutes for the factory default comparison. Reserved modes
  and record-count ranges are checked separately for both declarations, with findings
  located at the offending key; a valid configured value cannot mask an invalid default.

[CanKit.Pro #568](https://github.com/dborgards/CanKit.Pro/issues/568), including its correcting
comments, is a useful interpretation cross-check. The checker uses independently authored
norm-derived constraints and fixtures, not CanKit's catalogue as its expected result.

## Remaining work under #730

Further increments can add the other conditioning, controller, monitoring and information
objects from chapter 9, complex type declarations, further reserved ranges and checks across all supported modes. Unit/transducer-
dependent rules need their own conditions. Modes 10–12 do not gain setpoint requirements by
analogy with mode 9. Generic CiA 306/CiA 301 checks continue to run independently.

The original synthetic `Fixtures/Profiles/cia408-valve.eds` is a clean 16-bit open-loop
spool-position example with a minimal value record. Tests exercise negative mutations,
all covered mode/resolution combinations, node-wide objects, the last logical-device slot,
EDS/DCF round trips, compact overrides and CLI reports. The PDF and normative prose/tables
are not redistributed in the repository. Runtime state transitions, SDO/NMT/PDO behaviour
and timing remain separate CanKit tests.
