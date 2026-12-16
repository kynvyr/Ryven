"""Builds the Library's skyboxes: six Roblox sky faces each (sky512_*.tex), a preview, and their entries in index.json.
Run from the repo root: python library/tools/build_skyboxes.py [id ...]

Every sky is drawn from a function of view direction, so the faces always meet without seams.
Roblox's sky faces are DXT1 DDS files, 1024x1024 with 11 mip levels, whatever the "512" in their name says.
"""
import io, json, struct, sys
from pathlib import Path
import numpy as np
from PIL import Image

lib = Path(__file__).resolve().parent.parent
SIZE = 1024
FACES = ["bk", "dn", "ft", "lf", "rt", "up"]

# --- face layout -------------------------------------------------------------
# Side faces run bk -> rt -> ft -> lf when turning right, each one's right edge meeting the next one's left edge.
# The up/down bases were worked out from Roblox's default sky by matching which face edges join up.
def side(k):
    t = k * np.pi / 2
    return np.array([np.sin(t), 0, np.cos(t)]), np.array([np.cos(t), 0, -np.sin(t)]), np.array([0, -1.0, 0])

BASES = {  # face: (forward, right, down) in image space
    "bk": side(0), "rt": side(1), "ft": side(2), "lf": side(3),
    "up": (np.array([0, 1.0, 0]), np.array([0, 0, -1.0]), np.array([1.0, 0, 0])),
    "dn": (np.array([0, -1.0, 0]), np.array([0, 0, -1.0]), np.array([-1.0, 0, 0])),
}

# edges of Roblox's default sky that meet; True means one runs backwards against the other
SEAMS = [("bkR", "rtL", False), ("rtR", "ftL", False), ("ftR", "lfL", False), ("lfR", "bkL", False),
         ("ftT", "upR", True), ("bkT", "upL", False), ("lfT", "upT", True), ("rtT", "upB", False),
         ("bkB", "dnL", True), ("rtB", "dnT", False), ("lfB", "dnB", True), ("ftB", "dnR", False)]

def directions(face, n):
    f, r, d = BASES[face]
    c = (np.arange(n) + 0.5) / n * 2 - 1
    u, v = np.meshgrid(c, c)
    p = f + u[..., None] * r + v[..., None] * d
    return p / np.linalg.norm(p, axis=-1, keepdims=True)

def check_layout():
    """Edge pixels of faces that meet must look in the same direction"""
    n = 64
    edge = {}
    for face in FACES:
        p = directions(face, n)
        edge.update({face + "T": p[0], face + "B": p[-1], face + "L": p[:, 0], face + "R": p[:, -1]})
    for a, b, rev in SEAMS:
        eb = edge[b][::-1] if rev else edge[b]
        assert np.abs(edge[a] - eb).max() < 2.5 / n, f"{a} and {b} don't meet"

# --- noise -------------------------------------------------------------------
def hash3(ix, iy, iz, seed):
    h = (ix.astype(np.int64) * 73856093) ^ (iy.astype(np.int64) * 19349663) ^ (iz.astype(np.int64) * 83492791) ^ (seed * 2654435761)
    h = h.astype(np.uint64)
    h ^= h >> np.uint64(33); h *= np.uint64(0xff51afd7ed558ccd)
    h ^= h >> np.uint64(33); h *= np.uint64(0xc4ceb9fe1a85ec53)
    h ^= h >> np.uint64(33)
    return (h >> np.uint64(11)).astype(np.float64) / float(1 << 53)

def noise(p, seed):
    i = np.floor(p); f = p - i; u = f * f * (3 - 2 * f)
    ix, iy, iz = i[..., 0], i[..., 1], i[..., 2]
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[..., 0] if dx else 1 - u[..., 0]) * (u[..., 1] if dy else 1 - u[..., 1]) * (u[..., 2] if dz else 1 - u[..., 2])
                out = out + w * hash3(ix + dx, iy + dy, iz + dz, seed)
    return out

def fbm(p, seed, octaves=5):
    total, amp, norm = 0, 0.5, 0
    for o in range(octaves):
        total = total + amp * noise(p, seed + o); norm += amp
        p = p * 2.03; amp *= 0.5
    return total / norm

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

