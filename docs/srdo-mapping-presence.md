# SRDO mapping presence

EDS/DCF can omit `SRDOMapping`, explicitly deny it with `SRDOMapping=0`, or permit
it with `SRDOMapping=1`. `CanOpenObject` and `CanOpenSubObject` retain both the
boolean permission and whether it was supplied:

| Declaration | `SrdoMapping` | `SrdoMappingSpecified` | EDS/DCF output |
|---|---|---|---|
| Omitted / new model | `false` | `false` | Key omitted |
| Explicit `0` | `false` | `true` | `SRDOMapping=0` |
| Explicit `1` | `true` | `true` | `SRDOMapping=1` |

The existing `bool SrdoMapping { get; set; }` API is unchanged. Every assignment
to it marks the permission as specified, including assignment of `false`. For
programmatically constructed models, explicitly assigning `false` therefore now
writes `SRDOMapping=0`.

```csharp
obj.SrdoMapping = false;           // Explicit denial; Specified becomes true.
obj.SrdoMappingSpecified = false;  // Clear the declaration; value becomes false.
obj.SrdoMappingSpecified = true;   // Declare the current value (here: false).
```

String/file reads, regular and validated writes, module fixed-object definitions
and EDS-to-DCF copies preserve the declaration. New replacement objects start
unspecified. Copies retain their own independent state.

For ordinary compact objects, synthesized sub-indices 1..254 inherit the parent
template's SRDO permission and presence. The generated count at sub-index 0 does
not inherit an SRDO declaration. An explicit sub-object section has its own
declaration, including an omitted key. Writers expand a sub-object whenever its
permission or presence differs from the template, so explicit denial or removal
cannot disappear during compact serialization. An explicit declaration on
sub-index 0 also forces its own section.

Presence tracks a supplied key, not lexical validity. An empty value is supplied
and retains the reader's existing false default. Unrecognized boolean tokens
retain the existing lenient diagnostic / strict exception behavior. Writers
normalize supplied values to `0` or `1`.

`PdoMapping` remains independent. Applications can use presence to decide whether
their own legacy compatibility fallback applies; EdsDcfNet adds no PDO-to-SRDO
fallback. This metadata concerns EDS/DCF. XDD/XDC serialization gains no new XML
attribute or SRDO round-trip guarantee from this change.
