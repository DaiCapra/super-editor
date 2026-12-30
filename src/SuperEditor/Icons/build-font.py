"""
Makes icons.ttf, the few Lucide icons the editor uses, out of Lucide's own font. Run it again after changing ICONS:

    curl -L -o lucide.ttf https://unpkg.com/lucide-static@1.96.0/font/lucide.ttf
    uv run --with fonttools src/SuperEditor/Icons/build-font.py lucide.ttf
"""
import sys
from pathlib import Path

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.areaPen import AreaPen
from fontTools.pens.recordingPen import DecomposingRecordingPen, RecordingPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

# In the order of EditorIcon: the first is the letter A, the next B, and so on. A filled icon has only its outer outlines.
ICONS = [
    ("settings", False),
    ("play", True),
    ("square", True),
    ("pause", True),
    ("step-forward", True),
    ("circle-dot", False),
    ("circle", True),
    ("focus", False),
    ("globe", False),
    ("contrast", False),
    ("grid-3-x-3", False),
    ("grid-2-x-2-check", False),
    ("magnet", False),
    ("box", False),
    ("move-3-d", False),
    ("clapperboard", False),
    ("move", False),
    ("rotate-3-d", False),
    ("scaling", False),
    ("volume-2", False),
    ("volume-x", False),
    ("component", False),
]


def contours(glyphs, name):
    pen = DecomposingRecordingPen(glyphs)
    glyphs[name].draw(pen)
    found = []
    for step in pen.value:
        if step[0] == "moveTo" or not found:
            found.append([])
        found[-1].append(step)
    return found


def area(contour):
    pen = AreaPen()
    replay(contour, pen)
    return pen.value


def replay(contour, pen):
    recording = RecordingPen()
    recording.value = contour
    recording.replay(pen)


def narrowed(contour, middle):
    """A bar of the pause icon without the seventh of it nearest the middle, as the gap between the two is a blur when small."""
    xs = [x for _, points in contour for x, _ in points]
    edge = min(xs) if max(xs) < middle else max(xs)
    return [(kind, tuple((round(edge + (x - edge) * 6 / 7), y) for x, y in points)) for kind, points in contour]


source = TTFont(sys.argv[1])
glyphs = source.getGlyphSet()
em = source["head"].unitsPerEm
ascent, descent = source["hhea"].ascent, source["hhea"].descent
assert ascent - descent == em, "the box an icon is drawn in isn't as tall as the font"

order = [".notdef"]
drawn = {".notdef": TTGlyphPen(None).glyph()}
letters = {}
for index, (name, filled) in enumerate(ICONS):
    outlines = contours(glyphs, name)
    if filled:
        # The outer outlines turn the same way as the biggest, and the holes in them the other way.
        outer = max((area(outline) for outline in outlines), key=abs)
        outlines = [outline for outline in outlines if area(outline) * outer > 0]
    if name == "pause":
        outlines = [narrowed(outline, em / 2) for outline in outlines]
    pen = TTGlyphPen(None)
    for outline in outlines:
        replay(outline, pen)
    own = name + (".filled" if filled else "")
    order.append(own)
    drawn[own] = pen.glyph()
    letters[ord("A") + index] = own

font = FontBuilder(em, isTTF=True)
font.setupGlyphOrder(order)
font.setupCharacterMap(letters)
font.setupGlyf(drawn)
font.setupHorizontalMetrics({name: (em, drawn[name].xMin if hasattr(drawn[name], "xMin") else 0) for name in order})
font.setupHorizontalHeader(ascent=ascent, descent=descent)
font.setupNameTable({"familyName": "Super Editor Icons", "styleName": "Regular", "copyright": "Lucide Icons and Contributors, ISC License"})
font.setupOS2(sTypoAscender=ascent, sTypoDescender=descent)
font.setupPost()
font.save(Path(__file__).with_name("icons.ttf"))
