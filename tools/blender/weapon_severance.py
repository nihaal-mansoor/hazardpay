"""
Combat Knife (formerly "Severance"): the Tallow & Sons company-issue flensing knife, weapon 1 on Dross.
  blender -b -P tools/blender/weapon_severance.py -- [plain] [noao] [norender] [nosheet] [export] [out=<dir>]
                                                     [cuts=mark,part,scratch,crust] [tooth]
Default: the horror-layer version (docs/art/HORROR-LAYER.md), renders in docs/art/renders/horror/weapons/knife/.
'plain' builds the previous (pre-horror) knife exactly, renders in docs/art/renders/weapons/severance/.
'out=<dir>' renders (and saves the .blend) somewhere else. 'export' writes the FBX and a collider file
to HazardPay/My project/Assets/_Project/Art/Models/Weapons/ (only when asked; renders never need it).

Horror layer (Tallow Rot, the company's cheer, traces of lost crews):
  - the grip wrapped in greasy, fat-stained cloth tape over the scales (the grip rivets are under it);
  - hardened tallow packed into both guard corners and a drip down the guard ('tooth' adds the old molar set in
    the wax; off by default: WORLD-BIBLE 5.5 keeps teeth in wax for Tier 3 and the Ribcage);
  - "RETURN ON DEATH" stencilled under the T<>S mark (company property marking);
  - a tiny Mr. Wick mascot sticker on the pommel (intact and cheerful, one corner peeling);
  - the dried crust at the heel is gone (the tallow lump takes over the heel); the light scratches stay.
(docs/WORLD-BIBLE.md section 5: no handprints, no tally marks on gear, wax only where it has a story: this is the
knife that flenses the carcasses.)

Real-world references: a whale/blubber flensing knife and a butcher's breaking (scimitar) knife. A broad upswept
blade with a real edge grind and a clipped tip, the T<>S company mark stamped on the flat and a part number on the
spine, a forged guard with a forward finger quillon and a rivet, a full-tang grip with dark phenolic scales, three
rivets, finger grooves and a Tallow & Sons orange band, and a steel butt with a lanyard hole. Worn: a polished
edge band, light scratches, dried dark grime at the guard (the dread layer: grime, not gore).

Axes and origin (same convention as the Dross batches; Blender (x, y, z) is Unity (x, z, y)):
  origin = centre of the grip (where the gloved hand holds it)
  blade along Blender +Y  (Unity +Z, forward, like the code-built knife in WeaponController.BuildViewModels)
  spine up   Blender +Z   (Unity +Y), cutting edge down
  the T<>S mark is on the Blender -X flat (Unity -X), the side the first-person camera sees.

Build scale: parts are built at 10x (WS) so hp.py's z-fighting audit (2 mm planes, 4 mm overlaps, tuned for
metre-sized props) checks this 0.43 m knife at 0.2 mm / 0.4 mm; the finished mesh is scaled back to real size.
Stamps and scratches are cut into the blade with an exact boolean, so they are part of one closed surface and
cannot z-fight. Scratches are shallow V-grooves (14 degree walls): too gentle for the game's ink outline, so they
read as bright lines, not inked dashes (and don't shimmer when smaller than a pixel).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "weapons", "severance")
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Weapons")
FONTS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "UI", "Fonts")
BATCH1 = os.path.join(ROOT, "docs", "art", "renders", "dross", "batch1", "dross_batch1.blend")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
CUTS = next((x[5:].split(",") for x in ARGS if x.startswith("cuts=")), ["mark", "part", "scratch", "crust"])
HORROR = "plain" not in ARGS
TOOTH = "tooth" in ARGS          # the molar in the guard tallow: off (WORLD-BIBLE 5.5, teeth only in Tier 3 and the Ribcage)
OLD_OUT = OUT
if HORROR:
    OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "weapons", "knife")
OUT = next((os.path.abspath(x[4:]) for x in ARGS if x.startswith("out=")), OUT)
if HORROR:
    import weapon_horror as wh  # noqa: E402

WS = 10.0   # build scale (see the docstring)


def V(x, y, z):
    return Vector((x * WS, y * WS, z * WS))


def R(v):
    """A working-scale position back to real metres."""
    return Vector(v) / WS


def lerp(a, b, t):
    return a + (b - a) * t


def clamp01(t):
    return max(0.0, min(1.0, t))


def smooth(a, b, x):
    t = clamp01((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def table(points, y):
    """Piecewise-linear lookup in [(y, value), ...] sorted by y."""
    if y <= points[0][0]:
        return points[0][1]
    for (y0, v0), (y1, v1) in zip(points, points[1:]):
        if y <= y1:
            return lerp(v0, v1, (y - y0) / (y1 - y0))
    return points[-1][1]


def corner_positions(me, poly):
    return [(li, R(me.vertices[me.loops[li].vertex_index].co)) for li in poly.loop_indices]


SENT = (1.0, 0.0, 1.0)   # bevel faces are first painted this colour so a repaint can find them


def is_sent(c):
    return c[0] > 0.99 and c[1] < 0.01 and c[2] > 0.99


# =================================================================================================================
# Colours (DROSS-THEME palette and mixes of it)
# =================================================================================================================

FLAT = hp.mix("Steel", "CompanyWhite", 0.16)          # the blade flats: worn grey steel
FLAT_DARK = hp.mix("Steel", "Gunmetal", 0.5)
BAND = hp.mix("Steel", "CompanyWhite", 0.58)          # the ground edge band: polished by use
EDGE = hp.mix("Steel", "CompanyWhite", 0.86)          # the very edge
SPINE = hp.mix("Steel", "OilBlack", 0.38)             # forge-dark spine
SPINE_WORN = hp.mix("Steel", "CompanyWhite", 0.42)    # spine corners rubbed bright
ETCH = hp.mix("OilBlack", "Steel", 0.18)              # stamped letters (dark, packed with grime)
SCRATCH = hp.mix("Steel", "CompanyWhite", 0.62)
GRIME = hp.mix("Dried", "Grime", 0.6)                 # dread layer: dried and dark, brown more than red
CRUST = hp.mix("Dried", "Grime", 0.5)                 # the crust patches at the heel: a touch redder
SCALE = hp.mix("OilBlack", "OxideDark", 0.5)          # phenolic scales: near-black warm brown
SCALE_WORN = hp.mix("OilBlack", "OxideDark", 1.0)
TANG = hp.mix("Steel", "Gunmetal", 0.35)
GUARD = hp.mix("Steel", "Gunmetal", 0.45)
GUARD_WORN = hp.mix("Steel", "CompanyWhite", 0.4)
RIVET = hp.mix("Steel", "Gunmetal", 0.2)
RIVET_WORN = hp.mix("Steel", "CompanyWhite", 0.35)


# =================================================================================================================
# Blade profile (real metres). y along the blade, z up; the guard's front face is at y = 0.062.
# =================================================================================================================

GUARD_Y0, GUARD_Y1 = 0.052, 0.062
#            y       spine     edge
STATIONS = [(0.056, 0.0200, -0.0400),     # inside the guard
            (0.064, 0.0200, -0.0410),
            (0.074, 0.0201, -0.0428),
            (0.088, 0.0203, -0.0445),
            (0.105, 0.0206, -0.0458),
            (0.128, 0.0210, -0.0466),
            (0.185, 0.0227, -0.0450),
            (0.215, 0.0240, -0.0415),
            (0.243, 0.0252, -0.0360),
            (0.268, 0.0262, -0.0285),
            (0.288, 0.0266, -0.0205),     # the clip starts
            (0.306, 0.0247, -0.0120),
            (0.322, 0.0222, -0.0035),
            (0.336, 0.0195, 0.0045)]
TIP = (0.352, 0.0160)
T0, T1 = 0.0058, 0.0018                    # distal taper: thickness at the guard and at the tip
TAPER = (T1 - T0) / (TIP[0] - STATIONS[0][0]) / 2   # d(half thickness)/dy


def spine_z(y):
    return table([(s[0], s[1]) for s in STATIONS] + [TIP], y)


def edge_z(y):
    return table([(s[0], s[2]) for s in STATIONS] + [TIP], y)


def thick(y):
    return lerp(T0, T1, clamp01((y - STATIONS[0][0]) / (TIP[0] - STATIONS[0][0])))


def grind_z(y):
    zs, ze = spine_z(y), edge_z(y)
    return ze + min(0.020, 0.4 * (zs - ze))


def build_blade(a):
    """The blade as one closed loft: spine flat, two flats, two edge grinds meeting at the edge."""
    bm = bmesh.new()
    rings = []
    for y, zs, ze in STATIONS:
        t = thick(y) / 2
        zg = grind_z(y)
        pts = [(-t, zs), (-t, zg), (0.0, ze), (t, zg), (t, zs)]
        rings.append([bm.verts.new(V(x, y, z)) for x, z in pts])
    n = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(list(reversed(rings[0])))
    tip = bm.verts.new(V(0.0, TIP[0], TIP[1]))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((rings[-1][i], rings[-1][j], tip))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = a._finish(bm, Matrix.Identity(4), FLAT, SENT, 0.0006 * WS, 1, 0.0, False, False, 40, 0)
    paint_blade(ob)
    return ob


def grime_amount(p, edge_bias=0.6):
    """Dried grime: thick at the guard, fading up the blade and down the grip, heavier toward the edge."""
    y, z = p.y, p.z
    if y >= GUARD_Y0:
        d = clamp01(1.0 - (y - GUARD_Y1) / 0.07)
    else:
        d = clamp01(1.0 - (GUARD_Y0 - y) / 0.03) * 0.7
    low = clamp01((0.012 - z) / 0.05)
    n = noise.noise(Vector((p.x * 90, y * 85, z * 110)) + Vector((3.1, 7.7, 1.3)))
    f = d * (1.0 - edge_bias + edge_bias * low) + n * 0.5 - 0.14
    return smooth(0.2, 0.7, f) * 0.85


def paint_blade(blade):
    """Paints the uncut blade per corner; the boolean later interpolates these colours onto its new vertices."""
    me = blade.data
    attr = me.color_attributes["Col"]
    stats = {}
    for p in me.polygons:
        c = R(p.center)
        bev = is_sent(attr.data[p.loop_indices[0]].color_srgb)
        zs, zg = spine_z(c.y), grind_z(c.y)
        if bev:
            kind = "edge_line" if c.z < zg else "spine_corner"
        elif c.z > zs - 0.0004 and abs(p.normal.z) > 0.7:
            kind = "spine"
        elif c.z < zg - 0.0002:
            kind = "band"
        else:
            kind = "flat"
        stats[kind] = stats.get(kind, 0) + 1
        for li, pos in corner_positions(me, p):
            n = noise.noise(pos * 55.0 + Vector((5.0, 1.0, 9.0)))
            if kind == "edge_line":
                col = EDGE
            elif kind == "band":
                col = hp.mix(BAND, EDGE, clamp01(0.3 + n * 0.4))
            elif kind == "spine_corner":
                col = SPINE_WORN
            elif kind == "spine":
                col = hp.mix(SPINE, FLAT_DARK, clamp01(0.4 + n * 0.5))
            else:
                # Flats: worn steel, a touch darker toward the spine (old forge scale).
                h = clamp01((pos.z - grind_z(pos.y)) / max(0.001, spine_z(pos.y) - grind_z(pos.y)))
                col = hp.mix(FLAT, FLAT_DARK, clamp01(h * 0.45 + n * 0.25))
            g = grime_amount(pos, 0.6) * (0.35 if kind in ("band", "edge_line") else 1.0)
            col = hp.mix(col, GRIME, g)
            attr.data[li].color_srgb = (*col, 1.0)
    print("[severance] blade faces by kind:", stats)


# =================================================================================================================
# Stamps and scratches: cut into the blade with an exact boolean
# =================================================================================================================

# A low-vertex stencil alphabet (units: 3 wide, 5 tall, simple polygons). Font glyphs cost about five triangles per
# outline point after the cut (Saira Stencil "T&S" alone was ~450 triangles); these keep the stamps to ~200.
GLYPHS = {
    "T": [[(0, 5), (0, 4), (1, 4), (1, 0), (2, 0), (2, 4), (3, 4), (3, 5)]],
    "S": [[(0, 0), (2.4, 0), (3, 0.6), (3, 3), (1, 3), (1, 4), (3, 4), (3, 5), (0.6, 5), (0, 4.4), (0, 2), (2, 2),
           (2, 1), (0, 1)]],
    "*": [[(0, 2.5), (1, 1.5), (2, 2.5), (1, 3.5)]],                       # the diamond (the HUD's motif)
    "0": [[(0, 0), (1.3, 0), (1.3, 1), (1, 1), (1, 4), (1.3, 4), (1.3, 5), (0, 5)],
          [(1.7, 0), (3, 0), (3, 5), (1.7, 5), (1.7, 4), (2, 4), (2, 1), (1.7, 1)]],
    "4": [[(2, 0), (3, 0), (3, 5), (2, 5), (2, 3), (1, 3), (1, 5), (0, 5), (0, 2), (2, 2)]],
    "1": [[(1, 0), (2, 0), (2, 5), (1, 5), (0, 4), (1, 4)]],
    "7": [[(0, 4), (2, 4), (0.6, 0), (1.6, 0), (3, 4), (3, 5), (0, 5)]],
}
GLYPH_W = {"*": 2}


def stamp(bm, text, height, depth, matrix, gap=0.8):
    """Adds closed prisms for text (local x = reading direction, y = up, z = out of the surface) to bm."""
    u = height / 5.0
    widths = [GLYPH_W.get(ch, 3) for ch in text]
    total = sum(widths) + gap * (len(text) - 1)
    x0 = -total / 2
    for ch, w in zip(text, widths):
        for poly in GLYPHS[ch]:
            pts = [((px + x0) * u, (py - 2.5) * u) for px, py in poly]
            front = [bm.verts.new(matrix @ (Vector((px, py, depth / 2)) * WS)) for px, py in pts]
            back = [bm.verts.new(matrix @ (Vector((px, py, -depth / 2)) * WS)) for px, py in pts]
            bm.faces.new(front)
            bm.faces.new(list(reversed(back)))
            for i in range(len(pts)):
                j = (i + 1) % len(pts)
                bm.faces.new((back[i], back[j], front[j], front[i]))
        x0 += w + gap
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def basis(right, up, out, origin):
    """A matrix whose local x/y/z are right/up/out (unit vectors) at origin (real metres), in working scale."""
    m = Matrix.Identity(4)
    for i, axis in enumerate((right, up, out)):
        for k in range(3):
            m[k][i] = axis[k]
    m.translation = V(*origin)
    return m


def scratch(bm, side, y, z, ang, length, depth=0.00012, slope=14.0, above=0.0003):
    """A shallow V-groove cutter (an upside-down hip roof) lying on the flat of the given side (-1 or +1)."""
    a = math.radians(ang)
    n = Vector((side, -TAPER, 0.0)).normalized()                       # outward normal of the tapered flat
    u = Vector((side * TAPER * math.cos(a), math.cos(a), math.sin(a))).normalized()
    v = n.cross(u)
    p0 = Vector((side * thick(y) / 2, y, z))
    hw = (above + depth) / math.tan(math.radians(slope))
    e = hw
    top = [p0 + u * (su * length / 2) + v * (sv * hw) + n * above for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    ridge = [p0 + u * (su * (length / 2 - e)) - n * depth for su in (-1, 1)]
    t = [bm.verts.new(p * WS) for p in top]
    r = [bm.verts.new(p * WS) for p in ridge]
    bm.faces.new(t)
    bm.faces.new((t[0], r[0], r[1], t[1]))
    bm.faces.new((t[1], r[1], t[2]))
    bm.faces.new((t[2], r[1], r[0], t[3]))
    bm.faces.new((t[3], r[0], t[0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def crust(bm, side, y, z, pts_mm, depth=0.0001, slope=14.0, above=0.0003):
    """A patch of dried crust as a colour block: a very shallow cut (14 degree walls, no ink line) in the shape of
    pts_mm (millimetres along the blade / up) on the flat of the given side; the cut faces are painted grime."""
    n = Vector((side, -TAPER, 0.0)).normalized()
    u = Vector((side * TAPER, 1.0, 0.0)).normalized()
    v = Vector((0.0, 0.0, 1.0))
    p0 = Vector((side * thick(y) / 2, y, z))
    pts = [(a / 1000.0, b / 1000.0) for a, b in pts_mm]
    cu = sum(p[0] for p in pts) / len(pts)
    cv = sum(p[1] for p in pts) / len(pts)
    grow = (above + depth) / math.tan(math.radians(slope))
    bottom, top = [], []
    for a, b in pts:
        d = Vector((a - cu, b - cv))
        d = d.normalized() * grow if d.length > 1e-9 else d
        bottom.append(bm.verts.new((p0 + u * a + v * b - n * depth) * WS))
        top.append(bm.verts.new((p0 + u * (a + d.x) + v * (b + d.y) + n * above) * WS))
    bm.faces.new(top)
    bm.faces.new(list(reversed(bottom)))
    for i in range(len(pts)):
        j = (i + 1) % len(pts)
        bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


MARK_Y, MARK_Z = 0.102, 0.0030          # the T<>S mark on the -X flat
PART_Y = 0.124                          # the part number on the spine
PART_NO = "0417"
CRUST_END = 0.089                       # crust patches stay behind this (the mark starts at ~0.092)
SCRATCHES_LEFT = [(0.152, -0.005, 18, 0.022), (0.180, 0.009, -12, 0.030), (0.222, -0.010, 16, 0.020)]
SCRATCHES_RIGHT = [(0.172, -0.008, 12, 0.026)]
# Dried crust at the heel (dread layer): (side, y, z, outline in mm along the blade / up).
CRUSTS = [(-1, 0.0730, -0.0140, [(-8, -2.5), (-2, -4.5), (6, -3.5), (9, 0), (3, 3.5), (-6, 3)]),
          (-1, 0.0700, 0.0080, [(-4, -2), (2, -2.5), (4.5, 0.5), (0, 3), (-4, 1.5)]),
          (1, 0.0740, -0.0110, [(-9, -3), (-1, -4.5), (7, -2.5), (8, 1), (1, 3.5), (-7, 2.5)])]


def cut_blade(blade):
    """Engraves the stamps and scratches into the painted blade (blade.data is replaced)."""
    bm = bmesh.new()
    if "mark" in CUTS:
        # The company mark T<>S, reading toward the grip on the -X flat (the side the player sees).
        x = -thick(MARK_Y) / 2
        stamp(bm, "T*S", 0.0105, 0.0011, basis((0, -1, 0), (0, 0, 1), (-1, 0, 0), (x, MARK_Y, MARK_Z)))
    if "part" in CUTS:
        # Part number on the spine top. It reads like the mark when seen from the -X side: toward the grip, its
        # tops toward +X.
        stamp(bm, PART_NO, 0.0029, 0.0009, basis((0, -1, 0), (1, 0, 0), (0, 0, 1), (0.0, PART_Y, spine_z(PART_Y))))
    if "scratch" in CUTS:
        for side, items in ((-1, SCRATCHES_LEFT), (1, SCRATCHES_RIGHT)):
            for (sy, sz, ang, length) in items:
                scratch(bm, side, sy, sz, ang, length)
    if "crust" in CUTS and not HORROR:      # (horror: the tallow lump takes over the heel)
        for side, cy, cz, pts in CRUSTS:
            crust(bm, side, cy, cz, pts)
    print(f"[severance] cutter: {len(bm.verts)} verts for {CUTS}")
    cutter = hp.mesh_object("severance_cutter", bm)
    orig = blade.data.copy()
    mod = blade.modifiers.new("Cut", 'BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.solver = 'EXACT'
    mod.object = cutter
    try:
        mod.use_self = True
    except AttributeError:
        pass
    hp.apply_modifiers(blade)
    cm = cutter.data
    bpy.data.objects.remove(cutter)
    bpy.data.meshes.remove(cm)
    paint_cuts(blade, orig)
    bpy.data.meshes.remove(orig)


def paint_cuts(blade, orig):
    """Colours the faces the boolean created inside the blade (stamp floors and walls, scratch grooves)."""
    me = blade.data
    attr = me.color_attributes["Col"]
    tree = BVHTree.FromPolygons([v.co.copy() for v in orig.vertices], [tuple(p.vertices) for p in orig.polygons])
    # Faces made only of original vertices are re-cut pieces of the old surface, never cut faces (a twisted grind
    # quad can put its centre a hair "inside" the triangulated original and fool the distance test).
    old = {tuple(round(c, 5) for c in v.co) for v in orig.vertices}
    stats = {}
    for p in me.polygons:
        if all(tuple(round(c, 5) for c in me.vertices[i].co) in old for i in p.vertices):
            continue
        loc, nrm, _, dist = tree.find_nearest(p.center)
        if dist is None or dist < 0.0002 or (p.center - loc).dot(nrm) >= 0:
            continue
        c = R(p.center)
        if c.z > spine_z(c.y) - 0.0016:
            kind = "part_no"
        elif c.y < CRUST_END:
            kind = "crust"
        elif c.y < 0.122 and c.x < 0:
            kind = "mark"
        else:
            kind = "scratch"
        stats[kind] = stats.get(kind, 0) + 1
        for li, pos in corner_positions(me, p):
            n = noise.noise(pos * 55.0 + Vector((5.0, 1.0, 9.0)))
            if kind == "scratch":
                col = hp.mix(SCRATCH, GRIME, grime_amount(pos) * 0.3)
            elif kind == "crust":
                col = hp.mix(CRUST, GRIME, clamp01(0.4 + n * 0.6))
            else:
                # Worn stamping: some strokes still dark, some rubbed back toward the steel.
                col = hp.mix(ETCH, FLAT_DARK, clamp01(0.25 + n * 0.6))
            attr.data[li].color_srgb = (*col, 1.0)
    # Sanity check: the boolean must have carried the painted colours onto the re-cut faces (no black holes).
    black = sum(1 for p in me.polygons if max(attr.data[p.loop_indices[0]].color_srgb[:3]) < 0.02)
    print("[severance] cut faces by kind:", stats, "| unpainted faces:", black)


# =================================================================================================================
# Grip: one full-tang loft (phenolic scales either side of a steel tang strip on top), finger grooves underneath
# =================================================================================================================

GRIP_FRONT, GRIP_BACK = 0.0535, -0.060
GRIP_TOP = [(-0.060, 0.0146), (-0.050, 0.0152), (-0.032, 0.0159), (-0.010, 0.0163), (0.015, 0.0158),
            (0.035, 0.0151), (0.0535, 0.0150)]
# Rounded finger grooves for the index, middle and ring fingers; the little finger sits on the orange band.
GRIP_BOTTOM = [(-0.060, -0.0228), (-0.050, -0.0212), (-0.022, -0.0200), (-0.014, -0.0188), (-0.008, -0.0167),
               (-0.002, -0.0187), (0.003, -0.0197), (0.008, -0.0187), (0.014, -0.0165), (0.020, -0.0186),
               (0.025, -0.0196), (0.030, -0.0185), (0.036, -0.0157), (0.042, -0.0178), (0.047, -0.0189),
               (0.0535, -0.0192)]
GRIP_HALF = [(-0.060, 0.0112), (-0.030, 0.0124), (0.000, 0.0125), (0.030, 0.0121), (0.0535, 0.0114)]
TANG_HALF = 0.0026
CHAMFER = 0.0046


def grip_ring(y):
    zt, zb = table(GRIP_TOP, y), table(GRIP_BOTTOM, y)
    xo, c, ti = table(GRIP_HALF, y), CHAMFER, TANG_HALF
    return [(ti, zt), (xo - c, zt), (xo, zt - c), (xo, zb + c), (xo - c, zb),
            (-(xo - c), zb), (-xo, zb + c), (-xo, zt - c), (-(xo - c), zt), (-ti, zt)]


def loft(a, ys, ring_fn, colour, edge, bevel=0.0):
    bm = bmesh.new()
    rings = [[bm.verts.new(V(x, y, z)) for x, z in ring_fn(y)] for y in ys]
    n = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return a._finish(bm, Matrix.Identity(4), colour, edge, bevel * WS, 1, 0.0, False, False, 40, 0)


TAPE_Y0, TAPE_Y1 = -0.0365, 0.0485       # the cloth tape wrap (horror): band side .. guard side


def build_grip(a):
    ys = sorted({y for y, _ in GRIP_BOTTOM} | {GRIP_FRONT, GRIP_BACK})
    if HORROR:
        # Under the tape the finger grooves don't show: one straight loft section carries the wrap.
        ys = [GRIP_BACK, TAPE_Y0, TAPE_Y1, GRIP_FRONT]
    ob = loft(a, ys, grip_ring, SCALE, SENT, 0.0)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        c = R(p.center)
        tang = abs(c.x) <= TANG_HALF + 1e-5 and p.normal.z > 0.9
        chamfer = 0.2 < abs(p.normal.z) < 0.9 and abs(p.normal.x) > 0.2
        for li, pos in corner_positions(me, p):
            n = noise.noise(pos * 80.0 + Vector((2.0, 4.0, 6.0)))
            if tang:
                col = hp.mix(TANG, GUARD_WORN, clamp01(0.3 + n * 0.5))
                col = hp.mix(col, GRIME, grime_amount(pos, 0.2) * 0.8)
            elif chamfer:
                col = hp.mix(SCALE, SCALE_WORN, clamp01(0.5 + n * 0.5))   # scuffed corners
            else:
                col = hp.mix(SCALE, SCALE_WORN, clamp01(n * 0.4))
            attr.data[li].color_srgb = (*col, 1.0)
    return ob


BAND_Y0, BAND_Y1 = -0.052, -0.039


def build_band(a):
    """The Tallow & Sons orange band: a rubber sleeve round the back of the grip, where the little finger sits."""
    zt = max(table(GRIP_TOP, y) for y in (BAND_Y0, BAND_Y1, -0.045))
    zb = min(table(GRIP_BOTTOM, y) for y in (BAND_Y0, BAND_Y1, -0.045))
    xo = max(table(GRIP_HALF, y) for y in (BAND_Y0, BAND_Y1))
    g = 0.0016

    def ring(y):
        c = CHAMFER + 0.0008
        t, b, x = zt + g, zb - g, xo + g
        return [(x - c, t), (x, t - c), (x, b + c), (x - c, b), (-(x - c), b), (-x, b + c), (-x, t - c), (-(x - c), t)]

    ob = loft(a, [BAND_Y0, BAND_Y1], ring, "TallowOrange", hp.mix("TallowOrange", "CompanyWhite", 0.3), 0.0007)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        for li, pos in corner_positions(me, p):
            c = attr.data[li].color_srgb
            n = noise.noise(pos * 120.0)
            dirt = clamp01(0.15 + n * 0.5) * (0.6 if pos.z < 0 else 0.3)    # grubby underneath
            col = hp.mix((c[0], c[1], c[2]), "Grime", dirt)
            attr.data[li].color_srgb = (*col, 1.0)
    return ob


# =================================================================================================================
# Guard, butt (lanyard hole) and rivets
# =================================================================================================================

GUARD_HALF = 0.0136


def build_guard(a):
    """A forged guard: side profile with a small forward quillon under the heel of the blade, flat faces either
    side (for the rivet)."""
    prof = [(0.0520, 0.0236), (0.0520, -0.0452), (0.0546, -0.0500), (0.0650, -0.0506), (0.0694, -0.0480),
            (0.0690, -0.0458), (0.0628, -0.0418), (0.0620, 0.0228), (0.0598, 0.0262), (0.0542, 0.0262)]
    bm = bmesh.new()
    side = {s: [bm.verts.new(V(s * GUARD_HALF, y, z)) for y, z in prof] for s in (-1, 1)}
    bm.faces.new(side[1])
    bm.faces.new(list(reversed(side[-1])))
    for i in range(len(prof)):
        j = (i + 1) % len(prof)
        bm.faces.new((side[-1][i], side[-1][j], side[1][j], side[1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = a._finish(bm, Matrix.Identity(4), GUARD, GUARD_WORN, 0.0009 * WS, 1, 0.0, False, False, 40, 0)
    steel_wear(ob, rust=0.3, grime=0.45)
    return ob


def build_butt(a):
    """The tang's tail: a steel butt with a lanyard hole through it (along X)."""
    cy, cz, rad, front, hx, hole = -0.0712, -0.0032, 0.0108, -0.0570, 0.0056, 0.0042
    n = 8
    outer, inner = [], []
    for k in range(n):
        ang = math.radians(22.5 + 45 * k)
        dy, dz = math.cos(ang), math.sin(ang)
        dist = rad
        if dy > 0:
            dist = min((front - cy) / dy, rad / max(1e-6, abs(dz)))
        outer.append((cy + dy * dist, cz + dz * dist))
        inner.append((cy + dy * hole, cz + dz * hole))
    bm = bmesh.new()
    vo = {s: [bm.verts.new(V(s * hx, y, z)) for y, z in outer] for s in (-1, 1)}
    vi = {s: [bm.verts.new(V(s * hx, y, z)) for y, z in inner] for s in (-1, 1)}
    for k in range(n):
        j = (k + 1) % n
        for s in (-1, 1):
            bm.faces.new((vo[s][k], vo[s][j], vi[s][j], vi[s][k]))      # side annulus
        bm.faces.new((vo[-1][k], vo[-1][j], vo[1][j], vo[1][k]))         # outer wall
        bm.faces.new((vi[-1][k], vi[1][k], vi[1][j], vi[-1][j]))         # the hole
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # Bevel only the outer rims (bright worn steel); the hole edges stay crisp, which saves ~70 triangles.
    rim = set(vo[-1] + vo[1])
    edges = [e for e in bm.edges if e.verts[0] in rim and e.verts[1] in rim and e.verts[0].co.x * e.verts[1].co.x > 0]
    bmesh.ops.bevel(bm, geom=edges, offset=0.0010 * WS, offset_type='OFFSET', segments=1, profile=0.5,
                    affect='EDGES', clamp_overlap=True, material=1)
    rear_y = cy - rad * math.cos(math.radians(22.5))          # the pommel's end face (normal -Y)
    if HORROR:
        # The Mr. Wick sticker on the pommel end, unioned in (one closed surface: nothing lies on the steel).
        bm = wh.boolean(bm, [wh.sticker(sticker_layers(), sticker_frame(rear_y, cz), 0.00022, -0.0004)])
    ob = a._finish(bm, Matrix.Identity(4), GUARD, GUARD_WORN, 0.0, 1, 0.0, False, False, 40, 0)
    steel_wear(ob, rust=0.6)
    if HORROR:
        n = wh.paint_design(ob, STICKER_COLOURS, [k for _, k in sticker_layers()], seed=4, scale=WS)
        print(f"[severance] pommel sticker: {n} faces")
        build_flap(a, rear_y, cz)
    return ob


