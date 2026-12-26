"""
Dross batch 2: wreckage, machinery and the Rendering Plant shell (docs/art/DROSS-THEME.md, section 7).
These replace the code-built PropKit props one for one: every model keeps the old prop's collision footprint
and orientation (Blender axes: x right, y forward, z up; the game converts to Unity (x, z, y)).
  blender -b -P tools/blender/dross_batch2.py -- [only=name,name] [noao] [norender] [plain] [export]
The horror layer (docs/art/HORROR-LAYER.md as trimmed by docs/WORLD-BIBLE.md section 5: wax only where rendering
happened, Mr. Wick intact except at the Wreck, traces of lost crews) is on by default;
'plain' builds the previous, approved versions exactly (no horror parts, same geometry and colours).
Renders go to docs/art/renders/horror/batch2/ (with 'plain': its before/ folder), the .blend next to them, FBX
(with 'export') to HazardPay/My project/Assets/_Project/Art/Models/Dross/ and the collision boxes to
colliders_batch2.json there.
"""
import json
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
import mr_wick_art as wa  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Dross")
FONTS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "UI", "Fonts")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS
HORROR = "plain" not in ARGS
OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "batch2", *(() if HORROR else ("before",)))

# Bone for the creature skull (the only colour this batch adds).
hp.PALETTE.setdefault("Bone", "#D8CFB8")

if "parts" in ARGS:   # debugging: the most expensive parts of each asset, before they are joined
    _build = Asset.build

    def _report_build(self, *args, **kwargs):
        rows = sorted(((sum(len(f.vertices) - 2 for f in p.data.polygons), i, p) for i, p in enumerate(self.parts)),
                      key=lambda r: -r[0])
        print(f"[parts] {self.name}: {len(rows)} parts, {sum(r[0] for r in rows)} tris")
        for t, i, p in rows[:14]:
            c = sum((v.co for v in p.data.vertices), Vector()) / max(1, len(p.data.vertices))
            print(f"    {t:5d}  part{i} at {tuple(round(x, 2) for x in c)}")
        return _build(self, *args, **kwargs)
    Asset.build = _report_build


# =================================================================================================================
# Shape helpers (built on Asset._finish, so every part is painted, bevelled and audited like the toolkit's own)
# =================================================================================================================

def _mk(a, bm, colour, edge=None, bevel=0.0, rust=0.0, smooth=False, glow=False, angle=40, matrix=None):
    return a._finish(bm, matrix or Matrix.Identity(4), colour, edge, bevel, 1, rust, smooth, glow, angle, 0)


