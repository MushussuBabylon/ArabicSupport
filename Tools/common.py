"""Shared paths and helpers of the font tools."""

from __future__ import annotations

import json
import re
from pathlib import Path


ROOT = Path(__file__).resolve().parent.parent
CONFIG = ROOT / "Tools" / "fonts.json"
SOURCES = ROOT / "FontSources"
LIBRARY_DIR = ROOT / "FontLibrary"
USAGE = """Arabic Support - every font tool of the mod (run from the repository root).

    python Tools/fonts.py build --ttf               fonts.json "mod" list      -> Fonts/<Id>.fontbundle + <Id>.ttf
    python Tools/fonts.py build --library           fonts.json "library" list  -> FontLibrary/
    python Tools/fonts.py build Cairo-Bold --ttf    only one font
    python Tools/fonts.py check [--quick] [--json FILE]     project self check
    python Tools/fonts.py measure Fonts/*.ttf       (or: report)               line metric numbers
    python Tools/fonts.py selftest                                             LZ4 / bundle round trips

Packages: fonttools pillow; "build" also needs UnityPy ttfautohint-py.
Font sources are in FontSources/. To add a font: put its file in FontSources/Arabic/, add its copyright
notice to LICENSE under "### <Name>" and add an entry with "license": "<Name>" to Tools/fonts.json.
"""


def read_config() -> dict:
    """Reads fonts.json."""
    return json.loads(CONFIG.read_text(encoding="utf-8"))


# Returns the font names that LICENSE has a notice for.
def license_notices() -> set:
    return set(re.findall(r"(?m)^### (\S+)\s*$", (ROOT / "LICENSE").read_text(encoding="utf-8")))
