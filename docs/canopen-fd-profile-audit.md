# CANopen FD application object audit

FD-56 covers dictionary declarations and active mappings in XDD and XDC.
Enable `CheckFdProfiles`, checker `--profiles` or MCP `profiles`. A supported
profile violation is an `FD_PROFILE` error at the object or member. Missing,
conflicting or unsupported active editions produce `FD_PROFILE_UNSUPPORTED`
warnings at 1000h for the affected slot. Generic dictionary checks still run.
See the [edition and mapping matrix](reading-and-writing-xdd-xdc-files.md#fd-profile-rules-by-declaration)
for 1030h selection, including the 402-6 subpart and mandatory 408-B declaration.

## How to read the audit

Indices are hexadecimal in slot 1. Add 800h per subsequent application
slot and 40h per local type range. Access pairs give USDO then PDO.
Presence and access are independent. An optional declaration can still be
wrong. Compare both factory and configured declarations. Use active counts
for predefined factory maps. Configured remaps retain general PDO checks.

The source columns below refer to locally supplied editions. The implementation
is in [Validation](https://github.com/dborgards/eds-dcf-net/tree/develop/src/EdsDcfNet/Validation).
`CanOpenFdValidator` selects the edition and view, `FdProfileAccess` checks
declarations and `FdProfilePdo` checks factory mappings. The named fixtures
are in the [synthetic corpus](https://github.com/dborgards/eds-dcf-net/tree/develop/tests/EdsDcfNet.Tests/Fixtures/CanOpenFd).
The audit matched printed index rows to rule keys and examined the conditions
below. Index coverage alone cannot establish that every sub-index, value
constraint or combination of optional features has a test.

## Object and condition matrix

| Source | Presence and data shape | Access and mapping | Evidence and limits |
| --- | --- | --- | --- |
| 401-B 1.0 §6, 401-F 1.0 Table 2, §8.2 and A.1 | Function bits select 6000/6200 digital U8 and 6401/6411 analog I16 arrays. Require their counts and channels even with custom maps. | Inputs ro/t, outputs rw/r. First PDO pair per direction for digital, second for analog. Up to 64 digital or 32 analog entries. | `Cia401Fd`, Inputs. All 70 distinct A.1 indices have rules. No fixed manufacturer width at 6404/6414. |
| 401-B Tables 19–32, 79–92, 175–176, 188–189 | Eight U8 arrays per group beginning 6080–60C0 and 6280–62C0 at 10h intervals. 6431 is an array of U32. 64A3 is U8 with values 0/1 when analog input is selected. | Constant U8 counts, variable single-line members. No inferred F access for omitted B entries such as 6460–6463. | `CanOpenFdAccessMatrixTests`. Use the 64A3 heading where the caption differs. |
| 401-B Annex A, 401-F Annex B Tables B.8–10 | Two or three axes require enough 6401 channels. Check the unused Z memory bit on a two-axis device. | Generic or specific TPDO 1 and additional input mappings depend on joystick selection. | Joystick2D, Joystick3D. Undefined selections 5–7 warn. |
| 402-6 1.0 §§7, 8.4.2–6, Tables 2–13 | Single-axis factory layouts use 6102/6103 U32 validity masks and 6105 U16. Servo and stepper add 6104 U8 and 6106 U32. | Masks rw/r and ro/t. Placeholders constant, all bits set when a value is supplied. | Inverter, `CanOpenFdDriveTests`. A file cannot prove the validity of live PDO data. |
| 402-6 §8.5, 402-2 5.0 §9.4.12 | 6040/6041 control/status, 6060 mode against 6502. Multi-axis repeats at 800h offsets up to the next device. | Check selected layouts including position 607A/6064 and velocity 60FF/606C. | Axes. Classic layouts without both FD selection bits are unsupported. No general 402-2 object catalogue claim. |
| 406-B 1.1 A.1, 406-F 1.1 §7.3, Tables 9, 13, 17 | 6000, 6004, 6500–6502 required. Linear adds 6005, type 10 adds 6020, type 11 adds 6008. 650E selects extra class and high-resolution requirements. | 6000 rw/no, position ro/t. TPDO 1 and 2 even with custom maps. Type 11 adds TPDO 3. Check 32-bit position or 64-bit high resolution. | `Cia406Requirements`, Encoder. Missing optional capabilities do not imply a higher class. Accept the scalar and member alternatives for 6008. |
| 406-B §§6.2–6.3, 406-F A.1 | 6031/6041/6051 are 0081 records. 6300–6367 cover declared CAM groups. 6200 is reserved. | Selector rw/no, U16 timing and scaling rw/tr. CAM counts 6301/6302 and x0–x7 for 6310–6367 rw/no. Range limits 6401/6402/6411/6412 ro/no. | `CanOpenFdAccessMatrixTests`. B constant counts and F writable counts coexist. See the [access audit](canopen-fd-conformance.md#access-and-base-edition-audit) for 650C. |
| 408-B 1.0 §§5.9, 6, 408-F 1.1 Tables 2, A.1–2 | 6040/6041 U16 and 6042 I8 required. Wide support adds 6044/6045 U32. Optional 6043 I8 selects process families. | Control rw/tr and status ro/t. Single-mode 6042/6043 remain variable with ro access. RECORD value at 01, shared fields at 00/02/03. | Valve. All 455 distinct A.2 indices including 63AA, 63BA and 63BB have declarations. 632A, 6363–6364 and 6780–6781 have partial B and shared A.1 coverage. |
| 408-F §§6.2–6.4, Tables 5, 24 | Modes 1–4 select 6300/6380 families or wide variants. Mode 5 narrow uses 640D/640E. Modes 7–9 select 6500/6580/6600. Modes 13–15 select 6700/6701 or 6708/6709. | Match active direction, order, width and sub-index. Allow the control or status word alone. | `FdProfilePdo.Hydraulic`, HydraulicDrive. No assumed vendor-mode layout, modular TPDO pattern or inferred controller options. |
| 410-B 1.1 A.1, Tables 3, 8, 19, 30, 41 and 410-F 1.1 A.1 | 6000 U16 resolution. 6010/6020 I16 for classes 1/2 or 6110/6120 I32 for 3/4. Even classes add lateral. Each axis needs +1 U8. Preset +2 implies offset +3. | Resolution rw/tr or constant ro/tr, slope and temperature 6511 ro/t. Axis settings rw/no. | `Cia410Requirements`, Slope. All 23 A.1 indices have declarations. FD-56 closes the value gap below. |
| 410-F §6.3 Tables 7–16, 20 | Count actual axes and any temperature entry. 67FF if declared is U32 ro/no. | Default wide mapping permits TPDO 2 or the TPDO 1 alternative. Selection 7 requires the first pair with open contents. | `FdProfilePdo.Sensors`. Unsupported special mappings warn for the wrong class. No second mandatory custom pair inferred. |
| 463-B 1.0 §§7–8, 463-F 1.0 Tables 1–13 | Discover ports n = 0…F. Require information 60n2/0080, diagnostics 60n3/0081, settings 64n0/0082, heterogeneous mailbox ARRAY 61n0/0083 and both 0060 blocks 60n4/5. | Input ro/t, output wo/r. Command or status 3 requires 60n0/1 U8 arrays with qualifier and 32 slots. Check lengths 0–32 and diagnostic slots 8–64. | `Cia463Fd`, Gateway and GatewayDual. Second slot mailbox 6900 uses 00C3. Check declared SRDO direction. No predefined port mapping order. |

## Findings and evidence boundaries

* **Corrected file check.** In Slope.xdc change only 6000's default from
  1 to 1001. Previously the checker accepted both. With profile checks
  enabled, only 1, 10, 100 and 1000 pass. Reserved operating bits 2–4 at
  6011, 6021, 6111 and 6121 now also give `FD_PROFILE`. The tests in
  `CanOpenFdProfileAuditTests.SlopeValues_CheckBothViewsIncludingOptionalAxes`
  distinguish manufacturer bits from reserved bits.
* **Ambiguity.** The 406 count and position alternatives above, the
  408 value column and 463-B Table 6 omissions are documented choices.
  See [gateway draft differences](canopen-fd-conformance.md#additional-canopen-fd-profile-mappings)
  for 0081:07–0C, the 464-B references and the mailbox object code.
* **Missing editions.** 402-2 4.0, 406-B 1.0 and 1301 1.0 were unavailable.
  The available 5.0, 1.1 and later communication rules cannot demonstrate
  historical equivalence. Accepting a 406-B 1.0 declaration for this subset
  does not certify that edition.
* **Missing exchange evidence.** The eight local originals do not cover
  every profile, class or mapping. They do not form a verified same-device
  manufacturer pair. Independent CANopen application exchange remains
  [tracked separately in #888](https://github.com/dborgards/eds-dcf-net/issues/888).
