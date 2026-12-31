# Error Handling

EdsDcfNet uses **exceptions** as its primary error mechanism and is designed to be tolerant of minor deviations in real-world EDS/DCF files.

---

## Exception Types

### `EdsParseException`

Thrown when a parse error is encountered while reading an EDS, DCF, or CPJ file.

```csharp
using EdsDcfNet.Exceptions;

try
{
    var eds = CanOpenFile.Eds.ReadFile("device.eds");
}
catch (EdsParseException ex)
{
    Console.WriteLine($"Message:  {ex.Message}");
    Console.WriteLine($"Section:  {ex.SectionName}"); // e.g. "[DeviceInfo]"
    Console.WriteLine($"Line:     {ex.LineNumber}");   // null if not applicable
}
```

| Property | Type | Description |
|----------|------|-------------|
| `Message` | `string` | Human-readable error description |
| `SectionName` | `string?` | INI section where the error occurred |
| `LineNumber` | `int?` | Line number in the file (when available) |
| `Code` | `string?` | Stable machine-readable identifier (v1.13.0) — same value a lenient `Read*WithDiagnostics` call reports in `ParseDiagnostic.Code` |

**When thrown:**
- A mandatory section (e.g., `[DeviceInfo]`) is missing
- A required field within a section cannot be parsed
- A value is in an unexpected format that cannot be converted
- (With `CanOpenFileOptions.StrictParsing = true`) any token the lenient parser would silently coerce — the exception's `Code` identifies the condition (see [Parse Diagnostics](#parse-diagnostics-v1130))

---

### `ModelValidationException`

Thrown when a model fails validation before a write operation (when using `CanOpenWriteOptions.Validated` or `CanOpenFile.EnsureValid`).

```csharp
using EdsDcfNet.Exceptions;

try
{
    CanOpenFile.Dcf.WriteFile(dcf, "output.dcf", CanOpenWriteOptions.Validated);
}
catch (ModelValidationException ex)
{
    Console.WriteLine(ex.Message);
    foreach (var issue in ex.Issues)
        Console.WriteLine($"  {issue}");
}
```

| Property | Type | Description |
|----------|------|-------------|
| `Message` | `string` | Summary of the first validation issue |
| `Issues` | `IReadOnlyList<ValidationIssue>` | All validation issues that blocked the write |

You can also validate without writing (sync or async):

```csharp
using EdsDcfNet.Validation;

var issues = CanOpenFile.Validate(dcf);
CanOpenFile.EnsureValid(dcf); // throws ModelValidationException when issues exist

var asyncIssues = await CanOpenFile.ValidateAsync(dcf, cancellationToken);
await CanOpenFile.EnsureValidAsync(dcf, cancellationToken);
```

