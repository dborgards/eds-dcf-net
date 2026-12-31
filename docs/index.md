---
title: Read and write CANopen device files in C#
description: EdsDcfNet reads and writes CiA 306 EDS, DCF and CPJ files and CiA 311 XDD and XDC files in pure .NET, with a typed Object Dictionary and no external dependencies.
hide:
  - navigation
  - toc
---

<div class="ed-home" markdown>

<section class="ed-hero" markdown>
<div class="ed-hero__grid" markdown>
<div markdown>

<span class="ed-hero__eyebrow">.NET · CiA 306 · CiA 311 · EDS · DCF · XDD · XDC</span>

# Read and write <em>CANopen</em> device files in C\# { .ed-hero__title }

Open EDS, DCF, CPJ, XDD and XDC files, edit the Object Dictionary, and write a configured
DCF or XDC for a network node — in a single strong-named package with no external dependencies.
{ .ed-hero__lead }

<div class="ed-hero__actions" markdown="span">
[Get started](getting-started.md){ .md-button .md-button--primary }
[API reference](api/index.md){ .md-button }
[:fontawesome-brands-github: GitHub](https://github.com/dborgards/eds-dcf-net){ .md-button }
</div>

<div class="ed-hero__badges" markdown="span">
[![NuGet](https://img.shields.io/nuget/v/EdsDcfNet?style=flat-square&logo=nuget&label=nuget&color=e0a045)](https://www.nuget.org/packages/EdsDcfNet)
[![CI](https://img.shields.io/github/actions/workflow/status/dborgards/eds-dcf-net/build.yml?branch=main&style=flat-square&logo=github&label=CI)](https://github.com/dborgards/eds-dcf-net/actions/workflows/build.yml)
![Targets](https://img.shields.io/badge/targets-netstandard2.0%20%7C%20net10.0-512bd4?style=flat-square&logo=dotnet)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](https://github.com/dborgards/eds-dcf-net/blob/main/LICENSE)
</div>

</div>
<div class="ed-hero__code" markdown>

<a class="ed-studio" href="https://studio.eds-dcf.net/">
  <img src="assets/eds-dcf-studio.svg" alt="" width="48" height="48">
  <span>
    <strong>EdsDcf Studio</strong>
    Edit and compare EDS, DCF, XDD and XDC files on your desktop.
  </span>
  <span aria-hidden="true">↗</span>
</a>

```csharp title="Read an EDS and write a configured DCF"
using EdsDcfNet;

var eds = CanOpenFile.Eds.ReadFile("device.eds");
var dcf = CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 3, baudrate: 500);
CanOpenFile.Dcf.WriteFile(dcf, "sensor_node3.dcf");
```

</div>
</div>
</section>

<section class="ed-section" markdown>

## Five formats, one Object Dictionary

EdsDcfNet covers a documented subset of **CiA 306-1 v1.4.0**, **CiA 306-3** and **CiA 311 v1.1.0**.
EDS and XDD describe a device; DCF and XDC hold the configured values for one node; CPJ lists the
nodes of a CANopen network.
{ .ed-section__lead }

<div class="grid cards" markdown>

-   :material-file-document-outline:{ .lg .middle } __EDS and DCF__

    ---

    Read and write INI device descriptions and configurations, including compact objects,
    modular devices and `$NODEID` formulas.

    [:octicons-arrow-right-24: Reading EDS files](reading-eds-files.md) ·
    [DCF files](reading-and-writing-dcf-files.md)

-   :material-file-xml-box:{ .lg .middle } __XDD and XDC__

    ---

    Parse and generate CiA 311 XML, including `ApplicationProcess`, typed device profiles
    and preserved unknown XML.

    [:octicons-arrow-right-24: XDD/XDC files](reading-and-writing-xdd-xdc-files.md)

-   :material-lan:{ .lg .middle } __CPJ nodelists__

    ---

    Read and write CiA 306-3 network topologies with node IDs, names and DCF file references.

    [:octicons-arrow-right-24: Working with CPJ files](working-with-cpj-files.md)

-   :material-swap-horizontal:{ .lg .middle } __EDS to DCF__

    ---

    Set the node ID and baud rate, then evaluate preserved `$NODEID` formulas with typed reads.

    [:octicons-arrow-right-24: EDS to DCF conversion](eds-to-dcf-conversion.md)

-   :material-book-open-variant:{ .lg .middle } __Object Dictionary__

    ---

    Query, create and modify objects and sub-objects, including typed .NET values derived
    from each entry's CANopen data type.

    [:octicons-arrow-right-24: Object dictionary](object-dictionary.md)

-   :material-clipboard-check-outline:{ .lg .middle } __Checker and profiles__

    ---

    Validate EDS and DCF files from the command line, and opt into CiA 401, 402, 404, 406, 408, 410 and 450
    profile checks.

    [:octicons-arrow-right-24: Command-line checker](command-line-checker.md) ·
    [Device profile checks](device-profile-checks.md)

</div>

</section>

<section class="ed-section" markdown>

## Checked, not assumed

Readers treat every length and count in a file as untrusted input. Writers can validate a model
before they replace a destination file.
{ .ed-section__lead }

<div class="grid cards ed-cards-2" markdown>

-   :material-shield-check-outline:{ .lg .middle } __Untrusted input__

    ---

    Reads apply a default 10 MiB input limit. Strict parsing fails fast on tokens the lenient
    reader would coerce, and parse diagnostics report every repair.

    [:octicons-arrow-right-24: Error handling](error-handling.md) ·
    [Options](options.md)

-   :material-file-check-outline:{ .lg .middle } __Validated writes__

    ---

    `CanOpenWriteOptions.Validated` checks commissioning values and Object Dictionary
    consistency before a write. File replacement behaviour is documented in the write contract.

    [:octicons-arrow-right-24: File-write contract](file-write-contract.md)

-   :material-source-branch:{ .lg .middle } __Versioned from commits__

    ---

    Semantic versioning computed from Conventional Commits by semantic-release, cut by hand
    from `main`.

    [:octicons-arrow-right-24: Changelog](changelog.md) ·
    [Contributing](contributing.md)

-   :material-sitemap:{ .lg .middle } __Architecture__

    ---

    The arc42 document records constraints, building blocks, runtime views and architecture
    decisions for contributors and integrators.

    [:octicons-arrow-right-24: Architecture](architecture/index.md)

</div>

</section>

<section class="ed-section" markdown>

## Install

```bash
dotnet add package EdsDcfNet
```

Targets `netstandard2.0` and `net10.0`. MIT licensed. CANopen, CiA, EDS, DCF, XDD and XDC are
names used by CAN in Automation (CiA); this project is not affiliated with or endorsed by CiA.

[Getting started](getting-started.md){ .md-button .md-button--primary }
[Migration](migration.md){ .md-button }
[Contributing](contributing.md){ .md-button }

</section>

</div>
