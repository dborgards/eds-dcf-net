#!/usr/bin/env python3
"""Tidy up what DefaultDocumentation writes, for eng/build-api-docs.sh.

DefaultDocumentation names every page after the full name of the type it documents
(``Mdf4Net.Mdf4File.md``). The package already has its own directory under ``docs/api/``, so that
prefix is pure repetition in every URL; this script strips it: ``docs/api/Mdf4Net/Mdf4File.md``,
published as ``/api/Mdf4Net/Mdf4File/``. The namespace page of the root namespace becomes the
package's ``index.md``.

Usage:

    api-docs-postprocess.py <api-dir> <package>...

It renames the pages, fixes the links between them, and writes ``index.md`` plus the ``SUMMARY.md``
that mkdocs-literate-nav turns into the API tab.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

# The file-name part of a link whose target sits in the same directory. Only that part is matched:
# what may follow is an anchor full of parentheses (member signatures) and a quoted title, neither
# of which a regex should try to balance. Targets containing a "/" are cross-package links, and the
# links files already carry those renamed.
SAME_DIR_LINK = re.compile(r"\]\((?P<file>[^()\s/#]+\.md)(?=[#)\s])")

# A reference the generator could not resolve, rendered as a learn.microsoft.com link. Its text is
# the full name of the target, which is far too long to read inside a sentence. The quoted title is
# always present in the generator's output, which is what bounds the URL match.
UPSTREAM_LINK = re.compile(
    r"\[(?P<text>(?:[^\[\]\\]|\\.)*)\]"
    r"\((?P<url>https://learn\.microsoft\.com/en-us/dotnet/api/(?P<target>\S+)) '(?P<title>[^']*)'\)"
)

# Fenced blocks and code spans, whose contents are copied verbatim and must not be rewritten. An
# escaped backtick opens nothing — the generator writes the arity of a generic that way
# (``System\.Func\`1``), and pairing those up would swallow half a line of real text.
CODE = re.compile(r"```.*?```|(?<!\\)`[^`\n]*(?<!\\)`", re.DOTALL)

# A dotted name as the generator escapes it: "CanKit\.Abstractions\.API\.Can\.ICanBus\.ReceiveAsync"
# optionally followed by an escaped parameter list.
# The trailing bracket catches the halves a generic is split into: the generator emits
# "System.Nullable<", the argument, and ">" as three separate links. Both spellings of an angle
# bracket are accepted here and in ANGLE below. The generator writes `&lt;` inside link text and
# `\<` everywhere else, so shortening (which only ever reads link text) and fix_escaped_angles
# (which never touches a link's target or title) do not in fact overlap — but neither pass should
# depend on the other having run, or on that split staying the way it is.
ANGLE = re.compile(r"&lt;|&gt;|\\<|\\>")
QUALIFIED_NAME = re.compile(
    r"^(?P<name>[A-Za-z_][A-Za-z0-9_]*(?:\\\.[A-Za-z_][A-Za-z0-9_]*)+)"
    r"(?P<params>\\\(.*\\\))?"
    r"(?P<suffix>&lt;|&gt;|\\<|\\>)?$"
)


def rename(base: str, package: str) -> str:
    """Map a generated file name to its published one, within `package`."""
    stem, _, suffix = base.rpartition(".md")
    if suffix or not stem:  # not a .md file name
        return base
    if stem == package:
        return "index.md"
    if stem.startswith(package + ".") and len(stem) > len(package) + 1:
        return stem[len(package) + 1 :] + ".md"
    return base


def rewrite_links(text: str, package: str) -> str:
    return SAME_DIR_LINK.sub(lambda m: "](" + rename(m["file"], package), text)


def outside_code(text: str, transform) -> str:
    """Apply `transform` to everything that is not a fenced block or a code span."""
    out = []
    last = 0
    for match in CODE.finditer(text):
        out.append(transform(text[last : match.start()]))
        out.append(match.group(0))
        last = match.end()
    out.append(transform(text[last:]))
    return "".join(out)


def fix_escaped_angles(text: str) -> str:
    r"""Turn the generator's `\<` and `\>` into entities.

    The generator escapes every character it considers markdown-significant, angle brackets
    included. Python-Markdown honours `\>` but not `\<` — `<` is not in its escapable set — so a
    generic like `Nullable\<TimeSpan\>` renders with a visible backslash in headings and in the
    table of contents. Entities say the same thing in a way both agree on.
    """
    return outside_code(text, lambda part: part.replace(r"\<", "&lt;").replace(r"\>", "&gt;"))


def format_upstream_links(text: str, entities: set[str], packages: list[str]) -> str:
    """Shorten framework links and render unresolved project references as code.

    DefaultDocumentation points unresolved references at Microsoft Learn, including
    internal symbols from the packages being documented. Only framework references
    keep their original URL and title.
    """

    local_prefixes = tuple(package.lower() + "." for package in packages)

    def replace(match: re.Match) -> str:
        short = simple_name(match["text"], entities)
        if match["target"].lower().startswith(local_prefixes):
            # Internal symbols have no page on Microsoft Learn. Drop the XML signature
            # and Markdown escapes, which would otherwise be visible inside a code span.
            name = short.partition(r"\(")[0].replace("\\", "")
            return f"`{name}`"
        return f"[{short}]({match['url']} '{match['title']}')"

    return outside_code(text, lambda part: UPSTREAM_LINK.sub(replace, part))


def simple_name(text: str, entities: set[str]) -> str:
    parsed = QUALIFIED_NAME.match(text)
    if not parsed:
        return text
    segments = parsed["name"].split("\\.")
    params = parsed["params"] or ""
    # Each argument loses its namespace too — but only when none of them is itself generic, where
    # splitting on the comma would cut a type argument list in half.
    if params and not ANGLE.search(params):
        arguments = (argument.split(".")[-1].strip() for argument in params[2:-2].split(","))
        params = "\\(" + ", ".join(arguments) + "\\)"
    keep = 2 if (params or "\\.".join(segments[:-1]) in entities) else 1
    return "\\.".join(segments[-keep:]) + params + (parsed["suffix"] or "")


def collect_entities(api_dir: Path) -> set[str]:
    """Every upstream name the corpus links, so a container can be told from a namespace."""
    entities = set()
    for page in api_dir.glob("*/*.md"):
        for match in UPSTREAM_LINK.finditer(page.read_text(encoding="utf-8")):
            parsed = QUALIFIED_NAME.match(match["text"])
            if parsed and not parsed["params"]:
                entities.add(parsed["name"])
    return entities


def promote_headings(text: str) -> str:
    """Give each page a proper heading hierarchy.

    DefaultDocumentation writes every page assuming its members live on pages of their own, so it
    titles both the type and each of its members `##` and puts the "Properties"/"Methods" group
    headings at `###` — which, with the members inlined, nests the wrong way round and leaves the
    page without a level-one heading. Shifting the type title to `#`, the group headings to `##`
    and the member titles to `###` puts "Property Value"/"Parameters"/"Returns" (already `####`)
    back underneath the member they belong to. The generator uses `### Remarks` for both
    type and member remarks. Keep member remarks alongside the other member subsections.
    """
    out = []
    first = True
    in_member = False
    fenced = False
    for line in text.splitlines():
        if line.startswith("```"):
            fenced = not fenced
        elif not fenced:
            if line.startswith("## "):
                in_member = not first
                line = ("# " if first else "### ") + line[3:]
                first = False
            elif in_member and line.rstrip() == "### Remarks":
                line = "#### Remarks"
            elif line.startswith("### "):
                in_member = False
                line = "## " + line[4:]
        out.append(line)
    return "\n".join(out) + "\n"


def title_of(page: Path) -> str:
    """The display name for a page: the type name out of its '# Foo Interface' heading."""
    for line in page.read_text(encoding="utf-8").splitlines():
        if line.startswith("# "):
            # "# ICanBusService Interface" / "# CanKit\.Pro\.RawCan Namespace"
            heading = line[2:].strip().replace("\\", "")
            for kind in ("Class", "Struct", "Interface", "Enum", "Delegate", "Namespace"):
                if heading.endswith(" " + kind):
                    return heading[: -len(kind) - 1]
            return heading
    return page.stem


def is_namespace_page(page: Path) -> bool:
    """A namespace page lists the types of a namespace; every other page documents one type."""
    first = page.read_text(encoding="utf-8").split("\n", 1)[0]
    return first.startswith("# ") and first.rstrip().endswith(" Namespace")


def do_pages(api_dir: Path, packages: list[str]) -> None:
    summary = ["# API reference", "", "* [Overview](index.md)"]
    total = 0

    for package in packages:
        package_dir = api_dir / package
        if not package_dir.is_dir():
            raise SystemExit(f"{package_dir} does not exist — did the generator run?")
        for page in sorted(package_dir.glob("*.md")):
            new_name = rename(page.name, package)
            if new_name != page.name:
                page.replace(package_dir / new_name)

    # Which upstream names are entities rather than namespaces can only be told from the corpus as
    # a whole, so the rewriting waits until every package has been generated and renamed.
    entities = collect_entities(api_dir)

    for package in packages:
        package_dir = api_dir / package

        for page in sorted(package_dir.glob("*.md")):
            text = rewrite_links(page.read_text(encoding="utf-8"), package)
            text = format_upstream_links(text, entities, packages)
            page.write_text(fix_escaped_angles(promote_headings(text)), encoding="utf-8")

        index = package_dir / "index.md"
        if not index.exists():
            raise SystemExit(f"{index} is missing — the root namespace page was not generated.")

        pages = sorted(
            (p for p in package_dir.glob("*.md") if p.name != "index.md"),
            key=lambda p: p.stem.lower(),
        )
        # A package may hold more than its root namespace (CANopen has Emcy, Nmt, Pdo and Sdo).
        # Those pages are named "Sdo.SdoAbortCode.md", and belong under their namespace's own page
        # in the navigation. Sorting by name already puts each namespace ahead of its types.
        namespaces = sorted((p.stem for p in pages if is_namespace_page(p)), key=len, reverse=True)

        total += len(pages) - len(namespaces)
        summary.append(f"* [{package}]({package}/index.md)")
        for page in pages:
            if is_namespace_page(page):
                summary.append(f"    * [{page.stem}]({package}/{page.name})")
            elif any(page.stem.startswith(n + ".") for n in namespaces):
                summary.append(f"        * [{title_of(page)}]({package}/{page.name})")
            else:
                summary.append(f"    * [{title_of(page)}]({package}/{page.name})")

    (api_dir / "SUMMARY.md").write_text("\n".join(summary) + "\n", encoding="utf-8")
    write_overview(api_dir, packages, total)
    print(f"api docs: {total} type pages across {len(packages)} package(s)")


def write_overview(api_dir: Path, packages: list[str], total: int) -> None:
    lines = [
        "# API reference",
        "",
        "Generated from the XML documentation comments of the published assembly by",
        "`eng/build-api-docs.sh`, one page per public type. It is not checked in: every build of the",
        "website regenerates it from the sources, so it can never drift from the code.",
        "",
        "Everything listed here is the public surface of the `net10.0` build; the `netstandard2.0`",
        "build offers the same API.",
        "",
        "| Package | Types |",
        "| :--- | ---: |",
    ]
    for package in packages:
        count = len([p for p in (api_dir / package).glob("*.md") if not is_namespace_page(p)])
        lines.append(f"| [{package}]({package}/index.md) | {count} |")
    lines += [
        "",
        f"{total} types in total. For how to use them, start with",
        "[Getting started](../getting-started.md).",
        "",
    ]
    (api_dir / "index.md").write_text("\n".join(lines), encoding="utf-8")


def main(argv: list[str]) -> None:
    if len(argv) < 2:
        raise SystemExit(__doc__)
    do_pages(Path(argv[0]), argv[1:])


if __name__ == "__main__":
    main(sys.argv[1:])
