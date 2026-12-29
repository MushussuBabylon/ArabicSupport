"""Fits the line metrics of each font."""

from __future__ import annotations

import math
import struct
import unicodedata
from dataclasses import dataclass, field
from fontTools.ttLib import TTFont
from io import BytesIO
from typing import Dict, Iterable, List, Optional, Sequence, Tuple

from common import USAGE


# --- LINE METRICS: fit ascent / descent to the ink of each font

try:
    from PIL import Image, ImageDraw, ImageFont
    HAVE_PIL = True
except ImportError:
    HAVE_PIL = False

# --- Settings

PRIMARY_SIZES = (11, 14, 20)  # Font sizes where nothing may be cut off.
NEIGHBOUR_SIZES = (9, 10, 12, 13, 15, 16, 18, 19, 21, 22)  # Sizes reached by the size sliders.
REPORT_SIZES = tuple(range(8, 33))  # All sizes that are reported.
MIN_COVERAGE = 77  # Lowest coverage that counts as ink.
SAFETY_PX = 0.03  # Safety margin for FreeType rounding.
FLOOR_EM = 0.005  # Smallest margin to the outline extremes.
# Extra height allowed above the letters.
TOP_BUDGET_EM = 0.025
BOTTOM_BUDGET_EM = 0.035  # Extra height allowed below the letters.
MAX_ASCENT_EM, MAX_DESCENT_EM = 1.35, 0.85  # Sanity limits of the line box.
FALLBACK_TOP_EM, FALLBACK_BOTTOM_EM = 0.03, 0.06  # Margins used when Pillow is missing.

# Character groups, in priority order.
REQUIRED_RANGES = {
    "latin": [(0x0020, 0x007E), (0x00A0, 0x00FF)],
    "arabic": [(0x060C, 0x060C), (0x061B, 0x061B), (0x061F, 0x061F), (0x0621, 0x064A),
               (0x0660, 0x0669), (0xFE80, 0xFEFC)],
}
PERSIAN_URDU_LETTERS = [0x0679, 0x067E, 0x0686, 0x0688, 0x0691, 0x0698, 0x06A9, 0x06AF, 0x06BA, 0x06BE,
                        0x06C1, 0x06C3, 0x06CC, 0x06D2, 0x06D3]
OPTIONAL_RANGES = {
    "latin_extended_a": [(0x0100, 0x017F)],
    "symbols": [(0x2000, 0x206F), (0x20A0, 0x20CF), (0x2100, 0x214F), (0x2190, 0x21FF),
                (0x2200, 0x22FF), (0x25A0, 0x25FF), (0x2600, 0x26FF)],
    "persian_urdu": [(0x06F0, 0x06F9)],
}
REPORT_RANGES = {
    "latin_extended_b": [(0x0180, 0x024F)],
    "harakat": [(0x064B, 0x0655), (0x0670, 0x0670), (0xE400, 0xEE6F)],
    "arabic_other": [(0x0600, 0x06FF), (0x0750, 0x077F), (0x08A0, 0x08FF), (0xFB50, 0xFDFF), (0xFE70, 0xFEFF)],
}
HARAKAT_RANGES = REPORT_RANGES["harakat"]
GROUP_ORDER = list(REQUIRED_RANGES) + list(OPTIONAL_RANGES) + list(REPORT_RANGES)


def _in(cp: int, ranges: Iterable[Tuple[int, int]]) -> bool:
    return any(a <= cp <= b for a, b in ranges)


def _persian_urdu_forms() -> set:
    """Persian and Urdu letters with their joined forms."""
    out = set(PERSIAN_URDU_LETTERS)
    for cp in list(range(0xFB50, 0xFE00)) + list(range(0xFE70, 0xFF00)):
        d = unicodedata.decomposition(chr(cp)).split()
        if len(d) >= 2 and d[0].startswith("<") and int(d[1], 16) in PERSIAN_URDU_LETTERS:
            out.add(cp)
    return out


