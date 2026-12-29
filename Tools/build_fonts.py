"""Builds the mod fonts from FontSources/."""

from __future__ import annotations

import base64
import re
import unicodedata
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._g_l_y_f import Glyph
from fontTools.varLib import instancer
from io import BytesIO
from pathlib import Path

from common import CONFIG, LIBRARY_DIR, ROOT, SOURCES, USAGE, read_config
from fontmetrics import apply_to_font, fit_and_patch, outline_metrics


# --- BUILD: source fonts -> mod fonts (no Unity Editor needed)

# Empty font asset bundle that fonts are packed into (license: see LICENSE).
TEMPLATE = base64.b64decode(
    "VW5pdHlGUwAAAAAHNS54LngAMjAxOS40LjQwZjEAAAAAAAAADfsAAABBAAAAWwAAAMIAAAAAAAAAAAAAAAAAAPAbAAAkcgAAJ0gA"
    "AAAVAAAkkAAAAAAyMDE5LjQuNDBmMQAFAAAAAQQAAACAGgDxCv//ahVTIiJokmi8ihSPToTnq0MAAACjAQAoAOSnAACANwAAgP//"
    "//8AADQAAgEAogEAAQBIAwCAqwEgABABFAAngAggAHMCATEAAIAxQAAQAhQAGEAgAKADAN4AAIAbAwCAjwARAxQACiAAgFEAAIBq"
    "AACAXAAdBCAAMwEAoZIAIgQAsAAqAACgAN1FAgCADgAAAAwAAAAGIAARAoAAEyBAABEHFAAZgCAAcS4DAIApAAB2AB0IIAACgAAT"
    "MkAAEQkUAAqAAFOwAgCAPYAAEQoAAQ+AAAcfC4AADB8MgAAAAEAAE0dAAB8NAAEAAKAAE1ogAB8OIAAAAEAAE2UgAB8PIAAEE3gg"
    "AB8QIAAEE4sgAB8RIAAAUdUDAICZZgI9//8SQAIKIAIQExUAL8AAIAIGGxRgAKICAAMAqgAAAGoAJAEdFWAAcwQApgMAgLigAB0W"
    "QABzBADxAgCAvtwAHRfAABEFQAETwUAAHxggAAQTwyAAHxkgAAQTxSAAHxogAAQTyyAAHxugAAQT0qAAHxygAAwfHaAADB8eoAAM"
    "Hx+gAAwdICAAEQQgABPXIAAfISAAAFNMAACA3xgDECIVABpAIAJT8QAAgOcgAh0jQAMKIAIdJCAACiACHyUgAAAiHwJABABAAx0m"
    "IAARBCAAIpsAQAAdJyAAQgUAiwMgAAC8BB8oIAAEIgoDIAAfKWAAAAAgARMKoAAfKiAEAAAgABP3QAEdKyAEAkADIgQBIAEQLBQA"
    "H8AgAQcdLUAACiABHi4gAQlgBR8voAAEIg8BoAAfMCAABBMYIAAfMSAAAACAAxMiIAAfMiAAAADgABMx4AARM0AGD+AABx00AAEK"
    "IAQfNeAAAACgBhNqQAAdNmAAGQRgAB03QAEZBWAAHzgAAgAIQAEfOeAABBM94AAfOsABDB87wAEMHzzgAAAiTQEABQAcBh89gAIA"
    "CGAGHT5ABhkEYAYfP2AGBBNYwAEfQOAFAADgAyJsAXgAH0EAAQAAIAATiSAAG0IgAPEgbV9MaW5lU3BhY2luZwBtX0RlZmF1bHRN"
    "YXRlcmlhbABtX0ZpbGVJRABtX1BhdGgJAPACRm9udFNpemUAbV9UZXh0dXIKAPABQXNjaWlTdGFydE9mZnNldB0AQnJhY2tXAJZD"
    "aGFyYWN0ZXJqAAUTAENQYWRkEwCob252ZXJ0Q2FzZSEAZVJlY3RzAA8A8BBJbmZvAGluZGV4AHV2AHgAeQB3aWR0aABoZWlnaHQA"
    "QgDwEQBhZHZhbmNlAGZsaXBwZWQAbV9LZXJuaW5nVmFsdWVzzgCTaXhlbFNjYWxl0gBCRGF0YcgAMWVudAoBBgoAARQBNVN0eS0A"
    "MU5hbUYAgEZhbGxiYWNrFABwcwBQUHRyPAsAEz4nAMBSZW5kZXJpbmdNb2Q7APAVVXNlTGVnYWN5Qm91bmRzQ2FsY3VsYXRpb24A"
    "bV9TaG91bGRSGgASQb8AAa0AJAAAdwbwA///US3GFWwtYhyfA7TbZJD1aU4FIJ0BpgZPAABqAyYKix/eJgoMAKYCExeeAh8GpgYA"
    "AEAAFysmCh8QBgkAEzMgAB8IIAAEFzwmCg8gAAETUCAAHwpGAwAAIAAXYCYKHxDAAAATazgAHwzgAAQTeCAAHw0gAAQTkyAAHw7G"
    "AwQTpBgAHw8gAQQYtyYKDyAAABfSJgoPAAEBE98gABsSgABQAgABAPIcABIBggkfE8YLBBMWpgQfFCAABBMjIAAfFSAAAADGBi4r"
    "ASYKCEAAEzUgAB8XIAAELz0BJgoFAiAAL0UBJgoFAgABL00BJgoFAiAAL14BJgoDkwEAAQF+AwCAa2YGHxxmDAQEQAMeHWYJNgCg"
    "A0ADHx4AAgBTdgEAAIRgAB4fxgsB5gcvkQEmCgUCIAAEgAAfISAAAAAgBBOYYAAdImAAGQMgBB0j4AAZBOAAHyQGBwAIIAQdJYYG"
    "ZkZvcmNlZE8FMXJtYXsFQG93bnOlBQQaAEEAbV9X7gUybV9I8AUANwa6bXBsZXRlSW1hZ2WZBgVJAGFNaXBDb3XPBYFJc1JlYWRh"
    "Ys0Fw0lnbm9yZU1hc3RlcjQAQkxpbWkoAKFQcmVQcm9jZXNzQwZgU3RyZWFtzgVvaXBtYXBzEwAAgFByaW9yaXR5PwAAjgAEdAAD"
    "jwBgRGltZW5z7wUjR0wTAHBTZXR0aW5nTQAOEgBjRmlsdGVyPQZSQW5pc2/LADBCaWEfAFNXcmFwVQgAE1YIABFX0wdlZ2h0bWFw"
    "/gBBQ29sb3sHMGUAaZcAICBk7QYFvQABUgcEzQABCAcSb8QHZHBhdGgAALED8AT//9hxNG2ZC7wpTQL0w2a/G21MsgsWAdYPD4AG"
    "iRMJWAQeDIAGBSAEEx88AB8GBhAEEyhcBh8HpgkAAOAAEzFGDR8IZg8MHwlmCgwfCiYMDB8L5gsEE0LAAA+ABgUfUoAGDBdtgAYP"
    "QAYBH32mEAgARg4TkQABHxAAAQweEWAECQABAaYQD0YOBAWmEAtmEBNIJg4AIAAdFCAAGQWAAB0VgAEZBoAAHRZgARkGgAEfF+AE"
    "ABNIhg4AYAAfGIAADB8ZgAAMHxqAAAwfG+YMBCaeAIAGD4ABCR8d5hEMDqYQCsYNDoAGCsYNHyDGDQwfIcYNDBsiIACXAwABALMA"
    "AADGphAMAAcAgAIT2CAAHyTABgweJUACCcAGHSYAARkEgAIeJ+ABCYACHSggABkGgAAdKSABGQeAAA6mEBkHIAEfK0ABABDiOAQw"
    "AwCA/AEdLMAAEQYGFRPuHAQdLSAAGQcABR0u4AQZBwAFHS8gAHMGANwDAID4IAAAphAIhggAQAABJhYHphAPIAABFwKmEAogAAJg"
    "AACGEQBgAB8zYAAMHzRgAAwdNSAAAkACEw0ACR82QAIMHzdAAgwfOEACDB85QAIMHzpAAgwfO0ACDB88QAIMHz1AAgAIJhMfPiAH"
    "ABPx4AsAgAAfPyABDB9AIAEMH0EgAQwfQiABDB9DIAEMH0QgAQwfRSABDB9GIAEAE1YgAQDcBh9HoAIAAEABEx9gAhFIFAAOIAAT"
    "ISAAH0kgAAQEIA0fSiAABBMlIAAbSyAABa8RAYIQYFNoYWRlcoQQAgoAD8URAgIbAIhLZXl3b3JkczUKIWxhfAogRW4jC3FJbnN0"
    "YW5jOhEwcmlh5hAAlguwdWJsZVNpZGVkR0lfClJ1c3Rvbe0QgFF1ZXVlAHN09hCgVGFnTWFwAGRpc0sAEmRzAPEIUGFzc2VzAFVu"
    "aXR5UHJvcGVydHlTaGUyElNTYXZlZBUAI2llFAszRW52LwACDQAJdxICwhEABRIlbV95EmRGbG9hdHP4CpFzAHIAZwBiAGErARKO"
    "ygrwAZfaX0aI5FpXyLQtT0JJcpdyAxPyWgoPygqNAOoHEwzqBh8F6gcMDkoRCmoKHwfqBwATeYoDEwzOBS8AAMoDAAlwGw7QFBMk"
    "PAAfCioLAABKBBMtwAAfC8AADB8MKgoMHw0qCgwfDioKDB8PqgkMHxCqCQwfEaoJDB8SKgoAEzmqBx8UShECAioJL0MAShEFGQWq"
    "Eh8VIAAAAMABE1zqBw5KERkGwAEfF8oHAAjAAR8YwAEAAMAAE2KcAB8ZSg0EH0NwGwYZAsAAHxsgAAAIwAAOcBsZA8AAHR2gABkD"
    "wAAfHsAAAAAqDR9ucBsGAuADE4WgAh8goAIMHyHKDQwfIsoNDB8jygsEHpfKCg+AAAIfJcoLDB8mygsMHyfKCwwfKMoLDB8pygsM"
    "HyrKFAQTphgAHytqDgQEMB0fLIoTBBPYIAAfLYoOBBPkQAEfLkABDB8vYAQMHzBgBAwfMWAEDB8yYAQMHzNgBAwfNGAEDB81ig4M"
    "HzaAAAwfN4AADB84gAAMDHAbkUFzc2V0QnVuZF4Tg1ByZWxvYWRUbRMOhgiSQ29udGFpbmVyOQABiRIScDUAEUniGQMNAAHWEyJh"
    "c98HU01haW5BDABwUnVudGltZQMUYmF0aWJpbH0TB4cAAKsZAcUZEHCgCCJuY1gIIklz7hJ6ZWRTY2VuZbcAcUV4cGxpY2kTGmNM"
    "YXlvdXS0AAQcCQE0AHRIYXNoZXMA1BigAAC6m2qv6mfzvQwAIogAlhmAGSkY8QnDTukQABNsLAEEMAEALg0iSAEECNlyF2yZK/wD"
    "f0ACAAB2cAEHAQAIPSKQTGlicmFyeS91GQkiIGSjGoMgcmVzb3VyY5cABwEAACgHAJIaFSArCgJcACZ1JyQAEwQIAAX4CAOAAABI"
    "BQF1AUdUZXgA1ABCAACAPwQACrAAAHQIAnsJAX0CGD8EABQMiAADwwkuBAABABwE+AADTAEIPAEPAQAVALwAQHJpbWagGx8E9AAA"
    "CLQBBtgABpABEwPEBAF8AiFzL0gAEy9kAbAvZ295YW5nZGVvZwgAeiBlYi50dGZMAQRIAA9EACkEpAAPRAApCNwAHQDUBAooAQgc"
    "ABcHSAHKVGVtcGxhdGVOYpBBPAEugEFkACSAP1wAF/5QAjDNzMx9DpgAZ2ZGQTIIrMCAAARgAAMrAFAAAAEAAB4AAQCyAQAAJ0gA"
    "AA16AAIOAAgdAAAaAPAEAARDQUItYzFkNDZjZTUyYTg2YQkA8AFlMDE1NWU3NTExZTVhZmMA"
)

