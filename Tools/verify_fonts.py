"""Project self check."""

from __future__ import annotations

import argparse
import json
import re
import sys
import xml.etree.ElementTree as ET
from fontTools.ttLib import TTFont
from io import BytesIO
from pathlib import Path

from common import CONFIG, LIBRARY_DIR, ROOT, SOURCES, license_notices, read_config
from fontmetrics import PRIMARY_SIZES, REPORT_SIZES, REQUIRED_RANGES, clipping_report, fit_line_metrics, harakat_fit, metrics_are_consistent, read_vertical_metrics
from unityfs import BundleError, find_sfnt, lz4_decompress, metrics_floats, read_bundle, read_unity_floats


# --- PROJECT CHECK



RESULTS = {"ok": 0, "warn": 0, "fail": 0}
DATA = {}


def say(level: str, title: str, detail: str = "") -> None:
    RESULTS[level] += 1
    tag = {"ok": "ok  ", "warn": "WARN", "fail": "FAIL"}[level]
    print(f"{tag} {title}" + (f"  {detail}" if detail else ""))


def check(cond: bool, title: str, detail: str = "", warn_only: bool = False) -> bool:
    say("ok" if cond else ("warn" if warn_only else "fail"), title, "" if cond else detail)
    return cond


def section(name: str) -> None:
    print(f"\n== {name}")


def configuration():
    section("configuration")
    config = read_config()
    cfg, lib = config["mod"], config["library"]
    notices = license_notices()
    fonts = cfg["fonts"]
    ids = [f["id"] for f in fonts]
    DATA["shipped_ids"] = ids
    check(len(ids) == len(set(ids)), "shipped font ids are unique")
    check(cfg["defaultFont"] in ids, f"default font {cfg['defaultFont']} is one of the shipped fonts")
    check(ids and ids[0] == cfg["defaultFont"], "the default font is the first entry", f"first is {ids[0] if ids else None}")
    rest = [f["family"].lower() for f in fonts[1:]]
    check(rest == sorted(rest), "the other shipped fonts are sorted A-Z by family")
    check(all(f["weight"] >= 700 and f["style"] in ("Bold", "ExtraBold", "Black") for f in fonts), "every shipped font is bold (weight 700 or more)")
    for f in fonts:
        check((SOURCES / f["file"]).exists(), f"source of {f['id']}", str(f["file"]))
        check(f["license"] in notices, f"license of {f['id']}", f"no '### {f['license']}' notice in LICENSE")
    check(len(ids) == 10, f"ten fonts ship with the mod (found {len(ids)})")

    lib_ids = [f["id"] for f in lib["fonts"]]
    check(len(lib_ids) == len(set(lib_ids)) and not set(lib_ids) & set(ids), "library ids are unique and not shipped twice")
    missing = [f["id"] for f in lib["fonts"] if not (SOURCES / f["file"]).exists()]
    check(not missing, "every library source file exists", ", ".join(missing))
    missing = [f["id"] for f in lib["fonts"] if f["license"] not in notices]
    check(not missing, "every library license exists", ", ".join(missing))
    built = {p.stem for p in LIBRARY_DIR.glob("*.fontbundle")}
    check(built == set(lib_ids), "FontLibrary/ has a bundle for every library entry and no other bundle",
          f"missing {sorted(set(lib_ids) - built)} extra {sorted(built - set(lib_ids))}")
    used = {f["file"].split("/", 1)[1] for f in fonts + lib["fonts"]}
    present = {p.name for p in (SOURCES / "Arabic").iterdir()}
    check(used == present, "FontSources/ holds exactly the sources the two font lists use",
          f"unused {sorted(present - used)} missing {sorted(used - present)}")
    lic_used = {f["license"] for f in fonts + lib["fonts"]}
    check(lic_used == notices, "every font notice in LICENSE belongs to a configured font", f"unused {sorted(notices - lic_used)}")
    DATA["library_ids"] = lib_ids

    settings = (ROOT / "Source" / "Settings" / "ArabicSupportSettings.cs").read_text(encoding="utf-8")
    m = re.search(r'DefaultArabicFont\s*=\s*"([^"]+)"', settings)
    check(bool(m) and m.group(1) == cfg["defaultFont"], "ArabicSupportSettings.DefaultArabicFont equals defaultFont in Tools/fonts.json",
          f"code has {m.group(1) if m else None}")
    prev = re.search(r'PreviousDefaultFont\s*=\s*"([^"]+)"', settings)
    ver = re.search(r"CurrentSettingsVersion\s*=\s*(\d+)", settings)
    check(bool(prev) and bool(ver) and int(ver.group(1)) >= 11 and prev.group(1) != cfg["defaultFont"],
          "settings migration moves old default saves to the new default", f"previous={prev and prev.group(1)} version={ver and ver.group(1)}")
    ids_in_code = set()
    for p in [CS_DIR / rel for rel in sorted({*cs_files("Release"), *cs_files("Release17")})]:
        code = "\n".join(line for line in p.read_text(encoding="utf-8").splitlines() if not line.lstrip().startswith("//"))
        ids_in_code |= set(re.findall(r'"([A-Za-z]+-(?:Regular|Medium|SemiBold|Bold|ExtraBold|Black))"', code))
    check(ids_in_code <= {cfg["defaultFont"], prev.group(1) if prev else ""}, "no other font id is written into the C# code", str(sorted(ids_in_code)))

    DATA["dll_default_current"] = {}
    for version in ("1.6", "1.7"):
        dll = ROOT / version / "Assemblies" / "ArabicSupport.dll"
        rel = dll.relative_to(ROOT).as_posix()
        if not dll.exists():
            say("warn", f"{rel} does not exist", "run the Build Mod workflow (dotnet build -c Release / Release17) and commit the DLL")
            DATA["dll_default_current"][version] = None
            continue
        blob = dll.read_bytes()
        has_new = cfg["defaultFont"].encode("utf-16le") in blob
        has_old = bool(prev) and prev.group(1).encode("utf-16le") in blob
        if has_new:
            say("ok", f"{rel} contains the default {cfg['defaultFont']}")
        else:
            say("warn", f"{rel} is OLDER than the source",
                f"it still has {prev.group(1) if has_old else 'another default font'}: run the Build Mod workflow and commit the DLLs")
        DATA["dll_default_current"][version] = bool(has_new)
    return cfg