def steel_wear(ob, rust=0.3, grime=0.85):
    """Repaints a steel part: keeps its base/worn colours, adds rust specks and grime."""
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        c0 = attr.data[p.loop_indices[0]].color_srgb
        base = (c0[0], c0[1], c0[2])
        for li, pos in corner_positions(me, p):
            n = noise.noise(pos * 140.0 + Vector((8.0, 3.0, 1.0)))
            col = base
            if n > 0.55 - rust * 0.3:
                col = hp.mix(col, "Rust", 0.5)
            elif n > 0.4 - rust * 0.3:
                col = hp.mix(col, "OxideDark", 0.3)
            col = hp.mix(col, GRIME, grime_amount(pos, 0.5) * grime)
            attr.data[li].color_srgb = (*col, 1.0)


def rivet(a, centre, axis, radius=0.0029, height=0.0014, sides=8):
    """A low domed rivet head (open underneath: the base is buried 1 mm in the part), on a face whose outward
    normal is +X (axis > 0) or -X."""
    bm = bmesh.new()
    s = 1 if axis > 0 else -1
    c = Vector(centre)
    base, rim = [], []
    for k in range(sides):
        ang = 2 * math.pi * (k + 0.5) / sides
        y, z = math.cos(ang) * radius, math.sin(ang) * radius
        base.append(bm.verts.new(V(c.x - s * 0.0010, c.y + y, c.z + z)))
        rim.append(bm.verts.new(V(c.x + s * 0.0004, c.y + y, c.z + z)))
    apex = bm.verts.new(V(c.x + s * (height + 0.0002), c.y, c.z))
    for k in range(sides):
        j = (k + 1) % sides
        bm.faces.new((base[k], base[j], rim[j], rim[k]))
        bm.faces.new((rim[k], rim[j], apex))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # recalc can't orient an open shell reliably: make every face point away from the rivet's axis/base.
    for f in bm.faces:
        out = f.calc_center_median() - V(c.x - s * 0.003, c.y, c.z)
        if f.normal.dot(out) < 0:
            f.normal_flip()
    ob = a._finish(bm, Matrix.Identity(4), RIVET, None, 0.0, 1, 0.0, False, False, 40, 0)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        top = abs(p.normal.x) > 0.75
        for li in p.loop_indices:
            attr.data[li].color_srgb = (*(RIVET_WORN if top else RIVET), 1.0)
    return ob


