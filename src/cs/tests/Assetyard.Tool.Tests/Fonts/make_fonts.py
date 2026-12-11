# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

import sys
from pathlib import Path

from fontTools.cffLib import SubrsIndex
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.misc.psCharStrings import T2CharString
from fontTools.pens.t2CharStringPen import T2CharStringPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib.tables._g_l_y_f import Glyph, GlyphComponent

USE_MY_METRICS = 0x0200
SCALED_COMPONENT_OFFSET = 0x0800

GLYPHS = [
    ".notdef", "space", "A", "B", "C", "f", "i", "l", "ring", "Aring", "dotcomb", "Bdot",
    "f_i", "A.alt", "ringcomb", "l.alt", "C.end", "C_C", "B.ss01", "f_l", "H", "x", "Aacute",
]

CHARACTERS = {
    0x20: "space", 0x41: "A", 0x42: "B", 0x43: "C", 0x66: "f", 0x69: "i", 0x6C: "l",
    0xC5: "Aring", 0x2DA: "ring", 0x307: "dotcomb", 0x1E02: "Bdot", 0xFB02: "f_l", 0x48: "H", 0x78: "x",
    0xC1: "Aacute",
}

ADVANCES = {
    ".notdef": 500, "space": 250, "A": 600, "B": 580, "C": 560, "f": 320, "i": 260, "l": 260, "ring": 300,
    "Aring": 600, "dotcomb": 0, "Bdot": 580, "f_i": 560, "A.alt": 600, "ringcomb": 0, "l.alt": 280,
    "C.end": 600, "C_C": 1100, "B.ss01": 580, "f_l": 560, "H": 600, "x": 500, "Aacute": 600,
}

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem latn TRK;

lookup L_ALT useExtension {
    sub l by l.alt;
} L_ALT;

lookup CONTEXTUAL {
    sub B A' by A.alt;
} CONTEXTUAL;

lookup REVERSE {
    rsub C' space by C.end;
} REVERSE;

feature ccmp {
    sub Aring by A ringcomb;
} ccmp;

feature liga {
    sub f i by f_i;
    sub f l by f_l;
} liga;

feature calt {
    lookup CONTEXTUAL;
    lookup REVERSE;
} calt;

feature locl {
    script latn;
    language TRK exclude_dflt;
    lookup L_ALT;
} locl;

feature dlig {
    sub C C by C_C;
} dlig;