def integrity(font: TTFont, name: str) -> None:
    cmap = font.getBestCmap()
    glyf = font["glyf"]

    def ink(cp):
        g = cmap.get(cp)
        if g is None:
            return False
        gl = glyf[g]
        if gl.isComposite():
            return any(glyf[c.glyphName].numberOfContours != 0 for c in gl.components)
        return gl.numberOfContours > 0

    sets = {
        "ASCII": range(0x21, 0x7F),
        "Latin-1 letters": [c for c in range(0xC0, 0x100) if c not in (0xD7, 0xF7)],
        "Arabic letters": list(range(0x0621, 0x063B)) + list(range(0x0641, 0x064B)),
        "Arabic shaped forms U+FE80-FEFC": range(0xFE80, 0xFEFD),
        "Arabic-Indic digits": range(0x0660, 0x066A),
        "Arabic punctuation": [0x060C, 0x061B, 0x061F],
        "harakat": list(range(0x064B, 0x0653)) + [0x0670],
        "placed harakat U+E400-EE6F": range(0xE400, 0xEE70),
    }
    bad = {k: [f"{c:04X}" for c in v if not ink(c)] for k, v in sets.items()}
    bad = {k: v for k, v in bad.items() if v}
    check(not bad, f"{name}: every character the mod draws has ink", "; ".join(f"{k}: {' '.join(v[:6])}" for k, v in bad.items()))

    # Extended letters (veh, tteh, ddal, oe, ...): a font need not carry them, but if it
    # carries the base letter the shaper will ask for its presentation forms too.
    import unicodedata
    missing_forms = []
    for cp in range(0xFB50, 0xFE00):
        parts = unicodedata.decomposition(chr(cp)).split()
        if len(parts) != 2 or parts[0] not in ("<isolated>", "<initial>", "<medial>", "<final>"):
            continue
        base = int(parts[1], 16)
        if 0x0671 <= base <= 0x06FF and ink(base) and not ink(cp):
            missing_forms.append(f"{cp:04X} (of {base:04X})")
    check(not missing_forms, f"{name}: shaped forms exist for every extended letter it carries",
          "missing " + ", ".join(missing_forms[:8]), warn_only=True)