def loft(a, rings, colour, caps=True, **kw):
    """Skins a list of rings (each a list of 3D points, same count) into a closed solid."""
    bm = bmesh.new()
    vs = [[bm.verts.new(Vector(p)) for p in r] for r in rings]
    n = len(rings[0])
    for k in range(len(vs) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((vs[k][i], vs[k][j], vs[k + 1][j], vs[k + 1][i]))
    if caps:
        bm.faces.new(list(reversed(vs[0])))
        bm.faces.new(vs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, **kw)


def newell(pts):
    n = Vector((0.0, 0.0, 0.0))
    for i in range(len(pts)):
        p, q = pts[i], pts[(i + 1) % len(pts)]
        n.x += (p.y - q.y) * (p.z + q.z)
        n.y += (p.z - q.z) * (p.x + q.x)
        n.z += (p.x - q.x) * (p.y + q.y)
    return n.normalized()


def slab(a, pts, thick, colour, **kw):
    """A flat plate: a planar outline (3D points, in order) thickened by 'thick' about its plane."""
    P = [Vector(p) for p in pts]
    n = newell(P)
    bm = bmesh.new()
    f = [bm.verts.new(p + n * thick / 2) for p in P]
    b = [bm.verts.new(p - n * thick / 2) for p in P]
    bm.faces.new(f)
    bm.faces.new(list(reversed(b)))
    for i in range(len(P)):
        j = (i + 1) % len(P)
        bm.faces.new((b[i], b[j], f[j], f[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, **kw)


def on_plane(origin, u, v, pts2d):
    o, u, v = Vector(origin), Vector(u), Vector(v)
    return [o + u * x + v * y for x, y in pts2d]


def revolve(a, profile, colour, loc=(0, 0, 0), rot=(0, 0, 0), sides=12, smooth=True, rust=0.0, edge=None, wobble=None):
    """Spins a CLOSED (radius, z) outline around Z with no caps: a ring or a tyre (a hole in the middle)."""
    bm = bmesh.new()
    rings = []
    for s in range(sides):
        ang = 2 * math.pi * s / sides
        ring = []
        for k, (r, z) in enumerate(profile):
            rr = r + (wobble(s, k, r) if wobble else 0.0)
            ring.append(bm.verts.new((math.cos(ang) * rr, math.sin(ang) * rr, z)))
        rings.append(ring)
    m = len(profile)
    for s in range(sides):
        t = (s + 1) % sides
        for k in range(m):
            l = (k + 1) % m
            bm.faces.new((rings[s][k], rings[t][k], rings[t][l], rings[s][l]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return a._finish(bm, hp.xform(loc, rot), colour, edge, 0, 1, rust, smooth, False, 40, 0)


def taper(a, p0, p1, r0, r1, colour, sides=8, smooth=True, rust=0.0, edge=None):
    """A cone/cylinder from p0 (radius r0) to p1 (radius r1)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r0, radius2=max(r1, 0.004),
                          depth=d.length)
    m = Matrix.Translation((p0 + p1) / 2) @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    return a._finish(bm, m, colour, edge, 0, 1, rust, smooth, False, 40, 0)


def tube(a, path, radii, colour, sides=8, smooth=True, rust=0.0, tall=1.0):
    """A tapering round tube along a path (horns, bent pipes): rings kept square to the path, no twisting."""
    path = [Vector(p) for p in path]
    rings, side = [], None
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            side = (side - t * side.dot(t)).normalized()
        up = side.cross(t)
        r = max(radii[i], 0.004)
        rings.append([p + (side * math.cos(2 * math.pi * k / sides) + up * tall * math.sin(2 * math.pi * k / sides)) * r
                      for k in range(sides)])
    return loft(a, rings, colour, smooth=smooth, rust=rust)


def ball(a, p, r, colour, sides=10, rust=0.0):
    prof = [(0.0, -r), (r * 0.72, -r * 0.7), (r, 0.0), (r * 0.72, r * 0.7), (0.0, r)]
    return a.lathe(prof, tuple(p), colour=colour, sides=sides, rust=rust)


def pipe_run(a, pts, d, colour, sides=10, rust=0.3, joints=True):
    pts = [Vector(p) for p in pts]
    for i in range(len(pts) - 1):
        a.beam(pts[i], pts[i + 1], d, colour=colour, kind='pipe', sides=sides, rust=rust)
    if joints:
        for p in pts[1:-1]:
            ball(a, p, d * 0.56, colour, sides=sides, rust=rust)


def strap(a, pts, width, side, colour, thick=0.008):
    """A flat strap (webbing) along a polyline; 'side' is the across direction."""
    s = Vector(side).normalized() * width / 2
    for i in range(len(pts) - 1):
        p, q = Vector(pts[i]), Vector(pts[i + 1])
        slab(a, [p - s, p + s, q + s, q - s], thick, colour)


def drips(a, origin, right, down, normal, width, count, length=(0.15, 0.5), wid=(0.015, 0.045), colour="Dried", thick=0.006):
    """Like Asset.streaks, but narrow: rust runs scaled for small props (wide streaks read as fangs up close)."""
    o, r, d, n = Vector(origin), Vector(right), Vector(down), Vector(normal)
    for k in range(count):
        u = a.rng.uniform(0.0, width)
        w = a.rng.uniform(*wid)
        L = a.rng.uniform(*length)
        base = o + r * u + n * (0.006 + 0.003 * k)
        pts = [base, base + r * w, base + r * (w * 0.7) + d * (L * 0.6), base + r * (w * 0.5) + d * L,
               base + r * (w * 0.3) + d * (L * 0.65)]
        c = hp.mix(colour, "DriedLight", a.rng.uniform(0.0, 0.5))
        slab(a, [p + n * thick / 2 for p in pts], thick, c)


def corrugated(length, depth=0.045, pitch=0.3):
    """Top-view outline of a corrugated wall along X (ridges facing -Y), extruded up (as in batch 1)."""
    pts = []
    x = -length / 2
    n = max(1, int(round(length / pitch)))
    step = length / n
    for _ in range(n):
        pts += [(x, 0.0), (x + step * 0.18, -depth), (x + step * 0.5, -depth), (x + step * 0.68, 0.0)]
        x += step
    pts.append((length / 2, 0.0))
    pts += [(length / 2, 0.03), (-length / 2, 0.03)]
    return pts


FACING = {'-y': 0, '+y': 180, '-x': -90, '+x': 90}


def clad(a, at, length, z0, z1, facing, colour, pitch=0.55, depth=0.045, rust=0.35):
    """Corrugated cladding: 'at' is the (x, y) of the panel centre on the wall plane (ridges stand out by depth)."""
    return a.prism(corrugated(length, depth, pitch), z1 - z0, loc=(at[0], at[1], z0), rot=(0, 0, FACING[facing]),
                   colour=colour, bevel=0, rust=rust, centered=False)


# =================================================================================================================
# The horror layer (docs/art/HORROR-LAYER.md, trimmed by docs/WORLD-BIBLE.md section 5). Every builder adds these
# at its end, after the plain model, so 'plain' (HORROR off) runs exactly the old code with the same random numbers.
#   Tallow Rot, only where rendering happened: the vats and the plant (drips, curtains, pools); caged company
#   candles. No teeth or bones in this batch (those belong to plant Tier 3 and the Ribcage).
#   Mr. Wick (mr_wick_art.py): intact and cheerful on company property (the plant's faded v1 mural, stickers on
#   lockers, pods, the tank, the sign); defaced only at the Wreck.
#   Lost crews: a boot, name tapes crossed out, a child's drawing. No handprints, no tally marks (the Wreck's one
#   tally wall is its own prop).
# Rules kept: no coplanar overlaps (decals step 2.5 mm apart, strokes are ridges), glow = vertex alpha 0,
# no gore, colliders unchanged (pools are 3-9 cm high, so they never snag).
# =================================================================================================================

for _k, _v in (("TallowFresh", "#E9DFBE"), ("TallowAged", "#D6C48A"), ("TallowDirty", "#A89468"), ("Grease", "#7A6A48"),
               ("Soot", "#2A2420"), ("Tooth", "#E7E0CB"), ("ToothRoot", "#B9AE92"), ("Tape", "#C8BB96"),
               ("Brass", "#B08D3C"), ("Scratch", "#B4AFA6"), ("Flame", "#FFC45C")):
    hp.PALETTE.setdefault(_k, _v)

STEP = 0.0025    # decal layers sit this far apart: more than the audit's 2 mm, so stacked paint never z-fights
LIGHTS = {}      # model -> lit candle flames (the game should give each a small flickering point light)
SPOTS = {}       # model -> named points of interest (close-up render targets)
BOUNDS = {}      # model -> bounds of the plain model (so before/after renders use the same camera)
GREASE = hp.mix("Grease", "Soot", 0.45)


def keep_bounds(a):
    """Records the bounds of the parts built so far (the plain model): the render camera frames these."""
    xs, ys, zs = [], [], []
    for p in a.parts:
        for v in p.data.vertices:
            xs.append(v.co.x)
            ys.append(v.co.y)
            zs.append(v.co.z)
    BOUNDS[a.name] = (Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs))))


def spot(a, key, p):
    SPOTS.setdefault(a.name, {})[key] = Vector(p)


def tallow(a, fresh=0.45, dirty=0.15):
    """A wax colour: mostly fresh and aged tallow, some dirty."""
    r = a.rng.random()
    base = "TallowFresh" if r < fresh else ("TallowDirty" if r > 1.0 - dirty else "TallowAged")
    return hp.mix(base, "TallowAged", a.rng.uniform(0.0, 0.3))


def group(a, matrix, fn):
    """Builds fn()'s parts in a local frame, then moves them all by 'matrix'."""
    n0 = len(a.parts)
    out = fn()
    for p in a.parts[n0:]:
        p.data.transform(matrix)
    return out


def recolour(ob, colour, test):
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    for p in ob.data.polygons:
        if test(p.center, p.normal):
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


class Surface:
    """A flat surface to draw on: origin, right and up (unit vectors); its outward normal is right x up."""

    def __init__(self, origin, right, up):
        self.o, self.r, self.u = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
        self.n = self.r.cross(self.u).normalized()

    def p(self, x, y, lift=0.0):
        return self.o + self.r * x + self.u * y + self.n * lift


def face_on(origin, normal, up=(0, 0, 1)):
    """A Surface on a face with outward 'normal', upright (right = up x normal, as a viewer facing it sees it)."""
    n = Vector(normal).normalized()
    r = Vector(up).cross(n).normalized()
    return Surface(origin, r, n.cross(r))


def ellipse(cx, cy, rx, ry, n=12, rng=None, jag=0.0, start=0.0):
    pts = []
    for i in range(n):
        t = start + math.tau * i / n
        k = 1.0 + (rng.uniform(-jag, jag) if rng else 0.0)
        pts.append((cx + math.cos(t) * rx * k, cy + math.sin(t) * ry * k))
    return pts


def arc_band(cx, cy, r0, r1, a0, a1, n=10):
    """A thick arc (a smile): degrees a0 -> a1 between radii r0 and r1."""
    ts = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    return [(cx + math.cos(t) * r1, cy + math.sin(t) * r1) for t in ts] + \
           [(cx + math.cos(t) * r0, cy + math.sin(t) * r0) for t in reversed(ts)]


def decal(a, S, pts, colour, layer=0, thick=0.0015, glow=False):
    """Flat paint on a surface: a thin plate on its own layer (layers are STEP apart, never coplanar)."""
    lift = 0.0012 + layer * STEP + thick / 2
    return slab(a, [S.p(x, y, lift) for x, y in pts], thick, colour, glow=glow)


def top_of(layer, thick=0.0015):
    """Height of the front of a decal layer (for drawing strokes on top of it)."""
    return 0.0012 + layer * STEP + thick


def stroke(a, p, q, w, h, n, colour):
    """One scratched or daubed stroke: a low diamond-section ridge from p to q on a surface with normal n. Its faces
    lean with the stroke's direction, so crossing strokes are never coplanar."""
    p, q, n = Vector(p), Vector(q), Vector(n).normalized()
    d = q - p
    if d.length < 1e-4:
        return None
    dn = d.normalized()
    sd = dn.cross(n).normalized()
    p, q = p - dn * w * 0.3, q + dn * w * 0.3
    bm = bmesh.new()

    def ring(c):
        return [bm.verts.new(c - sd * w / 2), bm.verts.new(c + n * h), bm.verts.new(c + sd * w / 2),
                bm.verts.new(c - n * max(h, 0.0015))]
    A, B = ring(p), ring(q)
    bm.faces.new(A)
    bm.faces.new(list(reversed(B)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((A[i], A[j], B[j], B[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour)


# Hand-drawn capitals on a 0.6 x 1 grid: each letter is a few polylines (strokes, not a font).
GLYPHS = {
    "A": [[(0, 0), (0.3, 1), (0.6, 0)], [(0.12, 0.4), (0.48, 0.4)]],
    "B": [[(0, 0), (0, 1), (0.42, 1), (0.55, 0.88), (0.55, 0.62), (0.42, 0.52), (0, 0.52)],
          [(0.42, 0.52), (0.6, 0.4), (0.6, 0.12), (0.45, 0), (0, 0)]],
    "C": [[(0.6, 0.85), (0.45, 1), (0.15, 1), (0, 0.8), (0, 0.2), (0.15, 0), (0.45, 0), (0.6, 0.15)]],
    "D": [[(0, 0), (0, 1), (0.35, 1), (0.6, 0.75), (0.6, 0.25), (0.35, 0), (0, 0)]],
    "E": [[(0.6, 1), (0, 1), (0, 0), (0.6, 0)], [(0, 0.52), (0.45, 0.52)]],
    "F": [[(0.6, 1), (0, 1), (0, 0)], [(0, 0.52), (0.45, 0.52)]],
    "G": [[(0.6, 0.85), (0.45, 1), (0.15, 1), (0, 0.8), (0, 0.2), (0.15, 0), (0.45, 0), (0.6, 0.15), (0.6, 0.45),
           (0.32, 0.45)]],
    "H": [[(0, 0), (0, 1)], [(0.6, 0), (0.6, 1)], [(0, 0.5), (0.6, 0.5)]],
    "I": [[(0.3, 0), (0.3, 1)]],
    "K": [[(0, 0), (0, 1)], [(0.6, 1), (0, 0.4)], [(0.2, 0.6), (0.6, 0)]],
    "L": [[(0, 1), (0, 0), (0.55, 0)]],
    "M": [[(0, 0), (0, 1), (0.3, 0.45), (0.6, 1), (0.6, 0)]],
    "N": [[(0, 0), (0, 1), (0.6, 0), (0.6, 1)]],
    "O": [[(0.15, 0), (0, 0.2), (0, 0.8), (0.15, 1), (0.45, 1), (0.6, 0.8), (0.6, 0.2), (0.45, 0), (0.15, 0)]],
    "P": [[(0, 0), (0, 1), (0.45, 1), (0.6, 0.85), (0.6, 0.62), (0.45, 0.48), (0, 0.48)]],
    "R": [[(0, 0), (0, 1), (0.45, 1), (0.6, 0.85), (0.6, 0.65), (0.45, 0.5), (0, 0.5)], [(0.3, 0.5), (0.6, 0)]],
    "S": [[(0.6, 0.85), (0.45, 1), (0.15, 1), (0, 0.85), (0, 0.65), (0.15, 0.5), (0.45, 0.5), (0.6, 0.35), (0.6, 0.15),
           (0.45, 0), (0.15, 0), (0, 0.15)]],
    "T": [[(0, 1), (0.6, 1)], [(0.3, 1), (0.3, 0)]],
    "U": [[(0, 1), (0, 0.2), (0.15, 0), (0.45, 0), (0.6, 0.2), (0.6, 1)]],
    "V": [[(0, 1), (0.3, 0), (0.6, 1)]],
    "W": [[(0, 1), (0.12, 0), (0.3, 0.6), (0.48, 0), (0.6, 1)]],
    "Y": [[(0, 1), (0.3, 0.5), (0.6, 1)], [(0.3, 0.5), (0.3, 0)]],
    "'": [[(0.32, 1), (0.26, 0.72)]],
    "!": [[(0.3, 1), (0.3, 0.3)], [(0.3, 0.1), (0.3, 0)]],
    ".": [[(0.27, 0), (0.33, 0.08)]],
}


def scrawl(a, text, S, x, y, h, colour="OilBlack", width=0.11, ridge=0.035, jitter=0.05, slant=0.12, rot=0.0,
           spacing=0.82, lift=0.0):
    """Rough capitals by hand (scratched, daubed or written): (x, y) is the start of the baseline on S, h the
    letter height, rot the baseline angle (radians). Returns the width written."""
    rng = a.rng
    c, s = math.cos(rot), math.sin(rot)

    def P(gx, gy):
        lx, ly = (gx + gy * slant) * h, gy * h
        return S.p(x + lx * c - ly * s, y + lx * s + ly * c, lift)
    cx = 0.0
    for ch in text.upper():
        if ch == " ":
            cx += spacing * 0.75
            continue
        for line in GLYPHS.get(ch, []):
            pts = [P(cx + gx + rng.uniform(-jitter, jitter), gy + rng.uniform(-jitter, jitter)) for gx, gy in line]
            for p, q in zip(pts, pts[1:]):
                stroke(a, p, q, width * h, ridge * h, S.n, colour)
        cx += spacing
    return (cx - spacing + 0.6) * h


def strike(a, S, x0, x1, y, h, colour="OilBlack", lift=0.0, scribble=False):
    """Crosses something out: a hard marker line (or a scribble) from x0 to x1 at height y."""
    rng = a.rng
    tilt = rng.uniform(0.04, 0.1) * rng.choice((-1, 1))
    w = h * 0.16
    if not scribble:
        stroke(a, S.p(x0, y - (x1 - x0) * tilt / 2, lift), S.p(x1, y + (x1 - x0) * tilt / 2, lift), w, w * 0.2, S.n, colour)
        return
    pts, n = [], 7
    for i in range(n + 1):
        t = i / n
        pts.append(S.p(x0 + (x1 - x0) * t, y + (h * 0.35 if i % 2 else -h * 0.35) + rng.uniform(-0.1, 0.1) * h, lift))
    for p, q in zip(pts, pts[1:]):
        stroke(a, p, q, w, w * 0.2, S.n, colour)


_fonts = {}


def lettering(a, s, cap, S, x, y, colour, layer=0, font="World/SairaStencilOne-Regular.ttf", rot=0.0):
    """Clean company lettering (a real font, for the cheerful slogans), flat on S at a decal layer; (x, y) is
    the centre of the text."""
    if font not in _fonts:
        _fonts[font] = bpy.data.fonts.load(os.path.join(FONTS, font))
    cu = bpy.data.curves.new("_txt", 'FONT')
    cu.body = s
    cu.font = _fonts[font]
    cu.size = cap / 0.7
    cu.resolution_u = 2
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
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(10), verts=bm.verts[:], edges=bm.edges[:])
    c, s_ = math.cos(rot), math.sin(rot)
    lift = top_of(layer)   # the glyphs are a decal layer of their own: nothing else on 'layer' may overlap them
    for v in bm.verts:
        lx, ly = v.co.x, v.co.y
        v.co = S.p(x + lx * c - ly * s_, y + lx * s_ + ly * c, lift)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:   # one-sided glyphs: make sure they face out of the surface
        if f.normal.dot(S.n) < 0:
            f.normal_flip()
    return _mk(a, bm, colour)


# ---- Tallow Rot ---------------------------------------------------------------------------------------------------

def drip(a, top, length, r=0.03, colour=None, normal=None, down=(0, 0, -1), bead=True, sides=6):
    """A hanging run of hardened fat: a column tapering from 'top' along 'down', ending in a bead. With 'normal'
    it runs down a surface, a third sunk into it."""
    c = colour or tallow(a)
    d = Vector(down).normalized()
    t = Vector(top)
    side = Vector((a.rng.uniform(-1, 1), a.rng.uniform(-1, 1), a.rng.uniform(-1, 1)))
    side -= d * side.dot(d)
    if normal is not None:
        n = Vector(normal).normalized()
        t = t + n * r * 0.3
        side -= n * side.dot(n)
    side *= length * 0.06
    sides = sides if r >= 0.03 else 5
    end = t + d * length + side
    pts = [t - d * 0.012, t + d * length * 0.4 + side * 0.45, t + d * length * 0.8 + side * 0.85, end]
    radii = [r, r * 0.78, r * 0.55, r * 0.5]
    if bead:   # the bead at the tip is part of the same tube (one part, fewer triangles)
        pts = pts[:3] + [end - d * r * 0.1, end + d * r * 0.55, end + d * r * 0.85]
        radii = [r, r * 0.78, r * 0.52, r * 0.62, r * 0.5, r * 0.08]
    tube(a, pts, radii, c, sides=sides)
    return end


def wax_colour(ob, top, bottom, axis=(0, 0, 1)):
    """Shades a wax part from 'top' (where it came from: older, darker) to 'bottom' (the fresh runs and lips)."""
    me = ob.data
    ax = Vector(axis)
    hs = [v.co.dot(ax) for v in me.vertices]
    h0, h1 = min(hs), max(hs)
    span = max(1e-4, h1 - h0)
    attr = me.color_attributes["Col"]
    t_c, b_c = hp.col(top), hp.col(bottom)
    for li, loop in enumerate(me.loops):
        t = (h1 - hs[loop.vertex_index]) / span
        c = tuple(t_c[k] + (b_c[k] - t_c[k]) * t ** 0.8 for k in range(3))
        attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def wax_sheet(a, surf, us, tops, lengths, thick=0.05, colour=None, rows=None, lump=0.25, sink=0.012, closed=False,
              top_thin=0.3, shade=True):
    """A curtain of hardened fat on a surface, thin where it starts and thickest just above its rounded bottom lip.
    surf(u, v) -> (point, outward normal); 'us' are columns across the surface, each running from tops[i] down
    (v decreasing) by lengths[i]. Its back sits 'sink' inside the host, so nothing is coplanar. 'closed' joins
    the last column to the first (a ring round a vat). Returns the bottom (point, normal) of every column."""
    c = colour or tallow(a)
    tops = tops if isinstance(tops, (list, tuple)) else [tops] * len(us)
    n_cols = len(us)
    rows = rows or max(3, int(max(lengths) * 4))
    off = Vector((a.rng.random() * 50, a.rng.random() * 50, a.rng.random() * 50))
    bm = bmesh.new()
    outer, inner, ends = [], [], []
    for i, u in enumerate(us):
        L = lengths[i]
        edge = 1.0 if closed else min(1.0, 0.3 + 0.7 * min(i, n_cols - 1 - i) / max(1.0, n_cols * 0.22))
        o_col, i_col = [], []
        for k in range(rows + 1):
            t = k / rows
            p, n = surf(u, tops[i] - t * L)
            p, n = Vector(p), Vector(n)
            lip = 1.0 - 0.55 * max(0.0, (t - 0.8) / 0.2) ** 2
            th = thick * edge * (top_thin + (1 - top_thin) * t ** 0.6) * lip * (1.0 + lump * noise.noise(p * 2.2 + off))
            o_col.append(bm.verts.new(p + n * max(th, 0.006)))
            i_col.append(bm.verts.new(p - n * sink))
        outer.append(o_col)
        inner.append(i_col)
        ends.append(surf(u, tops[i] - L))
    pairs = [(i, i + 1) for i in range(n_cols - 1)] + ([(n_cols - 1, 0)] if closed else [])
    for i, j in pairs:
        for k in range(rows):
            bm.faces.new((outer[i][k], outer[i][k + 1], outer[j][k + 1], outer[j][k]))
            bm.faces.new((inner[i][k], inner[j][k], inner[j][k + 1], inner[i][k + 1]))
        bm.faces.new((outer[i][0], outer[j][0], inner[j][0], inner[i][0]))
        bm.faces.new((outer[i][rows], inner[i][rows], inner[j][rows], outer[j][rows]))
    if not closed:
        for i in (0, n_cols - 1):
            for k in range(rows):
                bm.faces.new((outer[i][k], inner[i][k], inner[i][k + 1], outer[i][k + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _mk(a, bm, c, smooth=True)
    if shade:
        wax_colour(ob, hp.mix(c, "TallowDirty", 0.55), hp.mix(c, "TallowFresh", 0.35))
    return [(Vector(p), Vector(n)) for p, n in ends]


def wax_tongue(a, surf, uc, width, top, length, thick=0.06, n=7, bead=True, rows=None):
    """One rounded run of fat down a surface (a U-shaped tongue, fattest at its lip), optionally ending in a
    hanging drop. uc/width are along the surface's u (degrees on a lathe surface)."""
    us = [uc + width * (i / (n - 1) - 0.5) for i in range(n)]
    lengths = [length * (0.35 + 0.65 * math.sqrt(max(0.0, 1.0 - (2.0 * i / (n - 1) - 1.0) ** 2))) for i in range(n)]
    ends = wax_sheet(a, surf, us, top, lengths, thick, rows=rows, top_thin=0.25)
    p, nrm = ends[n // 2]
    if bead and abs(nrm.z) < 0.4:
        drip(a, p + Vector((0, 0, 0.02)), a.rng.uniform(0.06, 0.16), thick * 0.55, normal=nrm)
    return p, nrm


def curtain_lengths(a, n, lo, hi, tongues=2):
    """Column lengths for a curtain: a wavy lumpy edge with a few long tongues, short at both ends."""
    ph = a.rng.uniform(0, 6.28)
    out = []
    for i in range(n):
        t = i / max(1, n - 1)
        env = math.sin(math.pi * t) ** 0.6
        w = 0.5 + 0.5 * math.sin(i * 1.9 + ph)
        out.append(lo + (hi - lo) * env * (0.35 + 0.45 * w) * a.rng.uniform(0.8, 1.0))
    for _ in range(tongues):
        k = a.rng.randrange(1, n - 1)
        out[k] = max(out[k], lo + (hi - lo) * a.rng.uniform(0.85, 1.0))
    return out


def flat_surface(origin, right, up):
    """surf(u, v) for a flat wall: u along 'right', v along 'up'."""
    S = Surface(origin, right, up)
    return lambda u, v: (S.p(u, v), S.n)


def lathe_surface(profile, centre=(0.0, 0.0)):
    """surf(angle in degrees, s) on a lathed polygon: profile = [(r, z, sides)] from the top down (an envelope
    just outside the real shape); s = distance down the profile. Polygon flats are followed exactly."""
    cx, cy = centre
    segs, acc = [], 0.0
    for p0, p1 in zip(profile, profile[1:]):
        L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
        segs.append((acc, L, p0, p1))
        acc += L

    def poly(r, sides, th):
        k = math.tau / sides
        return r * math.cos(math.pi / sides) / math.cos((th % k) - math.pi / sides)

    def surf(deg, s):
        th = math.radians(deg)
        for seg in segs:
            a0, L, p0, p1 = seg
            if s <= a0 + L or seg is segs[-1]:
                t = min(1.0, max(0.0, (s - a0) / L))
                r = poly(p0[0], p0[2], th) * (1 - t) + poly(p1[0], p1[2], th) * t
                z = p0[1] + (p1[1] - p0[1]) * t
                nr, nz = -(p1[1] - p0[1]) / L, (p1[0] - p0[0]) / L
                c, s_ = math.cos(th), math.sin(th)
                return Vector((cx + c * r, cy + s_ * r, z)), Vector((c * nr, s_ * nr, nz)).normalized()
    surf.length = acc
    return surf


def wax_pool(a, centre, radius, height=0.06, colour=None, seg=24, squash=(1.0, 1.0), yaw=0.0, z=0.0, lobes=0.28):
    """Fat pooled and hardened on the ground, like a candle melted onto a table: a lobed puddle, highest in the
    middle, its rim tucked just under the ground. Returns h(x, y), its top height (to set teeth and bones in)."""
    c = colour or hp.mix("TallowAged", "TallowDirty", a.rng.uniform(0.15, 0.5))
    cx, cy = centre
    ph = [a.rng.uniform(0, math.tau) for _ in range(3)]
    off = Vector((a.rng.random() * 40, a.rng.random() * 40, 0))
    cyw, syw = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

    def R(ang):
        return radius * (1.0 + lobes * (0.55 * math.sin(2 * ang + ph[0]) + 0.3 * math.sin(3 * ang + ph[1]) +
                                         0.15 * math.sin(5 * ang + ph[2])))

    def world(lx, ly):
        lx, ly = lx * squash[0], ly * squash[1]
        return cx + lx * cyw - ly * syw, cy + lx * syw + ly * cyw

    def bump(x, y):
        return 1.0 + 0.3 * noise.noise(Vector((x, y, 0)) * 2.5 + off)
    prof = [(0.0, 1.0), (0.45, 0.97), (0.75, 0.9), (0.9, 0.72), (0.97, 0.4), (1.0, -1.0)]   # a rounded lip
    bm = bmesh.new()
    rings = []
    for f, hf in prof[1:]:
        ring = []
        for j in range(seg):
            ang = math.tau * j / seg
            x, y = world(math.cos(ang) * R(ang) * f, math.sin(ang) * R(ang) * f)
            hz = z + height * hf * bump(x, y) if hf > 0 else z - 0.016
            ring.append(bm.verts.new((x, y, hz)))
        rings.append(ring)
    top = bm.verts.new((cx, cy, z + height))
    for j in range(seg):
        bm.faces.new((top, rings[0][j], rings[0][(j + 1) % seg]))
    for i in range(len(rings) - 1):
        for j in range(seg):
            k = (j + 1) % seg
            bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][k], rings[i][k]))
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _mk(a, bm, c, smooth=True)
    wax_colour(ob, hp.mix(c, "TallowFresh", 0.3), hp.mix(c, "Grease", 0.35))   # lighter on top, greasy at the rim

    def h(x, y):
        dx, dy = x - cx, y - cy
        lx, ly = (dx * cyw + dy * syw) / squash[0], (-dx * syw + dy * cyw) / squash[1]
        f = math.hypot(lx, ly) / max(1e-6, R(math.atan2(ly, lx)))
        for (f0, h0), (f1, h1) in zip(prof, prof[1:]):
            if f <= f1:
                return z + height * max(0.0, h0 + (h1 - h0) * (f - f0) / (f1 - f0)) * bump(x, y)
        return z
    return h


def blob(a, centre, size, colour=None, rough=0.18):
    """A lump of fat (smooth, noisy)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.5)
    off = Vector((a.rng.random() * 40, a.rng.random() * 40, a.rng.random() * 40))
    for v in bm.verts:
        v.co *= 1.0 + noise.noise(v.co * 2.0 + off) * rough
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= size[2]
        v.co += Vector(centre)
    return _mk(a, bm, colour or tallow(a), smooth=True)


# Teeth and finger bones set in wax: kept for the plant Tier 3 and Ribcage props (WORLD-BIBLE 5.5); no model in this
# batch uses them.
def tooth(a, base, kind="molar", size=1.0, tilt=(0.0, 0.0), yaw=0.0, socket=True):
    """A human tooth set in wax, crown up ('base' is the gum line, where the crown meets the root). About twice
    life size, so it reads as a tooth from a couple of metres: molars with four cusps, spade-shaped incisors,
    pointed canines. 'socket' adds a dark greasy ring in the wax round its neck (the tooth pops out of the pale wax)."""
    s = 0.011 * size
    # (radius, height, cusp) rings from the root tip up; the last entry is the centre of the top.
    if kind == "molar":
        rings = [(0.3, -1.8, 0), (0.62, -1.1, 0), (0.74, -0.15, 0), (1.0, 0.45, 0), (1.0, 0.95, 0), (0.8, 1.22, 0.16)]
        top, sq = 0.98, 0.88
    elif kind == "incisor":
        rings = [(0.28, -2.1, 0), (0.5, -1.0, 0), (0.52, -0.15, 0), (0.75, 0.8, 0), (0.86, 1.65, 0)]
        top, sq = 1.72, 0.42
    else:   # canine
        rings = [(0.28, -2.4, 0), (0.58, -1.1, 0), (0.62, -0.15, 0), (0.82, 0.65, 0), (0.62, 1.55, 0)]
        top, sq = 2.15, 0.72
    sides = 8
    bm = bmesh.new()
    vs = []
    for r, z, cusp in rings:
        ring = []
        for k in range(sides):
            t = math.tau * k / sides
            zz = z + (cusp if k % 2 == 0 else -cusp * 0.5)
            ring.append(bm.verts.new((math.cos(t) * r * s, math.sin(t) * r * s * sq, zz * s)))
        vs.append(ring)
    tip = bm.verts.new((0, 0, top * s))
    root = bm.verts.new((0, 0, (rings[0][1] - 0.35) * s))
    for i in range(len(vs) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((vs[i][k], vs[i][j], vs[i + 1][j], vs[i + 1][k]))
    for k in range(sides):
        j = (k + 1) % sides
        bm.faces.new((vs[-1][k], vs[-1][j], tip))
        bm.faces.new((vs[0][j], vs[0][k], root))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m = hp.xform(base, (tilt[0], tilt[1], yaw))
    ob = a._finish(bm, m, "Tooth", None, 0, 1, 0.0, True, False, 40, 0)
    axis = m.to_3x3() @ Vector((0, 0, 1))
    b = Vector(base)
    recolour(ob, "ToothRoot", lambda c, n: (c - b).dot(axis) < -0.2 * s)
    if socket:
        revolve(a, [(0.7 * s, -0.5 * s), (1.22 * s, -0.5 * s), (1.12 * s, 0.06 * s), (0.82 * s, 0.14 * s)],
                hp.mix("TallowDirty", "Grease", 0.45), loc=tuple(b), sides=8)
    return ob


def bite(a, centre, h, yaw=0.0, width=0.1, depth=0.085, size=1.8, gaps=(), sink=0.004):
    """A set of teeth standing in the wax in the shape of a jaw, as if the rest had melted away around them
    (incisors at the front of the arc, molars at the back)."""
    order = ["molar", "molar", "canine", "incisor", "incisor", "incisor", "incisor", "canine", "molar", "molar"]
    cx, cy = centre
    r = math.radians(yaw)
    for i, kind in enumerate(order):
        if i in gaps:
            continue
        t = math.pi * (0.04 + 0.92 * i / (len(order) - 1))
        lx, ly = -math.cos(t) * width, math.sin(t) * depth
        x, y = cx + lx * math.cos(r) - ly * math.sin(r), cy + lx * math.sin(r) + ly * math.cos(r)
        tilt = (a.rng.uniform(-12, 12), a.rng.uniform(-12, 12))
        # The broad face of each tooth faces out of the arc.
        tooth(a, (x, y, h(x, y) - sink), kind, size * a.rng.uniform(0.92, 1.06), tilt, yaw + math.degrees(t) - 90 + 90)


def finger(a, base, direction, curl=30.0, size=1.3, ring=False, colour=None):
    """A finger's bones rising out of the wax and curling over (life size x 1.3): three phalanges, each a thin
    shaft with knobbly ends, the last one tapering to a tip; optional ring."""
    c = colour or hp.mix("Tooth", "ToothRoot", 0.3)
    d = Vector(direction).normalized()
    k = d.cross(Vector((0, 0, 1)))
    k = k.normalized() if k.length > 1e-3 else Vector((1, 0, 0))
    p = Vector(base)
    for i, (L, r) in enumerate(((0.046, 0.0085), (0.03, 0.0074), (0.022, 0.0064))):
        L, r = L * size, r * size
        q = p + d * L
        if i < 2:
            tube(a, [p, p + d * L * 0.2, p + d * L * 0.75, q], [r * 0.95, r * 0.6, r * 0.62, r * 0.95], c, sides=6)
            ball(a, q, r * 0.78, c, sides=6)
        else:
            tube(a, [p, p + d * L * 0.3, p + d * L * 0.8, q, q + d * r * 0.5], [r * 0.9, r * 0.58, r * 0.55, r * 0.62, r * 0.1],
                 c, sides=6)
        if ring and i == 0:
            m = p.lerp(q, 0.45)
            e = d.to_track_quat('Z', 'Y').to_euler()
            revolve(a, [(r * 0.75, -0.0045), (r * 1.3, -0.0045), (r * 1.3, 0.0045), (r * 0.75, 0.0045)], "Brass",
                    loc=tuple(m), rot=tuple(math.degrees(v) for v in e), sides=10, smooth=True)
        d = (Matrix.Rotation(math.radians(-curl), 3, k) @ d).normalized()
        p = q


def hand_bones(a, centre, h, yaw=0.0, ring=True):
    """Three finger bones clawing up out of the wax side by side, as if a hand lies just under the surface."""
    r = math.radians(yaw)
    fwd = Vector((-math.sin(r), math.cos(r), 0))
    side = Vector((math.cos(r), math.sin(r), 0))
    for k, (off, lean, curl, sz) in enumerate(((-0.038, 0.32, 38, 1.2), (0.0, 0.25, 30, 1.32), (0.04, 0.3, 42, 1.25))):
        p = Vector(centre) + side * off + fwd * (abs(off) * -0.4)
        p.z = h(p.x, p.y) - 0.01
        finger(a, p, fwd * lean + side * off * 2.0 + Vector((0, 0, 1)), curl=curl, size=sz, ring=ring and k == 2)
        revolve(a, [(0.006, -0.008), (0.016, -0.008), (0.015, 0.0), (0.008, 0.002)], hp.mix("TallowDirty", "Grease", 0.45),
                loc=(p.x, p.y, p.z + 0.008), sides=8)


def caged_candle(a, base, lit=True, front=(0, -1, 0), wall=None, height=None):
    """A Tallow & Sons company candle in a little steel cage, 'base' = the bottom centre of its base plate.
    Lit: a flame that glows (vertex alpha 0). Not lit: burnt down to a stub, its wax spilling over the plate.
    'wall' = a point on the wall behind it (adds a bracket). Returns the flame's position (or None)."""
    b = Vector(base)
    f = Vector(front).normalized()
    stub = not lit
    h = height or (0.04 if stub else a.rng.uniform(0.1, 0.14))
    R, H = 0.046, 0.27
    a.cyl(0.075, 0.018, tuple(b), colour="Gunmetal", sides=8, bevel=0.0, rust=0.3)
    zc = b.z + 0.018
    pr = 0.088 if stub else 0.06
    a.lathe([(0, 0), (pr, 0), (pr * 0.9, 0.008), (0, 0.012)], (b.x, b.y, zc),
            colour=hp.mix("TallowAged", "TallowDirty", 0.3), sides=8)
    body = a.lathe([(0, 0), (R, 0), (R * 1.04, h * 0.5), (R, h), (R * 0.88, h + 0.008), (R * 0.55, h - 0.005), (0, h - 0.008)],
                   (b.x, b.y, zc + 0.004), colour=hp.mix("TallowAged", "TallowFresh", 0.45), sides=8)
    top_z = zc + 0.004 + h
    recolour(body, hp.mix("Soot", "TallowDirty", 0.3),
             lambda c, n: c.z > top_z - 0.012 and math.hypot(c.x - b.x, c.y - b.y) < R * 0.72)
    for k in range(3 if stub else 2):   # runs down the candle
        ang = a.rng.uniform(0, math.tau)
        dv = Vector((math.cos(ang), math.sin(ang), 0))
        drip(a, b + dv * R * 0.92 + Vector((0, 0, top_z - b.z)), h * a.rng.uniform(0.45, 0.8), 0.011, normal=dv, sides=5)
    if stub:   # spilling off the plate
        for k in range(2):
            ang = a.rng.uniform(0, math.tau)
            dv = Vector((math.cos(ang), math.sin(ang), 0))
            drip(a, b + dv * 0.08 + Vector((0, 0, 0.014)), a.rng.uniform(0.03, 0.07), 0.01, sides=5)
    a.beam((b.x, b.y, top_z - 0.012), (b.x, b.y, top_z + 0.014), 0.004, colour="OilBlack", bevel=0.0)
    flame = None
    if lit:
        a.lathe([(0, 0), (0.011, 0.011), (0.0135, 0.025), (0.0085, 0.042), (0, 0.06)], (b.x, b.y, top_z + 0.008),
                colour="Flame", sides=6, glow=True)
        flame = Vector((b.x, b.y, top_z + 0.03))
    for ang in (45, 135, 225, 315):
        t = math.radians(ang)
        p = Vector((b.x + math.cos(t) * 0.066, b.y + math.sin(t) * 0.066, 0))
        a.beam((p.x, p.y, b.z + 0.012), (p.x, p.y, b.z + H), 0.009, colour="Gunmetal", bevel=0.0)
    a.cyl(0.075, 0.014, (b.x, b.y, b.z + H), colour="Gunmetal", sides=8, bevel=0.0, rust=0.3)
    a.cyl(0.07, 0.04, (b.x, b.y, b.z + H + 0.014), radius2=0.022, colour="Gunmetal", sides=8, bevel=0.0, rust=0.3)
    revolve(a, [(0.016, -0.004), (0.025, -0.004), (0.025, 0.004), (0.016, 0.004)], "Steel",
            loc=(b.x, b.y, b.z + H + 0.075), rot=(90, 0, math.degrees(math.atan2(f.y, f.x))), sides=6, smooth=False)
    yaw = math.degrees(math.atan2(-f.x, f.y))
    pc = b + f * 0.079 + Vector((0, 0, 0.009))
    a.box((0.064, 0.006, 0.03), tuple(pc), rot=(0, 0, yaw), colour="TallowOrange", bevel=0.0)
    a.box((0.05, 0.004, 0.007), tuple(pc + f * 0.004 + Vector((0, 0, 0.004))), rot=(0, 0, yaw), colour="CompanyWhite", bevel=0.0)
    if wall is not None:
        w = Vector(wall)
        zb = b.z - 0.02
        a.beam((w.x, w.y, zb), (b.x, b.y, zb), 0.028, colour="Gunmetal", bevel=0.0, rust=0.4)
        a.beam((w.x, w.y, zb - 0.16), ((w.x + b.x) / 2, (w.y + b.y) / 2, zb - 0.01), 0.02, colour="Gunmetal", bevel=0.0, rust=0.4)
        a.box((0.1, 0.012, 0.24), (w.x + f.x * 0.006, w.y + f.y * 0.006, zb - 0.08), rot=(0, 0, yaw), colour="Gunmetal", bevel=0.003)
    if flame is not None:
        LIGHTS.setdefault(a.name, []).append(flame)
    return flame


# ---- Mr. Wick (the mascot), as flat printed artwork from mr_wick_art.py ----------------------------------------

ART_STEP = 0.0021   # the artwork's own layers: 2.1 mm apart (more than the audit's 2 mm plane tolerance)


def flat(a, S, polys, lift, colour):
    """One-sided flat polygons (2D, counter-clockwise, may be concave) on S, 'lift' off it; triangulated here
    (the game drops concave ngons)."""
    bm = bmesh.new()
    for poly in polys:
        poly = wa.dedupe(poly)
        if len(poly) < 3 or abs(wa.area2(poly)) < 1e-10:
            continue
        try:
            bm.faces.new([bm.verts.new(S.p(x, y, lift)) for x, y in poly])
        except ValueError:
            continue
    if not bm.faces:
        bm.free()
        return None
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='EAR_CLIP')
    for f in bm.faces:
        f.normal_update()
        if f.normal.dot(S.n) < 0:
            f.normal_flip()
    return _mk(a, bm, colour)


def put_art(a, S, art, palette, at, scale, lift0, keep=None):
    """Draws a mr_wick_art.Art on S: art layer k on its own plane (lift0 + k' * ART_STEP, k' counting only the layers
    used). 'keep' = a convex counter-clockwise clipper (art coordinates after placing) for a torn sticker. Returns the
    lift just above the top layer (to scratch on)."""
    for bad in art.check(palette):
        print(f"[art] {a.name}: layer {bad[0]} has {bad[1]} over {bad[2]} (same plane)")
    used = sorted({l for l, _, _ in art.items})
    level = {l: i for i, l in enumerate(used)}
    for layer, colour, polys in art.layers(palette, at=at, scale=scale):
        if keep is not None:
            polys = [q for q in (wa.clip(p, keep) for p in polys) if len(q) >= 3]
        flat(a, S, polys, lift0 + level[layer] * ART_STEP, colour)
    return lift0 + (len(used) - 1) * ART_STEP + 0.0008


def fit_art(art, x, y, w, h, anchor="centre"):
    """(at, scale) placing art inside the box w x h around (x, y) ('centre') or above (x, y) ('bottom')."""
    x0, y0, x1, y1 = art.bounds()
    s = min(w / (x1 - x0), h / (y1 - y0))
    ax = x - (x0 + x1) / 2 * s
    ay = y - (y0 + y1) / 2 * s if anchor == "centre" else y - y0 * s
    return (ax, ay), s


def wick_sticker(a, S, x, y, r=0.05, defaced=None, peeled=False, layer=0, pose="wave"):
    """A round Mr. Wick sticker (modern design, the head crop, full colour) on S at (x, y): a white die-cut rim and
    an orange disc, the head on top. Intact by default (stickers on company property stay cheerful); peeled = the
    upper right torn away, leaving a pale paper scar; defaced = 'eyes' scratched out (only where the story says
    people were desperate: the Wreck)."""
    art = wa.figure(pose, version="modern", head=True)
    art.items = [it for it in art.items if it[1] != "shade"]   # halftone dots: too fine at sticker size
    lift0 = top_of(layer)   # the backing: on the plane of the front of a decal on 'layer'
    keep = None
    rim, disc = ellipse(x, y, r, r, 20), ellipse(x, y, r * 0.88, r * 0.88, 20)
    if peeled:   # the half-plane that stayed stuck (below a tear running up to the right)
        d, c = Vector((-0.45, 1.0)).normalized(), Vector((x + r * 0.1, y + r * 0.15))
        t = Vector((d.y, -d.x))
        keep = [tuple(c - t * 3 * r - d * 3 * r), tuple(c + t * 3 * r - d * 3 * r), tuple(c + t * 3 * r), tuple(c - t * 3 * r)]
        keep = wa.ccw(keep)
        scar = wa.ccw([tuple(c - t * 3 * r), tuple(c + t * 3 * r), tuple(c + t * 3 * r + d * 3 * r), tuple(c - t * 3 * r + d * 3 * r)])
        flat(a, S, _clip_all([wa.ccw(ellipse(x, y, r * 0.97, r * 0.97, 20, a.rng, 0.06))], scar),
             lift0, hp.mix("CompanyWhite", "Dust", 0.35))
    # The white rim (a ring of quads) and the orange disc share the backing plane without overlapping.
    n = len(rim)
    ring = [wa.ccw([rim[i], rim[(i + 1) % n], disc[(i + 1) % n], disc[i]]) for i in range(n)]
    flat(a, S, _clip_all(ring, keep), lift0, "CompanyWhite")
    flat(a, S, _clip_all([wa.ccw(disc)], keep), lift0, "TallowOrange")
    at, s = fit_art(art, x, y - r * 0.04, r * 1.45, r * 1.5)
    top = put_art(a, S, art, wa.COLOUR, at, s, lift0 + ART_STEP, keep)
    if defaced == "eyes":   # each eye scraped off down to the white backing, then gouged across with a key
        er = art.marks["eye_r"]
        lift = top - 0.0008 + ART_STEP
        gouges = []
        for ex, ey in art.marks["eyes"]:
            cx, cy = at[0] + ex * s, at[1] + ey * s
            rx, ry = er[0] * s * 1.45, er[1] * s * 1.3
            flat(a, S, [wa.ccw(ellipse(cx, cy, rx, ry, 11, a.rng, 0.28))], lift, hp.mix("CompanyWhite", "Dust", 0.3))
            for k in range(4):
                t = math.radians(k * 45 + a.rng.uniform(-15, 15))
                L = ry * a.rng.uniform(1.0, 1.3)
                gouges.append(wa.ribbon_poly([(cx - math.cos(t) * L, cy - math.sin(t) * L), (cx, cy), (cx + math.cos(t) * L, cy + math.sin(t) * L)],
                                             [r * 0.012, r * 0.04, r * 0.012]))
        flat(a, S, gouges, lift + ART_STEP, hp.mix("Soot", "Rust", 0.3))   # flat cuts on their own plane above the scrapes


def _clip_all(polys, keep):
    if keep is None:
        return polys
    return [q for q in (wa.clip(p, keep) for p in polys) if len(q) >= 3]


def inv_tag(a, top, normal=(0, -1, 0), size=1.0, number=True):
    """An orange company inventory tag hanging on a wire from 'top'."""
    t = Vector(top)
    a.beam(t + Vector((0, 0, 0.012)), t - Vector((0, 0, 0.045 * size)), 0.004, colour="Steel", kind='pipe', sides=4)
    S = face_on(t - Vector((0, 0, 0.045 * size)), normal)
    w, L = 0.032 * size, 0.1 * size
    slab(a, [S.p(-w * 0.75, 0), S.p(w * 0.75, 0), S.p(w, -0.012 * size), S.p(w, -L), S.p(-w, -L), S.p(-w, -0.012 * size)], 0.003,
         "TallowOrange")
    S2 = Surface(S.p(0, 0, 0.0015), S.r, S.u)
    decal(a, S2, [(-w * 0.8, -0.03 * size), (w * 0.8, -0.03 * size), (w * 0.8, -0.05 * size), (-w * 0.8, -0.05 * size)], "CompanyWhite")
    if number:
        for k in range(5):
            xx = -w * 0.6 + k * w * 0.3
            stroke(a, S2.p(xx, -0.062 * size, 0.0015), S2.p(xx, -0.088 * size, 0.0015), 0.004 * size, 0.0012, S2.n, "OilBlack")


# =================================================================================================================
# The previous crew's ship: a crashed contract vessel, nose buried at +y
# =================================================================================================================

def ship_wreck(name, seed=31):
    a = Asset(name, seed)
    rng = a.rng
    hull = hp.mix("Steel", "Gunmetal", 0.3)
    dark_hull = hp.shade(hull, 0.82)
    stripe = hp.mix("TallowOrange", "Rust", 0.35)
    # Hull frame: pitched nose-down 10 degrees and rolled 5 (the +x side up): the tail sits up on a crushed leg.
    M = Matrix.Translation((0.0, -0.3, 0.0)) @ Matrix.Rotation(math.radians(-10.0), 4, 'X') @ \
        Matrix.Rotation(math.radians(-5.0), 4, 'Y')
    R3 = M.to_3x3()

    def W(p):
        return M @ Vector(p)

    def H(ob):
        ob.data.transform(M)
        return ob

    def hdir(v):
        return (R3 @ Vector(v)).normalized()

    def hstreaks(o, r, d, n, width, count, length, colour="Dried"):
        a.streaks(W(o), hdir(r), hdir(d), hdir(n), width, count, length=length, colour=colour)

    def scorch(plane, centre, rx, ry, clamp, n=13):
        """A ragged burn mark on a hull face: plane(u, v) -> hull-local point just off the surface."""
        pts = []
        for i in range(n):
            t = 2 * math.pi * i / n
            k = 1.0 - 0.38 * rng.random()
            u, v = clamp(centre[0] + math.cos(t) * rx * k, centre[1] + math.sin(t) * ry * k)
            pts.append(W(plane(u, v)))
        slab(a, pts, 0.006, "Grime")

    # ---- Hull: a chamfered box section, like the Due Diligence's ----
    TOP = 2.8
    prof = [(-3.6, 0.0), (3.6, 0.0), (4.0, 0.45), (4.0, 2.1), (3.3, TOP), (-3.3, TOP), (-4.0, 2.1), (-4.0, 0.45)]
    YR, YF = -4.55, 4.45
    loft(a, [[W((x, YR, z)) for x, z in prof], [W((x, YF, z)) for x, z in prof]], hull, bevel=0.06, rust=0.35)

    # ---- Crumpled nose, driven into the dust (accordion folds) ----
    def ring_at(y, half_w, top, bottom, cx, jit):
        pts = []
        for i, (x, z) in enumerate(prof):
            flat = i in (4, 5)   # the top edge stays clean (the windows sit on it)
            px = cx + x / 4.0 * half_w + (0 if flat else rng.uniform(-jit, jit))
            pz = bottom + (z / TOP) * (top - bottom) + (0 if flat else rng.uniform(-jit, jit))
            py = y + (0 if flat else rng.uniform(-jit, jit))
            pts.append(Vector((px, py, pz)))
        return pts

    r1 = [W((x * 0.97, 4.3, 0.04 + z * 0.97)) for x, z in prof]
    r2 = ring_at(5.1, 3.5, 1.92, -0.5, 0.3, 0.06)
    r3 = ring_at(5.7, 3.22, 1.7, -0.5, 0.3, 0.12)
    r4 = ring_at(6.4, 3.4, 1.5, -0.5, 0.3, 0.1)
    r5 = ring_at(7.0, 2.7, 1.0, -0.5, 0.3, 0.1)
    r6 = ring_at(7.38, 1.4, 0.4, -0.5, 0.3, 0.0)
    loft(a, [r1, r2, r3, r4, r5, r6], dark_hull, rust=0.5)
    # Cockpit windows on the first fold: two glass panes and one smashed out.
    q = (r2[5], r2[4], r3[4], r3[5])
    nq = (q[1] - q[0]).cross(q[3] - q[0]).normalized()

    def bil(u, v):
        return q[0].lerp(q[1], u).lerp(q[3].lerp(q[2], u), v)
    for (u0, u1), c in (((0.08, 0.3), "Glass"), ((0.36, 0.64), "Glass"), ((0.7, 0.92), "OilBlack")):
        pts = [bil(u0, 0.18) + nq * 0.03, bil(u1, 0.18) + nq * 0.03, bil(u1, 0.82) + nq * 0.03, bil(u0, 0.82) + nq * 0.03]
        slab(a, pts, 0.04, c)
    # Dirt shoved up around the buried nose.
    a.rock((1.6, 1.4, 0.8), (-2.55, 6.3, 0), (0, 0, 25), colour="Dust", top="DustShadow", rough=0.25, detail=2, sink=0.4)
    a.rock((1.3, 1.6, 0.7), (3.15, 6.05, 0), (0, 0, -15), colour="Dust", top="DustShadow", rough=0.25, detail=2, sink=0.4)
    a.rock((2.6, 0.85, 0.5), (0.4, 7.0, 0), (0, 0, 5), colour="DustShadow", top="Dust", rough=0.25, detail=2, sink=0.4)

    # ---- Rear: the cargo door gapes open; its ramp hangs off one hinge; a crate still in the hold ----
    H(a.box((2.9, 0.05, 2.25), (0.4, YR - 0.03, 0.3 + 1.125), colour="OilBlack", bevel=0.0))
    H(a.box((2.9, 0.3, 0.06), (0.4, YR - 0.12, 0.27), colour="Gunmetal", bevel=0.01, rust=0.4))
    H(a.box((0.95, 0.75, 0.62), (-0.15, YR - 0.02, 0.31), colour="TallowOrange", origin='bottom', bevel=0.02, rust=0.15))
    H(a.box((0.97, 0.06, 0.08), (-0.15, YR - 0.41, 0.78), colour="CompanyWhite", bevel=0.0))
    for x in (0.4 - 1.55, 0.4 + 1.55):
        H(a.box((0.2, 0.14, 2.48), (x, YR - 0.07, 0.25 + 1.24), colour="Gunmetal", bevel=0.02, rust=0.4))
        for k in range(10):
            H(a.box((0.21, 0.02, 0.24), (x, YR - 0.15, 0.36 + k * 0.24), colour="YardYellow" if k % 2 else "OilBlack",
                    bevel=0.0, rust=0.3))
    H(a.box((3.3, 0.13, 0.2), (0.4, YR - 0.07, 2.65), colour="Gunmetal", bevel=0.02, rust=0.4))
    hl, hr = W((-1.0, YR - 0.08, 0.28)), W((1.8, YR - 0.08, 0.28))
    L = 1.3
    fl = Vector((hl.x - 0.05, hl.y - math.sqrt(L * L - (hl.z - 0.04) ** 2), 0.04))
    fr = Vector((hr.x + 0.04, hr.y - math.sqrt(L * L - (hr.z - 0.3) ** 2), 0.3))
    slab(a, [hl, hr, fr, fl], 0.1, hull, rust=0.45)
    n = (hr - hl).cross(fl - hl).normalized()
    if n.z < 0:
        n = -n
    for t in (0.2, 0.4, 0.6, 0.8):
        a.beam(hl.lerp(fl, t) + n * 0.07, hr.lerp(fr, t) + n * 0.07, 0.05, colour="Gunmetal", bevel=0.0, rust=0.4)
    a.beam(fl + n * 0.05 + (hl - fl).normalized() * 0.06, fr + n * 0.05 + (hr - fr).normalized() * 0.06, 0.07,
           colour="YardYellow", bevel=0.0, rust=0.4)

    # ---- Engines: the port pod is still on, dead and burnt; the starboard one was torn away ----
    H(a.lathe([(0, 0), (0.95, 0), (0.95, 0.95), (0.88, 1.05), (0.75, 1.12), (0, 1.12)], (-2.65, -4.4, 1.5), (90, 0, 0),
              colour="Gunmetal", sides=12, rust=0.4))
    H(a.lathe([(0, 0.2), (0.98, 0.2), (0.98, 0.42), (0, 0.42)], (-2.65, -4.4, 1.5), (90, 0, 0), colour=stripe, sides=12,
              rust=0.3))
    H(a.lathe([(0, 1.1), (0.66, 1.1), (0.6, 1.2), (0, 1.2)], (-2.65, -4.4, 1.5), (90, 0, 0), colour="OilBlack", sides=12))

    def rear_clamp(u, v):
        v = min(max(v, 0.15), TOP - 0.15)
        lim = 4.0 - max(0.0, v - 2.1) - 0.15
        return max(-lim, min(lim, u)), v
    rear = lambda u, v: (u, YR - 0.012, v)   # noqa: E731
    scorch(rear, (-2.65, 2.3), 1.0, 0.42, rear_clamp)
    # The stump: a jagged ring of nacelle skin, ribs, cut cables and a burnt socket.
    k = 12
    cx, cz = 2.65, 1.5
    ring0, ring1, ring2, ring3 = [], [], [], []
    for i in range(k):
        t = 2 * math.pi * i / k
        c, s = math.cos(t), math.sin(t)
        y_end = -4.4 - rng.uniform(0.12, 0.55)
        ring0.append(W((cx + 0.85 * c, -4.3, cz + 0.85 * s)))
        ring1.append(W((cx + 0.85 * c, y_end, cz + 0.85 * s)))
        ring2.append(W((cx + 0.77 * c, y_end, cz + 0.77 * s)))
        ring3.append(W((cx + 0.77 * c, -4.45, cz + 0.77 * s)))
    loft(a, [ring0, ring1, ring2, ring3], "Gunmetal", rust=0.6)
    scorch(rear, (cx, cz), 1.3, 1.1, rear_clamp)
    H(a.cyl(0.79, 0.03, (cx, YR - 0.05, cz), rot=(90, 0, 0), colour="OilBlack", sides=12, bevel=0.0, origin='center'))
    for ang in (30, 120):   # the mount's cross bracing, bent
        t = math.radians(ang)
        a.beam(W((cx - 0.74 * math.cos(t), YR - 0.1, cz - 0.74 * math.sin(t))),
               W((cx + 0.74 * math.cos(t), YR - 0.13, cz + 0.74 * math.sin(t))), 0.09, colour="Rust", rust=0.6, bevel=0.0)
    for ang in (40, 150, 265):
        t = math.radians(ang)
        a.beam(W((cx + 0.8 * math.cos(t), -4.6, cz + 0.8 * math.sin(t))),
               W((cx + 0.92 * math.cos(t), -5.2, cz + 0.98 * math.sin(t))), 0.09, colour="Rust", rust=0.6, bevel=0.0)
    for dx, dz in ((-0.3, -0.25), (0.1, -0.4), (0.35, -0.1)):
        s0 = W((cx + dx, YR - 0.1, cz + dz))
        s1 = s0 + Vector((0.05, -0.28, -0.45))
        s2 = Vector((s1.x + 0.08, s1.y - 0.1, max(0.12, s1.z - 0.55)))
        pipe_run(a, [s0, s1, s2], 0.045, "OilBlack", sides=5, rust=0.0, joints=False)
    slab(a, [W((cx - 0.65, -4.75, cz + 0.68)), W((cx + 0.2, -4.8, cz + 0.88)), W((cx + 0.1, -5.2, cz + 1.12)),
             W((cx - 0.45, -5.05, cz + 0.95))], 0.03, "Gunmetal", rust=0.5)

    # ---- Starboard side: a long gash, the plating peeled out, ribs showing ----
    gash = [(-2.9, 1.0), (-2.2, 0.75), (-1.4, 0.85), (-0.6, 0.7), (0.3, 0.9), (0.65, 1.3), (0.4, 1.75), (-0.5, 1.92),
            (-1.5, 1.85), (-2.4, 1.92), (-2.95, 1.55)]
    side = lambda u, v: (4.012, u, v)   # noqa: E731
    scorch(side, (-1.2, 1.35), 2.3, 0.8, lambda u, v: (min(max(u, -4.3), 4.2), min(max(v, 0.55), 2.0)))
    slab(a, [W((4.015, y, z)) for y, z in gash], 0.02, "OilBlack")
    for y in (-2.3, -1.4, -0.5):
        a.beam(W((4.03, y, 0.62)), W((4.03, y, 2.0)), 0.1, colour="Rust", rust=0.5, bevel=0.0)
    a.beam(W((4.045, -3.0, 1.38)), W((4.045, 0.65, 1.38)), 0.08, colour="OxideDark", bevel=0.0)
    slab(a, [W(p) for p in ((4.02, -2.0, 1.9), (4.02, -0.9, 1.93), (4.3, -1.0, 1.58), (4.26, -1.6, 1.46), (4.32, -1.95, 1.62))],
         0.04, hull, rust=0.6)
    slab(a, [W(p) for p in ((4.02, -2.6, 0.8), (4.02, -1.7, 0.78), (4.28, -1.8, 0.48), (4.33, -2.3, 0.52), (4.22, -2.6, 0.6))],
         0.04, hull, rust=0.6)
    slab(a, [(3.95, -3.5, 0.03), (4.4, -3.25, 0.05), (4.32, -2.35, 0.07), (3.9, -2.65, 0.04)], 0.05, hull, rust=0.6)

    # ---- Faded company stripe, contract plate, portholes ----
    H(a.box((0.03, 8.7, 0.3), (-4.025, -0.1, 1.3), colour=stripe, bevel=0.0, rust=0.3))
    H(a.box((0.03, 1.4, 0.3), (4.025, -3.75, 1.3), colour=stripe, bevel=0.0, rust=0.3))
    H(a.box((0.03, 3.45, 0.3), (4.025, 2.525, 1.3), colour=stripe, bevel=0.0, rust=0.3))
    H(a.box((0.025, 1.4, 0.36), (-4.02, 2.4, 0.75), colour=hp.mix("CompanyWhite", "Dust", 0.35), bevel=0.0))
    H(a.box((0.02, 0.28, 0.28), (-4.035, 1.88, 0.75), colour=stripe, bevel=0.0))
    for sx, ys in ((-1, (-3.6, 1.4, 3.2)), (1, (-3.85, 2.0, 3.4))):
        for y in ys:
            H(a.box((0.03, 0.4, 0.4), (sx * 4.01, y, 1.82), colour="Gunmetal", bevel=0.01))
            H(a.box((0.04, 0.3, 0.3), (sx * 4.02, y, 1.82), colour="Glass", bevel=0.0))
            hstreaks((sx * 4.0, y - 0.15, 1.61), (0, 1, 0), (0, 0, -1), (sx, 0, 0), 0.3, 2, (0.25, 0.7))
    hstreaks((-4.0, -4.3, 2.08), (0, 1, 0), (0, 0, -1), (-1, 0, 0), 8.4, 5, (0.2, 0.7))

    # ---- The snapped stub wing (port), a chain hanging from it ----
    slab(a, [W(p) for p in ((-3.95, -2.4, 1.95), (-3.95, 0.2, 1.95), (-4.26, -0.3, 1.89), (-4.2, -0.9, 1.9),
                            (-4.28, -1.4, 1.87), (-4.22, -2.0, 1.89))], 0.2, dark_hull, rust=0.4)
    a.beam(W((-4.1, -1.1, 1.92)), W((-4.3, -1.0, 1.86)), 0.09, colour="Rust", bevel=0.0, rust=0.5)
    end = a.chain(W((-4.18, -1.7, 1.83)), 1.0, sway=(3, -2))
    a.hook(end, 0.32, yaw=20)

    # ---- Roof: spine, vents, a bent antenna ----
    H(a.box((2.2, 7.0, 0.3), (0.0, -0.5, TOP + 0.13), colour=dark_hull, bevel=0.04, rust=0.35))
    H(a.box((0.9, 0.9, 0.3), (-2.0, 2.0, TOP + 0.1), colour="Gunmetal", bevel=0.03, rust=0.4))
    H(a.box((0.9, 0.9, 0.3), (-2.0, -2.6, TOP + 0.1), colour="Gunmetal", bevel=0.03, rust=0.4))
    for y in (-3.4, -1.6, 1.2, 3.3):   # panel seams across the roof
        H(a.box((6.5, 0.05, 0.02), (0, y, TOP + 0.01), colour="OilBlack", bevel=0.0))
    taper(a, W((2.0, 1.5, TOP)), W((2.0, 1.5, TOP + 0.6)), 0.05, 0.04, "Gunmetal")
    taper(a, W((2.0, 1.5, TOP + 0.6)), W((2.65, 1.25, TOP + 0.77)), 0.04, 0.025, "Gunmetal")

    # ---- Crushed landing legs under the raised tail ----
    for sx in (-1, 1):
        top = W((sx * 2.5, -3.4, 0.05))
        if top.z < 0.3:
            continue
        knee = top + Vector((sx * 0.28, -0.3, -top.z * 0.55))
        foot = Vector((top.x + sx * 0.4, top.y - 0.2, 0.12))
        a.beam(top, knee, 0.16, colour="Steel", kind='pipe', sides=8, rust=0.4)
        a.beam(knee, foot, 0.13, colour="Gunmetal", kind='pipe', sides=8, rust=0.4)
        ball(a, knee, 0.11, "Gunmetal")
        a.box((0.55, 0.5, 0.12), (foot.x, foot.y, 0.06), rot=(0, 0, 12 * sx), colour="Gunmetal", bevel=0.02, rust=0.5)

    keep_bounds(a)
    if HORROR:
        wreck_rot(a, M, W, hdir, YR, (fl, fr))
    a.collider((0, -0.5, 2), (9, 11, 4))
    a.collider((0.3, 6.2, 1.25), (7.5, 2.6, 2.5))
    return a.build(ao=AO, ao_distance=1.5)


# =================================================================================================================
# Rendering vat
# =================================================================================================================

def render_vat(name, seed=33):
    a = Asset(name, seed)
    R = 1.42
    steel = hp.mix("Steel", "Gunmetal", 0.2)
    a.lathe([(0, 0), (1.5, 0), (1.5, 0.42), (1.43, 0.5), (0, 0.5)], colour="Concrete", sides=8, smooth=False)   # plinth
    a.lathe([(0, 0.46), (1.25, 0.46), (R, 0.66), (R, 3.62), (1.3, 3.74), (0, 3.74)], colour=steel, sides=16, rust=0.35)
    for z0, z1 in ((1.2, 1.3), (3.2, 3.3)):
        a.lathe([(0, z0), (1.455, z0), (1.455, z1), (0, z1)], colour="Gunmetal", sides=16, rust=0.3)
    a.lathe([(0, 2.1), (1.445, 2.1), (1.445, 2.62), (0, 2.62)], colour="TallowOrange", sides=16)
    a.lathe([(0, 2.3), (1.452, 2.3), (1.452, 2.38), (0, 2.38)], colour="CompanyWhite", sides=16)
    a.lathe([(0, 3.66), (1.38, 3.66), (1.36, 3.78), (1.22, 3.95), (0.9, 4.1), (0.45, 4.17), (0, 4.19)], colour="Gunmetal",
            sides=16, rust=0.35)
    a.lathe([(0, 3.7), (1.47, 3.7), (1.47, 3.8), (0, 3.8)], colour="Gunmetal", sides=16, rust=0.3)
    for k in range(8):   # gussets tying the tank to the plinth
        t = math.radians(22.5 + k * 45)
        c, s = math.cos(t), math.sin(t)
        slab(a, [(1.3 * c, 1.3 * s, 0.5), (1.52 * c, 1.52 * s, 0.5), (1.4 * c, 1.4 * s, 0.85)], 0.05, "Gunmetal", rust=0.4)
    # Hatch and vent on the lid.
    a.cyl(0.32, 0.1, (0.35, 0.2, 4.1), colour="Gunmetal", sides=12, rust=0.3)
    a.box((0.3, 0.05, 0.05), (0.35, 0.2, 4.24), colour="Steel", bevel=0.01)
    a.cyl(0.08, 0.14, (-0.55, -0.35, 4.1), colour="Steel", sides=8, bevel=0.0)
    a.cyl(0.12, 0.04, (-0.55, -0.35, 4.24), colour="Gunmetal", sides=8, bevel=0.0)
    # Feed pipe down the +x side to a pad on the ground, with flanges and a valve.
    pipe = "Rust"
    pipe_run(a, [(1.2, 0, 3.0), (2.0, 0, 3.0), (2.2, 0, 2.8), (2.2, 0, 0.15)], 0.34, pipe, sides=10, rust=0.5)
    a.cyl(0.24, 0.06, (1.58, 0, 3.0), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center', bevel=0.0)
    for z in (2.3, 0.9):
        a.cyl(0.24, 0.06, (2.2, 0, z), colour="Gunmetal", sides=10, bevel=0.0)
    a.box((0.5, 0.46, 0.2), (2.2, 0, 0.0), colour="Concrete", origin='bottom', bevel=0.03)
    a.cyl(0.22, 0.26, (2.2, 0, 1.3), colour="Gunmetal", sides=10, bevel=0.01, rust=0.3)
    a.box((0.22, 0.05, 0.05), (2.47, 0, 1.43), colour="Steel", bevel=0.0)
    revolve(a, [(0.15, -0.02), (0.19, -0.02), (0.19, 0.02), (0.15, 0.02)], "YardRed", loc=(2.6, 0, 1.43),
            rot=(0, 90, 0), sides=12, smooth=False, rust=0.4)
    for ang in (0, 90):
        a.box((0.02, 0.32, 0.025), (2.6, 0, 1.43), rot=(ang, 0, 0), colour="YardRed", bevel=0.0)
    # Gauges on the tank (white faces, black needles).
    d = R * math.cos(math.pi / 16)
    for k, z in ((-2, 1.65), (-3, 1.85)):
        t = (k + 0.5) * math.pi / 8
        nrm = Vector((math.cos(t), math.sin(t), 0))
        base = Vector((0, 0, z)) + nrm * d
        taper(a, base - nrm * 0.02, base + nrm * 0.07, 0.12, 0.12, "Gunmetal", sides=10, smooth=False)
        taper(a, base + nrm * 0.07, base + nrm * 0.078, 0.1, 0.1, "CompanyWhite", sides=10, smooth=False)
        side = Vector((-nrm.y, nrm.x, 0))
        p = base + nrm * 0.083
        a.beam(p - side * 0.01 - Vector((0, 0, 0.01)), p + side * 0.06 + Vector((0, 0, 0.04)), 0.012, colour="OilBlack", bevel=0.0)
        a.beam(base + Vector((0, 0, -0.12)), base + Vector((0, 0, -0.45)), 0.03, colour="Gunmetal", kind='pipe', sides=5)
    # Access ladder on the -x side, with grab rails over the lid.
    for sy in (-1, 1):
        a.beam((-1.56, sy * 0.22, 0.0), (-1.56, sy * 0.22, 4.02), 0.05, colour="YardYellow", kind='pipe', sides=6, rust=0.4)
        pipe_run(a, [(-1.56, sy * 0.22, 4.02), (-1.45, sy * 0.22, 4.12), (-1.2, sy * 0.22, 4.12), (-1.15, sy * 0.22, 3.98)],
                 0.045, "YardYellow", sides=6, rust=0.4)
        for z in (1.0, 2.4, 3.5):
            a.beam((-1.37, sy * 0.22, z), (-1.56, sy * 0.22, z), 0.04, colour="Gunmetal", bevel=0.0)
    for i in range(13):
        z = 0.3 * (i + 1)
        a.beam((-1.56, -0.22, z), (-1.56, 0.22, z), 0.03, colour="Steel", kind='pipe', sides=5)
    # Sludge weeping from the lid seam and the hoops (the dread layer).
    for s, z0, ln in ((2, 3.62, (0.15, 0.3)), (5, 3.62, (0.12, 0.28)), (11, 3.62, (0.15, 0.3)), (13, 3.62, (0.1, 0.25)),
                      (2, 3.18, (0.3, 0.55)), (6, 3.18, (0.25, 0.5)), (12, 3.18, (0.3, 0.55)),
                      (3, 2.08, (0.4, 0.85)), (9, 2.08, (0.35, 0.8)), (13, 2.08, (0.5, 0.9))):
        t = (s + 0.5) * math.pi / 8
        nrm = Vector((math.cos(t), math.sin(t), 0))
        right = Vector((-math.sin(t), math.cos(t), 0))
        a.streaks(nrm * d - right * 0.2 + Vector((0, 0, z0)), right, (0, 0, -1), nrm, 0.4, 2, length=ln)
    a.lathe([(0, 3.72), (0.06, 3.72), (0.06, 3.8), (0, 3.8)], (0, 1.5, 0), colour="Gunmetal", sides=6)   # lug
    a.chain((0, 1.53, 3.72), 1.3, sway=(-4, 0))
    keep_bounds(a)
    if HORROR:
        vat_rot(a)
    a.collider((0, 0, 2.15), (3.2, 3.2, 4.3))
    a.collider((2.2, 0, 1.6), (1.2, 0.5, 3.2))
    return a.build(ao=AO, ao_distance=1.0)


# =================================================================================================================
# Fuel tank on saddles
# =================================================================================================================

def fuel_tank(name, seed=35):
    a = Asset(name, seed)
    cz = 0.98
    prof = [(0, -2.0), (0.38, -1.97), (0.62, -1.86), (0.73, -1.7), (0.75, -1.58), (0.75, 1.58), (0.73, 1.7), (0.62, 1.86),
            (0.38, 1.97), (0, 2.0)]
    a.lathe(prof, (0, 0, cz), (90, 0, 0), colour="YardTeal", sides=16, rust=0.4)
    a.lathe([(0, -0.22), (0.765, -0.22), (0.765, 0.22), (0, 0.22)], (0, 0, cz), (90, 0, 0), colour="YardYellow", sides=16,
            rust=0.3)
    cradle = [(-0.7, 0.0), (0.7, 0.0), (0.7, 0.5)]
    for k in range(9):
        t = math.radians(-35 - k * 110 / 8)
        cradle.append((0.74 * math.cos(t), cz + 0.74 * math.sin(t)))
    cradle.append((-0.7, 0.5))
    for sy in (-1, 1):
        a.prism(cradle, 0.24, loc=(0, sy * 1.2, 0), rot=(90, 0, 0), colour="Gunmetal", bevel=0.02, rust=0.45)
        a.box((1.5, 0.46, 0.06), (0, sy * 1.2, 0.02), colour="Gunmetal", bevel=0.01, rust=0.5)
        for bx in (-0.6, 0.6):
            for by in (-0.15, 0.15):
                a.cyl(0.025, 0.05, (bx, sy * 1.2 + by, 0.04), colour="Steel", sides=6, bevel=0.0)
        a.lathe([(0, sy * 1.2 - 0.035), (0.772, sy * 1.2 - 0.035), (0.772, sy * 1.2 + 0.035), (0, sy * 1.2 + 0.035)],
                (0, 0, cz), (90, 0, 0), colour="Steel", sides=16, rust=0.4)
        drips(a, (-0.5, sy * 1.2 - sy * 0.125, 0.5), (1, 0, 0), (0, 0, -1), (0, -sy, 0), 1.0, 4, length=(0.12, 0.4))
    # Manway, vent and a fill line down the side with a red valve.
    a.cyl(0.24, 0.09, (0, 0.9, 1.68), colour="Gunmetal", sides=12, rust=0.3)
    a.cyl(0.27, 0.03, (0, 0.9, 1.765), colour="Gunmetal", sides=12, bevel=0.0, rust=0.3)
    a.cyl(0.04, 0.1, (0.2, -1.0, 1.68), colour="Steel", sides=6, bevel=0.0)
    a.cyl(0.07, 0.03, (0.2, -1.0, 1.77), colour="Gunmetal", sides=8, bevel=0.0)
    pipe_run(a, [(0.5, 1.6, 1.4), (0.7, 1.6, 1.15), (0.7, 1.6, 0.25), (0.7, 1.75, 0.08)], 0.1, "Gunmetal", sides=8, rust=0.5)
    a.cyl(0.06, 0.1, (0.7, 1.6, 0.6), colour="Gunmetal", sides=8, bevel=0.0)
    revolve(a, [(0.08, -0.012), (0.1, -0.012), (0.1, 0.012), (0.08, 0.012)], "YardRed", loc=(0.775, 1.6, 0.65),
            rot=(0, 90, 0), sides=10, smooth=False)
    # Flammable diamond (white border, red face).
    a.box((0.012, 0.42, 0.42), (-0.765, -0.8, cz), rot=(45, 0, 0), colour="CompanyWhite", bevel=0.0)
    a.box((0.012, 0.34, 0.34), (-0.772, -0.8, cz), rot=(45, 0, 0), colour="YardRed", bevel=0.0)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.9), (1.6, 4.1, 1.8))
    return a.build(ao=AO, ao_distance=0.7)


# =================================================================================================================
# Cable spool lying on its side (axis along x)
# =================================================================================================================

def cable_spool(name, seed=37):
    a = Asset(name, seed)
    cz = 0.7
    for sx in (-1, 1):
        a.lathe([(0, -0.04), (0.7, -0.04), (0.7, 0.04), (0, 0.04)], (sx * 0.4, 0, cz), (0, 90, 0), colour="YardYellow",
                sides=16, rust=0.5, smooth=False)
        for ang in (0, 90):
            a.box((0.03, 1.2, 0.07), (sx * 0.455, 0, cz), rot=(ang, 0, 0), colour="Gunmetal", bevel=0.008, rust=0.4)
        a.cyl(0.16, 0.035, (sx * 0.4525, 0, cz), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center', bevel=0.0)
        a.cyl(0.07, 0.01, (sx * 0.47, 0, cz), rot=(0, 90, 0), colour="OilBlack", sides=10, origin='center', bevel=0.0)
        drips(a, (sx * 0.44, -sx * 0.3, 1.25), (0, sx, 0), (0, 0, -1), (sx, 0, 0), 0.6, 3, length=(0.2, 0.5))
    wind = [(0, -0.37)]
    z = -0.36
    k = 0
    while z < 0.36:
        wind.append((0.5 if k % 2 == 0 else 0.525, z))
        z += 0.06
        k += 1
    wind += [(0.5, 0.37), (0, 0.37)]
    a.lathe(wind, (0, 0, cz), (0, 90, 0), colour="OilBlack", sides=16)
    pipe_run(a, [(0.2, -0.1, 1.24), (0.2, -0.45, 1.13), (0.22, -0.6, 0.82), (0.25, -0.66, 0.42), (0.3, -0.62, 0.06),
                 (0.12, -0.5, 0.04), (-0.12, -0.6, 0.04), (-0.3, -0.5, 0.05)], 0.05, "OilBlack", sides=6, rust=0.0)
    for sy in (-1, 1):
        a.prism([(-0.6, 0.0), (-0.22, 0.0), (-0.28, 0.16)] if sy < 0 else [(0.22, 0.0), (0.6, 0.0), (0.28, 0.16)], 0.9,
                rot=(90, 0, 90), colour="DustShadow", bevel=0.01)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.7), (0.95, 1.4, 1.4))
    return a.build(ao=AO, ao_distance=0.5)


# =================================================================================================================
# Floodlight mast (lamps face +y, tilted down)
# =================================================================================================================

def floodlight_tower(name, seed=38):
    a = Asset(name, seed)
    a.box((1.16, 1.16, 0.42), (0, 0, 0), colour="Concrete", origin='bottom', bevel=0.04, dent=0.02)
    top = 6.5
    legs = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            p0, p1 = Vector((sx * 0.42, sy * 0.42, 0.42)), Vector((sx * 0.2, sy * 0.2, top))
            legs.append((p0, p1))
            a.beam(p0, p1, 0.08, colour="Steel", kind='pipe', sides=8, rust=0.35)
            a.box((0.16, 0.16, 0.03), (p0.x, p0.y, 0.435), colour="Gunmetal", bevel=0.0)

    def leg_at(i, z):
        p0, p1 = legs[i]
        return p0.lerp(p1, (z - 0.42) / (top - 0.42))
    faces = ((0, 2), (2, 3), (3, 1), (1, 0))   # (-x,-y)->(+x,-y), (+x,-y)->(+x,+y), ...
    levels = [0.45 + k * 0.95 for k in range(7)] + [top - 0.02]
    for fi, (i, j) in enumerate(faces):
        for k in range(len(levels) - 1):
            z0, z1 = levels[k], levels[k + 1]
            a.beam(leg_at(i, z0), leg_at(j, z0), 0.045, colour="Steel", bevel=0.0)
            if k % 2 == fi % 2:
                a.beam(leg_at(i, z0), leg_at(j, z1), 0.04, colour="Steel", bevel=0.0)
            else:
                a.beam(leg_at(j, z0), leg_at(i, z1), 0.04, colour="Steel", bevel=0.0)
    for k in range(15):   # step bolts up the front-left leg
        z = 1.2 + k * 0.35
        p = leg_at(0, z)
        a.beam(p, p + Vector((-0.14 if k % 2 else 0.0, 0.0 if k % 2 else -0.14, 0)), 0.03, colour="Gunmetal", bevel=0.0)
    # Top: a frame and grating, then the lamp bank.
    for (x0, y0), (x1, y1) in (((-0.55, -0.55), (0.55, -0.55)), ((0.55, -0.55), (0.55, 0.55)), ((0.55, 0.55), (-0.55, 0.55)),
                               ((-0.55, 0.55), (-0.55, -0.55))):
        a.beam((x0, y0, top), (x1, y1, top), 0.08, colour="Gunmetal", bevel=0.0)
    a.grating((0, -0.5, top + 0.02), (0, 0.5, top + 0.02), 1.0, pitch=0.1)
    for sx in (-1, 1):
        a.beam((sx * 0.5, 0.1, top + 0.04), (sx * 0.5, 0.1, 7.15), 0.06, colour="Gunmetal", bevel=0.0)
    for z in (6.76, 7.04):
        a.beam((-0.53, 0.1, z), (0.53, 0.1, z), 0.05, colour="Gunmetal", bevel=0.0)
        for x in (-0.24, 0.24):
            ob = a.box((0.42, 0.2, 0.26), (0, 0, 0), colour="Gunmetal", bevel=0.02, rust=0.3)
            lens = a.box((0.36, 0.02, 0.2), (0, 0.105, 0), colour="Sodium", glow=True, bevel=0.0)
            hood = a.box((0.44, 0.1, 0.02), (0, 0.13, 0.14), colour="Gunmetal", bevel=0.0)
            m = hp.xform((x, 0.3, z), (-25, 0, 0))
            for part in (ob, lens, hood):
                part.data.transform(m)
    # Junction box and conduit; a cut cable hanging from the lamp frame.
    a.box((0.32, 0.16, 0.42), (0.0, -0.46, 1.1), colour="Gunmetal", origin='bottom', bevel=0.015, rust=0.4)
    a.box((0.06, 0.02, 0.06), (0.1, -0.545, 1.42), colour="YardYellow", bevel=0.0)
    a.beam((0.1, -0.44, 1.52), (0.1, -0.24, top - 0.05), 0.035, colour="OilBlack", kind='pipe', sides=5)
    a.beam((-0.08, -0.44, 1.1), (-0.08, -0.44, 0.42), 0.035, colour="OilBlack", kind='pipe', sides=5)
    pipe_run(a, [(-0.45, 0.12, 6.72), (-0.5, 0.18, 6.3), (-0.42, 0.3, 5.85), (-0.46, 0.34, 5.6)], 0.03, "OilBlack", sides=5,
             rust=0.0, joints=False)
    a.streaks((-0.5, -0.582, 0.41), (1, 0, 0), (0, 0, -1), (0, -1, 0), 1.0, 4, length=(0.1, 0.32))
    a.streaks((-0.14, -0.542, 1.1), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.28, 2, length=(0.2, 0.5))
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 3.6), (1.2, 1.2, 7.2))
    return a.build(ao=AO, ao_distance=0.8)


# =================================================================================================================
# Hazard sign on a post (the plate faces +y and is bent back at one corner)
# =================================================================================================================

def hazard_sign(name, seed=40):
    a = Asset(name, seed)
    a.box((0.26, 0.26, 0.16), (0, 0, 0), colour="Concrete", origin='bottom', bevel=0.02, dent=0.015)
    a.box((0.07, 0.07, 2.3), (0, 0, 0.04), colour="Gunmetal", origin='bottom', bevel=0.01, rust=0.45)
    a.box((0.09, 0.09, 0.03), (0, 0, 2.35), colour="Gunmetal", bevel=0.008)
    zc, b, phi = 1.92, 0.22, math.radians(24)
    y0 = 0.055

    def P(u, v, d):
        if u <= b + 1e-6:
            return Vector((u, y0 + d, zc + v))
        du = u - b
        return Vector((b + du * math.cos(phi) + d * math.sin(phi), y0 - du * math.sin(phi) + d * math.cos(phi), zc + v))

    def diamond(h, d, thick, colour):
        left = [(0, -h), (b, b - h), (b, h - b), (0, h), (-h, 0)]
        right = [(b, b - h), (h, 0), (b, h - b)]
        slab(a, [P(u, v, d) for u, v in left], thick, colour, rust=0.25)
        slab(a, [P(u, v, d) for u, v in right], thick, colour, rust=0.25)
    diamond(0.42, 0.006, 0.012, "OilBlack")
    diamond(0.37, 0.016, 0.006, "YardYellow")
    slab(a, [P(u, v, 0.023) for u, v in ((-0.035, -0.06), (0.035, -0.06), (0.045, 0.2), (-0.045, 0.2))], 0.006, "OilBlack")
    slab(a, [P(u, v, 0.023) for u, v in ((-0.04, -0.2), (0.04, -0.2), (0.04, -0.12), (-0.04, -0.12))], 0.006, "OilBlack")
    for z in (1.62, 2.25):
        a.box((0.16, 0.02, 0.05), (0, 0.045, z), colour="Steel", bevel=0.0)
        a.cyl(0.018, 0.012, (0, 0.082, z), rot=(90, 0, 0), colour="Steel", sides=6, origin='center', bevel=0.0)
    for u, v in ((-0.14, 0.05), (0.12, -0.12), (-0.05, -0.27)):   # bullet holes
        p = P(u, v, 0.021)
        a.cyl(0.014, 0.004, tuple(p), rot=(90, 0, 0), colour="OilBlack", sides=6, origin='center', bevel=0.0)
    drips(a, (-0.03, 0.076, 2.23), (1, 0, 0), (0, 0, -1), (0, 1, 0), 0.04, 2, length=(0.12, 0.3))
    keep_bounds(a)
    if HORROR:
        sign_slogan(a)   # the company plate becomes SAFETY IS A FAMILY VALUE, days counted over it
    else:
        # Company plate under the sign.
        a.box((0.46, 0.012, 0.12), (0, 0.062, 1.38), colour="TallowOrange", bevel=0.0)
        a.box((0.42, 0.006, 0.025), (0, 0.071, 1.38), colour="CompanyWhite", bevel=0.0)
        a.box((0.14, 0.02, 0.04), (0, 0.046, 1.38), colour="Steel", bevel=0.0)
    a.collider((0, 0, 1.2), (0.3, 0.3, 2.4))
    return a.build(ao=AO, ao_distance=0.4)


# =================================================================================================================
# Jersey barrier, 2.18 m long (two in a row never overlap)
# =================================================================================================================

def concrete_barrier(name, seed=42):
    a = Asset(name, seed)
    rng = a.rng
    outline = [(-0.37, 0.0), (0.37, 0.0), (0.37, 0.075), (0.255, 0.33), (0.11, 1.0), (0.075, 1.06), (-0.075, 1.06),
               (-0.11, 1.0), (-0.255, 0.33), (-0.37, 0.075)]
    rings = []
    for x in (-1.08, -0.6, -0.15, 0.3, 0.75, 1.08):
        ring = []
        for i, (y, z) in enumerate(outline):
            if i in (5, 6) and abs(x) < 1.0:
                z -= rng.uniform(0.0, 0.025)   # chipped top
                y *= rng.uniform(0.85, 1.0)
            ring.append(Vector((x, y, z)))
        rings.append(ring)
    loft(a, rings, "Concrete", bevel=0.025, rust=0.1)
    # Chevrons on the upper faces: an orange band with white diagonal stripes.
    for sy in (-1, 1):
        p0, p1 = Vector((0, sy * 0.255, 0.33)), Vector((0, sy * 0.11, 1.0))
        v = (p1 - p0).normalized()
        n = Vector((0, sy * 0.67, 0.145)).normalized()
        Lf = (p1 - p0).length
        t0, t1 = 0.38 * Lf, 0.78 * Lf

        def pt(x, t, off):
            return p0 + Vector((x, 0, 0)) + v * t + n * off
        slab(a, [pt(-0.98, t0, 0.004), pt(0.98, t0, 0.004), pt(0.98, t1, 0.004), pt(-0.98, t1, 0.004)], 0.004, "TallowOrange")
        s = (t1 - t0) * sy
        for k in range(7):   # only whole stripes that fit inside the band
            x0 = -0.96 + max(0.0, -s) + k * 0.3
            xs = (x0, x0 + 0.13, x0 + 0.13 + s, x0 + s)
            if max(xs) > 0.96:
                break
            slab(a, [pt(x0, t0, 0.009), pt(x0 + 0.13, t0, 0.009), pt(x0 + 0.13 + s, t1, 0.009), pt(x0 + s, t1, 0.009)], 0.004,
                 "CompanyWhite")
        # Drain slot at the foot, rust from the lifting loops.
        q0, q1 = Vector((0, sy * 0.37, 0.075)), Vector((0, sy * 0.255, 0.33))
        w = (q1 - q0).normalized()
        nn = Vector((0, sy * 0.255, 0.115)).normalized()
        slab(a, [q0 + Vector((x, 0, 0)) + w * t + nn * 0.004 for x, t in ((-0.18, 0.0), (0.18, 0.0), (0.18, 0.08), (-0.18, 0.08))],
             0.004, "OilBlack")
        drips(a, Vector((-0.75, sy * 0.11, 1.0)), (1, 0, 0), -v, n, 0.3, 2, length=(0.15, 0.4))
        drips(a, Vector((0.45, sy * 0.11, 1.0)), (1, 0, 0), -v, n, 0.3, 2, length=(0.15, 0.4))
    for x in (-0.6, 0.6):
        pipe_run(a, [(x - 0.07, 0, 1.03), (x - 0.07, 0, 1.085), (x + 0.07, 0, 1.085), (x + 0.07, 0, 1.03)], 0.022, "Rust",
                 sides=5, rust=0.5, joints=False)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.55), (2.2, 0.75, 1.1))
    return a.build(ao=AO, ao_distance=0.5)


# =================================================================================================================
# Tallow & Sons drop pod (hatch on the +y side)
# =================================================================================================================

def supply_pod(name, open_=False, seed=44):
    a = Asset(name, seed)
    S, ROT = 8, (0, 0, 22.5)      # eight flats, one facing each axis
    shell = hp.shade("CompanyWhite", 0.92)
    a.lathe([(0, 0.36), (0.4, 0.36), (0.6, 0.56), (0.66, 0.66), (0.66, 1.5), (0.56, 1.72), (0.36, 1.88), (0, 1.92)], rot=ROT,
            colour=shell, sides=S, smooth=False, rust=0.12)
    a.lathe([(0, 0.3), (0.38, 0.3), (0.57, 0.5), (0, 0.5)], rot=ROT, colour="Slag", sides=S, smooth=False)   # heat shield
    a.lathe([(0, 1.36), (0.675, 1.36), (0.675, 1.5), (0, 1.5)], rot=ROT, colour="TallowOrange", sides=S, smooth=False)
    a.lathe([(0, 1.62), (0.625, 1.62), (0.57, 1.73), (0.37, 1.89), (0, 1.935)], rot=ROT, colour="TallowOrange", sides=S,
            smooth=False)
    a.cyl(0.14, 0.12, (0, 0, 1.9), colour="Gunmetal", sides=8, bevel=0.01)
    a.cyl(0.05, 0.04, (0.06, 0.04, 2.02), colour="YardRed", sides=6, bevel=0.0)
    taper(a, (-0.06, -0.03, 2.0), (-0.1, -0.05, 2.18), 0.012, 0.006, "Gunmetal", sides=5)
    # Three fins that are also the legs.
    for ang in (30, 150, 270):
        t = math.radians(ang)
        c, s = math.cos(t), math.sin(t)
        fin = [(0.3, 0.42), (0.55, 1.05), (0.64, 1.05), (0.66, 0.12), (0.58, 0.07), (0.42, 0.3)]
        slab(a, [(r * c, r * s, z) for r, z in fin], 0.06, "Gunmetal", rust=0.35)
        a.box((0.16, 0.14, 0.07), (0.6 * c, 0.6 * s, 0.0), rot=(0, 0, ang), colour="Gunmetal", origin='bottom', bevel=0.01)
        tang = Vector((-s, c, 0)) * 0.06
        a.beam(Vector((0.42 * c, 0.42 * s, 0.75)) + tang, Vector((0.6 * c, 0.6 * s, 0.1)) + tang, 0.04, colour="Steel",
               kind='pipe', sides=6)
    # Scorch from re-entry: a ragged soot band licking up the lower body (kept low under the hatch).
    d = 0.66 * math.cos(math.pi / 8)
    rings = [[], [], [], []]
    for i in range(16):
        ang = math.radians(22.5 + 45 * (i // 2))
        p = Vector((math.cos(ang), math.sin(ang), 0))
        if i % 2:
            q = math.radians(22.5 + 45 * (i // 2 + 1))
            p = (p + Vector((math.cos(q), math.sin(q), 0))) / 2
        mid = math.degrees(math.atan2(p.y, p.x)) % 360
        top = 0.69 if 55 < mid < 125 else (a.rng.uniform(0.78, 0.9) if i % 2 else a.rng.uniform(0.92, 1.12))
        for j, (r, z) in enumerate(((0.672, 0.665), (0.672, top), (0.666, top), (0.666, 0.665))):
            rings[j].append(Vector((p.x * r, p.y * r, z)))
    loft(a, rings + [[v.copy() for v in rings[0]]], hp.mix("Grime", "OilBlack", 0.3), caps=False)
    # The hatch: closed, or swung down on its bottom hinge.
    yf = d
    hinge = Vector((0, yf + 0.02, 0.7))
    parts = [a.box((0.42, 0.03, 0.6), (0, yf + 0.016, 1.0), colour=hp.shade(shell, 0.92), edge="Gunmetal", bevel=0.012),
             a.box((0.32, 0.02, 0.48), (0, yf - 0.009, 1.0), colour="Gunmetal", bevel=0.0),
             a.cyl(0.12, 0.012, (0, yf + 0.036, 1.06), rot=(90, 0, 0), colour="CompanyWhite", sides=12, origin='center', bevel=0.0),
             a.box((0.16, 0.012, 0.04), (0, yf + 0.044, 1.12), colour="TallowOrange", bevel=0.0),
             a.box((0.045, 0.012, 0.14), (0, yf + 0.044, 1.04), colour="TallowOrange", bevel=0.0),
             a.box((0.14, 0.03, 0.04), (0, yf + 0.045, 1.24), colour="Steel", bevel=0.008)]
    a.cyl(0.03, 0.44, tuple(hinge), rot=(0, 90, 0), colour="Gunmetal", sides=6, origin='center', bevel=0.0)
    if open_:
        m = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-172), 4, 'X') @ Matrix.Translation(-hinge)
        for p in parts:
            p.data.transform(m)
        a.box((0.4, 0.01, 0.58), (0, yf + 0.004, 1.0), colour="OilBlack", bevel=0.0)
        for x, w in ((-0.215, 0.03), (0.215, 0.03)):
            a.box((w, 0.02, 0.62), (x, yf + 0.008, 1.0), colour="Gunmetal", bevel=0.0)
        a.box((0.46, 0.02, 0.03), (0, yf + 0.008, 1.305), colour="Gunmetal", bevel=0.0)
        a.box((0.28, 0.12, 0.16), (0.04, yf - 0.03, 0.8), rot=(0, 0, 8), colour="TallowOrange", bevel=0.01)
        strap(a, [(-0.12, yf + 0.01, 1.2), (-0.13, yf + 0.03, 0.98), (-0.1, yf + 0.04, 0.84)], 0.05, (1, 0, 0), "YardYellow")
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 1.1), (1.4, 1.4, 2.2))
    return a.build(ao=AO, ao_distance=0.6)


# =================================================================================================================
# A huge creature skull, snout to +y
# =================================================================================================================

SKULL = [  # y, half-width, bottom, top
    (-1.25, 0.55, 0.0, 1.05), (-1.0, 0.85, -0.1, 1.45), (-0.55, 1.02, -0.15, 1.66), (0.0, 1.05, -0.1, 1.72),
    (0.45, 0.95, 0.1, 1.6), (0.85, 0.72, 0.3, 1.35), (1.3, 0.6, 0.36, 1.08), (1.75, 0.5, 0.38, 0.88), (2.05, 0.3, 0.42, 0.68)]


def skull_pt(y, ang, out=0.0):
    """A point on the (smooth) skull surface: section at y, angle around it (0 = +x side, 90 = top)."""
    for i in range(len(SKULL) - 1):
        if SKULL[i][0] <= y <= SKULL[i + 1][0]:
            t = (y - SKULL[i][0]) / (SKULL[i + 1][0] - SKULL[i][0])
            w, zb, zt = (SKULL[i][k] + (SKULL[i + 1][k] - SKULL[i][k]) * t for k in (1, 2, 3))
            break
    else:
        _, w, zb, zt = SKULL[-1]
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    zc, h = (zt + zb) / 2, (zt - zb) / 2
    x = w * math.copysign(abs(c) ** 0.8, c)
    z = zc + h * math.copysign(abs(s) ** 0.8, s)
    n = Vector((x / max(w, 1e-3), 0, (z - zc) / max(h, 1e-3))).normalized()
    return Vector((x, y, z)) + n * out


def skull(name, seed=46):
    a = Asset(name, seed)
    rng = a.rng
    bone, bone_d = "Bone", hp.shade("Bone", 0.78)
    rings = []
    for y, w, zb, zt in SKULL:
        ring = []
        for k in range(14):
            ang = 360.0 * k / 14
            p = skull_pt(y, ang)
            j = 0.0 if y > 1.9 or y < -1.2 else 0.03
            ring.append(p + Vector((rng.uniform(-j, j), 0, rng.uniform(-j, j))))
        rings.append(ring)
    loft(a, rings, bone, rust=0.0)
    # Eyes, stains and horns.
    for sx in (-1, 1):
        # Eye socket: a dark hollow set into the front corner of the face.
        a.rock((0.44, 0.42, 0.38), (sx * 0.55, 0.76, 0.98), (0, 0, 0), colour="OilBlack", rough=0.15, detail=1, sink=0.0)
        # A stain run from the socket (old blood colour).
        pts = [skull_pt(0.7 + 0.015 * i, (14 - i * 12) if sx > 0 else (166 + i * 12), 0.012) for i in range(4)]
        for i in range(3):
            a.beam(pts[i], pts[i + 1], 0.022, colour="Dried", bevel=0.0)
        # Horns sweeping back and curling down.
        tube(a, [(sx * 0.52, -0.38, 1.38), (sx * 0.7, -0.72, 1.58), (sx * 0.88, -1.0, 1.64), (sx * 0.99, -1.18, 1.53),
                 (sx * 1.0, -1.22, 1.34), (sx * 0.93, -1.16, 1.18)], [0.17, 0.13, 0.1, 0.075, 0.045, 0.008], bone_d, sides=8)
    # Sagittal crest along the top of the cranium.
    ys = [-1.05 + 0.15 * i for i in range(10)]
    low = [skull_pt(y, 90, -0.06) for y in ys]
    high = [skull_pt(y, 90, 0.075 * math.sin(math.pi * (y + 1.1) / 1.5)) for y in ys]
    slab(a, low + list(reversed(high)), 0.09, bone, bevel=0.0)
    # Nostrils.
    for sx in (-1, 1):
        a.rock((0.14, 0.2, 0.1), (sx * 0.12, 1.72, 0.84), (0, 0, 0), colour="OilBlack", rough=0.1, detail=1, sink=0.0)
    # Upper teeth down the snout edge, two fangs.
    for sx in (-1, 1):
        for i, y in enumerate((0.95, 1.15, 1.35, 1.55, 1.75, 1.92)):
            p = skull_pt(y, 270 + sx * 55)
            fang = i == 3
            taper(a, p + Vector((0, 0, 0.05)), p + Vector((sx * -0.02, 0.02, -0.3 if fang else -0.16)), 0.06 if fang else 0.04,
                  0.006, bone, sides=5, smooth=False)
    # Lower jaw lying in the dust, a little open: one U-shaped bone, teeth up.
    jaw = [(-0.86, -0.1, 0.1), (-0.74, 0.55, 0.12), (-0.52, 1.2, 0.13), (-0.25, 1.72, 0.13), (0.0, 1.9, 0.13),
           (0.25, 1.72, 0.13), (0.52, 1.2, 0.13), (0.74, 0.55, 0.12), (0.86, -0.1, 0.1)]
    tube(a, jaw, [0.15, 0.14, 0.13, 0.12, 0.12, 0.12, 0.13, 0.14, 0.15], bone_d, sides=10, smooth=True, tall=1.35)
    for x, y, _ in jaw[1:-1]:
        if abs(x) > 0.1:
            taper(a, (x, y, 0.2), (x, y + 0.02, 0.37), 0.035, 0.005, bone, sides=5, smooth=False)
    # Cracks across the cranium.
    for start, steps in (((-0.7, 95), [(0.22, -9), (0.2, 12), (0.25, -6), (0.2, 14)]), ((-0.2, 60), [(0.15, -10), (0.2, -8), (0.18, -12)])):
        y, ang = start
        prev = skull_pt(y, ang, 0.008)
        for dy, dang in steps:
            y += dy
            ang += dang
            p = skull_pt(y, ang, 0.008)
            a.beam(prev, p, 0.028, colour="Grime", bevel=0.0)
            prev = p
    # A few small bones about.
    for (x, y, yaw, ln) in ((0.85, -1.05, 30, 0.45), (-0.9, 1.75, -40, 0.4), (0.95, 1.6, 70, 0.32)):
        d = Vector((math.cos(math.radians(yaw)), math.sin(math.radians(yaw)), 0)) * ln / 2
        p = Vector((x, y, 0.05))
        taper(a, p - d, p + d, 0.04, 0.035, bone_d, sides=6, smooth=False)
        ball(a, p + d, 0.055, bone_d, sides=6)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0.4, 0.9), (2.2, 3.4, 1.8))
    return a.build(ao=AO, ao_distance=0.8)