def build_rivets(a):
    for ry in (() if HORROR else (0.031, 0.0, -0.029)):     # (horror: the grip rivets are under the tape)
        zc = (table(GRIP_TOP, ry) + table(GRIP_BOTTOM, ry)) / 2 + 0.0008
        x = table(GRIP_HALF, ry)
        for s in (-1, 1):
            rivet(a, (s * x, ry, zc), s)
    gy = (GUARD_Y0 + GUARD_Y1) / 2 + 0.0004
    for s in (-1, 1):
        rivet(a, (s * GUARD_HALF, gy, -0.0012), s, radius=0.0024, height=0.0011)


# =================================================================================================================
# Horror layer (docs/art/HORROR-LAYER.md); only built without 'plain'
# =================================================================================================================

TAPE_BANDS = 5
TAPE_TILT = 0.22          # the wrap runs diagonally: each turn's edge leans forward at the top


def grip_dims(y):
    """The straight grip section under the tape (the loft is linear between its two stations)."""
    f = clamp01((y - TAPE_Y0) / (TAPE_Y1 - TAPE_Y0))
    zt = lerp(table(GRIP_TOP, TAPE_Y0), table(GRIP_TOP, TAPE_Y1), f)
    zb = lerp(table(GRIP_BOTTOM, TAPE_Y0), table(GRIP_BOTTOM, TAPE_Y1), f)
    xo = lerp(table(GRIP_HALF, TAPE_Y0), table(GRIP_HALF, TAPE_Y1), f)
    return zt, zb, xo