def shipped_fonts(cfg, quick: bool):
    section("shipped fonts (Fonts/)")
    ids = [f["id"] for f in cfg["fonts"]]
    expected = {f"{i}.fontbundle" for i in ids} | {f"{i}.ttf" for i in ids}
    present = {p.name for p in (ROOT / "Fonts").iterdir()}
    check(present == expected, "Fonts/ holds a .fontbundle and a .ttf for every configured font and nothing else",
          f"missing {sorted(expected - present)} extra {sorted(present - expected)}")
    records = {}
    for font_id in ids:
        bpath, tpath = ROOT / "Fonts" / f"{font_id}.fontbundle", ROOT / "Fonts" / f"{font_id}.ttf"
        if not (bpath.exists() and tpath.exists()):
            continue
        raw, loose = bpath.read_bytes(), tpath.read_bytes()
        rec = {"bundleBytes": len(raw), "ttfBytes": len(loose)}
        try:
            b = read_bundle(raw)
            strict = all(lz4_decompress(blob, size, strict=True) for blob, size, fl in zip(b.packed_blocks, b.block_sizes, b.block_flags) if fl & 0x3F in (2, 3))
            strict = strict and bool(lz4_decompress(b.info_packed, len(b.info_raw), strict=True))
            off, length = find_sfnt(b.data)
            inside = b.data[off:off + length]
            check(strict, f"{font_id}: bundle is valid UnityFS v{b.version}, {len(b.block_sizes)} LZ4 block(s) pass the strict decoder")
            check(inside == loose, f"{font_id}: the .ttf is the font inside the bundle")
            floats = read_unity_floats(b.data, off, length)
            m = read_vertical_metrics(loose)
            want = metrics_floats(m["hhea_ascent"], -m["hhea_descent"], m["upm"])
            check(all(abs(floats[k] - v) < 1e-3 for k, v in want.items()) and abs(floats["m_FontSize"] - 16.0) < 1e-3,
                  f"{font_id}: the three metric numbers Unity keeps next to the font match hhea", str(floats))
            check(metrics_are_consistent(m) and m["fs_selection"] & 0x80, f"{font_id}: hhea, OS/2 typo and win metrics agree, line gap 0, USE_TYPO_METRICS on", str(m))
            font = TTFont(BytesIO(loose), checkChecksums=2)
            check(True, f"{font_id}: table checksums and head.checkSumAdjustment are valid")
            fit = fit_line_metrics(loose)
            check((fit.ascent, fit.descent) == (m["hhea_ascent"], -m["hhea_descent"]),
                  f"{font_id}: the stored metrics {m['hhea_ascent']}/{-m['hhea_descent']} are what the fit chooses",
                  f"fit gives {fit.ascent}/{fit.descent}")
            integrity(font, font_id)
            rec.update({"upm": m["upm"], "ascent": m["hhea_ascent"], "descent": -m["hhea_descent"], "fitNotes": fit.notes,
                        "mustHave": list(fit.must), "setBy": fit.drivers, "ftRounds": fit.ft_round})
        except (BundleError, AssertionError, Exception) as e:
            say("fail", f"{font_id}: {type(e).__name__}", str(e)[:200])
        records[font_id] = rec
    DATA["fonts"] = records
    return records