# =================================================================================================================
# Tyre stack
# =================================================================================================================

def tire_stack(name, seed=48):
    a = Asset(name, seed)
    prof = [(0.25, -0.115), (0.31, -0.142), (0.4, -0.145), (0.44, -0.12), (0.452, -0.06), (0.452, 0.06), (0.44, 0.12),
            (0.4, 0.145), (0.31, 0.142), (0.25, 0.115), (0.238, 0.0)]

    def tread(s, k, r):
        return 0.01 if (k in (4, 5) and s % 2 == 0) else 0.0
    offs = [(0.01, 0.0, 0), (-0.008, 0.012, 40), (0.012, -0.006, 75), (-0.004, 0.009, 15)]
    for i, (dx, dy, yaw) in enumerate(offs):
        z = 0.145 + i * 0.29
        rot = (3, 1, yaw) if i == 3 else (0, 0, yaw)
        revolve(a, prof, "OilBlack", loc=(dx, dy, z), rot=rot, sides=12, wobble=tread, rust=0.0)
    # The top one still has its rim.
    z = 0.145 + 3 * 0.29
    a.lathe([(0, -0.055), (0.255, -0.055), (0.255, 0.055), (0, 0.055)], (-0.004, 0.009, z), (3, 1, 0), colour="Rust",
            sides=12, rust=0.5)
    a.cyl(0.09, 0.05, (-0.004, 0.009, z + 0.05), rot=(3, 1, 0), colour="Gunmetal", sides=8, bevel=0.0)
    for k in range(5):
        t = k * math.tau / 5
        a.cyl(0.018, 0.03, (-0.004 + math.cos(t) * 0.14, 0.009 + math.sin(t) * 0.14, z + 0.052), rot=(3, 1, 0),
              colour="Steel", sides=6, bevel=0.0)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.6), (0.95, 0.95, 1.2))
    return a.build(ao=AO, ao_distance=0.5)