def build_tape(a):
    """Greasy cloth tape wrapped over the scales: one closed loft of overlapping turns (each turn thickens toward
    its end, the next starts under it: a 0.5 mm ledge), leaning diagonally, lumpy, soaked with fat."""
    bm = bmesh.new()
    W = (TAPE_Y1 - TAPE_Y0) / TAPE_BANDS
    rings = []
    for k in range(TAPE_BANDS):
        y0 = TAPE_Y0 + k * W
        for y, th, tilted in ((y0, 0.00042 + 0.00006 * ((k * 7) % 3), k > 0),
                              (y0 + W, 0.00102 + 0.00012 * ((k * 5) % 3), k < TAPE_BANDS - 1)):
            zt, zb, xo = grip_dims(y)
            c = CHAMFER + th * 0.586
            pts = [(xo + th - c, zt + th), (xo + th, zt + th - c), (xo + th, zb - th + c), (xo + th - c, zb - th),
                   (-(xo + th - c), zb - th), (-(xo + th), zb - th + c), (-(xo + th), zt + th - c),
                   (-(xo + th - c), zt + th)]
            ring = []
            for x, z in pts:
                lump = noise.noise(Vector((x * 300, y * 260, z * 300)) + Vector((1.7, 4.2, k * 3.3))) * 0.00013
                sx = 1 if x > 0 else -1
                sz = 1 if z > (zt + zb) / 2 else -1
                ring.append(bm.verts.new(V(x + sx * lump * 0.7, y + (TAPE_TILT * z if tilted else 0.0),
                                           z + sz * lump * 0.7)))
            rings.append(ring)
    n = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = a._finish(bm, Matrix.Identity(4), wh.DIRTY, None, 0.0, 1, 0.0, False, False, 40, 0)
    tape_base = hp.col("#ABA493")                        # once off-white cloth tape
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        step = abs(p.normal.y) > 0.6
        c = R(p.center)
        f = noise.noise(c * 55.0 + Vector((6.0, 1.5, 3.3)))           # per face: which stain this patch has
        face_col = hp.mix(tape_base, "#C9B06C", 0.85) if f > 0.18 else tape_base   # patches soaked yellow with fat
        for li, pos in corner_positions(me, p):
            n1 = noise.noise(pos * 90.0 + Vector((2.2, 8.1, 0.4)))
            col = hp.mix(face_col, "#C9B06C", clamp01(n1 * 0.9) * 0.4)
            col = hp.mix(col, GRIME, clamp01(-n1 * 0.9 - 0.1) * 0.45)
            if step:
                col = hp.mix(col, GRIME, 0.5)                                   # dirt packed at each turn's edge
            attr.data[li].color_srgb = (*col, 1.0)
    return ob