def clipping(cfg, quick: bool):
    section("clipping simulation (FreeType, hinted, Latin + Arabic letters, digits, punctuation, shaped forms)")
    if quick:
        print("skipped (--quick)")
        return
    sizes = REPORT_SIZES
    table = {}
    for f in cfg["fonts"]:
        fid = f["id"]
        report = clipping_report((ROOT / "Fonts" / f"{fid}.ttf").read_bytes(), sizes, only_groups=REQUIRED_RANGES)

        def count(model, size):
            tot_t = tot_b = rows_t = rows_b = 0
            for g in REQUIRED_RANGES:
                r = report["sizes"][size]["groups"].get(g)
                if r:
                    tot_t += r[model][0]; rows_t = max(rows_t, r[model][1])
                    tot_b += r[model][2]; rows_b = max(rows_b, r[model][3])
            return tot_t, tot_b, rows_t, rows_b

        entry = {"cut": {s: count("must", s) for s in sizes},
                 "cut_strict": {s: count("strict", s) for s in sizes},
                 "box": {s: report["sizes"][s]["must"] for s in PRIMARY_SIZES}}
        table[fid] = entry
        a_cut = sum(sum(entry["cut"][s][:2]) for s in PRIMARY_SIZES)
        s_cut = sum(sum(entry["cut_strict"][s][:2]) for s in PRIMARY_SIZES)
        check(a_cut == 0 and s_cut == 0,
              f"{fid}: no letter, digit or sign is cut off at 11, 14 and 20 px, under the FreeType rule or the strictest rounding",
              f"{a_cut} (FreeType rule) and {s_cut} (strictest rounding) glyph cut-offs remain")
    DATA["clipping"] = table
    DATA["harakat"] = {f["id"]: harakat_fit((ROOT / "Fonts" / f"{f['id']}.ttf").read_bytes()) for f in cfg["fonts"]}


def library():
    section("library (FontLibrary/)")
    bad, n = [], 0
    for p in sorted(LIBRARY_DIR.glob("*")):
        if p.suffix != ".fontbundle":
            continue
        n += 1
        try:
            b = read_bundle(p.read_bytes())
            off, length = find_sfnt(b.data)
            cm = TTFont(BytesIO(b.data[off:off + length])).getBestCmap()
            if not (ord("a") in cm and 0xFEE3 in cm and 0xFE8E in cm):
                bad.append(p.name + " (no Latin or Arabic)")
        except Exception as e:
            bad.append(f"{p.name}: {e}")
    check(not bad and n > 0, f"all {n} optional bundles open and have Latin and Arabic letters", "; ".join(bad))


TEXT_SUFFIXES = {".md", ".xml", ".json", ".yml", ".yaml", ".py", ".cs", ".csproj", ".gitignore"}
STALE = [
    (re.compile(r"(?<![\w.])(?:Config|Licenses|Tests/Golden)/\w"), "that folder does not exist"),
    (re.compile(r"\b(?:TestsAndBuilder|FontsAndSettings|TextEngine|Unicode|Translation|Layout|Patches)\.cs\b"), "that merged file was split up"),
    (re.compile(r"Source/(?:fonts\.(?:py|json)|FontSources|translation-golden)|(?:FontSources|FontLibrary)\.zip"), "moved to Tools/, Tests/ or a plain folder"),
    (re.compile(r"default(?: font)?\s*(?:is|=|:)\s*[*\"]*El[ -]?Messiri|El[ -]?Messiri[ -]Bold\s+(?:is|stays|remains)\s+(?:still\s+)?(?:the\s+|its\s+|used\s+by\s+)?(?:mod's\s+)?default|الافتراضي\s*[:=]?\s*(?:هو\s*)?[*\"]*El[ -]?Messiri|El Messiri Bold \(?used by default|El Messiri Bold \(default\)", re.I), "the default font is Cairo Bold"),
]
SKIP_STALE = {"Tools/verify_fonts.py"}