# Build settings, set by main_build().
CFG: dict = {}
OUT: Path = None

ARABIC_RANGES = [(0x0600, 0x06FF), (0x0750, 0x077F), (0x08A0, 0x08FF),
                 (0xFB50, 0xFDFF), (0xFE70, 0xFEFF)]
LATIN_RANGES = [(0x0020, 0x024F), (0x0300, 0x036F), (0x1E00, 0x1EFF),
                (0x2000, 0x206F), (0x20A0, 0x20CF), (0x2100, 0x214F),
                (0x2190, 0x21FF), (0x2200, 0x22FF), (0x25A0, 0x25FF),
                (0x2600, 0x26FF), (0xFFFD, 0xFFFD)]
# The harakat; must match Source/Fonts/HarakatMapper.cs.
MARKS = [0x064B, 0x064C, 0x064D, 0x064E, 0x064F, 0x0650, 0x0651, 0x0652,
         0x0670, 0x0653, 0x0654, 0x0655]
SHADDA = 0x0651
ON_SHADDA = [0x064B, 0x064C, 0x064E, 0x064F]
HARAKAT_BASES = list(range(0xFE80, 0xFEFD)) + list(range(0x0621, 0x064B))
HARAKAT_PUA = 0xE400  # First code point of the harakat copies.
HARAKAT_END = HARAKAT_PUA + len(HARAKAT_BASES) * 16 - 1
# The letter each haraka most often sits on.
DEFAULT_BASE = {0x064B: 0xFE8E, 0x064C: 0xFEAA, 0x064D: 0xFED1, 0x064E: 0xFE92,
                0x064F: 0xFEF3, 0x0650: 0xFEC2, 0x0651: 0xFEE0, 0x0652: 0xFE91,
                0x0670: 0xFEE4, 0x0653: 0xFE8E, 0x0654: 0xFE8E, 0x0655: 0xFE8D}


