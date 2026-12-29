#!/usr/bin/env python3
"""Command line of all the font tools: python Tools/fonts.py --help"""

from __future__ import annotations

import sys

from build_fonts import main_build
from common import USAGE
from fontmetrics import _cli
from unityfs import _selftest
from verify_fonts import main_check


def main(argv=None) -> int:
    argv = sys.argv[1:] if argv is None else argv
    if not argv or argv[0] in ("-h", "--help"):
        print(USAGE)
        return 0 if argv else 2
    command, rest = argv[0], argv[1:]
    if command == "build":
        return main_build(rest)
    if command == "check":
        return main_check(rest)
    if command in ("measure", "report"):
        return _cli(["fonts.py", command] + rest)
    if command == "selftest":
        return _selftest()
    print(USAGE)
    return 2


if __name__ == "__main__":
    sys.exit(main())