# =================================================================================================================
# Girder stack (I-beams along y, three layers on timber bearers)
# =================================================================================================================

def ibeam(a, length, x, z0, y=0.0, colour="Rust", rust=0.5, yaw=0.0, h=0.32, w=0.34, f=0.035, web=0.03):
    prof = [(-w / 2, 0), (w / 2, 0), (w / 2, f), (web / 2, f), (web / 2, h - f), (w / 2, h - f), (w / 2, h), (-w / 2, h),
            (-w / 2, h - f), (-web / 2, h - f), (-web / 2, f), (-w / 2, f)]
    return a.prism(prof, length, loc=(x, y, z0), rot=(90, 0, yaw), colour=colour, bevel=0.008, rust=rust)


def girder_stack(name, seed=50):
    a = Asset(name, seed)
    primer = hp.mix("YardRed", "Rust", 0.3)
    timber = "DustShadow"
    layers = [  # bearers (y, length, z0), beams (x, colour), beam length, y offset, yaw
        ((2.0, 1.5, 0.0), [(-0.55, "Rust"), (0.0, primer), (0.55, "Rust")], 5.94, 0.0, 0.0),
        ((1.7, 1.2, 0.38), [(-0.275, "Gunmetal"), (0.275, "Rust")], 5.3, 0.2, 0.0),
        ((1.4, 0.7, 0.76), [(0.0, primer)], 4.6, -0.3, 1.5),
    ]
    for (by, bl, bz), beams, ln, yo, yaw in layers:
        for sy in (-1, 1):
            a.box((bl, 0.14, 0.06), (0, sy * by + yo * 0.5, bz), colour=timber, origin='bottom', bevel=0.01)
        for x, c in beams:
            ibeam(a, ln, x, bz + 0.06, y=yo, colour=c, yaw=yaw, rust=0.55)
    # Paint marks on the beam ends, rust bleeding down the webs, a chain and hook left on top.
    for x, z, y in ((-0.55, 0.38, -2.85), (0.275, 0.76, 2.7), (0.0, 1.14, 1.85)):
        a.box((0.14, 0.1, 0.006), (x, y, z + 0.003), colour="CompanyWhite", bevel=0.0)
    a.box((0.1, 0.1, 0.006), (0.55, -2.8, 0.383), colour="TallowOrange", bevel=0.0)
    for sx in (-1, 1):   # on the outer face of each outer beam's web
        a.streaks((sx * 0.565, -2.4, 0.335), (0, 1, 0), (0, 0, -1), (sx, 0, 0), 4.8, 5, length=(0.08, 0.22))
    a.chain((0.03, -2.3, 1.172), 1.4, sway=(90, 0))          # a sling chain left lying on the top beam
    end = a.chain((0.16, -0.95, 1.15), 0.42, sway=(0, -28))   # its end slid off the flange
    a.hook(end, 0.26, yaw=80)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.6), (1.6, 6, 1.2))
    return a.build(ao=AO, ao_distance=0.6)


