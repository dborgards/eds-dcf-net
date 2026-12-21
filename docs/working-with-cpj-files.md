# Working with CPJ Files

A **Nodelist Project (CPJ)** file is a CiA 306-3 format that describes the complete network topology of a CANopen system. It lists all nodes with their node IDs, names, and associated DCF file references.

CPJ files use the same INI-based syntax as EDS and DCF files.

---

## Reading a CPJ File

```csharp
using EdsDcfNet;

// Read from file
var cpj = CanOpenFile.Cpj.ReadFile("nodelist.cpj");

// Read from string
string content = File.ReadAllText("nodelist.cpj");
var cpjFromString = CanOpenFile.Cpj.ReadString(content);
```

---

## The `NodelistProject` Model

```
NodelistProject
├── Networks                 — List of NetworkTopology objects
│   └── NetworkTopology
│       ├── NetName          — Network name
│       ├── NetRefd          — Optional reference (e.g., database ID)
│       ├── EdsBaseName      — Optional base path for EDS/DCF files
│       ├── Nodes            — Dictionary<byte, NetworkNode> (key = node ID)
│       │   └── NetworkNode
│       │       ├── NodeId       — Node address (1–127)
│       │       ├── Present      — Whether the node is physically present
│       │       ├── Name         — Human-readable node name
│       │       ├── Refd         — Optional reference
│       │       └── DcfFileName  — Filename of the associated DCF
│       └── RemainingEntries — keys not mapped onto a property (v1.15.0)
└── AdditionalSections       — Unknown sections (preserved for round-trip)
```

---

## Iterating Networks and Nodes

```csharp
var cpj = CanOpenFile.Cpj.ReadFile("production.cpj");

foreach (var network in cpj.Networks)
{
    Console.WriteLine($"Network: {network.NetName}");

    foreach (var (nodeId, node) in network.Nodes)
    {
        string status = node.Present ? "present" : "absent";
        Console.WriteLine($"  [{nodeId:D3}] {node.Name,-20} ({status}) → {node.DcfFileName}");
    }
}
```

---

## Creating a CPJ Programmatically

```csharp
using EdsDcfNet;
using EdsDcfNet.Models;

var project = new NodelistProject();

var network = new NetworkTopology
{
    NetName = "Production Line 1",
    EdsBaseName = "C:\\Config\\DCF\\"
};

network.Nodes[1] = new NetworkNode
{
    NodeId = 1,
    Present = true,
    Name = "PLC",
    DcfFileName = "plc_node1.dcf"
};

network.Nodes[2] = new NetworkNode
{
    NodeId = 2,
    Present = true,
    Name = "Drive",
    DcfFileName = "drive_node2.dcf"
};

network.Nodes[3] = new NetworkNode
{
    NodeId = 3,
    Present = false,   // configured but not currently plugged in
    Name = "Spare IO",
    DcfFileName = "io_node3.dcf"
};

project.Networks.Add(network);
```

---

## Writing a CPJ File

```csharp
// Write to file (UTF-8 without BOM, nodes ordered by node ID)
CanOpenFile.Cpj.WriteFile(project, "network.cpj");

// Write to string
string cpjContent = CanOpenFile.Cpj.WriteToString(project);
```

**Ordering:** Nodes are written sorted by node ID. Since v1.16.0, a topology read from a file keeps its original section name, including numbering gaps or casing. New topologies receive unused `[Topology]`, `[Topology2]`, `[Topology3]`, etc. names; names retained by other topologies are reserved to avoid collisions.

---

## Multiple Networks

A CPJ file can contain multiple network topologies:

```csharp
var project = new NodelistProject();

project.Networks.Add(new NetworkTopology
{
    NetName = "Line A",
    Nodes =
    {
        [1] = new NetworkNode { NodeId = 1, Present = true, Name = "PLC-A",   DcfFileName = "plc_a.dcf" },
        [2] = new NetworkNode { NodeId = 2, Present = true, Name = "Drive-A", DcfFileName = "drive_a.dcf" }
    }
});

project.Networks.Add(new NetworkTopology
{
    NetName = "Line B",
    Nodes =
    {
        [1] = new NetworkNode { NodeId = 1, Present = true, Name = "PLC-B",   DcfFileName = "plc_b.dcf" },
        [5] = new NetworkNode { NodeId = 5, Present = true, Name = "IO-B",    DcfFileName = "io_b.dcf" }
    }
});

// Written as [Topology] and [Topology2] in the CPJ file
CanOpenFile.Cpj.WriteFile(project, "multiline.cpj");
```

