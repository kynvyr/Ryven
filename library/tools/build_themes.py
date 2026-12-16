"""Builds the Library's launcher colour themes: a preview image each, plus their entries in index.json.
Run from the repo root: python library/tools/build_themes.py"""
import json
from pathlib import Path
from PIL import Image, ImageDraw

lib = Path(__file__).resolve().parent.parent

# id, name, accent, accentLight, accentText, background, sidebarTop, sidebarMid, sidebarBottom, footer, divider, chip, chipBorder
THEMES = [
    ("midnight", "Midnight Blue", "#2F6BFF", "#5A8BFF", "#A9C3FF", "#0B0E16", "#13235A", "#0F1424", "#0C1019", "#0F1320", "#1F2840", "#141B2C", "#26324F"),
    ("crimson",  "Crimson",       "#E0233C", "#F0506A", "#FFA3B0", "#140A0C", "#4A0F1A", "#1E0E12", "#160B0E", "#1A0E11", "#36191F", "#22121A", "#40202A"),
    ("emerald",  "Emerald",       "#16A766", "#3CC985", "#8FE8BE", "#08120D", "#0D3B26", "#0E1A14", "#0A140F", "#0D1712", "#1A2E24", "#11211A", "#1F3B2D"),
    ("sunset",   "Sunset",        "#F26B1D", "#FF8C47", "#FFC29A", "#140D08", "#4D2210", "#1F140D", "#170F0A", "#1A120C", "#34241A", "#221811", "#40291B"),
    ("rose",     "Rose",          "#E5398D", "#F062A8", "#FFB0D5", "#140A10", "#4A1032", "#1E0E18", "#160B12", "#1A0E15", "#361A2A", "#22121C", "#40203A"),
    ("graphite", "Graphite",      "#8A93A6", "#A9B1C2", "#DCE1EA", "#0E0F11", "#262A31", "#16181C", "#111215", "#141518", "#25282E", "#1A1C21", "#2E3239"),
]
KEYS = ["accent", "accentLight", "accentText", "background", "sidebarTop", "sidebarMid", "sidebarBottom", "footer", "divider", "chip", "chipBorder"]

def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))

def preview(c, path):
    w, h = 160, 120
    im = Image.new("RGB", (w, h), rgb(c["background"]))
    px = im.load()
    top, mid, bot = rgb(c["sidebarTop"]), rgb(c["sidebarMid"]), rgb(c["sidebarBottom"])
    # sidebar gradient on the left 70px, like the launch window
    for y in range(h):
        t = y / (h - 1)
        a, b, f = (top, mid, t / .55) if t < .55 else (mid, bot, (t - .55) / .45)
        col = tuple(round(a[i] + (b[i] - a[i]) * f) for i in range(3))
        for x in range(70):
            px[x, y] = col
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((10, 14, 52, 20), 3, fill=rgb(c["accentText"]))          # wordmark
    for i, y in enumerate((34, 62)):                                              # launch cards
        d.rounded_rectangle((8, y, 62, y + 22), 5, fill=rgb(c["chip"]), outline=rgb(c["chipBorder"]))
        d.rounded_rectangle((40, y + 7, 56, y + 15), 3, fill=rgb(c["accent"]))
    d.line((70, 0, 70, h), fill=rgb(c["divider"]))
    for i in range(3):                                                            # news cards
        y = 14 + i * 34
        d.rounded_rectangle((80, y, 150, y + 26), 5, fill=rgb(c["chip"]), outline=rgb(c["chipBorder"]))
        d.rounded_rectangle((86, y + 6, 126, y + 10), 2, fill=rgb(c["accentLight"]))
    d.rectangle((0, h - 12, w, h), fill=rgb(c["footer"]))
    im.save(path)

index = json.loads((lib / "index.json").read_text(encoding="utf-8"))
index["themes"] = []
for t in THEMES:
    tid, name, colors = t[0], t[1], dict(zip(KEYS, t[2:]))
    folder = lib / "themes" / tid
    folder.mkdir(parents=True, exist_ok=True)
    preview(colors, folder / "preview.png")
    index["themes"].append({"id": tid, "name": name, "author": "Soax Labs", "preview": f"themes/{tid}/preview.png", "colors": colors})
(lib / "index.json").write_text(json.dumps(index, indent=2) + "\n", encoding="utf-8")
print(len(index["themes"]), "themes")