# =================================================================================================================
# Wrecked flatbed hauler (cab at +y, no wheels)
# =================================================================================================================

def wrecked_truck(name, seed=52):
    a = Asset(name, seed)
    paint = "YardYellow"
    # Chassis: frame rails, cross members, axles on bare drums.
    for sx in (-1, 1):
        a.box((0.12, 4.8, 0.25), (sx * 0.48, -0.05, 0.3), colour="OxideDark", origin='bottom', bevel=0.015, rust=0.6)
    for y in (-2.2, -0.8, 0.6, 1.9):
        a.box((0.86, 0.1, 0.18), (0, y, 0.34), colour="OxideDark", origin='bottom', bevel=0.01, rust=0.6)
    for y in (-1.6, 1.5):
        a.beam((-0.95, y, 0.27), (0.95, y, 0.27), 0.16, colour="Gunmetal", kind='pipe', sides=8, rust=0.5)
        for sx in (-1, 1):
            if not (sx < 0 and y > 0):
                a.cyl(0.26, 0.22, (sx * 0.95, y, 0.27), rot=(0, 90, 0), colour="Gunmetal", sides=12, origin='center', rust=0.6)
    # The one tyre left (front left), flat and split.
    tyre = revolve(a, [(0.27, -0.12), (0.4, -0.14), (0.45, -0.07), (0.45, 0.07), (0.4, 0.14), (0.27, 0.12), (0.25, 0.0)],
                   "OilBlack", loc=(-0.97, 1.5, 0.45), rot=(0, 90, 0), sides=12)
    for v in tyre.data.vertices:
        if v.co.z < 0.3:
            v.co.z = 0.3 - (0.3 - v.co.z) * 0.38
            v.co.x += -0.04 if v.co.x < -0.97 else 0.0
    a.cyl(0.24, 0.2, (-0.97, 1.5, 0.45), rot=(0, 90, 0), colour="Rust", sides=12, origin='center', rust=0.6)
    a.lathe([(0, -0.6), (0.2, -0.6), (0.2, 0.6), (0, 0.6)], (-0.85, -0.2, 0.37), (90, 0, 0), colour="Gunmetal", sides=10, rust=0.5)
    # Flatbed deck with side rails, headboard rack, tail lights, rear bumper.
    a.box((2.36, 2.98, 0.12), (0, -0.99, 0.58), colour="Rust", origin='bottom', bevel=0.02, rust=0.5, dent=0.02)
    for y in (-2.3, -1.6, -0.9, -0.2, 0.4):
        a.box((2.3, 0.08, 0.06), (0, y, 0.55), colour="OxideDark", bevel=0.0)
    for sx in (-1, 1):
        a.box((0.06, 2.98, 0.12), (sx * 1.17, -0.99, 0.70), colour=paint, origin='bottom', bevel=0.01, rust=0.6)
        for y in (-2.2, -1.2, -0.2):
            a.box((0.08, 0.1, 0.1), (sx * 1.2, y, 0.6), colour="OxideDark", bevel=0.0)
    for sx in (-1, 1):
        a.box((0.08, 0.08, 1.25), (sx * 0.91, 0.54, 0.7), colour="Gunmetal", origin='bottom', bevel=0.01, rust=0.4)
    for z in (1.1, 1.5, 1.9):
        a.box((1.9, 0.07, 0.06), (0, 0.54, z), colour="Gunmetal", bevel=0.0, rust=0.4)
    for x in (-0.6, -0.3, 0.0, 0.3, 0.6):
        a.box((0.03, 0.03, 1.15), (x, 0.54, 0.74), colour="Gunmetal", origin='bottom', bevel=0.0)
    a.box((2.1, 0.06, 0.18), (0, -2.47, 0.38), colour="YardYellow", bevel=0.0, rust=0.5)
    for k in range(6):   # diagonal hazard stripes on the bumper's back face
        x0 = -1.0 + k * 0.3
        slab(a, [(x0, -2.504, 0.295), (x0 + 0.12, -2.504, 0.295), (x0 + 0.27, -2.504, 0.465), (x0 + 0.15, -2.504, 0.465)],
             0.006, "OilBlack")
    for sx in (-1, 1):
        a.box((0.22, 0.04, 0.1), (sx * 0.95, -2.47, 0.6), colour="YardRed", bevel=0.0)
    # Cab-over cab.
    side = [(0.62, 0.72), (2.24, 0.72), (2.26, 1.35), (2.02, 2.06), (0.66, 2.08)]
    a.prism(side, 1.94, loc=(0, 0, 0), rot=(90, 0, 90), colour=paint, edge="RustLight", bevel=0.06, rust=0.95)
    s0, s1 = Vector((0, 2.26, 1.35)), Vector((0, 2.02, 2.06))
    sv = (s1 - s0).normalized()
    sn = Vector((0, 0.71, 0.24)).normalized()
    sn = Vector((0, sv.z, -sv.y)) if Vector((0, sv.z, -sv.y)).y > 0 else Vector((0, -sv.z, sv.y))
    for (x0, x1), c in (((-0.85, -0.04), "Glass"), ((0.04, 0.85), "OilBlack")):
        pts = [s0 + Vector((x, 0, 0)) + sv * t + sn * 0.01 for x, t in ((x0, 0.12), (x1, 0.12), (x1, 0.68), (x0, 0.68))]
        slab(a, pts, 0.02, c)
    for x, t in ((0.1, 0.12), (0.45, 0.12), (0.8, 0.12)):   # shards left in the broken pane
        p = s0 + Vector((x, 0, 0)) + sv * t + sn * 0.015
        slab(a, [p, p + Vector((0.12, 0, 0)), p + Vector((0.05, 0, 0)) + sv * 0.12], 0.008, "Glass")
    for sx in (-1, 1):
        x = sx * 0.975
        a.box((0.02, 0.75, 0.48), (x, 1.62, 1.7), colour="Glass", bevel=0.0)
        a.box((0.012, 0.02, 1.1), (sx * 0.976, 0.92, 1.38), colour="OilBlack", bevel=0.0)
        a.box((0.012, 1.0, 0.02), (sx * 0.976, 1.45, 0.82), colour="OilBlack", bevel=0.0)
        a.box((0.04, 0.14, 0.04), (sx * 0.99, 1.0, 1.3), colour="Steel", bevel=0.008)
        a.box((0.14, 0.36, 0.05), (sx * 1.04, 1.6, 0.55), colour="Gunmetal", bevel=0.01, rust=0.5)   # step
        drips(a, (sx * 0.975, 1.3, 1.44), (0, 1, 0), (0, 0, -1), (sx, 0, 0), 0.6, 3, length=(0.2, 0.55))
        a.box((0.04, 0.06, 0.12), (sx * 0.99, 2.05, 1.85), colour="Gunmetal", bevel=0.0)   # mirror arm, snapped
    arch = [(1.5 + 0.45 * math.cos(math.radians(t)), 0.72 + 0.45 * math.sin(math.radians(t))) for t in range(0, 181, 30)]
    for sx in (-1, 1):
        slab(a, [(sx * 0.976, y, z) for y, z in arch], 0.012, "OilBlack")
    a.box((1.5, 0.04, 0.42), (0, 2.26, 1.04), colour="Gunmetal", bevel=0.01)
    for k in range(4):
        a.box((1.4, 0.03, 0.03), (0, 2.285, 0.88 + k * 0.1), colour="OilBlack", bevel=0.0)
    for sx in (-1, 1):
        a.cyl(0.1, 0.05, (sx * 0.78, 2.27, 1.0), rot=(90, 0, 0), colour="Steel", sides=10, origin='center', bevel=0.0)
        a.cyl(0.075, 0.03, (sx * 0.78, 2.3, 1.0), rot=(90, 0, 0), colour="Glass", sides=10, origin='center', bevel=0.0)
    a.box((2.0, 0.18, 0.25), (0, 2.38, 0.5), colour="Steel", bevel=0.02, rust=0.6)
    a.cyl(0.1, 0.07, (0.3, 1.4, 2.08), colour=hp.shade("Sodium", 0.7), sides=8, bevel=0.0)
    a.beam((0.88, 0.58, 0.75), (0.88, 0.58, 2.06), 0.11, colour="Gunmetal", kind='pipe', sides=8, rust=0.5)
    a.box((0.16, 0.16, 0.03), (0.88, 0.58, 2.08), rot=(0, 18, 0), colour="Gunmetal", bevel=0.0)
    # Left on the deck: a chain lying across it and over the tail, a strap hanging off the side.
    a.chain((0.4, -2.2, 0.73), 1.5, sway=(90, 0))
    a.chain((0.4, -2.46, 0.74), 0.5, sway=(-6, 0))
    strap(a, [(1.21, -1.2, 0.83), (1.215, -1.15, 0.55), (1.21, -1.25, 0.25)], 0.05, (0, 1, 0), "YardYellow")
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    a.collider((0, 0, 0.65), (2.5, 5, 1.3))
    a.collider((0, 1.4, 1.55), (2.0, 1.8, 1.2))
    return a.build(ao=AO, ao_distance=0.9)