_PERSIAN_URDU = _persian_urdu_forms()


def group_of(cp: int) -> Optional[str]:
    for name, ranges in REQUIRED_RANGES.items():
        if _in(cp, ranges):
            return name
    for name, ranges in OPTIONAL_RANGES.items():
        if _in(cp, ranges) or (name == "persian_urdu" and cp in _PERSIAN_URDU):
            return name
    if _in(cp, HARAKAT_RANGES):
        return "harakat"
    for name, ranges in REPORT_RANGES.items():
        if _in(cp, ranges):
            return name
    return None


def groups_of_font(cmap: Dict[int, str]) -> Dict[str, List[int]]:
    out: Dict[str, List[int]] = {g: [] for g in GROUP_ORDER}
    for cp in sorted(cmap):
        g = group_of(cp)
        if g:
            out[g].append(cp)
    return out


# --- Reading / patching the vertical metrics in the font file itself

def _table_directory(data: bytes) -> Dict[str, Tuple[int, int, int]]:
    """Returns the table directory of a font."""
    if data[:4] not in (b"\x00\x01\x00\x00", b"true", b"OTTO"):
        raise ValueError("not a TrueType/OpenType font")
    n = struct.unpack_from(">H", data, 4)[0]
    out = {}
    for i in range(n):
        e = 12 + 16 * i
        tag = data[e:e + 4].decode("latin1")
        _, off, length = struct.unpack_from(">III", data, e + 4)
        out[tag] = (e, off, length)
    return out


