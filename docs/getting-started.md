# Getting Started

This page walks you through installing EdsDcfNet and using it for the first time.

---

## Installation

### NuGet Package Manager (CLI)

```bash
dotnet add package EdsDcfNet
```

### Package Manager Console (Visual Studio)

```powershell
Install-Package EdsDcfNet
```

### PackageReference (`.csproj`)

```xml
<PackageReference Include="EdsDcfNet" Version="1.18.0" />
```

---

## Requirements

| Scenario | Requirement |
|----------|-------------|
| **Consuming the NuGet package** | Any .NET Standard 2.0 compatible runtime, including .NET Framework 4.6.1+, .NET Core 2.0+, .NET 5+, Unity, Xamarin and Mono |
| **Running the command-line checker** | .NET 10 or later |
| **Building from source** | .NET SDK 11.0.101 with latest patch roll-forward (`global.json`), C# `LangVersion=latest` |

> **Strong naming (v1.13.0):** `EdsDcfNet.dll` is strong-named as of 1.13.0. The key is committed and public — it provides assembly identity only, not authenticity. On .NET (Core) 5+ nothing changes; .NET Framework consumers that referenced the previously unsigned assembly must **rebuild** against 1.13.0 (no source changes required).

EdsDcfNet has **zero external dependencies** — installing the package is all you need.

New code should use the **format entry points** on `CanOpenFile` (`Eds`, `Dcf`, `Cpj`, `Xdd`, `Xdc`) instead of the legacy `Read*` / `Write*` facade methods. See [Migration Guide](migration.md) if you are upgrading existing code.

---

## Quick Start

### Checking a file before import

To check an EDS or DCF without writing C# code, install the separate .NET tool and pass the file path.

```bash
dotnet tool install --global EdsDcfNet.Checker --version 1.18.0
edsdcf-check --profiles device.eds
```

Omit `--profiles` for the general checks. Version 1.18.0 adds optional CiA 401 and 408 checks. The source on `main` also checks CiA 402, 404, 406, 410 and 450. See [Device Profile Checks](device-profile-checks.md) for example findings or [the C# API](api-reference.md#device-profile-options-v1180) to use the same rules in your application.

### Reading an EDS File

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");

Console.WriteLine($"Product:  {eds.DeviceInfo.ProductName}");
Console.WriteLine($"Vendor:   {eds.DeviceInfo.VendorName}");
Console.WriteLine($"Order:    {eds.DeviceInfo.OrderCode}");
Console.WriteLine($"Objects:  {eds.ObjectDictionary.Objects.Count}");
```

### Writing an EDS File

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
eds.FileInfo.FileRevision++;

CanOpenFile.Eds.WriteFile(eds, "device_updated.eds");
```

### Reading a DCF File

```csharp
using EdsDcfNet;

var dcf = CanOpenFile.Dcf.ReadFile("configured_device.dcf");

Console.WriteLine($"Node ID:   {dcf.DeviceCommissioning.NodeId}");
Console.WriteLine($"Baudrate:  {dcf.DeviceCommissioning.Baudrate} kbit/s");
Console.WriteLine($"Node Name: {dcf.DeviceCommissioning.NodeName}");
```

### Converting EDS to DCF

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 2, baudrate: 500, nodeName: "MyDevice");

CanOpenFile.Dcf.WriteFile(dcf, "device_node2.dcf");
```

### Typed Object Dictionary Access

```csharp
using EdsDcfNet;
using EdsDcfNet.Extensions;

var dcf = CanOpenFile.Dcf.ReadFile("configured_device.dcf");
var od = dcf.ObjectDictionary;

// Read as .NET types derived from each entry's CANopen DataType
ushort heartbeat = od.GetParameterValue<ushort>(0x1017);
uint mapping = od.GetParameterValue<uint>(0x1A00, 0x01);

// Write typed values (validated and formatted into ParameterValue)
od.SetParameterValue(0x1017, (object)(ushort)1000);
od.SetParameterValue(0x1A00, 0x01, (object)0x60000108U);