def hexc(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])

def mix(a, b, t): return a + (b - a) * t[..., None]

def gradient(y, stops):
    """stops: [(elevation, '#rrggbb')] from low to high"""
    out = np.broadcast_to(hexc(stops[0][1]), y.shape + (3,)).copy()
    for (y0, c0), (y1, c1) in zip(stops, stops[1:]):
        t = np.clip((y - y0) / (y1 - y0), 0, 1)
        out = np.where((y >= y0)[..., None], mix(hexc(c0), hexc(c1), t), out)
    return out

# --- sky pieces ----------------------------------------------------------------
def stars(d, seed, density, scale=260, size=0.3, bright=1.0):
    p = d * scale
    cell = np.floor(p)
    out = 0
    # neighbouring cells too, so stars near a cell edge aren't cut in half
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                c = cell + np.array([dx, dy, dz])
                exists = hash3(c[..., 0], c[..., 1], c[..., 2], seed) > 1 - density
                centre = c + 0.2 + 0.6 * np.stack([hash3(c[..., 0], c[..., 1], c[..., 2], seed + k) for k in (1, 2, 3)], -1)
                mag = 0.35 + 0.65 * hash3(c[..., 0], c[..., 1], c[..., 2], seed + 4) ** 3
                dist = np.linalg.norm(p - centre, axis=-1)
                out = out + exists * mag * np.exp(-(dist / size) ** 2)
    return np.clip(out * bright, 0, 1.4)

def sun(d, direction, colour, disc=0.035, glow=6.0, strength=1.0):
    s = np.array(direction, float); s /= np.linalg.norm(s)
    cos = d @ s
    disc_t = smooth(np.cos(disc * 1.15), np.cos(disc), cos)
    glow_t = np.exp(-np.arccos(np.clip(cos, -1, 1)) * glow) * 0.6
    return np.clip(disc_t + glow_t, 0, 1) * strength, hexc(colour)

def cloud_layer(d, seed, cover=0.5, scale=1.6, softness=0.18):
    """Flat cloud deck seen from below: thicker overhead, fading into the horizon"""
    y = np.maximum(d[..., 1], 0.04)
    plane = np.stack([d[..., 0] / y, np.zeros_like(y), d[..., 2] / y], -1) * scale
    n = fbm(plane + np.array([0, seed * 0.37, 0]), seed, 6)
    c = smooth(cover, cover + softness, n)
    shade = fbm(plane * 1.7 + 11, seed + 50, 3)
    return c * smooth(0.02, 0.18, d[..., 1]), shade

def below_horizon(d, col, ground):
    t = smooth(0.0, -0.25, d[..., 1])
    return mix(col, hexc(ground), t)