# =================================================================================================================
# Rendering Plant 3: the building shell (front facade at y = -2, door recess back wall flat at y = -1.6)
# =================================================================================================================

def rendering_plant(name, seed=54):
    a = Asset(name, seed)
    EAVE, RIDGE = 8.7, 9.85
    wall = hp.mix("Steel", "YardTeal", 0.45)
    wall2 = hp.mix("Steel", "Rust", 0.35)

    def roof_z(x):
        return RIDGE - (RIDGE - EAVE) * min(1.0, abs(x) / 11.0)

    # Core volume (its front face is the back of the door recess).
    a.box((21.7, 13.45, 8.68), (0, 5.125, 0), colour="Gunmetal", origin='bottom', bevel=0.0)
    # Concrete plinth all round (front split by the doorway).
    for x0, x1 in ((-10.95, -3.32), (3.32, 10.95)):
        a.box((x1 - x0, 0.46, 1.3), ((x0 + x1) / 2, -1.85, 0.0), colour="Concrete", origin='bottom', bevel=0.04)
    a.box((0.36, 13.9, 1.32), (10.92, 5.0, -0.01), colour="Concrete", origin='bottom', bevel=0.04)
    a.box((0.36, 4.75, 1.32), (-10.92, 0.425, -0.01), colour="Concrete", origin='bottom', bevel=0.04)   # the annex covers the rest
    a.box((0.36, 0.9, 1.32), (-10.92, 11.5, -0.01), colour="Concrete", origin='bottom', bevel=0.04)
    a.box((21.6, 0.36, 1.34), (0, 11.9, -0.02), colour="Concrete", origin='bottom', bevel=0.04)
    # Door jambs and header: the 6 x 5.5 m opening, recessed 0.4 m.
    for sx in (-1, 1):
        a.box((0.32, 0.52, 5.83), (sx * 3.16, -1.81, 0.0), colour="Gunmetal", origin='bottom', bevel=0.02, rust=0.3)
    a.box((6.64, 0.49, 0.35), (0, -1.805, 5.5), colour="Gunmetal", origin='bottom', bevel=0.02, rust=0.3)
    # Corrugated walls.
    clad(a, (-7.06, -1.955), 7.48, 1.3, EAVE, '-y', wall)
    clad(a, (7.06, -1.955), 7.48, 1.3, EAVE, '-y', wall)
    clad(a, (0.0, -1.955), 6.64, 5.85, EAVE, '-y', wall)
    for sx in (-1, 1):
        clad(a, (sx * 10.955, 5.0), 13.9, 1.32, EAVE, '+x' if sx > 0 else '-x', wall, pitch=0.8)
    clad(a, (0.0, 11.955), 21.8, 1.34, EAVE, '+y', wall, pitch=0.9)
    # Gables (front and back), shallow 6-degree roof.
    tri = [(-11.0, 0.0), (11.0, 0.0), (0.0, RIDGE - EAVE)]
    a.prism(tri, 0.3, loc=(0, -1.83, EAVE), rot=(90, 0, 0), colour=wall, bevel=0.02, rust=0.3)
    a.prism(tri, 0.3, loc=(0, 11.83, EAVE), rot=(90, 0, 0), colour=wall, bevel=0.02, rust=0.3)
    for sx in (-1, 1):
        slab(a, [(0, -2.35, RIDGE + 0.06), (0, 12.35, RIDGE + 0.06), (sx * 11.45, 12.35, EAVE - 0.06), (sx * 11.45, -2.35, EAVE - 0.06)],
             0.12, "Gunmetal", rust=0.35)
        for k in range(9):
            y = -1.6 + k * 1.7
            a.beam((sx * 0.25, y, RIDGE + 0.13), (sx * 11.35, y, EAVE + 0.0), 0.05, colour="Steel", bevel=0.0)
        a.box((0.2, 14.7, 0.16), (sx * 11.45, 5.0, EAVE - 0.18), colour="Gunmetal", bevel=0.01, rust=0.4)   # gutter
        for y in (-1.72, 11.72):
            pipe_run(a, [(sx * 11.45, y, EAVE - 0.2), (sx * 11.12, y, EAVE - 0.6), (sx * 11.12, y, 0.25),
                         (sx * 11.16, y + (0.12 if y < 0 else -0.12), 0.08)], 0.12, "Gunmetal", sides=6, rust=0.4)
    a.box((0.44, 14.75, 0.12), (0, 5.0, RIDGE + 0.12), colour="Gunmetal", bevel=0.02)
    # Exposed truss along the front gable.
    tz = lambda x: roof_z(x) - 0.07   # noqa: E731
    a.beam((-11.1, -2.12, EAVE + 0.02), (11.1, -2.12, EAVE + 0.02), 0.16, colour="OxideDark", bevel=0.0)
    for sx in (-1, 1):
        a.beam((sx * 11.3, -2.12, tz(11.3) - 0.02), (0, -2.12, RIDGE - 0.07), 0.16, colour="OxideDark", bevel=0.0)
        for k in range(1, 5):
            x0, x1 = sx * 2.2 * k, sx * 2.2 * (k + 1)
            a.beam((x0, -2.13, EAVE + 0.06), (x0, -2.13, tz(x0) - 0.06), 0.09, colour="OxideDark", bevel=0.0)
            a.beam((x0, -2.13, tz(x0) - 0.06), (x1 - sx * 0.05, -2.13, EAVE + 0.08), 0.08, colour="OxideDark", bevel=0.0)
        a.box((0.3, 0.24, 8.75), (sx * 10.96, -1.95, 0.0), colour="OxideDark", origin='bottom', bevel=0.02, rust=0.4)
        a.box((0.3, 0.3, 8.75), (sx * 10.96, 11.96, 0.0), colour="OxideDark", origin='bottom', bevel=0.02, rust=0.4)
        a.box((0.3, 0.2, 7.4), (sx * 7.2, -2.02, 1.3), colour="OxideDark", origin='bottom', bevel=0.02, rust=0.4)
        for y in (2.6, 7.2):
            a.box((0.2, 0.3, 7.4), (sx * 11.06, y, 1.32), colour="OxideDark", origin='bottom', bevel=0.02, rust=0.4)
    for x in (-5.5, 5.5):
        a.box((0.3, 0.2, 7.4), (x, 12.06, 1.34), colour="OxideDark", origin='bottom', bevel=0.02, rust=0.4)
    # The Tallow & Sons band all round, with a white pinstripe at the front, and the logo plate over the door.
    a.box((21.86, 0.06, 0.8), (0, -2.03, 8.0), colour="TallowOrange", bevel=0.01)
    a.box((21.86, 0.06, 0.8), (0, 12.03, 8.0), colour="TallowOrange", bevel=0.01)
    for sx in (-1, 1):
        a.box((0.06, 13.9, 0.8), (sx * 11.03, 5.0, 8.0), colour="TallowOrange", bevel=0.01)
    a.box((21.8, 0.03, 0.1), (0, -2.075, 7.74), colour="CompanyWhite", bevel=0.0)
    a.box((2.4, 0.08, 1.4), (0, -2.06, 6.75), colour="CompanyWhite", edge="Gunmetal", bevel=0.02)
    a.box((1.2, 0.04, 0.26), (0, -2.115, 7.06), colour="TallowOrange", bevel=0.0)
    a.box((0.32, 0.04, 0.9), (0, -2.115, 6.55), colour="TallowOrange", bevel=0.0)
    # Windows: high strips, two lit from inside.
    def window(c, facing, lit=False, w=1.6, h=1.1):
        x, y, z = c
        if facing in ('-y', '+y'):
            s = -1 if facing == '-y' else 1
            a.box((w + 0.16, 0.04, h + 0.16), (x, y + s * 0.03, z), colour="Gunmetal", bevel=0.0)
            a.box((w, 0.04, h), (x, y + s * 0.05, z), colour="Sodium" if lit else "Glass", glow=lit, bevel=0.0)
            a.box((0.05, 0.03, h), (x, y + s * 0.075, z), colour="Gunmetal", bevel=0.0)
            a.box((w + 0.24, 0.14, 0.08), (x, y + s * 0.07, z - h / 2 - 0.08), colour="Gunmetal", bevel=0.01)
            a.streaks((x - w / 2, y + s * 0.045, z - h / 2 - 0.12), (1, 0, 0), (0, 0, -1), (0, s, 0), w, 2, length=(0.4, 1.4))
        else:
            s = -1 if facing == '-x' else 1
            a.box((0.04, w + 0.16, h + 0.16), (x + s * 0.03, y, z), colour="Gunmetal", bevel=0.0)
            a.box((0.04, w, h), (x + s * 0.05, y, z), colour="Sodium" if lit else "Glass", glow=lit, bevel=0.0)
            a.box((0.03, 0.05, h), (x + s * 0.075, y, z), colour="Gunmetal", bevel=0.0)
            a.box((0.14, w + 0.24, 0.08), (x + s * 0.07, y, z - h / 2 - 0.08), colour="Gunmetal", bevel=0.01)
            a.streaks((x + s * 0.045, y - w / 2, z - h / 2 - 0.12), (0, 1, 0), (0, 0, -1), (s, 0, 0), w, 2, length=(0.4, 1.4))
    for x, lit in ((-9.0, False), (-5.0, True), (5.0, False), (9.0, False)):
        window((x, -2.0, 6.15), '-y', lit)
    for y, lit in ((0.4, False), (4.9, True), (9.5, False)):
        window((11.0, y, 6.15), '+x', lit)
    window((-11.0, 0.4, 6.15), '-x')
    for x in (-8.0, 0.0, 8.0):
        window((x, 12.0, 6.15), '+y')
    # Louvre vents on the side walls.
    for sx, y in ((1, 2.6 + 2.3), (-1, 0.4 + 1.5)):
        a.box((0.06, 1.0, 1.0), (sx * 11.03, y, 3.6), colour="Gunmetal", bevel=0.01)
        for k in range(5):
            a.box((0.1, 0.92, 0.06), (sx * 11.08, y, 3.24 + k * 0.18), rot=(sx * 25, 0, 0), colour="OilBlack", bevel=0.0)
    # Rust weeping from the band, in groups (each group stacks its own layers).
    for x0 in (-10.8, -3.3, 3.7):
        a.streaks((x0, -2.0, 7.58), (1, 0, 0), (0, 0, -1), (0, -1, 0), 7.0, 5, length=(0.6, 2.4))
    for sx in (-1, 1):
        for y0 in (-1.8, 4.8):
            a.streaks((sx * 11.0, y0, 7.58), (0, 1, 0), (0, 0, -1), (sx, 0, 0), 6.4, 3, length=(0.5, 2.0))
    a.streaks((-10.5, 12.0, 7.58), (1, 0, 0), (0, 0, -1), (0, 1, 0), 21.0, 5, length=(0.5, 2.0))
    # Roof ventilators and a box vent.
    for y in (0.5, 3.5, 6.5):
        a.lathe([(0, 0), (0.2, 0), (0.2, 0.12), (0.32, 0.2), (0.34, 0.42), (0.24, 0.52), (0, 0.55)], (0, y, RIDGE + 0.12),
                colour="Steel", sides=8, smooth=False, rust=0.4)
    a.box((1.4, 1.0, 0.5), (4.0, 2.0, roof_z(4.0) - 0.1), rot=(0, -6, 0), colour="Gunmetal", origin='bottom', bevel=0.03, rust=0.4)
    # Pipe run: out of the annex roof, up the side wall, across the front above the windows, into the wall.
    pa = [(-11.32, 3.7, 5.9), (-11.32, 3.7, 7.2), (-11.32, -2.3, 7.2), (6.0, -2.3, 7.2), (6.0, -1.9, 7.2)]
    pb = [(-11.6, 4.4, 5.85), (-11.6, 4.4, 6.88), (-11.6, -2.6, 6.88), (-11.32, -2.6, 6.88)]
    pipe_run(a, pa, 0.3, "Rust", sides=10, rust=0.5)
    pipe_run(a, pb[:3] + [(4.5, -2.6, 6.88), (4.5, -1.9, 6.88)], 0.18, "Gunmetal", sides=8, rust=0.4)
    for x in (-8.5, -2.0, 3.0):
        a.box((0.12, 0.62, 0.08), (x, -2.27, 6.75), colour="Gunmetal", bevel=0.0)
        a.box((0.12, 0.08, 0.5), (x, -2.55, 6.98), colour="Gunmetal", bevel=0.0)
    a.cyl(0.26, 0.08, (-7.5, -2.3, 7.2), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center', bevel=0.0)
    a.cyl(0.26, 0.08, (-0.5, -2.3, 7.2), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center', bevel=0.0)
    # Chimneys: rust with dark bands, company colours near the top, soot at the mouth, a ladder on the big one.
    for (x, y, r, h) in ((6.0, 9.0, 1.2, 28.0), (-3.0, 9.0, 1.0, 24.0)):
        z0 = roof_z(x) - 0.8
        a.lathe([(0, z0), (r, z0), (r, h - 0.7), (r * 1.08, h - 0.6), (r * 1.08, h - 0.2), (r, h - 0.1), (r, h), (0, h)],
                (x, y, 0), colour="Rust", sides=14, rust=0.45)
        a.lathe([(0, h - 0.68), (r * 1.012, h - 0.68), (r * 1.012, h + 0.02), (0, h + 0.02)], (x, y, 0), colour="OilBlack", sides=14)
        a.lathe([(0, z0 + 0.6), (r * 1.25, z0 + 0.6), (r * 1.08, z0 + 1.2), (0, z0 + 1.2)], (x, y, 0), colour="Gunmetal", sides=14,
                rust=0.4)
        for t in (0.3, 0.55):
            zz = z0 + (h - z0) * t
            a.lathe([(0, zz), (r * 1.015, zz), (r * 1.015, zz + 0.3), (0, zz + 0.3)], (x, y, 0), colour="OxideDark", sides=14)
        zb = h - 3.6
        a.lathe([(0, zb), (r * 1.012, zb), (r * 1.012, zb + 0.9), (0, zb + 0.9)], (x, y, 0), colour="TallowOrange", sides=14)
        a.lathe([(0, zb + 0.9), (r * 1.012, zb + 0.9), (r * 1.012, zb + 1.6), (0, zb + 1.6)], (x, y, 0), colour="CompanyWhite",
                sides=14)
        d = r * math.cos(math.pi / 14)
        for zz in (zb - 0.02, z0 + (h - z0) * 0.3 - 0.02):
            a.streaks((x - 0.2, y - d, zz), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.4, 3, length=(0.6, 2.2))
    lx, ly = 6.0, 9.0 - 1.2 * math.cos(math.pi / 14) - 0.18
    for sx in (-1, 1):
        a.beam((lx + sx * 0.22, ly, roof_z(lx) + 0.1), (lx + sx * 0.22, ly, 27.0), 0.05, colour="Gunmetal", kind='pipe', sides=5)
    zz = roof_z(lx) + 0.5
    while zz < 26.9:
        a.beam((lx - 0.22, ly, zz), (lx + 0.22, ly, zz), 0.03, colour="Gunmetal", bevel=0.0)
        zz += 0.6
    # Annex on the -x side: lean-to roof, roller door, a lit window, the big extractor fan.
    a.box((7.0, 7.9, 5.9), (-14.4, 7.0, 0.0), colour="Gunmetal", origin='bottom', bevel=0.0)
    a.box((7.1, 0.36, 1.0), (-14.35, 2.99, -0.01), colour="Concrete", origin='bottom', bevel=0.04)
    a.box((7.1, 0.36, 1.02), (-14.35, 11.01, -0.02), colour="Concrete", origin='bottom', bevel=0.04)
    a.box((0.36, 8.36, 1.04), (-17.92, 7.0, -0.03), colour="Concrete", origin='bottom', bevel=0.04)
    clad(a, (-17.25, 3.045), 1.3, 1.0, 5.4, '-y', wall2)
    clad(a, (-11.55, 3.045), 1.3, 1.0, 5.4, '-y', wall2)
    clad(a, (-14.4, 3.045), 4.4, 4.1, 5.4, '-y', wall2)
    clad(a, (-17.945, 7.0), 7.9, 1.04, 5.4, '-x', wall2, pitch=0.8)
    clad(a, (-14.4, 10.955), 7.0, 1.02, 5.4, '+y', wall2, pitch=0.9)
    for y in (3.04, 10.96):
        slab(a, [(-17.9, y, 5.39), (-10.95, y, 5.39), (-10.95, y, 5.98), (-17.9, y, 5.39 + 0.03)], 0.06, wall2)
    slab(a, [(-10.9, 2.7, 6.02), (-10.9, 11.3, 6.02), (-18.3, 11.3, 5.36), (-18.3, 2.7, 5.36)], 0.1, hp.mix("Gunmetal", "Rust", 0.3),
         rust=0.45)
    a.box((4.2, 0.12, 3.6), (-14.4, 2.96, 0.0), colour="YardYellow", origin='bottom', bevel=0.02, rust=0.55)
    for k in range(11):
        a.box((4.22, 0.14, 0.04), (-14.4, 2.955, 0.2 + k * 0.32), colour=hp.shade("YardYellow", 0.72), bevel=0.0)
    a.box((4.6, 0.5, 0.5), (-14.4, 2.85, 3.6), colour="Gunmetal", origin='bottom', bevel=0.03, rust=0.4)
    for sx in (-1, 1):
        a.box((0.2, 0.3, 4.1), (-14.4 + sx * 2.2, 2.9, 0.0), colour="Gunmetal", origin='bottom', bevel=0.02, rust=0.4)
    for k in range(5):
        a.box((0.5, 0.025, 0.4), (-14.4 + (-0.9 + 0.45 * k), 2.89, 0.0), colour="YardYellow" if k % 2 else "OilBlack",
              origin='bottom', bevel=0.0)
    window((-11.6, 3.0, 3.0), '-y', lit=True, w=0.8, h=0.8)
    fx, fy, fz = -18.0, 7.0, 3.1
    a.cyl(1.25, 0.3, (fx - 0.05, fy, fz), rot=(0, 90, 0), colour="Gunmetal", sides=16, origin='center', rust=0.4)
    a.cyl(1.05, 0.34, (fx - 0.05, fy, fz), rot=(0, 90, 0), colour="OilBlack", sides=16, origin='center', bevel=0.0)
    for k in range(5):
        ang = k * 72 + 12
        a.box((0.06, 0.36, 0.95), (fx - 0.1, fy + math.sin(math.radians(ang)) * 0.5, fz + math.cos(math.radians(ang)) * 0.5),
              rot=(ang, -18, 0), colour="Rust", bevel=0.01, rust=0.5)
    a.cyl(0.18, 0.2, (fx - 0.12, fy, fz), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center')
    for k in range(-4, 5):
        a.box((0.03, 0.03, 2.1 * math.sqrt(max(0.0, 1 - (k / 4.6) ** 2))), (fx - 0.2, fy + k * 0.23, fz), colour="Gunmetal", bevel=0.0)
    a.box((0.03, 2.1, 0.03), (fx - 0.2, fy, fz), colour="Gunmetal", bevel=0.0)
    a.streaks((fx - 0.0, fy - 1.0, fz - 1.3), (0, 1, 0), (0, 0, -1), (-1, 0, 0), 2.0, 5, length=(0.25, 0.75))
    # Two chains hanging from the front truss.
    a.chain((-6.5, -2.12, EAVE - 0.06), 1.0, sway=(2, 0))
    end = a.chain((-6.1, -2.12, EAVE - 0.06), 1.3, sway=(-2, 1))
    a.hook(end, 0.35, yaw=15)
    keep_bounds(a)
    if HORROR:
        plant_rot(a, EAVE, RIDGE)
    a.collider((0, 5, 5), (22, 14, 10))
    a.collider((-14, 7, 3), (8, 8, 6))
    return a.build(ao=AO, ao_distance=2.5)


# =================================================================================================================
# Ship interior: crew lockers (front faces -x) and a fold-down jump seat
# =================================================================================================================

def ship_lockers(name, seed=56, clean=True):
    """clean=True: the ship's lockers (worn and used, no horror: WORLD-BIBLE 4.1). clean=False: the plant's Tier 1
    lockers (crossed-out name strips, claw marks, a child's drawing)."""
    a = Asset(name, seed)
    a.box((0.47, 5.2, 0.08), (0.03, 0, 0.0), colour="OilBlack", origin='bottom', bevel=0.0)
    a.box((0.54, 5.24, 0.05), (0, 0, 1.95), colour="Gunmetal", origin='bottom', bevel=0.012)
    for i in range(7):
        y = -2.25 + i * 0.75
        paint = "YardTeal" if i % 3 == 0 else "Gunmetal"
        a.box((0.505, 0.72, 1.87), (0.0125, y, 0.08), colour=paint, origin='bottom', bevel=0.015, rust=0.12)
        ajar = i == 4
        parts = [a.box((0.025, 0.68, 1.76), (-0.2525, y, 0.14), colour=hp.shade(paint, 1.06), origin='bottom', bevel=0.008, rust=0.15)]
        for z in (1.65, 1.72, 1.79, 0.3, 0.37, 0.44):
            parts.append(a.box((0.008, 0.4, 0.03), (-0.268, y, z), colour="OilBlack", bevel=0.0))
        parts.append(a.box((0.04, 0.04, 0.2), (-0.285, y - 0.26, 1.0), colour="Steel", bevel=0.008))
        parts.append(a.box((0.008, 0.26, 0.07), (-0.269, y - 0.02, 1.52), colour="CompanyWhite", bevel=0.0))
        parts.append(a.box((0.004, 0.18, 0.015), (-0.2745, y - 0.02, 1.52), colour="OilBlack", bevel=0.0))
        if HORROR:
            locker_door(a, i, y, parts, clean)
        if ajar:
            hinge = Vector((-0.24, y + 0.34, 0))
            m = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-9), 4, 'Z') @ Matrix.Translation(-hinge)
            for p in parts:
                p.data.transform(m)
            a.box((0.004, 0.68, 1.76), (-0.243, y, 0.14), colour="OilBlack", origin='bottom', bevel=0.0)
            strap(a, [(-0.25, y - 0.3, 1.3), (-0.29, y - 0.31, 1.15), (-0.3, y - 0.3, 0.9)], 0.05, (0, 1, 0), "TallowOrange")
        if i == 2 and not clean:   # something tried to get in
            for k in range(3):
                a.beam((-0.268, y - 0.2 + k * 0.06, 1.32), (-0.268, y + 0.12 + k * 0.06, 0.95), 0.012, colour="OilBlack", bevel=0.0)
            drips(a, (-0.266, y - 0.12, 0.96), (0, 1, 0), (0, 0, -1), (-1, 0, 0), 0.2, 2, length=(0.1, 0.25))
    keep_bounds(a)
    a.collider((0, 0, 1), (0.55, 5.25, 2))
    return a.build(ao=AO, ao_distance=0.5)


def jump_seat(name, seed=58):
    a = Asset(name, seed)
    a.box((0.02, 0.55, 0.6), (0.085, 0, 0.0), colour="Gunmetal", origin='bottom', bevel=0.006, rust=0.2)
    for sy in (-1, 1):
        a.box((0.04, 0.04, 0.6), (0.055, sy * 0.255, 0.0), colour="Gunmetal", origin='bottom', bevel=0.006)
        a.beam((-0.34, sy * 0.24, 0.07), (0.07, sy * 0.262, 0.56), 0.012, colour="Steel", kind='pipe', sides=5)
    a.box((0.05, 0.44, 0.4), (0.05, 0, 0.14), colour="Grime", origin='bottom', bevel=0.015)
    a.box((0.42, 0.5, 0.04), (-0.16, 0, 0.02), colour="Gunmetal", origin='bottom', bevel=0.008)
    a.box((0.38, 0.44, 0.05), (-0.16, 0, 0.06), colour="Grime", origin='bottom', bevel=0.012)
    a.cyl(0.02, 0.5, (0.04, 0, 0.04), rot=(90, 0, 0), colour="Steel", sides=6, origin='center', bevel=0.0)
    # Harness: two shoulder straps over the backrest down onto the seat, one cut short.
    strap(a, [(0.02, 0.1, 0.57), (0.018, 0.1, 0.5), (0.018, 0.12, 0.16), (-0.02, 0.1, 0.115), (-0.2, 0.06, 0.115)], 0.05,
          (0, 1, 0), "TallowOrange")
    strap(a, [(0.02, -0.1, 0.57), (0.018, -0.1, 0.5), (0.018, -0.11, 0.3)], 0.05, (0, 1, 0), "TallowOrange")
    a.box((0.06, 0.08, 0.015), (-0.2, 0.06, 0.12), colour="Steel", bevel=0.003)
    strap(a, [(-0.36, -0.2, 0.115), (-0.24, -0.08, 0.115)], 0.05, (0.707, -0.707, 0), "TallowOrange")
    a.box((0.07, 0.06, 0.015), (-0.23, -0.07, 0.12), rot=(0, 0, 45), colour="Steel", bevel=0.003)
    a.box((0.008, 0.16, 0.04), (0.071, 0, 0.575), colour="CompanyWhite", bevel=0.0)
    keep_bounds(a)
    if HORROR:
        light_touch(a, name)
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# Horror pass, per model (each called at the end of its builder when HORROR is on)
# =================================================================================================================

def vat_rot(a):
    """The vat has overflowed for years: fat over the rim in thick curtains, down the feed pipe, pooled round the
    plinth; a company candle burns in the pool. (No teeth or bones: the vat stands in the yard and in every vat
    hall, and those belong to plant Tier 3 and the Ribcage.) Mr. Wick smiles from a sticker on the tank."""
    rng = a.rng
    env = [(0.82, 4.125, 16), (1.12, 4.012, 16), (1.235, 3.95, 16), (1.375, 3.812, 16), (1.483, 3.812, 16),
           (1.483, 3.69, 16), (1.428, 3.6, 16), (1.428, 3.37, 16), (1.462, 3.31, 16), (1.462, 3.19, 16), (1.428, 3.12, 16),
           (1.428, 2.68, 16), (1.46, 2.63, 16), (1.46, 2.09, 16), (1.428, 2.03, 16), (1.428, 1.37, 16), (1.462, 1.31, 16),
           (1.462, 1.19, 16), (1.428, 1.12, 16), (1.428, 0.7, 16), (1.512, 0.44, 8), (1.512, -0.005, 8)]
    ls = lathe_surface(env)

    def vs(deg, v):
        return ls(deg, -v)
    full = ls.length - 0.01
    # The overflow: a lumpy cap of fat over the lid and the rim flange all the way round...
    ph = rng.uniform(0, 6.28)
    us = [-180 + 360 * i / 34 for i in range(34)]
    caps = [0.62 + 0.16 * math.sin(math.radians(3 * u) + ph) + 0.1 * math.sin(math.radians(7 * u) + 2 * ph) for u in us]
    wax_sheet(a, vs, us, 0.0, caps, thick=0.065, rows=7, closed=True, top_thin=0.12)
    # ...and rounded tongues running down the tank from under it (clear of the gauges, ladder, chain and pipe).
    for deg, width, L, th in ((-112, 26, full - 0.5, 0.09), (-92, 15, 2.5, 0.075), (-130, 13, 1.35, 0.07), (-6, 20, 2.0, 0.08),
                              (14, 11, 0.95, 0.06), (52, 18, 1.15, 0.07), (138, 24, 1.85, 0.08), (160, 11, 0.9, 0.06),
                              (214, 22, 3.3, 0.085), (238, 13, 1.5, 0.07)):
        wax_tongue(a, vs, deg, width, -0.5, min(L, full - 0.5), thick=th, bead=L < full - 0.6)
    # Stalactites under the rim flange between the tongues.
    for deg in (-70, -50, -40, -28, 30, 75, 100, 125, 172, 188, 260, 290, 320):
        t = math.radians(deg)
        drip(a, (math.cos(t) * 1.5, math.sin(t) * 1.5, 3.7), rng.uniform(0.08, 0.32), rng.uniform(0.024, 0.036))
    # A heavy skirt of fat slumped round the foot of the tank and over the plinth.
    sk = lathe_surface([(1.428, 0.98, 16), (1.428, 0.7, 16), (1.512, 0.44, 8), (1.512, -0.005, 8)])
    us = [-180 + 360 * i / 28 for i in range(28)]
    ph = rng.uniform(0, 6.28)
    lens = [min(sk.length - 0.005, 0.3 + 0.65 * (0.5 + 0.5 * math.sin(math.radians(5 * u) + ph)) + rng.uniform(-0.12, 0.12)) for u in us]
    wax_sheet(a, lambda d, v: sk(d, -v), us, 0.0, lens, thick=0.075, rows=5, closed=True, top_thin=0.2, lump=0.45)
    # Down the feed pipe: a lumpy sleeve, runs below it, and drops hanging off the horizontal run.
    zs = [2.78, 2.6, 2.45, 2.3, 2.16, 2.0, 1.85, 1.72, 1.64]
    rs = [0.19, 0.23, 0.215, 0.282, 0.25, 0.235, 0.255, 0.225, 0.2]
    tube(a, [(2.2 + rng.uniform(-0.015, 0.015), rng.uniform(-0.015, 0.015), z) for z in zs], rs, tallow(a), sides=10)
    for deg in (-150, -95, -40, 150):
        t = math.radians(deg)
        drip(a, (2.2 + math.cos(t) * 0.19, math.sin(t) * 0.19, 1.72), rng.uniform(0.3, 0.85), rng.uniform(0.03, 0.04),
             down=(math.cos(t) * 0.08, math.sin(t) * 0.08, -1))
    for x in (1.42, 1.58, 1.75, 1.92):
        drip(a, (x, rng.uniform(-0.04, 0.04), 2.84 if x != 1.58 else 2.77), rng.uniform(0.1, 0.42), rng.uniform(0.025, 0.035))
    # The pool round the plinth, spreading furthest on the open side, with a fresher flow slumped on top of it.
    h = wax_pool(a, (0.25, -0.35), 2.05, height=0.07, seg=32, lobes=0.22, colour=hp.mix("TallowAged", "TallowDirty", 0.55))
    wax_pool(a, (-1.15, -0.95), 0.85, height=0.11, seg=22, lobes=0.3, colour=hp.mix("TallowAged", "TallowFresh", 0.3))
    wax_pool(a, (1.25, 0.95), 0.7, height=0.1, seg=20, lobes=0.3, colour=hp.mix("TallowAged", "TallowFresh", 0.2))
    # One company candle still burning in the pool, one burnt out.
    for deg, r, lit in ((-60, 2.42, True), (-24, 2.3, False)):
        t = math.radians(deg)
        x, y = math.cos(t) * r, math.sin(t) * r
        caged_candle(a, (x, y, h(x, y) - 0.01), lit=lit, front=(math.cos(t), math.sin(t), 0))
    t = math.radians(-42)
    spot(a, "candles", (math.cos(t) * 2.36, math.sin(t) * 2.36, 0.18))
    # A cheerful Mr. Wick sticker on the tank, intact.
    t = -1.5 * math.pi / 8
    nrm = Vector((math.cos(t), math.sin(t), 0))
    S = face_on(nrm * 1.42 * math.cos(math.pi / 16) + Vector((0, 0, 2.88)), nrm)
    wick_sticker(a, S, 0, 0, 0.075)
    spot(a, "sticker", S.p(0, 0))


def wreck_rot(a, M, W, hdir, YR, ramp_feet):
    """The previous crew's ship (Crew 6, WORLD-BIBLE 4.5): no wax (nothing was rendered here) and no tally marks
    (the camp's tally wall is its own prop). Inside the hatch: a warning, their candle still burning on the crate, a
    crossed-out name tape and a Mr. Wick sticker with its eyes scratched out (the one place the mascot is defaced
    in this batch). A boot left standing by the ramp."""
    lights_before = len(LIGHTS.get(a.name, []))
    spot(a, "gash", M @ Vector((4.1, -1.3, 0.9)))

    def hatch():
        S = face_on((0.4, YR - 0.056, 0.0), (0, -1, 0))
        light = hp.mix("Scratch", "CompanyWhite", 0.3)
        scrawl(a, "DON'T RUN", S, 0.38, 1.3, 0.12, colour=light, width=0.12, ridge=0.025)
        wick_sticker(a, S, -0.55, 1.9, 0.11, defaced="eyes")
        caged_candle(a, (-0.42, YR - 0.24, 0.93), lit=True, front=(0, -1, 0))
        T = face_on((-0.15, YR - 0.395, 0.0), (0, -1, 0))
        decal(a, T, [(-0.27, 0.51), (0.27, 0.515), (0.27, 0.595), (-0.27, 0.59)], "Tape")
        lift = top_of(0)
        w = scrawl(a, "T. REYES", T, -0.21, 0.533, 0.04, width=0.13, ridge=0.04, lift=lift)
        strike(a, T, -0.24, -0.21 + w + 0.03, 0.553, 0.04, lift=lift)
    group(a, M, hatch)
    # The candle was built in the hull frame: move its light along with it.
    L = LIGHTS.get(a.name, [])
    for i in range(lights_before, len(L)):
        L[i] = M @ L[i]
    spot(a, "hatch", M @ Vector((0.4, YR, 1.4)))
    spot(a, "sticker", M @ Vector((-0.15, YR - 0.056, 1.9)))
    # ---- A boot, standing upright by the ramp as if someone stepped out of it ----
    fl, fr = ramp_feet
    bp = Vector((fr.x + 0.55, fr.y + 0.35, 0.0))
    group(a, Matrix.Translation(bp) @ Matrix.Rotation(math.radians(-150), 4, 'Z'), lambda: boot(a))
    spot(a, "boot", bp + Vector((0, 0, 0.12)))


def boot(a):
    """A contractor's work boot (toe to +y), about 30 cm long."""
    leather = hp.mix("OxideDark", "OilBlack", 0.35)
    sole = [(-0.046, -0.13), (0.046, -0.13), (0.052, -0.05), (0.056, 0.06), (0.047, 0.13), (0.0, 0.162), (-0.047, 0.13),
            (-0.056, 0.05), (-0.051, -0.05)]
    a.prism(sole, 0.034, colour="OilBlack", bevel=0.008, centered=False)
    a.box((0.1, 0.2, 0.08), (0, 0.025, 0.074), colour=leather, bevel=0.03, segments=2)
    a.box((0.098, 0.075, 0.064), (0, 0.105, 0.064), colour=hp.mix("Steel", "OilBlack", 0.45), bevel=0.028, segments=2)
    a.cyl(0.058, 0.18, (0, -0.062, 0.09), radius2=0.062, colour=leather, sides=10, bevel=0.0)
    a.cyl(0.067, 0.03, (0, -0.062, 0.262), colour=hp.shade(leather, 0.8), sides=10, bevel=0.008)
    a.cyl(0.05, 0.01, (0, -0.062, 0.2835), colour="OilBlack", sides=10, bevel=0.0)
    a.box((0.03, 0.012, 0.05), (0, -0.128, 0.285), colour="TallowOrange", bevel=0.0)
    a.box((0.05, 0.014, 0.17), (0, -0.003, 0.19), rot=(-8, 0, 0), colour=hp.shade(leather, 0.75), bevel=0.006)   # tongue
    for k in range(4):   # laces up the front
        z = 0.1 + k * 0.045
        y = 0.0 - k * 0.006 if k else 0.01
        a.beam((-0.04, y, z), (0.04, y - 0.006, z + 0.022), 0.008, colour="Tape", bevel=0.0)
        a.beam((0.04, y, z), (-0.04, y - 0.006, z + 0.022), 0.008, colour="Tape", bevel=0.0)


def plant_rot(a, EAVE, RIDGE):
    """Rendering Plant 3 (outside = the company's face): the 40-year-old mural by the door, Mr. Wick in his
    founding-era design (v1), sun-faded but intact and cheerful; company candles under it and by the door; wax
    dripping from the eaves, gutters, pipes and sills, running down the downpipes, seeping under the annex door and
    out of the extractor fan. (No handprints, no tally marks, no teeth outside: WORLD-BIBLE section 5.)"""
    rng = a.rng
    # ---- The mural: a billboard panel on stand-offs, left of the door ----
    MX, MZ, MW, MH = -5.2, 1.6, 3.6, 3.82
    a.box((MW, 0.04, MH), (MX, -2.09, MZ + MH / 2), colour=hp.mix("CompanyWhite", "Dust", 0.22), bevel=0.012)
    for dx in (-MW / 2 + 0.3, MW / 2 - 0.3):
        for dz in (0.4, MH - 0.4):
            a.box((0.12, 0.066, 0.12), (MX + dx, -2.036, MZ + dz), colour="Gunmetal", bevel=0.0)
    S = Surface((MX, -2.11, MZ), (1, 0, 0), (0, 0, 1))
    W2 = MW / 2 - 0.1
    paper = wa.VINTAGE["paper"]   # forty years of sun: every ink has faded towards the paper
    decal(a, S, [(-W2, 0.1), (W2, 0.1), (W2, MH - 0.1), (-W2, MH - 0.1)], hp.mix(hp.mix("TallowOrange", "Rust", 0.12), paper, 0.3), 0)
    cxm, cym = -0.86, 2.0   # sunburst behind Mr. Wick
    ray = hp.mix("TallowOrange", paper, 0.55)
    for k in range(12):
        t0, t1 = math.radians(k * 30 + 4), math.radians(k * 30 + 16)
        pts = [(cxm, cym)]
        for t in (t0, t1):
            pts.append((min(W2 - 0.02, max(-W2 + 0.02, cxm + math.cos(t) * 4.0)), min(MH - 0.12, max(0.75, cym + math.sin(t) * 4.0))))
        if abs((pts[1][0] - pts[0][0]) * (pts[2][1] - pts[0][1]) - (pts[2][0] - pts[0][0]) * (pts[1][1] - pts[0][1])) > 0.05:
            decal(a, S, pts, ray, 1)
    decal(a, S, [(-W2, 0.1), (W2, 0.1), (W2, 0.66), (-W2, 0.66)], hp.mix(hp.mix("OilBlack", "Gunmetal", 0.3), wa.VINTAGE["key"], 0.4), 2)
    lettering(a, "TALLOW & SONS", 0.27, S, 0.0, 0.38, paper, layer=3)
    # Mr. Wick v1, waving, left of the speech bubble (his art starts on decal level 2, clear of the band and bubble).
    art = wa.figure("wave", version="v1")
    at, s = fit_art(art, -0.87, 0.78, 1.5, 2.85, anchor="bottom")
    put_art(a, S, art, wa.VINTAGE, at, s, top_of(2))
    bub = [(0.32, 2.0), (1.62, 2.0), (1.68, 2.08), (1.68, 3.4), (1.62, 3.48), (0.32, 3.48), (0.26, 3.4), (0.26, 2.95),
           (-0.02, 2.86), (0.26, 2.75), (0.26, 2.08)]
    decal(a, S, bub, hp.mix(paper, "CompanyWhite", 0.35), 2)
    ink = hp.mix(hp.shade("TallowOrange", 0.85), wa.VINTAGE["flame"], 0.5)
    for txt, yy in (("EVERY", 3.13), ("GRAM", 2.75), ("COUNTS!", 2.37)):
        lettering(a, txt, 0.2, S, 0.97, yy, ink, layer=4)
    for u, L in ((-1.62, 0.45), (-1.2, 0.3), (-0.62, 0.22), (-0.2, 0.7), (0.35, 1.1), (1.2, 0.8), (1.6, 0.4)):   # clear of his face
        drip(a, S.p(u, MH + 0.005), L * rng.uniform(0.8, 1.1), rng.uniform(0.035, 0.05), normal=(0, -1, 0))
    spot(a, "mural", S.p(0, MH / 2))
    # ---- Company candles on the plinth under it, more by the door and along the wall ----
    for x, lit in ((-6.5, True), (-5.35, False), (-4.1, True)):
        caged_candle(a, (x, -1.96, 1.3), lit=lit, front=(0, -1, 0))
    for x, z, lit in ((-3.16, 2.45, True), (3.16, 2.45, True), (5.4, 2.1, False), (8.6, 2.1, True)):
        wy = -2.07 if abs(x) < 3.5 else -2.0
        caged_candle(a, (x, wy - 0.15, z), lit=lit, front=(0, -1, 0), wall=(x, wy, z))
    spot(a, "door", (0.0, -2.1, 1.6))

    def roof_z(x):
        return RIDGE - (RIDGE - EAVE) * min(1.0, abs(x) / 11.0)
    # ---- Wax from the eaves: drops along the roof edge and gutters, curtains over the brand band ----
    for x in [-10.4, -9.3, -8.1, -6.6, -4.4, -2.9, -1.6, 1.7, 3.1, 4.6, 6.4, 7.9, 9.0, 10.3]:
        x += rng.uniform(-0.25, 0.25)
        zt = (RIDGE + 0.06) - ((RIDGE + 0.06) - (EAVE - 0.06)) * abs(x) / 11.45 - 0.07
        drip(a, (x, -2.3, zt), rng.uniform(0.18, 0.85), rng.uniform(0.04, 0.065))
    for sx in (-1, 1):
        for k in range(11):
            y = -1.4 + k * 1.25 + rng.uniform(-0.3, 0.3)
            drip(a, (sx * 11.55, y, 8.58), rng.uniform(0.25, 1.3), rng.uniform(0.04, 0.06), normal=(sx, 0, 0))
            if k % 2:
                drip(a, (sx * 11.45, y + 0.6, 8.445), rng.uniform(0.15, 0.55), rng.uniform(0.03, 0.045))
    band = flat_surface((0, -2.06, 0), (1, 0, 0), (0, 0, 1))
    for x0, x1, hi in ((-3.05, -1.55, 1.75), (5.6, 6.9, 1.55), (-9.95, -8.7, 1.65), (9.4, 10.6, 1.2)):
        us = [x0 + (x1 - x0) * i / 7 for i in range(8)]
        wax_sheet(a, band, us, 8.62, [0.3 + 0.12 * rng.random() for u in us], thick=0.07, rows=3, top_thin=0.5)
        k = 0
        uc = x0 + 0.2
        while uc < x1 - 0.15:
            w = rng.uniform(0.3, 0.5)
            wax_tongue(a, band, uc + w / 2, w, 8.5, hi * rng.uniform(0.35, 1.0) if k % 2 == 0 else hi * rng.uniform(0.2, 0.5),
                       thick=0.08, bead=rng.random() < 0.6)
            uc += w * 0.85
            k += 1
    # Drops off the pipe run across the front, and off the window sills.
    for x in (-9.8, -7.9, -6.3, -3.8, -2.6, 0.9, 2.2, 3.9, 5.3):
        drip(a, (x, -2.3, 7.06), rng.uniform(0.1, 0.4), rng.uniform(0.028, 0.04))
    for x in (-10.0, -8.4, -1.5, 1.6, 3.4):
        drip(a, (x, -2.6, 6.8), rng.uniform(0.08, 0.3), rng.uniform(0.024, 0.032))
    for wx in (-9.0, 5.0, 9.0):
        for k in range(3):
            drip(a, (wx + rng.uniform(-0.85, 0.85), -2.13, 5.5), rng.uniform(0.1, 0.5), rng.uniform(0.025, 0.035))
    # Down the front downpipes to pools at their feet.
    for sx in (-1, 1):
        tube(a, [(sx * 11.12, -1.72, 4.6), (sx * 11.125, -1.72, 3.8), (sx * 11.12, -1.715, 2.6), (sx * 11.12, -1.72, 1.4),
                 (sx * 11.13, -1.72, 0.32)], [0.075, 0.095, 0.1, 0.12, 0.13], tallow(a), sides=8)
        wax_pool(a, (sx * 11.35, -1.95), 0.6, height=0.065, seg=20)
    # ---- Fat seeping under the annex's roller door, over the sill, into a pool ----
    sill = flat_surface((0, 2.81, 0), (1, 0, 0), (0, 0, 1))
    us = [-16.3 + 3.8 * i / 10 for i in range(11)]
    wax_sheet(a, sill, us, 1.0, [1.004] * 11, thick=0.08, lump=0.5)
    wax_pool(a, (-14.4, 2.55), 1.25, height=0.09, squash=(1.75, 0.85), seg=24)
    # ---- The extractor fan sweats fat ----
    for y, L in ((6.55, 0.5), (6.85, 1.78), (7.15, 0.35), (7.45, 1.4)):
        drip(a, (-18.15, y, 1.86), L * rng.uniform(0.9, 1.0), rng.uniform(0.04, 0.055))
    wax_pool(a, (-18.45, 7.0), 0.65, height=0.06, squash=(0.8, 1.3), seg=20)


def locker_door(a, i, y, parts, clean=False):
    """Locker i's door dressing: a tape name strip (crossed out on every door but the last), intact Mr. Wick
    stickers, a child's drawing. New parts join 'parts' so an ajar door carries them."""
    n0 = len(a.parts)
    S = face_on((-0.265, y, 0.0), (-1, 0, 0))   # right = -y, as the crew sees the door
    names = ["DANA", "MIKE", "TOMAS", "PRIYA", "SAM", "ADA", "NEW HIRE"]
    name = names[i]
    h = 0.034
    w = len(name) * 0.82 * h
    u0 = -w / 2 - 0.035 + rng_off(a, 0.03)
    tape = hp.mix("Tape", "CompanyWhite", 0.5) if i == 6 else hp.mix("Tape", "Dust", rng_off(a, 0.25) + 0.25)
    tilt = rng_off(a, 0.04)
    decal(a, S, [(u0, 1.395 + tilt), (u0 + w + 0.07, 1.395 - tilt), (u0 + w + 0.07, 1.452 - tilt), (u0, 1.452 + tilt)], tape, 0)
    lift = top_of(0)
    scrawl(a, name, S, u0 + 0.03, 1.405, h, width=0.12, ridge=0.035, lift=lift, rot=-tilt * 2.0)
    if i < 6 and not clean:
        strike(a, S, u0 + 0.01, u0 + w + 0.06, 1.422, h, lift=lift, scribble=i in (1, 4))
    if i == 1:
        wick_sticker(a, S, 0.12, 1.2, 0.055)
    if i == 3:
        wick_sticker(a, S, -0.15, 0.72, 0.05, pose="thumbsup")
    if i == 5 and not clean:
        drawing(a, S, -0.06, 1.05)
    parts.extend(a.parts[n0:])


def rng_off(a, k):
    return a.rng.uniform(-k, k)


def drawing(a, S, x, y):
    """A child's crayon drawing taped to the door: a house, the sun, a family of three, COME HOME."""
    rng = a.rng
    paper = hp.mix("CompanyWhite", "Tape", 0.25)
    w, h = 0.19, 0.25
    rot = math.radians(-4)

    def P(px, py):
        return x + px * math.cos(rot) - py * math.sin(rot), y + px * math.sin(rot) + py * math.cos(rot)
    decal(a, S, [P(-w / 2, -h / 2), P(w / 2, -h / 2), P(w / 2, h / 2), P(-w / 2, h / 2)], paper, 0)
    for sx in (-1, 1):
        cx, cy = P(sx * (w / 2 - 0.012), h / 2 - 0.006)
        t = math.radians(45 * sx)
        decal(a, S, [(cx + math.cos(t) * dx - math.sin(t) * dy, cy + math.sin(t) * dx + math.cos(t) * dy)
                     for dx, dy in ((-0.03, -0.01), (0.03, -0.01), (0.03, 0.01), (-0.03, 0.01))], hp.mix("Tape", "CompanyWhite", 0.3), 1)
    lift = top_of(0)
    red, blue, green, yellow, purple = "#B8432F", "#3C5C9C", "#4E8A3E", "#E2B23A", "#6A4C8C"

    def line(pts, colour, wd=0.0045):
        q = [S.p(*P(px + rng.uniform(-0.002, 0.002), py + rng.uniform(-0.002, 0.002)), lift) for px, py in pts]
        for p0, p1 in zip(q, q[1:]):
            stroke(a, p0, p1, wd, 0.0012, S.n, colour)
    line([(-0.08, -0.03), (-0.08, -0.1), (-0.015, -0.1), (-0.015, -0.03)], red)
    line([(-0.09, -0.03), (-0.0475, 0.01), (-0.005, -0.03)], red)
    line([(-0.055, -0.1), (-0.055, -0.07), (-0.04, -0.07), (-0.04, -0.1)], red)
    sun = [(0.055 + math.cos(math.tau * k / 8) * 0.018, 0.055 + math.sin(math.tau * k / 8) * 0.018) for k in range(9)]
    line(sun, yellow)
    for k in range(6):
        t = math.tau * k / 6 + 0.3
        line([(0.055 + math.cos(t) * 0.026, 0.055 + math.sin(t) * 0.026), (0.055 + math.cos(t) * 0.038, 0.055 + math.sin(t) * 0.038)],
             yellow, 0.0035)
    for fx, ht, colour in ((0.01, 0.075, blue), (0.045, 0.07, green), (0.075, 0.045, purple)):
        base = -0.1
        hy = base + ht
        line([(fx, base + ht * 0.45), (fx, hy - 0.012)], colour)
        line([(fx - 0.01, base), (fx, base + ht * 0.45), (fx + 0.01, base)], colour)
        line([(fx - 0.014, base + ht * 0.7), (fx + 0.014, base + ht * 0.7)], colour)
        line([(fx + math.cos(math.tau * k / 6) * 0.008, hy + math.sin(math.tau * k / 6) * 0.008) for k in range(7)], colour, 0.0035)
    scrawl(a, "COME HOME", S, *P(-0.068, 0.08), 0.018, colour=purple, width=0.13, ridge=0.06, jitter=0.07, slant=0.0,
           rot=rot, lift=lift)


def sign_slogan(a):
    """The hazard sign's company plate becomes a cheerful slogan, with an intact Mr. Wick sticker on the post."""
    S = face_on((0, 0.068, 1.33), (0, 1, 0))
    a.box((0.5, 0.012, 0.2), (0, 0.062, 1.33), colour=hp.mix("CompanyWhite", "Dust", 0.15), bevel=0.0)
    a.box((0.14, 0.02, 0.04), (0, 0.046, 1.33), colour="Steel", bevel=0.0)
    decal(a, S, [(-0.25, 0.062), (0.25, 0.062), (0.25, 0.1), (-0.25, 0.1)], "TallowOrange", 0)
    ink = hp.shade("TallowOrange", 0.8)
    lettering(a, "SAFETY IS A", 0.04, S, 0.0, 0.022, ink, layer=0)
    lettering(a, "FAMILY VALUE", 0.04, S, 0.0, -0.045, ink, layer=0)
    P = face_on((0, 0.0355, 0), (0, 1, 0))
    wick_sticker(a, P, 0, 1.02, 0.03)


def light_touch(a, name, **k):
    """The lighter touches for the smaller props. No wax on them (nothing was rendered there): company stickers
    (Mr. Wick, intact; some peeled), inventory tags, a crossed-out name tape."""
    if name in ("supply_pod", "supply_pod_open"):
        d = 0.66 * math.cos(math.pi / 8)
        t = math.radians(45)
        n = Vector((math.cos(t), math.sin(t), 0))
        S = face_on(n * d, n)
        wick_sticker(a, S, -0.03, 1.0, 0.07, pose="thumbsup" if name == "supply_pod" else "wave")
        spot(a, "sticker", S.p(-0.03, 1.0))
    elif name == "fuel_tank":
        t = math.radians(168.75)
        n = Vector((math.cos(t), 0, math.sin(t)))
        S = face_on(Vector((n.x * 0.75 * math.cos(math.radians(11.25)), 0.45, 0.98 + n.z * 0.75 * math.cos(math.radians(11.25)))),
                    n, up=(0, 0, 1))
        wick_sticker(a, S, 0, 0, 0.06)
    elif name == "wrecked_truck":
        S = face_on((0.97, 0, 0), (1, 0, 0))
        wick_sticker(a, S, 2.02, 1.22, 0.055, peeled=True)
    elif name == "concrete_barrier":
        wick_sticker(a, face_on((0, -0.37, 0.0375), (0, -1, 0)), -0.75, 0.0, 0.03, peeled=True)
    elif name == "skull":
        inv_tag(a, (0.95, -1.17, 1.2), normal=(1, 0, 0))
    elif name == "girder_stack":
        inv_tag(a, (0.445, 2.72, 0.72), normal=(1, 0, 0))
    elif name == "cable_spool":
        inv_tag(a, (-0.44 - 0.006, 0.55, 1.12), normal=(-1, 0, 0))
    elif name == "jump_seat":
        S = face_on((0.025, 0, 0), (-1, 0, 0))
        decal(a, S, [(-0.065, 0.455), (0.065, 0.458), (0.065, 0.495), (-0.065, 0.492)], "Tape", 0)
        scrawl(a, "LEE", S, -0.027, 0.462, 0.024, width=0.13, ridge=0.04, lift=top_of(0))   # a name tape, not crossed out


BUILDERS = [
    ("ship_wreck", lambda: ship_wreck("ship_wreck")),
    ("render_vat", lambda: render_vat("render_vat")),
    ("fuel_tank", lambda: fuel_tank("fuel_tank")),
    ("cable_spool", lambda: cable_spool("cable_spool")),
    ("floodlight_tower", lambda: floodlight_tower("floodlight_tower")),
    ("hazard_sign", lambda: hazard_sign("hazard_sign")),
    ("concrete_barrier", lambda: concrete_barrier("concrete_barrier")),
    ("supply_pod", lambda: supply_pod("supply_pod")),
    ("supply_pod_open", lambda: supply_pod("supply_pod_open", open_=True, seed=45)),
    ("skull", lambda: skull("skull")),
    ("tire_stack", lambda: tire_stack("tire_stack")),
    ("girder_stack", lambda: girder_stack("girder_stack")),
    ("wrecked_truck", lambda: wrecked_truck("wrecked_truck")),
    ("rendering_plant", lambda: rendering_plant("rendering_plant")),
    ("ship_lockers", lambda: ship_lockers("ship_lockers")),
    ("plant_lockers", lambda: ship_lockers("plant_lockers", seed=57, clean=False)),
    ("jump_seat", lambda: jump_seat("jump_seat")),
]


# Camera bearing per model, so each one is seen from its front (38 = from the front-right of -y).
CAM_YAW = {"ship_wreck": 52, "skull": 212, "supply_pod": 150, "supply_pod_open": 150, "hazard_sign": 150,
           "wrecked_truck": 140, "ship_lockers": -58, "plant_lockers": -58, "jump_seat": -58, "floodlight_tower": 150, "fuel_tank": -50}

# Close-ups of the details (label, target point or SPOTS key, distance, yaw, pitch, lens). Rendered in both modes,
# so the 'before' folder has the same shots.
CLOSE = {
    "render_vat": [("candles", "candles", 2.9, 48, 22, 45), ("sticker", "sticker", 0.75, 22.5, 4, 50),
                   ("base", (0.9, -1.2, 0.5), 3.4, 32, 20, 40), ("rim", (0.6, -1.0, 3.3), 3.6, 22, 14, 40)],
    "rendering_plant": [("mural", "mural", 8.8, 6, 3, 35), ("door", (-1.6, -2.1, 1.5), 6.5, -32, 6, 35),
                        ("eaves", (10.6, -2.0, 5.2), 11.0, 55, 6, 35)],
    "ship_wreck": [("boot", "boot", 1.25, 25, 18, 50), ("hatch", "hatch", 4.6, 6, 6, 40), ("gash", "gash", 5.8, 100, 8, 40),
                   ("sticker", "sticker", 0.75, 6, 2, 50)],
    "ship_lockers": [("names_left", (-0.27, -1.15, 1.32), 2.0, -78, 4, 40), ("names_right", (-0.27, 1.15, 1.25), 2.0, -102, 4, 40)],
    "plant_lockers": [("names_left", (-0.27, -1.15, 1.32), 2.0, -78, 4, 40), ("names_right", (-0.27, 1.15, 1.25), 2.0, -102, 4, 40),
                      ("drawing", (-0.27, 1.5, 1.05), 0.72, -92, 2, 50)],
    "hazard_sign": [("plate", (0, 0.07, 1.4), 1.05, 165, 6, 50)],
    "supply_pod": [("sticker", "sticker", 0.85, 135, 6, 50)],
}


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def fit_report(ob, boxes, tol=0.06):
    """How far the visible mesh pokes outside its collision boxes (ignoring anything below the ground)."""
    if not boxes:
        return
    worst, at, n_out = 0.0, None, 0
    low, low_at = 0.0, None
    for v in ob.data.vertices:
        p = v.co
        best = 1e9
        for b in boxes:
            c, s = Vector(b["c"]), Vector(b["s"]) / 2
            d = p - c
            yaw = math.radians(b.get("yaw", 0.0))
            dx = d.x * math.cos(-yaw) - d.y * math.sin(-yaw)
            dy = d.x * math.sin(-yaw) + d.y * math.cos(-yaw)
            ex = max(0.0, abs(dx) - s.x)
            ey = max(0.0, abs(dy) - s.y)
            ez = max(0.0, d.z - s.z)
            best = min(best, math.sqrt(ex * ex + ey * ey + ez * ez))
        if best > tol:
            n_out += 1
        if best > worst:
            worst, at = best, p.copy()
        if p.z < 2.0 and best > low:   # within reach of a walking player: what matters for invisible walls
            low, low_at = best, p.copy()
    where = tuple(round(c, 2) for c in at) if at is not None else ()
    low_where = tuple(round(c, 2) for c in low_at) if low_at is not None else ()
    print(f"[fit] {ob.name}: {n_out} verts more than {tol} m outside its boxes; worst {worst:.2f} m at {where}; "
          f"below 2 m: {low:.2f} m at {low_where}")


def frame_box(name, lo, hi, yaw=35.0, pitch=16.0, lens=45.0, margin=1.25):
    """hp.frame, but for given bounds (the plain model's, so before/after renders share one camera)."""
    centre = (lo + hi) / 2
    size = hi - lo
    fov_v = 2 * math.atan(10.125 / lens)
    fov_h = 2 * math.atan(18.0 / lens)
    across = math.hypot(size.x, size.y)
    tall = size.z * math.cos(math.radians(pitch)) + across * math.sin(math.radians(pitch))
    dist = max(tall / 2 / math.tan(fov_v / 2), across / 2 / math.tan(fov_h / 2)) * margin + across / 2
    return hp.camera("Cam_" + name, centre, dist, yaw, pitch, lens)


SPOTS_FILE = os.path.join(ROOT, "docs", "art", "renders", "horror", "batch2", "spots.json")


def saved_spots():
    """Close-up targets written by the last horror run (so 'plain' renders the same shots)."""
    try:
        with open(SPOTS_FILE) as fh:
            return {m: {k: Vector(v) for k, v in d.items()} for m, d in json.load(fh).items()}
    except (OSError, ValueError):
        return {}


def save_spots():
    data = {m: {k: list(v) for k, v in d.items()} for m, d in saved_spots().items()}
    for m, d in SPOTS.items():
        data.setdefault(m, {}).update({k: [round(c, 4) for c in v] for k, v in d.items()})
    os.makedirs(os.path.dirname(SPOTS_FILE), exist_ok=True)
    with open(SPOTS_FILE, "w") as fh:
        json.dump(data, fh, indent=1)


def flatten_ground(ob, x=(-35.0, 35.0), y=(-15.0, 75.0), blend=20.0):
    """Levels the preview ground where the models stand (pools and drips meet a flat floor, as in the game)."""
    for v in ob.data.vertices:
        d = max(x[0] - v.co.x, v.co.x - x[1], y[0] - v.co.y, v.co.y - y[1], 0.0)
        k = min(1.0, d / blend)
        v.co.z *= k * k * (3 - 2 * k)


def batch1_lib():
    """Batch 1's builders (drums, crates, lamps...) for dressing the diorama, without running its main()."""
    path = os.path.join(HERE, "dross_batch1.py")
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": "dross_batch1_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


def place(ob, loc, yaw=0.0, name=None):
    c = ob.copy()
    c.name = name or ob.name + "_copy"
    c.location = loc
    c.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(c)
    c.hide_render = False
    return c


def diorama(b, extra):
    """The wreck site: the crashed ship, its pod and the dead yard around it, the Rendering Plant behind."""
    lights = []
    need = ("ship_wreck", "rendering_plant", "supply_pod_open", "skull")
    if not all(k in b for k in need):
        return None, lights
    place(b["rendering_plant"], (-6, 62, 0), 0)
    place(b["ship_wreck"], (2, 22, 0), 35)
    place(b["supply_pod_open"], (-6.5, 14.5, 0), 200)
    if "supply_pod" in b:
        place(b["supply_pod"], (11.5, 27, 0), 15)
    place(b["skull"], (9.5, 15.5, 0), 125)
    if "render_vat" in b:
        place(b["render_vat"], (-17, 42, 0), 20)
        place(b["render_vat"], (6, 46, 0), 140)
    if "wrecked_truck" in b:
        place(b["wrecked_truck"], (17, 36, 0), -60)
    if "fuel_tank" in b:
        place(b["fuel_tank"], (-12.5, 24, 0), 80)
    if "girder_stack" in b:
        place(b["girder_stack"], (-14, 30.5, 0), 10)
    if "tire_stack" in b:
        place(b["tire_stack"], (-10.6, 21.2, 0), 0)
        place(b["tire_stack"], (-9.7, 21.6, 0), 30)
    if "cable_spool" in b:
        place(b["cable_spool"], (2.6, 11.2, 0), 25)
    if "floodlight_tower" in b:
        place(b["floodlight_tower"], (-4.5, 27, 0), 160)
        lights.append(hp.lamp_light((-4.5 - 0.3, 27 - 0.3, 6.8), energy=2500, size=40, name="Flood"))
        lights[-1].rotation_euler = (math.radians(55), 0, math.radians(160))
    if "concrete_barrier" in b:
        for x in (-2.25, -0.05):
            place(b["concrete_barrier"], (x + 14.6, 19.5, 0), 0)
    if "hazard_sign" in b:
        place(b["hazard_sign"], (-1.0, 9.5, 0), 200)
    for key, loc, yaw in (("drum_red", (-3.8, 16.5, 0), 0), ("drum_yellow", (-3.0, 17.4, 0), 40),
                          ("drum_lying", (1.0, 12.5, 0), 70), ("drum_crushed", (-2.2, 15.6, 0), 10),
                          ("supply_crate", (-7.6, 11.6, 0), -30)):
        if key in extra:
            place(extra[key], loc, yaw)
    if "lamp_post" in extra:
        for (x, y, yaw) in ((6.5, 18.0, 160),):
            place(extra["lamp_post"], (x, y, 0), yaw)
            r = math.radians(yaw)
            lights.append(hp.lamp_light((x + math.cos(r) * 1.66, y + math.sin(r) * 1.66, 4.95)))
    cam = hp.camera("Cam_Diorama", (1, 22, 3.0), 22, yaw=12, pitch=7, lens=26)
    return cam, lights


def compare_colliders(names):
    """Checks the collision boxes against the ones the game uses now (colliders_batch2.json): footprints must not move."""
    try:
        with open(os.path.join(FBX, "colliders_batch2.json")) as fh:
            game = {m["name"]: m["boxes"] for m in json.load(fh)["models"]}
    except OSError:
        print("[colliders] no colliders_batch2.json to compare with")
        return
    for n in names:
        mine, theirs = hp.COLLIDERS.get(n, []), game.get(n)
        if theirs is None:
            print(f"[colliders] {n}: not in the game's colliders_batch2.json (new)")
            continue
        worst = 0.0 if len(mine) == len(theirs) else 99.0
        for m, t in zip(mine, theirs):
            for x, y in zip(m["c"] + m["s"] + [m["yaw"]], t["c"] + t["s"] + [t["yaw"]]):
                worst = max(worst, abs(x - y))
        print(f"[colliders] {n}: {len(mine)} boxes, {'unchanged' if worst <= 0.005 else 'CHANGED'} (max diff {worst:.3f})")


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built = {}
    for name, make in BUILDERS:
        if ONLY and name not in ONLY:
            continue
        print("building", name)
        built[name] = make()
    for name, ob in built.items():
        print(f"[tris] {name}: {triangles(ob)}")
        fit_report(ob, hp.COLLIDERS.get(name, []))
    if HORROR:
        save_spots()
    for name, pts in LIGHTS.items():
        if name in built:
            print(f"[lights] {name}: " + ", ".join(f"({p.x:.2f}, {p.y:.2f}, {p.z:.2f})" for p in pts))
    hp.setup_look()
    flatten_ground(hp.ground(600.0))
    shots = os.environ.get("HP_SHOTS")   # optional: only these close-ups (name:label,...) for quick iteration

    if "norender" not in ARGS:
        for name, ob in built.items():
            for other in built.values():
                other.hide_render = other is not ob
            ob.location = (0, 0, 0)
            lo, hi = BOUNDS.get(name, (None, None))
            if lo is None:
                pts = [Vector(c) for c in ob.bound_box]
                lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
                hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            big = max(hi - lo) > 12
            jobs = [] if (shots and "main" not in shots.split(",")) else \
                [(f"{name}.png", frame_box(name, lo, hi, CAM_YAW.get(name, 38), 20 if big else 18, 40 if big else 50, 1.0))]
            for label, target, dist, yaw, pitch, lens in CLOSE.get(name, []):
                if shots and f"{name}:{label}" not in shots.split(","):
                    continue
                if isinstance(target, str):   # the plain model has no such detail: use the horror run's spot
                    target = SPOTS.get(name, {}).get(target) or saved_spots().get(name, {}).get(target)
                if target is None:
                    continue
                jobs.append((f"{name}_{label}.png", hp.camera(f"Cam_{name}_{label}", tuple(target), dist, yaw, pitch, lens)))
            for file, cam in jobs:
                d = (cam.location - Vector(ob.location)).length
                hp.set_fog(max(d * 1.6, 12.0), max(d * 8.0, 60.0), 0.7)
                hp.render(cam, os.path.join(OUT, file))
        for ob in built.values():
            ob.hide_render = True

        if ONLY is None and HORROR and not shots:
            try:
                lib = batch1_lib()
                extra = {}
                for key, make in (("drum_red", lambda: lib["drum"]("drum_red", "YardRed", seed=3)),
                                  ("drum_yellow", lambda: lib["drum"]("drum_yellow", "YardYellow", band="OilBlack", seed=4)),
                                  ("drum_lying", lambda: lib["drum"]("drum_lying", "Rust", seed=5, lying=True, rust=0.6)),
                                  ("drum_crushed", lambda: lib["drum"]("drum_crushed", "YardTeal", seed=6, crushed=True, rust=0.4)),
                                  ("supply_crate", lambda: lib["supply_crate"]("supply_crate")),
                                  ("lamp_post", lambda: lib["lamp_post"]("lamp_post"))):
                    extra[key] = make()
                    extra[key].hide_render = True
            except Exception as e:   # batch 1 is being edited elsewhere: dress the diorama without its props
                print("[diorama] batch 1 props skipped:", repr(e))
                extra = {}
            hp.set_fog(hp.LOOK["fog_start"], hp.LOOK["fog_end"], hp.LOOK["fog_max"])
            cam, lights = diorama(built, extra)
            if cam is not None:
                for l in lights:
                    l.hide_render = True
                hp.render(cam, os.path.join(OUT, "diorama_day.png"))
                for l in lights:
                    l.hide_render = False
                hp.set_mood(light=(0.95, 0.6, 0.46), shadow=(0.3, 0.27, 0.4), haze="#5A3227", sky_top="#3E2520",
                            fog=(4.0, 48.0, 0.97), sun_colour=(1.0, 0.4, 0.26), sun_energy=1.3, sun_elevation=5, world=0.5)
                hp.render(cam, os.path.join(OUT, "diorama_dusk.png"))
                close = hp.camera("Cam_DioramaClose", (4.6, 18.6, 1.2), 7.5, yaw=28, pitch=7, lens=32)   # the wreck's hatch
                hp.render(close, os.path.join(OUT, "diorama_dusk_close.png"))

    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        compare_colliders(list(built))   # against the boxes the game uses now, before they are rewritten
        for name, ob in built.items():
            ob.location = (0, 0, 0)
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
        hp.merge_colliders(os.path.join(FBX, "colliders_batch2.json"), list(built))
        print("exported", len(built), "models")

    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "dross_batch2.blend"))


main()