def blade_x(y, z):
    """|x| of the blade surface at (y, z): the flat, or the edge grind below grind_z."""
    t = thick(y) / 2
    zg, ze = grind_z(y), edge_z(y)
    if z >= zg:
        return t
    return t * clamp01((z - ze) / max(1e-6, zg - ze))


def guard_front(z):
    return 0.0628 + (z + 0.0418) * (0.0620 - 0.0628) / (0.0228 + 0.0418)


# Hardened tallow packed into the guard corners: (z, out along the guard face, along the blade), in mm.
FILLETS = {-1: [(-0.0190, 0.6, 1.0), (-0.0225, 2.4, 5.0), (-0.0270, 4.0, 8.8), (-0.0320, 5.0, 11.5),
                (-0.0365, 5.4, 12.0), (-0.0395, 5.0, 10.5), (None, 3.4, 7.5)],
           1: [(-0.0115, 0.4, 0.5), (-0.0190, 2.4, 2.9), (-0.0270, 2.3, 2.8), (-0.0318, 0.6, 0.8)]}


def quillon_top(y):
    """z of the forward quillon's top edge in front of the guard face."""
    return table([(0.0628, -0.0418), (0.0690, -0.0458)], y)


def build_fillet(a, side):
    """A lumpy mass of hardened fat slumped into the corner between the guard's front face and the blade flat:
    thin at the top, thickest at the bottom where it settles on the quillon. Its hidden faces are sunk 0.2 mm into
    the guard, the blade and the quillon; the exposed side is two convex facets."""
    bm = bmesh.new()
    rings = []
    for k, (z, am, bmm) in enumerate(FILLETS[side]):
        A, Bb = am / 1000.0, bmm / 1000.0
        zz = -0.0410 if z is None else z
        yf = guard_front(zz)
        xs, xb = blade_x(yf, zz), blade_x(yf + Bb, zz)
        w = 0.12 * math.sin(k * 2.3 + side)
        pts = [(xs - 0.0002, yf - 0.0002), (xs + A, yf - 0.0002), (xs + A * (0.8 + w * 0.3), yf + Bb * 0.38),
               (xs + A * 0.42, yf + Bb * (0.8 + w * 0.2)), (xb - 0.0002, yf + Bb)]
        if z is None:      # the foot: follows the quillon top, sunk into it
            ring = [V(side * x, y, quillon_top(max(y, 0.0628)) - 0.0002) for x, y in pts]
        else:
            ring = [V(side * x, y, z) for x, y in pts]
        rings.append([bm.verts.new(p) for p in ring])
    m = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(m):
            j = (i + 1) % m
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = a._finish(bm, Matrix.Identity(4), wh.AGED, None, 0.0, 1, 0.0, False, False, 40, 0)
    wh.paint_tallow(ob, seed=3 + side, scale=WS, low_axis=(0, 0, -1))
    return ob


TOOTH_Z = -0.0315


def build_tooth(a):
    """One small molar set in the tallow of the mark-side corner, half sunk in the lump's face: crown pointing down
    and forward, roots up into the wax, so its profile (cusps and two roots) reads from the side and from first
    person."""
    yf = guard_front(TOOTH_Z)
    xs = blade_x(yf, TOOTH_Z)
    A = 5.1 / 1000.0
    centre = V(-(xs + A * 0.96), yf + 0.0036, TOOTH_Z + 0.0004)
    crown = Vector((-0.22, 0.90, -0.38))
    lateral = Vector((0.0, 0.38, 0.92))
    bm, on_crown = wh.molar(centre, crown, lateral, 0.0052 * WS, 0.0038 * WS, 0.0040 * WS, 0.0058 * WS, splay=0.22)
    ob = a._finish(bm, Matrix.Identity(4), wh.TOOTH, None, 0.0, 1, 0.0, False, False, 40, 0)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        col = hp.mix(wh.TOOTH, wh.AGED, 0.18) if on_crown(p.center) else hp.col(wh.ROOT)
        for li in p.loop_indices:
            attr.data[li].color_srgb = (*col, 1.0)
    return ob


def build_guard_drip(a):
    """Fat that ran down the guard's mark side from under its rivet."""
    bm = wh.drip(V(-GUARD_HALF, 0.0583, -0.0042), (0, 0, -1), (-1, 0, 0), 0.0165 * WS, 0.0026 * WS, 0.0008 * WS,
                 bead=1.4, sink=0.0004 * WS, arc=2)
    ob = a._finish(bm, Matrix.Identity(4), wh.AGED, None, 0.0, 1, 0.0, False, False, 40, 0)
    wh.paint_tallow(ob, seed=11, base=wh.FRESH, scale=WS, low_axis=(0, 0, -1))
    return ob


STENCIL = "RETURN ON DEATH"
STENCIL_Y, STENCIL_Z, STENCIL_CAP = 0.1045, -0.0086, 0.0026