feature ss01 {
    sub B by B.ss01;
} ss01;
"""


def box(pen, left, bottom, right, top):
    pen.moveTo((left, bottom))
    pen.lineTo((left, top))
    pen.lineTo((right, top))
    pen.lineTo((right, bottom))
    pen.closePath()


def bowl(pen, left, bottom, right, top, is_cubic):
    middle = (bottom + top) / 2
    pen.moveTo((left, bottom))
    pen.lineTo((left, top))
    if is_cubic:
        pen.curveTo((right + 40, top), (right + 40, middle), (left + 40, middle))
        pen.curveTo((right + 60, middle), (right + 60, bottom), (left, bottom))
    else:
        pen.qCurveTo((right + 40, top), (left + 40, middle))
        pen.qCurveTo((right + 60, bottom), (left, bottom))
    pen.closePath()


def polygon(pen, points):
    pen.moveTo(points[0])
    for point in points[1:]:
        pen.lineTo(point)
    pen.closePath()


def draw(name, pen, is_cubic):
    if name in (".notdef", "B.ss01"):
        box(pen, 50, 0, 450, 700)
    elif name in ("A", "A.alt", "Aacute"):
        pen.moveTo((20, 0))
        pen.lineTo((300, 710))
        pen.lineTo((580, 0))
        pen.closePath()
        if name == "Aacute":
            polygon(pen, [(260, 760), (360, 900), (440, 900), (320, 760)])
    elif name in ("B", "Bdot"):
        bowl(pen, 70, 0, 420, 700, is_cubic)
        if name == "Bdot":
            box(pen, 230, 780, 330, 880)
    elif name in ("C", "C.end", "C_C"):
        right = 1000 if name == "C_C" else 520
        pen.moveTo((520, 120))
        if is_cubic:
            pen.curveTo((300, -60), (30, 80), (40, 360))
            pen.curveTo((50, 640), (300, 770), (right, 600))
        else:
            pen.qCurveTo((280, -70), (35, 360))
            pen.qCurveTo((290, 790), (right, 600))
        pen.closePath()
    elif name == "f":
        box(pen, 60, 0, 140, 700)
        box(pen, 60, 640, 300, 720)
    elif name == "i":
        box(pen, 90, 0, 170, 500)
        box(pen, 90, 600, 170, 680)
    elif name in ("l", "l.alt"):
        box(pen, 90, -10 if name == "l" else -120, 170, 730)
    elif name in ("ring", "ringcomb"):
        box(pen, 80, 560, 220, 700)
    elif name == "dotcomb":
        box(pen, -160, 560, -90, 630)
    elif name in ("f_i", "f_l"):
        box(pen, 60, 0, 140, 700)
        box(pen, 60, 640, 520, 720)
        box(pen, 380, 0, 460, 500 if name == "f_i" else 640)
    elif name == "H":
        polygon(pen, [
            (60, 0), (60, 700), (140, 700), (140, 400), (460, 400), (460, 700),
            (540, 700), (540, 0), (460, 0), (460, 320), (140, 320), (140, 0),
        ])
    elif name == "x":
        polygon(pen, [
            (20, 0), (200, 250), (20, 500), (120, 500), (250, 320), (380, 500),
            (480, 500), (300, 250), (480, 0), (380, 0), (250, 180), (120, 0),
        ])


def make_composites(glyphs):
    a = GlyphComponent()
    a.glyphName = "A"
    a.x, a.y = 0, 0
    a.flags = USE_MY_METRICS
    ring = GlyphComponent()
    ring.glyphName = "ring"
    ring.x, ring.y = 100, 400
    ring.transform = [[0.75, 0], [0, 0.75]]
    ring.flags = SCALED_COMPONENT_OFFSET
    aring = Glyph()
    aring.numberOfContours = -1
    aring.components = [a, ring]
    glyphs["Aring"] = aring

    b = GlyphComponent()
    b.glyphName = "B"
    b.x, b.y = 0, 0
    b.flags = 0
    dot = GlyphComponent()
    dot.glyphName = "dotcomb"
    dot.firstPt, dot.secondPt = 1, 0
    dot.transform = [[1, 0], [0.25, 1]]
    dot.flags = 0
    bdot = Glyph()
    bdot.numberOfContours = -1
    bdot.components = [b, dot]
    glyphs["Bdot"] = bdot


def charstring(program):
    return T2CharString(program=program)


def make_charstrings():
    charstrings = {}
    for name in GLYPHS:
        pen = T2CharStringPen(None, None)
        draw(name, pen, is_cubic=True)
        charstrings[name] = pen.getCharString()
    charstrings["space"] = charstring(["endchar"])
    charstrings["A"] = charstring([20, "hmoveto", 280, 710, 280, -710, "rlineto", -560, "hlineto", "endchar"])
    charstrings["B"] = charstring([
        0, 80, 620, 80, "hstemhm", 70, 80, "vstemhm", "hintmask", b"\xc0",
        70, 0, "rmoveto", 700, "vlineto", 300, 60, -60, -290, "hvcurveto",
        "hintmask", b"\x20", -290, -60, -60, -300, 0, "vhcurveto", "endchar",
    ])
    charstrings["C"] = charstring([
        520, 120, "rmoveto", -50, -70, -100, -50, -100, 0, -100, 0, -100, 50, -50, 70, 50, "flex",
        -10, 240, 100, 240, 220, 0, "rrcurveto", "endchar",
    ])
    charstrings["f"] = charstring([
        60, 0, "rmoveto", 640, "vlineto", 20, 40, 30, 40, 40, 40, 20, "hflex",
        80, "vlineto", -220, "hlineto", -720, "vlineto", "endchar",
    ])
    charstrings["i"] = charstring([
        90, 0, "rmoveto", 500, "vlineto", 10, 10, 20, 10, 10, 10, 20, -10, 10, "hflex1",
        -500, "vlineto", -107, "callgsubr", "endchar",
    ])
    charstrings["l"] = charstring([
        -107, "callsubr", 20, 10, 20, 0, 20, 0, 20, 0, 20, -10, 0, "flex1",
        10, -300, -10, -200, 0, -230, -100, 0, "rcurveline", "endchar",
    ])
    charstrings["ring"] = charstring([
        300, 80, 560, "rmoveto", 140, 0, 0, 60, -20, 60, -60, 20, "rlinecurve", -60, "hlineto", "endchar",
    ])
    charstrings["dotcomb"] = charstring([-160, 560.5, "rmoveto", 70, 70.25, -70, "hlineto", "endchar"])
    charstrings["Bdot"] = charstring([
        70, 0, "rmoveto", 700, "vlineto", 300, 60, -60, -290, "hvcurveto", -290, -60, -60, -300, "vhcurveto",
        160, 780, "rmoveto", 5, 20, 30, 20, 30, "hhcurveto", 10, 20, 20, 30, 40, "vvcurveto", -100, "hlineto",
        "endchar",
    ])
    charstrings["Aring"] = charstring([600, 0, 160, 65, 202, "endchar"])
    return charstrings


def finish(builder, path):
    builder.setupCharacterMap(CHARACTERS)
    builder.setupHorizontalHeader(ascent=800, descent=-200)
    builder.setupNameTable({"familyName": "Substitutions", "styleName": "Regular"})
    builder.setupOS2(
        sTypoAscender=800, sTypoDescender=-200, usWinAscent=900, usWinDescent=200, sCapHeight=700, sxHeight=500,
    )
    builder.setupPost()
    addOpenTypeFeaturesFromString(builder.font, FEATURES)
    builder.updateHead(created=0, modified=0)
    builder.font.recalcTimestamp = False
    builder.save(path)


def make_truetype(path):
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(GLYPHS)
    glyphs = {}
    for name in GLYPHS:
        pen = TTGlyphPen(None)
        draw(name, pen, is_cubic=False)
        glyphs[name] = pen.glyph()
    make_composites(glyphs)
    builder.setupGlyf(glyphs)
    glyf = builder.font["glyf"]
    metrics = {}
    for name in GLYPHS:
        glyph = glyf[name]
        glyph.recalcBounds(glyf)
        metrics[name] = (ADVANCES[name], getattr(glyph, "xMin", 0))
    metrics["C"] = (ADVANCES["C"], metrics["C"][1] + 30)
    builder.setupHorizontalMetrics(metrics)
    finish(builder, path)


def make_cff(path):
    builder = FontBuilder(1000, isTTF=False)
    builder.setupGlyphOrder(GLYPHS)
    builder.setupCFF("Substitutions-Regular", {"FullName": "Substitutions Regular"}, make_charstrings(), {})
    cff = builder.font["CFF "].cff
    top = cff.topDictIndex[0]
    global_subroutine = charstring([-80, 600, "rmoveto", 80, 80, -80, "hlineto", "return"])
    global_subroutine.private = top.Private
    global_subroutine.globalSubrs = cff.GlobalSubrs
    cff.GlobalSubrs.append(global_subroutine)
    local_subroutines = SubrsIndex()
    local_subroutine = charstring([90, -10, "rmoveto", 740, "vlineto", "return"])
    local_subroutine.private = top.Private
    local_subroutine.globalSubrs = cff.GlobalSubrs
    local_subroutines.append(local_subroutine)
    top.Private.Subrs = local_subroutines
    builder.setupHorizontalMetrics({name: (ADVANCES[name], 0) for name in GLYPHS})
    finish(builder, path)


folder = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent
make_truetype(folder / "Substitutions.ttf")
make_cff(folder / "Substitutions.otf")