See [API Reference](api-reference.md#model-validation) for the full rule set.

---

### Validation findings (v1.16.0)

Model `ValidationIssue` entries expose `Severity` (`ValidationSeverity.Error` or `Warning`), `Path`, `Message`, and nullable `Code`. `EnsureValid` and `CanOpenWriteOptions.Validated` throw on any issue. With `ValidateBeforeWrite = true` and `AllowWarnings = true` (v1.17.0), a write proceeds when all findings are warnings. If errors occur, `ModelValidationException.Issues` contains only those errors. To inspect warnings before writing, call `CanOpenFile.Validate` with the desired model rules.

To select stricter model rules during a write, set both `ValidateBeforeWrite = true` and `ValidationOptions` on `CanOpenWriteOptions`. XDD/XDC writes also apply selected lexical XML checks (`XDD_LEXICAL_VALUE_INVALID`), so an invalid ID, language tag, enum, or numeric declaration can now block a validated write. This is not full XSD validation.

For malformed source that cannot be represented in a model, `CanOpenIniValidator.ValidateString` / `ValidateFile` return line-aware `IniValidationIssue` findings rather than stopping at the first reader error. These have a separate severity enum (`IniValidationSeverity`) and `ToDisplayString()` formatter. See [raw INI validation](api-reference.md#raw-ini-validation-v1160).

With [device profile checks](device-profile-checks.md#interpreting-findings) enabled, `PRF004` means the checker could not determine or fully check a profile or function. Like `PRF001`–`PRF003`, it defaults to a warning. A script that needs to reject unsupported profiles can use `edsdcf-check --profiles --severity PRF004=error device.eds`. These findings come from source validation and do not trigger `ModelValidationException` during a write.

---

### Typed Object Dictionary Conversion Errors

Typed OD helpers (`GetParameterValueAsObject`, `GetParameterValue<T>`, typed `SetParameterValue`) and `CanOpenValueConverter` throw standard .NET exceptions rather than library-specific ones:

| Exception | Typical cause |
|-----------|---------------|
| `KeyNotFoundException` | `GetParameterValue<T>` when the object or value is missing |
| `InvalidOperationException` | Missing/`0` `DataType` |
| `InvalidCastException` | Requested `T` does not match the converted .NET type |
| `FormatException` / `OverflowException` | Malformed or out-of-range literal on parse |
| `ArgumentException` | Out-of-range or wrong CLR type on format/set |
| `NotSupportedException` | A typed integer read of a `$NODEID` formula without `nodeId`, or an unsupported data type (DOMAIN, TIME_OF_DAY, TIME_DIFFERENCE, or unknown) |
| `ArgumentNullException` | `null` value passed to typed set / converter |

REAL32/REAL64 reject `NaN` and non-finite values so writers never persist `Infinity`. Details: [Object Dictionary](object-dictionary.md#typed-value-access-v1110).

---

### Format-Specific Write Exceptions

Each format has a dedicated write exception with an optional `SectionName`:

| Exception | Thrown by |
|-----------|-----------|
| `EdsWriteException` | `CanOpenFile.Eds` write methods |
| `DcfWriteException` | `CanOpenFile.Dcf` write methods |
| `CpjWriteException` | `CanOpenFile.Cpj` write methods |
| `XddWriteException` | `CanOpenFile.Xdd` write methods |
| `XdcWriteException` | `CanOpenFile.Xdc` write methods |

When a failure can be attributed to a concrete generated section or element, the exception contains a `SectionName` value (for example `DeviceInfo`, `Topology`, or `deviceCommissioning`).

---

### Read-only file destinations (v1.16.0)

Public file writers report a read-only destination as their format write exception with an inner `UnauthorizedAccessException`. EDS/DCF/CPJ check before generating text; XML writers can construct the document first but reject the target before byte serialization, temporary-file creation, or truncation:

```csharp
try
{
    CanOpenFile.Dcf.WriteFile(dcf, "output.dcf");
}
catch (WriteException ex) when (ex.InnerException is UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Destination is read-only or inaccessible: {ex.InnerException.Message}");
}
catch (WriteException ex)
{
    Console.Error.WriteLine($"Serialization or write failed: {ex.Message}");
}
```

File replacement normally uses a temporary file, with an in-place fallback on some `netstandard2.0` hosts. See [file-write guarantees](api-reference.md#file-write-guarantees) before relying on atomic replacement.

---

### `DcfWriteException`

Thrown when an error occurs during DCF serialization.

```csharp
try
{
    CanOpenFile.Dcf.WriteFile(dcf, "output.dcf");
}
catch (DcfWriteException ex)
{
    Console.WriteLine($"Write error: {ex.Message}");
    Console.WriteLine($"Section:     {ex.SectionName}");
}
```

| Property | Type | Description |
|----------|------|-------------|
| `Message` | `string` | Human-readable error description |
| `SectionName` | `string?` | Section being written when the error occurred |

---

### `EdsWriteException`

Thrown when an error occurs during EDS serialization.

```csharp
try
{
    CanOpenFile.Eds.WriteFile(eds, "output.eds");
}
catch (EdsWriteException ex)
{
    Console.WriteLine($"Write error: {ex.Message}");
    Console.WriteLine($"Section:     {ex.SectionName}");
}
```

| Property | Type | Description |
|----------|------|-------------|
| `Message` | `string` | Human-readable error description |
| `SectionName` | `string?` | Section being written when the error occurred |

---

### `ArgumentException` (Standard .NET)

Thrown for invalid input parameters validated at the API boundary:

```csharp
// NodeId must be 1–127
try
{
    var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 0, baudrate: 250);
}
catch (ArgumentException ex)
{
    Console.WriteLine(ex.Message); // "NodeId must be between 1 and 127"
}
```

---

## Error Tolerance Strategy

EdsDcfNet is intentionally **tolerant** of imperfect real-world files:

### Mandatory vs. Optional Sections

```
Read EDS/DCF
│
├── Required section missing?  → EdsParseException
│
└── Optional section missing?  → null / default value (no exception)
    │
    └── Value parseable?
        ├── Yes → stored in model
        └── No  → EdsParseException with context
```

### AccessType Fallback

If an `AccessType` value is unknown or invalid, the library falls back to `ReadOnly` instead of throwing:

```
AccessType = "rw"     → ReadWrite     ✓ normal
AccessType = "ro"     → ReadOnly      ✓ normal
AccessType = "xyz"    → ReadOnly      ✓ tolerant fallback (no exception)
```

This is a deliberate trade-off to maximize interoperability with non-compliant manufacturer EDS files. You have two opt-in alternatives (v1.12.0+):

- **Strict parsing** — `new CanOpenFileOptions { StrictParsing = true }` makes unknown `AccessType` tokens (and other silent coercions) throw an `EdsParseException` instead.
- **Parse diagnostics** — `Read*WithDiagnostics` keeps the tolerant fallback but reports it as a `ParseDiagnostic` with code `UNKNOWN_ACCESS_TYPE_TOKEN`.

### Strict Parsing (v1.12.0)

By default EdsDcfNet coerces malformed tokens to defaults (last duplicate INI key wins, unknown booleans → `false`, unknown access types → `ro`, unknown XDD baud rates → ignored, …). Set `CanOpenFileOptions.StrictParsing = true` on any `CanOpenFile` format entry point read so these coercions fail fast with an `EdsParseException` instead:

```csharp
var eds = CanOpenFile.Eds.ReadFile(
    "device.eds",
    new CanOpenFileOptions { StrictParsing = true });
```

Strict parsing applies to reads through the `CanOpenFile` entry points (including legacy facade overloads that accept options). Direct `*Reader` APIs stay lenient — there is no public way to enable strict parsing on them.

Full coverage list: duplicate keys within an INI section, malformed INI section headers (`INI_MALFORMED_SECTION_HEADER`), unknown boolean / present-flag / access-type tokens (INI and XDD/XML variants), XDD/XDC baud-rate strings (`100 Kbps` and `auto-baudRate` are known as of v1.15.0), EDS/DCF `FileVersion` / `FileRevision` tooling forms, missing XDD/XDC `index` / `objectType`, malformed XDD/DummyUsage keys, malformed XDD/XDC unsigned numeric attributes, and the numeric EDS/DCF keys listed under [Migration Guide](migration.md#behavior-changes-since-v1130).

Since v1.16.0, failed indirect XDD/XDC parameter chains report `XDD_UNRESOLVED_INDIRECT_UNIQUE_ID_REF` in lenient mode and throw in strict mode; valid scalar variable/member/template chains are resolved.

XDD/XDC `fileVersion` is a free string and is not rejected in either mode (v1.15.0); the original text is kept in `FileVersionText`. Reserved `ObjFlags` bits and a `SupportedObjects` count that disagrees with its numbered entries are reported in both modes and do not throw (`INI_OBJ_FLAGS_RESERVED_BITS`, `INI_OBJECT_LIST_COUNT_MISMATCH`). A CPJ node-name key without `NodeXPresent` is reported as `CPJ_NODE_ENTRY_WITHOUT_PRESENT` and does not throw. An explicit `CanOpenFileOptions.Encoding` that hits invalid bytes throws `INVALID_ENCODED_BYTES` in both modes.

---

## Parse Diagnostics (v1.13.0)

Between *lenient* (silently coerce) and *strict* (throw on the first deviation) there is a third path: the `Read*WithDiagnostics` methods on the format entry points return the parsed model **and** report every repair as a `ParseDiagnostic` — for import UIs and device-file validators that need to answer "what did the parser silently fix?" without giving up the model.

```csharp
using EdsDcfNet.Diagnostics;

var result = CanOpenFile.Eds.ReadFileWithDiagnostics("device.eds");

foreach (var diagnostic in result.Diagnostics)
    Console.WriteLine(diagnostic);   // [Warning] INI_DUPLICATE_KEY at FileInfo.FileName:42: ...

var model = result.Model;            // fully parsed, coercions applied
```

Each `ParseDiagnostic` carries:

| Property | Description |
|----------|-------------|
| `Code` | Stable machine-readable identifier (`ParseDiagnosticCodes`, e.g. `INI_DUPLICATE_KEY`, `XDD_MISSING_INDEX`). In strict mode the same condition throws an `EdsParseException` whose `Code` carries the same value. |
| `Severity` | `Info` / `Warning` / `Error` (`ParseSeverity`) |
| `Message` | Human-readable description of the deviation |
| `Path` | Section/key for INI formats, XPath-like location for XML formats (empty when the reporting site has no location context) |
| `Line` | Source line number when known (INI formats) |
| `RawValue` | The offending raw input value, when applicable |
| `CoercedTo` | The value lenient mode substituted, when a value was substituted |

`CanOpenReadResult<TModel>` bundles the outcome: `Model`, `Diagnostics` (empty when the input was clean), and `HasDiagnostics`.

Available on all format entry points:

```csharp
CanOpenReadResult<ElectronicDataSheet>     Eds.ReadFileWithDiagnostics(path, options?)
Task<CanOpenReadResult<ElectronicDataSheet>> Eds.ReadFileWithDiagnosticsAsync(path, options?, ct)
CanOpenReadResult<ElectronicDataSheet>     Eds.ReadStringWithDiagnostics(content, options?)
CanOpenReadResult<ElectronicDataSheet>     Eds.ReadStreamWithDiagnostics(stream, options?)
Task<CanOpenReadResult<ElectronicDataSheet>> Eds.ReadStreamWithDiagnosticsAsync(stream, options?, ct)
// Same four shapes on Dcf, Cpj, Xdd, Xdc with their model types.
```

Diagnostics are collected through an `AsyncLocal` sink scoped to the call, so concurrent reads do not interfere. Direct `*Reader` APIs stay lenient and silent — collection happens only through the `CanOpenFile` entry points.

### Unknown Sections

Unknown or vendor-specific sections are **never** rejected. They are stored in `AdditionalSections` and written back unchanged:

```csharp
var eds = CanOpenFile.Eds.ReadFile("vendor_device.eds");
// Vendor-specific [VendorTool] section is in eds.AdditionalSections
// No warning, no exception
```

### Missing `[DeviceCommissioning]` Section

If a DCF file omits the entire commissioning section (no `NodeID` key at all), parsing succeeds and `DeviceCommissioning.NodeId` defaults to `0` — no exception is thrown. The writer emits `[DeviceComissioning]` (one `m`); the reader also accepts `[DeviceCommissioning]`. Since v1.15.0 a readable `NodeID` outside 1–127 is kept in lenient mode and reported as `INVALID_NODE_ID` (validation reports it as well); `StrictParsing` throws `EdsParseException` with that code. Through v1.13.0 an out-of-range `NodeID` failed the read.

### Missing `NodeID` or `Baudrate` Key

If the section exists but its `NodeID` is missing or no number, `NodeId` is `1`. If the value is empty, `NodeId` is `0`. In all three cases `DeviceCommissioning.IsNodeIdAssumed` is `true`. Check the mark before you use the node-ID, for example to resolve `$NODEID`:

```csharp
var node = dcf.DeviceCommissioning;
byte? nodeId = node.IsNodeIdAssumed || node.NodeId == 0 ? null : node.NodeId;
```

An assumed node-ID is not written to a DCF. Setting `NodeId`, also to `1`, resets the mark, and the node-ID is written.

`Baudrate` works the same way: it is `250` when the key is missing or no number, `0` when the value is empty, and `DeviceCommissioning.IsBaudrateAssumed` is `true` in all three cases.

---

## Comprehensive Error Handling Example

```csharp
using EdsDcfNet;
using EdsDcfNet.Exceptions;

public static DeviceConfigurationFile? SafeLoadDcf(string path)
{
    try
    {
        return CanOpenFile.Dcf.ReadFile(path);
    }
    catch (EdsParseException ex)
    {
        Console.Error.WriteLine($"[ERROR] Failed to parse '{path}'");
        Console.Error.WriteLine($"  {ex.Message}");
        if (ex.SectionName != null)
            Console.Error.WriteLine($"  Section: {ex.SectionName}");
        if (ex.LineNumber.HasValue)
            Console.Error.WriteLine($"  Line: {ex.LineNumber}");
        return null;
    }
    catch (FileNotFoundException)
    {
        Console.Error.WriteLine($"[ERROR] File not found: {path}");
        return null;
    }
    catch (UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"[ERROR] No permission to read: {path}");
        return null;
    }
}

public static bool SafeWriteDcf(DeviceConfigurationFile dcf, string path)
{
    try
    {
        CanOpenFile.Dcf.WriteFile(dcf, path);
        return true;
    }
    catch (DcfWriteException ex)
    {
        Console.Error.WriteLine($"[ERROR] Failed to write DCF: {ex.Message}");
        return false;
    }
    catch (IOException ex)
    {
        Console.Error.WriteLine($"[ERROR] IO error writing '{path}': {ex.Message}");
        return false;
    }
}

public static bool SafeWriteEds(ElectronicDataSheet eds, string path)
{
    try
    {
        CanOpenFile.Eds.WriteFile(eds, path);
        return true;
    }
    catch (EdsWriteException ex)
    {
        Console.Error.WriteLine($"[ERROR] Failed to write EDS: {ex.Message}");
        return false;
    }
    catch (IOException ex)
    {
        Console.Error.WriteLine($"[ERROR] IO error writing '{path}': {ex.Message}");
        return false;
    }
}
```

---

## Diagnosing Parse Errors

When `EdsParseException` is thrown, use the additional properties for diagnostics:

```csharp
catch (EdsParseException ex)
{
    // Build a diagnostic message
    var sb = new System.Text.StringBuilder();
    sb.Append("EDS parse error");
    if (ex.SectionName != null)
        sb.Append($" in section [{ex.SectionName}]");
    if (ex.LineNumber.HasValue)
        sb.Append($" at line {ex.LineNumber}");
    sb.Append($": {ex.Message}");

    // Stable machine-readable condition code (v1.13.0) — e.g. "UNKNOWN_BOOLEAN_TOKEN"
    if (ex.Code != null)
        sb.Append($" [{ex.Code}]");

    Console.Error.WriteLine(sb.ToString());
    // Example: "EDS parse error in section [DeviceInfo] at line 42: Invalid VendorNumber format"
}
```

---

## Testing without Files

Use `ReadString` methods to test error handling without files on disk:

```csharp
// Test that a malformed EDS throws correctly
string brokenEds = "[FileInfo]\nFileName=test.eds\n"; // missing [DeviceInfo]

try
{
    var eds = CanOpenFile.Eds.ReadString(brokenEds);
    // Should not reach here
}
catch (EdsParseException ex)
{
    Assert.Contains("DeviceInfo", ex.Message);
}
```

---

## See Also

- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [Migration Guide](migration.md)
- [API Reference](api-reference.md)
