"""Regression tests for DefaultDocumentation Markdown processing."""

import unittest
from pathlib import Path
from runpy import run_path


api_docs = run_path(str(Path(__file__).with_name("api-docs-postprocess.py")))


class ApiDocsTests(unittest.TestCase):
    def test_only_unresolved_project_links_become_code(self):
        base = "https://learn.microsoft.com/en-us/dotnet/api/"
        helper = rf"[EdsDcfNet\.Parsers\.Helper]({base}edsdcfnet.parsers.helper 'Helper')"
        method = (
            r"[EdsDcfNet\.Parsers\.Helper\.Read\(System\.String\)]"
            rf"({base}edsdcfnet.parsers.helper.read#read(system-string) 'Helper.Read')"
        )
        framework = rf"[System\.String]({base}system.string 'System\.String')"
        local = "[CanOpenFile](CanOpenFile.md)"
        example = f"```text\n{helper}\n```"
        text = f"{helper} {method} {framework} {local}\n{example}"

        result = api_docs["format_upstream_links"](text, set(), ["EdsDcfNet"])

        self.assertEqual(
            result,
            rf"`Helper` `Helper.Read` [String]({base}system.string 'System\.String') {local}"
            f"\n{example}",
        )

    def test_member_remarks_stay_under_the_member(self):
        source = """## Reader Class
### Remarks
### Properties
## Reader.Name Property
### Remarks
```text
### Remarks
```
## Reader.Mode Property
### Methods
## Reader.Read() Method
### Remarks
"""
        expected = """# Reader Class
## Remarks
## Properties
### Reader.Name Property
#### Remarks
```text
### Remarks
```
### Reader.Mode Property
## Methods
### Reader.Read() Method
#### Remarks
"""
        self.assertEqual(api_docs["promote_headings"](source), expected)