CanOpenFile.Dcf.WriteFile(dcf, "configured_device_updated.dcf");
```

Full mapping, `$NODEID` evaluation, and exception behavior: [Object Dictionary](object-dictionary.md#typed-value-access-v1110).

### Reading an XDD File (CiA 311 XML)

```csharp
using EdsDcfNet;

// Read XDD file — returns the same ElectronicDataSheet model as Eds.ReadFile
var xdd = CanOpenFile.Xdd.ReadFile("device.xdd");

Console.WriteLine($"Device: {xdd.DeviceInfo.ProductName}");
Console.WriteLine($"Vendor: {xdd.DeviceInfo.VendorName}");

// Optional: access the typed ApplicationProcess model (CiA 311 §6.4.5)
if (xdd.ApplicationProcess is { } ap)
{
    foreach (var param in ap.ParameterList)
    {
        var name = param.LabelGroup.GetDisplayName() ?? param.UniqueId;
        Console.WriteLine($"Parameter: {name}");
    }
}
```

### Reading an XDC File (CiA 311 XML)

```csharp
using EdsDcfNet;

// Read XDC file — returns the same DeviceConfigurationFile model as Dcf.ReadFile
var xdc = CanOpenFile.Xdc.ReadFile("configured_device.xdc");

Console.WriteLine($"Node ID:  {xdc.DeviceCommissioning.NodeId}");
Console.WriteLine($"Baudrate: {xdc.DeviceCommissioning.Baudrate} kbit/s");
```

### Working with Nodelist Projects (CPJ)

```csharp
using EdsDcfNet;
using EdsDcfNet.Models;

// Read an existing CPJ
var cpj = CanOpenFile.Cpj.ReadFile("nodelist.cpj");

foreach (var network in cpj.Networks)
{
    Console.WriteLine($"Network: {network.NetName}");
    foreach (var node in network.Nodes.Values)
    {
        Console.WriteLine($"  Node {node.NodeId}: {node.Name} → {node.DcfFileName}");
    }
}

// Create a new CPJ
var project = new NodelistProject();
project.Networks.Add(new NetworkTopology
{
    NetName = "Production Line 1",
    Nodes =
    {
        [2] = new NetworkNode { NodeId = 2, Present = true, Name = "PLC",       DcfFileName = "plc.dcf" },
        [3] = new NetworkNode { NodeId = 3, Present = true, Name = "IO Module", DcfFileName = "io.dcf"  }
    }
});
CanOpenFile.Cpj.WriteFile(project, "network.cpj");
```

### Writing XDD / XDC Files

```csharp
// Write to XDD/XDC file
CanOpenFile.Xdd.WriteFile(xdd, "device_output.xdd");
CanOpenFile.Xdc.WriteFile(xdc, "configured_output.xdc");

// Write to string
string xddContent = CanOpenFile.Xdd.WriteToString(xdd);
string xdcContent = CanOpenFile.Xdc.WriteToString(xdc);
```

---

## Stream-based I/O

All format entry points support reading and writing from streams. Stream overloads do **not** dispose the stream — the caller owns stream lifetime.

```csharp
using EdsDcfNet;
using System.IO;

using var stream = File.OpenRead("device.eds");
var eds = CanOpenFile.Eds.ReadStream(stream);

using var outStream = new MemoryStream();
CanOpenFile.Eds.WriteStream(eds, outStream);
```

---

## Async File I/O

```csharp
using EdsDcfNet;
using System.Threading;

using var cts = new CancellationTokenSource();

var eds = await CanOpenFile.Eds.ReadFileAsync("device.eds", cancellationToken: cts.Token);
eds.FileInfo.FileRevision++;
await CanOpenFile.Eds.WriteFileAsync(eds, "device_updated.eds", cancellationToken: cts.Token);
```

---

## Model Validation

Validate models before writing to catch invalid commissioning values and inconsistent object dictionary definitions:

```csharp
using EdsDcfNet;
using EdsDcfNet.Validation;

var dcf = CanOpenFile.Dcf.ReadFile("configured_device.dcf");

IReadOnlyList<ValidationIssue> issues = CanOpenFile.Validate(dcf);
if (issues.Count > 0)
{
    foreach (var issue in issues)
        Console.WriteLine(issue);
}