def references():
    section("references")
    files = [p for p in ROOT.rglob("*") if p.is_file() and p.suffix in TEXT_SUFFIXES
             and not {".git", "__pycache__", "bin", "obj", "ModPackage"} & set(p.relative_to(ROOT).parts)]
    hits = []
    for p in files:
        rel = p.relative_to(ROOT).as_posix()
        if rel in SKIP_STALE:
            continue
        text = p.read_text(encoding="utf-8", errors="replace")
        text = re.sub(r"(?m)^#(?:end)?region.*$", "", text)
        for rx, why in STALE:
            for m in rx.finditer(text):
                line = text.count("\n", 0, m.start()) + 1
                hits.append(f"{rel}:{line} {m.group(0)!r} ({why})")
    check(not hits, "no stale path or default is left in any text file", "\n     ".join(hits[:20]))

    def slug(heading: str) -> str:
        """GitHub's anchor for a heading: lower case, punctuation dropped, spaces become hyphens."""
        h = re.sub(r"[`*~]", "", heading.strip().lower())
        return re.sub(r"[^\w\- ]", "", h).replace(" ", "-")

    anchors = {}

    def anchors_of(path: Path) -> set:
        if path not in anchors:
            text = re.sub(r"```.*?```", "", path.read_text(encoding="utf-8"), flags=re.S)
            anchors[path] = {slug(m.group(1)) for m in re.finditer(r"^#{1,6}\s+(.+?)\s*$", text, re.M)}
        return anchors[path]

    broken = []
    pages = list(ROOT.glob("*.md"))
    for p in pages:
        text = re.sub(r"```.*?```", "", p.read_text(encoding="utf-8"), flags=re.S)
        for m in re.finditer(r"\]\(([^)#\s]*)(?:#([^)\s]*))?\)", text):
            target, frag = m.group(1), m.group(2)
            if re.match(r"[a-z]+:", target):
                continue
            dest = (p.parent / target).resolve() if target else p
            where = f"{p.relative_to(ROOT).as_posix()} -> {target}{'#' + frag if frag else ''}"
            if not dest.exists():
                broken.append(where)
            elif frag and dest.suffix == ".md" and frag.lower() not in anchors_of(dest):
                broken.append(where + " (no such heading)")
    check(not broken, "every relative Markdown link and #anchor resolves", "; ".join(broken))

    for p in [ROOT / "About" / "About.xml", ROOT / "LoadFolders.xml"]:
        try:
            ET.parse(p)
            say("ok", f"{p.relative_to(ROOT).as_posix()} is well-formed XML")
        except ET.ParseError as e:
            say("fail", f"{p.relative_to(ROOT).as_posix()} does not parse", str(e))
    for p in [CONFIG]:
        try:
            json.loads(p.read_text(encoding="utf-8"))
            say("ok", f"{p.relative_to(ROOT).as_posix()} is valid JSON")
        except ValueError as e:
            say("fail", f"{p.relative_to(ROOT).as_posix()} does not parse", str(e))
    tree = ET.parse(ROOT / "LoadFolders.xml").getroot()
    folders = {li.text.strip() for li in tree.iter("li")}
    outputs = (ROOT / "Source" / "ArabicSupport.csproj").read_text(encoding="utf-8").replace("\\", "/")
    gone = [f for f in folders if f != "/" and not (ROOT / f).is_dir() and f"../{f}/Assemblies/" not in outputs]
    check(not gone, "every folder named in LoadFolders.xml exists or is a build output", ", ".join(gone))
    about = (ROOT / "About" / "About.xml").read_text(encoding="utf-8")
    cfg = read_config()["mod"]
    default_pretty = next(f for f in cfg["fonts"] if f["id"] == cfg["defaultFont"])
    check(f"{default_pretty['family']} {default_pretty['style']}" in about, "About.xml names the default font", warn_only=False)

    wf = (ROOT / ".github" / "workflows" / "build.yml").read_text(encoding="utf-8")
    missing = []
    for tok in sorted(set(re.findall(r"(?<![\w./-])((?:Fonts|Source|About|Languages|Config|Tests|Tools|Licenses|FontSources|FontLibrary)/[\w./*\[\]-]*)", wf))):
        probe = tok.rstrip("/.")
        if "*" in probe:
            if not list(ROOT.glob(probe)):
                missing.append(tok)
        elif not (ROOT / probe).exists():
            missing.append(tok)
    check(not missing, "every repository path the workflow mentions exists", ", ".join(missing))

    code = [p for folder in ("Source", "Tests", "Tools") for p in sorted((ROOT / folder).rglob("*.cs"))
            if not {"bin", "obj"} & set(p.relative_to(ROOT).parts)]
    bad = [p.relative_to(ROOT).as_posix() for p in code if not balanced(p.read_text(encoding="utf-8"))]
    check(not bad, f"all {len(code)} C# files have balanced brackets and #if blocks", ", ".join(bad), warn_only=False)


