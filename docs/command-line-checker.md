# Command-line Checker

Use `edsdcf-check` to check a single EDS, DCF, XDD or XDC file, or scan a directory recursively before accepting device files in CI. The `EdsDcfNet.Checker` .NET tool bundles the matching library version and runs on .NET 10 or later.

```bash
dotnet tool install --global EdsDcfNet.Checker --version 1.18.0
edsdcf-check --help
edsdcf-check device.eds
edsdcf-check --list-rules
```

If you already installed the global tool, run `dotnet tool update --global EdsDcfNet.Checker --version 1.18.0`. Use `dotnet tool list --global` to see the installed version. The `edsdcf-check --version` command was added [on main after v1.18.0](https://github.com/dborgards/eds-dcf-net/blob/main/src/EdsDcfNet.Checker/README.md).

By default the checker scans the INI source, collects reader diagnostics and validates the loaded model. The text report includes rule IDs and source lines where available. For example, `VAL005` warns that a value such as `010` is read as octal. Use `--no-library` to skip the reader and model checks.

## CANopen FD

```bash
edsdcf-check --json Probe.xdc
edsdcf-check --fd-compatibility legacy.xdc
edsdcf-check --fd-strict Probe.xdc
edsdcf-check --fd-schema /trusted/annex-a Probe.xdc
edsdcf-check --profiles 1234ABCD_Probe.xdd
edsdcf-check compatibility --baseline old.xdd --candidate new.xdd --configuration Probe.xdc
edsdcf-check pdo-test Probe.xdc --tests Probe.pdotests.json
```

The XML reader detects the protocol from the profile. XML validation reports
model paths without INI line numbers. `--no-library` applies to INI input.
Use `--profiles` for FD XML. The checker uses 1000h logical devices and
1030h version information. Even `--profile` requires a matching edition.
CiA 402-6 1.0 covers single and multi-axis PDOs and declared mode support.
CiA 401-F 1.0 covers digital and analog I/O selection, reserved bits and
I/O array counts, access rights, required PDO pairs and factory mapping values. CiA 406-F and 410-F 1.1 cover device
types, required objects, scalar types and factory TPDO layouts at each logical device offset.
CiA 408-B 1.0 with 408-F 1.1 checks hydraulic functions, modes, core objects and recognized factory mappings.
CiA 463-F 1.0 checks IO-Link gateway ports, type descriptors, process lengths and access rights.
An unknown, conflicting or missing edition produces a coverage warning.

Declare additional communication roles with `--fd-roles sync-consumer,time`.
Accepted names are `sync-consumer`, `sync-producer`, `time`, `emcy-producer`
and `nmt-manager`. These [object requirements](reading-and-writing-xdd-xdc-files.md#file-level-conformance-and-communication-roles)
apply to FD files in both modes.

Use `--fd-strict` to reject incomplete headers and legacy syntax before
model validation. `--fd-schema <directory>` implies strict mode and checks
the original FD XML against the five local CiA 1311-1 Annex A files.
Choose a trusted directory. No schema is downloaded. A schema setup
failure returns 2, while a rejected document reports `LIB002` (exit 1 by
default). Both switches leave classic files unchanged and conflict with
`--fd-compatibility`.

Add `--fd-compatibility` to validate older FD XML exports. This accepts empty
limit placeholders and checks node-relative UNSIGNED32 defaults. Reserved
Boolean type 0001h and unassigned node-ID zero become warnings. Invalid values,
reserved indices, invalid PDO identifiers and reader diagnostics remain visible.
Use `--warnings-as-errors` to fail on warnings. The `--fd-compatibility` flag
has no effect on classic files. The separate `compatibility` comparison
command rejects this flag with exit code 2.

The synthetic Probe case in the test fixtures maps ten bytes in a twelve-byte
frame. The text report shows offsets 0 and 64. The last two bytes are padding.
Passing this example does not establish manufacturer interoperability or test
USDO transport on a live bus.

## Device profiles

Use `--profiles` to detect the profile from the device type, or `--profile` with a decimal number from 1 to 65535 to select it explicitly. Either option enables the source checks even with `--no-library`.

```bash
edsdcf-check --profiles device.eds
edsdcf-check --profile 404 measurement.eds
edsdcf-check --profile 406 encoder.dcf
edsdcf-check --profile 408 valve.dcf
edsdcf-check --profiles --severity PRF001=error --format sarif -o profiles.sarif devices/
```

Version 1.18.0 covers CiA 401 I/O and CiA 408 hydraulic devices. CiA 402 drive checks, CiA 404 measuring-device checks, CiA 406 encoder checks, CiA 410 inclinometer checks, CiA 450 pump checks and additional factory PDO checks are available on `main`. See [Device Profile Checks](device-profile-checks.md) for a reproducible example and the meaning of `PRF001` through `PRF004`. All four rules start as warnings. Setting a severity alone leaves profile checking off.

## Compatibility of a new revision

`edsdcf-check compatibility --baseline old.eds --candidate new.eds` rates every change between two revisions and returns exit code 1 for breaking ones; `--configuration machine.dcf` rates them for a machine that uses the device. See [Compatibility check](compatibility-check.md).

## PDO tests

`edsdcf-check pdo-test device.eds --tests device.pdotests.json` reads recorded CAN frames as the device description says and returns exit code 1 when a value is not the expected one. See [PDO tests](pdo-tests.md).

## DCF against its EDS

A DCF carries a copy of the types, limits and defaults of its EDS. It can be valid by itself and still be wrong for the device when the EDS has moved on. Name the EDS with `--eds`, or let `--last-eds` take the one each DCF names in `LastEDS`:

```bash
edsdcf-check --eds device.eds node.dcf
edsdcf-check --last-eds machine/
edsdcf-check --last-eds --severity REF002=none --format sarif -o machine.sarif machine/
```

`--last-eds` looks for the file name in the folder of the DCF, in any letter case. A path in `LastEDS` is not followed. A DCF whose `LastEDS` is empty is named on stderr and gets the other checks only. When the named EDS is missing or cannot be read, the exit code is `2`, because the requested check did not run. The findings are the rules `REF001` to `REF009`, whose severity can be changed like that of any other rule.

## Reports and exit codes

```bash
edsdcf-check --format json --output report.json device.dcf
edsdcf-check --format sarif --output edsdcf.sarif devices/
```

Reports go to standard output unless you supply `--output` (or `-o`). Use `--json` as shorthand for `--format json`. The `--quiet` (`-q`) flag hides warning details. Warnings still count towards the exit code with `--warnings-as-errors`.

For SARIF 2.1.0, run the checker from the repository root so files below it have repository-relative URIs. Moving the report with `--output` does not change those paths.

| Exit code | Meaning |
|-----------|---------|
| `0` | No errors after applying overrides. Warnings are allowed by default. |
| `1` | At least one error, or at least one warning with `--warnings-as-errors`. |
| `2` | Usage or I/O problem, such as an unknown rule ID, an unreadable input or passing only files with unsupported extensions. This takes precedence over findings in files that were checked. |

## Per-rule and per-file settings

To make an octal literal fail CI while allowing other warnings, run `edsdcf-check --severity VAL005=error devices/`. The repeatable `--severity` option accepts `error`, `warning` or `none`. Use `--list-rules --format json` to look up IDs, their default severities and the list of stable `causes`. JSON findings include `cause` when available. For example, `VAL003.below-minimum` and `VAL003.above-maximum` share the severity override `VAL003`.

For shared settings, save a configuration file such as `checker.json` and run `edsdcf-check --config checker.json devices/`.

```json
{
  "severity": { "VAL005": "error" },
  "exclude": ["devices/vendor/**"],
  "overrides": [
    { "files": ["devices/legacy/*.eds"], "severity": { "VAL005": "warning" } }
  ]
}
```

With this config at the repository root, octal literals are errors except in the matching legacy files. Files under `devices/vendor/` are skipped. Globs are case-insensitive and use paths relative to the configuration directory for files beneath it. The checker applies global severities first, then matching overrides in order, then command-line severities.

An invalid `--severity` argument is reported as an `Invalid --severity` usage error even when a configuration file is loaded.

To judge files the same way from code, read the same file with [`CanOpenValidationConfiguration`](api-reference.md#configuration-file-canopenvalidationconfiguration). For the C# equivalents, see [Rule catalog and severity overrides](api-reference.md#rule-catalog-and-severity-overrides-v1170). The release includes a [rule list and GitHub code scanning example](https://github.com/dborgards/eds-dcf-net/blob/main/src/EdsDcfNet.Checker/README.md).

## Usage

Install it as a .NET tool (it runs on .NET 10 or newer):

```bash
dotnet tool install --global EdsDcfNet.Checker
edsdcf-check device.eds
edsdcf-check --quiet path/to/folder
edsdcf-check --format json --output report.json device.dcf
edsdcf-check --format sarif --output edsdcf.sarif devices/
edsdcf-check --list-rules
edsdcf-check --profiles drive.eds
edsdcf-check --profile 404 measurement.eds
edsdcf-check --profile 406 encoder.dcf
```

From a clone of the repository: `dotnet run --project src/EdsDcfNet.Checker -- device.eds`.

| Option | Meaning |
|---|---|
| `--format text\|json\|sarif` | Report format, default `text` |
| `--json` | Same as `--format json` |
| `-o`, `--output <file>` | Write the report to a file (UTF-8, no BOM) instead of stdout |
| `--severity <ID>=error\|warning\|none` | Change or turn off a rule; repeatable, wins over `--config` |
| `--config <file>` | JSON file with severity overrides and path globs (see below) |
| `--list-rules` | Print every rule with its default severity and CiA reference (`--format json` for JSON) |
| `-q`, `--quiet` | Only report errors |
| `--warnings-as-errors` | Exit code 1 also for warnings |
| `--no-library` | Skip the EdsDcfNet reader/validator pass |
| `--profiles` | Detect and [check device profiles](profile-checking.md) in EDS/DCF files (CiA 401, 402, 404, 406, 408, 410 and 450) and in FD XML (401, 402, 406, 408, 410 and 463) |
| `--profile <number>` | Enable `--profiles` and override the profile number with a decimal value from 1 to 65535 |
| `--eds <file>` | Also check every DCF against this EDS (rules `REF001` to `REF009`) |
| `--last-eds` | Also check every DCF against the EDS its `LastEDS` names, looked up by file name in the folder of the DCF |
| `--version` | Print the checker version and exit |
| `-h`, `--help` | Show help and exit |

Exit codes: `0` valid, `1` errors found (after overrides), `2` usage or I/O problem. Exit code `2` is also used when every given file is skipped because its extension is unsupported. An unreadable file or inaccessible directory is reported on stderr and skipped (never silently); the remaining files are still checked, and exit code `2` is returned at the end (it takes precedence over `1`). Unknown rule ids in `--severity` or `--config` are a usage error, so a typo never turns a rule off silently.

### Config file

```jsonc
{
  "severity": { "VAL005": "none", "INI003": "error" },
  "exclude": [ "vendor/**" ],
  "overrides": [
    { "files": [ "legacy/*.eds" ], "severity": { "OBJ010": "warning" } }
  ]
}
```

Globs match the path relative to the config file directory, with `/` as separator and
case-insensitive: `*` stays within one folder, `**` spans folders, `?` is one character. Files
outside that directory are matched by their full path. Later entries win: `severity`, then each
matching override in order, then `--severity`. Comments and trailing commas are allowed.

### SARIF and GitHub code scanning

`--format sarif` writes a SARIF 2.1.0 log: every catalog rule as a rule descriptor, each finding
with the file and line as physical location and `[Section]Key` as logical location. Paths below
the working directory are written as relative URIs, so run the tool from the repository root;
files outside it get absolute `file:` URIs. `--output` only chooses where the report is written
and does not change how those URIs are resolved; consumers should resolve relative paths against
the repository root. The upload job needs
`permissions: security-events: write`.

```yaml
- run: dotnet tool install --global EdsDcfNet.Checker
- run: edsdcf-check --format sarif --output edsdcf.sarif devices/
  continue-on-error: true
- uses: github/codeql-action/upload-sarif@v3
  with:
    sarif_file: edsdcf.sarif
    category: edsdcf-check
```

### Text output

Example output:

```
device.eds: INVALID (4 error(s), 0 warning(s))
  device.eds:122: error VAL001 [2000] DefaultValue=1000: Value does not fit UNSIGNED8 (0..255).
  device.eds:132: error VAL003 [2001] DefaultValue=20: DefaultValue 20 is above HighLimit 10.
  device.eds:149: error FRM001 [2003] DefaultValue=$NODEID/2: Invalid $NODEID formula. ...
  device.eds:50: error VAL001 [1017] DefaultValue=08: Value is not a valid UNSIGNED16 (0..65535) literal. A leading zero marks an octal literal, ...
```

## Rules

| Code | Severity | Check |
|---|---|---|
| INI001 | error | Malformed section header or line without `Key=Value` |
| INI002 | error | Duplicate section, including two spellings of the same object or sub-index (`[40]` and `[0040]`, `[1018sub1]` and `[1018sub01]`, `[00020sub1]` and `[20sub1]`). When both a spelling and a padded alias exist, later checks use the unpadded section the reader loads |
| INI003 | warning | Duplicate key within a section |
| INI004 | error | Entry outside of any section |
| OBJ001 | error | `ObjectType` not a number or not a CiA 306 object code |
| OBJ002 | error | `DataType` is not a number |
| OBJ003 | error/warning | `DataType` not a basic type / not defined by a DEFTYPE/DEFSTRUCT |
| OBJ004 | error | `DataType` missing |
| OBJ005 | error | `AccessType` missing or not `ro/wo/rw/rwr/rww/const` |
| OBJ006 | error | `SubNumber` missing or not matching the sub-index sections (sub-index 0 included); nonzero `SubNumber` with `CompactSubObj` unless it covers explicit sub-indices above the compact range; non-zero `CompactSubObj` on VAR/DOMAIN/DEFTYPE (ObjectType defaults to VAR) |
| OBJ007 | error/warning | Sub-index 0 value vs. highest defined sub-index (read-only sub-index 0 only). An explicit `[XXXXsub0]` is required for noncompact objects; compact objects synthesize sub-index 0 from `CompactSubObj` |
| OBJ008 | error | `[XXXXsubY]` without parent `[XXXX]` |
| OBJ009 | error/warning | `SubNumber`/`CompactSubObj` not UNSIGNED8, `PDOMapping` not 0/1 |
| OBJ010 | error | `ParameterName` missing or longer than 241 characters |
| OBJ011 | error | Zero-padded section name the reader does not probe, including over-width leading zeros that still fit the index: object `[0020]` / `[00020]` (reads `[20]`), sub-index `[1018sub01]` / `[00020sub1]` / `[20sub001]` (reads `[1018sub1]` / `[20sub1]`), compact name `[0040Name]` (reads `[40Name]`, EDS and DCF, only when `CompactSubObj` is non-zero), DCF compact value `[0040Value]` / `[00040Value]` (reads `[40Value]`, including when `[40]` is absent), DCF denotation `[0040Denotation]` (reads `[40Denotation]`, including when `[40]` is absent), object links `[0040ObjectLinks]` (reads `[40ObjectLinks]`, only when the parent object section exists). A padded name or object-links section with no parent stays in additional sections and is not OBJ011 |
| VAL001 | error | `DefaultValue`/`LowLimit`/`HighLimit`/`ParameterValue` invalid or out of range for the data type (e.g. `1000` for UNSIGNED8, `08`), including DCF `[XXXXValue]` entries on compact and expanded objects |
| VAL002 | error | `LowLimit` > `HighLimit` |
| VAL003 | error | `DefaultValue` outside `LowLimit`..`HighLimit` |
| VAL004 | error | `ParameterValue` outside `LowLimit`..`HighLimit`, including DCF `[XXXXValue]` entries on compact and expanded objects |
| VAL005 | warning | Leading zero → value is read as octal (`010` = 8) |
| VAL006 | warning | Limits on a non-numeric data type |
| VAL007 | warning | Hex literal for REAL32/REAL64 |
| VAL008 | error | DCF `[XXXXValue]` entry in `1..254` that EdsDcfNet discards: above a nonzero `CompactSubObj` with no reader-visible `[XXXXsubN]` (a zero-padded alias does not count; for example `CompactSubObj=2`, `[2000sub03]` only, and `[2000Value]` `3=7`), or on an expanded object (`CompactSubObj` absent or zero) with no matching sub-object (for example sub-indexes 0 and 1 only, and `2=7`) |
| FRM001 | error | Invalid `$NODEID` formula or operand |
| FRM002 | error | `0x180+$NODEID` — `$NODEID` must come first, otherwise it is no formula |
| FRM003 | error | `$NODEID` formula on a non-integer data type |
| FRM004 | error | Formula result out of range (EDS: checked for node-ID 1 and 127, DCF: configured NodeID) |
| FRM005 | warning | `$NODEID-n` — subtraction is not part of the CiA 306 syntax |
| FRM006 | warning | `2*$NODEID`, `0xFF+2*$NODEID` — a factor is not part of the CiA 306 syntax; EDS files of CANopen Safety devices use it for the COB-IDs of SRDOs |
| STD001 | error | Well-known CiA 301 entry (0x1000, 0x1018, PDO parameters, …) has the wrong `DataType` |
| PRF001 | warning | Required profile object or sub-index is missing |
| PRF002 | warning | Reserved index or incorrect profile attribute, factory mapping or object-list placement |
| PRF003 | warning | Reserved value or inconsistent function bits, drive mode, logical-device identity or channel counts |
| PRF004 | warning | Unresolved or unsupported device profile or function |
| LST001 | error | `SupportedObjects` missing or not matching the number of entries |
| LST002 | error | Object list references a missing section. The section name must be the unpadded hex index EdsDcfNet reads (`[20]`, not `[0020]`) |
| LST003 | error | Object section not listed in any object list |
| LST004 | error | Object listed more than once |
| LST005 | error/warning | Mandatory object 0x1000/0x1001/0x1018 missing or in the wrong list |
| LST006 | error | Invalid object-list entry |
| LST007 | warning | Object listed in the wrong list (2000h-5FFFh belong in `[ManufacturerObjects]`) |
| PDO001 | error | PDO mapping references a missing object or invalid dummy type (compact `[XXXXValue]` maps included) |
| PDO002 | error/warning | Mapped object not PDO-mappable, wrong access direction (`ro`/`const`/`rwr` not in an RPDO, `wo`/`rww` not in a TPDO), dummy in TPDO (compact maps included; synthesized compact sub-index 0 is UNSIGNED8, read-only, not mappable) |
| PDO003 | error | Mapping length does not match the mapped data type (compact maps included; synthesized compact sub-index 0 is 8 bits) |
| PDO004 | error | PDO maps more than 64 bits (compact `[XXXXValue]` maps included) |
| PDO005 | warning | Object mapped more than once in the same PDO (compact `[XXXXValue]` maps included; dummy entries may repeat). CiA 301 does not forbid it, but it is usually a mistake |
| COB001 | error | CAN-ID of a COB-ID parameter needs more than 11 bits, but bit 29 (29-bit CAN-ID) is not set. Covers SYNC, TIME, EMCY, SDO and PDO (0x1005, 0x1012, 0x1014, 0x1200-0x12FF, 0x1400-0x15FF, 0x1800-0x19FF); `$NODEID` formulas are evaluated for the DCF node-ID, or for every node-ID 1..127 in an EDS, and the message names the affected node-IDs. Communication objects that are switched off are skipped |
| COB002 | warning | COB-ID parameter uses a CAN-ID that CiA 301 restricts (0x000-0x07F, 0x101-0x180, 0x581-0x5FF, 0x601-0x67F, 0x6E0-0x6FF, 0x701-0x7FF). The CAN-IDs of the default SDO are allowed in their own direction: 0x600 + node-ID in sub-index 1 and 0x580 + node-ID in sub-index 2, in 0x1200 for the node itself and in an SDO client for any node |
| COB003 | warning | Two communication objects of the device use the same CAN-ID and at least one of them sends it. CAN-IDs of other nodes are not compared |
| MND001 | error | Mandatory section missing (`[FileInfo]`, `[DeviceInfo]`, `[MandatoryObjects]`, DCF `[DeviceComissioning]`) |
| MND002 | warning | Mandatory `[FileInfo]`/`[DeviceInfo]`/`[DeviceComissioning]` entry missing or empty |
| MND003 | error/warning | Entry value has the wrong type/format (UNSIGNED8/16/32, BOOLEAN 0/1, `X.Y`, `hh:mm(AM\|PM)`, `mm-dd-yyyy`, max. length, Granularity 0..64, Baudrate). `FileVersion`/`FileRevision`: warning only for a genuine major.minor form (`1.0`, `1,0`); hex and signed literals are errors |
| MND004 | warning | No `BaudRate_xxx=1` |
| MND005 | error/warning | `VendorNumber`/`ProductNumber`/`RevisionNumber` differ from `[1018subN]` (`ParameterValue` on DCF, otherwise `DefaultValue`; padded names such as `[1018sub01]` count); more PDOs described than `NrOfRxPDO`/`NrOfTxPDO` |
| MND006 | warning | `VendorNumber` is 0: a placeholder that identifies no manufacturer |
| DCF001 | warning | DCF without configured `NodeID` |
| DCF002 | error | DCF `NodeID` outside 1..127 |
| DCF003 | warning | DCF has both `[DeviceComissioning]` and `[DeviceCommissioning]`; the normative single-`m` section is read, the other is ignored (like `DcfReader`) |
| REF001 | error | Object or sub-index of the DCF is not in the EDS. Not reported when the EDS describes modules, nor for A000h-AFFFh with dynamic channels |
| REF002 | warning | Objects or sub-indices of the EDS are missing in the DCF (one finding for all objects, one per object for its sub-indices) |
| REF003 | error | `ObjectType` or `DataType` differs from the EDS |
| REF004 | warning | `AccessType` or `PDOMapping` differs from the EDS |
| REF005 | warning | `DefaultValue`, `LowLimit` or `HighLimit` differs from the EDS; compared as numbers, a `$NODEID` formula with the node-ID of the DCF |
| REF006 | error | `ParameterValue` outside the limits of the EDS, unless `VAL004` reports the value for the limits of the DCF itself |
| REF007 | error | `VendorNumber` or `ProductNumber` differs: the EDS describes another device, and the objects are not compared |
| REF008 | warning | `RevisionNumber` differs from the EDS |
| REF009 | error | `Baudrate` of the DCF is not among the rates of the EDS |
| `INI_*`, `INVALID_*`, … | warning | EdsDcfNet reader diagnostics, reported with their `ParseDiagnosticCodes` code |
| LIB001 | warning | Reader diagnostic without a code (fallback) |
| LIB002 | error | EdsDcfNet reader aborted |
| LIB003 | error | Model validation issue without a code |
| FD_MANDATORY | error | Missing mandatory FD object |
| FD_TYPE | error | Incorrect FD object or element type |
| FD_LOGICAL_DEVICE | error | Invalid logical device count, slot or function bits |
| FD_RESERVED | error | Reserved FD object index or data type |
| FD_ATTRIBUTE | error | Missing or invalid FD XML attribute |
| FD_VALUE | error | Invalid FD element value |
| FD_PDO_PAIR | error | Missing or malformed PDO record pair |
| FD_PDO_PARAMETER | error | Invalid PDO communication parameter. Compatibility warns for [legacy TPDO templates](canopen-fd-conformance.md#audit-of-the-23-legacy-communication-findings). |
| FD_MAPPING | error | Invalid mapping, payload size or PDO permission |
| FD_BITRATE | error | Missing or unsupported FD bitrate selection |
| FD_CHANNEL | error | Invalid network variable channel |
| FD_PROFILE | error | Invalid CiA 401-F, 402-6, 406-F, 408-F, 410-F or 463-F device profile |
| FD_PROFILE_UNSUPPORTED | warning | No FD checks for the declared profile or version |
