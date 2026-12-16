"""Builds library/: copies fonts (with licenses), renders previews, draws cursors and shift lock cursors, writes index.json.

Usage: python build_library.py <font download dir> <library dir>
Fonts are expected as <dir>/<id>/<file>.ttf + OFL.txt or LICENSE.txt (from github.com/google/fonts).
"""
import json, math, shutil, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

src, lib = Path(sys.argv[1]), Path(sys.argv[2])
CARD = (28, 21, 39, 255)

FONTS = [  # id, display name, file, author (copyright holder from the license), license
    ("cherrybombone", "Cherry Bomb One", "CherryBombOne-Regular.ttf", "The Cherry Bomb Project Authors", "OFL-1.1"),
    ("sniglet", "Sniglet", "Sniglet-ExtraBold.ttf", "Haley Fiege, Brenda Gallo, Pablo Impallari", "OFL-1.1"),
    ("chewy", "Chewy", "Chewy-Regular.ttf", "Sideshow", "Apache-2.0"),
    ("lilitaone", "Lilita One", "LilitaOne-Regular.ttf", "Juan Montoreano", "OFL-1.1"),
    ("fuzzybubbles", "Fuzzy Bubbles", "FuzzyBubbles-Bold.ttf", "The Fuzzy Bubbles Project Authors", "OFL-1.1"),
    ("varelaround", "Varela Round", "VarelaRound-Regular.ttf", "The Varela Round Project Authors", "OFL-1.1"),
    ("itim", "Itim", "Itim-Regular.ttf", "Cadson Demak", "OFL-1.1"),
    ("delius", "Delius", "Delius-Regular.ttf", "Natalia Raices", "OFL-1.1"),
    ("patrickhand", "Patrick Hand", "PatrickHand-Regular.ttf", "Patrick Wagesreiter", "OFL-1.1"),
    ("poppins", "Poppins", "Poppins-SemiBold.ttf", "The Poppins Project Authors", "OFL-1.1"),
    ("bangers", "Bangers", "Bangers-Regular.ttf", "The Bangers Project Authors", "OFL-1.1"),
    ("pressstart2p", "Press Start 2P", "PressStart2P-Regular.ttf", "The Press Start 2P Project Authors", "OFL-1.1"),
    ("vt323", "VT323", "VT323-Regular.ttf", "The VT323 Project Authors", "OFL-1.1"),
    ("bebasneue", "Bebas Neue", "BebasNeue-Regular.ttf", "Dharma Type", "OFL-1.1"),
    ("comicneue", "Comic Neue", "ComicNeue-Bold.ttf", "The Comic Neue Project Authors", "OFL-1.1"),
    ("russoone", "Russo One", "RussoOne-Regular.ttf", "Jovanny Lemonad", "OFL-1.1"),
    ("righteous", "Righteous", "Righteous-Regular.ttf", "Astigmatic", "OFL-1.1"),
    ("audiowide", "Audiowide", "Audiowide-Regular.ttf", "Astigmatic", "OFL-1.1"),
    ("silkscreen", "Silkscreen", "Silkscreen-Regular.ttf", "The Silkscreen Project Authors", "OFL-1.1"),
]

def rounded_card(w, h):
    im = Image.new("RGBA", (w, h))
    ImageDraw.Draw(im).rounded_rectangle((0, 0, w - 1, h - 1), 14, fill=CARD)
    return im

def font_preview(ttf, out):
    w, h = 320, 120
    im = rounded_card(w, h)
    d = ImageDraw.Draw(im)
    text = "Ryven 123"
    size = 64
    while size > 10:  # largest size that fits with padding
        f = ImageFont.truetype(str(ttf), size)
        l, t, r, b = d.textbbox((0, 0), text, font=f)
        if r - l <= w - 40 and b - t <= h - 36:
            break
        size -= 2
    d.text(((w - (r - l)) / 2 - l, (h - (b - t)) / 2 - t), text, font=f, fill=(255, 255, 255, 255))
    im.save(out)

# arrow outline, tip at (0,0); units are pixels at 64px cursor scale
ARROW = [(0, 0), (0, 21), (5, 16.5), (8.5, 24.5), (12, 23), (8.6, 15.2), (15, 15)]
SS = 8  # supersample

def heart_points(cx, cy, r):
    pts = []
    for i in range(120):
        t = 2 * math.pi * i / 120
        x = 16 * math.sin(t) ** 3
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
        pts.append((cx + x / 16 * r, cy + (y - 2.5) / 16 * r))
    return pts

