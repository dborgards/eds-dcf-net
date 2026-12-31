# API overview

This page is the usage overview for EdsDcfNet v1.18.0: entry points, options, validation, and the data models. The [API](api/index.md) tab is generated from the XML documentation comments, one page per public type, and is the complete member list.

Use the format-specific entry points on the static `CanOpenFile` class for file operations and the typed and string extension methods on `ObjectDictionary` for individual values.

The generated pages for the types named below are:

| Type | Generated page |
|------|----------------|
| `CanOpenFile` | [CanOpenFile](api/EdsDcfNet/CanOpenFile.md) |
| `CanOpenFileOptions` | [CanOpenFileOptions](api/EdsDcfNet/CanOpenFileOptions.md) |
| `CanOpenWriteOptions` | [CanOpenWriteOptions](api/EdsDcfNet/CanOpenWriteOptions.md) |
| `ObjectDictionary` | [ObjectDictionary](api/EdsDcfNet/Models.ObjectDictionary.md) |
| `ObjectDictionaryExtensions` | [ObjectDictionaryExtensions](api/EdsDcfNet/Extensions.ObjectDictionaryExtensions.md) |
| `CanOpenValueConverter` | [CanOpenValueConverter](api/EdsDcfNet/Utilities.CanOpenValueConverter.md) |
| `CanOpenModelValidator` | [CanOpenModelValidator](api/EdsDcfNet/Validation.CanOpenModelValidator.md) |
| `CanOpenIniValidator` | [CanOpenIniValidator](api/EdsDcfNet/Validation.CanOpenIniValidator.md) |
| `CanOpenDeviceProfiles` | [CanOpenDeviceProfiles](api/EdsDcfNet/Validation.CanOpenDeviceProfiles.md) |

---

## `CanOpenFile` — Main Entry Point

`CanOpenFile` is a **static class** with no state. For new code, use the format entry points below instead of the legacy `Read*` / `Write*` / `EdsToDcf` facade methods (all legacy `Read*` / `Write*` overloads are advisory `[Obsolete]`; the timestamp-taking `EdsToDcf` shim remains non-obsolete).

```csharp
using EdsDcfNet;
```

| Entry point | Model type | Example |
|-------------|------------|---------|
| `CanOpenFile.Eds` | `ElectronicDataSheet` | `CanOpenFile.Eds.ReadFile("device.eds")` |
| `CanOpenFile.Dcf` | `DeviceConfigurationFile` | `CanOpenFile.Dcf.WriteFile(dcf, "out.dcf")` |
| `CanOpenFile.Cpj` | `NodelistProject` | `CanOpenFile.Cpj.ReadFile("network.cpj")` |
| `CanOpenFile.Xdd` | `ElectronicDataSheet` | `CanOpenFile.Xdd.ReadFile("device.xdd")` |
| `CanOpenFile.Xdc` | `DeviceConfigurationFile` | `CanOpenFile.Xdc.ReadFile("device.xdc")` |

---

## Format Entry Point Methods

Each format entry point (`Eds`, `Dcf`, `Cpj`, `Xdd`, `Xdc`) exposes the same read/write surface. Replace `Eds` with the appropriate entry point for other formats.

### Read Methods

```csharp
TModel ReadFile(string filePath, CanOpenFileOptions? options = null)
Task<TModel> ReadFileAsync(string filePath, CanOpenFileOptions? options = null, CancellationToken cancellationToken = default)
TModel ReadString(string content, CanOpenFileOptions? options = null)
TModel ReadStream(Stream stream, CanOpenFileOptions? options = null)
Task<TModel> ReadStreamAsync(Stream stream, CanOpenFileOptions? options = null, CancellationToken cancellationToken = default)
```

| Method | Description |
|--------|-------------|
| `ReadFile` | Reads and parses a file from disk |
| `ReadFileAsync` | Asynchronous file read |
| `ReadString` | Parses from a string (useful for unit tests or in-memory processing) |
| `ReadStream` | Parses from a stream; **does not dispose** the stream |
| `ReadStreamAsync` | Asynchronous stream read; **does not dispose** the stream |

**Throws:** `EdsParseException` on parse errors, `IOException` on file access errors

### Read Methods with Parse Diagnostics (v1.13.0)

```csharp
CanOpenReadResult<TModel> ReadFileWithDiagnostics(string filePath, CanOpenFileOptions? options = null)
Task<CanOpenReadResult<TModel>> ReadFileWithDiagnosticsAsync(string filePath, CanOpenFileOptions? options = null, CancellationToken cancellationToken = default)
CanOpenReadResult<TModel> ReadStringWithDiagnostics(string content, CanOpenFileOptions? options = null)
CanOpenReadResult<TModel> ReadStreamWithDiagnostics(Stream stream, CanOpenFileOptions? options = null)
Task<CanOpenReadResult<TModel>> ReadStreamWithDiagnosticsAsync(Stream stream, CanOpenFileOptions? options = null, CancellationToken cancellationToken = default)
```