def in_ranges(cp, ranges):
    return any(a <= cp <= b for a, b in ranges)


def log(*a):
    print(*a, flush=True)


# --- helpers

def instance(font, axes, weight=None):
    if "fvar" not in font:
        return font
    pins = {}
    for ax in font["fvar"].axes:
        v = axes.get(ax.axisTag, ax.defaultValue)
        if ax.axisTag == "wght" and weight is not None and ax.axisTag not in axes:
            v = weight
        pins[ax.axisTag] = max(ax.minValue, min(ax.maxValue, v))
    return instancer.instantiateVariableFont(font, pins, updateFontNames=False)


def lookups_for(table, tags):
    if table is None:
        return []
    idx = set()
    for fr in table.FeatureList.FeatureRecord:
        if fr.FeatureTag in tags:
            idx.update(fr.Feature.LookupListIndex)
    out = []
    for li in sorted(idx):
        lk = table.LookupList.Lookup[li]
        for st in lk.SubTable:
            t = lk.LookupType
            if t in (7, 9):
                t = st.ExtensionLookupType
                st = st.ExtSubTable
            out.append((li, t, st))
    return out


def all_cmaps(font):
    return [t for t in font["cmap"].tables if t.isUnicode()]


def set_cmap(font, cp, glyph):
    for t in all_cmaps(font):
        if cp > 0xFFFF and t.format == 4:
            continue
        t.cmap[cp] = glyph


def add_glyph(font, name, glyph, advance):
    glyf = font["glyf"]
    glyf[name] = glyph
    glyph.recalcBounds(glyf)
    font["hmtx"][name] = (int(advance), int(getattr(glyph, "xMin", 0) or 0))