// Or validate automatically on write:
CanOpenFile.Dcf.WriteFile(dcf, "updated.dcf", CanOpenWriteOptions.Validated);
```

`CanOpenWriteOptions.Validated` works on all format entry point write methods (`Eds`, `Dcf`, `Cpj`, `Xdd`, `Xdc`).

---

## Selecting Write Validation Rules (v1.16.0)

```csharp
using EdsDcfNet.Validation;

var writeOptions = new CanOpenWriteOptions
{
    ValidateBeforeWrite = true,
    ValidationOptions = CanOpenValidationOptions.Strict,
    AllowWarnings = true
};
CanOpenFile.Dcf.WriteFile(dcf, "checked.dcf", writeOptions);
```

`ValidationOptions` selects the rules when `ValidateBeforeWrite` is enabled. In this example, `AllowWarnings` (v1.17.0) lets a DCF with only warnings be written. Omit that setting to block the write on warnings as well. To check source files before import, use [the INI validation API](api-reference.md#raw-ini-validation-v1160) or install the [command-line checker](command-line-checker.md).

For XDD/XDC device functions, LEDs, and module interfaces, see [typed profile editing](reading-and-writing-xdd-xdc-files.md#typed-device-and-module-profiles-v1160).

---

## Input Size Limits

All read methods apply a default input size limit of **10 MiB**. Override per operation with `CanOpenFileOptions`:

```csharp
var xdd = CanOpenFile.Xdd.ReadFile(
    "large-device.xdd",
    new CanOpenFileOptions { MaxInputSize = 50L * 1024 * 1024 });
```

---

## Strict Parsing and Parse Diagnostics

Reads are **lenient by default**: malformed tokens (unknown boolean or access-type values, duplicate INI keys, unknown XDD baud rates, …) are silently coerced to defaults so real-world manufacturer files keep loading.

Two opt-in alternatives exist for tooling that needs more control:

```csharp
// 1. Strict parsing (v1.12.0) — malformed tokens throw EdsParseException
var edsStrict = CanOpenFile.Eds.ReadFile(
    "device.eds",
    new CanOpenFileOptions { StrictParsing = true });

// 2. Parse diagnostics (v1.13.0) — keep the model, report every repair
var result = CanOpenFile.Eds.ReadFileWithDiagnostics("device.eds");
foreach (var d in result.Diagnostics)
    Console.WriteLine(d);   // [Warning] UNKNOWN_ACCESS_TYPE_TOKEN at 1800sub1.AccessType: …
```

Details: [Error Handling](error-handling.md#parse-diagnostics-v1130).

---

## Working with Strings (No File System)

Use `ReadString` and `WriteToString` to work entirely in memory. This example converts a minimal EDS to a DCF and round-trips a CPJ network.

```csharp
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadString("[DeviceInfo]\nProductName=Sensor\n");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 3);
string dcfContent = CanOpenFile.Dcf.WriteToString(dcf);

var project = CanOpenFile.Cpj.ReadString("[Topology]\nNetName=Lab\nNodes=0x01\nNode3Present=0x01\n");
string cpjContent = CanOpenFile.Cpj.WriteToString(project);
var cpj = CanOpenFile.Cpj.ReadString(cpjContent);
Console.WriteLine(cpj.Networks[0].NetName); // Lab
```

---

## Next Steps

- [Migration Guide](migration.md) — upgrade from legacy facade methods
- [Reading EDS Files](reading-eds-files.md) — detailed EDS parsing
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md) — full DCF workflow
- [Reading and Writing XDD/XDC Files](reading-and-writing-xdd-xdc-files.md) — CiA 311 XML formats and ApplicationProcess
- [Working with CPJ Files](working-with-cpj-files.md) — network topology
- [Object Dictionary](object-dictionary.md) — access and modify OD entries
- [EDS to DCF Conversion](eds-to-dcf-conversion.md) — conversion options
- [Error Handling](error-handling.md) — exceptions, strict parsing, parse diagnostics
- [API overview](api-reference.md) — entry points, options, and models
- [API](api/index.md) — generated type reference