def strip_cs(src: str) -> str:
    """Blanks comments and strings in C# code."""
    out, i, n = [], 0, len(src)

    def blank(piece: str) -> str:
        return re.sub(r"[^\n]", " ", piece)

    while i < n:
        c = src[i]
        if src.startswith("//", i):
            j = src.find("\n", i)
            j = n if j < 0 else j
            out.append(blank(src[i:j]))
            i = j
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append(blank(src[i:j]))
            i = j
        elif src.startswith(('@"', '$@"', '@$"'), i):
            j = src.index('"', i) + 1
            while j < n:
                if src[j] == '"':
                    if src.startswith('""', j):
                        j += 2
                        continue
                    break
                j += 1
            out.append(blank(src[i:j + 1]))
            i = j + 1
        elif src.startswith('$"', i):
            j, depth = i + 2, 0
            while j < n:
                if src[j] == "\\":
                    j += 2
                    continue
                if src[j] == "{":
                    if src.startswith("{{", j):
                        j += 2
                        continue
                    depth += 1
                elif src[j] == "}":
                    if src.startswith("}}", j):
                        j += 2
                        continue
                    depth -= 1
                elif src[j] == '"' and depth <= 0:
                    break
                j += 1
            out.append(blank(src[i:j + 1]))
            i = j + 1
        elif c in "\"'":
            j = i + 1
            while j < n:
                if src[j] == "\\":
                    j += 2
                    continue
                if src[j] == c:
                    break
                j += 1
            out.append(blank(src[i:j + 1]))
            i = j + 1
        else:
            out.append(c)
            i += 1
    return "".join(out)


def balanced(src: str) -> bool:
    """Checks that brackets and #if blocks are balanced."""
    pairs, stack = {"(": ")", "{": "}", "[": "]"}, []
    for ch in strip_cs(src):
        if ch in pairs:
            stack.append(ch)
        elif ch in pairs.values():
            if not stack or pairs[stack.pop()] != ch:
                return False
    ifs = len(re.findall(r"^\s*#if", src, re.M))
    ends = len(re.findall(r"^\s*#endif", src, re.M))
    return not stack and ifs == ends


# --- C#: what each build configuration compiles. This is a structural check, not a build.
# The C# source folder.
CS_DIR = ROOT / "Source"
CS_CONFIGS = {"Release": set(), "Release17": {"V1_7"}}  # Compile symbols of each build configuration.
TYPE_RX = re.compile(r"\b((?:(?:public|internal|private|protected|static|sealed|abstract|partial)\s+)*)"
                     r"(class|struct|enum|interface)\s+(\w+)")


def preprocess(src: str, symbols: set) -> str:
    """Applies the #if blocks for the given symbols."""
    out, stack = [], []

    def active() -> bool:
        return stack[-1]["active"] if stack else True

    for line in src.split("\n"):
        m = re.match(r"\s*#\s*(\w+)\s*(.*)$", line)
        if m and m.group(1) in ("if", "else", "endif", "elif", "define", "undef", "region", "endregion", "pragma"):
            kind, rest = m.group(1), m.group(2).split("//")[0].strip()
            if kind == "if":
                terms = [re.fullmatch(r"(!?)(\w+)", t.strip()) for t in rest.split("&&")]
                if not all(terms):
                    raise ValueError(f"unsupported #if expression {rest!r}")
                cond = all((t.group(2) in symbols) != bool(t.group(1)) for t in terms)
                parent = active()
                stack.append({"parent": parent, "cond": cond, "active": parent and cond})
            elif kind == "else":
                top = stack[-1]
                top["active"] = top["parent"] and not top["cond"]
            elif kind == "endif":
                stack.pop()
            elif kind in ("elif", "define", "undef"):
                raise ValueError(f"unsupported directive #{kind}")
            out.append("")
        else:
            out.append(line if active() else "")
    if stack:
        raise ValueError("#if without #endif")
    return "\n".join(out)