def build_stencil(a, lift=0.0003):
    """Company property marking under the T<>S mark, stencilled in white paint: flat glyphs 0.3 mm off the flat
    (outside the audit's plane tolerance at this scale; far below anything the depth buffer can mix up)."""
    side = -1
    n = Vector((side, -TAPER, 0.0)).normalized()
    right = -Vector((side * TAPER, 1.0, 0.0)).normalized()      # reads toward the grip, like the mark
    up = n.cross(right).normalized()
    o = Vector((side * thick(STENCIL_Y) / 2, STENCIL_Y, STENCIL_Z)) + n * lift
    polys, width = wh.text_polys(STENCIL, STENCIL_CAP, gap=0.8)
    bm = bmesh.new()
    for poly in polys:            # triangulated flat in millimetres (bmesh's ear clipping is unreliable at 1e-5)
        bm.faces.new([bm.verts.new((px * 1000.0, py * 1000.0, 0.0)) for px, py in poly])
    bm.normal_update()                 # triangulate projects with the face normals: new faces have none yet
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for v in bm.verts:
        v.co = (o + right * (v.co.x / 1000.0) + up * (v.co.y / 1000.0)) * WS
    ob = a._finish(bm, Matrix.Identity(4), "CompanyWhite", None, 0.0, 1, 0.0, False, False, 40, 0)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        if p.normal.dot(n) < 0:
            print("[severance] stencil face points into the blade!")
        k = noise.noise(R(p.center) * 900.0 + Vector((4.0, 2.0, 7.0)))
        col = hp.mix("CompanyWhite", FLAT, clamp01(0.1 + k * 0.9))           # worn paint: some strokes rubbed thin
        for li in p.loop_indices:
            attr.data[li].color_srgb = (*col, 1.0)
    print(f"[severance] stencil '{STENCIL}' {width * 1000:.1f} mm long")
    return ob


STICKER_D = 0.0068                   # the Mr. Wick sticker on the pommel end (the tiny emblem)
PEEL = (0.7071, -0.7071, 0.31)       # keeps a*s + b*t <= c stuck down; the corner beyond it (lower right) peels up
STICKER_COLOURS = wh.WICK_COLOURS if HORROR else {}


def sticker_frame(rear_y, cz):
    """Pommel end, uniform working scale: s = +X, t = +Z, h = -Y (out of the end face)."""
    return Matrix(((WS, 0, 0, 0), (0, 0, -WS, rear_y * WS), (0, WS, 0, cz * WS), (0, 0, 0, 1)))


def sticker_layers():
    layers = wh.wick_layers(peel=PEEL, n=12, tiny=True)
    return [([(x * STICKER_D, y * STICKER_D) for x, y in pts], key) for pts, key in layers]


def build_flap(a, rear_y, cz):
    a_, b_, c_ = PEEL
    poly = wh.clip_halfplane(wh.circle(0, 0, 0.5, 12), -a_, -b_, -c_)
    hinge = [p for p in poly if abs(a_ * p[0] + b_ * p[1] - c_) < 1e-6]
    poly = [(x * STICKER_D, y * STICKER_D) for x, y in poly]
    ha, hb = [(x * STICKER_D, y * STICKER_D) for x, y in hinge[:2]]
    bm = wh.flap(poly, ha, hb, 62.0, sticker_frame(rear_y, cz), 0.0, 0.00022)
    ob = a._finish(bm, Matrix.Identity(4), wh.PAPER, None, 0.0, 1, 0.0, False, False, 40, 0)
    wh.paint_design(ob, STICKER_COLOURS, ["rim", "back"], seed=5, scale=WS)
    return ob


# =================================================================================================================
# The knife
# =================================================================================================================

def bake_ao_no_floor(ob, distance, strength):
    """hp.bake_ao without the ground plane (a held knife has nothing under it)."""
    scene = bpy.context.scene
    engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 64
    scene.cycles.device = 'CPU'
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = distance
    hidden = []
    for o in scene.objects:
        if o is not ob and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    me = ob.data
    ao_attr = me.color_attributes.new("AO", 'BYTE_COLOR', 'CORNER')
    for o in scene.objects:
        o.select_set(False)
    me.color_attributes.active_color = ao_attr
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
    c_attr = me.color_attributes["Col"]
    ao_attr = me.color_attributes["AO"]
    for i in range(len(me.loops)):
        a = max(ao_attr.data[i].color[0], 0.35)
        k = 1.0 - strength * (1.0 - a)
        c = c_attr.data[i].color_srgb
        c_attr.data[i].color_srgb = (c[0] * k, c[1] * k, c[2] * k, c[3])
    me.color_attributes.remove(me.color_attributes["AO"])
    me.color_attributes.active_color = me.color_attributes["Col"]
    for o in hidden:
        o.hide_render = False
    scene.render.engine = engine


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def severance():
    a = Asset("severance", seed=4)
    blade = build_blade(a)
    cut_blade(blade)
    parts = {"blade": blade}
    parts["guard"] = build_guard(a)
    parts["grip"] = build_grip(a)
    parts["band"] = build_band(a)
    n_b = len(a.parts)
    parts["butt"] = build_butt(a)
    if HORROR:
        parts["butt flap"] = a.parts[n_b + 1]
        parts["tape"] = build_tape(a)
        parts["tallow left"] = build_fillet(a, -1)
        parts["tallow right"] = build_fillet(a, 1)
        if TOOTH:
            parts["tooth"] = build_tooth(a)
        parts["guard drip"] = build_guard_drip(a)
        parts["stencil"] = build_stencil(a)
    n0 = len(a.parts)
    build_rivets(a)
    for name, p in parts.items():
        print(f"[severance] {name}: {tri_count(p)} tris")
    print(f"[severance] rivets: {sum(tri_count(p) for p in a.parts[n0:])} tris ({len(a.parts) - n0})")

    before = Asset.issues
    ob = a.build(ao=False, gradient=0.0)
    unresolved = Asset.issues - before
    if AO:
        bake_ao_no_floor(ob, 0.012 * WS, 0.6)
    ob.data.transform(Matrix.Scale(1.0 / WS, 4))
    ob.data.update()
    # Collision for a dropped knife (Blender axes, real metres): the bounding box, low and flat (no-stuck safe).
    xs = [v.co.x for v in ob.data.vertices]
    ys = [v.co.y for v in ob.data.vertices]
    zs = [v.co.z for v in ob.data.vertices]
    hp.COLLIDERS[ob.name] = [{"c": [round((min(xs) + max(xs)) / 2, 4), round((min(ys) + max(ys)) / 2, 4),
                                    round((min(zs) + max(zs)) / 2, 4)],
                              "s": [round(max(xs) - min(xs), 4), round(max(ys) - min(ys), 4),
                                    round(max(zs) - min(zs), 4)], "yaw": 0.0}]
    print(f"[severance] TOTAL {tri_count(ob)} tris, {len(ob.data.vertices)} verts; "
          f"size x {max(xs) - min(xs):.4f} y {max(ys) - min(ys):.4f} z {max(zs) - min(zs):.4f} m; "
          f"y from {min(ys):.4f} to {max(ys):.4f}; unresolved z-fight pairs: {unresolved}")
    ob["tris"] = tri_count(ob)
    ob["unresolved"] = unresolved
    return ob


# =================================================================================================================
# Render-only helpers: a placeholder glove, batch 1 props for scale, the first-person rig
# =================================================================================================================

GLOVE = (0.2, 0.21, 0.22)      # CrewModel.Rig
SUIT = (0.55, 0.47, 0.32)      # CrewModel.Suit


def glove():
    """A placeholder gloved fist around the grip (knife model space, real metres). Render only.
    Returns (fist, sleeve)."""
    g = Asset("glove_placeholder", seed=9)
    worn = hp.mix(GLOVE, "CompanyWhite", 0.22)
    # The fist: back of the hand on +X, wrapping under the grip (the finger grooves).
    g.box((0.044, 0.086, 0.058), (0.012, -0.004, -0.010), rot=(0, -8, 0), colour=GLOVE, edge=worn, bevel=0.014,
          segments=3)
    # Curled fingers on the -X side (the side the player sees), one per finger groove: fat, rounded, touching.
    for fy, w in ((0.0365, 0.0215), (0.0145, 0.0215), (-0.0075, 0.021), (-0.0285, 0.019)):
        g.box((0.019, w, 0.040), (-0.0165, fy, -0.012), rot=(0, 10, 0), colour=GLOVE, edge=worn, bevel=0.0085,
              segments=3)
    # Thumb over the top-left, along the spine side, pressing on the index finger.
    g.box((0.021, 0.056, 0.020), (-0.008, 0.025, 0.017), rot=(0, -28, -5), colour=GLOVE, edge=worn, bevel=0.009,
          segments=3)
    fist = g.build(ao=False, gradient=0.0)
    s = Asset("sleeve_placeholder", seed=10)
    s.beam((0.018, -0.052, -0.016), (0.026, -0.084, -0.040), 0.06, colour="TallowOrange", kind='pipe', sides=10)
    s.beam((0.026, -0.078, -0.035), (0.060, -0.33, -0.21), 0.09, colour=SUIT, kind='pipe', sides=10)
    sleeve = s.build(ao=False, gradient=0.0)
    return fist, sleeve


