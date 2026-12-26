"""
Items: every carried / dropped thing in Core/Content.cs as a Blender model in the house style (bevels, worn edges,
baked AO in the "Col" vertex colours, glow = vertex alpha 0).
  blender -b -P tools/blender/items.py -- [only=slug,slug] [noao] [norender] [export]
Each model is named item_<slug> (Content.cs display name -> slug is in World/WorldItem.cs), origin = the centre of its
base so it rests on the ground, front = Blender -Y. Sizes match the bag shapes (1x1 up to ~0.3 m, 2x1 about 0.45 m,
2x2 about 0.6 m, two-handed up to ~0.9 m).
Renders go to docs/art/renders/items/, FBX (with 'export') to HazardPay/My project/Assets/_Project/Art/Models/Items/.
Parts are built at 4x (WS) so hp.py's z-fighting audit (tuned for metre-sized props) is meaningful at item size; the
finished meshes are scaled back.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Items")
OUT = os.path.join(ROOT, "docs", "art", "renders", "items")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS

WS = 4.0

hp.PALETTE.update({
    "Brass": "#B68A3A", "BrassLight": "#E0C068", "Cardboard": "#B98F52", "Teal": "#3F8C86", "WalkieYellow": "#F2B91F",
    "Carapace": "#9A5428", "CarapaceLight": "#C77B3C", "RustbackBrown": "#6E4F3C", "RustbackDark": "#4A3326",
    "Gland": "#2E8048", "GlandCore": "#5CFF8A", "Gold": "#E0AE2A", "GoldLight": "#FFE27A", "GoldGlow": "#FFD24A",
    "Tallow": "#E3D4A0", "TallowPale": "#F0E6C0", "Siphon": "#8C6C90", "SiphonDark": "#5E4662", "Ledger": "#9A2A1A",
    "Paper": "#D8CFAF", "Flare": "#C23326", "GlowGreen": "#6BFF7A", "RecorderOrange": "#F26A12", "Lure": "#C4231A",
    "LureGlow": "#FF5A3A", "Brood": "#D8503A", "BroodGlow": "#FF9A5A", "Screen": "#7AD0D8", "TabletTeal": "#3A7078",
    "Bone": "#E7E0CB", "Red": "#B8352B", "Black": "#1A1918", "TrophyRed": "#A8301E", "Flame": "#FFD27A",
    "FlameHot": "#FFF2C0", "Cream": "#E4D8A6",
})


def v3(t):
    return tuple(x * WS for x in t)


class W:
    """An Asset whose sizes are given in metres and built at WS times that."""

    def __init__(self, name, seed=1):
        self.a = Asset(name, seed)
        self.rng = self.a.rng

    def box(self, size, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.004, **kw):
        return self.a.box(v3(size), v3(loc), rot, bevel=bevel * WS, **kw)

    def cyl(self, r, h, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.002, r2=None, **kw):
        return self.a.cyl(r * WS, h * WS, v3(loc), rot, bevel=bevel * WS, radius2=None if r2 is None else r2 * WS, **kw)

    def lathe(self, prof, loc=(0, 0, 0), rot=(0, 0, 0), **kw):
        return self.a.lathe([(r * WS, z * WS) for r, z in prof], v3(loc), rot, **kw)

    def beam(self, p, q, th, **kw):
        return self.a.beam(Vector(p) * WS, Vector(q) * WS, th * WS, **kw)

    def prism(self, prof, length, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.002, **kw):
        return self.a.prism([(x * WS, y * WS) for x, y in prof], length * WS, v3(loc), rot, bevel=bevel * WS, **kw)

    def build(self, dist=0.22):
        ob = self.a.build(ao=AO, ao_distance=dist * WS, ao_strength=0.7, gradient=0.16)
        ob.data.transform(Matrix.Scale(1.0 / WS, 4))
        ob.data.update()
        return ob


def dome(R, H, n=6, p=2.2):
    pts = [(0.0, 0.0), (R, 0.0)]
    for i in range(1, n):
        t = i / n * math.pi / 2
        pts.append((R * math.cos(t) ** (2.0 / p), H * math.sin(t)))
    pts.append((0.0, H))
    return pts


def ovoid(R, H, n=7, base=0.0):
    pts = [(0.0, base)]
    for i in range(1, n):
        t = -math.pi / 2 + i / n * math.pi
        pts.append((R * math.cos(t), base + H / 2 + H / 2 * math.sin(t)))
    pts.append((0.0, base + H))
    return pts


def lumpy(amp, freq=9.0, sy=1.0, sx=1.0):
    def f(bm, rng):
        off = Vector((rng.random() * 50, rng.random() * 50, rng.random() * 50))
        for v in bm.verts:
            n = noise.noise(v.co * freq / max(0.01, 0.1) * 0.1 + off)
            v.co *= 1.0 + n * amp
            v.co.y *= sy
            v.co.x *= sx
    return f


# ================================================================================================================
# Creature loot
# ================================================================================================================

def scuttler(gilded=False):
    a = W("item_gilded_carapace" if gilded else "item_carapace", 3)
    c, e = ("Gold", "GoldLight") if gilded else ("Carapace", "CarapaceLight")
    # legs stubs first (under the shell)
    for side in (-1, 1):
        for i, y in enumerate((-0.07, 0.0, 0.07)):
            a.cyl(0.011, 0.085, (side * 0.115, y, 0.045), (0, side * 62, 0), colour="OxideDark" if not gilded else "Brass",
                  sides=6, r2=0.006, origin='center', rust=0.2)
    # shell: three overlapping shingle plates, back to front, each a slightly smaller dome
    sq = lambda bm, rng: [setattr(v, "co", Vector((v.co.x, v.co.y * 0.82, v.co.z))) for v in bm.verts]
    a.lathe(dome(0.15, 0.1, 6), (0, 0.05, 0.02), colour=c, edge=e, sides=12, rust=0.0 if gilded else 0.25, squash=sq)
    a.lathe(dome(0.125, 0.09, 6), (0, -0.015, 0.045), colour=c, edge=e, sides=12, rust=0.0 if gilded else 0.2, squash=sq)
    a.lathe(dome(0.095, 0.075, 5), (0, -0.07, 0.065), colour=c, edge=e, sides=10, rust=0.0 if gilded else 0.15, squash=sq)
    # head ridge and two spines
    a.box((0.05, 0.05, 0.03), (0, -0.14, 0.05), colour="OxideDark" if not gilded else "Brass", bevel=0.006)
    for s in (-1, 1):
        a.cyl(0.008, 0.07, (s * 0.02, -0.17, 0.05), (-80, 0, s * 8), colour=e, sides=5, r2=0.001, origin='center')
    if gilded:
        a.box((0.016, 0.22, 0.012), (0, 0.0, 0.135), colour="GoldGlow", glow=True, bevel=0.002)
        for i in range(5):
            a.box((0.012, 0.012, 0.012), (-0.07 + i * 0.035, 0.04 - abs(i - 2) * 0.012, 0.03), (0, 0, 45), colour="GoldGlow", glow=True, bevel=0.001)
    return a.build()


def rustback(gilded=False):
    a = W("item_gilded_rustback_shell" if gilded else "item_rustback_shell", 5)
    c, e = ("Gold", "GoldLight") if gilded else ("RustbackBrown", "CarapaceLight")
    dark = "Brass" if gilded else "RustbackDark"
    sq = lambda bm, rng: [setattr(v, "co", Vector((v.co.x, v.co.y * 0.78, v.co.z))) for v in bm.verts]
    a.lathe(dome(0.3, 0.17, 7), (0, 0, 0.0), colour=dark, edge=e, sides=14, squash=sq)
    for i in range(5):
        r = 0.285 - i * 0.04
        a.lathe(dome(r, 0.165 - i * 0.01, 6), (0, -0.19 + i * 0.1, 0.012 + i * 0.012), colour=c, edge=e, sides=14,
                rust=0.0 if gilded else 0.3, squash=sq)
    for i in range(5):
        y = -0.15 + i * 0.075
        a.cyl(0.022, 0.07, (0, y, 0.155 + 0.012 * (4 - abs(i - 2))), (0, 0, 0), colour=e, sides=6, r2=0.003, bevel=0.002)
    # skirt rim
    a.box((0.14, 0.08, 0.04), (0, -0.25, 0.04), colour=dark, bevel=0.008)
    if gilded:
        a.box((0.02, 0.4, 0.014), (0, 0.03, 0.188), colour="GoldGlow", glow=True, bevel=0.002)
        for i in range(6):
            a.box((0.016, 0.016, 0.016), (-0.2 + i * 0.08, 0.12 - abs(i - 2.5) * 0.02, 0.09 + (2.5 - abs(i - 2.5)) * 0.02), (0, 0, 45),
                  colour="GoldGlow", glow=True, bevel=0.001)
    return a.build(0.3)


def gland(gilded=False):
    a = W("item_gilded_lurker_gland" if gilded else "item_lurker_gland", 7)
    c = "Gold" if gilded else "Gland"
    g = "GoldGlow" if gilded else "GlandCore"
    a.lathe(ovoid(0.1, 0.2, 7), (0, 0, 0.04), colour=c, edge="GoldLight" if gilded else "GlandCore", sides=11, squash=lumpy(0.18, sy=0.9))
    # duct and base
    a.cyl(0.03, 0.06, (0, 0, 0.0), colour="OxideDark" if not gilded else "Brass", sides=8, r2=0.02, bevel=0.003)
    a.cyl(0.018, 0.1, (0.0, 0.0, 0.22), colour="OxideDark" if not gilded else "Brass", sides=7, bevel=0.002)
    # glowing cores pushing through the membrane
    for x, y, z, r in ((-0.045, -0.07, 0.15, 0.03), (0.05, -0.05, 0.1, 0.026), (0.0, -0.085, 0.2, 0.02), (0.06, 0.03, 0.17, 0.022)):
        a.lathe(ovoid(r, r * 1.5, 5), (x, y, z - r * 0.75), colour=g, glow=True, sides=7)
    return a.build()


# ================================================================================================================
# Supplies
# ================================================================================================================

def rounds():
    a = W("item_pistol_rounds", 9)
    a.box((0.2, 0.12, 0.05), (0, 0, 0.025), colour="Cardboard", edge="CarapaceLight", bevel=0.005)
    a.box((0.208, 0.128, 0.022), (0, 0, 0.039), colour="Cardboard", edge="CarapaceLight", bevel=0.004, rust=0.1)
    a.box((0.208, 0.04, 0.0235), (0, 0, 0.039), colour="TallowOrange", bevel=0.0015)
    a.box((0.07, 0.05, 0.004), (-0.045, 0, 0.053), colour="CompanyWhite", bevel=0.001)
    a.box((0.05, 0.006, 0.0045), (0.04, 0.03, 0.0535), colour="OilBlack", bevel=0.0008)
    a.box((0.05, 0.006, 0.0045), (0.04, -0.03, 0.0535), colour="OilBlack", bevel=0.0008)
    for i, (x, y, yaw) in enumerate(((0.145, -0.04, 20), (0.15, 0.0, -10), (0.138, 0.04, 40), (-0.14, -0.1, 80))):
        a.cyl(0.0055, 0.03, (x, y, 0.0055), (0, 90, yaw), colour="Brass", edge="BrassLight", sides=8, origin='center', bevel=0.0007)
        a.cyl(0.0045, 0.012, (x + math.cos(math.radians(yaw)) * 0.021, y - math.sin(math.radians(yaw)) * 0.021, 0.0055),
              (0, 90, yaw), colour="RustLight", sides=8, r2=0.0015, origin='center', bevel=0.0006)
    return a.build(0.1)


def medkit():
    a = W("item_patch_kit", 11)
    a.box((0.27, 0.18, 0.1), (0, 0, 0.05), colour="CompanyWhite", edge="Concrete", bevel=0.01)
    a.box((0.275, 0.185, 0.012), (0, 0, 0.056), colour="Concrete", bevel=0.003)           # lid seam band
    a.box((0.07, 0.022, 0.006), (0, 0, 0.103), colour="Red", bevel=0.001)
    a.box((0.022, 0.07, 0.006), (0, 0, 0.103), colour="Red", bevel=0.001)
    a.beam((-0.07, 0, 0.1), (-0.07, 0, 0.13), 0.012, colour="Steel", kind='box')
    a.beam((0.07, 0, 0.1), (0.07, 0, 0.13), 0.012, colour="Steel", kind='box')
    a.box((0.17, 0.02, 0.016), (0, 0, 0.134), colour="Gunmetal", bevel=0.004)
    for x in (-0.08, 0.08):
        a.box((0.03, 0.012, 0.03), (x, -0.095, 0.058), colour="Steel", bevel=0.003)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((0.03, 0.03, 0.026), (sx * 0.125, sy * 0.082, 0.05), colour="Gunmetal", bevel=0.004)
    a.box((0.06, 0.004, 0.02), (0.07, 0.093, 0.045), colour="TallowOrange", bevel=0.001)
    return a.build(0.15)


def lure():
    a = W("item_brood_lure", 13)
    a.lathe([(0.0, 0.0), (0.075, 0.0), (0.082, 0.012), (0.082, 0.022), (0.07, 0.03), (0.062, 0.2), (0.07, 0.215), (0.07, 0.235),
             (0.045, 0.245), (0.0, 0.245)], (0, 0, 0), colour="Lure", edge="LureGlow", sides=12, rust=0.2)
    a.lathe([(0.0, 0.07), (0.0705, 0.07), (0.0705, 0.1), (0.0, 0.1)], colour="YardYellow", sides=12)
    a.lathe([(0.0, 0.135), (0.0675, 0.135), (0.0675, 0.145), (0.0, 0.145)], colour="OilBlack", sides=12)
    a.lathe(ovoid(0.045, 0.075, 6), (0, 0, 0.245), colour="LureGlow", glow=True, sides=10)
    a.cyl(0.012, 0.03, (0, 0, 0.31), colour="Brass", sides=8, bevel=0.002)
    a.cyl(0.03, 0.006, (0, 0, 0.34), (0, 0, 0), colour="Steel", sides=10, bevel=0.0015)
    a.box((0.012, 0.012, 0.04), (0.03, 0, 0.32), colour="Gunmetal", bevel=0.002)
    return a.build()


def trophy():
    a = W("item_burrow_mother_trophy", 17)
    a.box((0.85, 0.6, 0.07), (0, 0, 0.035), colour="OxideDark", edge="Rust", bevel=0.012, rust=0.3)
    a.box((0.34, 0.03, 0.09), (0, -0.315, 0.06), colour="Brass", bevel=0.004)
    sq = lambda bm, rng: [setattr(v, "co", Vector((v.co.x * 1.15, v.co.y, v.co.z))) for v in bm.verts]
    a.lathe(dome(0.3, 0.38, 8), (0, 0.04, 0.07), colour="TrophyRed", edge="CarapaceLight", sides=14, rust=0.2, squash=sq)
    # plates down the back of the skull
    for i in range(4):
        a.lathe(dome(0.26 - i * 0.04, 0.34 - i * 0.04, 6), (0, 0.14 + i * 0.07, 0.07 + i * 0.012), colour="TrophyRed", edge="CarapaceLight",
                sides=12, rust=0.25, squash=sq)
    # face: brow, eyes, mouth
    a.box((0.44, 0.1, 0.07), (0, -0.2, 0.28), colour="OxideDark", bevel=0.012)
    for x in (-0.12, 0.12):
        a.lathe(ovoid(0.04, 0.06, 5), (x, -0.255, 0.285), (90, 0, 0), colour="LureGlow", glow=True, sides=8)
    for x in (-0.05, 0.05):
        a.lathe(ovoid(0.015, 0.03, 4), (x, -0.255, 0.37), (90, 0, 0), colour="LureGlow", glow=True, sides=6)
    # mandibles: two curved horns made of segments
    for s in (-1, 1):
        pts = [(s * 0.14, -0.2, 0.18), (s * 0.24, -0.34, 0.14), (s * 0.34, -0.42, 0.14), (s * 0.4, -0.38, 0.22), (s * 0.38, -0.3, 0.32)]
        for i in range(len(pts) - 1):
            a.beam(pts[i], pts[i + 1], 0.07 - i * 0.012, colour="Bone", edge="CompanyWhite", kind='box', bevel=0.012)
        a.cyl(0.02, 0.1, (s * 0.38, -0.3, 0.34), (0, 0, 0), colour="Bone", sides=6, r2=0.003, bevel=0.002)
        # teeth along the inside edge
        for i in range(3):
            a.cyl(0.012, 0.05, (s * (0.1 + i * 0.06), -0.3 - i * 0.04, 0.17), (0, 0, 0), colour="Bone", sides=5, r2=0.002, bevel=0.001)
    return a.build(0.4)


# ================================================================================================================
# Salvage
# ================================================================================================================

def coil():
    a = W("item_copper_coil", 19)
    a.cyl(0.15, 0.018, (0, 0, 0.0), colour="Gunmetal", edge="Steel", sides=16, bevel=0.003)
    a.cyl(0.15, 0.018, (0, 0, 0.222), colour="Gunmetal", edge="Steel", sides=16, bevel=0.003)
    a.cyl(0.05, 0.204, (0, 0, 0.018), colour="OxideDark", sides=10, bevel=0.002)
    for i in range(5):
        a.lathe([(0.0, 0.02 + i * 0.04), (0.108, 0.02 + i * 0.04), (0.118, 0.028 + i * 0.04), (0.118, 0.048 + i * 0.04), (0.108, 0.056 + i * 0.04),
                 (0.0, 0.056 + i * 0.04)], colour="RustLight" if i % 2 else "Rust", edge="BrassLight", sides=16, rust=0.1)
    a.beam((0.115, 0.0, 0.2), (0.17, 0.05, 0.226), 0.012, colour="RustLight", kind='pipe')
    a.box((0.04, 0.012, 0.004), (0.0, -0.1, 0.242), colour="CompanyWhite", bevel=0.001)
    return a.build()


def battery():
    a = W("item_battery_pack", 21)
    a.box((0.4, 0.2, 0.19), (0, 0, 0.095), colour="Teal", edge="CarapaceLight", bevel=0.014, rust=0.1)
    a.box((0.42, 0.205, 0.03), (0, 0, 0.17), colour="Gunmetal", bevel=0.006)
    a.box((0.1, 0.012, 0.09), (0, -0.103, 0.1), colour="CompanyWhite", bevel=0.002)
    a.prism([(-0.01, 0.04), (0.012, 0.0), (0.0, 0.0), (0.01, -0.04), (-0.014, 0.004), (-0.002, 0.004)], 0.005,
            (0, -0.1085, 0.1), (90, 0, 0), colour="YardYellow", bevel=0.0005)
    for x, c in ((-0.12, "Red"), (0.12, "OilBlack")):
        a.cyl(0.026, 0.026, (x, 0, 0.185), colour=c, sides=8, bevel=0.003)
        a.cyl(0.014, 0.02, (x, 0, 0.211), colour="Steel", sides=8, bevel=0.002)
    a.beam((-0.07, 0.0, 0.2), (0.07, 0.0, 0.2), 0.018, colour="Gunmetal", kind='pipe', sides=6)
    for x in (-0.16, 0.16):
        a.box((0.03, 0.208, 0.02), (x, 0, 0.04), colour="Gunmetal", bevel=0.004)
    for i in range(3):
        a.box((0.1, 0.004, 0.012), (0.08, -0.1005, 0.12 + i * 0.022), colour="OilBlack", bevel=0.0005)
    return a.build()


def gauges():
    a = W("item_gauge_cluster", 23)
    a.box((0.3, 0.2, 0.04), (0, 0, 0.02), colour="Gunmetal", edge="Steel", bevel=0.008, rust=0.2)
    for i, x in enumerate((-0.095, 0.095, 0.0)):
        y = -0.03 if i < 2 else 0.05
        r = 0.055 if i < 2 else 0.04
        a.cyl(r + 0.01, 0.02, (x, y, 0.04), colour="Steel", edge="CompanyWhite", sides=14, bevel=0.003)
        a.cyl(r, 0.006, (x, y, 0.06), colour="CompanyWhite", sides=14, bevel=0.0008)
        a.box((r * 1.6, 0.004, 0.004), (x, y, 0.0675), (0, 0, 30 + i * 50), colour="OilBlack", bevel=0.0004)
        a.cyl(0.006, 0.008, (x, y, 0.0675), colour="Gunmetal", sides=6, bevel=0.0005)
        a.box((0.016, 0.006, 0.0045), (x + r * 0.5, y + r * 0.45, 0.0655), (0, 0, -35), colour="Red", bevel=0.0004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.cyl(0.009, 0.008, (sx * 0.135, sy * 0.085, 0.04), colour="Steel", sides=6, bevel=0.001)
    a.cyl(0.018, 0.03, (0.14, 0.06, 0.04), colour="Red", sides=8, bevel=0.002)
    return a.build(0.12)


def recorder():
    a = W("item_flight_recorder", 25)
    a.box((0.4, 0.2, 0.17), (0, 0, 0.085), colour="RecorderOrange", edge="CarapaceLight", bevel=0.02, rust=0.1)
    for x in (-0.11, 0.11):
        a.box((0.04, 0.204, 0.172), (x, 0, 0.085), colour="CompanyWhite", bevel=0.003)
    a.box((0.06, 0.21, 0.04), (0.17, 0, 0.1), colour="Gunmetal", bevel=0.006)
    a.box((0.07, 0.012, 0.05), (0.0, -0.103, 0.09), colour="OilBlack", bevel=0.002)
    a.cyl(0.028, 0.045, (-0.19, 0, 0.085), (0, 90, 0), colour="Steel", edge="CompanyWhite", sides=10, origin='center', bevel=0.003)
    a.cyl(0.018, 0.012, (-0.22, 0, 0.085), (0, 90, 0), colour="LureGlow", glow=True, sides=8, origin='center', bevel=0.001)
    a.box((0.03, 0.06, 0.012), (0.15, 0, 0.176), colour="OilBlack", bevel=0.002)
    return a.build()


def tallow_brick():
    a = W("item_tallow_brick", 27)
    a.box((0.28, 0.15, 0.1), (0, 0, 0.05), colour="Tallow", edge="TallowPale", bevel=0.014, segments=2, dent=0.006)
    # stamped ridge border and TS mark
    for (sx, sy, x, y) in ((0.22, 0.008, 0, 0.055), (0.22, 0.008, 0, -0.055), (0.008, 0.11, 0.11, 0), (0.008, 0.11, -0.11, 0)):
        a.box((sx, sy, 0.005), (x, y, 0.1), colour="TallowPale", bevel=0.0008)
    a.box((0.05, 0.01, 0.005), (-0.05, 0, 0.1), colour="TallowPale", bevel=0.0008)
    a.box((0.01, 0.06, 0.005), (-0.05, -0.025, 0.1), colour="TallowPale", bevel=0.0008)
    for i, (w, y) in enumerate(((0.045, 0.025), (0.045, 0.0), (0.045, -0.025))):
        a.box((w, 0.009, 0.005), (0.05, y, 0.1), colour="TallowPale", bevel=0.0008)
    a.box((0.009, 0.034, 0.005), (0.0735, 0.0125, 0.1), colour="TallowPale", bevel=0.0008)
    a.box((0.009, 0.034, 0.005), (0.0265, -0.0125, 0.1), colour="TallowPale", bevel=0.0008)
    # drips down a face
    for x, l in ((-0.08, 0.05), (0.02, 0.07), (0.1, 0.035)):
        a.cyl(0.011, l, (x, -0.078, 0.095 - l), colour="TallowPale", sides=6, bevel=0.002, r2=0.008)
        a.lathe(ovoid(0.014, 0.02, 4), (x, -0.078, 0.07 - l), colour="TallowPale", sides=6)
    a.lathe([(0.0, 0.0), (0.09, 0.0), (0.1, 0.004), (0.0, 0.004)], (0.0, -0.12, 0.0), colour="Tallow", sides=10, squash=lumpy(0.1))
    return a.build(0.12)


def siphon():
    a = W("item_siphon_pouch", 29)
    a.lathe(ovoid(0.1, 0.19, 7), (0, 0, 0.0), colour="Siphon", edge="CompanyWhite", sides=11, squash=lumpy(0.14, sy=0.8))
    a.cyl(0.04, 0.05, (0, 0, 0.17), colour="SiphonDark", sides=9, r2=0.026, bevel=0.003)
    a.cyl(0.035, 0.012, (0, 0, 0.205), colour="Brass", sides=9, bevel=0.002)
    a.beam((0, 0, 0.215), (0.07, 0.0, 0.26), 0.014, colour="SiphonDark", kind='pipe', sides=6)
    a.beam((0.07, 0.0, 0.26), (0.14, 0.03, 0.2), 0.014, colour="SiphonDark", kind='pipe', sides=6)
    for i, (x, y, z) in enumerate(((-0.07, -0.05, 0.07), (0.06, -0.06, 0.12), (0.0, 0.07, 0.1))):
        a.lathe(ovoid(0.02, 0.026, 4), (x, y, z), colour="SiphonDark", sides=7)
    for k in range(3):
        a.beam((-0.08, 0.0, 0.14 - k * 0.03), (0.08, -0.04, 0.12 - k * 0.03), 0.01, colour="SiphonDark", kind='box', bevel=0.002)
    return a.build()


def ledger():
    a = W("item_rendering_ledger", 31)
    a.box((0.22, 0.28, 0.012), (0, 0, 0.006), colour="Ledger", edge="Rust", bevel=0.004, rust=0.2)
    a.box((0.2, 0.264, 0.04), (0.004, 0.0, 0.032), colour="Paper", edge="CompanyWhite", bevel=0.002)
    a.box((0.22, 0.28, 0.012), (0, 0, 0.058), colour="Ledger", edge="Rust", bevel=0.004, rust=0.2)
    a.box((0.022, 0.28, 0.064), (-0.1, 0, 0.032), colour="OxideDark", bevel=0.005)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((0.035, 0.035, 0.0155), (sx * 0.1, sy * 0.125, 0.0645), colour="Brass", edge="BrassLight", bevel=0.003)
    a.box((0.12, 0.06, 0.003), (0.01, -0.04, 0.0645), colour="CompanyWhite", bevel=0.0005)
    a.box((0.11, 0.008, 0.003), (0.01, -0.04, 0.0675), colour="TallowOrange", bevel=0.0005)
    a.box((0.004, 0.12, 0.002), (0.07, 0.03, 0.0625), colour="OilBlack", bevel=0.0003)
    a.box((0.012, 0.09, 0.003), (0.03, 0.1, 0.066), colour="OxideDark", bevel=0.0004)
    a.lathe([(0.0, 0.0), (0.045, 0.0), (0.05, 0.004), (0.0, 0.004)], (0.0, 0.095, 0.0645), colour="Tallow", sides=9, squash=lumpy(0.12))
    return a.build(0.15)


def walkie():
    a = W("item_walkie_talkie", 33)
    a.box((0.1, 0.2, 0.045), (0, 0, 0.0225), colour="WalkieYellow", edge="TallowOrange", bevel=0.012)
    a.box((0.1, 0.07, 0.03), (0, 0.065, 0.058), colour="OilBlack", bevel=0.008)
    a.cyl(0.011, 0.14, (0.034, 0.1, 0.0), colour="OilBlack", sides=6, bevel=0.002, r2=0.008)
    a.cyl(0.02, 0.022, (-0.03, 0.12, 0.045), colour="Gunmetal", sides=10, bevel=0.003)
    for i in range(4):
        a.box((0.06, 0.006, 0.004), (0.0, 0.052 + i * 0.016, 0.0775), colour="Slag", bevel=0.0006)
    a.box((0.04, 0.026, 0.005), (0.0, -0.02, 0.0475), colour="GlowGreen", glow=True, bevel=0.001)
    a.box((0.06, 0.012, 0.01), (0.0, -0.045, 0.05), colour="OilBlack", bevel=0.002)
    a.box((0.03, 0.07, 0.016), (0.065, -0.01, 0.035), colour="OilBlack", bevel=0.005)
    a.box((0.02, 0.012, 0.008), (0.0, -0.075, 0.05), colour="Red", bevel=0.001)
    a.box((0.035, 0.06, 0.012), (0.0, -0.01, 0.0525), colour="Gunmetal", bevel=0.002)
    return a.build(0.12)


def sac():
    a = W("item_brood_sac", 35)
    a.lathe([(0.0, 0.0), (0.12, 0.0), (0.13, 0.012), (0.0, 0.012)], colour="OxideDark", sides=10, squash=lumpy(0.12))
    for x, y, r, h in ((-0.045, 0.02, 0.07, 0.15), (0.06, -0.03, 0.065, 0.13), (0.01, -0.07, 0.05, 0.1)):
        a.lathe(ovoid(r, h, 7), (x, y, 0.008), colour="Brood", edge="BroodGlow", sides=10, squash=lumpy(0.1))
        a.lathe(ovoid(r * 0.45, h * 0.6, 5), (x + r * 0.05, y - r * 0.8, 0.008 + h * 0.2), (90, 0, 0), colour="BroodGlow", glow=True, sides=8)
    for x, y, z in ((-0.1, -0.04, 0.02), (0.11, 0.05, 0.02), (0.0, 0.1, 0.02)):
        a.beam((x, y, z), (x * 0.4, y * 0.4, 0.05), 0.012, colour="OxideDark", kind='pipe', sides=5)
    return a.build()


# ================================================================================================================
# Equipment
# ================================================================================================================

def flashlight():
    a = W("item_flashlight", 37)
    r = 0.03
    a.cyl(r, 0.18, (0, -0.02, r), (90, 0, 0), colour="WalkieYellow", edge="TallowOrange", sides=12, origin='center', bevel=0.003)
    a.cyl(0.043, 0.06, (0, -0.12, 0.043), (90, 0, 0), colour="OilBlack", edge="Gunmetal", sides=12, origin='center', bevel=0.004)
    a.cyl(0.036, 0.012, (0, -0.158, 0.043), (90, 0, 0), colour="GoldLight", glow=True, sides=12, origin='center', bevel=0.001)
    a.cyl(0.032, 0.02, (0, 0.075, r), (90, 0, 0), colour="Gunmetal", sides=12, origin='center', bevel=0.003)
    for y in (-0.05, 0.02):
        a.cyl(0.0325, 0.012, (0, y, r), (90, 0, 0), colour="OilBlack", sides=12, origin='center', bevel=0.001)
    a.box((0.02, 0.03, 0.01), (0, -0.0, 0.065), colour="Red", bevel=0.002)
    a.box((0.04, 0.03, 0.008), (0.0, -0.07, 0.0), colour="Gunmetal", bevel=0.002)
    return a.build(0.1)


def tablet():
    a = W("item_survey_tablet", 39)
    a.box((0.24, 0.17, 0.025), (0, 0, 0.0125), colour="TabletTeal", edge="Teal", bevel=0.008)
    a.box((0.2, 0.13, 0.004), (0, 0, 0.027), colour="Screen", glow=True, bevel=0.001)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((0.045, 0.045, 0.03), (sx * 0.105, sy * 0.065, 0.015), colour="TallowOrange", bevel=0.008)
    for x, y, w, h in ((-0.06, 0.035, 0.07, 0.01), (-0.075, 0.015, 0.04, 0.008), (0.02, -0.02, 0.1, 0.05)):
        a.box((w, h, 0.004), (x, y, 0.031), colour="TabletTeal", bevel=0.0006)
    a.cyl(0.006, 0.07, (0.06, 0.06, 0.025), colour="OilBlack", sides=6, bevel=0.001)
    a.cyl(0.011, 0.006, (-0.108, 0.0, 0.025), colour="Gunmetal", sides=8, bevel=0.0012)
    return a.build(0.1)


def stick(a, loc, length=0.16, yaw=0.0, r=0.013, glow_colour="GlowGreen", cap="OilBlack", z=None):
    x, y, zz = loc
    ang = math.radians(yaw)
    a.cyl(r, length * 0.82, (x, y, zz), (90, 0, yaw), colour=glow_colour, glow=True, sides=8, origin='center', bevel=0.0008)
    for s in (-1, 1):
        dx, dy = -math.sin(ang) * s * length * 0.45, math.cos(ang) * s * length * 0.45
        a.cyl(r * 1.1, length * 0.1, (x + dx, y + dy, zz), (90, 0, yaw), colour=cap, sides=8, origin='center', bevel=0.0008)


def glowsticks():
    a = W("item_glow_sticks", 41)
    r = 0.013
    for i, x in enumerate((-0.028, 0.0, 0.028)):
        stick(a, (x, 0, r), 0.18, 0, r)
    stick(a, (0.0, 0, r * 2.5), 0.18, 0, r)
    a.box((0.082, 0.032, 0.07), (0, 0.0, 0.0255), colour="CompanyWhite", bevel=0.004)
    a.box((0.084, 0.034, 0.022), (0, 0.0, 0.0255), colour="TallowOrange", bevel=0.002)
    a.box((0.04, 0.004, 0.012), (0, -0.0185, 0.0255), colour="OilBlack", bevel=0.0005)
    return a.build(0.1)


def glowstick_lit():
    a = W("item_glow_stick", 43)
    stick(a, (0, 0, 0.0155), 0.2, 0, 0.0155, glow_colour="GlowGreen")
    a.box((0.034, 0.03, 0.003), (0, 0.0, 0.0315), colour="GlowGreen", glow=True, bevel=0.0005)
    return a.build(0.08)


def flares():
    a = W("item_signal_flares", 45)
    r = 0.017
    for x, z in ((-0.0185, r), (0.0185, r), (0.0, r + 0.03)):
        a.cyl(r, 0.2, (x, 0, z), (90, 0, 0), colour="Flare", edge="Red", sides=10, origin='center', bevel=0.002, rust=0.05)
        a.cyl(r * 1.02, 0.03, (x, 0.085, z), (90, 0, 0), colour="OilBlack", sides=10, origin='center', bevel=0.001)
        a.cyl(r * 0.9, 0.02, (x, -0.11, z), (90, 0, 0), colour="CompanyWhite", sides=10, origin='center', bevel=0.001)
    a.box((0.082, 0.03, 0.082), (0, -0.01, 0.034), colour="CompanyWhite", bevel=0.004)
    a.box((0.084, 0.032, 0.02), (0, -0.01, 0.034), colour="Flare", bevel=0.002)
    return a.build(0.1)


def flare_lit():
    a = W("item_burning_flare", 47)
    a.cyl(0.05, 0.012, (0, 0, 0.0), colour="Gunmetal", sides=10, bevel=0.002)
    a.cyl(0.017, 0.18, (0, 0, 0.012), colour="Flare", edge="Red", sides=10, bevel=0.002)
    a.cyl(0.0175, 0.02, (0, 0, 0.08), colour="CompanyWhite", sides=10, bevel=0.001)
    a.lathe([(0.0, 0.0), (0.0225, 0.0), (0.03, 0.04), (0.017, 0.12), (0.0, 0.2)], (0, 0, 0.192), colour="Flame", glow=True, sides=7)
    a.lathe([(0.0, 0.0), (0.012, 0.0), (0.014, 0.03), (0.008, 0.08), (0.0, 0.11)], (0, 0, 0.196), colour="FlameHot", glow=True, sides=6)
    for x, y, z in ((0.03, 0.01, 0.34), (-0.025, 0.02, 0.38), (0.01, -0.03, 0.42)):
        a.box((0.008, 0.008, 0.008), (x, y, z), (30, 30, 20), colour="Flame", glow=True, bevel=0.0006)
    return a.build(0.1)


# ================================================================================================================
# Plant deep loot
# ================================================================================================================

def valve():
    a = W("item_vat_valve", 49)
    a.cyl(0.07, 0.56, (0, 0, 0.1), (0, 90, 0), colour="Brass", edge="BrassLight", sides=14, origin='center', bevel=0.004, rust=0.15)
    for x in (-0.25, 0.25):
        a.cyl(0.11, 0.04, (x, 0, 0.1), (0, 90, 0), colour="Rust", edge="BrassLight", sides=14, origin='center', bevel=0.004, rust=0.2)
        for k in range(6):
            ang = math.radians(60 * k)
            a.cyl(0.011, 0.03, (x + (0.03 if x > 0 else -0.03) * 0.5, math.cos(ang) * 0.088, 0.1 + math.sin(ang) * 0.088), (0, 90, 0),
                  colour="Steel", sides=6, origin='center', bevel=0.001)
    a.lathe(ovoid(0.12, 0.2, 8), (0, 0, 0.0), (0, 0, 0), colour="Brass", edge="BrassLight", sides=14, squash=lumpy(0.02), rust=0.1)
    a.cyl(0.07, 0.06, (0, 0, 0.19), colour="Rust", edge="BrassLight", sides=12, bevel=0.004)
    a.cyl(0.015, 0.2, (0, 0, 0.24), colour="Steel", sides=8, bevel=0.002)
    # handwheel
    wr = 0.16
    for k in range(10):
        ang = math.radians(36 * k)
        a.beam((math.cos(ang) * wr, math.sin(ang) * wr, 0.43), (math.cos(ang + math.radians(36)) * wr, math.sin(ang + math.radians(36)) * wr, 0.43),
               0.03, colour="Ledger", edge="Rust", kind='box', bevel=0.004, rust=0.2)
    for k in range(4):
        ang = math.radians(90 * k + 20)
        a.beam((0, 0, 0.43), (math.cos(ang) * wr, math.sin(ang) * wr, 0.43), 0.024, colour="Ledger", edge="Rust", kind='box', bevel=0.003)
    a.cyl(0.035, 0.05, (0, 0, 0.405), colour="Brass", sides=10, bevel=0.003)
    for sx in (-0.15, 0.15):
        a.box((0.1, 0.16, 0.06), (sx, 0, 0.03), colour="OxideDark", bevel=0.005)
    return a.build(0.3)


def tags():
    a = W("item_night_shift_tags", 51)
    ring_r = 0.05
    n = 14
    for k in range(n):
        ang = 2 * math.pi * k / n
        a.beam((math.cos(ang) * ring_r, math.sin(ang) * ring_r + 0.03, 0.006), (math.cos(ang + 2 * math.pi / n) * ring_r, math.sin(ang + 2 * math.pi / n) * ring_r + 0.03, 0.006),
               0.007, colour="Steel", kind='box', bevel=0.001)
    a.box((0.085, 0.045, 0.004), (-0.04, -0.04, 0.012), (0, 0, 20), colour="TagSteel" if False else "Steel", edge="CompanyWhite", bevel=0.008)
    a.box((0.085, 0.045, 0.004), (0.045, -0.045, 0.017), (0, 0, -14), colour="Steel", edge="CompanyWhite", bevel=0.008)
    a.box((0.085, 0.045, 0.004), (0.0, -0.06, 0.022), (0, 0, 4), colour="Steel", edge="CompanyWhite", bevel=0.008)
    for (x, y, yaw, z) in ((-0.04, -0.04, 20, 0.0145), (0.045, -0.045, -14, 0.0195), (0.0, -0.06, 4, 0.0245)):
        a.box((0.06, 0.006, 0.0012), (x, y + 0.008, z), (0, 0, yaw), colour="OilBlack", bevel=0.0002)
        a.box((0.04, 0.006, 0.0012), (x, y - 0.008, z), (0, 0, yaw), colour="OilBlack", bevel=0.0002)
    for k in range(7):
        a.box((0.008, 0.008, 0.008), (0.05 + k * 0.012, 0.0 - k * 0.006, 0.006), (0, 0, 30), colour="Steel", bevel=0.001)
    return a.build(0.08)


def reserve_drum():
    a = W("item_tallow_reserve_drum", 53)
    r, h = 0.3, 0.78
    prof = [(0.0, 0.0), (r - 0.025, 0.0), (r, 0.025), (r, 0.04), (r + 0.014, 0.046), (r + 0.014, 0.065), (r, 0.07),
            (r, h * 0.3), (r + 0.02, h * 0.31), (r + 0.02, h * 0.34), (r, h * 0.35), (r, h * 0.62), (r + 0.02, h * 0.63),
            (r + 0.02, h * 0.66), (r, h * 0.67), (r, h - 0.07), (r + 0.014, h - 0.065), (r + 0.014, h - 0.046), (r, h - 0.04),
            (r - 0.025, h - 0.015), (r - 0.04, h - 0.03), (0.0, h - 0.03)]
    a.lathe(prof, colour="Cream", edge="TallowPale", sides=18, rust=0.1)
    a.lathe([(0.0, h * 0.4), (r + 0.003, h * 0.4), (r + 0.003, h * 0.57), (0.0, h * 0.57)], colour="TallowOrange", sides=18)
    a.cyl(r + 0.0, 0.013, (0, 0, h - 0.004), colour="Steel", sides=18, bevel=0.002, r2=r + 0.0)
    a.cyl(0.04, 0.03, (0.14, 0.05, h - 0.03), colour="Gunmetal", sides=8, bevel=0.003)
    a.cyl(0.028, 0.03, (-0.15, -0.04, h - 0.03), colour="Gunmetal", sides=8, bevel=0.003)
    # hazard / seal plates on the front (-Y)
    a.box((0.2, 0.012, 0.14), (0, -(r + 0.0065), h * 0.485), colour="CompanyWhite", bevel=0.003)
    a.box((0.2, 0.014, 0.03), (0, -(r + 0.0075), h * 0.485 + 0.055), colour="Red", bevel=0.002)
    a.box((0.12, 0.016, 0.012), (0, -(r + 0.008), h * 0.485 + 0.0), colour="OilBlack", bevel=0.001)
    a.box((0.14, 0.016, 0.012), (0, -(r + 0.008), h * 0.485 - 0.035), colour="OilBlack", bevel=0.001)
    a.box((0.07, 0.07, 0.025), (0.0, 0.0, h - 0.02), colour="Red", bevel=0.005)    # wax seal on the lid strap
    a.box((0.5, 0.036, 0.01), (0, 0, h - 0.012), colour="Steel", bevel=0.002)
    a.cyl(0.02, 0.4, (0.0, 0.0, 0.0), colour="Black" if False else "OilBlack", sides=6, r2=0.0, bevel=0.0001) if False else None
    return a.build(0.4)


BUILDERS = [
    ("item_carapace", lambda: scuttler(False)), ("item_gilded_carapace", lambda: scuttler(True)),
    ("item_rustback_shell", lambda: rustback(False)), ("item_gilded_rustback_shell", lambda: rustback(True)),
    ("item_lurker_gland", lambda: gland(False)), ("item_gilded_lurker_gland", lambda: gland(True)),
    ("item_pistol_rounds", rounds), ("item_patch_kit", medkit), ("item_brood_lure", lure), ("item_burrow_mother_trophy", trophy),
    ("item_copper_coil", coil), ("item_battery_pack", battery), ("item_gauge_cluster", gauges), ("item_flight_recorder", recorder),
    ("item_tallow_brick", tallow_brick), ("item_siphon_pouch", siphon), ("item_rendering_ledger", ledger), ("item_walkie_talkie", walkie),
    ("item_brood_sac", sac), ("item_flashlight", flashlight), ("item_survey_tablet", tablet), ("item_glow_sticks", glowsticks),
    ("item_glow_stick", glowstick_lit), ("item_signal_flares", flares), ("item_burning_flare", flare_lit), ("item_vat_valve", valve),
    ("item_night_shift_tags", tags), ("item_tallow_reserve_drum", reserve_drum),
]


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built = {}
    for name, make in BUILDERS:
        if ONLY and name[5:] not in ONLY and name not in ONLY:
            continue
        print("building", name)
        ob = make()
        ob.name = name
        built[name] = ob
        d = ob.dimensions
        print(f"[size] {name}: {d.x:.2f} x {d.y:.2f} x {d.z:.2f} m, {sum(len(p.vertices) - 2 for p in ob.data.polygons)} tris")
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")

    if "norender" not in ARGS:
        hp.setup_look(sun_elevation=34, sun_azimuth=325)
        hp.ground(60.0, lumps=0.0)
        for ob in built.values():
            ob.hide_render = True
        for name, ob in built.items():
            ob.hide_render = False
            ob.location = (0, 0, 0)
            cam = hp.frame(ob, yaw=30, pitch=26, lens=60, margin=1.12)
            d = (cam.location - Vector(ob.location)).length
            hp.set_fog(d * 3.0, d * 12.0, 0.6)
            hp.render(cam, os.path.join(OUT, name[5:] + ".png"))
            ob.hide_render = True

    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        for name, ob in built.items():
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "items.blend"))


main()
