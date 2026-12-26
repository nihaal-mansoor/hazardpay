"""
Company style (TVA-inspired, docs/art/COMPANY-STYLE.md): the shared palette, lettering and preview moods for everything
Tallow & Sons owns (the ship Due Diligence, the crew uniform, stations). Import it from the scripts in this folder:

    import company as co          # (the folder is on sys.path when Blender runs a script from it)
    co.hp, co.Asset, co.mw        # the toolkit, its Asset builder, and mr_wick.py (statue, posters, sticker, text_box)

Mid-century modern + civic Brutalism + analog tech: walnut, brass, cream, mustard / burnt orange / rust bands, teal accents,
amber CRT glow, board-formed concrete. Everything stays in the house style: bevelled parts, worn edges, baked AO into the
"Col" vertex colours, glow = vertex alpha 0, no coplanar overlaps (Asset.audit / resolve).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
for p in (HERE, TOOLS):
    if p not in sys.path:
        sys.path.insert(0, p)

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402
import mr_wick as mw  # noqa: E402   (its main() only runs as a script)

ROOT = os.path.abspath(os.path.join(TOOLS, "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "company")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)

STENCIL = mw.STENCIL      # Saira Stencil One: hull names, plates, station labels
PAPER = mw.PAPER          # Special Elite: small print, papers, the palette sheet

# ---------------------------------------------------------------------------------------------------------------
# Palette. Core swatches (hex, role) come first: they are the ones on the palette sheet.
# ---------------------------------------------------------------------------------------------------------------

CORE = [
    ("Mustard", "#C8962E", "Company colour 1: hull band, crew coverall A, station housings"),
    ("BurntOrange", "#C4622D", "Company colour 2: hull band, crew coverall B, the brand mark"),
    ("RustRed", "#8E3B26", "Company colour 3: third band, carpet ground, warning trims"),
    ("Walnut", "#5A3A24", "Panelling, consoles, bridge band, notice board frame"),
    ("Cream", "#E3D3B0", "Upper walls, collars and piping, lettering on dark"),
    ("Olive", "#6E6A3A", "Secondary fabric, lockers, jump seats, crew colour 4"),
    ("Teal", "#2F6E6A", "The cool accent: door, dials, carpet motif, Mr. Wick's tie"),
    ("CRTAmber", "#F2A93B", "Screens and indicator glow (the only light colour on stations)"),
    ("Concrete", "#8A8478", "Board-formed hull masses, plinths, landing legs"),
    ("Brass", "#B08D57", "Fittings, pneumatic tubes, lever, buttons, lamp housings, trim"),
]
EXTRA = {
    # tints and shades of the core (hand-tuned, not computed, so the wood and brass keep their hue)
    "MustardLight": "#DDB04A", "MustardDeep": "#A57A22", "OrangeLight": "#D97B42", "OrangeDeep": "#A44E22",
    "RustDeep": "#6E2C1C", "WalnutLight": "#77502F", "WalnutDark": "#3D2616", "WalnutGrain": "#4C301D",
    "CreamShade": "#CDBB95", "CreamLight": "#EFE4C8", "OliveLight": "#878250", "OliveDeep": "#4F4C29",
    "TealLight": "#3F8A84", "TealDeep": "#1F4C49", "ConcreteLight": "#A39C8D", "ConcreteDark": "#6B665C",
    "ConcreteDeep": "#4E4A43", "BrassLight": "#CFB079", "BrassDark": "#7E6239",
    "Bakelite": "#2B211B", "Leather": "#6A4129", "LeatherDark": "#45291A", "Rubber": "#26211E",
    "Felt": "#3E5A44", "Cork": "#A67C4C", "Paper": "#EEE3C6",
    "CRTGlass": "#2A1D0E", "CRTDim": "#8A5A1E", "Glass": "#1C2626", "GlassGlint": "#6F8A86",
    "LampWarm": "#FFE3B0", "AmberGlow": "#FFB347", "TealGlow": "#7FE3D2", "RedLamp": "#FF4A2E", "GreenLamp": "#7CFF9A",
    "Flame": "#FFB347", "FlameCore": "#FFE08A", "Exhaust": "#FF8A3A",
    # The world (Dross, Tallow Noir) for the context shots: dark, desaturated rust; flat near-black shadow shapes.
    "DrossGround": "#3B2C26", "DrossDust": "#4A372E", "DrossRock": "#2A201C", "DrossInk": "#120D0C", "DrossSky": "#2B1C1C",
    "DrossHaze": "#3A2724",
}
for _n, _h, _r in CORE:
    hp.PALETTE[_n] = _h
hp.PALETTE.update(EXTRA)

# The four crew colours (co-op): each one a company colour, all light enough to read against the dark world.
CREW = [("Mustard", "#C8962E"), ("Burnt orange", "#C4622D"), ("Teal", "#3B847E"), ("Cream", "#DCCBA4")]

col, mix, shade = hp.col, hp.mix, hp.shade


# ---------------------------------------------------------------------------------------------------------------
# Lettering (fonts only: Saira Stencil One / Special Elite)
# ---------------------------------------------------------------------------------------------------------------

GAME = "export" in ARGS   # building for the game: screen and typewriter text stays code text (no glyph meshes)


def letters(a, lines, box, origin, right, up, colour, font=STENCIL, lift=0.003, align='CENTER', lead=0.25, cap=None,
            label="text", glow=False):
    """Lines of text fitted into box (x0, y0, x1, y1) on the plane origin + right*x + up*y, facing right x up.
    glow=True makes the glyphs emissive (screen text: vertex alpha 0). In GAME (export) mode glowing and typewriter text is skipped."""
    if GAME and (glow or font == PAPER):
        return None
    n0 = len(a.parts)
    c = mw.text_box(a, lines, font, box, origin, right, up, lift, colour, align=align, lead=lead, cap=cap, label=label)
    if glow:
        for p in a.parts[n0:]:
            attr = p.data.color_attributes["Col"]
            for d in attr.data:
                r, g, b, _ = d.color_srgb
                d.color_srgb = (r, g, b, 0.0)
    return c


def flat(a, polys, origin, right, up, lift, colour, glow=False):
    return mw.flat(a, polys, origin, right, up, lift, colour, glow=glow)


# ---------------------------------------------------------------------------------------------------------------
# Shapes
# ---------------------------------------------------------------------------------------------------------------

def rrect(x0, y0, x1, y1, r, n=4):
    """A rounded rectangle outline (counter-clockwise)."""
    pts = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for k in range(n + 1):
            t = math.radians(a0 + 90 * k / n)
            pts.append((cx + math.cos(t) * r, cy + math.sin(t) * r))
    return pts


def disc(cx, cy, r, n=16):
    return [(cx + math.cos(2 * math.pi * k / n) * r, cy + math.sin(2 * math.pi * k / n) * r) for k in range(n)]


def plate(a, outline, z0, thick, colour, **kw):
    """A plan outline (x, y) extruded up from z0 by thick."""
    return a.prism(outline, thick, (0, 0, z0), colour=colour, centered=False, **kw)


def beam(a, p, q, d, colour, sides=10, **kw):
    return a.beam(p, q, d, colour=colour, kind='pipe', sides=sides, **kw)


def ring_tube(a, centre, R, r, colour, axis=(0, 0, 1), sides=16, tsides=8):
    """A torus (a brass ring, a handle loop) around 'axis'."""
    bm = bmesh.new()
    rings = []
    for i in range(sides):
        t = 2 * math.pi * i / sides
        c = Vector((math.cos(t) * R, math.sin(t) * R, 0))
        out = c.normalized()
        rings.append([bm.verts.new(c + (out * math.cos(2 * math.pi * k / tsides) + Vector((0, 0, 1)) * math.sin(2 * math.pi * k / tsides)) * r)
                      for k in range(tsides)])
    for i in range(sides):
        j = (i + 1) % sides
        for k in range(tsides):
            l = (k + 1) % tsides
            bm.faces.new((rings[i][k], rings[j][k], rings[j][l], rings[i][l]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    q = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized())
    m = Matrix.Translation(Vector(centre)) @ q.to_matrix().to_4x4()
    return a._finish(bm, m, colour, None, 0, 1, 0.0, True, False, 40, 0)


# ---------------------------------------------------------------------------------------------------------------
# Preview moods
# ---------------------------------------------------------------------------------------------------------------

STUDIO = dict(light=(1.0, 0.95, 0.86), shadow=(0.62, 0.58, 0.62), haze="#9A9285", sky_top="#6F6A62", fog=(80.0, 400.0, 0.4),
              sun_colour=(1.0, 0.93, 0.82), sun_energy=3.4, sun_elevation=38, sun_azimuth=320, world=1.0)
INTERIOR = dict(light=(1.0, 0.92, 0.8), shadow=(0.58, 0.5, 0.5), haze="#2A211C", sky_top="#2A211C", fog=(60.0, 300.0, 0.1),
                sun_colour=(1.0, 0.9, 0.75), sun_energy=0.0, sun_elevation=60, sun_azimuth=320, world=0.35)
# Dross, Tallow Noir: almost no ambient, a low ember sky, deep fog that swallows the distance; the ship's lights do the rest.
DUSK = dict(light=(1.0, 0.66, 0.48), shadow=(0.2, 0.15, 0.2), haze="#5A2C20", sky_top="#150D11", fog=(22.0, 110.0, 0.92),
            sun_colour=(1.0, 0.5, 0.3), sun_energy=2.2, sun_elevation=7, sun_azimuth=225, world=0.2)
NIGHT = dict(light=(0.6, 0.64, 0.86), shadow=(0.1, 0.1, 0.16), haze="#1C1820", sky_top="#09080C", fog=(18.0, 85.0, 0.95),
             sun_colour=(0.6, 0.66, 0.95), sun_energy=1.1, sun_elevation=34, sun_azimuth=200, world=0.1)


def ink(colour=(0.015, 0.01, 0.015)):
    """Sets the ink-line colour (the world's near-black shapes need ink darker than themselves: lines only darken)."""
    for style in bpy.data.linestyles:
        style.color = colour


def setup(mood=STUDIO, lines=True, line_px=1.4):
    hp.setup_look(sun_elevation=mood["sun_elevation"], sun_azimuth=mood["sun_azimuth"], lines=lines, line_px=line_px)
    hp.set_mood(**mood)
    if lines:   # no ink round flat decals (letters, print, carpet motifs): the game's outline pass doesn't draw them either
        for ls in bpy.context.scene.view_layers[0].freestyle_settings.linesets:
            ls.select_border = False


def mood(m):
    hp.set_mood(**m)


def studio_floor(size=120.0, colour="#8F887B", patch="#7E776B"):
    return hp.ground(size, colour=colour, patch=patch, lumps=0.0)


def point(loc, colour="LampWarm", energy=300.0, radius=0.15, name="Lamp"):
    d = bpy.data.lights.new(name, 'POINT')
    d.energy = energy
    d.color = hp.col(colour)
    d.shadow_soft_size = radius
    ob = hp.link(bpy.data.objects.new(name, d))
    ob.location = loc
    return ob


def spot(loc, aim, colour="LampWarm", energy=1500.0, angle=50.0, blend=0.5, radius=0.2, name="Spot"):
    d = bpy.data.lights.new(name, 'SPOT')
    d.energy = energy
    d.color = hp.col(colour)
    d.spot_size = math.radians(angle)
    d.spot_blend = blend
    d.shadow_soft_size = radius
    ob = hp.link(bpy.data.objects.new(name, d))
    ob.location = loc
    ob.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return ob


def cam_at(name, loc, look, lens=28.0):
    """A camera at loc looking at look."""
    cd = bpy.data.cameras.new(name)
    cd.lens = lens
    cd.clip_start = 0.05
    cd.clip_end = 2000
    cam = hp.link(bpy.data.objects.new(name, cd))
    cam.location = loc
    cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return cam


def render(cam, sub, name):
    d = os.path.join(OUT, sub)
    os.makedirs(d, exist_ok=True)
    hp.render(cam, os.path.join(d, name + ".png"))


def solo(keep):
    """Shows only these objects (and their children) plus the ground."""
    keep_all = set()
    for o in keep:
        keep_all.add(o)
        keep_all.update(o.children_recursive)
    for o in bpy.context.scene.objects:
        if o.type in ('MESH', 'EMPTY', 'CURVE') and o.name not in ("Ground",) and not o.name.startswith("World_"):
            o.hide_render = o not in keep_all


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


# ---------------------------------------------------------------------------------------------------------------
# Dross for the context shots: dark dust ground, flat near-black rock shapes (Mignola-like), a few bent ruins
# ---------------------------------------------------------------------------------------------------------------

def dross_world(seed=7, radius=70.0, keep_clear=16.0, view=(90.0, 40.0, 48.0)):
    """The dark world around a clearing (the ship's pad at the origin). Returns the objects (names start 'World_').
    view = (bearing in degrees, half-width, reach): a wedge kept free of rocks so the cameras see the ship."""
    import random
    rng = random.Random(seed)
    g = hp.ground(260.0, colour="DrossGround", patch="DrossRock", seed=seed, lumps=0.6)
    g.name = "Ground"
    for v in g.data.vertices:   # a flat landing pad, the lumps growing outside it
        r = math.hypot(v.co.x, v.co.y)
        k = min(1.0, max(0.0, (r - 18.0) / 14.0))
        v.co.z *= k * k * (3 - 2 * k)
    objs = [g]
    a = Asset("World_rocks", seed)
    for i in range(46):
        ang = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(keep_clear + 4, radius)
        off = abs((math.degrees(ang) - view[0] + 180) % 360 - 180)
        if off < view[1] and d < view[2]:
            continue
        s = rng.uniform(2.0, 7.0) * (1.0 + d / radius)
        a.rock((s * rng.uniform(0.8, 1.6), s * rng.uniform(0.8, 1.4), s * rng.uniform(0.5, 1.3)),
               (math.cos(ang) * d, math.sin(ang) * d, 0), (0, 0, rng.uniform(0, 360)), colour="DrossRock", top="DrossDust",
               rough=0.35, sink=0.3)
    # Tall leaning spires on the horizon: the silhouettes that make it a strange world.
    for i in range(9):
        ang = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(radius * 0.6, radius * 1.1)
        h = rng.uniform(10, 22)
        if abs((math.degrees(ang) - view[0] + 180) % 360 - 180) < view[1]:
            continue                      # never inside the camera wedge (they would stand in front of a far camera)
        a.rock((rng.uniform(2.5, 4.5), rng.uniform(2.5, 4.5), h), (math.cos(ang) * d, math.sin(ang) * d, 0),
               (rng.uniform(-14, 14), rng.uniform(-14, 14), rng.uniform(0, 360)), colour="DrossInk", top="DrossRock", rough=0.3,
               sink=0.1)
    ob = a.build(ao=False, gradient=0.1)
    ob.name = "World_rocks"
    objs.append(ob)
    return objs


def set_collider(name, boxes):
    """Collision boxes for a model: [(centre, size, yaw), ...] in the model's Blender frame (hp.merge_colliders writes them)."""
    hp.COLLIDERS[name] = [{"c": [round(v, 3) for v in c], "s": [round(v, 3) for v in s], "yaw": round(y, 2)} for c, s, y in boxes]


def bake(ob):
    """Bakes the object's scale into its mesh and clears location and rotation: the FBX is in the model's own frame."""
    ob.data.transform(Matrix.Diagonal((ob.scale.x, ob.scale.y, ob.scale.z, 1.0)))
    ob.scale = (1, 1, 1)
    ob.location = (0, 0, 0)
    ob.rotation_euler = (0, 0, 0)


def bake_world(ob):
    """Bakes the object's whole transform into its mesh (ship-space models: hull, floor, walls)."""
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)


FBX_DIR = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Company")