def load_props(names):
    out = {}
    if not os.path.exists(BATCH1):
        return out
    with bpy.data.libraries.load(BATCH1) as (src, dst):
        dst.objects = [n for n in names if n in src.objects]
    for ob in dst.objects:
        if ob is None:
            continue
        bpy.context.scene.collection.objects.link(ob)
        ob.hide_render = True
        out[ob.name] = ob
    return out


def rig(name, objs, matrix):
    """Parents objs to a new empty with the given world matrix."""
    e = hp.link(bpy.data.objects.new(name, None))
    e.matrix_world = matrix
    for o in objs:
        o.parent = e
        o.matrix_parent_inverse = Matrix.Identity(4)
    return e


SWAP = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))   # Unity <-> Blender axes (its own inverse)


def unity_to_blender(pos, euler):
    """A Unity local position + Euler (degrees, Unity's Z-X-Y order) -> Blender translation and 3x3 rotation."""
    rx, ry, rz = (math.radians(v) for v in euler)
    ru = Matrix.Rotation(ry, 3, 'Y') @ Matrix.Rotation(rx, 3, 'X') @ Matrix.Rotation(rz, 3, 'Z')
    return SWAP @ Vector(pos), SWAP @ ru @ SWAP


def set_sun(elevation, azimuth, energy=3.5):
    sun = bpy.data.objects.get("Sun")
    sun.rotation_euler = Euler((math.radians(90 - elevation), 0, math.radians(azimuth)), 'XYZ')
    sun.data.energy = energy


def show(objs):
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and o.name != "Ground":
            o.hide_render = o not in objs


def cam_at(name, loc, target, lens=50.0, up=(0, 0, 1)):
    """A camera at loc looking at target, with 'up' as the screen's up direction."""
    d = bpy.data.cameras.new(name)
    d.lens = lens
    d.clip_start = 0.01
    d.clip_end = 2000
    cam = hp.link(bpy.data.objects.new(name, d))
    cam.location = Vector(loc)
    fwd = (Vector(target) - Vector(loc)).normalized()
    right = fwd.cross(Vector(up)).normalized()
    upv = right.cross(fwd).normalized()
    cam.rotation_euler = Matrix((right, upv, -fwd)).transposed().to_euler()
    return cam


def fog_for(cam, target):
    d = (cam.location - Vector(target)).length
    hp.set_fog(d * 2.2, d * 12.0, 0.75)


# =================================================================================================================
# Contact sheet: the renders on image planes with label bars, rendered by an orthographic camera
# =================================================================================================================

def emission_material(name, colour=None, image=None):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nodes, links = m.node_tree.nodes, m.node_tree.links
    nodes.clear()
    em = nodes.new("ShaderNodeEmission")
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(em.outputs[0], out.inputs["Surface"])
    if image is not None:
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = image
        links.new(tex.outputs["Color"], em.inputs["Color"])
    else:
        em.inputs["Color"].default_value = (*hp._lin(hp.col(colour)), 1.0)
    return m


def plane(name, w, h, loc, mat, scene):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.5)
    bmesh.ops.scale(bm, vec=Vector((w, h, 1)), verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    uv = me.uv_layers.new(name="UV")
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = (co.x / w + 0.5, co.y / h + 0.5)
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    ob.location = loc
    scene.collection.objects.link(ob)
    return ob


def contact_sheet(items, path, cols=3, tile_px=640):
    sc = bpy.data.scenes.new("Sheet")
    for engine in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = engine
            break
        except TypeError:
            continue
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.render.filter_size = 0.5
    w = bpy.data.worlds.new("SheetWorld")
    try:
        w.use_nodes = True
    except Exception:
        pass
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs["Color"].default_value = (*hp._lin(hp.col("#141211")), 1.0)
    sc.world = w
    tw, th, gap, bar = 16.0, 9.0, 0.12, 1.05
    rows = (len(items) + cols - 1) // cols
    W = cols * tw + (cols + 1) * gap
    H = rows * th + (rows + 1) * gap
    bar_mat = emission_material("SheetBar", "#231C18")
    txt_mat = emission_material("SheetText", "CompanyWhite")
    font = bpy.data.fonts.load(os.path.join(FONTS, "ChakraPetch-SemiBold.ttf"), check_existing=True)
    for i, (file, label) in enumerate(items):
        r, c = divmod(i, cols)
        x = -W / 2 + gap + tw / 2 + c * (tw + gap)
        y = H / 2 - gap - th / 2 - r * (th + gap)
        img = bpy.data.images.load(os.path.join(OUT, file), check_existing=False)
        plane(f"tile{i}", tw, th, (x, y, 0), emission_material(f"img{i}", image=img), sc)
        plane(f"bar{i}", tw, bar, (x, y - th / 2 + bar / 2, 0.01), bar_mat, sc)
        cu = bpy.data.curves.new(f"lbl{i}", 'FONT')
        cu.body = label
        cu.font = font
        cu.size = 0.62
        cu.align_y = 'CENTER'
        t = bpy.data.objects.new(f"lbl{i}", cu)
        t.location = (x - tw / 2 + 0.35, y - th / 2 + bar / 2 - 0.02, 0.02)
        t.data.materials.append(txt_mat)
        sc.collection.objects.link(t)
    cd = bpy.data.cameras.new("SheetCam")
    cd.type = 'ORTHO'
    cd.ortho_scale = W
    cam = bpy.data.objects.new("SheetCam", cd)
    cam.location = (0, 0, 10)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.resolution_x = int(cols * tile_px + (cols + 1) * tile_px * gap / tw)
    sc.render.resolution_y = int(sc.render.resolution_x * H / W)
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True, scene=sc.name)
    print("rendered", path)


# =================================================================================================================
# Main
# =================================================================================================================