def composite(parts):
    """Builds a glyph made of other glyphs."""
    from fontTools.ttLib.tables._g_l_y_f import GlyphComponent
    g = Glyph()
    g.numberOfContours = -1
    g.components = []
    for name, dx, dy in parts:
        c = GlyphComponent()
        c.glyphName = name
        c.x, c.y = int(round(dx)), int(round(dy))
        c.flags = 0x4
        g.components.append(c)
    return g


def bbox(font, name):
    g = font["glyf"][name]
    if g.isComposite() or not hasattr(g, "xMin"):
        g.recalcBounds(font["glyf"])
    if not hasattr(g, "xMin") or g.numberOfContours == 0:
        return None
    return g.xMin, g.yMin, g.xMax, g.yMax


def mark_anchors(font):
    """Adds the mark anchors (GPOS)."""
    out = []
    gpos = font["GPOS"].table if "GPOS" in font else None
    subtables = list(lookups_for(gpos, {"mark"}))
    if gpos is not None and gpos.LookupList is not None:
        for li, lk in enumerate(gpos.LookupList.Lookup):
            for st in lk.SubTable:
                t = lk.LookupType
                if t == 9:
                    t, st = st.ExtensionLookupType, st.ExtSubTable
                subtables.append((li, t, st))
    for _, t, st in subtables:
        if t != 4 or getattr(st, "Format", 1) != 1:
            continue
        marks, bases = {}, {}
        for g, rec in zip(st.MarkCoverage.glyphs, st.MarkArray.MarkRecord):
            if rec.MarkAnchor is not None:
                marks[g] = (rec.Class, rec.MarkAnchor.XCoordinate, rec.MarkAnchor.YCoordinate)
        for g, rec in zip(st.BaseCoverage.glyphs, st.BaseArray.BaseRecord):
            bases[g] = {c: (a.XCoordinate, a.YCoordinate)
                        for c, a in enumerate(rec.BaseAnchor) if a is not None}
        out.append((marks, bases))
    return out


def anchor_offset(anchors, mark, base):
    for marks, bases in anchors:
        if mark in marks and base in bases:
            c, mx, my = marks[mark]
            if c in bases[base]:
                ax, ay = bases[base][c]
                return ax - mx, ay - my
    return None


def fallback_offset(font, anchors, mark, base):
    """Places a mark that has no anchor on this letter."""
    from statistics import median
    tb = bbox(font, base)
    if tb is None:
        return None
    rel, mark_xy = [], None
    for marks, bases in anchors:
        if mark not in marks:
            continue
        c, mx, my = marks[mark]
        for bg, d in bases.items():
            if c not in d or bg == base:
                continue
            bb = bbox(font, bg)
            if bb is None:
                continue
            ax, ay = d[c]
            above = ay > (bb[1] + bb[3]) / 2
            rel.append((above, ax - (bb[0] + bb[2]) / 2, ay - (bb[3] if above else bb[1]), mx, my))
            if len(rel) >= 60:
                break
    if not rel:
        return None
    above = sum(r[0] for r in rel) * 2 >= len(rel)
    rel = [r for r in rel if r[0] == above]
    ax = (tb[0] + tb[2]) / 2 + median(r[1] for r in rel)
    ay = (tb[3] if above else tb[1]) + median(r[2] for r in rel)
    dx, dy = ax - median(r[3] for r in rel), ay - median(r[4] for r in rel)
    mb = bbox(font, mark)
    if mb is not None:
        top, bottom = mb[3] + dy, mb[1] + dy
        if bottom < tb[3] and top > tb[1]:
            h = mb[3] - mb[1]
            dx = (tb[0] + tb[2]) / 2 - (mb[0] + mb[2]) / 2
            dy = tb[1] - 0.4 * h - mb[3]
    return dx, dy


def is_mark(font, g, anchors):
    gdef = font["GDEF"].table if "GDEF" in font else None
    if gdef is not None and gdef.GlyphClassDef is not None:
        return gdef.GlyphClassDef.classDefs.get(g) == 3
    return any(g in marks for marks, _ in anchors)


def is_empty(font, g):
    """True for a glyph with no outline."""
    gl = font["glyf"][g]
    return not gl.isComposite() and gl.numberOfContours == 0 and font["hmtx"][g][0] > 0 \
        and g not in ("space", "uni0020", "nbspace", "uni00A0")


_serial = [0]


def joined_glyph(font, seq, anchors):
    """Builds one glyph that draws a sequence of characters."""
    _serial[0] += 1
    name = f"as.joined{_serial[0]}"
    hm = font["hmtx"]
    total = sum(hm[g][0] for g in seq if not is_mark(font, g, anchors))
    parts, x, last = [], total, None
    for g in seq:
        if not is_mark(font, g, anchors) or last is None:
            x -= hm[g][0]
            last = (g, x)
            parts.append((g, x, 0))
            continue
        bg, bx = last
        off = anchor_offset(anchors, g, bg) or fallback_offset(font, anchors, g, bg) or (0, 0)
        parts.append((g, bx + off[0], off[1]))
    add_glyph(font, name, composite(parts), total)
    return name


# --- Arabic presentation forms

FORM = {"<isolated>": "isol", "<initial>": "init", "<medial>": "medi", "<final>": "fina"}