def _checksum(blob: bytes) -> int:
    blob = blob + b"\0" * (-len(blob) % 4)
    return sum(struct.unpack(">%dI" % (len(blob) // 4), blob)) & 0xFFFFFFFF


def read_vertical_metrics(data: bytes) -> dict:
    """Reads the vertical metrics of a font."""
    t = _table_directory(data)
    _, ho, _ = t["hhea"]
    _, oo, ol = t["OS/2"]
    _, he, _ = t["head"]
    out = {
        "upm": struct.unpack_from(">H", data, he + 18)[0],
        "head_flags": struct.unpack_from(">H", data, he + 16)[0],
        "hhea_ascent": struct.unpack_from(">h", data, ho + 4)[0],
        "hhea_descent": struct.unpack_from(">h", data, ho + 6)[0],
        "hhea_linegap": struct.unpack_from(">h", data, ho + 8)[0],
        "os2_version": struct.unpack_from(">H", data, oo)[0],
        "fs_selection": struct.unpack_from(">H", data, oo + 62)[0],
    }
    if ol >= 78:
        out.update({
            "typo_ascender": struct.unpack_from(">h", data, oo + 68)[0],
            "typo_descender": struct.unpack_from(">h", data, oo + 70)[0],
            "typo_linegap": struct.unpack_from(">h", data, oo + 72)[0],
            "win_ascent": struct.unpack_from(">H", data, oo + 74)[0],
            "win_descent": struct.unpack_from(">H", data, oo + 76)[0],
        })
    return out


def metrics_are_consistent(m: dict) -> bool:
    """True when all metric tables agree."""
    return (m["hhea_ascent"] == m["typo_ascender"] == m["win_ascent"]
            and -m["hhea_descent"] == -m["typo_descender"] == m["win_descent"]
            and m["hhea_linegap"] == 0 and m["typo_linegap"] == 0)


def patch_vertical_metrics(data: bytes, ascent: int, descent: int) -> bytes:
    """Returns the font with new ascent and descent."""
    if not (0 < ascent <= 32767 and 0 < descent <= 32767):
        raise ValueError("ascent / descent out of range")
    t = _table_directory(data)
    for tag in ("hhea", "OS/2", "head"):
        if tag not in t:
            raise ValueError(f"font has no {tag} table")
    buf = bytearray(data)
    _, ho, hl = t["hhea"]
    _, oo, ol = t["OS/2"]
    if hl < 10 or ol < 78:
        raise ValueError("hhea / OS/2 table too short")
    struct.pack_into(">hhh", buf, ho + 4, ascent, -descent, 0)
    struct.pack_into(">hhh", buf, oo + 68, ascent, -descent, 0)
    struct.pack_into(">HH", buf, oo + 74, ascent, descent)
    version = struct.unpack_from(">H", buf, oo)[0]
    if version < 4 and ol >= 96:
        struct.pack_into(">H", buf, oo, 4)
        version = 4
    if version >= 4:
        fs = struct.unpack_from(">H", buf, oo + 62)[0]
        struct.pack_into(">H", buf, oo + 62, fs | (1 << 7))

    _, he, hdl = t["head"]
    struct.pack_into(">I", buf, he + 8, 0)
    for tag in ("hhea", "OS/2", "head"):
        entry, off, length = t[tag]
        struct.pack_into(">I", buf, entry + 4, _checksum(bytes(buf[off:off + length])))
    adjust = (0xB1B0AFBA - _checksum(bytes(buf))) & 0xFFFFFFFF
    struct.pack_into(">I", buf, he + 8, adjust)
    return bytes(buf)


def apply_to_font(font: TTFont, ascent: int, descent: int) -> None:
    """Sets ascent and descent on a fontTools font."""
    hh, os2 = font["hhea"], font["OS/2"]
    hh.ascent, hh.descent, hh.lineGap = ascent, -descent, 0
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = ascent, -descent, 0
    os2.usWinAscent, os2.usWinDescent = ascent, descent
    if os2.version < 4:
        os2.version = 4
    os2.fsSelection |= 1 << 7


# --- Outline measurement

@dataclass
class Extreme:
    top: int = 0  # highest ink, font units above the baseline
    top_cp: int = 0
    bottom: int = 0  # deepest ink, font units below the baseline (positive)
    bottom_cp: int = 0
    count: int = 0  # glyphs with ink


def measure_outlines(font: TTFont, groups: Optional[Dict[str, List[int]]] = None) -> Dict[str, Extreme]:
    """Measures the highest and lowest points of each character group."""
    cmap = font.getBestCmap()
    glyf = font["glyf"]
    groups = groups or groups_of_font(cmap)
    cache: Dict[str, Optional[Tuple[int, int]]] = {}
    out: Dict[str, Extreme] = {}
    for name, cps in groups.items():
        e = Extreme(top=-10 ** 9, bottom=-10 ** 9)
        for cp in cps:
            g = cmap[cp]
            if g not in cache:
                gl = glyf[g]
                if gl.numberOfContours == 0:
                    cache[g] = None
                else:
                    gl.recalcBounds(glyf)
                    cache[g] = (gl.yMax, -gl.yMin)
            b = cache[g]
            if b is None:
                continue
            e.count += 1
            if b[0] > e.top:
                e.top, e.top_cp = b[0], cp
            if b[1] > e.bottom:
                e.bottom, e.bottom_cp = b[1], cp
        if e.count == 0:
            e = Extreme()
        out[name] = e
    return out


# --- Hinted measurement (FreeType through Pillow)

class Probe:
    """Measures hinted glyph pixels at one size."""

    def __init__(self, data: bytes, size: int):
        if not HAVE_PIL:
            raise RuntimeError("Pillow is needed for the hinted measurement")
        self.size = size
        self.font = ImageFont.truetype(BytesIO(data), size, layout_engine=ImageFont.Layout.BASIC)
        self._rows: Dict[int, Optional[Tuple[int, int]]] = {}
        self._vis: Dict[int, Optional[Tuple[int, int]]] = {}

    def rows(self, cp: int) -> Optional[Tuple[int, int]]:
        if cp not in self._rows:
            l, t, r, b = self.font.getbbox(chr(cp), anchor="ls")
            self._rows[cp] = (-t, b) if (r - l > 0 and b - t > 0) else None
        return self._rows[cp]

    def visible(self, cp: int) -> Optional[Tuple[int, int]]:
        if cp not in self._vis:
            r = self.rows(cp)
            if r is None:
                self._vis[cp] = None
            else:
                above, below = r
                left, _, right, _ = self.font.getbbox(chr(cp), anchor="ls")
                img = Image.new("L", (max(1, right - left) + 4, above + below + 4), 0)
                ImageDraw.Draw(img).text((2 - left, 2 + above), chr(cp), font=self.font, fill=255, anchor="ls")
                mask = img.point(lambda v: 255 if v >= MIN_COVERAGE else 0)
                bb = mask.getbbox()
                if bb is None:
                    self._vis[cp] = None
                else:
                    base = 2 + above
                    self._vis[cp] = (max(0, base - bb[1]), max(0, bb[3] - base))
        return self._vis[cp]

    def extremes(self, cps: Sequence[int]) -> Tuple[int, int, int, int]:
        """Returns the highest and lowest inked rows of a group."""
        order = sorted((cp for cp in cps if self.rows(cp)), key=lambda c: -self.rows(c)[0])
        top, top_cp = 0, 0
        for cp in order:
            if self.rows(cp)[0] <= top:
                break
            v = self.visible(cp)
            if v and v[0] > top:
                top, top_cp = v[0], cp
        order = sorted((cp for cp in cps if self.rows(cp)), key=lambda c: -self.rows(c)[1])
        bot, bot_cp = 0, 0
        for cp in order:
            if self.rows(cp)[1] <= bot:
                break
            v = self.visible(cp)
            if v and v[1] > bot:
                bot, bot_cp = v[1], cp
        return top, top_cp, bot, bot_cp


def _round(x: float) -> int:
    """Rounds the way FreeType does."""
    return int(math.floor(x + 0.5))


def _ceil(x: float) -> int:
    return int(math.ceil(x - 1e-9))


def uses_rounding(head_flags: int) -> bool:
    """True when FreeType rounds the line box."""
    return bool(head_flags & 8)


def rooms(asc: int, desc: int, upm: int, size: int, ft_round: bool) -> dict:
    """Returns the pixel rows a line box offers above and below the baseline."""
    a, d = asc * size / upm, desc * size / upm
    A = _round if ft_round else _ceil
    above, below_a, below_b = A(a), A(d), _round(a + d) - A(a)
    must = (above, min(below_a, below_b))
    strict = (min(above, _round(a)),
              min(below_a, below_b, _round(d), _round(a + d) - _ceil(a)))
    return {"must": must, "strict": strict}


def freetype_box(data: bytes, size: int) -> Tuple[int, int]:
    """Returns the line box that FreeType reports."""
    f = ImageFont.truetype(BytesIO(data), size, layout_engine=ImageFont.Layout.BASIC)
    a, d = f.getmetrics()
    return a, d


# --- Fitting

@dataclass
class Fit:
    ascent: int
    descent: int
    upm: int
    before: Tuple[int, int]
    outline: Dict[str, Extreme]
    method: str  # "hinted" or "outline"
    ft_round: bool = False
    hinted_rows: Dict[int, Tuple[int, int, int, int]] = field(default_factory=dict)  # size -> (T1, B1, T12, B12)
    must: Tuple[int, int] = (0, 0)  # smallest box that satisfies the must-haves
    drivers: Dict[str, str] = field(default_factory=dict)
    notes: List[str] = field(default_factory=list)

    @property
    def line_height_em(self) -> float:
        return (self.ascent + self.descent) / self.upm


def _units(px_value: float, size: int, upm: int) -> float:
    return px_value * upm / size


def outline_metrics(font: TTFont) -> Tuple[int, int]:
    """Ascent and descent estimated from the outlines only."""
    upm = font["head"].unitsPerEm
    groups = groups_of_font(font.getBestCmap())
    ink = measure_outlines(font, {g: groups[g] for g in REQUIRED_RANGES})
    top = max(e.top for e in ink.values())
    bottom = max(e.bottom for e in ink.values())
    return top + int(round(FALLBACK_TOP_EM * upm)), bottom + int(round(FALLBACK_BOTTOM_EM * upm))


def fit_line_metrics(data: bytes) -> Fit:
    """Chooses the ascent and descent of a font."""
    font = TTFont(BytesIO(data))
    upm = font["head"].unitsPerEm
    ft_round = uses_rounding(font["head"].flags)
    cmap = font.getBestCmap()
    groups = groups_of_font(cmap)
    outline = measure_outlines(font, groups)
    before = (font["hhea"].ascent, -font["hhea"].descent)

    req = [g for g in REQUIRED_RANGES if groups[g]]
    opt = [g for g in OPTIONAL_RANGES if groups[g]]
    top1 = max((outline[g].top for g in req), default=0)
    bot1 = max((outline[g].bottom for g in req), default=0)
    top12 = max([top1] + [outline[g].top for g in opt])
    bot12 = max([bot1] + [outline[g].bottom for g in opt])
    floor_u = int(round(FLOOR_EM * upm))
    notes: List[str] = []

    if not HAVE_PIL:
        asc, desc = top1 + int(round(FALLBACK_TOP_EM * upm)), bot1 + int(round(FALLBACK_BOTTOM_EM * upm))
        notes.append("Pillow not available: outline extremes plus a fixed safety margin")
        return Fit(asc, desc, upm, before, outline, "outline", ft_round, notes=notes)

    req_cps = [cp for g in req for cp in groups[g]]
    opt_cps = [cp for g in opt for cp in groups[g]]
    eps = SAFETY_PX
    sizes = PRIMARY_SIZES + NEIGHBOUR_SIZES

    ext: Dict[int, Tuple[int, int, int, int]] = {}
    who: Dict[int, Tuple[int, int]] = {}
    for size in sizes:
        p = Probe(data, size)
        t1, tc, b1, bc = p.extremes(req_cps)
        t12, _, b12, _ = p.extremes(req_cps + opt_cps)
        ext[size] = (t1, b1, t12, b12)
        who[size] = (tc, bc)

    half = 0.5 if ft_round else 1.0

    must_list = [(top1 + floor_u, "outline")] + [(_units(ext[s][0] - half + eps, s, upm), f"{s}px") for s in PRIMARY_SIZES]
    must_asc_ft, asc_driver = max(must_list)
    strict_list = [(_units(ext[s][0] - 0.5 + eps, s, upm), f"{s}px, strictest rounding") for s in PRIMARY_SIZES]
    must_asc, asc_driver = max([(must_asc_ft, asc_driver)] + strict_list)
    wishes = [_units(ext[s][0] - 0.5 + eps, s, upm) for s in sizes]
    wishes += [_units(ext[s][2] - 0.5 + eps, s, upm) for s in sizes]
    wishes += [_units(ext[s][2] - half + eps, s, upm) for s in sizes] + [top12 + floor_u]
    asc = int(math.ceil(max([must_asc] + [w for w in wishes if w <= must_asc_ft + TOP_BUDGET_EM * upm])))

    # descent (depends on the ascent through the rounding of the line height)
    def below_must(rows: int, size: int) -> float:
        a = asc * size / upm
        A = _round(a) if ft_round else _ceil(a)
        return _units(max(rows - half + eps, rows + A - 0.5 + eps - a), size, upm)

    def below_strict(rows: int, size: int) -> float:
        a = asc * size / upm
        return _units(max(rows - 0.5 + eps, rows + _ceil(a) - 0.5 + eps - a), size, upm)

    must_list = [(bot1 + floor_u, "outline")] + [(below_must(ext[s][1], s), f"{s}px") for s in PRIMARY_SIZES]
    must_desc_ft, desc_driver = max(must_list)
    strict_list = [(below_strict(ext[s][1], s), f"{s}px, strictest rounding") for s in PRIMARY_SIZES]
    must_desc, desc_driver = max([(must_desc_ft, desc_driver)] + strict_list)
    wishes = [below_must(ext[s][1], s) for s in NEIGHBOUR_SIZES]
    wishes += [below_strict(ext[s][1], s) for s in sizes] + [below_strict(ext[s][3], s) for s in sizes]
    wishes += [below_must(ext[s][3], s) for s in sizes] + [bot12 + floor_u]
    desc = int(math.ceil(max([must_desc] + [w for w in wishes if w <= must_desc_ft + BOTTOM_BUDGET_EM * upm])))

    if asc > MAX_ASCENT_EM * upm or desc > MAX_DESCENT_EM * upm:
        notes.append(f"box of {asc}/{desc} is unusually large for unitsPerEm {upm}")

    for s in sizes:
        r = rooms(asc, desc, upm, s, ft_round)
        if ext[s][0] > r["must"][0] or ext[s][1] > r["must"][1]:
            notes.append(f"{s}px: required characters are cut off")
    return Fit(asc, desc, upm, before, outline, "hinted", ft_round, ext, (int(math.ceil(must_asc)), int(math.ceil(must_desc))),
               {"ascent": asc_driver, "descent": desc_driver}, notes)


def fit_and_patch(data: bytes) -> Tuple[bytes, Fit]:
    fit = fit_line_metrics(data)
    return patch_vertical_metrics(data, fit.ascent, fit.descent), fit


# --- Reporting

def clipping_report(data: bytes, sizes: Sequence[int] = REPORT_SIZES, asc: Optional[int] = None,
                    desc: Optional[int] = None, only_groups: Optional[Iterable[str]] = None) -> dict:
    """Counts glyphs that are cut off at each size."""
    font = TTFont(BytesIO(data))
    upm = font["head"].unitsPerEm
    ft_round = uses_rounding(font["head"].flags)
    groups = groups_of_font(font.getBestCmap())
    wanted = set(only_groups) if only_groups is not None else set(REQUIRED_RANGES) | set(OPTIONAL_RANGES)
    groups = {g: cps for g, cps in groups.items() if g in wanted}
    if asc is None:
        asc, desc = font["hhea"].ascent, -font["hhea"].descent
    elif asc != font["hhea"].ascent or desc != -font["hhea"].descent:
        data = patch_vertical_metrics(data, asc, desc)
    out = {"upm": upm, "ascent": asc, "descent": desc, "ft_round": ft_round, "sizes": {}}
    for s in sizes:
        p = Probe(data, s)
        r = rooms(asc, desc, upm, s, ft_round)
        entry = {"must": r["must"], "strict": r["strict"], "freetype": freetype_box(data, s), "groups": {}}
        lo_a, lo_b = min(r["must"][0], r["strict"][0]), min(r["must"][1], r["strict"][1])
        for g, cps in groups.items():
            cnt = {"must": [0, 0, 0, 0], "strict": [0, 0, 0, 0]}
            worst = [0, 0]
            for cp in cps:
                rows = p.rows(cp)
                if rows is None:
                    continue
                v = rows
                if rows[0] > lo_a or rows[1] > lo_b:
                    v = p.visible(cp)
                    if v is None:
                        continue
                for model in ("must", "strict"):
                    over_t, over_b = v[0] - r[model][0], v[1] - r[model][1]
                    c = cnt[model]
                    if over_t > 0:
                        c[0] += 1
                        if over_t > c[1]:
                            c[1] = over_t
                            if model == "must":
                                worst[0] = cp
                    if over_b > 0:
                        c[2] += 1
                        if over_b > c[3]:
                            c[3] = over_b
                            if model == "must":
                                worst[1] = cp
            entry["groups"][g] = {"n": len(cps), "must": tuple(cnt["must"]), "strict": tuple(cnt["strict"]),
                                  "worst_top": worst[0], "worst_bottom": worst[1]}
        out["sizes"][s] = entry
    return out


def harakat_fit(data: bytes, asc: Optional[int] = None, desc: Optional[int] = None) -> dict:
    """Reports how the harakat fit the line box."""
    font = TTFont(BytesIO(data))
    upm = font["head"].unitsPerEm
    if asc is None:
        asc, desc = font["hhea"].ascent, -font["hhea"].descent
    cmap = font.getBestCmap()
    glyf = font["glyf"]
    seen, tops, bottoms = set(), [], []
    for cp in sorted(cmap):
        if not (0xE400 <= cp <= 0xEE6F):
            continue
        g = cmap[cp]
        if g in seen:
            continue
        seen.add(g)
        gl = glyf[g]
        if gl.numberOfContours == 0:
            continue
        gl.recalcBounds(glyf)
        tops.append(gl.yMax)
        bottoms.append(-gl.yMin)
    n = len(tops)
    over_t = sorted(t - asc for t in tops if t > asc)
    over_b = sorted(b - desc for b in bottoms if b > desc)
    inside = sum(1 for t, b in zip(tops, bottoms) if t <= asc and b <= desc)

    def pct(values, q):
        return values[min(len(values) - 1, int(len(values) * q))] / upm if values else 0.0

    return {"glyphs": n, "inside": inside, "inside_share": inside / n if n else 1.0,
            "above": len(over_t), "above_median_em": pct(over_t, 0.5), "above_max_em": (over_t[-1] / upm if over_t else 0.0),
            "below": len(over_b), "below_median_em": pct(over_b, 0.5), "below_max_em": (over_b[-1] / upm if over_b else 0.0)}


def required_clean(report: dict, model: str = "must", groups: Iterable[str] = tuple(REQUIRED_RANGES),
                   sizes: Iterable[int] = PRIMARY_SIZES) -> List[str]:
    """Lists required characters that are still cut off."""
    bad = []
    for s in sizes:
        e = report["sizes"].get(s) or report["sizes"].get(str(s))
        for g in groups:
            r = e["groups"].get(g)
            if r and (r[model][0] or r[model][2]):
                bad.append(f"{s}px {g}: {r[model][0]} glyphs cut at the top, {r[model][2]} at the bottom")
    return bad


# --- Command line

def _cli(argv: List[str]) -> int:
    if len(argv) < 3 or argv[1] not in ("measure", "report"):
        print(USAGE)
        return 2
    import glob
    paths: List[str] = []
    for a in argv[2:]:
        paths += sorted(glob.glob(a)) or [a]
    for path in paths:
        data = open(path, "rb").read()
        fit = fit_line_metrics(data)
        name = path.replace("\\", "/").split("/")[-1]
        print(f"\n{name}  unitsPerEm {fit.upm}   now {fit.before[0]}/{fit.before[1]} -> proposed {fit.ascent}/{fit.descent} "
              f"({fit.method}, line height {fit.line_height_em:.3f} em, must-have {fit.must[0]}/{fit.must[1]} "
              f"set by {fit.drivers.get('ascent', '?')} / {fit.drivers.get('descent', '?')}, "
              f"FreeType rounds line box: {'to nearest' if fit.ft_round else 'ascent up, descent down'})")
        for note in fit.notes:
            print("   !", note)
        if argv[1] == "measure":
            for g in GROUP_ORDER:
                e = fit.outline.get(g)
                if e and e.count:
                    print(f"   {g:17s} {e.count:5d} glyphs  top {e.top / fit.upm:+.3f} em (U+{e.top_cp:04X})   "
                          f"bottom -{e.bottom / fit.upm:.3f} em (U+{e.bottom_cp:04X})")
        else:
            for label, (a, d) in (("now", fit.before), ("proposed", (fit.ascent, fit.descent))):
                rep = clipping_report(data, asc=a, desc=d)
                for model in ("must", "strict"):
                    problems = required_clean(rep, model)
                    print(f"   {label:9s} {model:6s} {'clean at 11/14/20 px' if not problems else '; '.join(problems)}")
    return 0