def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    knife = severance()
    fist, sleeve = glove()
    hp.setup_look()
    hp.ground(400.0)
    props = load_props(["drum_red", "supply_crate"])
    drum, crate = props.get("drum_red"), props.get("supply_crate")

    shots = []
    only = next((x[6:].split(",") for x in ARGS if x.startswith("shots=")), None)   # render only these
    labels_h = {
        "side_left.png": "side, left: the mark side (seen in first person)",
        "spine_detail.png": "spine and mark side: part number 0417, T<>S, RETURN ON DEATH",
        "closeup_grip.png": "close-up: fat-soaked cloth tape over the scales, the orange band",
        "closeup_mark.png": "close-up: the tallow lump at the heel, the drip from the guard rivet",
    }

    def shot(cam, file, label):
        if only is not None and file[:-4] not in only:
            return
        hp.render(cam, os.path.join(OUT, file))
        shots.append((file, labels_h.get(file, label) if HORROR else label))

    if "norender" not in ARGS:
        H = 1.25                           # turntable height above the ground
        knife.location = (0, 0, H)
        mid = Vector((0, 0.135, H - 0.01))

        # Side profiles (long lens, close to orthographic).
        show([knife])
        set_sun(30, 215)
        cam = hp.camera("Cam_Left", mid, 1.55, yaw=-90, pitch=0, lens=85)
        fog_for(cam, mid)
        shot(cam, "side_left.png", "side, left: the mark side (seen in first person)")
        set_sun(30, 145)
        cam = hp.camera("Cam_Right", mid, 1.55, yaw=90, pitch=0, lens=85)
        shot(cam, "side_right.png", "side, right")

        set_sun(30, 325)
        cam = hp.camera("Cam_34", mid, 1.05, yaw=-128, pitch=24, lens=70)
        fog_for(cam, mid)
        shot(cam, "three_quarter.png", "3/4 view")

        if not HORROR:
            set_sun(62, 325)
            cam = cam_at("Cam_Top", mid + Vector((0.0, 0.0, 1.25)), mid, lens=85, up=(1, 0, 0))
            fog_for(cam, mid)
            shot(cam, "top.png", "top view")
        set_sun(62, 325)
        sp = Vector((0.0, 0.108, H + 0.012))
        cam = cam_at("Cam_Spine", sp + Vector((-0.11, 0.0, 0.19)), sp, lens=85, up=(0, 0, 1))
        fog_for(cam, sp)
        shot(cam, "spine_detail.png", "spine and mark side: part number 0417, T<>S, dried crust")

        set_sun(30, 325)
        grip_c = Vector((0, 0.01, H - 0.004))
        cam = hp.camera("Cam_Grip", grip_c, 0.36, yaw=-118, pitch=22, lens=70)
        fog_for(cam, grip_c)
        shot(cam, "closeup_grip.png", "close-up: guard, grip, band, lanyard butt")

        cam = hp.camera("Cam_Mark", Vector((0, 0.085, H - 0.008)), 0.26, yaw=-62, pitch=12, lens=70)
        fog_for(cam, grip_c)
        shot(cam, "closeup_mark.png", "close-up: stamped T<>S mark, grime at the guard")

        if HORROR:
            set_sun(32, 250)
            g = Vector((-0.005, 0.068, H - 0.030))
            cam = hp.camera("Cam_Guard", g, 0.14, yaw=-108, pitch=12, lens=70)
            cam.data.clip_start = 0.005
            fog_for(cam, g)
            shot(cam, "closeup_guard.png", "close-up: hardened tallow packed in the guard corner" + (", a molar set in it" if TOOTH else ""))
            set_sun(34, 215)
            b = Vector((-0.003, 0.128, H + 0.001))
            cam = hp.camera("Cam_Blade", b, 0.34, yaw=-84, pitch=8, lens=70)
            fog_for(cam, b)
            shot(cam, "closeup_blade.png", "close-up: RETURN ON DEATH under the mark, light scratches")
            set_sun(35, 330)
            pm = Vector((0.0, -0.081, H - 0.0032))
            cam = hp.camera("Cam_Pommel", pm + Vector((0.0, 0.0, -0.002)), 0.075 if "zoom" in ARGS else 0.085, yaw=-12, pitch=12, lens=70)
            cam.data.clip_start = 0.005
            fog_for(cam, pm)
            shot(cam, "closeup_pommel.png", "close-up: Mr. Wick sticker on the pommel, a corner peeling")

        # First person: the game camera (75 deg vertical FOV, eye 1.62 m) looking along +Y; the knife at the
        # code knife's rest pose (WeaponController.KnifeRestPos/Rot) with this model's grip at the code grip.
        knife.location = (0, 0, 0)
        eye = Vector((0.0, -3.0, 1.62))
        pos, rot = unity_to_blender((0.2, -0.17, 0.4), (-8.0, -14.0, -38.0))
        grip_off = SWAP @ Vector((0.0, -0.012, 0.0))
        fp_matrix = Matrix.Translation(eye + pos) @ rot.to_4x4() @ Matrix.Translation(grip_off)
        fp = rig("FP", [knife, fist, sleeve], fp_matrix)

        def fp_props():
            if drum is not None:
                drum.location = (-0.9, 1.6, 0)
                drum.rotation_euler = (0, 0, 0)
            if crate is not None:
                crate.location = (1.4, 3.2, 0)
                crate.rotation_euler = (0, 0, math.radians(-20))
            show([knife, fist, sleeve] + list(props.values()))

        fp_props()
        cd = bpy.data.cameras.new("Cam_FP")
        cd.sensor_fit = 'VERTICAL'
        cd.angle_y = math.radians(75)
        cd.clip_start = 0.03
        cd.clip_end = 2000
        cam_fp = hp.link(bpy.data.objects.new("Cam_FP", cd))
        cam_fp.location = eye
        cam_fp.rotation_euler = (math.radians(90 - 6), 0, 0)    # looking slightly down, like walking
        set_sun(30, 325)
        hp.set_fog(12.0, 140.0, 0.85)
        shot(cam_fp, "first_person.png", "first person (game FOV 75, code rest pose, placeholder glove)")

        # Held small: in a crewmate's fist at hip height, tip forward and down; seen at 3 m and at 10 m.
        hand = Vector((0.0, 0.0, 0.95))
        fp.matrix_world = Matrix.Translation(hand) @ Euler((math.radians(-28), math.radians(8), 0)).to_matrix().to_4x4()
        if drum is not None:
            drum.location = (0.9, 1.6, 0)
        if crate is not None:
            crate.location = (-1.3, 2.4, 0)
            crate.rotation_euler = (0, 0, math.radians(15))
        show([knife, fist] + list(props.values()))
        cam = hp.camera("Cam_Held3", hand + Vector((0, 0.1, 0.0)), 3.0, yaw=-62, pitch=8, lens=50)
        hp.set_fog(6.0, 60.0, 0.8)
        shot(cam, "held_3m.png", "in a crewmate's fist, 3 m")
        cam = hp.camera("Cam_Held10", hand + Vector((0, 0.1, 0.0)), 10.0, yaw=-62, pitch=5, lens=50)
        hp.set_fog(14.0, 90.0, 0.8)
        shot(cam, "held_10m.png", "in a crewmate's fist, 10 m")

        # Scale check: lying on a batch 1 supply crate, next to a drum (0.88 m).
        if crate is not None and not HORROR:
            fp.matrix_world = Matrix.Identity(4)
            knife.parent = None
            crate.location = (0, 0, 0)
            crate.rotation_euler = (0, 0, 0)
            bpy.context.view_layer.update()
            top = max((crate.matrix_world @ Vector(c)).z for c in crate.bound_box)
            knife.rotation_euler = (0, math.radians(90), math.radians(72))
            knife.location = (0, 0, 0)
            bpy.context.view_layer.update()
            low = min((knife.matrix_world @ v.co).z for v in knife.data.vertices)
            knife.location = (0.02, -0.05, top - low + 0.0005)
            if drum is not None:
                drum.location = (0.95, 0.25, 0)
            show([knife, crate] + ([drum] if drum is not None else []))
            tgt = Vector((0.25, 0.0, top - 0.1))
            cam = hp.camera("Cam_Scale", tgt, 2.1, yaw=-24, pitch=30, lens=45)
            hp.set_fog(5.0, 60.0, 0.8)
            shot(cam, "scale_check.png", "scale: on a supply crate, next to a 0.88 m drum")
            knife.rotation_euler = (0, 0, 0)
            knife.location = (0, 0, 0)
            knife.parent = fp
            knife.matrix_parent_inverse = Matrix.Identity(4)

        # Dusk first person: the dread version of the same frame.
        fp.matrix_world = fp_matrix
        fp_props()
        hp.set_mood(light=(0.95, 0.6, 0.46), shadow=(0.3, 0.27, 0.4), haze="#5A3227", sky_top="#3E2520",
                    fog=(3.0, 40.0, 0.97), sun_colour=(1.0, 0.4, 0.26), sun_energy=1.3, sun_elevation=5, world=0.5)
        shot(cam_fp, "first_person_dusk.png", "first person at dusk")

        if "nosheet" not in ARGS and only is None:
            order = ["side_left.png", "side_right.png", "three_quarter.png", "top.png", "spine_detail.png",
                     "closeup_grip.png", "closeup_mark.png", "first_person.png", "first_person_dusk.png",
                     "held_3m.png", "held_10m.png", "scale_check.png"]
            if HORROR:
                order = ["side_left.png", "side_right.png", "three_quarter.png", "closeup_guard.png",
                         "closeup_blade.png", "closeup_pommel.png", "closeup_grip.png", "closeup_mark.png",
                         "spine_detail.png", "first_person.png", "first_person_dusk.png", "held_3m.png"]
            labels = dict(shots)
            items = [(f, labels[f]) for f in order if f in labels]
            items[0] = (items[0][0], f"Combat Knife  |  {knife['tris']} tris, {knife['unresolved']} overlaps  |  "
                                     + items[0][1])
            contact_sheet(items, os.path.join(OUT, "_overview.png"), cols=3)
            if HORROR:
                # Before / after: the previous knife's renders (same cameras) next to the new ones.
                pairs = [(os.path.join(OLD_OUT, "side_left.png"), "before: side, left"),
                         (os.path.join(OUT, "side_left.png"), "after: side, left (horror layer)"),
                         (os.path.join(OLD_OUT, "first_person.png"), "before: first person"),
                         (os.path.join(OUT, "first_person.png"), "after: first person")]
                pairs = [p for p in pairs if os.path.exists(p[0])]
                contact_sheet(pairs, os.path.join(OUT, "before_after.png"), cols=2, tile_px=900)

    if "export" in ARGS:
        # Only on request: writes into the Unity project.
        import json
        os.makedirs(FBX, exist_ok=True)
        knife.parent = None
        knife.matrix_world = Matrix.Identity(4)
        hp.export_fbx(knife, os.path.join(FBX, "severance.fbx"))
        with open(os.path.join(FBX, "colliders_weapons.json"), "w") as fh:
            json.dump({"models": [{"name": "severance", "boxes": hp.COLLIDERS.get("severance", [])}]}, fh, indent=1)
        print("exported severance.fbx")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "weapon_severance.blend"))


main()