def star_points(cx, cy, r, inner=0.48):
    return [(cx + math.sin(math.pi * i / 5) * (r if i % 2 == 0 else r * inner),
             cy - math.cos(math.pi * i / 5) * (r if i % 2 == 0 else r * inner)) for i in range(10)]

def outlined(d, pts, fill, line, lw):
    d.polygon(pts, fill=fill)
    d.line(pts + [pts[0]], fill=line, width=lw, joint="curve")
    for x, y in pts:  # round the corners of the stroke
        d.ellipse((x - lw / 2, y - lw / 2, x + lw / 2, y + lw / 2), fill=line)
    d.polygon(pts, fill=fill)  # keep the stroke on the outside half

def ellipse(d, box, fill, line, lw):
    x0, y0, x1, y1 = box
    d.ellipse((x0 - lw, y0 - lw, x1 + lw, y1 + lw), fill=line)
    d.ellipse(box, fill=fill)

def draw_shape(im, kind, c, r, fill, line, extra=None):
    """Draws one shape centred on (c, c) with half-size r, in supersampled pixels."""
    d = ImageDraw.Draw(im)
    lw = max(2, int(r * 0.2))
    if kind == "heart":
        outlined(d, heart_points(c, c, r), fill, line, lw)
    elif kind == "star":
        outlined(d, star_points(c, c + r * 0.08, r), fill, line, lw)
    elif kind == "dot":
        ellipse(d, (c - r * .45, c - r * .45, c + r * .45, c + r * .45), fill, line, lw)
    elif kind == "ring":
        d.ellipse((c - r, c - r, c + r, c + r), outline=line, width=int(lw * 2.4))
        d.ellipse((c - r + lw * .7, c - r + lw * .7, c + r - lw * .7, c + r - lw * .7), outline=fill, width=lw)
        if extra == "dot":
            ellipse(d, (c - r * .2, c - r * .2, c + r * .2, c + r * .2), fill, line, max(1, lw // 2))
    elif kind == "cross":
        gap, arm, t = r * .3, r * .7, r * .16
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            seg = (c + dx * gap, c + dy * gap, c + dx * (gap + arm), c + dy * (gap + arm))
            d.line(seg, fill=line, width=int(t + lw * 1.4))
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            seg = (c + dx * gap, c + dy * gap, c + dx * (gap + arm), c + dy * (gap + arm))
            d.line(seg, fill=fill, width=int(t))
        d.ellipse((c - t, c - t, c + t, c + t), fill=fill)
    elif kind == "paw":
        ellipse(d, (c - r * .55, c - r * .05, c + r * .55, c + r * .8), fill, line, lw)
        for ox, oy in ((-.72, -.3), (-.27, -.72), (.27, -.72), (.72, -.3)):
            rr = r * .25
            ellipse(d, (c + ox * r - rr, c + oy * r - rr * 1.15, c + ox * r + rr, c + oy * r + rr * 1.15), fill, line, lw)
    elif kind == "kitty":
        ear = r * .55
        for sx in (-1, 1):
            outlined(d, [(c + sx * r * .95, c - r * .95), (c + sx * r * .25, c - r * .5), (c + sx * r * .9, c - r * .05)], fill, line, lw)
        ellipse(d, (c - r * .95, c - r * .7, c + r * .95, c + r * .8), fill, line, lw)
        eye = extra or (40, 20, 50, 255)
        for sx in (-1, 1):
            d.ellipse((c + sx * r * .38 - r * .13, c - r * .05 - r * .16, c + sx * r * .38 + r * .13, c - r * .05 + r * .16), fill=eye)
        d.polygon([(c - r * .12, c + r * .22), (c + r * .12, c + r * .22), (c, c + r * .36)], fill=(255, 120, 160, 255))
        for sx in (-1, 1):  # blush
            d.ellipse((c + sx * r * .62 - r * .13, c + r * .2 - r * .07, c + sx * r * .62 + r * .13, c + r * .2 + r * .07), fill=(255, 150, 190, 200))

def draw_arrow(im, c, unit, fill, line, gradient=None, heart=None):
    d = ImageDraw.Draw(im)
    pts = [(c + x * unit, c + y * unit) for x, y in ARROW]
    d.polygon(pts, fill=line)
    d.line(pts + [pts[0]], fill=line, width=int(2.4 * unit), joint="curve")
    inner = [(c + x * unit * 0.86 + 1.1 * unit, c + y * unit * 0.86 + 2.4 * unit) for x, y in ARROW]
    if gradient:  # top-to-bottom bands of colour inside the arrow
        mask = Image.new("L", im.size)
        ImageDraw.Draw(mask).polygon(inner, fill=255)
        grad = Image.new("RGBA", im.size)
        gd = ImageDraw.Draw(grad)
        y0, y1 = c, c + 24 * unit
        for y in range(int(y0), int(y1) + 1):
            f = (y - y0) / (y1 - y0) * (len(gradient) - 1)
            i = min(int(f), len(gradient) - 2)
            a, b = gradient[i], gradient[i + 1]
            t = f - i
            gd.line((0, y, im.width, y), fill=tuple(int(a[k] + (b[k] - a[k]) * t) for k in range(3)) + (255,))
        im.paste(grad, (0, 0), mask)
    else:
        d.polygon(inner, fill=fill)
    if heart:  # a little heart tucked by the tail
        outlined(d, heart_points(c + 17 * unit, c + 22 * unit, 5.5 * unit), heart, line, max(2, int(1.3 * unit)))

def dim(colour):
    return tuple(int(v * 0.6) for v in colour[:3]) + tuple(colour[3:])

def draw_cursor(style, far, size=64):
    im = Image.new("RGBA", (size * SS, size * SS))
    c = size * SS // 2  # hotspot is the image centre, like Roblox's own cursors
    fill, line = style["fill"], style["line"]
    if far:  # the 'far' cursor is a dimmer copy, matching Roblox's defaults
        fill = dim(fill)
    kind = style.get("kind", "arrow")
    if kind == "arrow":
        grad = [dim(g) if far else g for g in style["gradient"]] if "gradient" in style else None
        draw_arrow(im, c, SS * size / 64, fill, line, grad, style.get("heart"))
    else:
        draw_shape(im, kind, c, style.get("r", 11) * SS * size / 64, fill, line, style.get("extra"))
    return im.resize((size, size), Image.LANCZOS)

WHITE, INK, PLUM = (255, 255, 255, 255), (17, 17, 17, 255), (60, 28, 84, 255)
CURSORS = [  # id, name, style
    ("ryven", "Ryven Purple", {"fill": (123, 31, 230, 255), "line": WHITE}),
    ("classic-white", "Classic White", {"fill": WHITE, "line": INK}),
    ("midnight", "Midnight", {"fill": (20, 18, 26, 255), "line": WHITE}),
    ("neon", "Neon Green", {"fill": (57, 255, 20, 255), "line": (10, 30, 10, 255)}),
    ("sakura", "Sakura", {"fill": (255, 111, 181, 255), "line": WHITE}),
    ("rainbow", "Rainbow", {"fill": WHITE, "line": WHITE, "gradient": [(255, 80, 80), (255, 190, 60), (90, 220, 110), (70, 160, 255), (170, 90, 255)]}),
    ("bubblegum", "Bubblegum", {"fill": (255, 176, 218, 255), "line": PLUM}),
    ("lavender", "Lavender", {"fill": (204, 180, 255, 255), "line": PLUM}),
    ("mint", "Mint", {"fill": (160, 238, 205, 255), "line": (22, 72, 60, 255)}),
    ("sky", "Sky", {"fill": (160, 212, 255, 255), "line": (20, 44, 90, 255)}),
    ("love-arrow", "Love Arrow", {"fill": (255, 140, 190, 255), "line": WHITE, "heart": (240, 40, 90, 255)}),
    ("ocean", "Ocean", {"fill": (0, 140, 255, 255), "line": WHITE}),
    ("sunset", "Sunset", {"fill": (255, 120, 40, 255), "line": WHITE}),
    ("gold", "Gold", {"fill": (255, 200, 40, 255), "line": (60, 40, 0, 255)}),
    ("crimson", "Crimson", {"fill": (225, 30, 60, 255), "line": WHITE}),
    ("heart", "Heart", {"kind": "heart", "fill": (255, 92, 150, 255), "line": WHITE, "r": 10}),
    ("star", "Star", {"kind": "star", "fill": (255, 214, 60, 255), "line": (90, 60, 0, 255), "r": 11}),
    ("kitty", "Kitty", {"kind": "kitty", "fill": (255, 222, 236, 255), "line": PLUM, "r": 10}),
    ("black-cat", "Black Cat", {"kind": "kitty", "fill": (34, 30, 44, 255), "line": WHITE, "r": 10, "extra": (255, 214, 60, 255)}),
    ("paw", "Paw", {"kind": "paw", "fill": (255, 190, 214, 255), "line": PLUM, "r": 10}),
    ("dot", "Dot", {"kind": "dot", "fill": WHITE, "line": (17, 17, 17, 230), "r": 10}),
    ("crosshair", "Crosshair", {"kind": "cross", "fill": WHITE, "line": (17, 17, 17, 230), "r": 12.5}),
]

# Roblox draws MouseLockedCursor.png in the middle of the screen while shift lock is on; its own is 32x32
SHIFTLOCK = [  # id, name, style
    ("classic", "Classic Ring", {"kind": "ring", "fill": WHITE, "line": (17, 17, 17, 200), "r": 10}),
    ("ryven", "Ryven Purple", {"kind": "ring", "fill": (160, 90, 255, 255), "line": (30, 10, 60, 220), "r": 10, "extra": "dot"}),
    ("dot", "Dot", {"kind": "dot", "fill": WHITE, "line": (17, 17, 17, 220), "r": 7}),
    ("crosshair", "Crosshair", {"kind": "cross", "fill": WHITE, "line": (17, 17, 17, 220), "r": 12}),
    ("neon", "Neon Cross", {"kind": "cross", "fill": (57, 255, 20, 255), "line": (10, 30, 10, 220), "r": 12}),
    ("heart", "Heart", {"kind": "heart", "fill": (255, 92, 150, 255), "line": WHITE, "r": 11}),
    ("star", "Star", {"kind": "star", "fill": (255, 214, 60, 255), "line": (90, 60, 0, 255), "r": 12}),
    ("kitty", "Kitty", {"kind": "kitty", "fill": (255, 222, 236, 255), "line": PLUM, "r": 11}),
    ("paw", "Paw", {"kind": "paw", "fill": (255, 190, 214, 255), "line": PLUM, "r": 11}),
]

def cursor_preview(img, scale):
    card = rounded_card(160, 120)
    shape = img.crop(img.getbbox())  # centre the visible shape, not the hotspot
    big = shape.resize((shape.width * scale, shape.height * scale), Image.LANCZOS)
    card.alpha_composite(big, (80 - big.width // 2, 60 - big.height // 2))
    return card

# launcher themes come from build_themes.py, so keep them
old = lib / "index.json"
prev = json.loads(old.read_text(encoding="utf-8")) if old.exists() else {}
index = {"version": 1, "fonts": [], "cursors": [], "shiftlock": [], "themes": prev.get("themes", [])}

for fid, name, file, author, license in FONTS:
    out = lib / "fonts" / fid
    out.mkdir(parents=True, exist_ok=True)
    data = (src / fid / file).read_bytes()
    assert data[:4] in (b"\x00\x01\x00\x00", b"OTTO", b"true"), f"{file} is not a font"
    (out / file).write_bytes(data)
    license_file = "LICENSE.txt" if license == "Apache-2.0" else "OFL.txt"
    shutil.copyfile(src / fid / license_file, out / license_file)
    font_preview(out / file, out / "preview.png")
    index["fonts"].append({"id": fid, "name": name, "author": author, "license": license,
                           "file": f"fonts/{fid}/{file}", "preview": f"fonts/{fid}/preview.png"})

for cid, name, style in CURSORS:
    out = lib / "cursors" / cid
    out.mkdir(parents=True, exist_ok=True)
    near, far = draw_cursor(style, False), draw_cursor(style, True)
    near.save(out / "ArrowCursor.png"); far.save(out / "ArrowFarCursor.png")
    cursor_preview(near, 2).save(out / "preview.png")
    assert near.getpixel((32, 32))[3] > 0, f"{cid}: hotspot pixel must be visible"
    index["cursors"].append({"id": cid, "name": name, "author": "Soax Labs",
                             "preview": f"cursors/{cid}/preview.png",
                             "files": {"ArrowCursor.png": f"cursors/{cid}/ArrowCursor.png",
                                       "ArrowFarCursor.png": f"cursors/{cid}/ArrowFarCursor.png"}})

for sid, name, style in SHIFTLOCK:
    out = lib / "shiftlock" / sid
    out.mkdir(parents=True, exist_ok=True)
    img = draw_cursor(style, False, 32)
    img.save(out / "MouseLockedCursor.png")
    cursor_preview(img, 3).save(out / "preview.png")
    index["shiftlock"].append({"id": sid, "name": name, "author": "Soax Labs",
                               "preview": f"shiftlock/{sid}/preview.png",
                               "files": {"MouseLockedCursor.png": f"shiftlock/{sid}/MouseLockedCursor.png"}})

(lib / "index.json").write_text(json.dumps(index, indent=2) + "\n", encoding="utf-8")
print(len(index["fonts"]), "fonts,", len(index["cursors"]), "cursors,", len(index["shiftlock"]), "shift lock cursors")
