"""
Dross vignettes (docs/WORLD-BIBLE.md sections 4 and 5, docs/DESIGN-V2.md section 8): the props that tell each site's story.
  blender -b -P tools/blender/dross_vignettes.py -- [only=name,name] [noao] [norender] [export]
Group 1 outdoor hero vignettes, group 2 plant tiers, group 3 landmarks (see BUILDERS at the bottom).
Renders go to docs/art/renders/vignettes/ (the .blend next to them). With 'export': FBX to
HazardPay/My project/Assets/_Project/Art/Models/Dross/ and collision boxes merged into colliders_kit.json there.

Axes as the rest of the kit: Blender x right, y forward, z up (the game converts to Unity (x, z, y)); front faces -y.
  * Free-standing models: origin at the base centre, on the ground.
  * Wall pieces (back plane on y = 0, wall behind at +y, origin = bottom centre of the back): mount height is the game's choice.
  * Ground decals (wax pools, ash, lure pad): flat, < 0.1 m tall.
Dressing rules (WORLD-BIBLE 5): no handprints; tally marks only in the Wreck wall (not here); wax only where rendering
happened; teeth/bones only Tier 3 / the Ribcage; defaced posters only Wreck / Tier 2 / quarry barricade.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402
import dross_horror_kit as hk  # noqa: E402  (helpers: loft, tube, flat, printed, wax_blob, drip, candle ...)
import mr_wick as mw  # noqa: E402
import mr_wick_art as wa  # noqa: E402
from dross_horror_kit import (LAYER, bvh_of, ellipse, flat, group_transform, loft, printed, recolour, ribbon_quads,  # noqa: E402
                              slab, stick, tube, wax_blob, drip, ellipsoid, revolve)

ROOT = hk.ROOT
OUT = os.path.join(ROOT, "docs", "art", "renders", "vignettes")
FBX = hk.FBX
ARGS = hk.ARGS
ONLY = hk.ONLY
AO = hk.AO
STENCIL = "World/SairaStencilOne-Regular.ttf"
PAPER = "World/SpecialElite-Regular.ttf"

for _k, _v in {
    "RopeTan": "#B59A6A", "RopeCut": "#E8DDBA", "Foam": "#C7A25E", "Vinyl": "#7A2E28", "Ash": "#3B3532", "Char": "#1C1816",
    "BedA": "#6B7A4A", "BedB": "#8A4A3A", "BedC": "#4F6E7A", "BedD": "#9A8A5A", "Canvas": "#B8AC88",
    "Brass": "#B58A3A", "ClockFace": "#E6DCC0", "Green": "#4E7A4A", "Wood": "#8A6A44", "WoodDark": "#5C4630",
    "WoodPale": "#B89A6C", "Plank": "#A88B5E", "Splinter": "#D8C294", "Paint": "#E9E1CC", "PaintOrange": "#E8742A",
    "LureStain": "#6E3A1E", "LureStain2": "#8E5A22", "Iron": "#2C2A2A", "IronLight": "#4A4644", "FaultRed": "#E0302A",
    "CoatBrown": "#6B4A32", "CoatGrey": "#5E625E", "CoatNavy": "#2E3A4A", "Scarf": "#9A3A2E",
}.items():
    hp.PALETTE.setdefault(_k, _v)


hk.GLYPHS.setdefault('8', [[(0.3, 0.5), (0.05, 0.62), (0.05, 0.88), (0.3, 1), (0.55, 0.88), (0.55, 0.62), (0.3, 0.5), (0.02, 0.35),
                            (0.02, 0.12), (0.3, 0), (0.58, 0.12), (0.58, 0.35), (0.3, 0.5)]])
hk.GLYPHS.setdefault('9', [[(0.55, 0.62), (0.3, 0.5), (0.05, 0.62), (0.05, 0.88), (0.3, 1), (0.55, 0.88), (0.55, 0.5), (0.4, 0.15), (0.15, 0)]])
# =================================================================================================================
# Shared pieces
# =================================================================================================================

def corrugated(length, height, depth=0.045, pitch=0.3):
    """Top-view outline of a corrugated wall along X (ridges facing -Y), extruded up by height."""
    pts = []
    x = -length / 2
    n = max(1, int(length / pitch))
    step = length / n
    for _ in range(n):
        pts += [(x, 0.0), (x + step * 0.18, -depth), (x + step * 0.5, -depth), (x + step * 0.68, 0.0)]
        x += step
    pts.append((length / 2, 0.0))
    pts += [(length / 2, 0.03), (-length / 2, 0.03)]
    return pts


def drum_prof(r=0.29, h=0.88):
    return [(0, 0), (r - 0.02, 0), (r, 0.02), (r, 0.05), (r, h * 0.32), (r + 0.016, h * 0.34), (r, h * 0.36), (r, h * 0.64),
            (r + 0.016, h * 0.66), (r, h * 0.68), (r, h - 0.05), (r + 0.01, h - 0.035), (r - 0.02, h - 0.01), (r - 0.03, h - 0.02),
            (0, h - 0.02)]


def drum(a, loc, yaw=0.0, paint="YardRed", rot=None, crushed=False, rust=0.25, sides=12):
    """An oil drum standing at loc (or with an explicit rot, e.g. (90, 0, yaw) to lie on its side: then loc is its centre)."""
    def squash(bm, rng):
        for v in bm.verts:
            if v.co.z > 0.35:
                v.co.z = 0.35 + (v.co.z - 0.35) * 0.55
                v.co.x *= 1.0 + (v.co.z - 0.35) * 0.5
            v.co.y *= 0.82
            v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.012
    return a.lathe(drum_prof(), loc, rot if rot is not None else (0, 0, yaw), colour=paint, sides=sides, rust=rust,
                   squash=squash if crushed else None)


def jag(cx, cy, rx, ry, n, rng, rough=0.35):
    """A ragged hole outline."""
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        k = 1 + (rng.uniform(0.0, rough) if i % 2 else -rng.uniform(0.0, rough * 0.4))
        pts.append((cx + math.cos(t) * rx * k, cy + math.sin(t) * ry * k))
    return pts


def gnaw(a, part, centre, u, v, rx, ry, rng):
    """A chewed hole in a drum: a bent rim, the dark hole, and tooth scratches round it."""
    bv = bvh_of([part])
    stick(a, bv, centre, u, v, jag(0, 0, rx * 1.3, ry * 1.3, 11, rng, 0.3), 0.003, "Steel", seg=0.02, rings=2)
    stick(a, bv, centre, u, v, jag(0, 0, rx, ry, 11, rng, 0.35), 0.0058, "SocketDark", seg=0.02, rings=2)
    for k in range(3):
        x = (k - 1) * rx * 0.55
        stick(a, bv, centre, u, v, [(x - 0.004, ry * 1.5), (x + 0.004, ry * 1.5), (x + 0.006, ry * 2.7), (x - 0.002, ry * 2.8)],
              0.0098 + 0.0025 * k, "ScratchPale", seg=0.02, rings=1)


def rope(a, pts, r, colour="RopeTan"):
    return tube(a, pts, [r] * len(pts), colour, sides=6, smooth=False)


def post_pipe(a, base, top, r=0.045, colour="Steel", rust=0.4):
    a.beam(base, top, r * 2, colour=colour, kind='pipe', sides=8, rust=rust)


def fence_panel(a, W=3.0, H=2.1, pitch=0.34, post_at=(0.0,), torn=0.0, rng=None):
    """A mesh fence panel along +X from x = 0 (posts at post_at, a top rail, diagonal wire in two layers 8 mm apart)."""
    rng = rng or a.rng
    for x in post_at:
        a.beam((x, 0, 0), (x, 0, H + 0.05), 0.09, colour="Steel", kind='pipe', sides=8, rust=0.4)
    a.beam((0, 0, H - 0.04), (W, 0, H - 0.04), 0.045, colour="Steel", kind='pipe', sides=6, rust=0.4)
    a.beam((0, 0, 0.06), (W, 0, 0.06), 0.012, colour="Steel", kind='pipe', sides=4)
    z0, z1 = 0.08, H - 0.08
    c = -W - H
    while c < W + H:
        for slope in (1, -1):
            cc = c if slope == 1 else c + H
            xs = sorted([(z0 - cc) / slope, (z1 - cc) / slope])
            xa, xb = max(0.0, xs[0]), min(W, xs[1])
            if xb - xa > 0.04:
                off = 0.0 if slope == 1 else 0.008
                if torn and rng.random() < torn:
                    continue
                a.beam((xa, off, slope * xa + cc), (xb, off, slope * xb + cc), 0.012, colour="Steel", kind='pipe', sides=4)
        c += pitch * math.sqrt(2)


def stencil_glyph_S(w, h, t, g=0.035):
    """An 'S' as stencil bars with bridges (gaps g): polygons in a w x h box, bar thickness t."""
    m0, m1 = h / 2 - t / 2, h / 2 + t / 2
    return [
        [(0, h - t), (w, h - t), (w, h), (0, h)],                         # top
        [(0, m1 + g), (t, m1 + g), (t, h - t - g), (0, h - t - g)],        # upper left
        [(0, m0), (w, m0), (w, m1), (0, m1)],                              # middle
        [(w - t, t + g), (w, t + g), (w, m0 - g), (w - t, m0 - g)],        # lower right
        [(0, 0), (w, 0), (w, t), (0, t)],                                  # bottom
    ]


def stencil_glyph_O(w, h, t, g=0.035):
    return [
        [(t * 0.5 + g, h - t), (w - t * 0.5 - g, h - t), (w - t * 0.5 - g, h), (t * 0.5 + g, h)],
        [(t * 0.5 + g, 0), (w - t * 0.5 - g, 0), (w - t * 0.5 - g, t), (t * 0.5 + g, t)],
        [(0, t + g), (t, t + g), (t, h - t - g), (0, h - t - g)],
        [(w - t, t + g), (w, t + g), (w, h - t - g), (w - t, h - t - g)],
    ]


def shift(polys, dx, dy):
    return [[(x + dx, y + dy) for x, y in p] for p in polys]


def ptext(a, s, font, cap, centre, right, up, lift, colour, max_w=None, angle=28.0):
    """Like hk.printed, but with the glyph outlines simplified harder (typewriter fonts are expensive): angle is the
    dissolve limit in degrees."""
    if font not in hk._fonts:
        hk._fonts[font] = bpy.data.fonts.load(os.path.join(hk.FONTS, font))
    cu = bpy.data.curves.new("_txt", 'FONT')
    cu.body = s
    cu.font = hk._fonts[font]
    cu.size = cap / 0.7
    cu.resolution_u = 1
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    ob = hp.link(bpy.data.objects.new("_txt", cu))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), verts=bm.verts[:], edges=bm.edges[:])
    if max_w:
        xs = [v.co.x for v in bm.verts]
        w = max(xs) - min(xs)
        if w > max_w:
            bmesh.ops.scale(bm, vec=Vector((max_w / w, max_w / w, 1.0)), verts=bm.verts)
    r, u = Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    m = Matrix(((r.x, u.x, n.x, 0), (r.y, u.y, n.y, 0), (r.z, u.z, n.z, 0), (0, 0, 0, 1)))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre) + n * lift) @ m, verts=bm.verts)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.normal_update()
        if f.normal.dot(n) < 0:
            f.normal_flip()
    return hk._mk(a, bm, colour)


def broken_board(a, x0, z0, w, h, thick, y_back, rng, colour, top=False, right=False, left=False, jag=0.05):
    """A flat board in the x-z plane (x0, z0 = its lower left; thickness extends to -y from y_back), with a snapped, jagged end
    where asked: that is what 'broken from the other side' looks like."""
    def edge(p, q, n):   # a jagged line from p to q (n teeth), offsets along the edge's normal
        pts = []
        for k in range(1, n):
            t = k / n
            nx, nz = (q[1] - p[1]), -(q[0] - p[0])
            ln = math.hypot(nx, nz) or 1.0
            off = rng.uniform(-jag, jag) * (1 if k % 2 else -1)
            pts.append((p[0] + (q[0] - p[0]) * t + nx / ln * off, p[1] + (q[1] - p[1]) * t + nz / ln * off))
        return pts
    bl, br, tr, tl = (0, 0), (w, 0), (w, h), (0, h)
    poly = [bl, br]
    if right:
        poly += edge(br, tr, 4)
    poly.append(tr)
    if top:
        poly += edge(tr, tl, 3)
    poly.append(tl)
    if left:
        poly += edge(tl, bl, 4)
    return a.prism(poly, thick, loc=(x0, y_back, z0), rot=(90, 0, 0), colour=colour, bevel=0.004, centered=False, rust=0.04)


def jitter(polys, rng, amt=0.012):
    """Hand-painted: each shape nudged and nudged a hair off true as a whole (rectangles stay rectangles)."""
    out = []
    for p in polys:
        dx, dy = rng.uniform(-amt, amt), rng.uniform(-amt, amt)
        out.append([(x + dx, y + dy) for x, y in p])
    return out


def corner_plate(a, x, z, w, h, t, colour, y=0.0):
    a.box((w, t, h), (x, y - t / 2, z), colour=colour, bevel=min(0.01, t * 0.4))


def glow_lamp_light_positions(ob):
    return None


# =================================================================================================================
# 1. Container Yard hero: the hanging container (WORLD-BIBLE 4.2)
# =================================================================================================================

CONT_L, CONT_W, CONT_H = 6.06, 2.44, 2.59


def container_body(a, paint="YardTeal", rust=0.25):
    """The shipping container with its +X end open (doors added separately). z from 0 to H."""
    L, W, H = CONT_L, CONT_W, CONT_H
    frame = hp.shade(paint, 0.82)
    post, rail = 0.17, 0.15
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((post, post, H - 0.2), (sx * (L / 2 - post / 2), sy * (W / 2 - post / 2), 0.1), colour=frame, origin='bottom', rust=rust)
            for z in (0.09, H - 0.09):
                a.box((0.22, 0.22, 0.18), (sx * (L / 2 - 0.1), sy * (W / 2 - 0.1), z), colour="Gunmetal", bevel=0.02)
    for sy in (-1, 1):
        for z in (0.09, H - rail / 2):
            a.box((L - 0.4, rail, rail * (1.4 if z < 1 else 1)), (0, sy * (W / 2 - rail / 2), z), colour=frame, rust=rust)
    for sx in (-1, 1):
        for z in (0.09, H - rail / 2):
            a.box((rail, W - 0.4, rail), (sx * (L / 2 - rail / 2), 0, z), colour=frame, rust=rust)
    wall_h = H - 0.3
    for sy in (-1, 1):
        a.prism(corrugated(L - 0.34, wall_h), wall_h, loc=(0, sy * (W / 2 - 0.06), 0.15), rot=(0, 0, 0 if sy < 0 else 180),
                colour=paint, bevel=0, rust=rust, centered=False)
    a.prism(corrugated(W - 0.34, wall_h, 0.04, 0.34), wall_h, loc=(-L / 2 + 0.06, 0, 0.15), rot=(0, 0, -90), colour=paint,
            bevel=0, rust=rust, centered=False)
    a.box((L - 0.3, W - 0.3, 0.06), (0, 0, H - 0.08), colour=paint, rust=rust * 1.3, dent=0.03, bevel=0.01)
    a.box((L - 0.3, W - 0.3, 0.12), (0, 0, 0.12), colour="OxideDark", bevel=0.01)
    a.box((L - 0.5, W - 0.42, H - 0.45), (0, 0, 0.2), colour="OilBlack", origin='bottom', bevel=0.0)
    # Company plate on the -Y side (orange with a white band), as the rest of the yard's containers.
    a.box((1.1, 0.03, 0.55), (-1.6, -W / 2 + 0.005, 1.7), colour="TallowOrange", edge="CompanyWhite", bevel=0.01)
    a.box((1.0, 0.035, 0.12), (-1.6, -W / 2 + 0.003, 1.62), colour="CompanyWhite", bevel=0.0)
    for sy in (-1, 1):
        a.streaks((-L / 2 + 0.3, sy * (W / 2 - 0.012), H - 0.16), (1, 0, 0), (0, 0, -1), (0, sy, 0), L - 0.6, 9, length=(0.3, 1.3))


def burst_leaf(a, side, hinge_extra, phi_deg, twist, droop, paint="YardTeal", rust=0.3, crack=True):
    """One container door leaf, wrenched outwards. The leaf's hinge edge is at the door post; phi is the heading of the
    leaf (degrees from +X, positive towards +Y), twist about its length, droop of its free end (positive = down)."""
    L, W, H = CONT_L, CONT_W, CONT_H
    leaf_w = (W - 0.34) / 2
    wall_h = H - 0.3
    hinge = Vector((L / 2 - 0.04, side * (W / 2 - 0.17), 0.0)) + Vector(hinge_extra)
    i0 = len(a.parts)
    # leaf built with its hinge edge at the origin, length along +X, ridges towards -Y, standing on z = 0
    a.prism(corrugated(leaf_w, wall_h, 0.03, 0.26), wall_h, loc=(leaf_w / 2, 0, 0.15), rot=(0, 0, 0), colour=paint, bevel=0,
            rust=rust, centered=False)
    for u in (leaf_w * 0.28, leaf_w * 0.72):   # locking bars with handles
        a.cyl(0.03, wall_h + 0.05, (u, -0.07, 0.12), colour="Gunmetal", sides=8, bevel=0)
        a.box((0.1, 0.05, 0.32), (u, -0.11, 1.05), colour="Gunmetal", bevel=0.01)
    for z in (0.35, 1.45, 2.25):   # hinge knuckles, one pair torn out
        a.cyl(0.035, 0.16, (0.0, -0.05, z), colour="Gunmetal", sides=8, bevel=0, origin='center')
    if crack:   # the burst edge: a jagged split of torn sheet along the free edge
        for k in range(5):
            z = 0.4 + k * 0.5
            a.box((0.1, 0.05, 0.22), (leaf_w - 0.03, -0.03, z), rot=(0, 0, 14 * (k % 2 * 2 - 1)), colour="OxideDark", bevel=0.0)
    M = (Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(phi_deg), 4, 'Z') @ Matrix.Rotation(math.radians(twist), 4, 'X')
         @ Matrix.Rotation(math.radians(droop), 4, 'Y'))
    group_transform(a, i0, M)


def wax_curtain(a, sill, rng, width=2.1, base_x=0.5, ground=0.0):
    """A thick curtain of hardened tallow poured from the sill to the ground: parallel fluted runs, a lip at the top,
    a pool at the foot. All in world coordinates (sill = the doorway's lower centre)."""
    top = sill.z
    n = 11
    cols = ["Tallow", "TallowAged", "Tallow", "TallowAged", "TallowDirty"]
    for i in range(n):
        y = -width / 2 + width * (i + 0.5) / n + rng.uniform(-0.03, 0.03)
        short = False
        bot = ground + 0.12 if not short else rng.uniform(0.9, 1.6)
        steps = 7
        pts, rad = [], []
        for k in range(steps):
            t = k / (steps - 1)
            z = top + 0.05 - (top + 0.05 - bot) * t
            x = sill.x + 0.18 + base_x * (t ** 1.7) + rng.uniform(-0.02, 0.02)
            pts.append((x, y + math.sin(t * 5 + i) * 0.015, z))
            r0 = 0.2 + rng.uniform(-0.02, 0.03)
            rad.append(r0 * (1.0 + 0.22 * math.sin(t * 9 + i * 1.7) * 0.5 + (0.45 * t ** 3 if not short else -0.4 * t ** 2)))
        tube(a, pts, rad, cols[i % len(cols)], sides=6)
    # the lip: wax spilled over the whole sill
    lip = [(sill.x - 0.35, y, top - 0.05) for y in (-1.05, 1.05)]
    a.box((0.55, 2.15, 0.34), (sill.x - 0.03, 0, top + 0.12), colour="Tallow", bevel=0.09, segments=2, rust=0.0)
    # drips weeping off the container wall beside the doors
    for sy in (-1, 1):
        for k in range(3):
            drip(a, (sill.x - 0.55 - k * 0.45, sy * (CONT_W / 2 + 0.01), top + 0.7), rng.uniform(0.3, 0.8), 0.016, "Tallow")
    return None


def vignette_hanging_container(name, seed=201):
    a = Asset(name, seed)
    rng = a.rng
    L, W, H = CONT_L, CONT_W, CONT_H
    i0 = len(a.parts)
    container_body(a)
    # The doors (+X end), burst outwards from inside: one flung back against the side, one torn off its lower hinge.
    burst_leaf(a, -1, (0.0, 0.0, 0.0), -128.0, 8.0, 0.0)
    burst_leaf(a, +1, (0.0, 0.0, 0.0), 52.0, -26.0, 22.0, crack=True)
    # tilt the whole box so it hangs askew, doors end dropped
    tilt = math.radians(6.0)
    CZ = 3.66
    M = Matrix.Translation((0, 0, CZ)) @ Matrix.Rotation(tilt, 4, 'Y') @ Matrix.Translation((0, 0, -H / 2))
    group_transform(a, i0, M)

    def at(p):
        return M @ Vector(p)

    # Slings from the four top corner castings to a hook block, then the hoist cables up to 9.0 m.
    block_z = 7.7
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = at((sx * (L / 2 - 0.1), sy * (W / 2 - 0.1), H + 0.02))
            a.beam(c, (0, sy * 0.1, block_z - 0.28), 0.06, colour="OilBlack", kind='pipe', sides=6, rust=0.3)
            a.cyl(0.075, 0.12, c - Vector((0, 0, 0.02)), colour="Steel", sides=8, bevel=0.0)   # shackle at the corner
    a.box((0.95, 0.55, 0.55), (0, 0, block_z), colour="YardYellow", bevel=0.05, rust=0.4)
    a.cyl(0.2, 0.62, (0, 0, block_z), rot=(90, 0, 0), colour="Steel", sides=10, bevel=0.0, origin='center')
    for sy in (-1, 1):
        a.beam((0, sy * 0.11, block_z + 0.28), (0, sy * 0.11, 9.0), 0.07, colour="Gunmetal", kind='pipe', sides=6, rust=0.35)
    a.box((0.34, 0.4, 0.16), (0, 0, 9.08), colour="Steel", bevel=0.02)
    # The wax curtain from the doorway to the floor, and a pool.
    sill = at((L / 2 - 0.1, 0.0, 0.2))
    wax_curtain(a, sill, rng)
    wax_blob(a, sill.x + 0.85, 0.0, 1.55, 1.65, 0.075, "TallowAged", z0=-0.02, sides=18, rot=0.3)
    wax_blob(a, sill.x + 1.9, 0.65, 0.7, 0.5, 0.055, "Tallow", z0=-0.03, sides=12, rot=1.0)
    wax_blob(a, sill.x + 1.5, -0.95, 0.65, 0.45, 0.05, "TallowDirty", z0=-0.04, sides=12, rot=2.2)
    # Drums with gnawed holes below, round the curtain's foot (the drums are full of fat: it is why they nest in them).
    for (x, y, yaw, tip) in ((sill.x + 1.95, -1.05, 25, False), (sill.x + 2.0, 1.25, -40, False), (sill.x + 3.1, 0.15, 70, True)):
        if not tip:
            d = drum(a, (x, y, 0), yaw, paint=rng.choice(["YardRed", "YardRed", "YardYellow"]))
            c = Vector((x, y, 0)) + Vector((-math.sin(math.radians(yaw)) * 0.0, -0.29, 0.5))
            gnaw(a, d, (x - 0.0, y - 0.29 * math.cos(math.radians(yaw)) - 0.0, 0.48), (1, 0, 0), (0, 0, 1), 0.08, 0.07, rng)
            drip(a, (x - 0.02, y - 0.29, 0.43), 0.28, 0.012, "Tallow")
        else:
            d = drum(a, (x, y, 0.3), rot=(90, 0, yaw), paint="YardRed")
            ax = Vector((math.sin(math.radians(yaw)), -math.cos(math.radians(yaw)), 0))
            lid = Vector((x, y, 0.3)) + ax * 0.0
            gnaw(a, d, (x - 0.29, y + 0.0, 0.34), (0, 1, 0), (0, 0, 1), 0.07, 0.06, rng)
    a.collider((sill.x + 0.45, 0, 1.0), (1.1, 2.3, 2.0))
    for (x, y) in ((sill.x + 1.95, -1.05), (sill.x + 2.0, 1.25)):
        a.collider((x, y, 0.55), (0.62, 0.62, 1.1))
    a.collider((sill.x + 3.1, 0.15, 0.55), (0.62, 0.9, 1.1), 70)
    return a.build(ao=AO, ao_distance=0.8)


# ---- forklift with its seat torn open -------------------------------------------------------------------------------

def prop_forklift_torn(name, seed=203):
    a = Asset(name, seed)
    rng = a.rng
    Y = "YardYellow"
    # Chassis and counterweight (front = -y: the forks).
    a.box((1.1, 1.25, 0.5), (0, 0.25, 0.62), colour=Y, bevel=0.05, rust=0.3)
    a.box((1.14, 0.7, 0.62), (0, 1.02, 0.7), colour=hp.shade(Y, 0.82), bevel=0.07, rust=0.35)          # counterweight
    a.box((0.9, 0.55, 0.4), (0, -0.3, 0.9), colour=Y, bevel=0.05, rust=0.3)                              # cowl in front of the driver
    for sx in (-1, 1):   # wheels (axis along x)
        a.cyl(0.34, 0.26, (sx * 0.55, -0.35, 0.34), rot=(0, 90, 0), colour="OilBlack", sides=12, bevel=0.0, origin='center')
        a.cyl(0.18, 0.28, (sx * 0.55, -0.35, 0.34), rot=(0, 90, 0), colour="Gunmetal", sides=8, bevel=0.0, origin='center')
        a.cyl(0.3, 0.22, (sx * 0.5, 0.95, 0.3), rot=(0, 90, 0), colour="OilBlack", sides=10, bevel=0.0, origin='center')
    # Seat: one vinyl cushion slashed open (a long dark gash, flaps peeled back, foam hauled out in handfuls and dragged over the
    # edge), the backrest gutted the same way.
    a.box((0.6, 0.55, 0.14), (0, 0.55, 0.96), colour="Vinyl", bevel=0.035)
    a.box((0.58, 0.1, 0.5), (0, 0.84, 1.22), rot=(-12, 0, 0), colour="Vinyl", bevel=0.035)
    flat(a, [jag(0.0, 0.0, 0.22, 0.12, 12, rng, 0.25)], (0, 0.5, 1.0335), (1, 0, 0), (0, 1, 0), 0.0, "SocketDark")
    for k, (x, y, z, s) in enumerate(((-0.05, 0.5, 1.07, 0.17), (0.08, 0.56, 1.09, 0.14), (0.0, 0.34, 1.0, 0.13), (-0.1, 0.22, 0.93, 0.1),
                                      (0.14, 0.27, 0.95, 0.09), (0.02, 0.87, 1.5, 0.13), (-0.12, 0.85, 1.47, 0.1))):
        a.rock((s * 1.3, s, s * 0.8), (x, y, z - s * 0.25), (rng.uniform(0, 40), rng.uniform(0, 40), rng.uniform(0, 90)), colour="Foam",
               rough=0.4, sink=0.15)
    slab(a, [(-0.17, 0.64, 1.036), (-0.17, 0.38, 1.036), (-0.3, 0.36, 1.13), (-0.3, 0.62, 1.13)], 0.012, "Vinyl")      # flaps peeled back
    slab(a, [(0.17, 0.64, 1.036), (0.17, 0.4, 1.036), (0.3, 0.4, 1.1), (0.3, 0.6, 1.14)], 0.012, "Vinyl")
    a.beam((0.2, 0.3, 0.97), (0.28, 0.1, 0.72), 0.05, colour="Vinyl", bevel=0.0)                 # a strip hanging off the front edge
    # Overhead guard (four posts, a slatted roof) and a steering column.
    for sx in (-1, 1):
        a.beam((sx * 0.5, -0.1, 1.1), (sx * 0.5, -0.1, 2.05), 0.07, colour=Y, rust=0.35, bevel=0.01)
        a.beam((sx * 0.5, 0.95, 1.0), (sx * 0.5, 0.95, 2.05), 0.07, colour=Y, rust=0.35, bevel=0.01)
        a.beam((sx * 0.5, -0.1, 2.05), (sx * 0.5, 0.95, 2.05), 0.07, colour=Y, rust=0.35, bevel=0.01)
    for k in range(6):
        a.beam((-0.5, -0.05 + k * 0.17, 2.07), (0.5, -0.05 + k * 0.17, 2.07), 0.05, colour=Y, rust=0.35, bevel=0.0)
    a.beam((0, -0.05, 1.1), (0, 0.18, 1.5), 0.05, colour="Gunmetal", kind='pipe', sides=6)
    a.cyl(0.18, 0.025, (0, 0.2, 1.52), rot=(-35, 0, 0), colour="OilBlack", sides=10, bevel=0.0, origin='center')
    # Mast, carriage, forks (forks point to -y).
    for sx in (-1, 1):
        a.box((0.1, 0.16, 2.3), (sx * 0.34, -0.78, 1.15), colour="Gunmetal", bevel=0.015, rust=0.3)
    a.box((0.85, 0.12, 0.1), (0, -0.78, 2.28), colour="Gunmetal", bevel=0.01)
    a.box((0.95, 0.08, 0.6), (0, -0.94, 0.55), colour="Steel", bevel=0.015, rust=0.35)
    for sx in (-1, 1):
        a.box((0.12, 1.1, 0.06), (sx * 0.3, -1.5, 0.1), colour="Steel", bevel=0.01, rust=0.35)
    a.collider((0, -0.35, 1.15), (1.5, 3.5, 2.3))
    return a.build(ao=AO, ao_distance=0.6)


# ---- the crane operator's lunch tin ------------------------------------------------------------------------------

def prop_lunch_tin(name, seed=205):
    a = Asset(name, seed)
    rng = a.rng
    a.box((0.24, 0.15, 0.085), (0, 0, 0.0425), colour="YardRed", edge="Steel", bevel=0.012, rust=0.2)
    a.box((0.215, 0.125, 0.012), (0, 0, 0.082), colour="Steel", bevel=0.0)          # the tray inside
    a.box((0.24, 0.15, 0.012), (0.0, 0.14, 0.2), rot=(-70, 0, 0), colour="YardRed", edge="Steel", bevel=0.008, rust=0.2)   # the lid, open
    a.box((0.08, 0.1, 0.045), (-0.055, -0.005, 0.1), rot=(0, 0, 6), colour="Canvas", bevel=0.012)                          # wrapped sandwich
    a.box((0.07, 0.1, 0.042), (0.05, 0.0, 0.098), rot=(0, 0, -8), colour="WoodPale", bevel=0.01)                           # a heel of bread
    a.cyl(0.026, 0.012, (0.095, -0.03, 0.0875), colour="Dust", sides=8, bevel=0.0)                                     # an apple core's cut disc
    a.cyl(0.012, 0.075, (-0.1, 0.0, 0.0875), colour="Gunmetal", sides=6, bevel=0.0)                                    # thermos cap
    printed(a, "T&S", STENCIL, 0.026, (0.0, -0.075, 0.042), (1, 0, 0), (0, 0, 1), 0.0012, "CompanyWhite", max_w=0.1)
    return a.build(ao=AO, ao_distance=0.08)


# =================================================================================================================
# 2. Rust Quarry: the barricade that didn't hold (WORLD-BIBLE 4.3)
# =================================================================================================================

def stamp_marks(rng, cx, cy, n, spread, size):
    """Churned ground where a Rustback pawed before the charge: overlapping crescents."""
    polys = []
    for _ in range(n):
        x, y = cx + rng.uniform(-spread, spread), cy + rng.uniform(-spread * 0.6, spread * 0.6)
        polys.append(ellipse(x, y, size * rng.uniform(0.8, 1.3), size * rng.uniform(0.5, 0.8), 8, rng.uniform(0, 3)))
    return polys


def vignette_quarry_barricade(name, seed=211):
    a = Asset(name, seed)
    rng = a.rng
    GAPX = 1.25          # half-width of the smashed gap
    # Intact panels either side: x from -5 to -2.05 and 2.05 to 5 (posts at both ends).
    def panel_at(x0, yaw=0.0, y=0.0, tilt=0.0, torn=0.0, W=3.0, post_end=True, pre=None):
        i0 = len(a.parts)
        fence_panel(a, W, 2.1, post_at=(0.0, W) if post_end else (0.0,), torn=torn)
        M = Matrix.Translation((x0, y, 0)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(tilt), 4, 'X')
        group_transform(a, i0, M)
    panel_at(-5.0, 0, 0, 0, W=2.95)
    panel_at(5.0, 180, 0, 0, W=2.95)
    # The two panels at the gap: torn off their far posts, hanging bent out over the drums (towards -y).
    panel_at(-2.05, 0, 0, 62, torn=0.3, W=0.85, post_end=False)
    panel_at(2.05, 180, 0, 55, torn=0.3, W=0.85, post_end=False)
    # A whole panel flattened into the gap, and trampled (flat on the ground, a few cm).
    i0 = len(a.parts)
    fence_panel(a, 2.9, 2.1, post_at=(0.0,), torn=0.35)
    group_transform(a, i0, Matrix.Translation((-0.9, -0.95, 0.05)) @ Matrix.Rotation(math.radians(9), 4, 'Z')
                    @ Matrix.Rotation(math.radians(86), 4, 'X'))
    # The drum line along the front: standing drums, shoved askew at the gap.
    colours = ["YardRed", "YardYellow", "YardRed", "YardTeal", "YardRed", "YardYellow"]
    for sgn in (-1, 1):
        for k in range(6):
            x = sgn * (2.35 + k * 0.5)
            if k == 0:
                x = sgn * 2.3
            d = drum(a, (x, -0.72 + rng.uniform(-0.03, 0.03), 0), rng.uniform(0, 360), paint=colours[(k + (sgn > 0)) % 6], rust=0.3)
    # Nearest to the gap: knocked over, rolled, crushed.
    drum(a, (-1.9, -1.55, 0.3), rot=(90, 0, 35), paint="YardRed")
    drum(a, (1.75, -2.1, 0.0), 0, paint="YardYellow", crushed=True)
    drum(a, (0.9, -3.2, 0.3), rot=(90, 0, -80), paint="YardRed")
    # Wire strung along the top of the standing panels, and a crude gate-post stack of pallets behind the left run.
    for sx in (-1, 1):
        a.beam((sx * 5.0, 0, 2.18), (sx * 2.1, 0, 2.18), 0.012, colour="Gunmetal", kind='pipe', sides=4)
    # A plywood board wired to the left panel, left bare for the game to hang a defaced poster (front -y, centre (-3.6, 1.35)).
    a.box((0.74, 0.02, 1.02), (-3.6, -0.045, 1.35), colour=hp.mix("WoodPale", "Dust", 0.3), bevel=0.012, rust=0.1)
    for sx in (-1, 1):
        for z in (0.8, 1.9):
            a.cyl(0.012, 0.01, (-3.6 + sx * 0.3, -0.06, z - 0.45 + (0.45 if z < 1 else 0.0) * 0), colour="Steel", sides=5, bevel=0.0, rot=(90, 0, 0))
    # Ground: the charge. Stamped earth behind the gap (+y: where it pawed), then the run through it.
    flat(a, stamp_marks(rng, 0.0, 2.9, 9, 1.0, 0.28), (0, 0, 0.006), (1, 0, 0), (0, 1, 0), 0.0, "DustShadow")
    marks = []
    y = 0.8
    for k in range(9):
        side = -1 if k % 2 else 1
        marks.append(ellipse(side * 0.42 + rng.uniform(-0.05, 0.05), -y, 0.22, 0.34, 8, rng.uniform(-0.4, 0.4)))
        y += 1.15
    flat(a, marks, (0, 0, 0.0095), (1, 0, 0), (0, 1, 0), 0.0, "DustShadow")
    # drum skid lines from the gap
    flat(a, ribbon_quads([(-1.9, -1.0), (-2.0, -2.2), (-2.3, -4.0)], 0.22) + ribbon_quads([(0.9, -1.6), (1.0, -3.2), (1.6, -5.3)], 0.26),
         (0, 0, 0.0125), (1, 0, 0), (0, 1, 0), 0.0, "Slag")
    # Colliders: the two standing runs (fence + drums), no collider in the smashed gap.
    for sgn in (-1, 1):
        a.collider((sgn * 3.55, -0.35, 1.3), (3.1, 1.45, 2.6))
    return a.build(ao=AO, ao_distance=0.5)


def prop_drum_rolled(name, seed=213):
    a = Asset(name, seed)
    rng = a.rng
    # A drum lying where it came to rest, dented in two places, its lid sprung; a scraped tail of paint behind it.
    def dent(bm, r):
        for v in bm.verts:
            if v.co.z > 0.55:
                v.co.z -= (v.co.z - 0.55) * 0.18
            k = max(0.0, 1.0 - math.hypot(v.co.x - 0.27, v.co.z - 0.4) / 0.2)
            v.co.x -= k * 0.07
    d = a.lathe(drum_prof(), (0, 0, 0.29), (90, 0, 0), colour="YardRed", sides=12, rust=0.3, squash=dent)
    flat(a, ribbon_quads([(0.05, -0.2), (0.0, -1.3), (-0.05, -2.8)], 0.22) , (0, 0, 0.006), (1, 0, 0), (0, 1, 0), 0.0, "Slag")
    flat(a, ribbon_quads([(0.18, -0.2), (0.2, -1.6)], 0.05) + ribbon_quads([(-0.18, -0.2), (-0.2, -1.4)], 0.05),
         (0, 0, 0.0095), (1, 0, 0), (0, 1, 0), 0.0, "OxideDark")
    a.collider((0, 0.44, 0.55), (0.62, 0.9, 1.1))
    return a.build(ao=AO, ao_distance=0.4)


# =================================================================================================================
# 3. Pipe Field: the last maintenance job (WORLD-BIBLE 4.4)
# =================================================================================================================

def ladder(a, base, top, width=0.56, rungs=None, colour="YardYellow", break_rung=None, rust=0.35):
    base, top = Vector(base), Vector(top)
    d = top - base
    # The stiles' side: width across the x axis for a ladder leaning along y.
    side = Vector((1, 0, 0)) if abs(d.x) < abs(d.y) else Vector((0, 1, 0))
    for s in (-1, 1):
        a.beam(base + side * s * width / 2, top + side * s * width / 2, 0.055, colour=colour, kind='box', rust=rust, bevel=0.008)
    n = rungs or int(d.length / 0.3)
    for i in range(1, n + 1):
        if break_rung is not None and i == break_rung:
            t = i / (n + 1)
            p = base + d * t
            a.beam(p - side * width / 2, p - side * 0.06, 0.03, colour="Steel", kind='pipe', sides=5)     # snapped, half a rung
            continue
        p = base + d * (i / (n + 1))
        a.beam(p - side * width / 2, p + side * width / 2, 0.03, colour="Steel", kind='pipe', sides=5)


def vignette_pipe_mouth(name, seed=221):
    a = Asset(name, seed)
    rng = a.rng
    R, Ri, ZC = 0.9, 0.8, 2.25      # outer / inner radius, centre height of the pipe
    LEN = 5.0
    # The pipe: a thick-walled tube along +y with its open mouth at y = 0 facing -y; riveted rings along it.
    revolve(a, [(Ri, 0.0), (R, 0.0), (R, LEN), (Ri, LEN)], "Rust", loc=(0, 0, ZC), rot=(-90, 0, 0), sides=18, smooth=True, rust=0.5)
    # the dark inside: a plug of black set back from the mouth
    a.cyl(Ri - 0.005, 0.02, (0, 1.6, ZC), rot=(-90, 0, 0), colour="OilBlack", sides=18, bevel=0.0, origin='center')
    # mouth flange and bolt heads
    revolve(a, [(Ri - 0.02, -0.14), (R + 0.12, -0.14), (R + 0.12, 0.0), (Ri - 0.02, 0.0)], "Steel", loc=(0, 0, ZC), rot=(-90, 0, 0),
            sides=18, smooth=False, rust=0.4)
    for k in range(12):
        t = 2 * math.pi * k / 12
        a.cyl(0.035, 0.03, (math.cos(t) * (R + 0.05), -0.155, ZC + math.sin(t) * (R + 0.05)), rot=(90, 0, 0), colour="Gunmetal", sides=6, bevel=0, origin='center')
    for y in (1.2, 2.5, 3.8):
        revolve(a, [(R, y - 0.06), (R + 0.05, y - 0.06), (R + 0.05, y + 0.06), (R, y + 0.06)], "Steel", loc=(0, 0, ZC), rot=(-90, 0, 0),
                sides=18, smooth=False, rust=0.4)
    a.streaks((-0.7, -0.15, ZC - 0.95), (1, 0, 0), (0, 0, -1), (0, -1, 0), 1.4, 5, length=(0.3, 1.0), colour="OxideDark")
    # Concrete cradles under the pipe (solid to the floor).
    for y in (1.0, 3.8):
        a.box((1.5, 0.8, 0.95), (0, y, 0.475), colour="Concrete", bevel=0.05, rust=0.0, dent=0.02)
        a.box((1.9, 0.9, 0.3), (0, y, 0.15), colour=hp.shade("Concrete", 0.85), bevel=0.04, rust=0.0)
    # The ladder up to the lip (leaning, off to the left of the mouth centre), one rung snapped.
    ladder(a, (-0.3, -1.65, 0.0), (-0.3, -0.45, 1.6), break_rung=4)
    for s in (-1, 1):   # hooks over the flange
        a.box((0.06, 0.2, 0.05), (-0.3 + s * 0.28, -0.38, 1.62), colour="Steel", bevel=0.01)
    # Rope: tied off to a stake at the left, up over the lip, into the pipe, and CUT (pale clean end, 1.4 m inside).
    a.beam((0.95, -2.0, 0), (0.95, -2.0, 0.55), 0.1, colour="WoodDark", kind='pipe', sides=6, rust=0.0)
    rp = [(0.95, -1.95, 0.42), (0.9, -1.5, 0.4), (0.78, -1.0, 0.72), (0.66, -0.5, 1.05), (0.55, -0.12, 1.4), (0.42, 0.6, 1.385),
          (0.3, 1.35, 1.4)]
    rope(a, rp, 0.04, "RopeTan")
    for k in range(3):   # the turns round the stake
        a.cyl(0.075, 0.03, (0.95, -2.0, 0.36 + k * 0.045), colour="RopeTan", sides=7, bevel=0.0)
    a.cyl(0.041, 0.015, rp[-1], rot=(-84, 0, 0), colour="RopeCut", sides=6, bevel=0.0)   # the clean cut
    revolve(a, [(0.13, 0.0), (0.2, 0.0), (0.2, 0.045), (0.13, 0.045)], "RopeTan", loc=(1.55, -1.9, 0.0), sides=10, smooth=False)   # a coil of slack
    revolve(a, [(0.14, 0.047), (0.19, 0.047), (0.19, 0.09), (0.14, 0.09)], "RopeTan", loc=(1.56, -1.9, 0.0), sides=10, smooth=False)
    # Open toolbox on the ground by the ladder, with its tray and tools; a wrench left out.
    TX, TY = -1.45, -1.55
    a.box((0.62, 0.3, 0.24), (TX, TY, 0.12), colour="YardRed", edge="Steel", bevel=0.015, rust=0.2)
    a.box((0.54, 0.24, 0.04), (TX, TY, 0.26), colour="Steel", bevel=0.0)
    a.box((0.62, 0.02, 0.3), (TX, TY + 0.17, 0.39), rot=(-8, 0, 0), colour="YardRed", edge="Steel", bevel=0.012, rust=0.2)   # the lid, hinged back
    a.box((0.2, 0.035, 0.02), (TX - 0.1, TY + 0.0, 0.29), rot=(0, 0, 10), colour="Steel", bevel=0.005)
    a.box((0.2, 0.04, 0.02), (TX + 0.1, TY - 0.03, 0.29), rot=(0, 0, -20), colour="Wood", bevel=0.005)
    a.box((0.26, 0.06, 0.018), (TX - 0.5, TY - 0.45, 0.009), rot=(0, 0, 40), colour="Steel", bevel=0.004)   # spanner on the ground
    # The valve: a riser pipe with a gate valve whose hand wheel is half turned, the wrench still clamped on the stem.
    VX, VY = 1.75, -1.25
    a.beam((VX, VY, 0), (VX, VY, 1.5), 0.26, colour="Gunmetal", kind='pipe', sides=10, rust=0.5)
    a.cyl(0.2, 0.25, (VX, VY, 0.7), colour="Steel", sides=10, bevel=0, rust=0.4)
    a.beam((VX, VY, 1.5), (VX, VY, 1.78), 0.07, colour="Steel", kind='pipe', sides=6)
    a.cyl(0.16, 0.05, (VX, VY, 1.5), colour="Steel", sides=10, bevel=0)
    # the hand wheel (rim + spokes), turned 30 degrees off its rest angle
    revolve(a, [(0.215, 1.77), (0.245, 1.77), (0.245, 1.81), (0.215, 1.81)], "YardRed", loc=(VX, VY, 0), sides=14, smooth=False, rust=0.3)
    for k in range(3):
        t = math.radians(30 + k * 60)
        a.beam((VX - math.cos(t) * 0.22, VY - math.sin(t) * 0.22, 1.79), (VX + math.cos(t) * 0.22, VY + math.sin(t) * 0.22, 1.79), 0.03,
               colour="YardRed", kind='pipe', sides=5)
    # a big adjustable wrench jammed on the wheel rim, pointing out
    a.beam((VX + 0.2, VY - 0.1, 1.8), (VX + 0.68, VY - 0.42, 1.93), 0.05, colour="Steel", kind='box', bevel=0.006)
    a.box((0.12, 0.1, 0.1), (VX + 0.2, VY - 0.1, 1.8), rot=(0, 0, -30), colour="Steel", bevel=0.01)
    a.cyl(0.04, 0.05, (VX + 0.7, VY - 0.43, 1.93), colour="Steel", sides=6, bevel=0.0)
    # Colliders: the pipe + cradles from the floor, the ladder zone, the valve riser, the toolbox base.
    a.collider((0, 2.5, 1.6), (2.2, 5.2, 3.2))
    a.collider((-0.3, -1.05, 0.95), (0.8, 1.4, 1.9))
    a.collider((1.75, -1.25, 0.95), (0.45, 0.45, 1.9))
    a.collider((-1.45, -1.55, 0.15), (0.66, 0.34, 0.3))
    return a.build(ao=AO, ao_distance=0.8)


def prop_ladder_fallen(name, seed=223):
    a = Asset(name, seed)
    # A ladder knocked down and left: lying along y, one end kicked up on a stone, a rung missing, a stile cracked.
    a.rock((0.35, 0.3, 0.16), (0, 1.55, 0), (0, 0, 20), colour="DustShadow", top="Dust", rough=0.25, sink=0.2)
    top = (0.0, 1.4, 0.26)
    ladder(a, (0.12, -1.5, 0.03), (0.0, 1.4, 0.26), width=0.56, break_rung=6, rungs=9)
    return a.build(ao=AO, ao_distance=0.2)

# =================================================================================================================
# 4. The Wreck: Crew 6's camp (WORLD-BIBLE 4.5). Tally marks are NOT here (only wreck_tally_wall has them).
# =================================================================================================================

def bedroll(a, x, y, colour, rng, rumpled=True, yaw=0.0):
    """A slept-in sleeping bag on its mat: a tapered bag, rumpled, the top flap thrown back, a dented pillow."""
    i0 = len(a.parts)
    a.box((0.76, 1.95, 0.03), (0, 0, 0.015), colour="Canvas", bevel=0.01)
    ys = [-0.88, -0.7, -0.35, 0.0, 0.35, 0.58]
    ws = [0.34, 0.52, 0.62, 0.66, 0.64, 0.56]
    hs = [0.07, 0.11, 0.14, 0.16, 0.14, 0.1]
    rings = []
    for yy, ww, hh in zip(ys, ws, hs):
        ring = []
        for k in range(10):
            t = 2 * math.pi * k / 10
            lump = 1.0 + (rng.uniform(-0.16, 0.16) if rumpled and math.sin(t) > 0 else 0.0)
            ring.append((x * 0 + math.cos(t) * ww / 2, yy + rng.uniform(-0.02, 0.02), 0.03 + (math.sin(t) + 1) * 0.5 * hh * lump))
        rings.append(ring)
    loft(a, rings, colour, smooth=False)
    if rumpled:
        a.box((0.6, 0.3, 0.035), (0.06, 0.66, 0.19), rot=(-6, 0, 14), colour=hp.mix(colour, "Canvas", 0.45), bevel=0.012)     # flap thrown back
        a.rock((0.5, 0.34, 0.08), (-0.03, 0.12, 0.13), (0, 0, 10), colour=hp.shade(colour, 1.1), rough=0.25, sink=0.2)       # a fold
        a.box((0.46, 0.3, 0.1), (0, 0.8, 0.08), rot=(-4, 0, rng.uniform(-8, 8)), colour="Canvas", bevel=0.04, segments=2)     # pillow bundle
        a.box((0.3, 0.16, 0.012), (0, 0.8, 0.135), colour=hp.shade("Canvas", 0.82), bevel=0.0)                                # its dent
    group_transform(a, i0, Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z'))


def boots(a, x, y, yaw, rng):
    for s in (-1, 1):
        i0 = len(a.parts)
        a.box((0.12, 0.3, 0.1), (s * 0.1, 0, 0.05), colour="Leather", bevel=0.03, rust=0.0)
        a.box((0.11, 0.1, 0.16), (s * 0.1, 0.1, 0.08), colour="Leather", bevel=0.03)
        group_transform(a, i0, Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(yaw + s * rng.uniform(-14, 14)), 4, 'Z'))


def crew_photo(a, centre, rng, yfront):
    """A pinned print: border, sky, ground and six small figures (no faces). Faces -y. centre is its middle."""
    W, H = 0.26, 0.2
    cx, cy, cz = centre
    y = yfront - 0.002
    slab(a, [(cx - W / 2, y, cz - H / 2), (cx + W / 2, y, cz - H / 2), (cx + W / 2, y, cz + H / 2), (cx - W / 2, y, cz + H / 2)], 0.004,
         "PhotoBorder")
    O = (cx, y - 0.003, cz)
    R, U = (1, 0, 0), (0, 0, 1)
    x0, x1, z0, z1 = -W / 2 + 0.012, W / 2 - 0.012, -H / 2 + 0.034, H / 2 - 0.012
    hz = z0 + (z1 - z0) * 0.4
    flat(a, [[(x0, hz), (x1, hz), (x1, z1), (x0, z1)]], O, R, U, LAYER, "PhotoSky")
    flat(a, [[(x0, z0), (x1, z0), (x1, hz), (x0, hz)]], O, R, U, LAYER, "PhotoGround")
    cols = ("PhotoA", "PhotoB", "PhotoC", "PhotoA", "PhotoB", "PhotoC")
    for k in range(6):
        fx = x0 + 0.03 + k * (x1 - x0 - 0.06) / 5
        fh = 0.092 + (0.012 if k in (1, 4) else -0.008 * (k % 3))
        base = z0 + 0.02
        body = [(fx - fh * 0.18, base), (fx + fh * 0.18, base), (fx + fh * 0.13, base + fh * 0.7), (fx - fh * 0.13, base + fh * 0.7)]
        head = ellipse(fx, base + fh * 0.84, fh * 0.11, fh * 0.12, 9)
        flat(a, [body, head], O, R, U, LAYER * 2, cols[k])
    flat(a, [[(x0, -0.004), (x1 - 0.04, 0.012), (x1 - 0.04, 0.0145), (x0, -0.0015)]], O, R, U, LAYER * 3, hp.mix("PhotoBorder", "PhotoSky", 0.3))
    for sx in (-1, 1):    # two pins
        a.cyl(0.011, 0.006, (cx + sx * (W / 2 - 0.02), yfront - 0.009, cz + H / 2 - 0.016), rot=(90, 0, 0), colour="YardRed", sides=6, bevel=0.0,
              origin='center')


def vignette_wreck_camp(name, seed=231):
    a = Asset(name, seed)
    rng = a.rng
    # Four bedrolls side by side (heads to +y); three slept in, the fourth rolled up and tied (nobody lay there any more).
    for x, c, yaw in ((-1.5, "BedA", 2), (-0.55, "BedB", -3), (0.4, "BedC", 4)):
        bedroll(a, x, 0.0, c, rng, True, yaw)
        boots(a, x + rng.uniform(-0.05, 0.05), -1.25, 180 + rng.uniform(-10, 10), rng)
    a.box((0.74, 1.9, 0.03), (1.35, 0, 0.015), colour="Canvas", bevel=0.01)         # the fourth mat, bare
    a.cyl(0.13, 0.72, (1.35, 0.55, 0.15), rot=(0, 90, 0), colour="BedD", sides=10, bevel=0.0, smooth=True, origin='center')   # the rolled bag
    for dx in (-0.2, 0.2):
        a.cyl(0.14, 0.04, (1.35 + dx, 0.55, 0.15), rot=(0, 90, 0), colour="RopeTan", sides=10, bevel=0.0, origin='center')
    # The photo board at the heads of the beds: a hull plate on two stakes, a crew photo pinned to it.
    BY = 1.55
    for sx in (-1, 1):
        a.beam((sx * 0.62, BY + 0.06, 0.0), (sx * 0.62, BY + 0.06, 1.85), 0.07, colour="Wood", rust=0.0, bevel=0.01)
    a.box((1.5, 0.04, 0.95), (0, BY, 1.28), colour="YardTeal", edge="Steel", bevel=0.012, rust=0.35, dent=0.01)
    for sx in (-1, 1):
        for z in (0.88, 1.68):
            a.cyl(0.014, 0.012, (sx * 0.66, BY - 0.026, z), rot=(90, 0, 0), colour="Gunmetal", sides=6, bevel=0.0, origin='center')
    crew_photo(a, (-0.12, BY, 1.34), rng, BY - 0.02)
    a.cyl(0.04, 0.09, (0.5, BY - 0.07, 1.0), colour="Steel", sides=8, bevel=0.0, rot=(90, 0, 0), origin='center')   # a tin cup on a nail
    # Camp stove, a pot, empty ration tins and a jerrycan beside the beds.
    SX, SY = -2.55, 0.15
    a.box((0.34, 0.34, 0.03), (SX, SY, 0.015), colour="Steel", bevel=0.01, rust=0.4)
    a.cyl(0.07, 0.1, (SX, SY, 0.03), colour="Gunmetal", sides=8, bevel=0.0)
    a.cyl(0.115, 0.15, (SX, SY, 0.13), colour="Steel", sides=10, bevel=0.0, rust=0.2)
    a.cyl(0.1, 0.02, (SX, SY, 0.28), colour="Gunmetal", sides=10, bevel=0.0)
    a.beam((SX + 0.11, SY, 0.22), (SX + 0.26, SY + 0.04, 0.2), 0.02, colour="Gunmetal", kind='pipe', sides=4)
    recolour(a.parts[-3], "Soot", lambda c, n: c.z > 0.2)
    a.cyl(0.05, 0.16, (SX - 0.28, SY + 0.12, 0.0), colour="YardRed", sides=8, bevel=0.0, rust=0.2)    # fuel canister
    for k, (dx, dy) in enumerate(((0.35, 0.3), (0.5, -0.05), (0.62, 0.22), (0.28, -0.22))):
        a.cyl(0.04, 0.05, (SX + dx, SY + dy, 0.0), colour="Steel", sides=8, bevel=0.0, rust=0.3)
        a.cyl(0.036, 0.004, (SX + dx, SY + dy, 0.052), colour="Gunmetal", sides=8, bevel=0.0, rot=(rng.uniform(40, 70), 0, 0)) if k == 2 else None
    a.box((0.36, 0.16, 0.42), (-2.15, -0.75, 0.21), rot=(0, 0, 25), colour="Canvas", bevel=0.03, rust=0.15)   # jerrycan
    # The signal fire outside: stones round a bed of ash, charred poles fallen in, a scorched ring on the ground.
    FX, FY = 4.3, 0.0
    flat(a, [ellipse(FX, FY, 1.45, 1.35, 18)], (0, 0, 0.006), (1, 0, 0), (0, 1, 0), 0.0, "Slag")
    a.cyl(0.78, 0.04, (FX, FY, 0.0), colour="Ash", sides=14, bevel=0.0)
    for k in range(11):
        t = 2 * math.pi * k / 11 + rng.uniform(-0.1, 0.1)
        s = rng.uniform(0.28, 0.4)
        a.rock((s, s * 0.85, s * 0.6), (FX + math.cos(t) * 0.9, FY + math.sin(t) * 0.9, 0), (0, 0, rng.uniform(0, 90)),
               colour="Dust", top="DustShadow", rough=0.25, sink=0.3)
    for k in range(7):
        t = rng.uniform(0, 2 * math.pi)
        L = rng.uniform(0.7, 1.3)
        p0 = Vector((FX + math.cos(t) * 0.15, FY + math.sin(t) * 0.15, 0.08 + 0.02 * k))
        p1 = p0 + Vector((math.cos(t + 3) * L * 0.85, math.sin(t + 3) * L * 0.85, rng.uniform(-0.01, 0.2)))
        p1.z = max(p1.z, 0.05)
        a.beam(p0, p1, rng.uniform(0.045, 0.08), colour="Char", kind='pipe', sides=5)
    a.collider((0, BY, 0.95), (1.55, 0.3, 1.9))
    return a.build(ao=AO, ao_distance=0.4)


# ---- SOS on a hull plate ------------------------------------------------------------------------------------------

def prop_sos_panel(name, seed=233):
    a = Asset(name, seed)
    rng = a.rng
    W, H, T = 3.2, 2.2, 0.06
    TILT = 50.0
    i0 = len(a.parts)
    hull = hp.mix("YardTeal", "Steel", 0.35)
    hk.panel(a, -W / 2, W / 2, 0.0, H, 0.0, T, 16, 11, hull, 0.18)
    for sx in (-1, 1):     # frame ribs on the back
        a.box((0.1, 0.1, H - 0.1), (sx * (W / 2 - 0.1), T / 2 + 0.05, 0.05), colour=hp.shade(hull, 0.8), bevel=0.01, rust=0.4, origin='bottom')
    for z in (0.5, 1.1, 1.7):
        a.box((W - 0.4, 0.08, 0.08), (0, T / 2 + 0.04, z), colour=hp.shade(hull, 0.8), bevel=0.01, rust=0.4)
    for k in range(14):    # rivet rows
        for z in (0.1, H - 0.1):
            a.cyl(0.018, 0.012, (-W / 2 + 0.15 + k * (W - 0.3) / 13, -T - 0.004, z), rot=(90, 0, 0), colour=hp.shade(hull, 0.7), sides=6, bevel=0.0, origin='center')
    O, R, U = (0, -T - 0.008, 0), (1, 0, 0), (0, 0, 1)
    # Burnt-off corner and scorching: dark scorch decal (layer 1), then the letters (layer 2) and drips (layer 3).
    flat(a, [[(-W / 2 + 0.05, 0.05), (-W / 2 + 0.6, 0.05), (-W / 2 + 0.35, 0.5), (-W / 2 + 0.05, 0.62)]], O, R, U, LAYER, "Scorch")
    lw, lh, gap, t = 0.86, 1.56, 0.18, 0.2
    total = 3 * lw + 2 * gap
    x0, z0 = -total / 2, 0.3
    polys = []
    for i, g in enumerate((stencil_glyph_S, stencil_glyph_O, stencil_glyph_S)):
        polys += jitter(shift(g(lw, lh, t), x0 + i * (lw + gap), z0), rng, 0.012)
    paint = hp.mix("TallowOrange", "CompanyWhite", 0.15)
    flat(a, polys, O, R, U, LAYER * 2, paint)
    drips = []
    for px, pz in ((x0 + 0.1, z0), (x0 + lw + gap + 0.3, z0), (x0 + 2 * (lw + gap) + 0.55, z0 + lh * 0.5), (x0 + 0.6, z0 + lh * 0.5)):
        drips += ribbon_quads([(px, pz), (px + rng.uniform(-0.01, 0.01), pz - rng.uniform(0.12, 0.35))], 0.03, taper=0.5)
    flat(a, drips, O, R, U, LAYER * 3, paint)
    M = Matrix.Translation((0, 0, 0.95)) @ Matrix.Rotation(math.radians(-TILT), 4, 'X')
    group_transform(a, i0, M)
    # The trestle it rests on: two A-frames of salvaged beams and a heap of stones at the low edge.
    top_back = M @ Vector((0, T / 2 + 0.06, H * 0.85))
    for sx in (-1, 1):
        a.beam((sx * 1.3, -0.25, 0.0), (sx * 1.3, 0.1, 1.0), 0.09, colour="Rust", rust=0.5, bevel=0.01)
        a.beam((sx * 1.3, 1.9, 0.0), (sx * 1.3, top_back.y, top_back.z - 0.1), 0.09, colour="Rust", rust=0.5, bevel=0.01)
    a.beam((-1.3, 0.9, 0.5), (1.3, 0.9, 0.5), 0.07, colour="Rust", rust=0.5, bevel=0.0)
    for k in range(6):
        a.rock((0.5, 0.45, 0.36), (-1.2 + k * 0.5, -0.15 + rng.uniform(-0.05, 0.05), 0.0), (0, 0, rng.uniform(0, 90)), colour="Dust", top="DustShadow", rough=0.3, sink=0.3)
    a.collider((0, 0.85, 1.2), (3.4, 2.4, 2.4))
    return a.build(ao=AO, ao_distance=0.6)

# =================================================================================================================
# 5. Plant Tier 1 (Intake): the day staff leaving in a hurry
# =================================================================================================================

def prop_time_clock(name, seed=241):
    """Wall-mounted punch clock with two card racks. The clock stopped at 03:58 (the 04:00 ship); the OUT rack holds the day
    staff's cards, the IN rack holds one: someone clocked in and never out. Back on y = 0, front -y, bottom at z = 0."""
    a = Asset(name, seed)
    rng = a.rng
    PW, PH, PT = 1.12, 1.2, 0.04
    hk.panel(a, -PW / 2, PW / 2, 0.0, PH, 0.0, PT, 8, 8, hp.mix("Concrete", "Steel", 0.4), 0.15)
    yf = -PT
    # The clock case (left): a grey steel box, a brass-ringed dial, a card slot and a stamp window.
    cx, cz = -0.27, 0.66
    a.box((0.44, 0.2, 0.7), (cx, yf - 0.1, cz), colour="Steel", edge="Gunmetal", bevel=0.025, rust=0.2)
    dy = yf - 0.2
    a.cyl(0.165, 0.02, (cx, dy - 0.003, cz + 0.2), rot=(90, 0, 0), colour="Brass", sides=16, bevel=0.0, origin='center', rust=0.15)
    a.cyl(0.14, 0.012, (cx, dy - 0.016, cz + 0.2), rot=(90, 0, 0), colour="ClockFace", sides=16, bevel=0.0, origin='center')
    O, R, U = (cx, dy - 0.0235, cz + 0.2), (1, 0, 0), (0, 0, 1)
    ticks = []
    for k in range(12):
        t = math.radians(k * 30)
        ticks += ribbon_quads([(math.sin(t) * 0.112, math.cos(t) * 0.112), (math.sin(t) * 0.13, math.cos(t) * 0.13)], 0.008, taper=1.0)
    flat(a, ticks, O, R, U, LAYER, "OilBlack")
    # 03:58: the hour hand just short of 4, the minute hand just short of 12.
    th, tm = math.radians(118), math.radians(-12)
    flat(a, ribbon_quads([(0, 0), (math.sin(th) * 0.075, math.cos(th) * 0.075)], 0.014, taper=0.6)
         + ribbon_quads([(0, 0), (math.sin(tm) * 0.118, math.cos(tm) * 0.118)], 0.009, taper=0.5), O, R, U, LAYER * 2, "OilBlack")
    a.cyl(0.012, 0.012, (cx, dy - 0.027, cz + 0.2), rot=(90, 0, 0), colour="Brass", sides=8, bevel=0.0, origin='center')
    a.box((0.28, 0.03, 0.05), (cx, dy - 0.012, cz - 0.02), colour="OilBlack", bevel=0.005)                     # the card slot
    a.box((0.3, 0.012, 0.1), (cx, dy - 0.008, cz - 0.15), colour="Gunmetal", bevel=0.008)
    a.box((0.2, 0.014, 0.05), (cx, dy - 0.0125, cz - 0.15), colour="Glass", bevel=0.0)                           # date window
    a.cyl(0.028, 0.03, (cx + 0.14, dy - 0.012, cz - 0.28), rot=(90, 0, 0), colour="YardRed", sides=10, bevel=0.0, origin='center')   # the stamp button
    a.box((0.36, 0.01, 0.05), (cx, dy - 0.005, cz + 0.405), colour="TallowOrange", bevel=0.0)
    printed(a, "TIME CLOCK", STENCIL, 0.027, (cx, dy - 0.0105, cz + 0.405), R, U, 0.0, "CompanyWhite", max_w=0.33)
    # The two card racks (right): header plates, six pockets each. OUT is full, IN has one card stuck out of its pocket.
    for col, (rx, head, headcol) in enumerate(((0.19, "IN", "Green"), (0.43, "OUT", "YardRed"))):
        a.box((0.2, 0.02, 0.9), (rx, yf - 0.01, 0.52), colour=hp.shade("Steel", 0.8), bevel=0.01, rust=0.2)
        a.box((0.2, 0.03, 0.1), (rx, yf - 0.025, 1.0 + 0.0), colour=headcol, bevel=0.008)
        printed(a, head, STENCIL, 0.06, (rx, yf - 0.0405, 1.0), R, U, 0.0, "CompanyWhite", max_w=0.17)
        for k in range(6):
            z = 0.12 + k * 0.136
            a.box((0.17, 0.036, 0.07), (rx, yf - 0.038, z), colour=hp.shade("Steel", 0.65), bevel=0.008)      # the pocket's front lip
            if col == 1 and k != 5:    # day staff: cards tucked in the OUT rack
                a.box((0.13, 0.008, 0.13), (rx + rng.uniform(-0.008, 0.008), yf - 0.034, z + 0.065 + rng.uniform(0.0, 0.01)),
                      colour="Paper", bevel=0.0)
    a.box((0.13, 0.008, 0.15), (0.2, yf - 0.036, 0.12 + 0.136 * 3 + 0.075), rot=(0, 0, 7), colour="Paper", bevel=0.0)   # the stuck IN card
    printed(a, "07", STENCIL, 0.03, (0.2, yf - 0.0405, 0.12 + 0.136 * 3 + 0.1), R, U, 0.0, "Marker", max_w=0.09)
    return a.build(ao=AO, ao_distance=0.25)


def prop_canteen_table(name, seed=243):
    """A canteen table with its two benches and the meal still on it (trays, cups, a tipped mug). One bench shoved back."""
    a = Asset(name, seed)
    rng = a.rng
    TL, TW, TH = 2.4, 0.8, 0.75
    top = hp.mix("Concrete", "WoodPale", 0.4)
    a.box((TL, TW, 0.045), (0, 0, TH - 0.0225), colour=top, edge="Steel", bevel=0.015, rust=0.0, dent=0.0)
    for sx in (-1, 1):                                                  # trestle legs
        a.box((0.06, TW - 0.14, 0.05), (sx * (TL / 2 - 0.3), 0, 0.03), colour="Gunmetal", bevel=0.01)
        a.box((0.06, 0.06, TH - 0.07), (sx * (TL / 2 - 0.3), 0.3, 0.06), colour="Gunmetal", origin='bottom', bevel=0.01)
        a.box((0.06, 0.06, TH - 0.07), (sx * (TL / 2 - 0.3), -0.3, 0.06), colour="Gunmetal", origin='bottom', bevel=0.01)
    # Benches (one square, one pushed out and askew: someone stood up in a hurry).
    for sy, off, yaw in ((1, 0.0, 0.0), (-1, 0.32, -9.0)):
        i0 = len(a.parts)
        a.box((2.2, 0.28, 0.04), (0, 0, 0.43), colour="WoodDark", edge="Steel", bevel=0.01, rust=0.0)
        for sx in (-1, 1):
            a.box((0.05, 0.24, 0.41), (sx * 0.95, 0, 0.0), colour="Gunmetal", origin='bottom', bevel=0.008)
        group_transform(a, i0, Matrix.Translation((0.05 * sy, sy * (0.58 + off), 0)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z'))
    # Trays with the meal left on them (three on the near side, two across).
    for x, y, yaw, food in ((-0.8, 0.2, 2, True), (0.1, 0.22, -3, True), (0.95, 0.18, 4, False), (-0.45, -0.2, 8, True), (0.55, -0.23, -6, True)):
        i0 = len(a.parts)
        a.box((0.42, 0.3, 0.018), (0, 0, TH + 0.009), colour=hp.mix("YardTeal", "Steel", 0.55), bevel=0.006)
        a.box((0.42, 0.012, 0.025), (0, 0.15, TH + 0.012), colour=hp.mix("YardTeal", "Steel", 0.55), bevel=0.0)
        a.cyl(0.095, 0.014, (-0.07, 0.0, TH + 0.018), colour="Paint", sides=12, bevel=0.0)                      # plate
        if food:
            a.rock((0.12, 0.1, 0.045), (-0.07, 0.0, TH + 0.03), (0, 0, rng.uniform(0, 90)), colour="Grease", rough=0.35, sink=0.1)   # congealed stew
            a.rock((0.05, 0.05, 0.03), (-0.03, 0.04, TH + 0.045), (0, 0, 0), colour="Green", rough=0.3, sink=0.1)
        a.cyl(0.032, 0.085, (0.13, 0.05, TH + 0.018), colour="Paint", sides=10, bevel=0.0)                      # cup
        a.box((0.015, 0.008, 0.2), (0.2, -0.09, TH + 0.028), rot=(0, 90, 6), colour="Steel", bevel=0.0)           # knife
        group_transform(a, i0, Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z'))
    a.cyl(0.034, 0.085, (-0.05, -0.02, TH + 0.034), rot=(0, 84, 30), colour="TallowOrange", sides=10, bevel=0.0, origin="center")   # a tipped mug
    a.box((0.2, 0.14, 0.02), (1.0, -0.12, TH + 0.01 + 0.0), rot=(0, 0, 18), colour="Paper", bevel=0.0)            # a folded newspaper
    a.collider((0, -0.1, 0.55), (2.5, 2.3, 1.1))
    return a.build(ao=AO, ao_distance=0.4)


def coat(a, cx, hook_z, length, w, colour, rng, hem_z=None, sleeve=True, hood=False, tint=None):
    """A coat hanging on a hook: a lofted body (shoulders to hem), two sleeves, a collar. Hangs in front of the wall."""
    i0 = len(a.parts)
    zs = [hook_z - 0.04, hook_z - 0.12, hook_z - 0.3, hook_z - length * 0.6, hook_z - length]
    ws = [w * 0.78, w * 1.0, w * 0.97, w * 1.04, w * 1.1]
    ds = [0.055, 0.075, 0.08, 0.09, 0.1]
    rings = []
    n = 10
    for z, ww, dd in zip(zs, ws, ds):
        ring = []
        for k in range(n):
            t = 2 * math.pi * k / n
            ring.append((cx + math.cos(t) * ww / 2, -0.04 - dd - math.sin(t) * dd * 0.0 + math.sin(t) * dd, z + rng.uniform(-0.004, 0.004)))
        rings.append(ring)
    loft(a, rings, colour, smooth=False)
    if sleeve:
        for s in (-1, 1):
            p = [(cx + s * w * 0.5, -0.1, hook_z - 0.1), (cx + s * (w * 0.55 + 0.02), -0.13, hook_z - length * 0.3),
                 (cx + s * (w * 0.57 + 0.03), -0.15, hook_z - length * 0.62), (cx + s * (w * 0.55 + 0.05), -0.16, hook_z - length * 0.86)]
            tube(a, p, [0.055, 0.052, 0.048, 0.044], colour, sides=6)
    a.box((w * 0.6, 0.05, 0.07), (cx, -0.12, hook_z - 0.04), colour=hp.shade(colour, 0.85), bevel=0.015)       # collar
    for s in (-1, 1):   # pocket flaps
        a.box((0.11, 0.012, 0.05), (cx + s * w * 0.28, -0.19 - 0.0, hook_z - length * 0.55), colour=hp.shade(colour, 0.8), bevel=0.0)
    if tint:
        a.box((w * 1.1, 0.02, 0.05), (cx, -0.2, hook_z - length * 0.7), colour=tint, bevel=0.0)
    group_transform(a, i0, Matrix.Translation((cx, -0.04, hook_z)) @ Matrix.Rotation(math.radians(rng.uniform(-3, 3)), 4, 'X')
                    @ Matrix.Rotation(math.radians(rng.uniform(-3, 3)), 4, 'Y') @ Matrix.Translation((-cx, 0.04, -hook_z)))


def prop_coat_hooks(name, seed=245):
    """A wall rail with the day staff's coats still hanging on it (Tier 1: they left in a hurry, without their coats).
    Stands on the floor level z = 0 (hooks at 1.75 m; hems at 0.75-1.0); back on y = 0, front -y."""
    a = Asset(name, seed)
    rng = a.rng
    RZ = 1.75
    a.box((2.3, 0.04, 0.2), (0, -0.02, RZ + 0.03), colour="WoodDark", bevel=0.01, rust=0.0)
    a.box((2.34, 0.05, 0.035), (0, -0.025, RZ + 0.15), colour="WoodDark", bevel=0.008)
    for k in range(6):
        x = -1.0 + k * 0.4
        a.box((0.035, 0.1, 0.035), (x, -0.09, RZ), colour="Steel", bevel=0.006)
        a.cyl(0.022, 0.06, (x, -0.14, RZ), colour="Steel", sides=6, bevel=0.0, origin='bottom')
        a.cyl(0.03, 0.02, (x, -0.14, RZ + 0.06), colour="Steel", sides=6, bevel=0.0, origin='bottom')
    coat(a, -1.0, RZ, 1.0, 0.42, "CoatBrown", rng)
    coat(a, -0.6, RZ, 0.9, 0.44, "CoatGrey", rng, tint="Paper")
    coat(a, -0.2, RZ, 1.05, 0.46, "YardYellow", rng, tint="CompanyWhite")      # hi-vis with a reflective band
    # an empty hook, then a long navy coat with a scarf over its hook, and a hard hat on the last
    coat(a, 0.6, RZ, 1.0, 0.44, "CoatNavy", rng)
    tube(a, [(0.2, -0.12, RZ + 0.03), (0.2, -0.2, RZ - 0.1), (0.2, -0.23, RZ - 0.42), (0.2, -0.22, RZ - 0.7)], [0.05, 0.05, 0.045, 0.04], "Scarf", sides=6)
    a.box((0.12, 0.03, 0.44), (0.2, -0.235, RZ - 0.4), colour="Scarf", bevel=0.01)
    a.lathe([(0, 0), (0.12, 0), (0.13, 0.03), (0.11, 0.08), (0.06, 0.115), (0, 0.125)], loc=(1.0, -0.22, RZ - 0.3), rot=(-28, 0, 0),
            colour="HatWhite", sides=10)
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# 6. Plant Tier 2 (Rendering floor): something got in and the floor ran
# =================================================================================================================

def prop_vat_toppled(name, seed=251):
    """A rendering vat on its side (mouth towards -y) and the wax that flooded out of it across the floor (a pool under 0.1 m)."""
    a = Asset(name, seed)
    rng = a.rng
    R, Ri, LEN = 1.1, 1.0, 2.8
    shell = a.lathe([(0, 0), (R, 0), (R, LEN), (Ri, LEN), (Ri, 0.1), (0, 0.1)], (0, 1.4, R), (90, 0, 0), colour=hp.mix("Steel", "Rust", 0.35),
                    sides=16, rust=0.45)
    recolour(shell, "TallowDirty", lambda c, n: (n.dot(Vector((c.x, 0, c.z - R))) < -0.4 * Vector((c.x, 0, c.z - R)).length) or (n.y < -0.9 and c.y > 1.2))
    for z in (0.5, 1.4, 2.25):    # riveted bands
        revolve(a, [(R, z - 0.07), (R + 0.06, z - 0.07), (R + 0.06, z + 0.07), (R, z + 0.07)], "Steel", loc=(0, 1.4, R), rot=(90, 0, 0), sides=16, smooth=False, rust=0.4)
    revolve(a, [(Ri - 0.02, LEN), (R + 0.09, LEN), (R + 0.09, LEN + 0.09), (Ri - 0.02, LEN + 0.09)], "Gunmetal", loc=(0, 1.4, R), rot=(90, 0, 0), sides=16, smooth=False, rust=0.4)
    # the bottom end (now +y): a drain valve with its wheel, and bent legs
    a.beam((0, 1.45, R), (0, 1.95, R), 0.22, colour="Gunmetal", kind='pipe', sides=8, rust=0.4)
    a.cyl(0.18, 0.05, (0, 1.95, R), rot=(90, 0, 0), colour="Steel", sides=10, bevel=0.0, origin='center')
    revolve(a, [(0.14, 0.0), (0.17, 0.0), (0.17, 0.03), (0.14, 0.03)], "YardRed", loc=(0, 2.0, R + 0.25), rot=(90, 0, 0), sides=12, smooth=False)
    for sx, sz, bend in ((-1.0, 0.35, 12), (1.0, 0.35, -8), (0.0, 2.15, 0)):
        a.beam((sx * 0.9, 1.4, sz), (sx * 1.02, 2.1, sz - 0.1 + (0.3 if bend else 0)), 0.14, colour="Rust", rust=0.5, bevel=0.01)
    # the agitator: a shaft out of the mouth with a bent paddle and a hanging chain
    a.beam((0, 1.4, R), (0.04, -2.35, R + 0.08), 0.1, colour="Gunmetal", kind='pipe', sides=8, rust=0.5)
    a.box((0.9, 0.05, 0.22), (0.04, -2.2, R + 0.08), rot=(0, 20, 0), colour="Rust", bevel=0.01, rust=0.5)
    # the flood: a thick lip at the mouth, then a wide low pool with tongues (every blob its own base height)
    wax_blob(a, 0.0, -1.55, 1.05, 0.5, 0.085, "Tallow", z0=-0.02, sides=16, rot=0.1)
    wax_blob(a, 0.1, -3.2, 2.5, 1.9, 0.07, "TallowAged", z0=-0.03, sides=20, rot=0.3)
    wax_blob(a, -1.7, -2.4, 0.9, 0.7, 0.06, "Tallow", z0=-0.045, sides=13, rot=1.4)
    wax_blob(a, 1.9, -4.3, 0.95, 0.65, 0.05, "TallowDirty", z0=-0.05, sides=14, rot=0.4)
    wax_blob(a, -0.5, -5.1, 0.8, 0.5, 0.04, "TallowAged", z0=-0.06, sides=12, rot=1.9)
    a.collider((0, 0.15, 1.15), (2.35, 3.3, 2.3))
    return a.build(ao=AO, ao_distance=0.7)


def splinter(a, p, d, length=0.12, r=0.014, colour="Splinter"):
    """A wood splinter: a thin cone from p pointing along d."""
    d = Vector(d).normalized()
    q = Vector(p)
    a.beam(q, q + d * length, r * 2, colour=colour, kind='pipe', sides=4)


def prop_office_door_barricaded(name, seed=253):
    """A wall-backed doorway: planks nailed across the door, then the door burst open from the far side: it hangs off its hinge
    pushed out towards -y, boards snapped, jagged ends and a few long splinters pointing outwards. Back on y = 0, front -y."""
    a = Asset(name, seed)
    rng = a.rng
    FW, FH, JT = 1.3, 2.3, 0.12
    wood = hp.mix("WoodPale", "Dust", 0.3)
    a.box((FW - 0.2, 0.01, FH - 0.1), (0, -0.005, 0.0), colour="OilBlack", origin='bottom', bevel=0.0)       # the dark beyond
    for sx in (-1, 1):
        a.box((0.1, JT, FH), (sx * (FW / 2 - 0.05), -JT / 2 - 0.01, 0.0), colour="WoodDark", origin='bottom', bevel=0.01)
    a.box((FW, JT, 0.1), (0, -JT / 2 - 0.01, FH - 0.05), colour="WoodDark", bevel=0.01)
    JY = -JT - 0.02                       # the front plane of the frame
    # The door: six vertical boards (hinged at the left jamb), the middle two snapped, then three planks nailed across.
    i0 = len(a.parts)
    bw = 0.15
    heights = [2.05, 2.05, 1.05, 0.62, 1.75, 2.05]
    for i, hgt in enumerate(heights):
        broken_board(a, i * bw, 0.0, bw - 0.006, hgt, 0.04, 0.0, rng, wood, top=hgt < 2.0)
        if hgt < 2.0:
            for k in range(2):            # the long splinters, all pointing out of the room
                splinter(a, (i * bw + 0.04 + k * 0.05, -0.02, hgt - 0.03), (rng.uniform(-0.2, 0.2), -1, rng.uniform(0.1, 0.5)), rng.uniform(0.12, 0.22), 0.016)
    for z, plen, ang in ((0.5, 0.88, 0.0), (1.1, 0.58, 0.0), (1.7, 0.74, 0.0)):
        broken_board(a, 0.0, z, plen, 0.14, 0.03, -0.04, rng, "Plank", right=True, jag=0.035)         # torn off at the free end
        for nx in (0.06, plen * 0.5):
            a.cyl(0.011, 0.018, (nx, -0.082, z + 0.07), rot=(90, 0, 0), colour="Gunmetal", sides=5, bevel=0.0, origin='center')
        for k in range(2):
            splinter(a, (plen - 0.02, -0.06 - k * 0.012, z + 0.03 + k * 0.05), (0.3, -1, 0.1), rng.uniform(0.1, 0.18), 0.016)
    hinge = Vector((-FW / 2 + 0.1, JY, 0.05))
    group_transform(a, i0, Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-58), 4, 'Z'))
    # The planks' other ends are still nailed to the right jamb: stubs with jagged, outward-pointing ends and bent nails.
    for z in (0.5, 1.1, 1.7):
        broken_board(a, FW / 2 - 0.1 - 0.17, z, 0.17, 0.14, 0.03, JY, rng, "Plank", left=True, jag=0.035)
        for k in range(2):
            splinter(a, (FW / 2 - 0.27, JY - 0.012 - k * 0.01, z + 0.04 + k * 0.05), (-0.5, -1, 0.1), rng.uniform(0.1, 0.2), 0.016)
        a.cyl(0.011, 0.07, (FW / 2 - 0.1 - 0.04, JY - 0.045, z + 0.08), rot=(35, 0, 0), colour="Gunmetal", sides=5, bevel=0.0)
    # The snapped halves lie on the floor in front (all under 0.1 m).
    for (x, y, yaw, L) in ((0.2, -1.0, 24, 0.85), (-0.25, -1.5, -61, 0.62), (0.55, -1.25, 80, 0.9)):
        i1 = len(a.parts)
        broken_board(a, -L / 2, 0.0, L, 0.14, 0.03, 0.0, rng, "Plank", right=True, left=True, jag=0.03)
        group_transform(a, i1, Matrix.Translation((x, y, 0.0)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(-90), 4, "X"))
    a.collider((0, -0.08, 1.15), (FW + 0.1, 0.3, 2.3))
    ang = math.radians(-58)
    a.collider((hinge.x + math.cos(ang) * 0.45, hinge.y + math.sin(ang) * 0.45, 1.05), (0.92, 0.14, 2.1), -58)
    return a.build(ao=AO, ao_distance=0.4)


# =================================================================================================================
# 7. Plant Tier 3 (The Deep): where the night shift went and didn't come back
# =================================================================================================================

def prop_helmet_row(name, seed=261):
    """The night shift's helmets in a perfectly even row on a bench: placed by something, not someone. Same spacing, same
    facing, same tilt. Backsplash on the wall (back on y = 0, front -y), stencilled NIGHT SHIFT."""
    a = Asset(name, seed)
    rng = a.rng
    BL, BD, BZ = 2.9, 0.44, 0.92
    a.box((BL, BD, 0.05), (0, -BD / 2 - 0.03, BZ), colour="WoodDark", edge="Steel", bevel=0.012, rust=0.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((0.05, 0.05, BZ - 0.025), (sx * (BL / 2 - 0.1), -BD / 2 - 0.03 + sy * 0.17, 0.0), colour="Gunmetal", origin='bottom', bevel=0.008)
    a.box((BL - 0.2, BD - 0.1, 0.04), (0, -BD / 2 - 0.03, 0.3), colour="Gunmetal", bevel=0.01)     # lower shelf, empty
    hk.panel(a, -BL / 2, BL / 2, BZ + 0.03, BZ + 0.58, 0.0, 0.03, 10, 3, hp.mix("Steel", "Gunmetal", 0.5), 0.15)
    yf = -0.03
    printed(a, "NIGHT SHIFT", STENCIL, 0.14, (0, yf - 0.002, BZ + 0.31), (1, 0, 0), (0, 0, 1), 0.0, "CompanyWhite", max_w=1.7)
    n = 8
    topz = BZ + 0.025
    for i in range(n):
        x = (i - (n - 1) / 2) * 0.34
        yc = -0.27
        s = 0.9
        prof = [(r * s, z * s) for r, z in hk.HAT[:]]
        a.lathe([(0.0, 0.0)] + [(0.163 * s, 0.0)] + [(r * s, z * s) for r, z in hk.HAT[1:]], (x, yc, topz), colour="HatWhite", sides=12)
        a.box((0.3 * s, 0.17, 0.014), (x, yc - 0.13, topz + 0.008), rot=(0, 0, 0), colour="HatWhite", bevel=0.004)          # peak
        a.box((0.03, 0.34 * s, 0.026), (x, yc, topz + 0.15 * s), colour="HatWhite", bevel=0.005)                       # ridge
        a.box((0.07, 0.04, 0.045), (x, yc - 0.15 * s, topz + 0.075), colour="OilBlack", bevel=0.008)                   # headlamp
        # a strip of masking tape on the bench in front of each, a crew number in marker
        flat(a, [[(x - 0.09, -BD - 0.03 + 0.005), (x + 0.09, -BD - 0.03 + 0.005), (x + 0.09, -BD - 0.03 + 0.07), (x - 0.09, -BD - 0.03 + 0.07)]],
             (0, 0, BZ + 0.0252), (1, 0, 0), (0, 1, 0), 0.0, "MaskTape")
        q = hk.scrawl("%02d" % (i + 1), (x, -BD - 0.03 + 0.04), 0.04, rng, jitter=0.012, width=0.14, size_jitter=0.04)
        flat(a, q, (0, 0, BZ + 0.0252), (1, 0, 0), (0, 1, 0), LAYER, "Marker")
    a.collider((0, -0.25, 0.73), (3.0, 0.62, 1.46))
    return a.build(ao=AO, ao_distance=0.3)


def gauge(a, cx, cz, yf, r, needle_deg, sector=None):
    a.cyl(r * 1.15, 0.03, (cx, yf - 0.015, cz), rot=(90, 0, 0), colour="Steel", sides=16, bevel=0.0, origin='center', rust=0.2)
    a.cyl(r, 0.012, (cx, yf - 0.034, cz), rot=(90, 0, 0), colour="ClockFace", sides=16, bevel=0.0, origin='center')
    O, R, U = (cx, yf - 0.0405, cz), (1, 0, 0), (0, 0, 1)
    # a red band at the top of the scale
    pts = [(0, 0)] + [(math.sin(math.radians(t)) * r * 0.92, math.cos(math.radians(t)) * r * 0.92) for t in range(60, 121, 12)]
    flat(a, [pts], O, R, U, LAYER, "FaultRed")
    pts2 = [(0, 0)] + [(math.sin(math.radians(t)) * r * 0.92, math.cos(math.radians(t)) * r * 0.92) for t in range(-120, 0, 20)]
    flat(a, [pts2], O, R, U, LAYER, "Green")
    flat(a, [ellipse(0, 0, r * 0.7, r * 0.7, 16)], O, R, U, LAYER * 2, "ClockFace")
    t = math.radians(needle_deg)
    flat(a, ribbon_quads([(0, 0), (math.sin(t) * r * 0.85, math.cos(t) * r * 0.85)], 0.012, taper=0.4), O, R, U, LAYER * 3, "OilBlack")


def prop_pressure_valve(name, seed=263):
    """A pressure-plant valve panel with its fault lamp still glowing (vertex alpha 0 on the lamp dome). Wall piece, back on
    y = 0, front -y, bottom z = 0, 2.2 m wide, 2.3 m tall. Lamp at (0.7, -0.2, 1.95)."""
    a = Asset(name, seed)
    rng = a.rng
    PW, PH = 2.2, 2.3
    hk.panel(a, -PW / 2, PW / 2, 0.0, PH, 0.0, 0.06, 11, 11, hp.mix("Gunmetal", "YardTeal", 0.3), 0.12)
    yf = -0.06
    # Vertical supply pipe (left) and a horizontal branch with the big valve.
    a.beam((-0.65, yf - 0.16, 0.0), (-0.65, yf - 0.16, PH), 0.3, colour="Steel", kind='pipe', sides=12, rust=0.35)
    for z in (0.35, 1.2, 2.05):
        a.cyl(0.21, 0.06, (-0.65, yf - 0.16, z), colour="Gunmetal", sides=12, bevel=0.0, rust=0.3)
    a.beam((-0.65, yf - 0.16, 1.2), (0.6, yf - 0.16, 1.2), 0.2, colour="Steel", kind='pipe', sides=10, rust=0.35)
    a.box((0.34, 0.3, 0.42), (0.0, yf - 0.16, 1.2), colour="YardTeal", bevel=0.03, rust=0.3)           # valve body
    a.beam((0.0, yf - 0.16, 1.4), (0.0, yf - 0.34, 1.4), 0.07, colour="Steel", kind='pipe', sides=6)     # the stem, toward the viewer
    # the big hand wheel, facing -y: a rim, four spokes, a hub
    WZ, WY = 1.4, yf - 0.4
    revolve(a, [(0.3, -0.025), (0.34, -0.025), (0.34, 0.025), (0.3, 0.025)], "YardRed", loc=(0.0, WY, WZ), rot=(90, 0, 0), sides=18, smooth=False, rust=0.25)
    for k in range(4):
        t = math.radians(k * 45 + 15)
        a.beam((0.0 - math.cos(t) * 0.3, WY, WZ - math.sin(t) * 0.3), (math.cos(t) * 0.3, WY, WZ + math.sin(t) * 0.3), 0.045, colour="YardRed", kind='pipe', sides=5, rust=0.25)
    a.cyl(0.06, 0.07, (0.0, WY, WZ), rot=(90, 0, 0), colour="Gunmetal", sides=8, bevel=0.0, origin='center')
    # gauge cluster on a small plate (right, upper): four dials, one pegged
    a.box((0.9, 0.05, 0.55), (0.55, yf - 0.025, 1.8), colour="Gunmetal", edge="Steel", bevel=0.01, rust=0.2)
    for (gx, gz, nd) in ((0.28, 1.95, 30), (0.52, 1.95, -40), (0.28, 1.65, 80), (0.52, 1.65, 112)):
        gauge(a, gx + 0.04, gz, yf - 0.05, 0.095, nd)
    # fault lamp: housing, then a glowing red dome (glow = vertex alpha 0)
    a.cyl(0.075, 0.07, (0.84, yf - 0.085, 1.95), rot=(90, 0, 0), colour="Steel", sides=10, bevel=0.0, origin='center')
    a.lathe([(0, 0), (0.06, 0.0), (0.075, 0.025), (0.06, 0.055), (0.0, 0.07)], (0.84, yf - 0.115, 1.95), (90, 0, 0), colour="FaultRed", sides=10, glow=True)
    a.box((0.26, 0.012, 0.06), (0.84, yf - 0.006, 1.78), colour="OilBlack", bevel=0.0)
    printed(a, "FAULT", STENCIL, 0.036, (0.84, yf - 0.013, 1.78), (1, 0, 0), (0, 0, 1), 0.0, "CompanyWhite", max_w=0.22)
    # plate: PRESSURE FAULT / SECTOR 3
    a.box((0.7, 0.014, 0.18), (0.45, yf - 0.007, 0.7), colour="Paint", edge="Steel", bevel=0.004)
    printed(a, "PRESSURE FAULT", STENCIL, 0.055, (0.45, yf - 0.0155, 0.74), (1, 0, 0), (0, 0, 1), 0.0, "FaultRed", max_w=0.64)
    printed(a, "SECTOR 3", PAPER, 0.04, (0.45, yf - 0.0155, 0.65), (1, 0, 0), (0, 0, 1), 0.0, "OilBlack", max_w=0.4)
    a.collider((0, -0.25, PH / 2), (PW, 0.6, PH))
    return a.build(ao=AO, ao_distance=0.35)


def prop_ledger_lectern(name, seed=265):
    """A lectern with the Rendering Ledger open on it at the last entry (the night shift's names under YIELD, with weights).
    Free-standing, front (the reader) at -y, origin at the foot centre."""
    a = Asset(name, seed)
    rng = a.rng
    a.box((0.56, 0.46, 0.08), (0, 0, 0.0), colour="Gunmetal", origin='bottom', bevel=0.02, rust=0.25)
    a.beam((0, 0, 0.08), (0, 0, 1.0), 0.14, colour="WoodDark", bevel=0.015)
    a.box((0.2, 0.2, 0.06), (0, 0, 0.5), colour="Gunmetal", bevel=0.01)
    # the sloped desk (22 degrees, rising away from the reader), a ledge at its low edge, and the book
    i0 = len(a.parts)
    a.box((0.78, 0.56, 0.05), (0, 0, 0.0), colour="WoodDark", edge="Steel", bevel=0.015, rust=0.0)
    a.box((0.78, 0.04, 0.04), (0, -0.26, 0.04), colour="WoodDark", bevel=0.008)
    a.box((0.74, 0.46, 0.022), (0, 0.02, 0.036), colour="OilBlack", bevel=0.004)                 # the book's covers
    pz = 0.0475
    a.box((0.36, 0.43, 0.012), (-0.185, 0.02, pz), colour="Paper", bevel=0.0)
    a.box((0.36, 0.43, 0.012), (0.185, 0.02, pz), colour="Paper", bevel=0.0)
    a.box((0.014, 0.44, 0.02), (0.0, 0.02, 0.044), colour="OilBlack", bevel=0.0)                 # the spine in the gutter
    top = pz + 0.006
    # ruled print: left page = the day's lots, right page = the last entry (names and weights)
    P0 = (0, 0.02, top)
    for k, s in enumerate(("13 DEC", "LOT 1127   4310", "LOT 1128   4180")):
        ptext(a, s, PAPER, 0.022, (-0.185, 0.15 - k * 0.055, top + LAYER * 2), (1, 0, 0), (0, 1, 0), 0.0, "OilBlack", max_w=0.3)
    for k, s in enumerate(("YIELD", "DELGADO   81", "OKONKWO   77", "HARTWELL  92", "NAKAMURA  64", "SOLBERG   88", "IBRAHIM   70")):
        ptext(a, s, PAPER, 0.023 if k else 0.028, (0.185, 0.17 - k * 0.052 - (0.03 if k else 0.0), top + LAYER * 2), (1, 0, 0), (0, 1, 0), 0.0, "Dried", max_w=0.3)
    rule = []
    for k in range(9):
        y = -0.15 + k * 0.047
        rule += ribbon_quads([(-0.34, y), (-0.04, y)], 0.0012, taper=1.0)
    flat(a, rule, (0, 0.02, top), (1, 0, 0), (0, 1, 0), LAYER, "PaperBack")
    group_transform(a, i0, Matrix.Translation((0, 0.0, 1.08)) @ Matrix.Rotation(math.radians(22), 4, 'X'))
    a.beam((0.0, 0.0, 1.0), (0.0, 0.0, 1.06), 0.1, colour="WoodDark", bevel=0.0)
    # a ribbon bookmark and a pen on a chain
    tube(a, [(0.0, -0.16, 1.16), (-0.02, -0.26, 1.13), (-0.03, -0.3, 1.04)], [0.006, 0.006, 0.005], "Scarf", sides=4)
    a.collider((0, 0.0, 0.6), (0.82, 0.62, 1.2))
    return a.build(ao=AO, ao_distance=0.3)

# =================================================================================================================
# 8. The Ribcage: a rusted rendering crane over the skeleton, and the company plaque (WORLD-BIBLE 4.7)
# =================================================================================================================

def prop_ribcage_crane(name, seed=271):
    """A portal rendering crane that straddles the Ribcage skeleton (long axis along y). Legs at (+-4.2, +-6.5), top rails at 9.0 m,
    two hoists on cross girders (y = -2.5 and +2.5) lowering chains and big hooks into the ribs. Origin = the centre of the
    footprint on the ground. Hook tips (model coordinates) are listed in HOOKS below. Wax drips only on the hooks (rendering)."""
    a = Asset(name, seed)
    rng = a.rng
    Y = hp.mix("YardYellow", "Rust", 0.22)
    LX, LY, TZ = 4.2, 6.5, 9.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * LX, sy * LY
            a.box((1.3, 1.3, 0.22), (x, y, 0.0), colour="Concrete", origin='bottom', bevel=0.03, dent=0.02)          # footing
            a.box((0.9, 0.9, 0.12), (x, y, 0.22), colour="Gunmetal", origin='bottom', bevel=0.02, rust=0.3)           # base plate
            a.box((0.6, 0.6, TZ - 0.34), (x, y, 0.34), colour=Y, origin='bottom', bevel=0.03, rust=0.45)              # leg
            a.box((0.08, 0.5, TZ - 0.6), (x - sx * 0.34, y, 0.6), colour=hp.shade(Y, 0.8), origin='bottom', bevel=0.01, rust=0.45)   # web
            for k in range(4):                                                                                         # bolts
                a.cyl(0.035, 0.05, (x + (k % 2 * 2 - 1) * 0.34, y + (k // 2 * 2 - 1) * 0.34, 0.34), colour="Steel", sides=6, bevel=0.0)
            # knee braces at the head of the leg towards the rail
            a.beam((x, y - sy * 0.3, TZ - 1.6), (x, y - sy * 1.4, TZ - 0.2), 0.16, colour=Y, rust=0.4, bevel=0.01)
    for sx in (-1, 1):   # the rails along y (box girders with a flange on top)
        a.box((0.5, 14.0, 0.7), (sx * LX, 0, TZ), colour=Y, bevel=0.02, rust=0.4)
        a.box((0.8, 14.0, 0.1), (sx * LX, 0, TZ + 0.4), colour=hp.shade(Y, 0.85), bevel=0.01, rust=0.4)
        a.rail((sx * (LX + 0.3), -6.6, TZ + 0.45), (sx * (LX + 0.3), 6.6, TZ + 0.45), 1.1, Y, post_every=2.2, toe=True)
    for sy in (-1, 1):   # end ties between the leg heads (portal frame)
        a.box((7.9, 0.45, 0.55), (0, sy * LY, TZ - 0.05), colour=Y, bevel=0.02, rust=0.4)
    for sy in (-1, 1):   # X-braces across each portal end, and the operator's cab hung under the east rail
        a.beam((-LX, sy * LY + sy * 0.0, 4.8), (LX, sy * LY, TZ - 0.55), 0.14, colour=hp.shade(Y, 0.85), rust=0.45, bevel=0.01)
        a.beam((LX, sy * LY + sy * 0.0, 4.8), (-LX, sy * LY, TZ - 0.55), 0.14, colour=hp.shade(Y, 0.85), rust=0.45, bevel=0.01)
    a.box((1.3, 1.5, 1.4), (LX - 0.9, -3.6, TZ - 1.5), colour=hp.shade(Y, 0.9), bevel=0.04, rust=0.45)
    a.box((1.0, 0.02, 0.6), (LX - 0.9, -4.36, TZ - 1.3), colour="Glass", bevel=0.0)
    a.box((1.34, 1.54, 0.1), (LX - 0.9, -3.6, TZ - 0.78), colour="Gunmetal", bevel=0.01)
    HOOKS = []
    for hx, hy, drop in ((1.0, -2.5, 3.3), (-1.2, 2.5, 3.8)):
        a.box((7.9, 0.5, 0.52), (0, hy, TZ - 0.04), colour=hp.shade(Y, 0.92), bevel=0.02, rust=0.4)                    # cross girder
        a.box((1.1, 0.9, 0.55), (hx, hy, TZ + 0.55), colour="Gunmetal", bevel=0.04, rust=0.35)                           # the trolley
        a.cyl(0.22, 0.4, (hx, hy, TZ - 0.28), colour="Steel", sides=10, bevel=0.0, origin='center', rot=(90, 0, 0))   # sheave
        end = a.chain((hx, hy, TZ - 0.3), drop, link=0.26, thick=0.07, colour="Steel", sway=(0.0, 0.0))
        a.hook(end + Vector((0, 0, 0.12)), size=1.4, colour="Steel", yaw=90 if hy < 0 else -90)
        HOOKS.append((hx, hy, end.z - 2.1))
        for k in range(3):        # old tallow drying on the hook and the last links
            drip(a, (hx + rng.uniform(-0.06, 0.06), hy + rng.uniform(-0.06, 0.06), end.z + 0.1 - k * 0.05), rng.uniform(0.2, 0.5), 0.02, "TallowAged")
    a.box((0.5, 0.4, 0.8), (-3.4, -4.0, TZ + 0.9), colour="Gunmetal", bevel=0.03, rust=0.4)                              # the operator's pendant, parked
    # a caged ladder up the south-west leg
    a.caged_ladder((-LX - 0.55, -LY, 0.34), TZ - 0.4, (-1, 0, 0), colour=Y, cage_from=2.4)
    print("[hooks] hook tips ~", [(round(x, 2), round(y, 2), round(z, 2)) for x, y, z in HOOKS])
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = (sx * LX - (0.3 if (sx < 0 and sy < 0) else 0.0), sy * LY, 4.65)
            a.collider(c, (1.4 + (0.6 if (sx < 0 and sy < 0) else 0.0), 1.4, 9.3))
    return a.build(ao=AO, ao_distance=0.8)


def prop_plaque_first_yield(name, seed=273):
    """The company plaque beside the Ribcage: a sloped plate on a steel post. Front faces -y, origin at the post's foot."""
    a = Asset(name, seed)
    rng = a.rng
    a.box((0.5, 0.5, 0.1), (0, 0, 0.0), colour="Concrete", origin='bottom', bevel=0.02, dent=0.01)
    a.box((0.11, 0.11, 1.1), (0, 0.0, 0.1), colour="Gunmetal", origin='bottom', bevel=0.01, rust=0.35)
    i0 = len(a.parts)
    W, H, T = 0.96, 0.54, 0.035
    a.box((W + 0.06, T, H + 0.06), (0, 0, 0), colour="Steel", edge="Gunmetal", bevel=0.01, rust=0.3)               # frame
    a.box((W, 0.01, H), (0, -T / 2 - 0.002, 0), colour=hp.mix("YardTeal", "Gunmetal", 0.35), bevel=0.0)             # the enamel plate
    yf = -T / 2 - 0.008
    R, U = (1, 0, 0), (0, 0, 1)
    for x, z in ((-1, 1), (1, 1), (-1, -1), (1, -1)):
        a.cyl(0.014, 0.012, (x * (W / 2 + 0.005), yf - 0.004, z * (H / 2 - 0.02)), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    printed(a, "FIRST YIELD.", STENCIL, 0.095, (0, yf - 0.002, 0.065), R, U, 0.0, "CompanyWhite", max_w=0.84)
    printed(a, "4,180 KG.", STENCIL, 0.08, (0, yf - 0.002, -0.02), R, U, 0.0, "TallowOrange", max_w=0.6)
    ptext(a, "A FAMILY EFFORT.", PAPER, 0.045, (0, yf - 0.002, -0.17), R, U, 0.0, "Paper", max_w=0.7)
    # old tallow crusted along the top edge, run down in two tongues
    wax = [[(-0.46, 0.27), (0.46, 0.27), (0.46, 0.21), (0.3, 0.19), (0.26, 0.145), (0.21, 0.19), (-0.05, 0.2), (-0.1, 0.15), (-0.15, 0.2), (-0.46, 0.21)]]
    flat(a, wax, (0, yf - 0.012, 0), R, U, 0.0, "TallowAged")
    group_transform(a, i0, Matrix.Translation((0, 0.0, 1.58)) @ Matrix.Rotation(math.radians(18), 4, "X"))
    a.collider((0, 0, 0.97), (1.05, 0.5, 1.94))
    return a.build(ao=AO, ao_distance=0.25)


# =================================================================================================================
# 9. Burrow Crater: survey post and lure pad (WORLD-BIBLE 4.8)
# =================================================================================================================

def prop_survey_post(name, seed=281):
    """A tall company survey post with a glowing beacon on top and an enamel plate reading SURVEY POINT B. Origin = foot centre.
    The beacon glows (vertex alpha 0 on the dome); its light belongs at (0, 0, 4.85)."""
    a = Asset(name, seed)
    rng = a.rng
    H = 4.6
    a.cyl(0.42, 0.3, (0, 0, 0), colour="Concrete", sides=10, radius2=0.34, bevel=0.0, rust=0.0)                     # plinth
    a.cyl(0.095, H, (0, 0, 0.3), colour="Steel", sides=10, bevel=0.0, rust=0.35)
    for k in range(7):    # hazard bands: yellow / black, a hand high
        a.cyl(0.103, 0.14, (0, 0, 0.45 + k * 0.28), colour="YardYellow" if k % 2 == 0 else "OilBlack", sides=10, bevel=0.0, rust=0.2)
    for sx in (-1, 1):    # diagonal braces to the plinth
        a.beam((sx * 0.38, 0, 0.3), (sx * 0.1, 0, 1.9), 0.06, colour="Gunmetal", rust=0.4, bevel=0.0)
        a.beam((0, sx * 0.38, 0.3), (0, sx * 0.1, 1.9), 0.06, colour="Gunmetal", rust=0.4, bevel=0.0)
    for k in range(4):
        t = math.radians(45 + 90 * k)
        a.cyl(0.03, 0.04, (math.cos(t) * 0.34, math.sin(t) * 0.34, 0.3), colour="Steel", sides=6, bevel=0.0)
    # the survey plate, facing -y, a metre and a half up
    pz = 2.05
    a.box((0.62, 0.025, 0.4), (0, -0.14, pz), colour="CompanyWhite", edge="Steel", bevel=0.01, rust=0.1)
    a.box((0.6, 0.02, 0.06), (0, -0.14, pz + 0.17), colour="YardRed", bevel=0.0)
    for sx in (-1, 1):
        a.beam((sx * 0.22, -0.14, pz - 0.15), (sx * 0.05, -0.05, pz - 0.15), 0.025, colour="Steel", bevel=0.0)
        a.beam((sx * 0.22, -0.14, pz + 0.15), (sx * 0.05, -0.05, pz + 0.15), 0.025, colour="Steel", bevel=0.0)
    yf = -0.14 - 0.0125 - 0.002
    R, U = (1, 0, 0), (0, 0, 1)
    printed(a, "SURVEY POINT B.", STENCIL, 0.045, (0, yf - 0.0, pz + 0.04), R, U, 0.0, "YardRed", max_w=0.54)
    printed(a, "DO NOT DRILL.", STENCIL, 0.045, (0, yf - 0.0, pz - 0.065), R, U, 0.0, "OilBlack", max_w=0.54)
    # the beacon: a cage, the glowing dome, a visor above
    TZ = 0.3 + H
    a.cyl(0.2, 0.06, (0, 0, TZ), colour="Gunmetal", sides=10, bevel=0.0, rust=0.3)
    a.lathe([(0.0, 0.0), (0.17, 0.0), (0.2, 0.08), (0.16, 0.2), (0.07, 0.27), (0.0, 0.29)], (0, 0, TZ + 0.06), colour="Sodium", sides=12, glow=True)
    for k in range(6):
        t = 2 * math.pi * k / 6
        a.beam((math.cos(t) * 0.205, math.sin(t) * 0.205, TZ + 0.065), (math.cos(t) * 0.075, math.sin(t) * 0.075, TZ + 0.335), 0.02, colour="Gunmetal", kind='pipe', sides=4)
    a.cyl(0.24, 0.05, (0, 0, TZ + 0.37), colour="Gunmetal", sides=12, radius2=0.12, bevel=0.0, rust=0.3)
    a.collider((0, 0, 2.5), (0.5, 0.5, 5.0))
    return a.build(ao=AO, ao_distance=0.4)


def ring_poly(rng, r, w, wob, n=36):
    """A wobbly closed ring as ribbon quads (a stain ring)."""
    pts = []
    ph = rng.uniform(0, 6)
    for i in range(n + 1):
        t = 2 * math.pi * (i % n) / n
        rr = r * (1 + wob * math.sin(t * 3 + ph) + wob * 0.5 * math.sin(t * 7 + ph * 2))
        pts.append((math.cos(t) * rr, math.sin(t) * rr))
    return ribbon_quads(pts, [w * (0.8 + 0.4 * math.sin(i * 0.7 + ph)) for i in range(n + 1)], taper=1.0)


def prop_lure_pad(name, seed=283):
    """A cast-iron lure plate (2.5 m across) with a socket in the middle and old dried lure-stain rings. Flat: 0.095 m at the
    socket collar, 0.05 m plate. Origin = centre, on the ground. No collider."""
    a = Asset(name, seed)
    rng = a.rng
    oct_ = [(math.cos(math.radians(22.5 + 45 * k)) * 1.35, math.sin(math.radians(22.5 + 45 * k)) * 1.35) for k in range(8)]
    a.prism(oct_, 0.05, loc=(0, 0, 0.0), colour="Iron", edge="IronLight", bevel=0.012, rust=0.25, centered=False)
    # raised rim lip on the plate edge: eight short bars; bolts in the corners
    for k in range(8):
        t = math.radians(45 * k)
        a.cyl(0.045, 0.014, (math.cos(t) * 1.12, math.sin(t) * 1.12, 0.05), colour="Gunmetal", sides=6, bevel=0.0, rust=0.2)
    # the socket: a collar and a dark well
    revolve(a, [(0.14, 0.05), (0.26, 0.05), (0.26, 0.095), (0.14, 0.095)], "Iron", loc=(0, 0, 0), sides=14, smooth=False, rust=0.3)
    a.cyl(0.14, 0.004, (0, 0, 0.052), colour="OilBlack", sides=14, bevel=0.0)
    for k in range(4):          # the lugs the canister turns against
        t = math.radians(45 + 90 * k)
        a.box((0.06, 0.05, 0.03), (math.cos(t) * 0.18, math.sin(t) * 0.18, 0.11), rot=(0, 0, math.degrees(t)), colour="IronLight", bevel=0.008)
    # lure stains, ring on ring: dried amber over rust, each ring its own layer
    O, R, U = (0, 0, 0.0505), (1, 0, 0), (0, 1, 0)
    for k, (r, w, c) in enumerate(((0.42, 0.05, "LureStain"), (0.64, 0.07, "LureStain2"), (0.9, 0.06, "LureStain"), (1.12, 0.08, "LureStain2"))):
        flat(a, ring_poly(rng, r, w, 0.04), O, R, U, LAYER * (k + 1), c)
    # splashes where the canister was poured: a few blobs on the plate
    flat(a, [ellipse(rng.uniform(-0.9, 0.9), rng.uniform(-0.9, 0.9), rng.uniform(0.04, 0.12), rng.uniform(0.03, 0.08), 8, rng.uniform(0, 3)) for _ in range(9)],
         O, R, U, LAYER * 6, "LureStain")
    # stain rings continue on the dust round the plate (partial arcs, ground level)
    arcs = []
    for r, w in ((1.62, 0.09), (1.95, 0.07)):
        a0 = rng.uniform(0, 3)
        pts = [(math.cos(a0 + t) * r, math.sin(a0 + t) * r) for t in [i * 0.1 for i in range(int(rng.uniform(30, 48)))]]
        arcs += ribbon_quads(pts, [w * (0.7 + 0.5 * math.sin(i * 0.5)) for i in range(len(pts))], taper=0.6)
    flat(a, arcs, (0, 0, 0.0065), R, U, 0.0, "LureStain")
    return a.build(ao=AO, ao_distance=0.2)


# =================================================================================================================
# 10. The plant gate: WELCOME BACK! (WORLD-BIBLE 4.6: the company's welcome)
# =================================================================================================================

def prop_gate_welcome(name, seed=291):
    """The plant's gate arch: two posts and a sign across, 'WELCOME BACK!' with a cheerful Mr. Wick waving (print art from
    mr_wick_art). Sign bottom at 3.75 m: walk under it. Front faces -y; origin at the centre of the gap on the ground."""
    a = Asset(name, seed)
    rng = a.rng
    PX, SH = 3.4, 5.9
    for sx in (-1, 1):
        a.box((1.1, 1.1, 0.5), (sx * PX, 0, 0.0), colour="Concrete", origin='bottom', bevel=0.04, dent=0.02)
        a.box((0.7, 0.7, SH - 0.5), (sx * PX, 0, 0.5), colour=hp.mix("Concrete", "Steel", 0.35), origin='bottom', bevel=0.04, rust=0.1, dent=0.01)
        for k in range(5):     # hazard stripe band at the foot
            a.box((0.74, 0.74, 0.12), (sx * PX, 0, 0.62 + k * 0.24), colour="YardYellow" if k % 2 == 0 else "OilBlack", bevel=0.0)
        a.box((0.9, 0.9, 0.12), (sx * PX, 0, SH), colour="Gunmetal", bevel=0.02, rust=0.3)
        # a floodlight on each post top
        a.beam((sx * PX, 0, SH + 0.1), (sx * PX, -0.2, SH + 0.5), 0.07, colour="Gunmetal", rust=0.3, bevel=0.0)
        a.box((0.5, 0.2, 0.3), (sx * PX, -0.32, SH + 0.62), rot=(15, 0, 0), colour="Gunmetal", bevel=0.03, rust=0.3)
        a.box((0.42, 0.02, 0.22), (sx * PX, -0.43, SH + 0.62), rot=(15, 0, 0), colour="Glass", bevel=0.0)
    # the sign: a frame of angle iron and a cream enamel face, orange bands top and bottom
    SW, SHT, SZ = 7.7, 2.1, 3.7
    YB = -0.5                                             # back of the sign (it hangs in front of the posts)
    a.box((SW, 0.1, SHT), (0, YB - 0.05, SZ), origin='bottom', colour="Steel", edge="Gunmetal", bevel=0.03, rust=0.2)
    yf = YB - 0.1
    a.box((SW - 0.2, 0.02, SHT - 0.2), (0, yf - 0.01, SZ + 0.1), origin='bottom', colour="CompanyWhite", bevel=0.0, rust=0.15)
    a.box((SW - 0.2, 0.025, 0.22), (0, yf - 0.0125, SZ + SHT - 0.32), colour="TallowOrange", bevel=0.0)
    a.box((SW - 0.2, 0.025, 0.22), (0, yf - 0.0125, SZ + 0.21), colour="TallowOrange", bevel=0.0)
    for sx in (-1, 1):
        for k in range(8):
            a.cyl(0.025, 0.02, (sx * (SW / 2 - 0.1), yf - 0.02, SZ + 0.15 + k * 0.2), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    # brackets tying the sign to the posts
    for sx in (-1, 1):
        a.box((0.2, 0.25, 0.8), (sx * (PX + 0.2), -0.3, SZ + 0.9), colour="Gunmetal", bevel=0.02, rust=0.3)
    # Mr. Wick (modern, waving) on the left, the lettering on the right
    Oy = yf - 0.0205
    art = wa.figure("wave", head=False)
    bx0, by0, bx1, by1 = art.bounds()
    s = 1.32 / (by1 - by0)
    cx, zb = -SW / 2 + 1.3, SZ + 0.38
    at = (cx - (bx0 + bx1) / 2 * s, zb - by0 * s)
    mw.put_art(a, art, wa.COLOUR, (0.0, Oy, 0.0), at, s, 1)
    R, U = (1, 0, 0), (0, 0, 1)
    printed(a, "WELCOME BACK!", STENCIL, 0.5, (1.1, Oy - LAYER * 7, SZ + 1.2), R, U, 0.0, "#1D3550", max_w=5.0)
    printed(a, "TALLOW & SONS  RENDERING PLANT 3", STENCIL, 0.12, (1.1, Oy - LAYER * 7, SZ + 0.68), R, U, 0.0, "#1D3550", max_w=5.0)
    a.streaks((-SW / 2 + 0.2, yf - 0.0, SZ + 0.2), (1, 0, 0), (0, 0, -1), (0, -1, 0), SW - 0.4, 7, length=(0.15, 0.5), colour="OxideDark")
    for sx in (-1, 1):
        a.collider((sx * PX, 0, SH / 2), (1.1, 1.1, SH))
    return a.build(ao=AO, ao_distance=0.8)

# ##MORE-BUILDERS##

# =================================================================================================================
# MAIN: build, check, render, export
# =================================================================================================================

BUILDERS = [
    ("vignette_hanging_container", vignette_hanging_container),
    ("prop_forklift_torn", prop_forklift_torn),
    ("prop_lunch_tin", prop_lunch_tin),
    ("vignette_quarry_barricade", vignette_quarry_barricade),
    ("prop_drum_rolled", prop_drum_rolled),
    ("vignette_pipe_mouth", vignette_pipe_mouth),
    ("prop_ladder_fallen", prop_ladder_fallen),
    ("vignette_wreck_camp", vignette_wreck_camp),
    ("prop_sos_panel", prop_sos_panel),
    ("prop_time_clock", prop_time_clock),
    ("prop_canteen_table", prop_canteen_table),
    ("prop_coat_hooks", prop_coat_hooks),
    ("prop_vat_toppled", prop_vat_toppled),
    ("prop_office_door_barricaded", prop_office_door_barricaded),
    ("prop_helmet_row", prop_helmet_row),
    ("prop_pressure_valve", prop_pressure_valve),
    ("prop_ledger_lectern", prop_ledger_lectern),
    ("prop_ribcage_crane", prop_ribcage_crane),
    ("prop_plaque_first_yield", prop_plaque_first_yield),
    ("prop_survey_post", prop_survey_post),
    ("prop_lure_pad", prop_lure_pad),
    ("prop_gate_welcome", prop_gate_welcome),
]

WALL = {}     # model name -> the mount height used for its render (wall pieces)
GLOWS = {}    # model name -> flame/lamp light energy for an extra dusk render
CAM = {
    "vignette_hanging_container": [("", 35, 12, 40, 0.8), ("_curtain", 25, 8, 40, 1.0, (3.5, 0.0, 1.6), 9.0)],
    "prop_forklift_torn": [("", 150, 24, 50, 0.95), ("_seat", 25, 42, 50, 1.0, (0.0, 0.5, 1.05), 2.5), ("_front", 25, 12, 50, 0.95)],
    "prop_lunch_tin": [("", 20, 30, 50, 0.9)],
    "vignette_quarry_barricade": [("", 22, 24, 35, 1.0, (0.0, -2.0, 0.9), 15.5), ("_gap", -22, 12, 40, 1.0, (0.0, -1.3, 0.9), 10.0)],
    "prop_drum_rolled": [("", 35, 24, 50, 0.9)],
    "vignette_pipe_mouth": [("", 28, 16, 45, 0.85)],
    "prop_ladder_fallen": [("", 30, 28, 50, 0.9)],
    "vignette_wreck_camp": [("", 18, 30, 38, 1.0, (0.9, 0.3, 0.3), 10.5), ("_beds", 20, 28, 45, 1.0, (-0.3, 0.3, 0.3), 5.5)],
    "prop_sos_panel": [("", 25, 15, 50, 0.95)],
}

WALL.update({"prop_time_clock": 0.6, "prop_office_door_barricaded": 0.0, "prop_helmet_row": 0.0, "prop_pressure_valve": 0.0,
             "prop_coat_hooks": 0.0})
CAM.update({
    "prop_time_clock": [("", 14, 4, 50, 0.95)],
    "prop_canteen_table": [("", 30, 26, 50, 0.95)],
    "prop_coat_hooks": [("", 14, 6, 50, 0.95)],
    "prop_vat_toppled": [("", 28, 30, 38, 0.95)],
    "prop_office_door_barricaded": [("", -28, 10, 50, 0.95)],
    "prop_helmet_row": [("", 18, 14, 50, 0.95)],
    "prop_pressure_valve": [("", 20, 6, 50, 0.95)],
    "prop_ledger_lectern": [("", 24, 20, 50, 0.95), ("_page", 4, 50, 55, 1.0, (0.0, 0.0, 1.1), 0.9)],
})
CAM.update({
    "prop_ribcage_crane": [("", 32, 14, 38, 0.9), ("_hooks", 8, 6, 40, 1.0, (0.0, 0.0, 5.5), 21.0)],
    "prop_plaque_first_yield": [("", 18, 10, 50, 1.0)],
    "prop_survey_post": [("", 30, 12, 40, 0.9)],
    "prop_lure_pad": [("", 25, 38, 40, 0.95)],
    "prop_gate_welcome": [("", 14, 8, 40, 0.9)],
})

def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built = {}
    for name, make in BUILDERS:
        if ONLY and name not in ONLY:
            continue
        print("building", name, flush=True)
        built[name] = make(name)
    for name, ob in built.items():
        print(f"[tris] {name}: {triangles(ob)}  size {tuple(round(d, 2) for d in ob.dimensions)}")
        try:
            hk.fit_report(ob, hp.COLLIDERS.get(name, []))
        except TypeError:
            print(f"[fit] {name}: inside its boxes")
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    hp.setup_look()
    bpy.context.scene.view_layers[0].freestyle_settings.linesets[0].select_border = False
    hp.ground(600.0, lumps=0.0)

    if "norender" not in ARGS:
        for name, ob in built.items():
            for other in built.values():
                other.hide_render = other is not ob
            extra = None
            if name in WALL:
                ob.location = (0, 0, WALL[name])
                extra = hk.backdrop("wall", WALL[name]) if "nobackdrop" not in ARGS else None
            else:
                ob.location = (0, 0, 0)
            bpy.context.view_layer.update()
            for entry in CAM.get(name, [("", 25, 15, 50, 1.0)]):
                suffix, yaw, pitch, lens, margin = entry[:5]
                if len(entry) > 5:   # a close-up: target (model coordinates) and distance
                    tx, ty, tz = entry[5]
                    cam = hp.camera("Cam_" + name + suffix, (tx, ty, tz + ob.location.z), entry[6], yaw=yaw, pitch=pitch, lens=lens)
                else:
                    cam = hp.frame(ob, yaw=yaw, pitch=pitch, lens=lens, margin=margin)
                d = (cam.location - ob.location).length
                hp.set_fog(d * 1.6, d * 8.0, 0.7)
                hp.render(cam, os.path.join(OUT, f"{name}{suffix}.png"))
            if extra is not None:
                me = extra.data
                bpy.data.objects.remove(extra)
                bpy.data.meshes.remove(me)
            ob.location = (0, 0, 0)
        for ob in built.values():
            ob.hide_render = True

    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        for name, ob in built.items():
            ob.location = (0, 0, 0)
            ob.hide_render = False
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
        hp.merge_colliders(os.path.join(FBX, "colliders_kit.json"), list(built))
        print("exported", len(built), "models")

    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "dross_vignettes.blend"))


if __name__ == "__main__":
    main()