def fill_presentation_forms(font):
    cmap = font.getBestCmap()
    gsub = font["GSUB"].table if "GSUB" in font else None
    anchors = mark_anchors(font)
    decomp = {}
    for _, t, st in lookups_for(gsub, {"ccmp"}):
        if t == 2:
            for k, seq in st.mapping.items():
                if seq:
                    decomp.setdefault(k, list(seq))
    single = {}

    def from_parts(base, form):
        seq = decomp[base]
        first = single[form].get(seq[0], seq[0] if form == "isol" else None)
        if first is None:
            return None
        return first if len(seq) == 1 else joined_glyph(font, [first] + seq[1:], anchors)

    def form_of(base, form):
        g = single[form].get(base)
        if base in decomp:
            g = from_parts(base, form) or g
        return g

    for tag in ("isol", "init", "medi", "fina"):
        m = {}
        for _, t, st in lookups_for(gsub, {tag}):
            if t == 1:
                for k, v in st.mapping.items():
                    m.setdefault(k, v)
            elif t == 2:
                for k, seq in st.mapping.items():
                    if len(seq) == 1:
                        m.setdefault(k, seq[0])
                    elif seq and k not in m:
                        m[k] = joined_glyph(font, seq, anchors)
        single[tag] = m
    ligs = {}
    for _, t, st in lookups_for(gsub, {"rlig", "liga", "calt", "ccmp", "dlig"}):
        if t == 4:
            for first, lst in st.ligatures.items():
                for lig in lst:
                    ligs.setdefault((first, tuple(lig.Component)), lig.LigGlyph)

    orig = dict(cmap)

    # Letters some fonts carry without joined forms, although the letter is a body the
    # font does join plus dots or a small tah/hamza: ڻ (noon body + tah), ٺ and ٻ
    # (dotless beh + vertical dots) and ۀ (heh + hamza above). Their joined forms are
    # built from the joined body, with the mark moved as the font moves it on the
    # letters that share the body.
    synthesized_letters = {0x06BB, 0x067A, 0x067B, 0x06C0}

    def components_of(glyph):
        gl = font["glyf"][glyph]
        if not gl.isComposite():
            return None
        return [(c.glyphName, c.x, c.y) for c in gl.components]

    def synthesized_form(cp, base, form):
        parts = components_of(base)
        if not parts or len(parts) < 2:
            return None

        body = None
        for index, (name, x, y) in enumerate(parts):
            body_form = single[form].get(name)
            if body_form is None and form in ("init", "medi") and name == orig.get(0x06BA):
                # The initial and medial noon-ghunna body is the dotless beh stem.
                body_form = single[form].get(orig.get(0x066E))
            if body_form is None or is_empty(font, body_form):
                continue
            if body is not None:
                return None
            body = (index, name, x, y, body_form)

        if body is None:
            return None

        body_index, body_name, body_x, body_y, body_form = body

        # A body form that is only a wrapper around the stem is the stem itself.
        wrapped = components_of(body_form)
        if wrapped and len(wrapped) == 1 and wrapped[0][1] == 0 and wrapped[0][2] == 0:
            body_form = wrapped[0][0]

        marks = [(name, x, y) for index, (name, x, y) in enumerate(parts) if index != body_index]

        # Another letter may already draw this joined body with the same mark:
        # ڻ initial/medial is ٹ initial/medial.
        wanted = sorted([body_form] + [name for name, _, _ in marks])
        for other_cp in range(0x0620, 0x0700):
            other_base = orig.get(other_cp)
            if other_base is None or other_base == base:
                continue
            other_form = single[form].get(other_base)
            if other_form is None:
                continue
            other_parts = components_of(other_form)
            if other_parts and sorted(name for name, _, _ in other_parts) == wanted:
                return other_form

        body_box = bbox(font, body_name)
        body_form_box = bbox(font, body_form)
        if body_box is None or body_form_box is None:
            return None

        def above(name, x, y):
            box = bbox(font, name)
            return box is not None and (box[1] + box[3]) / 2 + y > (body_box[1] + body_box[3]) / 2 + body_y

        # How far this font moves a mark above or below the same body when it joins.
        shifts = {True: [], False: []}
        for other_cp in range(0x0620, 0x0700):
            other_base = orig.get(other_cp)
            if other_base is None or other_base == base:
                continue
            other_parts = components_of(other_base)
            other_form = single[form].get(other_base)
            other_form_parts = components_of(other_form) if other_form else None
            if not other_parts or not other_form_parts:
                continue
            if not any(name == body_name for name, _, _ in other_parts):
                continue
            if not any(name == body_form for name, _, _ in other_form_parts):
                continue
            other_marks = [(name, x, y) for name, x, y in other_parts if name != body_name]
            other_form_marks = [(name, x, y) for name, x, y in other_form_parts if name != body_form]
            if len(other_marks) != 1 or len(other_form_marks) != 1:
                continue
            (mark_name, mark_x, mark_y), (_, form_x, form_y) = other_marks[0], other_form_marks[0]
            shifts[above(mark_name, mark_x, mark_y)].append((form_x - mark_x, form_y - mark_y))

        def median(values):
            values = sorted(values)
            middle = len(values) // 2
            return values[middle] if len(values) % 2 else (values[middle - 1] + values[middle]) / 2

        built = []
        for index, (name, x, y) in enumerate(parts):
            if index == body_index:
                built.append((body_form, x, y))
                continue
            is_above = above(name, x, y)
            if shifts[is_above]:
                dx = median([shift[0] for shift in shifts[is_above]])
                dy = median([shift[1] for shift in shifts[is_above]])
            else:
                # Keep the mark over the middle of the body, at the same distance from it.
                dx = (body_form_box[0] + body_form_box[2] - body_box[0] - body_box[2]) / 2
                dy = body_form_box[3] - body_box[3] if is_above else body_form_box[1] - body_box[1]
            built.append((name, x + dx, y + dy))

        name = f"as.form{cp:04X}.{form}"
        if name in font["glyf"]:
            _serial[0] += 1
            name = f"{name}.{_serial[0]}"
        add_glyph(font, name, composite(built), font["hmtx"][body_form][0])
        return name

    added = 0
    for cp in range(0x0620, 0x0700):
        base = cmap.get(cp)
        if base is None:
            continue
        g = None
        if base in decomp:
            g = from_parts(base, "isol")
        elif is_empty(font, base):
            g = single["isol"].get(base)
        if g is not None and g != base and not is_empty(font, g):
            set_cmap(font, cp, g)
            cmap[cp] = g
    for cp in list(range(0xFB50, 0xFE00)) + list(range(0xFE70, 0xFF00)):
        if cp in cmap and not is_empty(font, cmap[cp]):
            continue
        d = unicodedata.decomposition(chr(cp)).split()
        if len(d) < 2 or d[0] not in FORM:
            continue
        form = FORM[d[0]]
        chars = [int(x, 16) for x in d[1:]]
        if len(chars) == 1:
            base = orig.get(chars[0])
            if base is None:
                continue
            g = single[form].get(base, base if form == "isol" else None)
            if base in decomp:
                g = from_parts(base, form) or g
            if g is None and chars[0] in synthesized_letters:
                g = synthesized_form(chars[0], base, form)
            if g is not None and is_empty(font, g):
                g = None
            if g is None:
                continue
            set_cmap(font, cp, g)
            cmap[cp] = g
            added += 1
        elif len(chars) == 2 and chars[0] == 0x0644 and chars[1] in (0x0622, 0x0623, 0x0625, 0x0627):
            lam, alef = orig.get(0x0644), orig.get(chars[1])
            if lam is None or alef is None:
                continue
            lam_i = cmap.get(0x0644)
            alef_i = cmap.get(chars[1])
            lam_c = [form_of(lam, "init"), lam_i] if form == "isol" else [form_of(lam, "medi"), form_of(lam, "fina"), lam_i]
            alef_c = [form_of(alef, "fina"), alef_i]
            lam_c = [x for x in lam_c if x and not is_empty(font, x)] or [None]
            alef_c = [x for x in alef_c if x and not is_empty(font, x)] or [None]
            if lam_c[0] is None or alef_c[0] is None:
                continue
            g = None
            for l in lam_c:
                for a in alef_c:
                    if l and a and (l, (a,)) in ligs:
                        g = ligs[(l, (a,))]
                        break
                if g:
                    break
            if g is None:
                l = lam_c[0] or lam
                a = alef_c[0] or alef
                adv_a = font["hmtx"][a][0]
                name = f"lamalef.{cp:04X}"
                add_glyph(font, name, composite([(a, 0, 0), (l, adv_a, 0)]), adv_a + font["hmtx"][l][0])
                g = name
            set_cmap(font, cp, g)
            cmap[cp] = g
            added += 1
    return added


