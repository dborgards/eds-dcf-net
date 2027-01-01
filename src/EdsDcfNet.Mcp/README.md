# edsdcf-mcp — MCP server for CANopen device files

`edsdcf-mcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server that lets AI
assistants read, validate and explain CANopen device files: CiA 306 **EDS** and **DCF**, and
CiA 311 and CiA 1311-1 **XDD** and **XDC**. It is built on EdsDcfNet and the official MCP C# SDK and talks MCP
over stdin/stdout. The assistant passes file paths on the local machine; every tool only reads.

> Status: prototype. The tool names and result shapes may still change.

## Tools

| Tool | What it does |
|---|---|
| `describe_device` | Vendor, product, revision, supported baud rates, PDO and object counts; node-ID and baud rate of a DCF/XDC. |
| `validate_file` | All findings with rule code, message and (EDS/DCF) line, section and key. EDS/DCF use the `edsdcf-check` rules, optionally with device profile checks (`profiles`, `profile`); XDD/XDC include XML reader diagnostics and model validation. For FD XML, `profiles` checks logical devices declaring CiA 401-F 1.0, 402-6 1.0, 406-F 1.1, 408-B 1.0 with 408-F 1.1, 410-F 1.1 or 463-F 1.0 in 1030h and reports other profiles as unchecked. |
| `explain_rule` | Meaning, default severity and CiA reference of a rule code such as `VAL001`. |
| `list_rules` | The whole rule catalog. |
| `list_objects` | Object dictionary entries, filtered by text and index range. |
| `get_object` | Everything the file defines for one object or sub-index (`0x1018`, `0x1018:01`). |
| `explain_pdo_mapping` | For each RPDO/TPDO: COB-ID and CAN identifier (`$NODEID` resolved), enabled flag, transmission type, inhibit time, event timer and the mapped objects with bit offset and length. Reports unknown or non-mappable objects, length mismatches, wrong access direction, undeclared dummies and frames over 64 bits for classic CAN. CANopen FD uses the shared mapping checks up to 512 bits and independent PDO permissions. |

For strict FD XML input call `validate_file` with
`{"path":"Probe.xdc","fdStrict":true}`. For Annex A validation of the
original document, the server operator must set `CIA1311_DIR` to a trusted
directory with the five local XSD files. Pass `"fdSchema":true` to enable it.
This implies strict mode. Invalid schema setup is a tool error. A rejected
input is a `LIB002` finding. Both options conflict with `fdCompatibility`.
The server loads schemas only for FD XML. Classic EDS, DCF, XDD and XDC
retain their default behavior even without a schema directory. The report
note identifies skipped FD checks and XML reader failures.

For older CANopen FD XDD/XDC files, call `validate_file` with
`{"path":"legacy.xdc","fdCompatibility":true}`. This opt-in mirrors
`edsdcf-check --fd-compatibility`. It accepts blank limit placeholders,
checks node-relative defaults and reports legacy Boolean type 0001h and
unassigned node-ID zero as warnings. Reader diagnostics remain visible.

Results are returned as structured content (with an output schema) and as JSON text.

## Installation

The server runs on .NET 10 or newer. Until it is published, run it from a clone:

```bash
dotnet run --project src/EdsDcfNet.Mcp
```

Once published as a .NET tool:

```bash
dotnet tool install --global EdsDcfNet.Mcp
edsdcf-mcp --version
```

## Client configuration

Claude Desktop (`claude_desktop_config.json`) or any client that uses the same format:

```json
{
  "mcpServers": {
    "edsdcf": {
      "command": "edsdcf-mcp"
    }
  }
}
```

Claude Code:

```bash
claude mcp add edsdcf -- edsdcf-mcp
```

VS Code (`.vscode/mcp.json`):

```json
{
  "servers": {
    "edsdcf": {
      "type": "stdio",
      "command": "edsdcf-mcp"
    }
  }
}
```

To run from a clone instead, use `"command": "dotnet"` with
`"args": ["run", "--project", "/path/to/eds-dcf-net/src/EdsDcfNet.Mcp"]`.

## Example prompts

- "Check `~/devices/drive.eds` and explain every error."
- "Which objects does TPDO1 of `node5.dcf` send, and at which bit positions?"
- "What does finding PRF002 mean?"
- "List the manufacturer-specific objects in `io-module.xdd`."

### FD roles

Pass `fdRoles` to `validate_file` as a comma-separated string such as
`"sync-producer,time"`. Other names are `sync-consumer`, `emcy-producer` and
`nmt-manager`. The same requirements apply with `fdCompatibility` enabled.