# --- the skies -----------------------------------------------------------------
def pastel_dream(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#F7C6D9"), (0, "#FFD6E7"), (0.25, "#E9C9FF"), (0.6, "#C3B5FF"), (1, "#A8C4FF")])
    c, shade = cloud_layer(d, 3, cover=0.52, scale=1.3)
    cloud = mix(hexc("#FFF2F8"), hexc("#FFC9E0"), shade)
    col = mix(col, cloud, c * 0.95)
    return below_horizon(d, col, "#E7B8CF")

def sunset(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#3A1F3D"), (0, "#FFB36B"), (0.08, "#FF8A6B"), (0.25, "#E2608F"), (0.55, "#7A3F8F"), (1, "#2C1E54")])
    s, sc = sun(d, [0.0, 0.06, -1.0], "#FFE3A3", disc=0.05, glow=5.0)
    col = mix(col, np.broadcast_to(sc, col.shape), s)
    c, shade = cloud_layer(d, 7, cover=0.58, scale=1.1, softness=0.12)
    cloud = mix(hexc("#5A2D5F"), hexc("#FF9F7A"), shade * smooth(-0.2, 1, -d[..., 2]))
    col = mix(col, cloud, c * 0.85)
    return below_horizon(d, col, "#3A1F3D")

def starry_night(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#070A1C"), (0, "#24305E"), (0.3, "#121A3F"), (1, "#060920")])
    # a faint Milky Way along a tilted great circle
    axis = np.array([0.3, 0.55, 0.78]); axis /= np.linalg.norm(axis)
    band = np.exp(-(d @ axis / 0.2) ** 2) * smooth(0.3, 0.8, fbm(d * 4, 21, 5))
    col = col + band[..., None] * hexc("#5A56A8") * 1.1
    st = stars(d, 31, 0.06, bright=1.2) + band * stars(d, 37, 0.16, size=0.22)
    col = mix(col, hexc("#F4F2FF"), np.clip(st, 0, 1) * smooth(-0.02, 0.1, y))
    return below_horizon(d, col, "#070A1C")

def galaxy(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#0D0618"), (0, "#1A0B2E"), (1, "#0B0620")])
    n1 = fbm(d * 2.2, 41, 6)
    n2 = fbm(d * 3.1 + 5, 43, 6)
    neb = smooth(0.45, 0.8, n1)
    col = col + neb[..., None] * mix(hexc("#B03AE0"), hexc("#3A6BFF"), smooth(0.35, 0.7, n2)) * 0.75
    col = col + smooth(0.62, 0.85, n2)[..., None] * hexc("#FF6FB5") * 0.35
    st = stars(d, 47, 0.07) + stars(d, 53, 0.02, size=0.45, bright=1.2)
    col = mix(col, hexc("#FFFFFF"), np.clip(st, 0, 1))
    return np.clip(col, 0, 1)

def cotton_candy(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#F8C8E0"), (0, "#FFD9EC"), (0.2, "#C9E9FF"), (0.6, "#9ED6FF"), (1, "#86C5FF")])
    c, shade = cloud_layer(d, 61, cover=0.5, scale=1.5, softness=0.14)
    cloud = mix(hexc("#FFFFFF"), hexc("#FFB3D6"), shade)
    col = mix(col, cloud, c)
    return below_horizon(d, col, "#F2BCD6")

def aurora(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#03080D"), (0, "#0B2230"), (0.3, "#071624"), (1, "#040917")])
    st = stars(d, 71, 0.05)
    col = mix(col, hexc("#EAF6FF"), np.clip(st, 0, 1) * smooth(0.0, 0.15, y))
    # ribbons: a sharp lower edge along a wavy line, fading upwards, broken into thin vertical rays
    flat = np.sqrt(d[..., 0] ** 2 + d[..., 2] ** 2) + 1e-6
    hx, hz = d[..., 0] / flat, d[..., 2] / flat
    zero = np.zeros_like(y)
    for seed, base, height, fade, strength in ((73, 0.16, 0.22, 0.2, 1.15), (83, 0.36, 0.18, 0.14, 0.6)):
        wave = fbm(np.stack([hx * 1.3, zero, hz * 1.3], -1), seed, 3)
        rel = y - (base + height * wave)
        ribbon = smooth(-0.025, 0.0, rel) * np.exp(-np.maximum(rel, 0) / fade)
        rays = smooth(0.3, 0.75, fbm(np.stack([hx * 16, y * 1.2, hz * 16], -1), seed + 1, 4))
        along = smooth(0.3, 0.7, fbm(np.stack([hx * 2.2, zero + 3, hz * 2.2], -1), seed + 2, 3))
        glow = ribbon * (0.25 + 0.95 * rays) * along * strength
        tint = mix(hexc("#45FFB4"), hexc("#B07BFF"), smooth(0.02, 0.22, rel))
        col = col + glow[..., None] * tint
    return below_horizon(np.clip(col, 0, 1), np.clip(col, 0, 1), "#03080D")

def clear_day(d):
    y = d[..., 1]
    col = gradient(y, [(-1, "#9BB7CF"), (0, "#D6ECFF"), (0.15, "#9FD0FF"), (0.5, "#5CA8F2"), (1, "#3B86DB")])
    s, sc = sun(d, [0.5, 0.45, -0.45], "#FFFBEA", disc=0.03, glow=8.0)
    col = mix(col, np.broadcast_to(sc, col.shape), s)
    c, shade = cloud_layer(d, 81, cover=0.55, scale=1.4, softness=0.16)
    cloud = mix(hexc("#FFFFFF"), hexc("#C9D9EA"), shade)
    col = mix(col, cloud, c)
    return below_horizon(d, col, "#8FA9BF")

# id, name, sky function, preview heading (forward direction the preview looks at)
SKIES = [
    ("pastel-dream", "Pastel Dream", pastel_dream, [0, 0, 1]),
    ("cotton-candy", "Cotton Candy", cotton_candy, [0, 0, 1]),
    ("sunset", "Golden Sunset", sunset, [0, 0, -1]),
    ("clear-day", "Clear Day", clear_day, [0.6, 0, -0.55]),
    ("starry-night", "Starry Night", starry_night, [0.78, 0, -0.3]),
    ("galaxy", "Galaxy", galaxy, [0, 0, 1]),
    ("aurora", "Aurora", aurora, [0, 0, 1]),
]

# --- output ----------------------------------------------------------------------
def dds_header(n, mips):
    header = struct.pack("<4s7I", b"DDS ", 124, 0xA1007, n, n, n * n // 2, 0, mips) + b"\0" * 44
    header += struct.pack("<2I4s5I", 32, 4, b"DXT1", 0, 0, 0, 0, 0)
    header += struct.pack("<5I", 0x401008, 0, 0, 0, 0)
    return header

def dxt1(im):
    if im.width < 4:  # DXT1 works in 4x4 blocks; the smallest mips still take one
        im = im.resize((4, 4), Image.NEAREST)
    buf = io.BytesIO()
    im.save(buf, "DDS", pixel_format="DXT1")
    return buf.getvalue()[128:]

def write_tex(rgb, path):
    im = Image.fromarray(rgb)
    mips = SIZE.bit_length()  # 1024 -> 11
    data = dds_header(SIZE, mips)
    for level in range(mips):
        n = SIZE >> level
        data += dxt1(im if n == SIZE else im.resize((n, n), Image.BOX))
    assert len(data) == 128 + sum(max(4, SIZE >> l) ** 2 // 2 for l in range(mips))
    path.write_bytes(data)

def to_rgb8(col, seed):
    # a little noise before rounding, so slow gradients don't band as badly once compressed
    dither = (np.random.default_rng(seed).random(col.shape[:2]) - 0.5)[..., None] * 1.5
    return np.clip(col * 255 + dither, 0, 255).astype(np.uint8)

def preview(fn, heading, path, w=320, h=160):
    f = np.array(heading, float); f /= np.linalg.norm(f)
    r = np.cross([0, 1.0, 0], f); r /= np.linalg.norm(r)
    up = np.array([0, 1.0, 0])
    pitch = np.radians(14)
    f2 = f * np.cos(pitch) + up * np.sin(pitch)
    u2 = np.cross(f2, r)  # camera up
    xs = (np.arange(w) + 0.5) / w * 2 - 1
    ys = ((np.arange(h) + 0.5) / h * 2 - 1) * h / w
    x, y = np.meshgrid(xs, ys)
    d = f2 + x[..., None] * r * 1.1 + -y[..., None] * u2 * 1.1
    d /= np.linalg.norm(d, axis=-1, keepdims=True)
    Image.fromarray(to_rgb8(fn(d), 1)).save(path)

def main():
    check_layout()
    only = set(sys.argv[1:])
    entries = []
    for sid, name, fn, heading in SKIES:
        out = lib / "skyboxes" / sid
        files = {f"sky512_{face}.tex": f"skyboxes/{sid}/sky512_{face}.tex" for face in FACES}
        entries.append({"id": sid, "name": name, "author": "Soax Labs", "preview": f"skyboxes/{sid}/preview.png", "files": files})
        if only and sid not in only:
            continue
        out.mkdir(parents=True, exist_ok=True)
        for i, face in enumerate(FACES):
            write_tex(to_rgb8(fn(directions(face, SIZE)), i + 2), out / f"sky512_{face}.tex")
        preview(fn, heading, out / "preview.png")
        print("built", sid)

    index_path = lib / "index.json"
    index = json.loads(index_path.read_text(encoding="utf-8"))
    index["skyboxes"] = entries
    index_path.write_text(json.dumps(index, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

if __name__ == "__main__":
    main()