def cs_files(config: str) -> list:
    """Returns the .cs files of Source/ that hold code in one build configuration."""
    files = []
    for p in sorted(CS_DIR.rglob("*.cs")):
        rel = p.relative_to(CS_DIR)
        if {"bin", "obj"} & set(rel.parts):
            continue
        if strip_cs(preprocess(p.read_text(encoding="utf-8"), CS_CONFIGS[config])).strip():
            files.append(rel.as_posix())
    return files


def namespace_of(code: str, position: int) -> str:
    found = [m.group(1) for m in re.finditer(r"\bnamespace\s+([\w.]+)", code[:position])]
    return found[-1] if found else ""


def type_spans(code: str) -> list:
    """Finds every type and where its body is."""
    spans = []
    for m in TYPE_RX.finditer(code):
        brace = code.find("{", m.end())
        if brace < 0 or ";" in code[m.end():brace]:
            continue
        depth, j = 0, brace
        while j < len(code):
            if code[j] == "{":
                depth += 1
            elif code[j] == "}":
                depth -= 1
                if depth == 0:
                    break
            j += 1
        spans.append({"name": m.group(3), "kind": m.group(2), "partial": "partial" in m.group(1),
                      "start": m.start(), "open": brace, "close": j})
    for s in spans:
        parents = sorted((p for p in spans if p["open"] < s["start"] < p["close"]), key=lambda p: p["open"])
        s["top"] = not parents
        s["qual"] = ".".join([p["name"] for p in parents] + [s["name"]])
    return spans


def type_members(code: str, span: dict) -> set:
    """Returns the names declared in a type."""
    body = code[span["open"] + 1:span["close"]]
    flat, depth = [], 0
    for ch in body:
        if ch == "{":
            if depth == 0:
                flat.append(" ; ")
            depth += 1
        elif ch == "}":
            depth -= 1
        elif depth == 0:
            flat.append(ch)
    text = "".join(flat)
    names = set()
    if span["kind"] == "enum":
        for part in text.replace(";", ",").split(","):
            m = re.match(r"\s*(\w+)", part)
            if m:
                names.add(m.group(1))
        return names
    for stmt in text.split(";"):
        st = re.sub(r"\[[^\]]*\]", " ", stmt).strip()
        if not st or st.startswith(("using ", "namespace ")):
            continue
        km = re.search(r"\b(?:class|struct|enum|interface)\s+(\w+)", st)
        if km:
            names.add(km.group(1))
            continue
        head = re.split(r"=>|=(?!>)", st, maxsplit=1)[0]
        mm = re.search(r"(\w+)\s*(?:<[^<>()]*>)?\s*\(", head)
        if mm:
            names.add(mm.group(1))
        else:
            ids = re.findall(r"\w+", head)
            if ids:
                names.add(ids[-1])
    return names


