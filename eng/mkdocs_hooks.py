"""MkDocs hooks for the EdsDcfNet website (wired up under `hooks:` in mkdocs.yml).

Two jobs:

1. GitHub Pages custom domains are published with the site artifact. MkDocs does not copy the
   repository-root `CNAME` into `site/`, so the hook writes it after the build.

2. A few pages still mention repository files that live outside `docs/`. Those GitHub URLs stay
   valid; leftover wiki URLs, if any slip in, are rewritten to the matching site page so a
   retired wiki cannot leave a dead link in the published site.
"""

from __future__ import annotations

import shutil
from pathlib import Path

WIKI_PREFIX = "https://github.com/dborgards/eds-dcf-net/wiki"
SITE_PREFIX = "https://www.eds-dcf.net"

WIKI_PAGES = {
    "": "/",
    "Home": "/",
    "Getting-Started": "/getting-started/",
    "Reading-EDS-Files": "/reading-eds-files/",
    "Reading-and-Writing-DCF-Files": "/reading-and-writing-dcf-files/",
    "Working-with-CPJ-Files": "/working-with-cpj-files/",
    "Reading-and-Writing-XDD-XDC-Files": "/reading-and-writing-xdd-xdc-files/",
    "EDS-to-DCF-Conversion": "/eds-to-dcf-conversion/",
    "Object-Dictionary": "/object-dictionary/",
    "Device-Profile-Checks": "/device-profile-checks/",
    "Command-Line-Checker": "/command-line-checker/",
    "API-Reference": "/api-reference/",
    "Error-Handling": "/error-handling/",
    "Migration-Guide": "/migration/",
    "Architecture": "/architecture/overview/",
    "Glossary": "/glossary/",
    "Contributing": "/contributing/",
}


def on_page_markdown(markdown, page, config, files):
    if WIKI_PREFIX not in markdown:
        return markdown

    def replace(url_tail: str) -> str:
        page_name, _, anchor = url_tail.partition("#")
        page_name = page_name.strip("/")
        dest = WIKI_PAGES.get(page_name)
        if dest is None:
            return SITE_PREFIX + "/"
        href = SITE_PREFIX + dest
        if anchor:
            href += f"#{anchor}"
        return href

    out = []
    i = 0
    while True:
        start = markdown.find(WIKI_PREFIX, i)
        if start < 0:
            out.append(markdown[i:])
            break
        out.append(markdown[i:start])
        end = start + len(WIKI_PREFIX)
        tail = []
        while end < len(markdown) and markdown[end] not in " \t\r\n)\"'>":
            tail.append(markdown[end])
            end += 1
        out.append(replace("".join(tail)))
        i = end
    return "".join(out)


def on_post_build(config):
    src = Path(config["docs_dir"]).parent / "CNAME"
    dest = Path(config["site_dir"]) / "CNAME"
    if src.is_file():
        shutil.copyfile(src, dest)