# --- Harakat placement

class Anchors:
    """Reads the mark anchors of a font."""

    def __init__(self, font):
        self.mark, self.base = {}, {}
        self.mark1, self.mark2 = {}, {}
        gpos = font["GPOS"].table if "GPOS" in font else None
        if gpos is None or gpos.LookupList is None:
            return
        for li, lk in enumerate(gpos.LookupList.Lookup):
            for si, st in enumerate(lk.SubTable):
                t = lk.LookupType
                if t == 9:
                    t, st = st.ExtensionLookupType, st.ExtSubTable
                key = (li, si)
                if getattr(st, "Format", 1) != 1:
                    continue
                if t == 4:
                    self._marks(key, st.MarkCoverage.glyphs, st.MarkArray, self.mark)
                    self._bases(key, st.BaseCoverage.glyphs,
                                [r.BaseAnchor for r in st.BaseArray.BaseRecord], self.base)
                elif t == 5:
                    recs = []
                    for la in st.LigatureArray.LigatureAttach:
                        comps = [c.LigatureAnchor for c in la.ComponentRecord]
                        pick = [None] * st.ClassCount
                        for c in range(st.ClassCount):
                            for comp in reversed(comps):
                                if comp[c] is not None:
                                    pick[c] = comp[c]
                                    break
                        recs.append(pick)
                    self._marks(key, st.MarkCoverage.glyphs, st.MarkArray, self.mark)
                    self._bases(key, st.LigatureCoverage.glyphs, recs, self.base)
                elif t == 6:
                    self._marks(key, st.Mark1Coverage.glyphs, st.Mark1Array, self.mark1)
                    self._bases(key, st.Mark2Coverage.glyphs,
                                [r.Mark2Anchor for r in st.Mark2Array.Mark2Record], self.mark2)

    @staticmethod
    def _marks(key, glyphs, array, out):
        for g, rec in zip(glyphs, array.MarkRecord):
            if rec.MarkAnchor is not None:
                out.setdefault(g, []).append((key, rec.Class, rec.MarkAnchor.XCoordinate, rec.MarkAnchor.YCoordinate))

    @staticmethod
    def _bases(key, glyphs, anchor_lists, out):
        d = out.setdefault(key, {})
        for g, anchors in zip(glyphs, anchor_lists):
            e = d.setdefault(g, {})
            for c, a in enumerate(anchors):
                if a is not None:
                    e.setdefault(c, (a.XCoordinate, a.YCoordinate))

    @staticmethod
    def _find(marks, bases, mark, base):
        for key, cls, mx, my in marks.get(mark, []):
            p = bases.get(key, {}).get(base, {}).get(cls)
            if p is not None:
                return p[0] - mx, p[1] - my
        return None

    def offset(self, mark, base):
        return self._find(self.mark, self.base, mark, base)

    def on_mark(self, mark, mark2):
        return self._find(self.mark1, self.mark2, mark, mark2)