---

## Finding a Node by ID

```csharp
var network = cpj.Networks.FirstOrDefault(n => n.NetName == "Production Line 1");

if (network != null && network.Nodes.TryGetValue(3, out var node))
{
    Console.WriteLine($"Node 3: {node.Name}, DCF: {node.DcfFileName}");
}
```

---

## CPJ + DCF Workflow

A typical workflow for configuring a network:

```csharp
using EdsDcfNet;
using EdsDcfNet.Models;

// 1. Read all EDS files and convert to DCF
var plcEds  = CanOpenFile.Eds.ReadFile("plc.eds");
var ioEds   = CanOpenFile.Eds.ReadFile("io_module.eds");

var plcDcf  = CanOpenFile.Eds.ConvertToDcf(plcEds,  nodeId: 1, baudrate: 500, nodeName: "PLC");
var ioDcf   = CanOpenFile.Eds.ConvertToDcf(ioEds,   nodeId: 2, baudrate: 500, nodeName: "IO Module");

CanOpenFile.Dcf.WriteFile(plcDcf, "plc_node1.dcf");
CanOpenFile.Dcf.WriteFile(ioDcf,  "io_node2.dcf");

// 2. Create the network topology
var project = new NodelistProject();
project.Networks.Add(new NetworkTopology
{
    NetName = "My Network",
    Nodes =
    {
        [1] = new NetworkNode { NodeId = 1, Present = true, Name = "PLC",       DcfFileName = "plc_node1.dcf" },
        [2] = new NetworkNode { NodeId = 2, Present = true, Name = "IO Module", DcfFileName = "io_node2.dcf" }
    }
});
CanOpenFile.Cpj.WriteFile(project, "my_network.cpj");
```

---

## Nodes and present flags (v1.15.0)

CiA 306-3 Table 3 codes `Nodes` as hexadecimal (`0x` prefix) and `NodeXPresent` as `0x00` or `0x01`.

- A missing `Nodes` entry is reported as `CPJ_MISSING_NODES`. The writer emits the number of nodes in the model.
- A value without the `0x` prefix is still read with the usual number rules and reported as `CPJ_NODES_NOT_HEX`. `StrictParsing` throws.
- An invalid `Nodes` value is `CPJ_INVALID_NODES`.
- When the declared count differs from the number of loaded `NodeXPresent` entries, the reader reports `CPJ_NODE_COUNT_MISMATCH`.
- Known present tokens, case-insensitive: `0x01`, `0x1`, `1`, `true`, `yes`, `0x00`, `0x0`, `0`, `false`, `no`. Any other non-empty value is reserved (`CPJ_RESERVED_NODE_PRESENT`): lenient mode treats it as not present; strict mode throws. An empty `NodeXPresent` does not load the node.
- `NodeXName`, `NodeXRefd`, or `NodeXDCFName` without a loaded `NodeXPresent` stays in `NetworkTopology.RemainingEntries` and is reported as `CPJ_NODE_ENTRY_WITHOUT_PRESENT`. Strict mode does not throw for that case. The writer emits `RemainingEntries` after the generated keys; a key the writer generates (`NetName`, `NetRefd`, `Nodes`, `EDSBaseName`, and every key of a loaded node) wins.

## Round-Trip Fidelity

Unknown CPJ sections are preserved in `AdditionalSections` and written back in reader order. Since v1.16.0, they also retain placement before the next generated source section; trailing and newly added sections follow generated content. Unknown keys inside a topology section are preserved in `RemainingEntries`:

```csharp
var cpj = CanOpenFile.Cpj.ReadFile("vendor_tool.cpj");
// Modify only what you need...
CanOpenFile.Cpj.WriteFile(cpj, "vendor_tool_modified.cpj");
// Vendor-specific sections are preserved
```

To keep the file's own comments, spelling and line endings as well, update the text instead of regenerating it:

```csharp
string text = File.ReadAllText("vendor_tool.cpj");
var cpj = CanOpenFile.Cpj.ReadString(text);
cpj.Networks[0].Nodes[1].Name = "Pump";

string updated = CanOpenFile.Cpj.UpdateString(text, cpj);   // only the Node1Name line differs
```

See [`UpdateString`](api-reference.md#update-an-existing-text-in-place-updatestring).

---

## See Also

- [Reading EDS Files](reading-eds-files.md)
- [Reading and Writing DCF Files](reading-and-writing-dcf-files.md)
- [EDS to DCF Conversion](eds-to-dcf-conversion.md)
- [API Reference](api-reference.md)
