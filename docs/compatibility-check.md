# Compatibility check

Is a new revision of a device description still compatible with the one that is in use? `CanOpenCompatibility` compares two revisions and rates what each change means for those who use the device. `edsdcf-check compatibility` does the same on the command line, so that a build can stop a change that breaks existing machines.

## Command line

```bash
edsdcf-check compatibility --baseline firmware-1.0.eds --candidate firmware-2.0.eds
edsdcf-check compatibility --baseline firmware-1.0.eds --candidate firmware-2.0.eds --fail-on review
edsdcf-check compatibility --baseline firmware-1.0.eds --candidate firmware-2.0.eds --format sarif -o compatibility.sarif
edsdcf-check compatibility --baseline firmware-1.0.eds --candidate firmware-2.0.eds --configuration machine-4711.dcf
edsdcf-check compatibility --list-rules
```

```
old.eds -> new.eds: NOT COMPATIBLE
  breaking CMP004 0x2000:01 Pressure: DataType UNSIGNED16 -> UNSIGNED32. Length or meaning of the bytes differs, so existing reads and writes fail or give wrong values.
  review CMP009 0x2002 Maximum: HighLimit 1000 -> 500. Values that were allowed may now be refused.
  extension CMP022 0x2005 Ramp: Object, sub-object or entry added. Existing accesses are not affected.

3 change(s): 1 breaking, 1 to review, 1 extension(s), 0 editorial.
```

Two device descriptions (`.eds`, `.xdd`) or two configurations (`.dcf`, `.xdc`) can be compared.

| Option | Meaning |
|---|---|
| `--baseline <file>` | The revision that is in use |
| `--candidate <file>` | The revision that is to replace it |
| `--configuration <file>` | Also rate the changes for a node that uses the device (`.dcf`, `.xdc`); can be given more than once |
| `--fail-on breaking\|review\|never` | Exit code 1 from this rating on, default `breaking` |
| `--format text\|json\|sarif`, `--json` | Report format, default `text` |
| `-o`, `--output <file>` | Write the report to a file |
| `-q`, `--quiet` | Only list breaking changes and those to review |
| `--list-rules` | Print every rule with its rating (`--format json` for JSON) |

Exit codes: `0` no change as severe as `--fail-on`, `1` at least one, `2` usage or I/O problem.

A value the reader had to replace, such as a malformed number, is reported as a warning on stderr with file and line (not with `-q`).

In SARIF every result lies in the candidate, the file a pull request changes: breaking changes are errors, changes to review warnings, all others notes. For an EDS or DCF the result has the line of the entry. A folder that is called `compatibility` is still checked with `edsdcf-check ./compatibility`.

### For concrete machines

Whether a change breaks a machine depends on what the machine uses. With `--configuration`, two device descriptions are compared as before, and then every change is rated again for each configuration: with the values it sets, its PDOs and SRDOs, its node-ID and its bit rate.

```bash
edsdcf-check compatibility --baseline valve-1.0.eds --candidate valve-2.0.eds \
  --configuration line-1/valve.dcf --configuration line-2/valve.dcf
```

```
line-1/valve.dcf: NOT COMPATIBLE
  breaking CMP031 0x2002 Spool stroke limit: HighLimit 1000 -> 500. The value of the configuration is outside the new limits, so the device may refuse it.
  review CMP036 0x2001 Ramp time: DefaultValue 100 -> 150. The configuration still writes the old default value; decide whether the node is to use the new one.

13 change(s): 1 breaking, 1 to review, 3 extension(s), 8 editorial.
```

`--fail-on` then looks at the configurations only: a removed object that none of them uses does not stop the build. The text report lists what is breaking or to review for a configuration, JSON has all changes under `configurations`, and the SARIF results are those of the configurations. A configuration of another vendor or product is a warning on stderr.

A configuration does not say what a control program reads or writes by SDO. An object that is gone and that the configuration does not use is therefore still to be reviewed (CMP033).

### In a pull request

```yaml
- uses: actions/checkout@v4
  with:
    fetch-depth: 0
- run: dotnet tool install --global EdsDcfNet.Checker
- run: git show "origin/${{ github.base_ref }}:device.eds" > "$RUNNER_TEMP/baseline.eds"
- run: edsdcf-check compatibility --baseline "$RUNNER_TEMP/baseline.eds" --candidate device.eds
```

## Library

```csharp
using EdsDcfNet;
using EdsDcfNet.Compatibility;

var findings = CanOpenCompatibility.Compare(
    CanOpenFile.Eds.ReadFile("firmware-1.0.eds"),
    CanOpenFile.Eds.ReadFile("firmware-2.0.eds"));

foreach (var finding in findings.Where(f => f.Impact == CompatibilityImpact.Breaking))
{
    Console.WriteLine(finding.ToDisplayString());
}
```