def build_harakat(font):
    """Adds the pre-placed harakat copies."""
    cmap = font.getBestCmap()
    upm = font["head"].unitsPerEm
    anchors = Anchors(font)
    marks = {cp: cmap[cp] for cp in MARKS if cp in cmap}
    if not marks:
        return 0
    mb = {cp: bbox(font, g) for cp, g in marks.items()}
    q = max(1, upm // 200)

    def fallback(mcp, bcp):
        b, m = bbox(font, cmap[bcp]), mb[mcp]
        if b is None or m is None:
            return None
        bx, mx = (b[0] + b[2]) / 2, (m[0] + m[2]) / 2
        gap = 0.07 * upm
        if (m[1] + m[3]) / 2 > 0.2 * upm:
            return bx - mx, max(0, b[3] + gap - m[1])
        return bx - mx, min(0, b[1] - gap - m[3])

    def shift(mcp, bcp):
        if bcp not in cmap:
            return None
        o = anchors.offset(marks[mcp], cmap[bcp])
        return o if o is not None else fallback(mcp, bcp)

    variants = {}
    codes = {}

    def want(mcp, dx, dy):
        k = (mcp, int(round(dx / q) * q), int(round(dy / q) * q))
        if k[1] == 0 and k[2] == 0:
            return marks[mcp]
        if k not in variants:
            name = f"as.mk{mcp:04X}.{k[1]}.{k[2]}".replace("-", "m")
            add_glyph(font, name, composite([(marks[mcp], k[1], k[2])]), 0)
            variants[k] = name
        return variants[k]

    for slot, bcp in enumerate(HARAKAT_BASES):
        sh = shift(SHADDA, bcp) if SHADDA in marks else None
        for i, mcp in enumerate(MARKS):
            if mcp not in marks:
                continue
            code = HARAKAT_PUA + slot * 16 + i
            s = shift(mcp, bcp)
            codes[code] = want(mcp, *s) if s is not None else marks[mcp]
            if mcp in ON_SHADDA:
                code2 = HARAKAT_PUA + slot * 16 + 12 + ON_SHADDA.index(mcp)
                rel = anchors.on_mark(marks[mcp], marks[SHADDA]) if SHADDA in marks else None
                if rel is None and SHADDA in marks:
                    m, sb = mb[mcp], mb[SHADDA]
                    if m and sb:
                        rel = ((sb[0] + sb[2]) / 2 - (m[0] + m[2]) / 2, sb[3] + 0.04 * upm - m[1])
                if sh is not None and rel is not None:
                    codes[code2] = want(mcp, sh[0] + rel[0], sh[1] + rel[1])
                else:
                    codes[code2] = codes[code]

    defaults = {}
    for mcp in marks:
        b = DEFAULT_BASE.get(mcp)
        if b in HARAKAT_BASES:
            defaults[mcp] = codes.get(HARAKAT_PUA + HARAKAT_BASES.index(b) * 16 + MARKS.index(mcp))
    for code, g in codes.items():
        set_cmap(font, code, g)
    for mcp, g in marks.items():
        font["hmtx"][g] = (0, font["hmtx"][g][1])
    for mcp, g in defaults.items():
        if g:
            set_cmap(font, mcp, g)
    return len(variants)


# --- finishing

def do_subset(font):
    ranges = ARABIC_RANGES + LATIN_RANGES + [(HARAKAT_PUA, HARAKAT_END)]
    unicodes = [cp for cp in font.getBestCmap() if in_ranges(cp, ranges)]
    opt = subset.Options()
    opt.layout_features = []
    opt.drop_tables += ["GSUB", "GPOS", "GDEF", "BASE", "JSTF", "STAT", "MVAR", "HVAR", "VVAR", "avar", "kern", "DSIG", "meta"]
    opt.hinting = False
    opt.name_IDs = ["*"]
    opt.notdef_outline = True
    opt.glyph_names = False
    opt.recalc_bounds = True
    s = subset.Subsetter(opt)
    s.populate(unicodes=unicodes)
    s.subset(font)


def set_metrics(font):
    """Sets temporary line metrics before hinting."""
    asc, desc = outline_metrics(font)
    apply_to_font(font, asc, desc)
    return asc, desc


def rename(font, family, version_note):
    name = font["name"]
    keep = {0, 7, 8, 9, 11, 12, 13, 14}
    name.names = [n for n in name.names if n.nameID in keep]
    ps = re.sub(r"[^A-Za-z0-9-]", "", family)[:60]
    for nid, val in ((1, family), (2, "Regular"), (3, f"{ps};ArabicSupport"), (4, family),
                     (5, version_note), (6, ps)):
        name.setName(val, nid, 3, 1, 0x409)
    if "post" in font:
        font["post"].formatType = 3.0
        font["post"].extraNames = []
        font["post"].mapping = {}


def autohint(data):
    try:
        import ttfautohint
        return ttfautohint.ttfautohint(in_buffer=data, hinting_range_max=40, default_script="arab",
                                       fallback_script="latn", hint_composites=True, no_info=True,
                                       increase_x_height=0, windows_compatibility=True), True
    except Exception as e:
        log(f"   (hinting skipped: {e})")
        return data, False


def make_bundle(data, name, family, upm, asc, desc):
    import UnityPy
    env = UnityPy.load(TEMPLATE)
    bundle = next(iter(env.files.values()))
    font_obj = next(o for o in env.objects if o.type.name == "Font")
    ab_obj = next(o for o in env.objects if o.type.name == "AssetBundle")
    f = font_obj.read()
    f.m_FontData = list(data)
    f.m_FontNames = [family]
    f.m_Name = name
    f.m_FontSize = 16.0
    f.m_Ascent = 16.0 * asc / upm
    f.m_Descent = -16.0 * desc / upm
    f.m_LineSpacing = 16.0 * (asc + desc) / upm
    for attr in ("m_KerningValues", "m_FallbackFonts", "m_CharacterRects"):
        if hasattr(f, attr):
            setattr(f, attr, [])
    if hasattr(f, "m_FontRenderingMode"):
        f.m_FontRenderingMode = 1
    f.save()
    ab = ab_obj.read()
    ab.m_Name = name
    ab.m_AssetBundleName = name
    ab.m_Container = [(f"assets/fonts/{name.lower()}.ttf", info) for _, info in ab.m_Container]
    ab.save()
    inner = f"CAB-arabicsupport-{name.lower()}"
    sf = next(iter(bundle.files.values()))
    sf.name = inner
    bundle.files = {inner: sf}
    return bundle.save(packer="lz4")


def load_config():
    fonts = CFG.get("fonts", [])
    for e in fonts:
        missing = [k for k in ("id", "file") if k not in e]
        if missing:
            raise SystemExit(f"{CONFIG.name}: an entry lacks {', '.join(missing)}: {e}")
        if not (SOURCES / e["file"]).exists():
            raise SystemExit(f"{CONFIG.name}: source of {e['id']} not found: {SOURCES / e['file']}")
    return fonts


def weight_of(font, axes):
    if "wght" in axes:
        return axes["wght"]
    return font["OS/2"].usWeightClass


def build(entry, write_ttf):
    font = TTFont(str(SOURCES / entry["file"]))
    axes = entry.get("axes", {})
    w = weight_of(font, axes)
    font = instance(font, axes)
    if "glyf" not in font:
        raise SystemExit(f"{entry['file']}: only TrueType (glyf) fonts are supported")
    added = fill_presentation_forms(font)
    marks = build_harakat(font)
    for tag in ("GSUB", "GPOS", "GDEF", "JSTF", "BASE", "vhea", "vmtx", "VORG"):
        if tag in font:
            del font[tag]
    buf = BytesIO()
    font.save(buf)
    font = TTFont(BytesIO(buf.getvalue()))
    do_subset(font)
    set_metrics(font)
    fam = f"AS {entry['id']}"
    rename(font, fam, f"Version 1.0; Arabic Support build of {entry['file']}")
    buf = BytesIO()
    font.save(buf)
    data, hinted = autohint(buf.getvalue())
    data, fit = fit_and_patch(data)
    asc, desc = fit.ascent, fit.descent
    name = entry["id"]
    bundle = make_bundle(data, name, fam, font["head"].unitsPerEm, asc, desc)
    (OUT / f"{name}.fontbundle").write_bytes(bundle)
    log(f"BUILT {name}.fontbundle  weight {w}, +{added} presentation forms, "
        f"{marks} harakat copies, {len(bundle)//1024} KB, asc {asc} desc {desc} ({fit.method}){'  hinted' if hinted else ''}")
    for note in fit.notes:
        log(f"   ! {note}")
    if write_ttf:
        (OUT / f"{name}.ttf").write_bytes(data)


def main_build(argv):
    global CFG, OUT
    flags = [a for a in argv if a.startswith("-")]
    if "-h" in flags or "--help" in flags:
        print(USAGE)
        return 0
    unknown = [a for a in flags if a not in ("--ttf", "--library", "--extra")]
    if unknown:
        raise SystemExit("Unknown option: " + ", ".join(unknown) + "  (see: python Tools/fonts.py --help)")
    args = [a for a in argv if not a.startswith("-")]
    only = args[0] if args else None
    library_build = "--library" in flags or "--extra" in flags
    CFG = read_config()["library" if library_build else "mod"]
    OUT = LIBRARY_DIR if library_build else ROOT / "Fonts"
    fonts = load_config()
    if not fonts:
        raise SystemExit(f"No fonts configured in {CONFIG}")
    if only and only not in [e["id"] for e in fonts]:
        raise SystemExit(f"{only} is not in {CONFIG.name}")
    OUT.mkdir(parents=True, exist_ok=True)
    failed = []
    for entry in fonts:
        if only and entry["id"] != only:
            continue
        try:
            build(entry, "--ttf" in flags)
        except Exception as e:
            print(f"FAILED {entry['id']}: {e}")
            failed.append(entry["id"])
    if failed:
        raise SystemExit("Failed fonts: " + ", ".join(failed))
    return 0