Same lenient parsing as the plain read methods, but every silent repair is reported as a `ParseDiagnostic` alongside the model. See [Error Handling](error-handling.md#parse-diagnostics-v1130).

**Input size limit:** All read methods apply a default limit of **10 MiB** (`CanOpenFileOptions.Default`). Override with `CanOpenFileOptions`:

```csharp
var xdd = CanOpenFile.Xdd.ReadFile(
    "large-device.xdd",
    new CanOpenFileOptions { MaxInputSize = 50L * 1024 * 1024 });
```

---

### Write Methods

```csharp
void WriteFile(TModel model, string filePath)
void WriteFile(TModel model, string filePath, CanOpenWriteOptions? options)
void WriteStream(TModel model, Stream stream)
void WriteStream(TModel model, Stream stream, CanOpenWriteOptions? options)
Task WriteFileAsync(TModel model, string filePath, CancellationToken cancellationToken = default)
Task WriteFileAsync(TModel model, string filePath, CanOpenWriteOptions? options, CancellationToken cancellationToken = default)
Task WriteStreamAsync(TModel model, Stream stream, CancellationToken cancellationToken = default)
Task WriteStreamAsync(TModel model, Stream stream, CanOpenWriteOptions? options, CancellationToken cancellationToken = default)
string WriteToString(TModel model)
string WriteToString(TModel model, CanOpenWriteOptions? options)
```

| Method | Description |
|--------|-------------|
| `WriteFile` / `WriteStream` | Serializes to file or stream (UTF-8 without BOM) |
| `WriteFileAsync` / `WriteStreamAsync` | Asynchronous write |
| `WriteToString` | Serializes to a .NET string |

**Throws:** Format-specific write exceptions (`EdsWriteException`, `DcfWriteException`, `CpjWriteException`, `XddWriteException`, `XdcWriteException`), all derived from `WriteException`; `ModelValidationException` when `CanOpenWriteOptions.Validated` is used and the model is invalid; `ArgumentNullException` for a null model; `IOException` on file access errors. Read-only destinations are rejected; the format write exception carries an inner `UnauthorizedAccessException`. See [File-write guarantees](#file-write-guarantees) for replacement, permissions, symbolic links, and fallback behavior.

**Pre-write validation:**

```csharp
CanOpenFile.Dcf.WriteFile(dcf, "updated.dcf", CanOpenWriteOptions.Validated);
```

Stream write overloads do **not** dispose output streams — the caller owns stream lifetime.

### Check which EDS and DCF keys are writable

Editors can ask the target writer whether it supports a model-backed INI key
before offering an edit. Both methods accept case-insensitive key names.

```csharp
var obj = eds.ObjectDictionary.Objects[0x2100];
bool canEditLimit = CanOpenFile.Eds.SupportsObjectKey(obj, "LowLimit");
bool canConfigure = CanOpenFile.Dcf.SupportsSubObjectKey(obj.SubObjects[0], "ParameterValue");
```

The methods follow the same CiA 306-1 Table 7 rules as `WriteToString` and
`UpdateString`. For example, an expanded ARRAY carries limits on its members.
A compact ARRAY can also carry them on its template. The reader copies both
limits to synthesized members 1 through 254 within the compact range. The
count at sub-index zero and explicit member sections keep their own limits.
Clearing `CompactSubObj` writes the inherited limits on each expanded member.
Compact name, value and denotation lists count populated sub-indices in
`NrOfEntries`, including preserved entries without a matching member. Empty
values, vendor keys and indices outside 1 through 254 do not add to the count.

A DOMAIN omits limits and
PDO mapping. A lenient read can still load unsupported values and report
`INI_OBJECT_KEY_NOT_SUPPORTED`.

Support describes the key in that section. Unset optional values can be
omitted, compact storage can represent a member implicitly, and validated
writes still check the model. A compact parent writes `SubNumber` only with
an expanded member above its compact range. Unknown and vendor keys return
false even when the file preserves them as remaining entries.

### Update an existing text in place (`UpdateString`)

**Comment handling since 1.21.0-beta.1 (EDS, DCF and CPJ).** Removing a section also
removes the uninterrupted block of comment lines directly above its header.
Version 1.20.0 kept that block. A blank line separates a preamble from the header.
For example, deleting `[2100]` below keeps `; apart` and removes the other three comments.

```ini
; apart

; in front
[2100]
; inside
ParameterName=Next
; after
```

Changing an object's index removes its old section and writes a new one. The new
section does not inherit the attached or internal comments. Editors that need to
preserve them should retain the original text and preview the difference before saving.

All five format entry points can apply a changed model to the **text it came from**.

```csharp
string UpdateString(string originalText, TModel model)
string UpdateString(string originalText, TModel model, CanOpenWriteOptions? options)
```

Pass the decoded text without a byte-order mark. The caller owns the original
encoding and byte-order mark. An unchanged model returns the same string
instance. The options overload applies the same model validation as
`WriteToString`, including for an unchanged model.

#### XDD and XDC

```csharp
var xdc = CanOpenFile.Xdc.ReadString(text);
xdc.DeviceCommissioning.NodeId = 42;
string updated = CanOpenFile.Xdc.UpdateString(text, xdc);
```

The updater compares the canonical XML before and after the edit and applies
the changes at their original character positions. Untouched text keeps its
declaration, prefixes, comments, processing instructions, whitespace and line
endings. A changed attribute keeps its delimiter and spacing. New attributes
go after existing attributes. Removing an attribute also removes its leading
separator. Object indices and sub-indices are matched by hexadecimal value.

A new child goes immediately before the next surviving sibling in writer
order, or at the end of the parent. Inserted siblings reuse the surrounding
indentation and the first line ending in the file, falling back to
`options.NewLine` when needed. Removing an element removes its own markup
and contents, leaving surrounding whitespace and comments in place.

After any change the updated XML is read and written again. If it cannot
represent the canonical model, the update throws `XddWriteException` or
`XdcWriteException`. This includes ambiguous edits to repeated elements.
Invalid input raises the same exception as `ReadString`.

Editing `DeviceInfo.OrderCode` updates the first order number. Editing
`RevisionNumber` updates the single numeric FW version or adds a missing one.
For multiple or nonnumeric firmware versions, edit `Versions` directly.
Conflicting list and scalar edits throw. The caller's lists stay unchanged.
A full write still uses the lists when present.

Even if the canonical XML is unchanged, the updater checks that edited access
types and defaults survive a read. An empty INI default may read back as
absent. Clearing an empty override still fails if a parameter would restore
a nonempty value.

You can keep using the EDS or DCF model after exporting it with `WriteToString`.
The XML reader groups objects by index. When the XML already has the requested
group counts and the object indices are unchanged, the updater preserves those
counts even if the original INI grouped objects differently.

If the XML already has `rw`, an unchanged `rwr` or `rww` from the INI reader
may stay projected as `rw`. Use `GetWriteDiagnostics` before exporting to
identify that loss of direction. Assigning directional access explicitly still
requires a linked parameter that encodes the direction. To remove an
inherited default, clear it on the parameter as well. Check other references
before editing a shared parameter. Use `PdoMappingMode` to restore TPDO or
RPDO explicitly. Switching `PdoMapping` off and on selects optional mapping.

When reading bytes with a legacy XML declaration such as `windows-1252` on
modern .NET, register the code page provider in the application before reading
with `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`.

#### EDS, DCF and CPJ

`WriteToString` writes the canonical form: hex values re-spelled (`0x00000001` becomes `0x1`), sections in the writer's order, comments and blank lines gone. `UpdateString` reads `originalText` with the defaults of `ReadString`, writes that model and `model` in canonical form, and applies only the **difference** of the two to the lines of `originalText`:

- An unchanged model returns `originalText` itself (the same instance). This holds for every file the reader accepts, including the shipped test fixtures.
- A changed value replaces only the value part of its line; key spelling, spacing around `=`, trailing white space and the line ending stay. A key the file omits (the writer emits a default) is inserted.
- A removed key loses its line. An added key goes after the nearest preceding key of its section that the text contains, else directly after the section header.
- When a replacement object starts supporting a previously unsupported key, the new object controls its value. For example, replacing an expanded ARRAY with a VAR without limits removes any old limit lines from the object section. Unrelated edits leave unsupported lines intact.
- A removed section loses its header, the comment block immediately above it, and its body. A blank line separates a preamble from the header. Comments attached to the next header stay. An added section goes after the nearest preceding section that the text contains, else at the end of the text.
- In EDS and DCF, numbered object links and their count keep decimal, hexadecimal or octal notation. The same applies to the DCF commissioning keys `NodeID`, `Baudrate`, `NetNumber` and `LSS_SerialNumber`. Hexadecimal digits keep the original width where possible. New keys use the canonical writer spelling.
- An explicitly empty `Line<n>=` in `[Comments]` is an empty string in `CommentLines`. Missing keys remain absent. Entries above the declared count stay in `RemainingEntries`.
- For a DOMAIN/non-DOMAIN object type change, an unchanged effective `AccessType` or `DataType` supplied by an implicit default is made explicit if the original key was missing or empty. Explicit values and unrelated lines retain their spelling.
- The unvalidated INI writer preserves non-zero `CompactSubObj` storage actually expanded by the lenient reader, even on a VAR where CiA 306 does not support it. This lets `UpdateString` expand or remove the object and its compact lists, or change its template without changing individual member values. Reader-expanded malformed DOMAIN templates keep their members in explicit sub-index sections, even when unsupported parent fields are cleared. During subsequent EDS/DCF text updates, stale consumed name, value and denotation list entries (including alternate numeric key spellings) that would override changed members are removed according to the reader’s list applicability, even after retyping to a supported object type. Unrelated entries and their spelling are preserved. Validated writes still reject the malformed object until corrected; a newly constructed malformed scalar does not acquire this preservation exception.
- If the compact template would recreate a member removed from a reader-expanded object, `UpdateString` throws `EdsWriteException` or `DcfWriteException` with the index and sub-index. Reduce `CompactSubObj` when removing the final member or clear it to write the remaining members explicitly. A newly constructed compact object may omit template members even when replacing an existing object.
- Everything else is kept byte for byte: comments, blank lines, order, casing, unknown sections and keys, mixed line endings. Inserted lines use the line ending of the line they follow; a text without a final line ending stays without one when lines are appended.
- Duplicate keys: the last occurrence (the one the reader uses) is edited. Duplicate sections are one section, as in the reader.
- A section or key that the reader accepts in a spelling the writer renames is found by its canonical name and edited under its own spelling; only inserted lines use the canonical spelling: `Dummy1` for `Dummy0001` in `[DummyUsage]`, module sections with leading zeros (`[M01SubExt06100]`), and in a DCF `[DeviceCommissioning]` for `[DeviceComissioning]`.
- A node-ID the reader only assumed (`DeviceCommissioning.IsNodeIdAssumed`) is not written, and a missing, empty or unreadable `NodeID` line stays as it is. Setting `NodeId`, also to `1`, writes it. Marking a stated node-ID as assumed removes its line. The same applies to `Baudrate`, `IsBaudrateAssumed` and `250`.
- After applying a difference, `UpdateString` checks the result: the updated text, read with the format's reader and written canonically, must equal the canonical text of `model` (same sections, keys and values; order and name casing ignored). If it does not, the method throws instead of returning a text that does not carry the model. The check does not run when the model carries no difference to the text.
- A DCF whose `NodeID` is outside 1..127 is accepted by the lenient reader and refused by `WriteToString`. `UpdateString` accepts the value the text already has, so such a file can be updated and the node id corrected; changing the node id to another out-of-range value throws `DcfWriteException` as in a normal write.

The method works on text. Encoding and byte-order mark stay with the caller (decode, pass the text without a leading U+FEFF, encode again the way the file was read); there are no file or stream overloads. `options` validates the model like `WriteToString`; `Encoding` does not apply, and `NewLine` is used only for a text that has no line ending at all.

**Throws:** `ArgumentNullException` for a null text or model; the reader's exception (for example `EdsParseException`) when `originalText` is not readable; `ModelValidationException` with `CanOpenWriteOptions.Validated`; the format write exception (`EdsWriteException`, `DcfWriteException`, `CpjWriteException`) for values the INI rules reject, and when the change cannot be applied to the text in place: the message names the first differing section or key and says that `WriteToString` writes the model in canonical form.

---

## File-write guarantees

`WriteFile` / `WriteFileAsync` normally serialize to a temporary file in the final target directory and then commit with a move or replacement. Failure or cancellation before that commit leaves the old target in place; temporary files are removed when possible. Atomic replacement ultimately depends on the filesystem, including network shares.

On the `net10.0` asset, symbolic links are resolved to their final target and kept intact, and existing Unix permission bits are preserved. A read-only target is rejected before byte serialization, temporary-file creation, or truncation (v1.16.0); public writers wrap the `UnauthorizedAccessException` in their format write exception. EDS/DCF/CPJ check before generating text; XDD/XDC may construct the XML document first.

The `netstandard2.0` asset uses an **in-place, non-atomic fallback** for Windows reparse points and existing Unix files on hosts without managed Unix-mode APIs. Serialization completes in memory before opening the target. An I/O failure after truncation can leave partial output. Async cancellation is checked before opening; copying and flushing after truncation deliberately finish without cancellation. See the repository's [file-write contract](file-write-contract.md) for the platform matrix.

---

## EDS-to-DCF Conversion

Conversion lives on the EDS entry point:

```csharp
DeviceConfigurationFile ConvertToDcf(
    ElectronicDataSheet eds,
    byte nodeId,
    ushort baudrate = 250,
    string? nodeName = null)

DeviceConfigurationFile ConvertToDcf(
    ElectronicDataSheet eds,
    byte nodeId,
    DateTime timestamp,
    ushort baudrate = 250,
    string? nodeName = null)
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `eds` | `ElectronicDataSheet` | — | Source EDS (not modified) |
| `nodeId` | `byte` | — | Node address, **must be 1–127** |
| `timestamp` | `DateTime` | `DateTime.UtcNow` | Used for generated DCF file metadata |
| `baudrate` | `ushort` | `250` | Baud rate in kbit/s |
| `nodeName` | `string?` | `null` | Human-readable node name |

**Returns:** A fully independent `DeviceConfigurationFile` (deep copy of EDS)

**Notes**

- `FileRevision` in the generated DCF is incremented from the source EDS, clamped at **255**
- Pass an explicit `timestamp` (typically `DateTime.UtcNow`) for deterministic output in tests
- `Description` is `DCF generated from {FileName}` after trimming `FileInfo.FileName`, or `DCF generated from EDS` when that name is missing or whitespace (v1.15.0)
- Conversion preserves `$NODEID` formulas and leaves `ParameterValue` unset when only `DefaultValue` is present. Pass `nodeId` to a [typed read](eds-to-dcf-conversion.md#nodeid-formula-evaluation) to evaluate the formula.
- `ConvertToDcf` throws `ArgumentOutOfRangeException` if `nodeId` is outside 1–127.

---

## Model Validation

```csharp
IReadOnlyList<ValidationIssue> Validate(ElectronicDataSheet eds)
IReadOnlyList<ValidationIssue> Validate(DeviceConfigurationFile dcf)
IReadOnlyList<ValidationIssue> Validate(NodelistProject cpj)

IReadOnlyList<ValidationIssue> Validate(ElectronicDataSheet eds, CanOpenValidationOptions? options)
IReadOnlyList<ValidationIssue> Validate(DeviceConfigurationFile dcf, CanOpenValidationOptions? options)
Task<IReadOnlyList<ValidationIssue>> ValidateAsync(ElectronicDataSheet eds, CanOpenValidationOptions? options, CancellationToken cancellationToken)
Task<IReadOnlyList<ValidationIssue>> ValidateAsync(DeviceConfigurationFile dcf, CanOpenValidationOptions? options, CancellationToken cancellationToken)

Task<IReadOnlyList<ValidationIssue>> ValidateAsync(ElectronicDataSheet eds, CancellationToken cancellationToken = default)
Task<IReadOnlyList<ValidationIssue>> ValidateAsync(DeviceConfigurationFile dcf, CancellationToken cancellationToken = default)
Task<IReadOnlyList<ValidationIssue>> ValidateAsync(NodelistProject cpj, CancellationToken cancellationToken = default)

void EnsureValid(ElectronicDataSheet eds)
void EnsureValid(DeviceConfigurationFile dcf)
void EnsureValid(NodelistProject cpj)

Task EnsureValidAsync(ElectronicDataSheet eds, CancellationToken cancellationToken = default)
Task EnsureValidAsync(DeviceConfigurationFile dcf, CancellationToken cancellationToken = default)
Task EnsureValidAsync(NodelistProject cpj, CancellationToken cancellationToken = default)
```

`Validate` / `ValidateAsync` return path-based `ValidationIssue` entries (empty list when valid). `EnsureValid` / `EnsureValidAsync` throw `ModelValidationException` when issues are found. Async overloads support cooperative cancellation.

Current checks include:
- Commissioning constraints (Node-ID range `1..127` for commissioned nodes; `NodeId == 0` accepted only when commissioning is omitted)
- Device info constraints (name/order-code length, granularity limit)
- Object dictionary consistency (list membership, duplicates, missing entries)
- Object-level constraints (object type validity, parameter-name length, SubNumber mismatch)

Stricter CiA 306 checks are opt-in through `CanOpenValidationOptions` (v1.14.0 / v1.15.0). `null` options are the same as `CanOpenValidationOptions.Default`. Default `Validate` and `CanOpenWriteOptions.Validated` do not enable these sets. Since v1.16.0, set `CanOpenWriteOptions.ValidationOptions` together with `ValidateBeforeWrite = true` to select them for writes. `CanOpenValidationOptions.Strict` enables all of them. The async overloads that take options have no default on the cancellation token, so `ValidateAsync(model, default)` still means the token overload.

| Property | `ValidationIssue.Code` | What it checks |
|----------|------------------------|----------------|
| `CheckSubNumberCount` | (no dedicated code) | `SubNumber` equals the described sub-indexes including `00h` and excluding `FFh`. A `SubNumber` of 0 with only sub-index `00h` is reported. Objects with a non-zero `CompactSubObj` are not reported. |
| `CheckValueRanges` | (no dedicated code) | `DefaultValue`, `LowLimit`, `HighLimit`, and `ParameterValue` fit the integer, BOOLEAN, or REAL `DataType`; `LowLimit` <= `HighLimit`; values lie inside the limits. `$NODEID` uses the DCF node-ID, or node-IDs 1 and 127 in an EDS and in a DCF that states none. |
| `RequireMandatoryEntries` | (no dedicated code) | 1000h, 1001h, and 1018h are present and listed in `MandatoryObjects`; every object and sub-object has a `ParameterName`; VAR entries have a `DataType` (including DEFSTRUCT members); `FileName`, `VendorName`, and `ProductName`; a configured DCF commissioning section. |
| `CheckObjectListRanges` | `OBJECT_LIST_INDEX_OUT_OF_RANGE` | `OptionalObjects` indexes in 1000h–1FFFh or 6000h–9FFFh; `ManufacturerObjects` indexes in 2000h–5FFFh. |
| `RequireIso646` | `ISO646_CHARACTER_NOT_ALLOWED` | EDS/DCF text the INI writer would produce is ISO/IEC 646 (7-bit) only. Off by default because this library writes UTF-8. |
| `CheckLineLength` | `LINE_TOO_LONG` | No EDS/DCF line longer than 255 characters. |
| `CheckObjectListEntries` | `INI_OBJECT_LIST_EXTRA_ENTRY` | A numbered object-list entry kept in `SectionRemainingEntries` would be written above `SupportedObjects` or replaced by a generated entry. |

A validated EDS or DCF write also reports, without an extra flag: reserved `ObjFlags` bits 2..31 (`INI_OBJ_FLAGS_RESERVED_BITS`; XDD/XDC allow bit 2 and report bits 3..31 as `XDD_OBJ_FLAGS_RESERVED_BITS`), comment lines longer than 249 characters (248 in `[MxComments]`), and `ParamRefd` / `UploadFile` / `DownloadFile` longer than 249 / 244 / 242 (`INI_VALUE_TOO_LONG`). Text that cannot round-trip is `INI_TEXT_NOT_ROUND_TRIPPABLE`.

```csharp
using EdsDcfNet.Validation;

var issues = CanOpenFile.Validate(dcf);
var strict = CanOpenFile.Validate(dcf, CanOpenValidationOptions.Strict);
foreach (var issue in issues)
    Console.WriteLine(issue);
```

---

## Raw INI validation (v1.16.0)

`CanOpenIniValidator` checks **EDS and DCF source text** for malformed structure, duplicate sections and keys, non-canonical section names, missing mandatory fields and invalid object values. The default scan runs only the generic source rules. Use `CanOpenIniValidationOptions` to include reader diagnostics, model findings or device-profile checks.

```csharp
using EdsDcfNet.Validation;

var findings = CanOpenIniValidator.ValidateFile("device.eds", CanOpenIniFormat.Eds);
foreach (var finding in findings)
    Console.WriteLine(finding.ToDisplayString());

var textFindings = CanOpenIniValidator.ValidateString(
    sourceText, CanOpenIniFormat.Dcf, sourceName: "import.dcf",
    cancellationToken: cancellationToken);
```

| Method | Result |
|--------|--------|
| `ValidateString(string text, CanOpenIniFormat format, string? sourceName = null, CancellationToken cancellationToken = default)` | `IReadOnlyList<IniValidationIssue>`; default source name `<memory>` |
| `ValidateFile(string filePath, CanOpenIniFormat format, CancellationToken cancellationToken = default)` | Same findings; format is explicit, not inferred from the extension |
| `ValidateString(string text, CanOpenIniFormat format, string? sourceName, CanOpenIniValidationOptions options, CancellationToken cancellationToken = default)` | Applies the supplied options. Pass `null` for the default source name |
| `ValidateFile(string filePath, CanOpenIniFormat format, CanOpenIniValidationOptions options, CancellationToken cancellationToken = default)` | Applies the supplied options to a file |

`IniValidationIssue` contains `Severity` (`IniValidationSeverity.Warning` / `Error`), stable `Code` (for example `VAL001`), `File`, nullable 1-based `Line`, `Section`, `Key`, `Value`, and `Message`. `ToDisplayString()` renders a compiler-style line. Findings are deduplicated and sorted by source line, severity, then code. File access errors and cancellation still throw.

The raw file scan uses `File.OpenText` and has no input-size limit or ISO-8859-1 fallback. If you need a specific encoding, decode the bytes and pass the resulting text to `ValidateString`. When enabled, the additional library pass on `ValidateFile` reopens the file with the format reader's default options.

### Rule catalog and severity overrides (v1.17.0)

`CanOpenValidationRuleCatalog.All` lists the rules. Use `TryGet(id, out var rule)` for a case-insensitive lookup. Each `ValidationRule` has an `Id`, `DefaultSeverity`, `Title`, and optional `SpecReference` and `HelpUri`. For a rule that can produce both warnings and errors, the catalog lists the higher severity. Read the finding's `Severity` for the actual occurrence.

Use `issue.Cause` to select a localized explanation without parsing `Message`.
For example, `PRF004.cia408-resolution-reserved` identifies the reserved CiA 408
resolution selector. `Code` remains `PRF004` for every profile coverage gap.
Severity overrides and `edsdcf-check.json` still use only the rule code.
Fall back to the rule code for unknown or null causes, including diagnostics
from optional library passes and issues constructed by callers.

`ValidationRule.Causes` lists the full identifiers. Use
`CanOpenValidationRuleCatalog.GetCauses(code)` for either INI or model codes.
The following stable suffixes follow the code and a dot. New causes may be added.

| Rule code | Cause suffixes |
| --- | --- |
| `INI001` | `malformed-section`, `missing-equals` |
| `INI002` | `duplicate-object`, `duplicate-section`, `duplicate-sub-index` |
| `INI003` | `duplicate-key` |
| `INI004` | `outside-section` |
| `OBJ001` | `invalid-number`, `unknown-type` |
| `OBJ002` | `invalid-number` |
| `OBJ003` | `undefined-basic-type`, `undefined-complex-type` |
| `OBJ004` | `data-type-missing` |
| `OBJ005` | `access-invalid`, `access-missing` |
| `OBJ006` | `compact-on-scalar`, `compact-with-sub-number`, `count-mismatch`, `count-missing`, `sub-indices-on-scalar`, `sub-number-too-small` |
| `OBJ007` | `highest-too-high`, `highest-too-low`, `sub-zero-missing` |
| `OBJ008` | `parent-missing` |
| `OBJ009` | `compact-count-invalid`, `pdo-mapping-invalid`, `sub-number-invalid` |
| `OBJ010` | `name-missing`, `name-too-long` |
| `OBJ011` | `padded-companion`, `padded-object`, `padded-sub-index` |
| `VAL001` | `invalid-literal`, `invalid-octal-digit`, `invalid-typed-value`, `out-of-range` |
| `VAL002` | `limits-reversed` |
| `VAL003` | `above-maximum`, `below-minimum` |
| `VAL004` | `above-maximum`, `below-minimum` |
| `VAL005` | `octal-literal` |
| `VAL006` | `non-numeric-limits` |
| `VAL007` | `hex-real` |
| `VAL008` | `above-compact-range`, `sub-index-missing` |
| `FRM001` | `invalid-operand`, `mixed-subtraction`, `syntax` |
| `FRM002` | `node-id-position` |
| `FRM003` | `non-integer` |
| `FRM004` | `result-overflow` |
| `FRM005` | `subtraction` |
| `FRM006` | `factor` |
| `STD001` | `data-type-mismatch` |
| `PRF001` | `cia401-array-count-missing`, `cia401-first-channel-missing`, `cia401-sub-index-missing`, `cia402-sub-index-missing`, `cia404-representation-missing`, `cia408-sub-index-missing`, `cia410-tpdo-missing`, `fd-description-missing`, `logical-description-missing`, `object-missing`, `sub-index-missing` |
| `PRF002` | `access-type`, `cia401-absent-function-pdo`, `cia401-additional-pdo`, `cia401-cob-id`, `cia401-pdo-highest`, `cia401-tpdo-reserved`, `cia406-cob-id`, `cia406-fd-safety-object`, `cia406-tpdo-reserved`, `cia410-cob-id`, `cia410-fd-safety-object`, `cia410-tpdo-reserved`, `cia450-cob-id`, `cia450-pdo-reserved`, `compact-count`, `data-type`, `default-value`, `mapping-count-fixed`, `mapping-count-range`, `mapping-word`, `object-type`, `optional-list-required`, `pdo-enabled`, `pdo-mapping`, `reserved-index`, `srdo-mapping` |
| `PRF003` | `cia401-channel-mismatch`, `cia401-channel-range`, `cia401-compact-count`, `cia401-error-behaviour`, `cia401-error-register`, `cia401-function-clear`, `cia401-interrupt-bits`, `cia401-no-function`, `cia401-output-error-mode`, `cia401-reserved-functions`, `cia401-si-unit`, `cia401-sync-overflow`, `cia402-drive-type`, `cia402-reserved-mode`, `cia402-reserved-mode-bit`, `cia402-unsupported-mode`, `cia402-version`, `cia404-alarm-type`, `cia404-and-group`, `cia404-controller-mode`, `cia404-controller-output`, `cia404-decimal-digits`, `cia404-error-behaviour`, `cia404-error-register`, `cia404-euromap-code`, `cia404-euromap-selector`, `cia404-fault-mode`, `cia404-filter-type`, `cia404-function-clear`, `cia404-no-function`, `cia404-operating-mode`, `cia404-reserved-bits`, `cia404-reserved-functions`, `cia404-si-unit`, `cia404-teds-command`, `cia406-alarm-bits`, `cia406-capability-bits`, `cia406-device-type`, `cia406-direction-bits`, `cia406-encoder-class`, `cia406-error-behaviour`, `cia406-fd-safety`, `cia406-high-resolution-position`, `cia406-high-resolution-required`, `cia406-no-alarms`, `cia406-no-warnings`, `cia406-operating-bits`, `cia406-parameter-count`, `cia406-position-source`, `cia406-revolution-count`, `cia406-rotary-position`, `cia406-serial-mismatch`, `cia406-srdo-capability`, `cia406-tpdo-highest`, `cia406-unsupported-bits`, `cia406-warning-bits`, `cia408-control-mode-conflict`, `cia408-control-mode-reserved`, `cia408-error-behaviour`, `cia408-error-count`, `cia408-mode-source-reserved`, `cia408-process-count`, `cia408-reserved-device-bit`, `cia410-device-type`, `cia410-error-behaviour`, `cia410-operating-bits`, `cia410-resolution`, `cia410-safety-count`, `cia410-tpdo-highest`, `cia450-baud-rate`, `cia450-device-type`, `cia450-error-behaviour`, `cia450-error-register`, `cia450-pdo-highest`, `cia450-reserved-value`, `fd-description-excess`, `fd-device-count`, `fd-encoder-declaration`, `fd-inclinometer-declaration`, `first-profile-mismatch`, `highest-sub-index`, `logical-description-gap`, `profile-override-mismatch`, `single-logical-device`, `sub-index-excess` |
| `PRF004` | `cia401-generic-only`, `cia408-control-mode-unknown`, `cia408-pq-conflict`, `cia408-resolution-reserved`, `device-type-unreadable`, `fd-encoder-unresolved`, `logical-functions-unreadable`, `no-usable-logical-device`, `profile-unsupported` |
| `LST001` | `count-invalid`, `count-mismatch`, `count-missing` |
| `LST002` | `section-missing` |
| `LST003` | `object-unlisted` |
| `LST004` | `duplicate-listing` |
| `LST005` | `mandatory-object-misplaced`, `mandatory-object-missing` |
| `LST006` | `index-invalid`, `position-invalid` |
| `LST007` | `wrong-list` |
| `PDO001` | `dummy-type-invalid`, `object-missing` |
| `PDO002` | `dummy-in-tpdo`, `not-mappable`, `rpdo-process-input`, `rpdo-read-only`, `tpdo-process-output`, `tpdo-write-only` |
| `PDO003` | `compact-count-length`, `data-type-length`, `dummy-length` |
| `PDO004` | `length-exceeded` |
| `PDO005` | `object-repeated` |
| `COB001` | `identifier-too-long` |
| `COB002` | `restricted-identifier` |
| `COB003` | `identifier-repeated` |
| `MND001` | `commissioning-missing`, `device-info-missing`, `file-info-missing`, `mandatory-objects-missing` |
| `MND002` | `eds-version-defaulted`, `entry-empty`, `entry-missing` |
| `MND003` | `baud-rate-unsupported`, `boolean`, `commissioning-spelling`, `date-format`, `eds-version-format`, `granularity-range`, `manager-boolean`, `text-too-long`, `time-format`, `unsigned16`, `unsigned32`, `unsigned8`, `version-byte`, `version-major-minor`, `version-major-overflow` |
| `MND004` | `no-baud-rate` |
| `MND005` | `identity-mismatch`, `pdo-count` |
| `MND006` | `vendor-id-zero` |
| `DCF001` | `node-id-missing` |
| `DCF002` | `node-id-invalid` |
| `DCF003` | `duplicate-commissioning` |
| `REF001` | `object-unknown`, `sub-index-unknown` |
| `REF002` | `objects-missing`, `sub-indices-missing` |
| `REF003` | `data-type`, `object-type` |
| `REF004` | `access-type`, `pdo-mapping` |
| `REF005` | `default-value`, `high-limit`, `low-limit` |
| `REF006` | `above-maximum`, `below-minimum` |
| `REF007` | `product-number`, `vendor-number` |
| `REF008` | `revision-number` |
| `REF009` | `baud-rate-unsupported` |
| `INI_TEXT_NOT_ROUND_TRIPPABLE` | `empty`, `outer-whitespace`, `key-delimiter`, `key-comment`, `section-delimiter`, `control-character` |
| `XDD_LEXICAL_VALUE_INVALID` | `empty-access-list`, `enumeration`, `schema-type` |

```csharp
using System.Collections.Generic;
using EdsDcfNet.Validation;

var options = new CanOpenIniValidationOptions
{
    IncludeReaderDiagnostics = true,
    IncludeModelValidation = true,
    SeverityOverrides = new Dictionary<string, IniValidationSeverity?>
    {
        ["VAL005"] = IniValidationSeverity.Error, // Treat an octal value such as 010 as an error.
        ["LST007"] = null                         // Suppress the wrong-object-list warning.
    }
};
var findings = CanOpenIniValidator.ValidateFile("device.eds", CanOpenIniFormat.Eds, options);
```

Both passes are off by default. The library matches override IDs case-insensitively and applies them to findings from all enabled passes. An unused ID has no effect.

| Option | Findings added |
|--------|----------------|
| `IncludeReaderDiagnostics` | Reader diagnostics keep their codes, such as `INVALID_NODE_ID`. Info and warning diagnostics become INI warnings. A diagnostic without a code uses `LIB001`. |
| `IncludeModelValidation` | Runs default model validation. Issues keep their code or use `LIB003` when absent. The raw checks cover `ObjectDictionary.*` paths, so those model issues are skipped. |

If the reader aborts during either pass, the report includes `LIB002` alongside the raw findings. To run these checks from a shell, see [Command-line Checker](command-line-checker.md).

### DCF against its EDS

Set `DataSheet` to the EDS a DCF is based on to check the DCF against it (`REF001` to `REF009`). The check is off by default and has no effect on an EDS. The library does not follow `LastEDS`; the caller decides which file to use.

| Property | Type | Default | Effect |
|---|---|---|---|
| `DataSheet` | `ElectronicDataSheet?` | `null` | The EDS to check a DCF against. |
| `DataSheetName` | `string?` | `null` | The name of the EDS in the messages. |

```csharp
using EdsDcfNet;
using EdsDcfNet.Validation;

var options = new CanOpenIniValidationOptions
{
    DataSheet = CanOpenFile.Eds.ReadFile("device.eds"),
    DataSheetName = "device.eds",
};
var findings = CanOpenIniValidator.ValidateFile("node.dcf", CanOpenIniFormat.Dcf, options);
```

Only contradictions are reported. An entry the DCF leaves out is no finding, names are not compared, and values are compared as numbers of their data type. When vendor or product number differ, the objects are not compared.

### Configuration file (`CanOpenValidationConfiguration`)

`CanOpenValidationConfiguration` reads the JSON file that `edsdcf-check --config` reads (severity map, `exclude` globs, `overrides` with `files` globs), so an application can judge a file exactly like the tool. The format is described in [Command-line Checker](command-line-checker.md#per-rule-and-per-file-settings). Instances are immutable.

| Member | Purpose |
|--------|---------|
| `DefaultFileName` | `"edsdcf-check.json"`, the name `FindFile` looks for |
| `Empty` | A configuration without rules |
| `BaseDirectory` | Full path of the directory that globs are relative to |
| `Parse(string json, string baseDirectory)` | Reads JSON text. Throws `FormatException` for invalid content |
| `LoadFile(string path)` | Reads a UTF-8 file. Its directory becomes the base directory. I/O exceptions are not caught |
| `FindFile(string deviceFilePath)` | Looks for `DefaultFileName` in the directory of the file (or in the directory itself), then in each parent. Returns the full path or `null` |
| `IsExcluded(string file)` | Whether `file` matches an `exclude` glob |
| `GetSeverityOverrides(string file)` | The top-level `severity`, then each matching override in order |
| `Apply(string file, CanOpenIniValidationOptions options)` | A copy of `options` with the configuration's overrides for `file`. The overrides already in `options` are applied on top and win |

```csharp
using EdsDcfNet.Validation;

var path = "devices/legacy/drive.eds";
var configFile = CanOpenValidationConfiguration.FindFile(path);
var configuration = configFile is null
    ? CanOpenValidationConfiguration.Empty
    : CanOpenValidationConfiguration.LoadFile(configFile);

if (!configuration.IsExcluded(path))
{
    var options = configuration.Apply(path, new CanOpenIniValidationOptions
    {
        IncludeReaderDiagnostics = true,
        IncludeModelValidation = true,
    });
    var findings = CanOpenIniValidator.ValidateFile(path, CanOpenIniFormat.Eds, options);
}
```

Globs are case-insensitive. They match the path relative to `BaseDirectory` with `/` as separator, or the full path when the file is not below that directory. The tool does not search for the file on its own; it reads the file given with `--config`.

### Device profile options (v1.18.0)

Pass these properties of `CanOpenIniValidationOptions` to `ValidateFile` or `ValidateString` to check profile declarations in EDS/DCF source.

| Property | Type | Default | Effect |
|---|---|---|---|
| `IncludeProfileValidation` | `bool` | `false` | Detect the device profile from object `1000h` and check supported logical devices. |
| `ProfileNumberOverride` | `ushort?` | `null` | A supplied number enables the checks and sets the profile for every slot. The declared function bits still apply. |

```csharp
using System;
using System.Collections.Generic;
using EdsDcfNet.Validation;

var options = new CanOpenIniValidationOptions
{
    IncludeProfileValidation = true,
    SeverityOverrides = new Dictionary<string, IniValidationSeverity?>
    {
        ["PRF001"] = IniValidationSeverity.Error
    }
};
var findings = CanOpenIniValidator.ValidateFile("device.eds", CanOpenIniFormat.Eds, options);
foreach (var finding in findings)
    Console.WriteLine(finding.ToDisplayString());
```

For a known hydraulic device, use `new CanOpenIniValidationOptions { ProfileNumberOverride = 408 }`. The same override accepts `404`, `406`, `410` and `450`. The profile rules run independently of `IncludeReaderDiagnostics` and `IncludeModelValidation`. Neither `CanOpenFile.Validate` nor a validated write runs them. See [Device Profile Checks](device-profile-checks.md) for version-specific coverage and the four `PRF` rules.

### Profile objects (v1.21.0)

`CanOpenDeviceProfiles` lists the objects a device profile requires or allows for what the file declares, and says which of them the file has. The answer comes from the same rules as the findings: every object reported as missing with `PRF001` is listed as required and not present.

```csharp
using System;
using System.Linq;
using EdsDcfNet.Validation;

var profile = CanOpenDeviceProfiles.DescribeFile("device.eds", CanOpenIniFormat.Eds);
foreach (var missing in profile.Objects.Where(o => o.Requirement == CanOpenProfileRequirement.Required && !o.IsPresent))
    Console.WriteLine($"CiA {missing.Profile} requires {missing.Index:X4}h");
```

| Member | Meaning |
|---|---|
| `Supported` | Numbers of the profiles that have a rule set. |
| `DescribeString`, `DescribeFile` | Take the INI dialect and an optional profile number, like `ProfileNumberOverride`. |
| `CanOpenProfileDescription.Objects` | The objects by index, with `Profile`, `Requirement` (`Required` or `Optional`) and `IsPresent`. The index includes the offset of the logical device. |
| `CanOpenProfileObject.Alternatives` | Indices that satisfy the requirement in place of `Index`. Used for CiA 404 objects that exist in several numeric representations. |
| `CanOpenProfileDescription.IsComplete` | `false` when validation reports `PRF004`, for example for a profile without a rule set or an unreadable device type. |

An absent object is left out when the device type declares only other functions, encoder types or control modes. Optional PDO parameters and sub-indices are not listed.

---

## Compatibility of two revisions (`CanOpenCompatibility`)

| Member | Description |
|--------|-------------|
| `CanOpenCompatibility.Compare(baseline, candidate, cancellationToken)` | Rates the changes between two `ElectronicDataSheet` or two `DeviceConfigurationFile` instances |
| `CompatibilityFinding` | One change: `Rule`, `Impact`, `Index`, `SubIndex`, `Name`, `Attribute`, `Baseline`, `Candidate`, `ToDisplayString()` |
| `CompatibilityImpact` | `Editorial`, `Extension`, `Review`, `Breaking` |
| `CompatibilityRules.All` | Every rule with code, impact, title, reason and who is affected (`CompatibilityAudience`) |

See [Compatibility check](compatibility-check.md) for the rules and what is not compared.

## PDO tests (`CanOpenPdoTests`)

| Member | Description |
|--------|-------------|
| `CanOpenPdoTests.LoadFile(path)`, `Parse(json)` | Read the test cases of a `.pdotests.json` file; a `FormatException` says what is wrong with it |
| `CanOpenPdoTests.PathFor(deviceFilePath)` | Where the test cases of a device description are looked for |
| `CanOpenPdoTests.Run(device, tests)` | One `PdoTestResult` for each test case, for an `ElectronicDataSheet` or a `DeviceConfigurationFile` |
| `PdoTestCase` | `Name`, `Direction`, `Number`, `Frame`, `Expected`, `PdoName`, `MappingIndex` |
| `PdoTestResult` | `Case`, `Passed`, `IsPdoMissing`, `Deviations` |
| `PdoDeviation` | `Expected`, `MappingSubIndex`, `Actual`, `ToDisplayString()` |

See [PDO tests](pdo-tests.md) for the file format and when a test case fails.

## Options Types

### `CanOpenFileOptions`

Shared read options for all format entry points. The type is immutable (`init`-only) and a single instance can be reused across threads.

| Property | Default | Description |
|----------|---------|-------------|
| `MaxInputSize` | 10 MiB | Maximum input size (file bytes or decoded character count) |
| `StrictParsing` | `false` | When `true`, silent lenient-mode coercions throw `EdsParseException` instead (v1.12.0). The same condition is a `ParseDiagnostic` when lenient. See [Error Handling](error-handling.md#strict-parsing-v1120). |
| `ApplyDomainDataTypeDefault` | `false` | Use `0x000F` for a missing or blank `DataType` in an EDS/DCF DOMAIN sub-index. Applies to regular and module-fixed sub-index sections. See [DOMAIN sub-index defaults](reading-eds-files.md#domain-sub-index-defaults). |
| `Encoding` | `null` | Byte decoding for every format (v1.15.0). `null`: INI is strict UTF-8 with an ISO-8859-1 fallback (`INI_DECODED_AS_ISO_8859_1`); XDD/XDC follow a BOM, else the XML declaration, else UTF-8. An explicit value does not fall back. Invalid bytes throw `EdsParseException` with `INVALID_ENCODED_BYTES` in both modes. String reads ignore this property. |

```csharp
public static CanOpenFileOptions Default { get; }
```

```csharp
// Lenient read (default)
var eds = CanOpenFile.Eds.ReadFile("device.eds");

// Strict read — fail fast on malformed tokens
var edsStrict = CanOpenFile.Eds.ReadFile(
    "device.eds",
    new CanOpenFileOptions { StrictParsing = true });
```

### `CanOpenWriteOptions`

Optional write behavior for format entry point write methods.

| Property | Default | Description |
|----------|---------|-------------|
| `ValidateBeforeWrite` | `false` | Runs model and format-specific validation before writing. By default, any finding throws `ModelValidationException` |
| `AllowWarnings` | `false` | With `ValidateBeforeWrite = true`, lets a write proceed with warnings. If errors occur, the exception contains only the errors (v1.17.0) |
| `ValidationOptions` | `null` | v1.16.0: rule sets used only when `ValidateBeforeWrite` is `true`; `null` uses default rules. CPJ retains its own checks. XDD/XDC apply shared checks but skip INI-only `RequireIso646`, `CheckLineLength`, and `CheckObjectListEntries` |
| `Encoding` | `null` | Byte encoding for every format (v1.15.0). `null` writes UTF-8 without a BOM, and the XDD/XDC declaration names that encoding. `WriteToString` ignores it (the XDD/XDC declaration in the string stays UTF-8). Characters the encoding cannot represent throw the format's write exception for EDS/DCF/CPJ (inner `EncoderFallbackException`); XDD/XDC emit a numeric character reference. |
| `NewLine` | `Environment.NewLine` | Line ending for every format (v1.15.0). Only `"\n"` and `"\r\n"` are accepted; any other value, including `null`, throws `ArgumentException` when set. EDS/DCF/CPJ use it for every line. XDD/XDC use it between elements and inside text; line breaks inside attribute values stay character references. |

```csharp
public static CanOpenWriteOptions Default { get; }      // validation disabled
public static CanOpenWriteOptions Validated { get; }    // validation enabled
```

```csharp
var options = new CanOpenWriteOptions { NewLine = "\n", Encoding = Encoding.Latin1 };
CanOpenFile.Eds.WriteFile(eds, "device.eds", options);
```

---

### Selecting rules for a validated write (v1.16.0)

```csharp
using EdsDcfNet.Validation;

var strictWrite = new CanOpenWriteOptions
{
    ValidateBeforeWrite = true,
    ValidationOptions = CanOpenValidationOptions.Strict,
    NewLine = "\n"
};
CanOpenFile.Dcf.WriteFile(dcf, "device.dcf", strictWrite);
```

`ValidationIssue` exposes `Path`, `Message`, nullable `Code`, and `Severity` (`ValidationSeverity.Error` or `Warning`). The four-argument constructor accepts a severity and the other constructors default to `Error`. `ToString()` renders `Path: Message`. The opt-in `RequireIso646` and `CheckLineLength` rules produce warnings. Set `AllowWarnings = true` on the write options to permit them. `CanOpenFile.Validate` returns its full issue list, and `EnsureValid` throws for any issue it finds.

---

## Parse Diagnostics Types (v1.13.0)

```csharp
using EdsDcfNet.Diagnostics;
```

| Type | Description |
|------|-------------|
| `CanOpenReadResult<TModel>` | Result of a `Read*WithDiagnostics` call: `Model`, `Diagnostics` (`IReadOnlyList<ParseDiagnostic>`), `HasDiagnostics` |
| `ParseDiagnostic` | One lenient-mode repair: `Severity`, `Code`, `Path`, `Message`, `Line`, `RawValue`, `CoercedTo` |
| `ParseSeverity` | `Info` / `Warning` / `Error` |
| `ParseDiagnosticCodes` | Stable string constants for every reported condition. Examples: `IniDuplicateKey` (`INI_DUPLICATE_KEY`), `UnknownBooleanToken`, `UnknownAccessTypeToken`, `IniMalformedSectionHeader`, `IniUnlistedObjectSection`, `IniObjectKeyNotSupported`, `InvalidObjectType`, `InvalidDataType`, `InvalidNodeId`, `InvalidDynamicChannelPpOffset`, `IniDecodedAsIso88591`, `InvalidEncodedBytes`, `XddMissingIndex`, `XddUnknownBaudRate`, `XddFileVersionNotNumeric`, `XddUnresolvedUniqueIdRef`, `XddUnresolvedIndirectUniqueIdRef` (v1.16.0), `CpjReservedNodePresent`, `CpjNodesNotHex`, `CpjNodeEntryWithoutPresent` |

`ParseDiagnostic.ToString()` renders a single line, e.g. `[Warning] INI_DUPLICATE_KEY at FileInfo.FileName:42: …`. The same condition that reports a diagnostic in lenient mode throws an `EdsParseException` with the same `Code` under `StrictParsing`.

---

## Legacy Facade Methods

The following static methods on `CanOpenFile` remain for backward compatibility and delegate to the format entry points above. All legacy `Read*` / `Write*` overloads are advisory `[Obsolete]`, including options, stream, and async variants. The explicit-timestamp `EdsToDcf` overload is retained without `[Obsolete]`.

| Legacy method | Canonical replacement |
|---------------|----------------------|
| `ReadEds(...)`, `ReadDcf(...)`, … | `Eds.ReadFile(...)`, `Dcf.ReadFile(...)`, … |
| `ReadEdsFromString(...)`, … | `Eds.ReadString(...)`, `Dcf.ReadString(...)`, … |
| `WriteEds(...)`, … | `Eds.WriteFile(...)`, `Dcf.WriteFile(...)`, … |
| `WriteEdsToString(...)`, … | `Eds.WriteToString(...)`, `Dcf.WriteToString(...)`, … |
| `EdsToDcf(...)` | `Eds.ConvertToDcf(...)` |

See [Migration Guide](migration.md) for a complete mapping.

---

## Data Models

### `ElectronicDataSheet`

| Property | Type | Description |
|----------|------|-------------|
| `FileInfo` | `EdsFileInfo` | `[FileInfo]` section metadata |
| `DeviceInfo` | `DeviceInfo` | `[DeviceInfo]` section |
| `ObjectDictionary` | `ObjectDictionary` | All OD objects |
| `Comments` | `Comments?` | `[Comments]` section |
| `SupportedModules` | `List<ModuleInfo>` | Modular device modules |
| `DynamicChannels` | `DynamicChannels?` | CiA 302-4 dynamic channels |
| `Tools` | `List<ToolInfo>` | Tool sections |
| `AdditionalSections` | `Dictionary<string, Dictionary<string, string>>` | Unknown sections, written in reader order when the reader saw the name (v1.15.0) |
| `SectionRemainingEntries` | `Dictionary<string, OrderedStringDictionary>` | Unmapped keys of standard sections that have no object of their own (v1.15.0) |
| `ApplicationProcess` | `ApplicationProcess?` | Typed CiA 311 §6.4.5 model; `null` for EDS files or when element is absent |
| `DeviceManager` | `XddDeviceManager?` | v1.16.0: live typed device profile, indicators and module management |
| `DeviceFunctions` | `ICollection<XddDeviceFunction>` | v1.16.0: live device characteristics, standards, pictures and dictionaries |
| `NetworkModuleManagement` | `XddNetworkModuleManagement?` | v1.16.0: live communication-profile module interfaces and OD ranges |

---

`EdsFileInfo.FileVersion` stays the CiA 306 `Unsigned8`. `FileVersionText` (v1.15.0) keeps the original XDD/XDC `fileVersion` when it is not the plain decimal spelling of `FileVersion`. The XDD/XDC writer emits that text while `FileVersion` is unchanged; EDS and DCF writers always write `FileVersion`. `EdsFileInfo.RemainingEntries` holds unmapped `[FileInfo]` keys. In a DCF, `LastEds` is the template EDS file name; an EDS keeps a `LastEDS` key in `RemainingEntries`.

`DynamicChannels.RemainingEntries` holds unmapped `[DynamicChannels]` keys. Each `DynamicChannelSegment` has `PPOffset` (`uint`) and `PPOffsetAddressDifference` (`uint?`, EDS/DCF only). `MaxNumber` (`uint?`) and `BitAlignment` (`byte?`) come from XDD/XDC `maxNumber` and `bitAlignment`.

`ModuleInfo` (v1.15.0 read/write): `FixedObjects` and `FixedObjectDefinitions` from `[MxFixedxxxx]` / `[MxFixedxxxxsubx]`; `SubExtends` from `[MxSubExtends]`; `SubExtensionDefinitions` (`ModuleSubExtension`, including `Count` and `ObjExtend`) from `[MxSubExtxxxx]`; `Comments` from `[MxComments]`. Identity fields are `ProductName`, `ProductVersion`, and `ProductRevision`.

`BaudRates` (v1.15.0) adds `BaudRate100` (XDD/XDC `100 Kbps` only; EDS/DCF have no `BaudRate_100` key) and `AutoBaudRate` (`auto-baudRate`, XDD/XDC only).

---

### `DeviceConfigurationFile`

All properties of `ElectronicDataSheet`, plus:

| Property | Type | Description |
|----------|------|-------------|
| `DeviceCommissioning` | `DeviceCommissioning` | `[DeviceComissioning]` section (reader also accepts `[DeviceCommissioning]`) |
| `ConnectedModules` | `List<int>` | Plugged-in module slots |

---

### `DeviceCommissioning`

| Property | Type | Description |
|----------|------|-------------|
| `NodeId` | `byte` | Node address (1–127). `1` when `NodeID` is missing or no number, `0` when it is empty; `IsNodeIdAssumed` tells that from a stated one. Setting it states the node-ID, also `1` |
| `IsNodeIdAssumed` | `bool` | The DCF states no node-ID that can be read and `NodeId` is what the reader took instead. The DCF writer then leaves out `NodeID` |
| `NodeName` | `string` | Human-readable name |
| `Baudrate` | `ushort` | Baud rate in kbit/s. `250` when `Baudrate` is missing or no number, `0` when it is empty; `IsBaudrateAssumed` tells that from a stated one. Setting it states the baud rate, also `250` |
| `IsBaudrateAssumed` | `bool` | The DCF states no baud rate that can be read and `Baudrate` is what the reader took instead. The DCF writer then leaves out `Baudrate` |
| `NetNumber` | `uint` | Network number |
| `NetworkName` | `string` | Network name |
| `CANopenManager` | `bool` | Is the node a CANopen manager? |
| `LssSerialNumber` | `uint?` | LSS serial number |
| `NodeRefd` | `string?` | Node reference (e.g., database ID) |
| `NetRefd` | `string?` | Network reference |
| `RemainingEntries` | `OrderedStringDictionary` | Unmapped `[DeviceComissioning]` keys (v1.15.0) |

---

### `DeviceInfo`

| Property | Type | Description |
|----------|------|-------------|
| `VendorName` | `string` | Manufacturer name |
| `VendorNumber` | `uint` | Manufacturer ID (CiA assigned) |
| `ProductName` | `string` | Device name |
| `ProductNumber` | `uint` | Product code |
| `RevisionNumber` | `uint` | Firmware revision |
| `OrderCode` | `string` | Order/part number |
| `SupportedBaudRates` | `BaudRates` | Supported baud rates |
| `SimpleBootUpMaster` | `bool` | NMT master capability |
| `SimpleBootUpSlave` | `bool` | NMT slave capability |
| `NrOfRxPdo` | `ushort` | Number of RPDOs |
| `NrOfTxPdo` | `ushort` | Number of TPDOs |
| `LssSupported` | `bool` | LSS layer setting services |
| `CANopenSafetySupported` | `bool` | EN 50325-5 safety support |
| `OrderNumbers` | `List<DeviceOrderNumber>` | XDD/XDC `orderNumber` elements, in order (v1.15.0). Authoritative for XDD/XDC while non-empty; `OrderCode` is the first entry and is what EDS/DCF write |
| `Versions` | `List<DeviceVersion>` | XDD/XDC `version` elements (`DeviceVersionType`: `Software` / `Firmware` / `Hardware`) (v1.15.0). Authoritative for XDD/XDC while non-empty |
| `SelfStartingDevice` | `bool` | XDD/XDC `selfStartingDevice`. Not written to EDS/DCF |
| `SdoRequestingDevice` | `bool` | XDD/XDC `SDORequestingDevice`. Not written to EDS/DCF |
| `FlyingMaster` | `bool` | XDD/XDC `flyingMaster`. Not written to EDS/DCF |
| `SdoManager` | `bool` | XDD/XDC `SDOManager`. Not written to EDS/DCF |
| `ConfigurationManager` | `bool` | XDD/XDC `configurationManager`. Not written to EDS/DCF |
| `LayerSettingServiceMaster` | `bool` | XDD/XDC `layerSettingServiceMaster`. Not written to EDS/DCF |
| `RemainingEntries` | `OrderedStringDictionary` | `[DeviceInfo]` keys the reader does not map, including compatibility keys such as `ProductVersion` (v1.15.0) |

---

### `CanOpenObject`

| Property | Type | Description |
|----------|------|-------------|
| `Index` | `ushort` | OD index (0x0000–0xFFFF) |
| `ParameterName` | `string` | Object name |
| `ObjectType` | `byte` | VAR=0x07, ARRAY=0x08, RECORD=0x09 |
| `DataType` | `ushort?` | CiA data type code |
| `AccessType` | `AccessType` | ro / wo / rw / rwr / rww / const |
| `DefaultValue` | `string?` | EDS default value |
| `ParameterValue` | `string?` | DCF configured value |
| `Denotation` | `string?` | Optional label (DCF only) |
| `LowLimit` | `string?` | Minimum allowed value |
| `HighLimit` | `string?` | Maximum allowed value |
| `PdoMapping` | `bool` | Can be mapped to PDO |
| `SrdoMapping` | `bool` | SRDO mapping permission. Assigning either value sets `SrdoMappingSpecified` to `true`. |
| `SrdoMappingSpecified` | `bool` | Whether the EDS/DCF declaration is present (v1.18.0). Setting it to `false` clears the declaration and resets the permission. |
| `SubObjects` | `Dictionary<byte, CanOpenSubObject>` | Sub-objects (ARRAY/RECORD) |
| `ObjectLinks` | `List<ushort>` | Linked object indices |
| `ObjFlags` | `uint` | Object flags bitfield. EDS/DCF reserve bits 2..31 (CiA 306-1 Table 8). XDD/XDC `objFlags` is `xsd:hexBinary` (normally at least four digits) and defines bit 2 |
| `UniqueIdRef` | `string?` | CiA 311 `uniqueIDRef` (v1.15.0). Absent attributes are filled from the referenced `ApplicationProcess` parameter (direct simple type or `dataTypeIDRef`, `access`, `defaultValue`, one range, and `label` when `name` is missing). An explicit attribute wins. Since v1.16.0 indirect templates and scalar variable/member paths are resolved; failures use `XDD_UNRESOLVED_INDIRECT_UNIQUE_ID_REF`. The writer emits the reference while a parameter with that id still exists |
| `RemainingEntries` | `OrderedStringDictionary` | Unmapped keys of this object section (v1.15.0) |
| `UploadFile` | `string?` | DOMAIN upload payload file reference (DCF) |
| `DownloadFile` | `string?` | DOMAIN download payload file reference (DCF) |

---

### `CanOpenSubObject` flags (v1.16.0)

`CanOpenSubObject.ObjFlags` (`uint`) now maps sub-index flags on both INI and XML reads, including INI module fixed sub-objects. INI writers emit the mapped property rather than a retained raw key. Validated writes enforce the same format-specific reserved-bit rules as for parent objects. XML preserves an even-length hex value that exceeds `uint` until the mapped value changes. See [Object Dictionary](object-dictionary.md#sub-object-flags-v1160).

`CanOpenSubObject` also exposes `SrdoMapping` and, since v1.18.0, `SrdoMappingSpecified` with the same semantics as `CanOpenObject`. See [SRDO mapping declarations](object-dictionary.md#srdo-mapping-declarations) for compact templates and explicit overrides.

---

### `NodelistProject`

| Property | Type | Description |
|----------|------|-------------|
| `Networks` | `List<NetworkTopology>` | List of network topologies |
| `AdditionalSections` | `Dictionary<string, Dictionary<string, string>>` | Unknown sections |

---

### `NetworkTopology`

| Property | Type | Description |
|----------|------|-------------|
| `NetName` | `string?` | Network name |
| `NetRefd` | `string?` | Network reference |
| `EdsBaseName` | `string?` | Base path for EDS/DCF files |
| `Nodes` | `Dictionary<byte, NetworkNode>` | Nodes keyed by node ID. A node is loaded only when `NodeXPresent` has a usable value |
| `RemainingEntries` | `OrderedStringDictionary` | Topology keys the reader does not map, including node keys with no loaded `NodeXPresent` (v1.15.0) |

---

### `NetworkNode`

| Property | Type | Description |
|----------|------|-------------|
| `NodeId` | `byte` | Node address (1–127) |
| `Present` | `bool` | Physically present in the network |
| `Name` | `string?` | Human-readable node name |
| `Refd` | `string?` | Node reference |
| `DcfFileName` | `string?` | Associated DCF file name |

---

### `ApplicationProcess`

Populated when reading XDD/XDC files that contain an `ApplicationProcess` element (CiA 311 §6.4.5).

| Property | Type | Description |
|----------|------|-------------|
| `ParameterList` | `List<ApParameter>` | Device parameters (mandatory when element present) |
| `DataTypeList` | `ApDataTypeList?` | Complex type definitions (arrays, structs, enums, derived) |
| `FunctionTypeList` | `List<ApFunctionType>` | Function type definitions |
| `FunctionInstanceList` | `ApFunctionInstanceList?` | Function instances |
| `TemplateList` | `ApTemplateList?` | Parameter and allowed-value templates |
| `ParameterGroupList` | `List<ApParameterGroup>` | Parameter groups for HMI classification |

See [Reading and Writing XDD/XDC Files](reading-and-writing-xdd-xdc-files.md) for full usage examples.

---

## Extension Methods (`ObjectDictionaryExtensions`)

```csharp
using EdsDcfNet.Extensions;
```

### Lookup and string values

| Method | Returns | Description |
|--------|---------|-------------|
| `GetObject(ushort index)` | `CanOpenObject?` | Get object by index, null if not found |
| `GetSubObject(ushort index, byte subIndex)` | `CanOpenSubObject?` | Get sub-object, null if not found |
| `GetParameterValue(ushort index)` | `string?` | ParameterValue, else DefaultValue; null if missing |
| `GetParameterValue(ushort index, byte subIndex)` | `string?` | Same for a sub-object (`$NODEID` left unevaluated) |
| `SetParameterValue(ushort index, string value)` | `bool` | Set textual value; `false` if not found |
| `SetParameterValue(ushort index, byte subIndex, string value)` | `bool` | Set textual sub-object value; `false` if not found |

### Typed values (v1.11.0)

| Method | Returns | Description |
|--------|---------|-------------|
| `GetParameterValueAsObject(ushort index, byte? subIndex = null, byte? nodeId = null)` | `object?` | Converted value (or `null` if missing); type follows `DataType` |
| `GetParameterValue<T>(ushort index, byte? subIndex = null, byte? nodeId = null)` | `T` | Strongly typed value; throws if missing or wrong `T` |
| `SetParameterValue(ushort index, object value)` | `bool` | Format and set by `DataType`; `false` if object missing |
| `SetParameterValue(ushort index, byte subIndex, object value)` | `bool` | Same for a sub-object |

Notes:
- The second positional argument is always the sub-index; pass `nodeId` by name for object-level typed reads.
- Missing / zero `DataType` → `InvalidOperationException`. REAL32/REAL64 must be finite.
- DOMAIN (`0x000F`) and TIME types are not supported for typed conversion — use `UploadFile` / `DownloadFile` for DOMAIN.
- See [Object Dictionary](object-dictionary.md#typed-value-access-v1110) for the full data-type mapping and exception table.

### Queries

| Method | Returns | Description |
|--------|---------|-------------|
| `GetObjectsByType(ObjectCategory category)` | `IEnumerable<CanOpenObject>` | Filter by Mandatory/Optional/Manufacturer |
| `GetPdoCommunicationParameters(bool transmit)` | `IEnumerable<CanOpenObject>` | TPDO (0x1800–) or RPDO (0x1400–) com params |
| `GetPdoMappingParameters(bool transmit)` | `IEnumerable<CanOpenObject>` | TPDO (0x1A00–) or RPDO (0x1600–) mappings |

---

## `CanOpenValueConverter`

```csharp
using EdsDcfNet.Utilities;

object Parse(string value, ushort dataType, byte? nodeId = null)
string Format(object value, ushort dataType)
```

Low-level conversion between EDS/DCF textual values and .NET types for a given CANopen data type index. Used internally by the typed OD extensions; call directly when you already have a string/`DataType` pair outside an `ObjectDictionary` entry.

---

## `CanOpenNodeId`

```csharp
using EdsDcfNet;

CanOpenNodeId.MinValue        // 1
CanOpenNodeId.MaxValue        // 127
CanOpenNodeId.RangeDescription // "1..127"
CanOpenNodeId.IsInRange(nodeId)
```

Public Node-ID range constants and helper (CiA 306: 1..127). Validation messages reference `RangeDescription`.

---

## Data-Type Metadata (`CanOpenDataType`, v1.13.0)

`CanOpenDataType` exposes CiA 301 (§7.4.7) data-type index constants and lookup helpers for the raw `ushort` values stored in `CanOpenObject.DataType` / `CanOpenSubObject.DataType`:

```csharp
using EdsDcfNet;

CanOpenDataType.Unsigned32   // 0x0007 — full constant set for all standard types
CanOpenDataType.Boolean      // 0x0001
// … INTEGER8…INTEGER64, UNSIGNED8…UNSIGNED64, REAL32, REAL64,
//   VISIBLE_STRING, OCTET_STRING, UNICODE_STRING,
//   TIME_OF_DAY, TIME_DIFFERENCE, DOMAIN, INTEGER24/40/48/56, UNSIGNED24/40/48/56

ushort dataType = od.GetObject(0x1000)?.DataType ?? 0; // Device Type: UNSIGNED32

CanOpenDataType.IsStandardType(dataType);  // true
CanOpenDataType.TryGetBitLength(dataType); // 32; null for variable-length types
CanOpenDataType.IsSigned(dataType);        // false
CanOpenDataType.IsUnsigned(dataType);      // true
CanOpenDataType.GetName(dataType);         // "UNSIGNED32", or null when unknown
```

`TryGetBitLength` is the single source of truth for fixed bit widths and backs `CanOpenValueConverter`'s conversion widths, so consumers get the same answer the library uses internally. It returns `null` for variable-length types (`VISIBLE_STRING`, `OCTET_STRING`, `UNICODE_STRING`, `DOMAIN`), reserved codes, and manufacturer-specific or unknown types (`0x0040` and above) — do not assume a fixed width when the result is `null`.

### `CanOpenObjectType` Constants (v1.13.0)

The CiA 306 object-type codes are public constants so consumers can compare `CanOpenObject.ObjectType` values without re-implementing the table:

```csharp
CanOpenObjectType.Null      // 0x00
CanOpenObjectType.Domain    // 0x02
CanOpenObjectType.DefType   // 0x05
CanOpenObjectType.DefStruct // 0x06
CanOpenObjectType.Var       // 0x07
CanOpenObjectType.Array     // 0x08
CanOpenObjectType.Record    // 0x09
```

---

## Thread Safety

- **Entry points are safe for concurrent use.** `CanOpenFile.Eds` / `.Dcf` / `.Cpj` / `.Xdd` / `.Xdc` and their `Read*` / `Write*` / `Validate` operations may be called from multiple threads or async flows simultaneously. The operation objects are stateless singletons whose delegates construct a fresh reader/writer per call, and each call scopes its diagnostics, `StrictParsing` and `ApplyDomainDataTypeDefault` via `AsyncLocal`.
- **Models are not thread-safe.** `ElectronicDataSheet`, `DeviceConfigurationFile`, `NodelistProject`, `ObjectDictionary`, etc. are plain mutable objects. Do not mutate a model while it is being written, validated, or converted; give each thread its own model instance.
- **Caller-owned streams and files are not synchronized.** Concurrent calls must each use their own stream and target distinct paths — sharing one stream races its position, and concurrent writes to the same path can throw a sharing `IOException`.
- **Options may be shared.** `CanOpenFileOptions` and `CanOpenWriteOptions` are immutable (`init`-only) and can be reused across threads.

---

## Exceptions

| Exception | Namespace | Description |
|-----------|-----------|-------------|
| `EdsParseException` | `EdsDcfNet.Exceptions` | Parse error with optional `LineNumber`, `SectionName`, and stable `Code` (v1.13.0) |
| `WriteException` | `EdsDcfNet.Exceptions` | Abstract base of every format write exception (`SectionName`). Catch this to handle any write failure |
| `EdsWriteException` | `EdsDcfNet.Exceptions` | EDS write error with optional `SectionName` |
| `DcfWriteException` | `EdsDcfNet.Exceptions` | DCF write error with optional `SectionName` |
| `CpjWriteException` | `EdsDcfNet.Exceptions` | CPJ write error with optional `SectionName` |
| `XddWriteException` | `EdsDcfNet.Exceptions` | XDD write error with optional `SectionName` |
| `XdcWriteException` | `EdsDcfNet.Exceptions` | XDC write error with optional `SectionName` |
| `ModelValidationException` | `EdsDcfNet.Exceptions` | Model failed validation; exposes `Issues` collection |

---

## See Also

- [API](api/index.md) — generated type reference
- [Getting Started](getting-started.md)
- [Migration Guide](migration.md)
- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [Reading and Writing XDD/XDC Files](reading-and-writing-xdd-xdc-files.md)
- [Working with CPJ Files](working-with-cpj-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [Object Dictionary](object-dictionary.md)
- [Error Handling](error-handling.md)