`CanOpenCompatibility.CompareFor(baseline, candidate, configuration)` rates the same changes for one configuration. A second overload of `Compare` takes two `DeviceConfigurationFile` instances. Each `CompatibilityFinding` has its `Rule`, the place (`Index`, `SubIndex`, `Attribute`) and both values. `Rule.Affected` names who is affected: the control program, existing configurations, commissioning, service or the manufacturer. `CompatibilityRules.All` lists the rules.

### PDO mapping granularity

Classic EDS, DCF, XDD and XDC use bit counts. When both revisions are
CANopen FD, the comparison follows the [FD validator's unit rules](reading-and-writing-xdd-xdc-files.md#identity-and-capacity-checks).
Values 1–7 count bytes. Multiples of eight from 16 to 64 count bits.
The value 8 can mean either one byte or eight bytes. The comparison
keeps the original numbers in the finding and leaves the models unchanged.

| FD change | Rating | Reason |
| --- | --- | --- |
| 8 → 8 | No finding | The declaration is unchanged. |
| 1 ↔ 8 or 8 ↔ 16 | Review (CMP021) | The meaning of 8 affects the result. Check the manufacturer's units. |
| 2 ↔ 16 | Review (CMP021) | Both express a 16-bit step. Only the notation may have changed. |
| 16 → 3 | Breaking (CMP020) | The step increases from 16 to 24 bits. |
| 3 → 16 | Extension (CMP027) | A finer step becomes available. |
| 8 → 0 or 0 → 8 | Breaking or extension respectively | Zero fixes the mapping regardless of the unit. |

A changed declaration outside the accepted FD range also requires review.
Validate both files separately to identify invalid values.

## Ratings and rules

- **breaking**: something that worked with the baseline no longer works.
- **review**: it depends on the use of the device whether the change matters.
- **extension**: the device can do more than before.
- **editorial**: text or structure only, the device behaves the same.

| Code | Rating | Change | Why |
|---|---|---|---|
| CMP001 | breaking | Object or sub-object removed | Every access to it now ends with an SDO abort. |
| CMP002 | breaking | Object type changed | The object has another structure, so its sub-indices no longer mean the same. |
| CMP003 | review | ARRAY and RECORD exchanged | The access on the bus stays the same, but tools may present or generate the object differently. |
| CMP004 | breaking | Data type changed | Length or meaning of the bytes differs, so existing reads and writes fail or give wrong values. |
| CMP005 | breaking | Read access lost | Reading the value now ends with an SDO abort. |
| CMP006 | breaking | Write access lost | Writing the value now ends with an SDO abort, also while a stored configuration is downloaded. |
| CMP007 | review | Kind of access changed | Reading and writing still work, but a constant may now change or a value may have become constant. |
| CMP008 | breaking | No longer mappable | A PDO or SRDO that carries the object can no longer be configured. |
| CMP009 | review | Limits narrowed | Values that were allowed may now be refused. |
| CMP010 | review | Default value changed | A device that was never configured for this value now behaves differently. |
| CMP011 | breaking | Identity of the device changed | A master that checks the device type, vendor or product refuses the device. |
| CMP012 | review | Revision number changed | A master that checks the exact revision refuses the device; otherwise the new number is expected. |
| CMP013 | breaking | PDO or SRDO layout changed | The bytes of the frame no longer carry what the other side expects. |
| CMP014 | review | Transmit PDO carries more | The known objects stay in place, but the frame is longer than a receiver may expect. |
| CMP015 | breaking | COB-ID changed | The message is sent or expected under another CAN-ID, so it no longer reaches the other side. |
| CMP016 | review | Communication setting changed | Messages may come at other times or another number of them. |
| CMP017 | review | Configured value changed | The node is set up differently. |
| CMP018 | review | Special handling changed | A tool may now skip the object while it downloads or reads a configuration, or no longer skip it. |
| CMP019 | review | Safety-related attribute changed | The assignment of the inverted data differs; check the safety configuration. |
| CMP020 | breaking | Capability of the device dropped | A network that uses it no longer works with the device. |
| CMP021 | review | Capability of the device changed | It depends on the use of the capability whether the change matters. |
| CMP022 | extension | Object, sub-object or entry added | Existing accesses are not affected. |
| CMP023 | extension | Access extended | What was possible stays possible. |
| CMP024 | extension | Now mappable | The object can be carried in a PDO or SRDO it could not be carried in before. |
| CMP025 | extension | Limits widened | All values that were allowed stay allowed. |
| CMP026 | extension | Unused PDO or SRDO entry changed | The frame did not carry this entry before. |
| CMP027 | extension | Capability of the device added | What was possible stays possible. |
| CMP028 | editorial | Text changed | Only text for people differs. |
| CMP029 | editorial | No effect on the bus | The description is organised differently, the device behaves the same. |

These rules rate a change for one configuration of the device (`--configuration`, `CompareFor`):

| Code | Rating | Change | Why |
|---|---|---|---|
| CMP030 | breaking | Configured value can no longer be written | The configuration sets this value, and its download now ends with an SDO abort. |
| CMP031 | breaking | Configured value no longer allowed | The value of the configuration is outside the new limits, so the device may refuse it. |
| CMP032 | breaking | Used PDO or SRDO no longer works | A PDO or SRDO this configuration uses can no longer be set up, or its bytes mean something else. |
| CMP033 | review | Not used by the configuration | The configuration does not depend on it; only a program that accesses the object by SDO is affected. |
| CMP034 | editorial | Set by the configuration | The configuration writes its own value, which works as before. |
| CMP035 | editorial | Not used by the node | Neither the PDOs and SRDOs of the configuration nor its bit rate depend on it. |
| CMP036 | review | Configured value was the default | The configuration still writes the old default value; decide whether the node is to use the new one. |

Details:

- Values are compared as numbers: `100` and `0x64` are the same, and a `$NODEID` formula is evaluated for the first and the last node-ID. Between two configurations that both state a node-ID, a formula counts with its value for that node: `$NODEID+0x80` and `0x85` have the same effect on node 5 (CMP029).
- A limit that says what the data type says anyway is no narrower than none.
- Of a PDO or SRDO mapping the entries that sub-index 0 counts are compared. One more object at the end of a transmit PDO is a change to review; a receive PDO that expects more bytes than before is breaking, because the device refuses the shorter frame.
- An entry of `[DummyUsage]` that is no longer supported is rated like an object that is no longer mappable.
- In XDD and XDC the firmware version is the revision, also when it is no number.
- Spaces around a string value belong to the value.
- A PDO whose sub-index 0 is 254 or 255 is a multiplexed one and counts as used without any entry, so another mode is breaking. Of its entries, only the first one of a transmit PDO with 255 counts, the object that is sent.
- Changing the COB-ID of a message that was not in use is a change to review. Bit 31 marks such a message, except for TIME (`1012h`), where bit 31 makes the device a consumer and bit 30 a producer, and for SYNC (`1005h`), where bit 31 has no meaning. Whether a transmit PDO can be requested by a remote frame (bit 30) is a change to review as well.
- Between two configurations, the configured values decide which PDOs and COB-IDs are compared. The files of a DOMAIN are configured values too.

- For a configuration, only values of objects that can be written count, because some tools note a value for every object. A new data type of the same length keeps a value that fits both types. Limits of an object that a receive PDO writes stay to be reviewed.
- What the communication profile defines (`1000h` to `1FFFh`, apart from PDOs and SRDOs) is used without any configuration, so its loss stays breaking.
- A configuration that does not state its bit rate or node-ID is rated for all of them. If a node-ID is missing or only assumed, formula-dependent PDO/SRDO usage is conservatively evaluated for every possible node-ID (1–127); the rating includes any object or direction used by any of those nodes. A stated node-ID is evaluated exactly. Mapping layout changes are also rated for each possible node independently when a mapping count or entry depends on the node-ID; the most severe applicable rating is retained. For a selected configuration, a mapping layout change is rated against the frame activity for that same node-ID, rather than combining activity for one possible node with a layout change for another.

## CANopen FD data elements and channels

Both `Compare` overloads and `CompareFor` report changes to an FD element's
`unit` and `modification` as CMP021 (Review). An omitted modification flag
is distinct from explicit false. Equivalent XML Boolean spellings compare
equal. No physical unit conversion is assumed.

For two FD files, `networkVariableChannel_A000` identifies the declarations
starting at A000h. Each CMP021 finding shows the before and after ranges,
data type, maximum number, address offset, byte alignment and USDO, PDO and
SRDO rights. Reordering the declarations alone produces no finding. Moving
a start index reports the old and new locations separately. The advertised
channel count is compared independently. A configuration alone cannot tell
whether an application uses a particular channel.

## What is not compared

File information, comments, modules, classic dynamic channels, tools, the commissioning data of a DCF and entries the library does not interpret. The result is what can be read from the two files: a device can change its behaviour without any change in its description.