def csharp():
    section("C# per build configuration (structural check)")
    code_of, files_of = {}, {}
    for config, symbols in CS_CONFIGS.items():
        code_of[config], files_of[config] = {}, set()
        for rel in cs_files(config):
            try:
                raw = (CS_DIR / rel).read_text(encoding="utf-8")
                code_of[config][rel] = strip_cs(preprocess(raw, symbols))
                files_of[config].add(rel)
            except ValueError as e:
                say("fail", f"{config}: Source/{rel}", str(e))

    expect = {
        "Release": (["Fonts/FontManager.cs", "Patches/Patch_TextInput.cs", "Patches/Patch_QuickSearchMatches.cs",
                     "TextInput/ArabicTextEngine.cs"],
                    ["1.7/FontManager.1.7.cs", "1.7/Patch_TextInput.1.7.cs", "1.7/WaylithFonts.cs"]),
        "Release17": (["1.7/FontManager.1.7.cs", "1.7/Patch_TextInput.1.7.cs", "1.7/WaylithFonts.cs",
                       "Patches/Patch_QuickSearchMatches.cs", "TextInput/ArabicTextEngine.cs"],
                      ["Fonts/FontManager.cs", "Patches/Patch_TextInput.cs"]),
    }
    for config, (must, must_not) in expect.items():
        missing = [f for f in must if f not in files_of[config]]
        extra = [f for f in must_not if f in files_of[config]]
        check(not missing and not extra, f"{config} compiles the right code ({len(files_of[config])} files)",
              "; ".join(([f"missing: {', '.join(missing)}"] if missing else []) + ([f"must not compile: {', '.join(extra)}"] if extra else [])))

    for config in CS_CONFIGS:
        seen, dups = {}, []
        for rel, code in code_of[config].items():
            for s in type_spans(code):
                if not s["top"]:
                    continue
                key = f"{namespace_of(code, s['start'])}.{s['name']}"
                if key in seen and not (s["partial"] and seen[key][1]):
                    dups.append(f"{key} in Source/{seen[key][0]} and Source/{rel}")
                seen.setdefault(key, (rel, s["partial"]))
        check(not dups, f"{config}: every type is defined once ({len(seen)} types)", "; ".join(dups))

    for config in CS_CONFIGS:
        types = {}
        for rel, code in code_of[config].items():
            for s in type_spans(code):
                if s["top"]:
                    types.setdefault(s["name"], set()).update(type_members(code, s))
        problems, count = [], 0
        for rel, code in code_of[config].items():
            for m in re.finditer(r"[A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)+", code):
                before = code[:m.start()].rstrip()
                if before.endswith("."):
                    continue
                parts = [p.strip() for p in m.group(0).split(".")]
                if parts[0] == "ArabicSupport":
                    while len(parts) > 1 and parts[0] not in types:
                        parts.pop(0)
                if len(parts) > 1 and parts[0] in types:
                    count += 1
                    if parts[1] not in types[parts[0]]:
                        problems.append(f"Source/{rel}:{code.count(chr(10), 0, m.start()) + 1} {parts[0]}.{parts[1]}")
        check(not problems, f"{config}: every member used on the mod's own types is declared there ({count} uses checked)",
              "; ".join(problems[:12]))

    for config in CS_CONFIGS:
        bad, count = [], 0
        for rel, code in code_of[config].items():
            for s in type_spans(code):
                if not s["top"]:
                    continue
                am = re.search(r"\[HarmonyPatch(\(.*?\))?\]\s*$", code[max(0, s["start"] - 600):s["start"]], re.S)
                if not am:
                    continue
                count += 1
                members = type_members(code, s)
                if not members & {"Prefix", "Postfix", "Transpiler", "Finalizer"}:
                    bad.append(f"{s['name']} has no Prefix/Postfix/Transpiler/Finalizer")
                if not am.group(1) and not members & {"TargetMethod", "TargetMethods"}:
                    bad.append(f"{s['name']} has [HarmonyPatch] without arguments and no TargetMethod")
        check(not bad, f"{config}: all {count} Harmony patch classes are complete", "; ".join(bad))


def main_check(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="fonts.py check", description="Project self check (see PROJECT CHECK in fonts.py)")
    ap.add_argument("--quick", action="store_true", help="skip the clipping simulation")
    ap.add_argument("--json", type=Path, help="write all numbers to this file")
    a = ap.parse_args(argv)

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    run_checks(a)

    print(f"\n{RESULTS['ok']} ok, {RESULTS['warn']} warnings, {RESULTS['fail']} failures")
    if a.json:
        a.json.parent.mkdir(parents=True, exist_ok=True)
        a.json.write_text(json.dumps({"summary": RESULTS, **DATA}, indent=1, default=str) + "\n", encoding="utf-8")
    return 1 if RESULTS["fail"] else 0


def run_checks(a):
    cfg = configuration()
    shipped_fonts(cfg, a.quick)
    clipping(cfg, a.quick)
    library()
    references()
    csharp()
