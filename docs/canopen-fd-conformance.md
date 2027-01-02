# CANopen FD file conformance matrix

The reference run uses CiA 1301 1.1.0, CiA 1310-1 1.0.0 §6.4 and
CiA 1311-1 1.0.1 Annex A. Scope is limited to file processing.
Schema validity, strict parsing and model validation are separate results.

| Operation | Supported scope | Reproducible evidence |
| --- | --- | --- |
| Legacy FD XDD/XDC | Import with diagnostics, unchanged update, isolated 1017h edit and independent header date and URI edits on all eight inputs | [Import](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorImportTests.cs) and [roundtrip](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorRoundTripTests.cs) |
| Strict input | Reject all eight legacy originals. Check the original document against locally supplied schemas. | [Schema tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdSchemaTests.cs) |
| Canonical export | All eight exports pass Annex A. Review the loss list for label choices, reserved dummy entries and legacy clock metadata. Strict parsing can still reject retained node-relative defaults and legacy literals such as REAL32 `0`, non-ASCII visible text or file references with unescaped spaces or non-ASCII characters, even with no export losses. | [Roundtrip tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorRoundTripTests.cs) |
| Strict export | Both synthetic formats re-import strictly. Optional profile and role checks can block export. Unsupported profiles appear in ModelWarnings. All eight real inputs and their edited versions produce model blockers and no output, even though their canonical XML passes Annex A. | [Strict export tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdStrictExportTests.cs) and the roundtrip tests above |
| Semantic validation | Strict and compatibility rules, declared roles and PDO checks. Legacy exceptions require explicit opt-in. | [Validation](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdVendorValidationTests.cs) and [clause coverage](reading-and-writing-xdd-xdc-files.md#file-level-conformance-and-communication-roles) |
| Profiles | Opt-in checks for 401-F 1.0, 402-6 1.0, 406-F 1.1, 408-B 1.0 with 408-F 1.1, 410-F 1.1 and 463-F 1.0. | [Scope](reading-and-writing-xdd-xdc-files.md#versioned-xml-profile-checks) and [I/O tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdIoTests.cs) |
| XDD ↔ XDC | Explicit commissioning, identity preservation, loss review before dropping actual values | [Conversion tests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdConversionTests.cs) |
| EDS/DCF | CiA 306 remains available for classic devices. FD models cannot be written to classic INI. | [Format guards](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdModelTests.cs) |

## External corpus

The [checksum manifest](https://github.com/dborgards/eds-dcf-net/blob/develop/tools/fd-samples.sha256)
defines exact file names and directory layout. Obtain these resources separately.

| Directory | Source | Files | Objects | Elements | Strict model errors | Compatibility errors |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| PEAK | [Digital1 DR](https://www.peak-system.com/fileadmin/media/files/EDS_IPEH-003100.zip) and [MicroMod FD](https://www.peak-system.com/fileadmin/media/files/EDS_PCAN-MicroMod-FD-Products.zip) | 4 XDD | 227 | 709 | 388 | 0 |
| NXP-SDK | [SDK 2.9.1 mirror, manager and slave examples](https://github.com/lagerdata/SDK_2.9.1_EVK-MIMXRT1064/tree/b8b26517847bdfdfc032aee1047bf0644710a11d/boards/evkmimxrt1064/canopen_examples) | 2 XDD | 72 | 237 | 100 | 2 |
| CANopenMagic | [Basic FD and Minimal FD](https://github.com/x893/CANopenMagic/tree/bf8c06429c5d354510182a144458cba1c50715a7/EDS%20Library) | 2 XDC | 33 | 71 | 44 | 7 |
| Total | | 8 | 332 | 1017 | 532 | 9 |

Counts use the tolerantly imported models with optional profiles off.
FD-53 counted each XML object and element name once. The four PEAK XDDs
contain 147 names with underscores and four with a slash. The two NXP
XDDs add 44 with underscores. Neither XDC has either spelling. No dictionary
name in these samples contains non-ASCII characters. All 195 findings are
warnings with compatibility enabled.

The 532 errors include these 195 names, 36 empty VAR dummy declarations at 0002h–0007h and four PEAK type 00h records at 2020h (warnings in compatibility mode), six placeholder history types, two reserved NXP SYNC counter defaults, eight zero identity entries, 81 access and modification findings and eight file
name findings in addition to the original 192. Compatibility warns about
zero identity entries, legacy modification flags and disabled error register PDO access. Each XDD name lacks its eight-digit vendor ID and each XDC name contains
a space. Compatibility reports each legacy name as one warning per document.
Compatibility reports 20 PDO identifier warnings in the six XDDs and errors for 3 reserved
object indices (1003h, 1F50h and 1F51h) in Basic FD.xdc. Six additional errors
concern read-only declarations where v1.1.0 expects rw (1011h:01–04 in
Basic FD.xdc and 1015h in both NXP XDDs). The six XDDs use type 00h
for an otherwise complete 1031h record. This yields a warning in
compatibility mode with consistent 51500100h evidence. The two NXP
counter defaults at 1019h also warn. Enabling profile
checks adds six coverage warnings for unconfirmed CiA 401-F versions.
No additional model errors appear.
The two sample configurations have node ID zero and unknown vendor.
No matching manufacturer XDC or independent CANopen tool roundtrip was
available. No redistribution rights are assumed for any of the inputs or the
licensed schemas. Follow each provider's terms. Only checksums, test code
and synthetic fixtures are included here.

### Per-file reproduction

The table counts **errors** after tolerant import, then just the indicated
warning categories. Each input fails strict original parsing and Annex A.
Each canonical export passes Annex A. Strict export still blocks output.
Run the commands under [Independent XML exchange](#independent-xml-exchange)
to replay the per-file assertions and verify the checksums.

| Sample | Strict model | Compatibility | TPDO warnings | Additional unsupported profile warnings |
| --- | ---: | ---: | ---: | ---: |
| Digital1 DR | 57 | 0 | 4 | 1 |
| Analog1 | 34 | 0 | 4 | 1 |
| Digital1-2 | 59 | 0 | 4 | 1 |
| Evaluation Board | 59 | 0 | 4 | 1 |
| NXP manager | 21 | 1 | 2 | 0 |
| NXP CiA401-BF | 23 | 1 | 2 | 1 |
| Basic FD | 32 | 7 | 0 | 1 |
| Minimal FD | 12 | 0 | 0 | 0 |

## Audit of the 23 legacy communication findings

The Python driver checks the original declarations independently of the library.
The following assessment uses CiA 1301 **1.1.0**. Under Table 191 the six XDDs
declare 1301 version 1.0, class 0 (`1030:01 = 0x51500100`) and 401 version 3.0
without a part (`1030:02 = 0x19100300`). Neither XDC identifies a usable
communication edition (`1030:01 = 0`). These results do not establish a defect
against a historical edition or prove a device's behavior.

| Input | Factory fields | Enabled / disabled | Finding |
| --- | --- | ---: | --- |
| PEAK Digital1 DR | 1800h–1803h, sub-index 01h | 1 / 3 | 4 × bit 30 |
| PEAK Analog1 | 1800h–1803h, sub-index 01h | 4 / 0 | 4 × bit 30 |
| PEAK Digital1-2 | 1800h–1803h, sub-index 01h | 2 / 2 | 4 × bit 30 |
| PEAK Evaluation Board | 1800h–1803h, sub-index 01h | 3 / 1 | 4 × bit 30 |
| NXP manager and slave | 1800h–1801h, sub-index 01h each | 0 / 2 and 2 / 0 | 4 × bit 30 |
| Magic Basic | 1003h, 1F50h, 1F51h | — | 3 reserved indices |
| Magic Minimal | — | — | None |

All 20 TPDO defaults add the node ID to 180h, 280h, 380h or 480h with
40000000h or C0000000h set. No actual value is present. For every node ID
1–127 the 11-bit identifier stays outside the restricted ranges of Table 51.
Bit 30 stays set. Table 223 reserves that bit as zero even when bit 31
disables the TPDO. RPDOs ignore bit 30 under Table 213. Table A.1 reserves
1003h and 1C00h–1F7Fh. Compatibility mode preserves these declarations and
reports the findings without rewriting the files. Only XDD templates with
1030h:01 = 51500100h, a count of 1–254 and a node-relative default at
1800h–1803h matching that TPDO's predefined offset (plus bit 30, optionally
bit 31) get a warning. This is observed generator behavior, not proof of
the v1.0 rule. Numeric and XDC COB-IDs remain subject to the 1.1.0 checks.

### Evidence for historical editions

* **Reference rules.** The 20 `FD_PDO_PARAMETER` warnings name CiA 1301
  v1.1.0 Table 223 and the observed template. The three `FD_RESERVED`
  errors name v1.1.0 Table A.1. Neither XDC identifies a usable edition
  (1030h:01 is zero). Default validation does not opt into this policy.
* **Declaration integrity.** The warning requires a projected UNSIGNED32
  array with an UNSIGNED8 count matching the highest implemented entry
  except FFh. An actual value, a mistyped entry or a second declaration
  of 1301 in that array disqualifies the template. Missing values for
  unrelated optional profiles supply no evidence of another edition.
* **Historical evidence.** CiA 1301 v1.0.0 was unavailable for this audit.
  CiA 1310-1 v1.0.0 §2 references that edition. Its §7.11.1 Table 179
  (CT_2.2.1-1, step 4) treats the bit as reserved while expecting a
  parameter write to succeed. That does not settle allowed file defaults.
* **Limits of corroboration.** The [PEAK Digital 1 manual, Appendix F](https://www.peak-system.com/produktcd/Pdf/English/PCAN-MicroMod-FD-DR-CANopen-Digital1_UserMan_eng.pdf#page=41)
  matches the identity and four defaults in a combined EDS/XDD report.
  The [device test report](https://blog.esacademy.com/2022/03/25/canopen-fd-conformance-test-passed/)
  does not certify the file. All eight inputs share a generator family.
  The additional [NXP examples recorded in #931](https://github.com/dborgards/eds-dcf-net/issues/931)
  duplicate models and do not add independent evidence. Revisit this
  policy with the historical text or independent generator output.

## Access and base edition audit

See the [object and condition matrix for all six profiles](canopen-fd-profile-audit.md) for FD-56.

Read these checks together with the [conditional objects and PDO matrix](reading-and-writing-xdd-xdc-files.md#fd-profile-rules-by-declaration).
The access pairs below are USDO/PDO. A present optional scalar is checked
even if its PDO is inactive. Missing XML attributes remain a generic model
error. Access rules apply only to the selected logical device, shifted by
800h per slot, and only with profile validation enabled.

| Mapping and source | Base evidence and conditions | Selected file checks and test classes |
| --- | --- | --- |
| 401-F 1.0 §8.2 and Annex A | 401-B 1.0 §6.6.24, Tables 188–189. The table caption and object heading disagree. Use the heading and object description for 64A3h. | Inputs ro/t, outputs rw/r, array counts ro/no. Analog input requires 64A3h with values 0 or 1. No access inferred for 64A3h from a different index. `CanOpenFdIoTests`. |
| 402-6 1.0 §§7, 8.4.2–6, 8.5 | References 402-2 4.0. Local 402-2 5.0 §9.4.12 supplies the mode mask check. No assertion of full 4.0 equivalence. | Single-axis factory layouts require variable 6102h rw/r, 6103h ro/t and constant 6105h. Servo and stepper also require constant 6104h and 6106h. All five disallow SRDO. Accept ro/no for placeholders per §8.4 and ro/t for their TPDO use per §8.5. Optional axis groups use active entries. No FD access inferred for 6502h from a classic PDO table. `CanOpenFdDriveTests`. |
| 406-F 1.1 §7.3 and Annex A | Cites 406-B 1.0. Local 406-B 1.1 is the available base. Accept either single declaration for this subset. Reject ambiguous combinations as unsupported. | 6000h rw/no, 6004h and 6008h ro/t, 650Eh ro/no. 406-B 1.1 Table 22 defines 6008h as VAR UNSIGNED64 and 406-F Table A.1 lists only 00h. We tolerate a composite 01h solely because the default in 406-F Table 17 conflicts with both. Capability flags select additional groups. `CanOpenFdSensorTests`. |
| 408-F 1.1 §§6.2–6.4 and Table A.2 | Both 408-B 1.0 and the mapping must be declared. Modes select optional process families. | 6040h and 6044h rw/tr, 6041h and 6045h ro/t. Table A.1 constrains count, unit and prefix. Table A.2 governs scalar values and record member 01h even outside the active mode. `CanOpenFdHydraulicTests`. |
| 410-F 1.1 §6.3 and Table A.1 | 410-B 1.1. Class determines which axes and resolution are required. | Resolution rw/tr or constant ro/tr, slope and temperature ro/t, axis configuration rw/no and device type ro/no. Include optional axes. `CanOpenFdSensorTests`. |
| 463-F 1.0 Tables 1–13 | 463-B 1.0 §§7–8. Select ports by their addresses. | [Gateway rules and draft differences](#additional-canopen-fd-profile-mappings). `CanOpenFdGatewayTests`. |

[FdProfileAccess](https://github.com/dborgards/eds-dcf-net/blob/develop/src/EdsDcfNet/Validation/FdProfileAccess.cs) groups
application objects by shape and access. Apply these rules to all declared
objects in a selected slot. Required presence follows the function, class,
capability and control mode rules above. Only the factory type selects
predefined drive placeholders. Inactive map entries never select a rule.

* **401** uses 401-B §6 element widths and variable values, constant
  counts and the 401-F Annex A access pairs. Manufacturer widths at
  6404h/6414h are open. Entries omitted from the access annex retain
  their B shape without an inferred access pair, including at sub-index 00h.
  This includes the 80 optional single-line arrays in 401-B Tables 19–32
  and 79–92. Groups start at 6080h, 6090h, 60A0h, 60B0h, 60C0h and
  6280h, 6290h, 62A0h, 62B0h, 62C0h. Each covers eight indices with
  a constant UNSIGNED8 count and variable UNSIGNED8 elements.
  For 6431h use UNSIGNED32
  for both the array and its members per 401-B Tables 175–176. The classic
  profile retains INTEGER32.
* **402** checks declared default and configured values of 6104h, 6105h
  and 6106h against FFh, FFFFh and FFFFFFFFh respectively (402-6 Tables
  9, 11 and 13), independently of which placeholders are mapped.
* **406** uses scalar access from Table A.1, including alarms and warnings,
  and checks the reserved 6200h. Composite rights come from the individual
  sub-index rows of Table A.1. At sub-index 00h, 6301h, 6302h and the
  eight CAM arrays in each group 6310h–6360h require rw/no. Accept both
  modification flags there because 406-B marks those counts constant
  (e.g. Tables 98 and 101). The 6300h and work area counts remain ro/no.
  For 650Ch the count and variable INTEGER32
  channels in 406-B Table 165 and 406-F A.1 take precedence over the VAR
  heading in B Table 164. For composite 6008h use member 01h to determine
  signedness on linear encoders. Parameter records 6031h/6041h/6051h use
  0081h, a byte selector (rw/no) and unsigned 16-bit timing and scaling
  fields (rw/tr) per 406-B §§6.2–6.3 and 406-F A.1.
* **408** applies B §5.9 types 0080h–0082h and 0084h–0085h with
  40h offsets. Tables 36 and 39 of 408-B require modification=true for
  6042h and 6043h. The single-mode exception in 408-F Table A.2 note a
  requires ro access without changing that flag. Use the B object code for the location of the A.2 value
  when the printed sub-index conflicts (e.g. 6502h). Use clause headings
  for 65D1h and 6605h where B Tables 871 and 910 repeat another index.
  For 632Ah, 6363h–6364h and 6780h–6781h only the B shape and shared
  A.1 fields are checked. Do not extrapolate controller feature presence
  or a single modification flag to every optional process family.

`CanOpenFdAccessMatrixTests` and `CanOpenFdProfileAuditTests` vary individual rights, second-slot addresses,
factory and configured counts, and conflicting base declarations. Unrecognized
or conflicting active editions give `FD_PROFILE_UNSUPPORTED`. Inactive
declarations do not select a rule set. The audit covers the listed objects,
not the full application dictionaries, behavior or hardware capabilities.

## Additional CANopen FD profile mappings

The [CiA 463 IO-Link gateway](https://www.can-cia.org/can-knowledge/cia-463-canopen-device-profile-for-io-link-gateway)
checks cover the B and F 1.0.0 drafts dated 2019-06-27 and 2019-06-26.
Part F §2 names 463-B. The 464-B references in §8 are read as references
to 463-B because the object numbers, names and tables match that part.

* **Selection.** Use 463 decimal (1CFh) from the logical device type and
  an active 1CF40100h mapping in 1030h. The class nibble is independent.
  An explicit B must agree with 1CF20100h. A missing F, 463-C alone,
  another edition or conflicting active versions give `FD_PROFILE_UNSUPPORTED`.
  Adding a logical device shifts the type definitions by 40h and the
  application by 800h (CiA 1301 Tables 53–54).
* **Ports.** B Tables 11–13 assign n = 0h…Fh in 60n0h–60n5h, 61n0h
  and 64n0h. Discover ports from these addresses. At least one must
  exist. There is no separate port count or assumption of consecutive
  numbers. Check information, diagnostics, mailbox, settings and both
  block objects on each declared port. Command or status 3 selects
  IO-Link for the byte-array checks (B §§8.3.2.2–3). An inactive port
  can omit the byte arrays. Check them whenever present. A command in
  a file cannot establish whether a physical device is connected.
* **Lengths and access.** F Tables 1–13 supply USDO, PDO and optional
  SRDO directions. Inputs use ro/t/tx and outputs wo/r/rx. Allow omitted
  SRDO access or explicit `no` for devices without safety mapping. An
  enabled SRDO must follow the listed direction (1301 Table 62). B §7.1.1
  defines 48 bytes for 0060h, including up to 32 data octets. Byte arrays
  have a qualifier and 32 slots, even for shorter data. Check declared
  lengths at 60n2h:0A/0B against 0–32, reserved qualifier bits, mode,
  validation and storage commands, and 8–64 diagnostic slots. Check
  declared type codes in 0080h–0083h and require the matching member
  for optional offsets or additional diagnostic slots. XML default
  values are optional. No fixed PDO order or 384-bit single mapping
  entry is inferred. Active mappings use the existing CiA 1301 checks.
* **Diagnostics.** B Table 6 specifies constant at 0081h:06 and variable
  from 0Dh onward. It omits 07h–0Ch, so either `modification` value is
  accepted there. Type and access checks still apply. At 60n3h:05 the
  profile flags bits 6–15 as reserved (B Table 25) in both factory and
  configured values. Status fields 60n3h:02–04 and 61n0h:02 have no
  specified default. Their runtime status ranges are outside this check.
* **Draft differences.** F requires 0060h and 60n4h/60n5h even though B
  marks them optional. For 64n0h:00 use rw/no from F Table 12 and a
  constant count from B Table 38. Accept the mailbox ARRAY spelling
  in B Table 42 and RECORD for the heterogeneous fields in Table 43
  (CiA 1301 Table 55). Use four entries as specified in B Tables 10
  and 43 despite the inconsistent default of nine in Table 10.

`Gateway.xdc` and `GatewayDual.xdc` are original synthetic examples.
`CanOpenFdGatewayTests` derives XDDs with the factory assignments and
tests switching the active port and both mappings in the two-port XDC.
ElementTree independently checks both assignments and libxml2 checks
the XML grammar. The eight checksum-pinned external files contain no
confirmed gateway or joystick pair. Independent manufacturer examples
and application exchange remain open under [#888](https://github.com/dborgards/eds-dcf-net/issues/888).
`CanOpenFdJoystickTests` covers the separate 401-B Annex A and
401-F Annex B examples with Joystick2D and Joystick3D.

## Profile rule matrix

These checks apply when profile validation is enabled. CiA 1301 Tables 44
and 191 govern PDO numbering and edition decoding. The mapping examples
use CiA 401-F 1.0 Table 2 and Tables 10, 14, 18 and 22.

| Condition | Expected behavior |
| --- | --- |
| Edition in explicit 1030h array | Check the applicable part and subpart within the declared range. See the [edition and mapping table](reading-and-writing-xdd-xdc-files.md#fd-profile-rules-by-declaration). |
| Missing, conflicting or unsupported edition | Report unsupported coverage for the affected slot. Keep general PDO checks active. |
| Explicit 401-F default map selected | Check factory sub-index 00h and every entry from 1 through that count. Digital I/O uses 1–64 eight-bit entries, analog I/O 1–32 sixteen-bit entries. Apply the logical device offset. |
| Missing active entry or extra inactive slot | Report a missing active entry. Ignore trailing slots for the factory pattern. |
| Configured XDC remap | Validate the effective layout separately. A configured count or replacement target cannot mask a bad factory map. |
| Compact INI representation | Classic EDS/DCF compact entries are outside FD XML. Do not infer missing FD sub-indices from a compact count. |

The synthetic tests isolate each of `clockValActual` and
`bitratesIndexActualInfo` in the repository's Probe XDC. A compatible edit
changes only the heartbeat. Canonical export reports exactly one omission
at the original commissioning attribute and a second export reports none.

## Synthetic conformance pairs

[CanOpenFdConformanceTests](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdConformanceTests.cs)
runs in the regular test project. Each row starts with a repository-owned
synthetic file in `Fixtures/CanOpenFd`. Negative variants are generated in
memory from the named source. No licensed schemas or manufacturer files
are needed for the CI pairs. Every semantic pair starts with strict input,
an exact unchanged update and a validated roundtrip of the positive file.

| Stage and requirement | Fixture and mutation | Expected diagnostic or evidence |
| --- | --- | --- |
| Legacy commissioning | Probe, inject clockValActual or bitratesIndexActualInfo | XDD_LEGACY_ATTRIBUTE on deviceCommissioning/field, strict rejection, isolated 1017h edit, one Omitted loss on that field, stable second export |
| Strict structure | Probe XDC and derived XDD, remove ProfileSource | Parsing fails at ProfileHeader with missing ProfileSource |
| XML language | Languages, change en to not_a_language | Strict parsing and strict export reject the attribute. Tolerant import keeps the spelling. The XML language datatype independently rejects it. Full Annex A confirms rejection when installed. |
| 1301 Table 168 | Probe XDC and derived XDD, delete the only 1018h:01 value | Annex A and strict reading accept. Strict export blocks with FD_MANDATORY at 0x1018:01. |
| 1301 Annex C.5 and granularity | Probe in both formats, replace 22 with 23 or set granularity to 9 | Annex A accepts. Model and strict export report FD_BITRATE at DeviceInfo.Fd.Bitrates or FD_ATTRIBUTE at DeviceInfo.Granularity. |
| 406-F Table A.1 | Encoder, change operating parameters to read-only | Strict export succeeds. Profile check reports FD_PROFILE at 0x6000. |
| XDC to XDD | Probe, make the vendor ID actual-only | Conversion requires explicit consent to lose 0x1018:01.actualValue. Strict export blocks until the missing default is supplied. |
| 1301 mapping width | Probe, change 64 bits to 32 | FD_MAPPING at 0x1A00:01, while Annex A accepts this structure |
| 1301 identifier | Probe, set bit 30 | FD_PDO_PARAMETER at 0x1800:01 |
| 401-F | Inputs, map group 2 | FD_PROFILE at 0x1A00:01 |
| 402-6 | Inverter, exchange actual and demand target. Axes, duplicate first target position | FD_PROFILE at 0x1A00:03 and 0x1601:04 respectively |
| 406-F and 410-F | Encoder, substitute resolution. Slope, duplicate longitudinal measurement | FD_PROFILE at 0x1A01:01 and 0x1A00:02 respectively |
| 408-F | Valve and HydraulicDrive, reverse process direction | FD_PROFILE at 0x1600:02 and 0x1A00:02 respectively |

### FD-38 through FD-47

`CanOpenFdConformanceTests` checks each stage separately. For service
objects, strict reading succeeds and each mutation yields exactly one
model error. A validated export must return the same code and path
at the Model stage without XML. The positive Services file includes
an inactive SYNC identifier, disabled TIME, two valid consumer values
and a zero module count.

| Rule and source | Positive fixture and single change | Stage, severity and location |
| --- | --- | --- |
| FD-38, 1301 §9.6.6 and Table 51 | Services, activate SYNC identifier 180h | Model error `FD_VALUE` at 0x1005 |
| FD-39, 1301 Tables 152 and 157 | Services, enable both TIME roles or set EMCY bit 30 | Model error `FD_VALUE` at 0x1012 or 0x1014 |
| FD-40, 1301 Tables 162–164 | Services, change configured producer to own node 7 or set factory timeout to zero for producer 1 | Model error `FD_VALUE` at 0x1016:01 |
| FD-41, 1301 §9.6.31 and Table 184 | Services, configure one module with no entry 01h | Model error `FD_MANDATORY` at 0x1027:01 |
| FD-42, CiA 1311-1 data element unit | Services, change ms to s | Both files valid. Comparison `CMP021` with impact Review at 0x1017, attribute unit |
| FD-43, CiA 1311-1 §5.4.2 and Annex A | Probe, edit vendorID readOnly to false and re-import. Substitute maybe in the negative variant | Strict reading rejects the flag without schemas. A tolerant read keeps it and GetIdentityReadOnly throws EdsParseException. Annex A separately rejects DeviceIdentity/vendorID/@readOnly |
| FD-44, 401-F Tables B.9–B.10 | Joystick2D, duplicate group 1 instead of group 4. Joystick3D, repeat X instead of Z | Profile error `FD_PROFILE` at 0x1A00:03 for either change |
| FD-45, 408-F Table A.2 and 406-F Table A.1 | Valve, change 6044h to ro. Encoder, change 6000h to ro | Strict export succeeds. Profile error `FD_PROFILE` at 0x6044 or 0x6000 |
| FD-46, 463-B §7.1.1 and 463-F Tables 6–7 | Gateway, change 384 to 385 bits. GatewayDual, assign an input to the configured RPDO | `FD_PROFILE` at 0x0060 and `FD_MAPPING` at 0x1600:01 respectively |

With `CIA1311_DIR` set, the Annex A test checks the fourteen positive XDCs,
the derived XDD, a schema-valid semantic error and the malformed language.
The Python driver checks the fourteen XDCs and eighteen mutations independently
with libxml2. Only the invalid language and readOnly flag should fail at that stage.
The .NET tests assert that supplying Annex A adds a schema blocker for
that candidate. Model and profile errors remain separate.
The licensed schema test is skipped when the schemas are absent. The
synthetic language assertion alone does not establish Annex A compliance.

### FD-48 through FD-56

[FdDictionaryMatrix](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/FdDictionaryMatrix.cs)
derives two synthetic positives from Slope.xdc. For the XDD it removes
commissioning and actual values and changes both internal names. Each
case changes exactly one field in each positive. Both positives pass
strict export, strict reading, profile validation and local Annex A.

| Rule and source | Positive → single defect in both XDD and XDC | Error code | Path | Strict export |
| --- | --- | --- | --- | --- |
| FD-48 · 1301 Table 63 | RECORD member type 05 → reserved 0E | FD_RESERVED | `0x2002:01` | Model blocker |
| FD-49 · 1301 §9.3.2 | Highest member 1 → count 2 | FD_VALUE | `0x2002:00` | Model blocker |
| FD-50 · 1301 Tables 52–55, §9.4.2 | RECORD member type 05 → complex 40 | FD_TYPE | `0x2002:01` | Model blocker |
| FD-51 · 1301 Figure 44 | VAR structure word 00000507h → 00000509h | FD_VALUE | `0x2003:FF` | Model blocker |
| FD-52 · 1301 §9.5.2 | INTEGER8 DEFTYPE width 8 → 9 | FD_VALUE | `0x0002` | Model blocker |
| FD-53 · 1301 §§9.4.2–3 | Sample → Bad_Name | FD_ATTRIBUTE | `0x2003` | Model blocker, compatibility warns |
| FD-54 · 1301 §4.6.5, 1310-1 §6.4.2, 1311-1 C.1 | TIME_OF_DAY text 000123 without limits → add lowLimit 0 | FD_VALUE | `0x2004` | Model blocker |
| FD-55 · 1311-1 Table 8 | Network ProfileName present → absent | LIB002 in tools | File, message names ProfileName | Syntax blocker |
| FD-56 · 410-B Table 3, 410-F A.1 | Resolution 1 → 1001 | FD_PROFILE | `0x6000` | Allowed by default, Model blocker with CheckFdProfiles |

Each row has error severity with checker `--fd-strict --profiles` and MCP
`validate_file` with `fdStrict` and `profiles`. For FD-55 the library throws
a parse exception. The tools assign LIB002 and MCP uses the section File.
The other rows have one model finding each when profiles are enabled.
`CanOpenFdConformanceTests`, `ProgramTests` and `DeviceToolsTests` consume
the same generated cases. The [profile audit](canopen-fd-profile-audit.md)
details the other profiles and evidence boundaries.

The offline exchange writes these inputs to a temporary directory.
ElementTree independently reconstructs each expected change and checks
the whole XML tree. libxml2 accepts both positives and all sixteen semantic
defects. Only the two missing names violate Annex A. This distinguishes
XML structure from application constraints. See the [external corpus](#external-corpus)
for the separate checksum-pinned originals and the limitations of their
canonical exports. No external XML or licensed schema is part of these cases.

## Evidence still needed

| Evidence | What it establishes | Status |
| --- | --- | --- |
| Eight original files | Import, edit, canonical export and diagnostics across three sources | Reproduced with checksums |
| ElementTree and libxml2 | Independent XML values, generated commissioning and schema checks | Reproduced below |
| Original XDD and matching manufacturer XDC | Same identity, defaults and externally commissioned values | [#888](https://github.com/dborgards/eds-dcf-net/issues/888) remains open. Record provenance, hashes and redistribution terms when available. |
| Independent CANopen FD application | Acceptance and re-export by another implementation | Pending. Record application version, settings, diagnostics and semantic differences. |

## Independent XML exchange

The [Python driver](https://github.com/dborgards/eds-dcf-net/blob/develop/tools/check-fd-interop.py)
uses ElementTree to commission a temporary XDC directly from PEAK's
`Digital1_DR_CiA401.xdd` (CANopen Architect Professional 8.25.5874).
It checks 1018h against vendor 00000175h, product 48003100h and revision 2.
It selects node 7, network 2, bitrate index 21 and heartbeat 501.
The [.NET test](https://github.com/dborgards/eds-dcf-net/blob/develop/tests/EdsDcfNet.Tests/CanOpenFdInteropTests.cs)
commissions a second configuration from the canonical description and edits
the Python-generated configuration to 502. It exports and reimports both.
Python compares identity, addresses, default and actual values and commissioning.
The independent libxml2 schema check passes for all eight canonical exports
and both test configurations. Both configurations are generated test data.

Run after restoring the project dependencies. The reference run used .NET
SDK 11.0.100 targeting net10.0, Python 3.9.6 and xmllint with libxml2 2.9.13.
The driver reads local inputs and uses a temporary exchange directory.

```bash
export EDS_DCF_FD_SAMPLES=/path/to/samples
export CIA1311_DIR=/path/to/annex-a
dotnet test tests/EdsDcfNet.Tests -c Release -f net10.0 --filter FullyQualifiedName~CanOpenFd
python3 tools/check-fd-interop.py
```
