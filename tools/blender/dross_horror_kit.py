"""
Dross horror kit (docs/art/HORROR-LAYER.md, with the dressing rules of docs/WORLD-BIBLE.md section 5): defaced Mr. Wick
posters (for the Wreck, plant Tier 2 and the quarry barricade only), caged tallow candles, grave markers, the
'DAYS WITHOUT AN INCIDENT' board, the Wreck's tally wall (the only tally marks in the game) and the traces of lost
crews. No handprints anywhere. Mr. Wick himself (statue, intact posters, EXIT sign, stickers) is in mr_wick.py.
  blender -b -P tools/blender/dross_horror_kit.py -- [only=name,name] [noao] [norender] [export]
Renders go to docs/art/renders/horror/kit/ (the .blend next to them). With 'export' (only when asked): FBX to
HazardPay/My project/Assets/_Project/Art/Models/Dross/ and the collision boxes to colliders_kit.json there (merged with Mr. Wick's).

Axes (as batch 1 and 2): Blender x right, y forward, z up; the game converts to Unity (x, z, y).
  * Every model's front faces -y (Unity -Z), like the game's sign plates.
  * Free-standing models: origin at the base centre, on the ground.
  * Wall-mounted models (wick_poster_defaced, wick_poster_torn, caged_candle, crayon_drawing, wreck_tally_wall): the back lies on the wall plane y = 0
    (the wall is behind, at +y) and the origin is the bottom centre of the back. Mount height is chosen in the game.
  * Ground decals (drag_marks, wax_pool_teeth [plant Tier 3 / the Ribcage only]): flat, their own heights above z = 0, bottoms a little below it.
    drag_marks runs along +y: the body was dragged towards +y (point +y at the plant door).
"""
import json
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402
import mr_wick as mw  # noqa: E402  (Mr. Wick: poster builder, lettering, scrawls)
import mr_wick_art as wa  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "kit")
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Dross")
FONTS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "UI", "Fonts")
PLATE_FONT = os.path.join("World", "SairaStencilOne-Regular.ttf")   # stamped plates (the game's paint font)

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS

# Horror layer colours (HORROR-LAYER.md section 1) and a few kit colours.
for _k, _v in {
    "Tallow": "#E9DFBE", "TallowAged": "#D6C48A", "TallowDirty": "#A89468", "Grease": "#7A6A48", "Soot": "#2A2420",
    "Tooth": "#E7E0CB", "ToothRoot": "#B9AE92", "Bone": "#D8CFB8",
    "Flame": "#FFD27A",
    "TallyCream": "#EDE3C6", "Fibreglass": "#8E8C7C", "Primer": "#D9D0BC", "EyeBlack": "#1E1C1B", "SocketDark": "#100C0B",
    "MouthDark": "#3B1A14", "Tongue": "#B45A44", "Cheek": "#E28A5E",
    "HatWhite": "#E0D8C8", "Paper": "#E2D6B8", "PaperOld": "#CDBE97", "PaperBack": "#B6AA8C",
    "DuctTape": "#8D8C84", "MaskTape": "#D6C795", "Marker": "#1E1C1B",
    "Leather": "#5C3F2C", "LeatherWorn": "#8A6446", "Lace": "#9C8B6A",
    "Scratch": "#3A302A", "ScratchPale": "#E0D6C0", "Scorch": "#5A3A28",
    "CrayonRed": "#B9412F", "CrayonBlue": "#3E6696", "CrayonGreen": "#5F8A3C", "CrayonYellow": "#E2B33C",
    "CrayonOrange": "#E07A35",
    "PhotoSky": "#B4BDB4", "PhotoGround": "#A09A78", "PhotoA": "#6E5A52", "PhotoB": "#946E60", "PhotoC": "#B08E66",
    "PhotoBorder": "#E4DDCB",
}.items():
    hp.PALETTE.setdefault(_k, _v)

if "audit0" in ARGS:   # debugging: the coplanar pairs found before resolve() nudges anything
    _build0 = Asset.build

    def _audit_first(self, *args, **kwargs):
        if self.audit(False):
            seen = set()
            for part, n, d in self.conflicts:
                if part in seen:
                    continue
                seen.add(part)
                p = self.parts[part]
                c = sum((v.co for v in p.data.vertices), Vector()) / max(1, len(p.data.vertices))
                print(f"[audit0] {self.name}: part{part} ({len(p.data.polygons)} faces, centre {tuple(round(x, 3) for x in c)})"
                      f" plane n={tuple(round(x, 2) for x in n)} d={d:.4f}")
        return _build0(self, *args, **kwargs)
    Asset.build = _audit_first

if "parts" in ARGS:   # debugging: the most expensive parts of each asset, before they are joined
    _build1 = Asset.build

    def _report_build(self, *args, **kwargs):
        rows = sorted(((sum(len(f.vertices) - 2 for f in p.data.polygons), i, p) for i, p in enumerate(self.parts)),
                      key=lambda r: -r[0])
        print(f"[parts] {self.name}: {len(rows)} parts, {sum(r[0] for r in rows)} tris")
        for t, i, p in rows[:16]:
            c = sum((v.co for v in p.data.vertices), Vector()) / max(1, len(p.data.vertices))
            print(f"    {t:5d}  part{i} at {tuple(round(x, 2) for x in c)}")
        return _build1(self, *args, **kwargs)
    Asset.build = _report_build

# (The glow-flag workaround that lived here is gone: hp.Asset.build keeps vertex alpha 0 / the glow slot itself.)

LAYER = 0.0021   # decal layers sit 2.1 mm apart: more than the audit's 2 mm plane tolerance, never coplanar

ORANGE = hp.mix("TallowOrange", "Dust", 0.2)   # sun-faded company orange


# =================================================================================================================
# Shape helpers (as in dross_batch2.py: everything goes through Asset._finish, so it is painted and audited)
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


def tube(a, path, radii, colour, sides=6, smooth=True, rust=0.0, tall=1.0):
    """A tapering round tube along a path (drips, arms, laces): rings kept square to the path."""
    path = [Vector(p) for p in path]
    rings, side = [], None
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)])
        t = t.normalized() if t.length > 1e-9 else Vector((0, 0, -1))
        if side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            s2 = side - t * side.dot(t)
            side = s2.normalized() if s2.length > 1e-6 else side
        up = side.cross(t)
        r = max(radii[i], 0.0015)
        rings.append([p + (side * math.cos(2 * math.pi * k / sides) + up * tall * math.sin(2 * math.pi * k / sides)) * r
                      for k in range(sides)])
    return loft(a, rings, colour, smooth=smooth, rust=rust)


def ellipsoid(a, p, size, colour, sides=8, rot=(0, 0, 0), rust=0.0):
    prof = [(0.0, -1.0), (0.72, -0.7), (1.0, 0.0), (0.72, 0.7), (0.0, 1.0)]
    ob = a.lathe(prof, colour=colour, sides=sides, rust=rust)
    ob.data.transform(hp.xform(p, rot, size))
    return ob


def revolve(a, profile, colour, loc=(0, 0, 0), rot=(0, 0, 0), sides=12, smooth=True, rust=0.0, wobble=None):
    """Spins a CLOSED (radius, z) outline around Z with no caps: a ring (a hole in the middle)."""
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
            l2 = (k + 1) % m
            bm.faces.new((rings[s][k], rings[t][k], rings[t][l2], rings[s][l2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return a._finish(bm, hp.xform(loc, rot), colour, None, 0, 1, rust, smooth, False, 40, 0)


def recolour(ob, colour, test):
    """Repaints the faces of a part where test(centre, normal) is true (keeps the glow flag)."""
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    for p in ob.data.polygons:
        if test(p.center, p.normal):
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def flakes(ob, colour, amount, scale=7.0, seed=0.0, test=None):
    """Paint flaking off in face-sized blocks (cel style: colour blocks, not noise)."""
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    off = Vector((seed * 13.1 + 3.0, seed * 7.7 + 1.0, seed * 3.3))
    for p in ob.data.polygons:
        if test is not None and not test(p.center, p.normal):
            continue
        if noise.noise(p.center * scale + off) > 1.0 - amount * 2.0:
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def group_transform(a, i0, M):
    for p in a.parts[i0:]:
        p.data.transform(M)


def bvh_of(parts):
    verts, polys = [], []
    for p in parts:
        o = len(verts)
        verts += [v.co.copy() for v in p.data.vertices]
        polys += [[o + i for i in f.vertices] for f in p.data.polygons]
    return BVHTree.FromPolygons(verts, polys)


# ---- 2D shapes ---------------------------------------------------------------------------------------------------

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
               for i in range(len(poly))) / 2


def ccw(poly):
    return list(poly) if area2(poly) >= 0 else list(reversed(poly))


def dedupe(poly, eps=1e-5):
    out = []
    for p in poly:
        if not out or (abs(p[0] - out[-1][0]) > eps or abs(p[1] - out[-1][1]) > eps):
            out.append(p)
    while len(out) > 1 and abs(out[0][0] - out[-1][0]) <= eps and abs(out[0][1] - out[-1][1]) <= eps:
        out.pop()
    return out


def ellipse(cx, cy, rx, ry, n=12, rot=0.0):
    c, s = math.cos(rot), math.sin(rot)
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        x, y = math.cos(t) * rx, math.sin(t) * ry
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    return pts


def rounded_rect(x0, y0, x1, y1, r, n=3):
    pts = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for i in range(n + 1):
            t = math.radians(a0 + 90 * i / n)
            pts.append((cx + math.cos(t) * r, cy + math.sin(t) * r))
    return pts


def ribbon_sides(pts, widths, taper=0.5):
    """Left and right edges of a ribbon along a 2D polyline (widths: one number or one per point)."""
    n = len(pts)
    P = [Vector(p) for p in pts]
    if not isinstance(widths, (list, tuple)):
        widths = [widths] * n
    left, right = [], []
    for i in range(n):
        if i == 0:
            d = P[1] - P[0]
        elif i == n - 1:
            d = P[-1] - P[-2]
        else:
            d1, d0 = P[i + 1] - P[i], P[i] - P[i - 1]
            d = (d1.normalized() if d1.length > 1e-9 else d1) + (d0.normalized() if d0.length > 1e-9 else d0)
        if d.length < 1e-9:
            d = Vector((1, 0))
        d.normalize()
        nrm = Vector((-d.y, d.x))
        hw = widths[i] / 2 * (taper if i in (0, n - 1) else 1.0)
        left.append(P[i] + nrm * hw)
        right.append(P[i] - nrm * hw)
    return left, right


def ribbon_quads(pts, widths, taper=0.5):
    """A 2D polyline -> quads (strokes, scratches, crayon lines)."""
    if len(pts) < 2:
        return []
    left, right = ribbon_sides(pts, widths, taper)
    return [[tuple(right[i]), tuple(right[i + 1]), tuple(left[i + 1]), tuple(left[i])] for i in range(len(pts) - 1)]


def ribbon_poly(pts, widths, taper=0.5):
    """A 2D polyline -> one outline polygon (arms, drag tracks)."""
    left, right = ribbon_sides(pts, widths, taper)
    return ccw([tuple(p) for p in right] + [tuple(p) for p in reversed(left)])


def offset_poly(poly, d):
    """Grows a polygon outwards by d (mitred, clamped): cartoon outlines."""
    poly = ccw(dedupe(poly))
    n = len(poly)
    out = []
    for i in range(n):
        p0, p1, p2 = Vector(poly[i - 1]), Vector(poly[i]), Vector(poly[(i + 1) % n])
        e0, e1 = (p1 - p0), (p2 - p1)
        if e0.length < 1e-9 or e1.length < 1e-9:
            continue
        e0.normalize()
        e1.normalize()
        n0, n1 = Vector((e0.y, -e0.x)), Vector((e1.y, -e1.x))
        b = n0 + n1
        b = b.normalized() if b.length > 1e-6 else n0
        out.append(tuple(p1 + b * (d / max(0.4, b.dot(n0)))))
    return out


def clip(poly, clipper):
    """Sutherland-Hodgman: poly clipped to a convex counter-clockwise clipper."""
    out = list(poly)
    for i in range(len(clipper)):
        a0, b0 = clipper[i], clipper[(i + 1) % len(clipper)]
        inp, out = out, []
        if not inp:
            break

        def inside(p):
            return (b0[0] - a0[0]) * (p[1] - a0[1]) - (b0[1] - a0[1]) * (p[0] - a0[0]) >= 0

        def cut(p, q):
            x1, y1, x2, y2 = p[0], p[1], q[0], q[1]
            x3, y3, x4, y4 = a0[0], a0[1], b0[0], b0[1]
            den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
            if abs(den) < 1e-12:
                return q
            t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
            return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))
        s = inp[-1]
        for e in inp:
            if inside(e):
                if not inside(s):
                    out.append(cut(s, e))
                out.append(e)
            elif inside(s):
                out.append(cut(s, e))
            s = e
    return dedupe(out)


def subdiv(poly, seg):
    out = []
    for i in range(len(poly)):
        p, q = Vector(poly[i]), Vector(poly[(i + 1) % len(poly)])
        k = max(1, int(math.ceil((q - p).length / seg)))
        for j in range(k):
            r = p.lerp(q, j / k)
            out.append((r.x, r.y))
    return out


# ---- placing 2D shapes on surfaces ---------------------------------------------------------------------------------

def flat(a, polys, origin, right, up, lift, colour, glow=False):
    """One-sided flat shapes (2D polygons) on the plane through origin spanned by right/up, 'lift' towards the
    viewer (the normal is right x up). All shapes in one part share one colour and one layer."""
    o, r, u = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    bm = bmesh.new()
    for poly in polys:
        poly = dedupe(poly)
        if len(poly) < 3 or abs(area2(poly)) < 1e-9:
            continue
        vs = [bm.verts.new(o + r * x + u * y + n * lift) for x, y in poly]
        try:
            f = bm.faces.new(vs)
        except ValueError:
            continue
        f.normal_update()
        if f.normal.dot(n) < 0:
            f.normal_flip()
    if not bm.faces:
        bm.free()
        return None
    return _mk(a, bm, colour, glow=glow)


def stick(a, bvh, centre, u, v, poly, lift, colour, seg=0.008, rings=3):
    """A 2D shape projected onto a curved surface (stickers, plates on a helmet): concentric rings of quads, so
    no long chord dips under the curve. 'lift' must be more than 2 mm (the audit's plane tolerance)."""
    c, u, v = Vector(centre), Vector(u), Vector(v)
    pts = subdiv(poly, seg)
    bm = bmesh.new()

    def proj(x, y):
        loc, nrm, _, _ = bvh.find_nearest(c + u * x + v * y)
        return loc + nrm * lift, nrm
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    cp, cn = proj(cx, cy)
    loops = []
    for k in range(rings, 0, -1):
        t = k / rings
        loops.append([bm.verts.new(proj(cx + (x - cx) * t, cy + (y - cy) * t)[0]) for x, y in pts])
    cv = bm.verts.new(cp)
    faces = []
    n = len(pts)
    for k in range(len(loops) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append(bm.faces.new((loops[k][i], loops[k][j], loops[k + 1][j], loops[k + 1][i])))
    for i in range(n):
        faces.append(bm.faces.new((cv, loops[-1][i], loops[-1][(i + 1) % n])))
    for f in faces:
        f.normal_update()
        if f.normal.dot(cn) < 0:
            f.normal_flip()
    return _mk(a, bm, colour)


_fonts = {}


def printed(a, s, font, cap, centre, right, up, lift, colour, max_w=None):
    """Printed or stamped lettering from the game's fonts: flat one-sided glyphs lying 'lift' off a surface."""
    if font not in _fonts:
        _fonts[font] = bpy.data.fonts.load(os.path.join(FONTS, font))
    cu = bpy.data.curves.new("_txt", 'FONT')
    cu.body = s
    cu.font = _fonts[font]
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
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(10), verts=bm.verts[:], edges=bm.edges[:])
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
    return _mk(a, bm, colour)


# ---- hand-scrawled lettering (rough strokes, never a font: HORROR-LAYER.md section 2) ----------------------------

GLYPHS = {
    'A': [[(0, 0), (0.3, 1), (0.6, 0)], [(0.13, 0.4), (0.47, 0.4)]],
    'C': [[(0.6, 0.82), (0.45, 1), (0.17, 1), (0, 0.75), (0, 0.25), (0.17, 0), (0.45, 0), (0.6, 0.18)]],
    'D': [[(0, 0), (0, 1), (0.3, 1), (0.55, 0.8), (0.6, 0.5), (0.55, 0.2), (0.3, 0), (0, 0)]],
    'E': [[(0.55, 1), (0, 1), (0, 0), (0.55, 0)], [(0, 0.52), (0.42, 0.52)]],
    'H': [[(0, 1), (0, 0)], [(0.55, 1), (0.55, 0)], [(0, 0.5), (0.55, 0.5)]],
    'I': [[(0.1, 1), (0.1, 0)]],
    'M': [[(0, 0), (0.02, 1), (0.35, 0.4), (0.68, 1), (0.7, 0)]],
    'N': [[(0, 0), (0, 1), (0.58, 0), (0.58, 1)]],
    'O': [[(0.3, 1), (0.07, 0.88), (0, 0.5), (0.07, 0.12), (0.3, 0), (0.53, 0.12), (0.6, 0.5), (0.53, 0.88), (0.3, 1)]],
    'R': [[(0, 0), (0, 1), (0.4, 1), (0.56, 0.88), (0.56, 0.64), (0.4, 0.52), (0, 0.52)], [(0.25, 0.52), (0.6, 0)]],
    'S': [[(0.56, 0.86), (0.42, 1), (0.14, 1), (0, 0.85), (0.04, 0.64), (0.3, 0.52), (0.54, 0.38), (0.58, 0.16),
           (0.42, 0), (0.14, 0), (0, 0.14)]],
    'T': [[(0, 1), (0.62, 1)], [(0.31, 1), (0.31, 0)]],
    'U': [[(0, 1), (0, 0.22), (0.14, 0), (0.44, 0), (0.58, 0.22), (0.58, 1)]],
    'W': [[(0, 1), (0.18, 0), (0.38, 0.62), (0.58, 0), (0.76, 1)]],
    'Y': [[(0, 1), (0.3, 0.52), (0.6, 1)], [(0.3, 0.52), (0.3, 0)]],
    "'": [[(0.08, 1), (0.03, 0.72)]],
    '!': [[(0.1, 1), (0.1, 0.32)], [(0.1, 0.1), (0.1, 0.0)]],
    '0': [[(0.25, 1), (0.04, 0.85), (0, 0.5), (0.04, 0.15), (0.25, 0), (0.46, 0.15), (0.5, 0.5), (0.46, 0.85), (0.25, 1)]],
    '1': [[(0.05, 0.8), (0.25, 1), (0.25, 0)]],
    '2': [[(0, 0.8), (0.14, 1), (0.42, 1), (0.56, 0.82), (0.5, 0.56), (0, 0), (0.58, 0)]],
    '3': [[(0, 0.88), (0.18, 1), (0.42, 1), (0.56, 0.85), (0.5, 0.62), (0.26, 0.52), (0.52, 0.42), (0.58, 0.18),
           (0.42, 0), (0.14, 0), (0, 0.12)]],
    '4': [[(0.42, 0), (0.42, 1), (0, 0.32), (0.58, 0.32)]],
    '5': [[(0.56, 1), (0.06, 1), (0.02, 0.56), (0.32, 0.62), (0.56, 0.44), (0.56, 0.14), (0.32, 0), (0, 0.1)]],
    '6': [[(0.48, 1), (0.16, 0.72), (0, 0.36), (0.06, 0.08), (0.3, 0), (0.54, 0.1), (0.58, 0.32), (0.42, 0.5),
           (0.18, 0.5), (0.02, 0.34)]],
    '7': [[(0, 1), (0.58, 1), (0.2, 0)]],
}


def scrawl(text, centre, cap, rng, angle=0.0, slant=0.12, jitter=0.05, width=0.13, spacing=0.3, drips=0,
           drip_len=(0.4, 1.2), size_jitter=0.1):
    """Hand-written capitals as rough strokes: quads in 2D, centred on 'centre', rotated by angle (radians).
    drips > 0 adds paint runs below some letters (spray or brush paint)."""
    strokes = []
    x = 0.0
    for ch in text:
        if ch == ' ':
            x += 0.5 * cap
            continue
        g = GLYPHS[ch]
        gw = max(px for s in g for px, _ in s)
        dy = rng.uniform(-0.07, 0.07) * cap
        sc = rng.uniform(1 - size_jitter, 1 + size_jitter)
        for s in g:
            pts = []
            for px, py in s:
                X = x + px * cap * sc + py * cap * slant + rng.uniform(-jitter, jitter) * cap
                Y = py * cap * sc + dy + rng.uniform(-jitter, jitter) * cap
                pts.append((X, Y))
            strokes.append(pts)
        x += (gw + spacing) * cap
    total = x - spacing * cap
    ca, sa = math.cos(angle), math.sin(angle)

    def T(px, py):
        px, py = px - total / 2, py - cap / 2
        return (centre[0] + px * ca - py * sa, centre[1] + px * sa + py * ca)
    quads = []
    lows = []
    for pts in strokes:
        P = [T(px, py) for px, py in pts]
        quads += ribbon_quads(P, width * cap * rng.uniform(0.85, 1.15), taper=0.55)
        lo = min(P, key=lambda p: p[1])
        lows.append(lo)
    for lo in rng.sample(lows, min(drips, len(lows))):
        L = rng.uniform(*drip_len) * cap
        w = width * cap * rng.uniform(0.35, 0.6)
        quads += ribbon_quads([lo, (lo[0] + rng.uniform(-0.01, 0.01) * cap, lo[1] - L * 0.6), (lo[0], lo[1] - L)],
                              [w, w * 0.8, w * 1.3], taper=1.0)
    return quads


def tally_quads(origin, count, h, rng, w=0.01, gap=None, group_gap=None, lean=0.08):
    """Days counted in groups of five: four strokes and one across."""
    gap = gap or h * 0.24
    group_gap = group_gap or h * 0.5
    x, y = origin
    quads = []
    while count > 0:
        k = min(5, count)
        for j in range(min(k, 4)):
            x0 = x + j * gap + rng.uniform(-0.12, 0.12) * gap
            quads += ribbon_quads([(x0 + rng.uniform(-0.04, 0.04) * h, y + rng.uniform(-0.06, 0.04) * h),
                                   (x0 + lean * h + rng.uniform(-0.04, 0.04) * h, y + h + rng.uniform(-0.04, 0.06) * h)],
                                  w * rng.uniform(0.8, 1.2), taper=0.6)
        if k == 5:
            quads += ribbon_quads([(x - gap * 0.6, y + h * rng.uniform(0.15, 0.3)),
                                   (x + gap * 3.6, y + h * rng.uniform(0.65, 0.85))], w, taper=0.6)
        x += 3 * gap + group_gap
        count -= k
    return quads


def scribble(cx, cy, rx, ry, turns, rng, per=9):
    pts = []
    for i in range(int(turns * per)):
        t = 2 * math.pi * i / per + rng.uniform(-0.25, 0.25)
        k = rng.uniform(0.55, 1.15)
        pts.append((cx + math.cos(t) * rx * k, cy + math.sin(t) * ry * k))
    return pts


# ---- tallow: drips, pools, candles, teeth -------------------------------------------------------------------------

def drip(a, start, length, r, colour, bvh=None, wander=0.008, sides=None, bead=1.3, stick_out=0.55):
    """A tallow drip running down from 'start': tapers, then ends in a bead. With a BVH it hugs that surface."""
    rng = a.rng
    s = Vector(start)
    side = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0))
    side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
    ts = [0.0, 0.35, 0.72, 0.92, 1.0]
    fs = [0.85, 1.0, 0.75, bead, 0.5]
    if sides is None:
        sides = 4 if r < 0.008 else 5
    pts, radii = [], []
    for t, f in zip(ts, fs):
        p = s + Vector((0, 0, -length * t)) + side * wander * math.sin(t * math.pi * 1.3)
        rr = r * f
        if bvh is not None:
            loc, nrm, _, _ = bvh.find_nearest(p)
            if loc is not None:
                p = loc + nrm * rr * stick_out
        if pts and (p - pts[-1]).length < 0.002:
            p = pts[-1] + Vector((0, 0, -0.003))
        pts.append(p)
        radii.append(rr)
    return tube(a, pts, radii, colour, sides=sides)


def wax_blob(a, cx, cy, rx, ry, h, colour, base=0.0, z0=-0.02, sides=14, rough=0.16, rot=0.0):
    """A pool of hardened tallow: an irregular puddle with a rounded edge and a low dome (never flat on the ground)."""
    rng = a.rng
    w = [1 + rng.uniform(-rough, rough) for _ in range(sides)]
    w = [(w[i - 1] + 2 * w[i] + w[(i + 1) % sides]) / 4 for i in range(sides)]
    prof = [(1.0, base + z0), (1.0, base + h * 0.5), (0.86, base + h * 0.9), (0.48, base + h)]
    cr, sr = math.cos(rot), math.sin(rot)
    bm = bmesh.new()
    rings = []
    for k, z in prof:
        ring = []
        for i in range(sides):
            t = 2 * math.pi * i / sides
            x, y = math.cos(t) * rx * k * w[i], math.sin(t) * ry * k * w[i]
            ring.append(bm.verts.new((cx + x * cr - y * sr, cy + x * sr + y * cr, z)))
        rings.append(ring)
    top = bm.verts.new((cx, cy, base + h * 1.04))
    for k in range(len(rings) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
    bm.faces.new(list(reversed(rings[0])))
    for i in range(sides):
        bm.faces.new((rings[-1][i], rings[-1][(i + 1) % sides], top))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _mk(a, bm, colour)
    recolour(ob, hp.mix(colour, "TallowDirty", 0.6), lambda c, n: n.z < 0.55)
    return ob


def candle(a, base, r, h, colour="TallowAged", lit=False, tilt=(0, 0, 0), drips=2, sides=8, flame=1.0):
    """A company tallow candle: lumpy melted rim, sooty crater, wick, side drips; lit = a glowing flame."""
    rng = a.rng
    i0 = len(a.parts)
    crater = min(0.012, h * 0.18)
    prof = [(0.0, 0.0), (r, 0.0), (r * 1.02, h * 0.5), (r, h - 0.004), (r * 0.86, h), (r * 0.45, h - crater * 0.6),
            (0.0, h - crater)]

    def lumpy(bm, _):
        for v in bm.verts:
            if v.co.z > h - 0.0065 and math.hypot(v.co.x, v.co.y) > r * 0.7:
                v.co.z -= rng.uniform(0, min(0.016, h * 0.22))   # a melted, uneven rim
    body = a.lathe(prof, colour=colour, sides=sides, squash=lumpy)
    recolour(body, hp.mix(colour, "Soot", 0.6), lambda c, n: c.z > h - crater - 0.003 and math.hypot(c.x, c.y) < r * 0.62)
    a.cyl(0.0022, 0.016, (0, 0, h - crater - 0.002), colour="OilBlack", sides=4, bevel=0.0)
    if lit:
        k = flame * max(0.75, min(1.3, r / 0.04))
        a.lathe([(0, 0), (0.007 * k, 0.004 * k), (0.0105 * k, 0.014 * k), (0.009 * k, 0.028 * k), (0.005 * k, 0.043 * k),
                 (0, 0.058 * k)], loc=(0, 0, h - crater + 0.009), colour="Flame", sides=7, glow=True)
    th0 = rng.uniform(0, 2 * math.pi)
    for i in range(drips):
        th = th0 + 2 * math.pi * i / max(1, drips) + rng.uniform(-0.4, 0.4)   # spread round: never on top of each other
        L = rng.uniform(0.35, 0.8) * h
        rr = rng.uniform(0.005, 0.008) * max(1.0, r / 0.04)
        pts, radii = [], []
        for t, f in zip((0.0, 0.3, 0.62, 0.86, 1.0), (0.9, 1.0, 0.85, 1.35, 0.55)):
            R = r * 1.0 + rr * f * 0.45
            pts.append((math.cos(th) * R, math.sin(th) * R, h - 0.004 - L * t))
            radii.append(rr * f)
        tube(a, pts, radii, hp.mix(colour, "Tallow", 0.35), sides=5)
    M = Matrix.Translation(Vector(base)) @ Euler(tuple(math.radians(t) for t in tilt), 'XYZ').to_matrix().to_4x4()
    group_transform(a, i0, M)


def stubs(a, cx, cy, n, rng, spread=0.12, lit=1, pool=True, base=0.0, heights=(0.03, 0.12)):
    """A little cluster of burnt-down candles in a puddle of their own wax."""
    if pool:
        wax_blob(a, cx, cy, spread * 1.5, spread * 1.25, 0.016, "TallowAged", base=base, z0=-0.012, sides=12,
                 rot=rng.uniform(0, 3))
    placed = []
    for i in range(n):
        for _ in range(20):
            ang, d = rng.uniform(0, 2 * math.pi), rng.uniform(0, spread)
            p = (cx + math.cos(ang) * d, cy + math.sin(ang) * d)
            r = rng.uniform(0.026, 0.042)
            if all(math.hypot(p[0] - q[0], p[1] - q[1]) > r + rq + 0.012 for q, rq in placed):
                break
        placed.append((p, r))
        h = rng.uniform(*heights)
        c = rng.choice(("TallowAged", hp.mix("TallowAged", "Tallow", 0.5), hp.mix("TallowAged", "TallowOrange", 0.12),
                        hp.mix("TallowAged", "TallowDirty", 0.4)))
        candle(a, (p[0], p[1], base + 0.004), r, h, colour=c, lit=i < lit, tilt=(rng.uniform(-6, 6), rng.uniform(-6, 6), 0),
               drips=1 + (i % 2), sides=7)


def tooth(a, p, size, rot=(0, 0, 0), molar=False):
    """A small human tooth (crown up), set into wax: they read as seeds at 5 m and as teeth at 1 m."""
    if molar:
        prof = [(0.0, 0.0), (0.22, 0.06), (0.32, 0.45), (0.48, 0.56), (0.5, 0.86), (0.38, 1.0), (0.0, 0.95)]
    else:
        prof = [(0.0, 0.0), (0.16, 0.1), (0.27, 0.5), (0.33, 0.78), (0.24, 0.98), (0.0, 1.0)]
    prof = [(r * size, z * size) for r, z in prof]

    def flatten(bm, _):
        for v in bm.verts:
            if not molar:
                v.co.y *= 0.62
            elif v.co.z > size * 0.9 and math.hypot(v.co.x, v.co.y) > size * 0.2:   # four-ish cusps
                ang = math.atan2(v.co.y, v.co.x)
                v.co.z += size * 0.09 * math.cos(ang * 3)
    ob = a.lathe(prof, colour="Tooth", sides=6 if molar else 5, squash=flatten)
    recolour(ob, "ToothRoot", lambda c, n: c.z < size * 0.5)
    ob.data.transform(hp.xform(p, rot))
    return ob


def phalanx(a, p0, p1, r, colour="Bone"):
    p0, p1 = Vector(p0), Vector(p1)
    return tube(a, [p0, p0.lerp(p1, 0.2), p0.lerp(p1, 0.55), p1.lerp(p0, 0.15), p1], [r * 1.25, r * 0.95, r * 0.8, r * 1.1, r * 0.9],
                colour, sides=5)


# =================================================================================================================
# 1-2. Mr. Wick (the company mascot), defaced. Defaced posters belong only where people were desperate
# (WORLD-BIBLE 5.6): the Wreck, plant Tier 2 and the Rust Quarry barricade. The artwork, the print style and the
# layout grid come from mr_wick.py / mr_wick_art.py; the intact posters, the ramp statue, the EXIT sign and the
# stickers are rendered there (docs/art/renders/mrwick/).
# =================================================================================================================

def poster_a(name, seed=63):
    """'SAFETY IS A FAMILY VALUE' (Mr. Wick in his hard hat) in its frame: eyes gouged out to the paper, 'IT HEARS
    YOU' daubed across his body, below the slogan and clear of every line of print."""
    return mw.poster(name, pose="thumbsup", hat=True, lines=["SAFETY IS A", "FAMILY VALUE"],
                     sub="HARD HATS ON IN ALL WORK ZONES", defaced=True, seed=seed)


def poster_b(name, seed=65):
    """'SMILE! YOU'RE ON SHIFT': a torn paper poster pasted on the wall. Mr. Wick's eyes burnt through, 'DON'T RUN'
    painted in the empty column under the slogan (never over print)."""
    a = Asset(name, seed)
    rng = a.rng
    ink = wa.PRINT
    W, H = 1.2, 0.9
    rect = [(-W / 2, 0), (W / 2, 0), (W / 2, H), (-W / 2, H)]
    tear = ((0.6, 0.24), (0.37, 0.0))          # bottom-right corner torn off along this line
    fold = ((-0.44, 0.9), (-0.6, 0.73))        # top-left corner peeled away along this fold

    def half(poly, p0, p1, inset=0.0):
        d = Vector((p1[0] - p0[0], p1[1] - p0[1])).normalized()
        nrm = Vector((-d.y, d.x)) * inset
        q0, q1 = (p0[0] + nrm.x, p0[1] + nrm.y), (p1[0] + nrm.x, p1[1] + nrm.y)
        big = [q0, q1, (q1[0] + d.x * 5 - d.y * 5, q1[1] + d.y * 5 + d.x * 5),
               (q0[0] - d.x * 5 - d.y * 5, q0[1] - d.y * 5 + d.x * 5)]
        return clip(poly, ccw(big))
    paper = half(half(rect, tear[1], tear[0]), fold[0], fold[1])
    safe = half(half([(-0.585, 0.015), (0.585, 0.015), (0.585, 0.885), (-0.585, 0.885)], tear[1], tear[0], 0.02),
                fold[0], fold[1], 0.015)
    edge = []
    for x, z in subdiv(paper, 0.035):          # ragged paper edge
        jx = rng.uniform(-0.007, 0.007) if abs(abs(x) - W / 2) > 0.001 else rng.uniform(-0.008, 0.0)
        jz = rng.uniform(-0.007, 0.007) if 0.001 < z < H - 0.001 else (rng.uniform(0.0, 0.008) if z < 0.001 else rng.uniform(-0.008, 0.0))
        edge.append((x + (jx if abs(abs(x) - W / 2) <= 0.001 else rng.uniform(-0.004, 0.004)), z + jz))
    slab(a, [(x, -0.001, z) for x, z in ccw(edge)], 0.002, ink["paper"])
    yp = -0.002
    O, R, U = (0, yp, 0), (1, 0, 0), (0, 0, 1)
    f0, f1 = Vector((fold[0][0], 0, fold[0][1])), Vector((fold[1][0], 0, fold[1][1]))
    corner = Vector((-0.6, 0, 0.9))
    Rm = Matrix.Translation(f0) @ Matrix.Rotation(math.radians(-125), 4, (f1 - f0).normalized()) @ Matrix.Translation(-f0)
    slab(a, [Rm @ p + Vector((0, -0.002, 0)) for p in (f0, f1, corner + Vector((0.012, 0, -0.01)))], 0.002, "PaperBack")

    del mw.LAYOUT[:]
    # Layer 1: a mustard sun behind him and the navy band (both clipped to the paper that is left).
    art = wa.figure("thumbsup")
    bx0, by0, bx1, by1 = art.bounds()
    s = min(0.66 / (by1 - by0), 0.5 / (bx1 - bx0))
    at = (-0.27 - (bx0 + bx1) / 2 * s, 0.17 - by0 * s)
    eyes = [Vector((at[0] + x * s, at[1] + y * s)) for x, y in art.marks["eyes"]]
    sun = (eyes[0] + eyes[1]) / 2
    flat(a, [clip(ccw(ellipse(sun.x, sun.y, 0.3, 0.3, 32)), safe)], O, R, U, LAYER, hp.mix(ink["paper"], ink["core"], 0.55))
    flat(a, [clip([(-0.6, 0.035), (0.6, 0.035), (0.6, 0.15), (-0.6, 0.15)], safe)], O, R, U, LAYER, ink["key"])
    top = mw.put_art(a, art, ink, O, at, s, 2, misregister=(0.012, -0.009))
    mw.LAYOUT.append(("figure", at[0] + bx0 * s, at[1] + by0 * s, at[0] + bx1 * s, at[1] + by1 * s))
    # The slogan in the right-hand column; the band's line in paper on navy, left of the tear.
    mw.text_box(a, ["MR. WICK SAYS:"], mw.PAPER, (0.06, 0.765, 0.5, 0.805), O, R, U, LAYER * 2, ink["key"], label="says")
    mw.text_box(a, ["SMILE!"], mw.STENCIL, (0.06, 0.58, 0.52, 0.75), O, R, U, LAYER * 2, ink["flame"], label="smile")
    mw.text_box(a, ["YOU'RE ON SHIFT"], mw.STENCIL, (-0.52, 0.065, 0.26, 0.12), O, R, U, LAYER * 2, ink["paper"], label="shift")
    # The eyes burnt through: scorched rings, holes onto the dark wall (above all the print).
    lt = 2 + top
    rings_, holes = [], []
    er = art.marks["eye_r"]
    for e in eyes:
        hole = [(e.x + math.cos(t) * er[0] * s * k, e.y + math.sin(t) * er[1] * s * k)
                for t, k in ((2 * math.pi * i / 14, rng.uniform(1.0, 1.3)) for i in range(14))]
        holes.append(hole)
        outer = [(e.x + (x - e.x) * 1.45 + rng.uniform(-0.005, 0.005), e.y + (z - e.y) * 1.35 + rng.uniform(-0.005, 0.005))
                 for x, z in hole]
        for i in range(len(hole)):
            j = (i + 1) % len(hole)
            rings_.append([hole[i], hole[j], outer[j], outer[i]])
    flat(a, rings_, O, R, U, LAYER * lt, "Scorch")
    flat(a, holes, O, R, U, LAYER * (lt + 1), "SocketDark")
    q, bnd = mw.scrawl("DON'T RUN", (0.29, 0.4), 0.07, rng, angle=math.radians(-7), width=0.15, drips=2, drip_len=(0.2, 0.5))
    flat(a, q, O, R, U, LAYER * (lt + 1), "Soot")
    mw.LAYOUT.append(("scrawl", *bnd))
    print(f"[layout] {name}: {mw.overlaps(mw.LAYOUT) or 'OK, no text overlaps'}")
    return a.build(ao=False)



# =================================================================================================================
# 3. Caged company candles
# =================================================================================================================

def candle_cage(a, lit=True):
    """A fat tallow candle in a little steel cage with a T&S plate; tray bottom at z = 0, centred on the z axis."""
    rng = a.rng
    a.lathe([(0, 0), (0.08, 0), (0.091, 0.012), (0.093, 0.028), (0.084, 0.028), (0.077, 0.016), (0, 0.016)],
            colour="Gunmetal", sides=10, smooth=False, rust=0.4)
    wax_blob(a, 0.0, 0.0, 0.074, 0.074, 0.012, "TallowAged", base=0.016, z0=-0.007, sides=10, rough=0.06)
    candle(a, (0, 0, 0.012), 0.05, 0.15, colour="TallowAged", lit=lit, drips=3, sides=9, flame=1.15)
    for k in range(6):
        t = 2 * math.pi * (k + 0.5) / 6
        a.beam((math.cos(t) * 0.086, math.sin(t) * 0.086, 0.02), (math.cos(t) * 0.083, math.sin(t) * 0.083, 0.272), 0.009,
               colour="Gunmetal", kind='pipe', sides=5, rust=0.4)
    revolve(a, [(0.077, 0.266), (0.09, 0.266), (0.09, 0.278), (0.077, 0.278)], "Gunmetal", sides=10, smooth=False, rust=0.4)
    cap = a.lathe([(0, 0.272), (0.097, 0.272), (0.097, 0.281), (0.062, 0.31), (0.022, 0.326), (0, 0.326)],
                  colour="Gunmetal", sides=10, smooth=False, rust=0.4)
    recolour(cap, "Soot", lambda c, n: n.z < -0.5)
    revolve(a, [(0.012, -0.004), (0.02, -0.004), (0.02, 0.004), (0.012, 0.004)], "Gunmetal", loc=(0, 0, 0.342),
            rot=(90, 0, 0), sides=6, smooth=False)
    # The T&S plate on the tray front.
    a.box((0.07, 0.005, 0.03), (0, -0.0945, 0.016), colour=ORANGE, bevel=0.0)
    printed(a, "T&S", PLATE_FONT, 0.015, (0, -0.097, 0.016), (1, 0, 0), (0, 0, 1), LAYER, "CompanyWhite", max_w=0.05)
    # Wax spilled over the tray lip and hanging under it.
    for ang, L in ((35, 0.045), (160, 0.03), (250, 0.06), (300, 0.025)):
        t = math.radians(ang)
        ellipsoid(a, (math.cos(t) * 0.087, math.sin(t) * 0.087, 0.027), (0.02, 0.02, 0.008), "TallowAged", sides=6,
                  rot=(0, 0, ang))
        tt = t + rng.uniform(-0.1, 0.1)
        drip(a, (math.cos(tt) * 0.094, math.sin(tt) * 0.094, 0.022), L, 0.0065, "TallowAged", wander=0.002)


def caged_candle(name, seed=67):
    a = Asset(name, seed)
    a.box((0.1, 0.012, 0.24), (0, -0.006, 0.0), colour="Gunmetal", origin='bottom', bevel=0.004, rust=0.4)
    for z in (0.03, 0.21):
        a.cyl(0.008, 0.006, (0, -0.014, z), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    a.box((0.03, 0.19, 0.012), (0, -0.107, 0.06), colour="Gunmetal", bevel=0.003, rust=0.4)
    a.beam((0, -0.014, 0.2), (0, -0.12, 0.068), 0.012, colour="Gunmetal", bevel=0.0, rust=0.4)
    i0 = len(a.parts)
    candle_cage(a, lit=True)
    group_transform(a, i0, Matrix.Translation((0, -0.17, 0.066)))
    drip(a, (0.0, -0.06, 0.054), 0.05, 0.005, "TallowAged", wander=0.002)
    a.streaks((-0.02, -0.0125, 0.02), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.04, 1, length=(0.05, 0.12))
    return a.build(ao=AO, ao_distance=0.2)


def candle_post(name, seed=69):
    a = Asset(name, seed)
    rng = a.rng
    top = Vector((0.012, 0.004, 1.2))
    a.beam((0, 0, -0.15), top + Vector((0, 0, 0.01)), 0.018, colour="Rust", kind='pipe', sides=6, rust=0.6)
    i0 = len(a.parts)
    candle_cage(a, lit=True)
    group_transform(a, i0, Matrix.Translation(top))
    bar = bvh_of([a.parts[0]])
    for ang, L in ((-80, 0.4), (60, 0.62)):
        t = math.radians(ang)
        drip(a, top + Vector((math.cos(t) * 0.012, math.sin(t) * 0.012, -0.01)), L, 0.006, "TallowAged", bvh=bar,
             stick_out=0.8)
    # A strip of survey tape tied under the cage.
    p = Vector((0, 0, 0)).lerp(top, 1.08 / top.z)
    a.cyl(0.014, 0.025, tuple(p), colour=ORANGE, sides=6, bevel=0.0, origin='center')
    for dx, dz, L in ((0.01, 0.0, 0.16), (-0.01, -0.005, 0.11)):
        slab(a, [p + Vector((dx, -0.012, dz)), p + Vector((dx + 0.035, -0.014, dz)),
                 p + Vector((dx + 0.03 + L * 0.2, -0.02, dz - L)), p + Vector((dx + L * 0.2, -0.018, dz - L))],
             0.002, ORANGE)
    # Its own wax at the foot, and stones packed round the stake.
    wax_blob(a, 0.0, 0.0, 0.16, 0.13, 0.018, "TallowAged", z0=-0.015, sides=12, rot=0.7)
    for ang, s in ((20, 0.13), (140, 0.11), (250, 0.12)):
        t = math.radians(ang)
        a.rock((s, s * 0.9, s * 0.6), (math.cos(t) * 0.1, math.sin(t) * 0.1, 0), (0, 0, ang), colour="Dust",
               top="DustShadow", rough=0.2, sink=0.3)
    a.collider((0, 0, 0.75), (0.24, 0.24, 1.5))
    return a.build(ao=AO, ao_distance=0.3)


def candle_stubs(name, seed=71):
    a = Asset(name, seed)
    rng = a.rng
    wax_blob(a, 0.0, 0.0, 0.26, 0.21, 0.022, "TallowAged", z0=-0.015, sides=14, rot=0.3)
    wax_blob(a, 0.17, 0.09, 0.12, 0.09, 0.016, "Tallow", z0=-0.018, sides=10, rot=1.1)
    stubs(a, 0.0, 0.0, 6, rng, spread=0.15, lit=2, pool=False, base=0.02, heights=(0.025, 0.11))
    return a.build(ao=AO, ao_distance=0.2)


# =================================================================================================================
# 4. Grave marker: a contractor's hard hat on a rebar stake, a strip of tape with the crew number
# =================================================================================================================

HAT = [(0.163, 0.0), (0.164, 0.025), (0.156, 0.06), (0.136, 0.1), (0.1, 0.135), (0.05, 0.158), (0.0, 0.165)]


def merge_parts(a, i0, colour):
    """Joins a.parts[i0:] into one part of one colour (decal pieces of one print layer)."""
    if len(a.parts) - i0 < 2:
        return
    bm = bmesh.new()
    for p in a.parts[i0:]:
        bm.from_mesh(p.data)
    for p in a.parts[i0:]:
        me = p.data
        bpy.data.objects.remove(p)
        bpy.data.meshes.remove(me)
    del a.parts[i0:]
    _mk(a, bm, colour)


def hard_hat(a, rng):
    """The crew's white hard hat (as crew_contractor.py), hollow, cracked, with a worn Mr. Wick sticker.
    Built with its rim centre at the origin, the peak towards -y."""
    i0 = len(a.parts)

    def stretch(bm, _):
        for v in bm.verts:
            v.co.y *= 1.1
    inner = [(0.0, 0.132), (0.07, 0.122), (0.118, 0.09), (0.143, 0.04), (0.149, 0.004)]
    shell = a.lathe(inner + [(0.163, 0.0)] + HAT[1:], colour="HatWhite", sides=12, squash=stretch)
    recolour(shell, "Soot", lambda c, n: (n.x * c.x + n.y * c.y < -0.001 and c.z < 0.134) or n.z < -0.6)
    revolve(a, [(0.156, -0.004), (0.172, -0.004), (0.172, 0.018), (0.156, 0.018)], "HatWhite", sides=12, smooth=False)
    for p in a.parts[-1:]:
        for v in p.data.vertices:
            v.co.y *= 1.1
    outer, inner2 = [], []
    for k in range(7):
        t = math.radians(-72 + 144 * k / 6)
        outer.append((math.sin(t) * 0.168, -math.cos(t) * (0.181 + 0.06 * math.cos(t) ** 2)))
        inner2.append((math.sin(t) * 0.14, -math.cos(t) * 0.15))
    slab(a, [(px, py, 0.008 + (py + 0.1) * 0.18) for px, py in outer + list(reversed(inner2))], 0.014, "HatWhite")
    prof = HAT[2:]
    path = [(0, -(r * 1.1 + 0.004), z + 0.006) for r, z in prof]
    path += [(0, r * 1.1 + 0.004, z + 0.006) for r, z in reversed(prof[:-1])]
    tube(a, path, [0.017] * len(path), "HatWhite", sides=5)
    hat_bvh = bvh_of([shell])
    # The crack: a dark split from the crown down the right side.
    crack = []
    for k in range(7):
        t = k / 6
        q = Vector((0.03 + 0.14 * t + rng.uniform(-0.012, 0.012), -0.04 + 0.03 * math.sin(k * 2.1), 0.17 - 0.15 * t))
        loc, nrm, _, _ = hat_bvh.find_nearest(q)
        crack.append(loc + nrm * 0.0005)
    tube(a, crack, [0.0035, 0.004, 0.0035, 0.003, 0.0032, 0.0028, 0.002], "SocketDark", sides=4)
    # Company plate on the left side; a Mr. Wick sticker on the right, worn but intact (it was someone's own hat).
    stick(a, hat_bvh, (-0.15, 0.0, 0.06), (0, 1, 0), (0, 0, 1), [(-0.03, -0.022), (0.03, -0.022), (0.03, 0.022), (-0.03, 0.022)],
          0.0026, ORANGE, seg=0.015, rings=2)
    stick(a, hat_bvh, (-0.15, 0.0, 0.06), (0, 1, 0), (0, 0, 1), [(-0.018, -0.005), (0.018, -0.005), (0.018, 0.005), (-0.018, 0.005)],
          0.005, "CompanyWhite", seg=0.02, rings=1)
    sc, su, sv = (0.12, -0.07, 0.09), (0.5, 0.86, 0), (0, 0, 1)
    # (mw.stick casts along the sticker's normal, so it can't fold over the shell's curve)
    mw.stick(a, hat_bvh, sc, su, sv, ellipse(0, 0, 0.027, 0.027, 20), 0.0026, wa.COLOUR["paper"], seg=0.006, rings=4)
    mw.stick(a, hat_bvh, sc, su, sv, ellipse(0, 0, 0.0245, 0.0245, 20), 0.0026 + 0.0024, wa.COLOUR["badge"], seg=0.006, rings=4)
    art = wa.figure("wave", head=True)
    art.items = [it for it in art.items if it[1] != "shade"]      # too small for print dots
    bx0, by0, bx1, by1 = art.bounds()
    s_ = min(0.036 / (by1 - by0), 0.034 / (bx1 - bx0))
    at = (-(bx0 + bx1) / 2 * s_, -(by0 + by1) / 2 * s_)
    for layer, colour, polys in art.layers(wa.COLOUR, at=at, scale=s_):
        j0 = len(a.parts)
        for poly in polys:
            mw.stick(a, hat_bvh, sc, su, sv, poly, 0.0026 + 0.0024 * (layer + 2), colour, seg=0.004, rings=2)
        merge_parts(a, j0, colour)          # one sheet per print layer and colour
    return a.parts[i0:]


def helmet_marker(name, seed=73):
    a = Asset(name, seed)
    rng = a.rng
    top = Vector((0.03, 0.015, 1.3))
    a.beam((0, 0, -0.15), top, 0.018, colour="Rust", kind='pipe', sides=6, rust=0.6)
    # A crossbar of bent rebar wired on: it reads as a grave from across the yard.
    cz = 1.0
    pc = Vector((0, 0, 0)).lerp(top, cz / top.z)
    a.beam(pc + Vector((-0.26, -0.02, 0.012)), pc + Vector((0.24, -0.02, -0.018)), 0.02, colour="Rust", kind='pipe',
           sides=6, rust=0.6)
    for k in range(3):   # binding wire round the joint
        a.cyl(0.014, 0.004, tuple(pc + Vector((0.0, -0.01, -0.012 + k * 0.011))), rot=(0, 0, 0), colour="Gunmetal",
              sides=6, bevel=0.0, origin='center')
    i0 = len(a.parts)
    hard_hat(a, rng)
    M = Matrix.Translation(top) @ Euler((math.radians(-15), math.radians(14), math.radians(-14)), 'XYZ').to_matrix().to_4x4() \
        @ Matrix.Translation((0, 0, -0.128))
    group_transform(a, i0, M)
    # Duct tape round the stake, folded into a flag with the crew number in marker.
    p = Vector((0, 0, 0)).lerp(top, 0.8 / top.z)
    a.cyl(0.0145, 0.05, tuple(p), colour="DuctTape", sides=6, bevel=0.0, origin='center')
    f0 = p + Vector((0.012, -0.004, 0.022))
    corners = [f0, f0 + Vector((0.15, -0.01, -0.012)), f0 + Vector((0.148, -0.012, -0.058)), f0 + Vector((0.0, 0.0, -0.046))]
    slab(a, corners, 0.002, "DuctTape")
    right = (corners[1] - corners[0]).normalized()
    up = (corners[0] - corners[3]).normalized()
    nrm = right.cross(up)
    cen = (corners[0] + corners[1] + corners[2] + corners[3]) / 4 + nrm * 0.001
    flat(a, scrawl("07", (0.0, 0.0), 0.03, rng, width=0.17, jitter=0.03), cen, right, up, LAYER, "Marker")
    # Stones heaped round the foot, its own puddle of wax, three candle stubs (one still lit).
    for ang, s in ((30, 0.2), (150, 0.17), (260, 0.15), (330, 0.11)):
        t = math.radians(ang)
        a.rock((s, s * 0.85, s * 0.6), (math.cos(t) * 0.13, math.sin(t) * 0.13, 0), (0, 0, ang * 2), colour="Dust",
               top="DustShadow", rough=0.22, sink=0.3)
    stubs(a, 0.0, -0.27, 3, rng, spread=0.08, lit=1, pool=True, heights=(0.04, 0.1))
    a.collider((0, 0, 0.73), (0.36, 0.36, 1.46))
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# 5. A single work boot, left standing (toe towards -y)
# =================================================================================================================

def lost_boot(name, seed=75):
    a = Asset(name, seed)
    rng = a.rng
    outline = [(0.0, -0.165), (0.038, -0.157), (0.053, -0.125), (0.056, -0.07), (0.049, -0.01), (0.046, 0.05), (0.049, 0.1),
               (0.04, 0.135), (0.0, 0.148), (-0.04, 0.135), (-0.048, 0.1), (-0.044, 0.05), (-0.046, -0.01), (-0.052, -0.07),
               (-0.051, -0.125), (-0.036, -0.157)]
    a.prism(outline, 0.028, colour="OilBlack", bevel=0.005, centered=False)
    a.prism([(x * 1.015, y * 1.01) for x, y in outline], 0.008, loc=(0, 0, 0.026), colour=hp.shade("Leather", 0.7),
            bevel=0.0, centered=False)

    def dome(y):
        return 0.058 + 0.045 * min(1.0, max(0.0, (y + 0.16) / 0.15))
    yc = -0.01
    rings = []
    for t, s in ((0.0, 0.985), (0.5, 0.97), (0.85, 0.82), (1.0, 0.42)):
        rings.append([(x * s, (y - yc) * s + yc, 0.034 + dome(y) * t) for x, y in outline])
    foot = loft(a, rings, "Leather", smooth=True)
    recolour(foot, "LeatherWorn", lambda c, n: c.y < -0.11 and n.z > 0.1)
    flakes(foot, "LeatherWorn", 0.12, scale=40, seed=3)

    def ell(z, rx, ry, cy, n=12):
        return [(math.sin(2 * math.pi * i / n) * rx, cy - math.cos(2 * math.pi * i / n) * ry, z) for i in range(n)]
    shaft = loft(a, [ell(0.06, 0.05, 0.07, 0.07), ell(0.15, 0.048, 0.066, 0.074), ell(0.236, 0.051, 0.068, 0.08),
                     ell(0.238, 0.042, 0.058, 0.08), ell(0.2, 0.039, 0.054, 0.08)], "Leather", smooth=True)
    recolour(shaft, "SocketDark", lambda c, n: math.hypot(c.x / 0.05, (c.y - 0.08) / 0.068) < 0.9 and c.z > 0.195)
    flakes(shaft, "LeatherWorn", 0.1, scale=40, seed=4, test=lambda c, n: c.z < 0.23)
    a.box((0.02, 0.012, 0.035), (0, 0.155, 0.235), colour=hp.shade("Leather", 0.7), bevel=0.003)   # pull tab
    # The tongue flopped forward over the instep.
    tongue = [(0.0, 0.02, 0.2), (0.003, 0.0, 0.226), (0.008, -0.022, 0.222), (0.013, -0.04, 0.198), (0.016, -0.05, 0.172)]
    tube(a, tongue, [0.02, 0.022, 0.023, 0.021, 0.017], "LeatherWorn", sides=6, tall=0.25)
    # Eyelets up the front, laces crossed at the bottom only, both ends trailing on the ground.
    eyes = {}
    for side in (-1, 1):
        for k, z in enumerate((0.1, 0.135, 0.17, 0.205)):
            ang = math.radians(side * 38)
            ry = 0.066 + (0.068 - 0.066) * (z - 0.15) / 0.086
            p = Vector((math.sin(ang) * 0.05, 0.074 + (z - 0.15) * 0.07 - math.cos(ang) * ry, z))
            a.box((0.009, 0.009, 0.009), tuple(p), rot=(0, 0, side * 38), colour="Steel", bevel=0.0)
            eyes[(side, k)] = p + Vector((0, -0.004, 0))
    lace = "Lace"
    tube(a, [eyes[(-1, 0)], (0, -0.012, 0.12), eyes[(1, 1)]], [0.003] * 3, lace, sides=4)
    tube(a, [eyes[(1, 0)], (0, -0.015, 0.114), eyes[(-1, 1)]], [0.003] * 3, lace, sides=4)
    def bezier(p0, p1, p2, p3, n=7):
        p0, p1, p2, p3 = (Vector(p) for p in (p0, p1, p2, p3))
        return [p0 * (1 - t) ** 3 + p1 * 3 * t * (1 - t) ** 2 + p2 * 3 * t * t * (1 - t) + p3 * t ** 3
                for t in (i / (n - 1) for i in range(n))]
    # Both loose ends slump over the side and lie curled in the dust.
    e = eyes[(1, 1)]
    end = bezier(e, e + Vector((0.035, -0.01, 0.01)), Vector((e.x + 0.075, e.y - 0.02, 0.06)), Vector((e.x + 0.08, e.y - 0.03, 0.004)))
    end += [Vector((e.x + 0.1, e.y - 0.06, 0.0035)), Vector((e.x + 0.13, e.y - 0.05, 0.0035)), Vector((e.x + 0.14, e.y - 0.02, 0.0035))]
    tube(a, end, [0.0028] * len(end), lace, sides=4)
    e = eyes[(-1, 1)]
    end = bezier(e, e + Vector((-0.03, -0.02, 0.01)), Vector((e.x - 0.07, e.y - 0.04, 0.05)), Vector((e.x - 0.075, e.y - 0.07, 0.004)))
    end += [Vector((e.x - 0.06, e.y - 0.11, 0.0035)), Vector((e.x - 0.025, e.y - 0.125, 0.0035))]
    tube(a, end, [0.0028] * len(end), lace, sides=4)

    a.collider((0.0, -0.005, 0.12), (0.12, 0.33, 0.24))
    return a.build(ao=AO, ao_distance=0.12)


# =================================================================================================================
# 6. The 'DAYS WITHOUT AN INCIDENT' board (the counter reset to 0), and the Wreck's tally wall
# =================================================================================================================

def panel(a, x0, x1, z0, z1, y_back, thick, nx, nz, colour, rust):
    """A sheet with a subdivided front (so rust and wear land in patches), back at y_back, front towards -y."""
    bm = bmesh.new()
    yf = y_back - thick
    grid = [[bm.verts.new((x0 + (x1 - x0) * i / nx, yf, z0 + (z1 - z0) * j / nz)) for j in range(nz + 1)]
            for i in range(nx + 1)]
    for i in range(nx):
        for j in range(nz):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    border = [grid[i][0] for i in range(nx)] + [grid[nx][j] for j in range(nz)] + \
             [grid[i][nz] for i in range(nx, 0, -1)] + [grid[0][j] for j in range(nz, 0, -1)]
    back = [bm.verts.new((v.co.x, y_back, v.co.z)) for v in border]
    bm.faces.new(list(reversed(back)))
    for k in range(len(border)):
        l2 = (k + 1) % len(border)
        bm.faces.new((border[k], back[k], back[l2], border[l2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, rust=rust)


def incident_board(name, seed=77):
    """An old company 'DAYS WITHOUT AN INCIDENT' sign bolted to a post. The counter has been reset: a fresh brush of
    white paint over the old number and a '0' painted on top. (No tally marks: those are only in the Wreck.)"""
    a = Asset(name, seed)
    rng = a.rng
    a.box((0.06, 0.06, 2.05), (0, 0.03, -0.15), colour="Gunmetal", origin='bottom', bevel=0.008, rust=0.55)
    a.box((0.07, 0.07, 0.012), (0, 0.03, 1.906), colour="Gunmetal", bevel=0.004, rust=0.4)
    paint = hp.mix("CompanyWhite", "Dust", 0.3)
    panel(a, -0.45, 0.45, 0.62, 1.78, 0.0, 0.01, 11, 14, paint, 0.42)
    yf = -0.01
    O, R, U = (0, yf, 0), (1, 0, 0), (0, 0, 1)
    for z in (0.69, 1.55):
        a.cyl(0.011, 0.008, (0, yf - 0.003, z), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    del mw.LAYOUT[:]
    # The printed header across the top.
    flat(a, [[(-0.43, 1.6), (0.43, 1.6), (0.43, 1.76), (-0.43, 1.76)]], O, R, U, LAYER, ORANGE)
    mw.text_box(a, ["DAYS WITHOUT", "AN INCIDENT"], mw.STENCIL, (-0.38, 1.62, 0.38, 1.74), O, R, U, LAYER * 2, "CompanyWhite",
                lead=0.2, label="header")
    # The counter: the old number, a quick brush of fresh white over it, and the new count painted on top.
    flat(a, [[(-0.26, 1.0), (0.26, 1.0), (0.26, 1.52), (-0.26, 1.52)]], O, R, U, LAYER, "CompanyWhite")
    mw.text_box(a, ["112"], mw.STENCIL, (-0.22, 1.08, 0.22, 1.44), O, R, U, LAYER * 2, hp.mix("OxideDark", "CompanyWhite", 0.25),
                label="old")
    patch = []   # one quick coat of fresh white: ragged brushed edges, the old digits peeking out at the sides
    for k in range(40):
        t = 2 * math.pi * k / 40
        c, s_ = math.cos(t), math.sin(t)
        rx, rz = 0.2 * (1 + 0.06 * math.sin(7 * t)), 0.2 * (1 + 0.05 * math.sin(5 * t + 1))
        k_ = 1.0 / max(abs(c) ** 6 + abs(s_) ** 6, 1e-6) ** (1 / 6)   # a rounded square, like a roller's sweep
        patch.append((c * rx * k_ + rng.uniform(-0.006, 0.006), 1.26 + s_ * rz * k_ + rng.uniform(-0.006, 0.006)))
    flat(a, [ccw(patch)], O, R, U, LAYER * 3, hp.mix("CompanyWhite", "#FFFFFF", 0.35))
    flat(a, scrawl("0", (0.0, 1.26), 0.3, rng, width=0.15, jitter=0.03, drips=1, drip_len=(0.15, 0.3)), O, R, U, LAYER * 4,
         "YardRed")
    # Below: the company's word on it, with the founding-era Mr. Wick (this sign is that old).
    art = wa.figure("idle", version="v1")
    bx0, by0, bx1, by1 = art.bounds()
    s = 0.27 / (by1 - by0)
    at = (-0.33 - (bx0 + bx1) / 2 * s, 0.67 - by0 * s)
    mw.put_art(a, art, wa.VINTAGE, O, at, s, 1)
    mw.LAYOUT.append(("figure", at[0] + bx0 * s, at[1] + by0 * s, at[0] + bx1 * s, at[1] + by1 * s))
    mw.text_box(a, ["MR. WICK SAYS:"], mw.PAPER, (-0.18, 0.86, 0.42, 0.9), O, R, U, LAYER, "OxideDark", label="says")
    mw.text_box(a, ["EVERY DAY", "COUNTS!"], mw.STENCIL, (-0.18, 0.69, 0.42, 0.84), O, R, U, LAYER, ORANGE, lead=0.2,
                label="slogan")
    print(f"[layout] {name}: {mw.overlaps(mw.LAYOUT) or 'OK, no text overlaps'}")
    lean = Matrix.Rotation(math.radians(-2.5), 4, 'X')
    for p in a.parts:
        p.data.transform(lean)
    a.collider((0, 0.0, 0.95), (0.92, 0.16, 1.9))
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# 6b. The Wreck: the only tally marks in the game (WORLD-BIBLE 4.5)
# =================================================================================================================

def wreck_tally_wall(name, seed=89):
    """Inside the Prudence (Crew 6's wreck): one hull panel with the days scratched through its paint. 23 marks:
    four groups of five and three more; the last group was never finished. Wall piece: back on y = 0, front -y,
    standing on z = 0."""
    a = Asset(name, seed)
    rng = a.rng
    W, H = 1.3, 1.7
    hull = hp.mix("YardTeal", "Steel", 0.5)
    panel(a, -W / 2 + 0.06, W / 2 - 0.06, 0.0, H, 0.0, 0.01, 12, 16, hull, 0.3)
    yf = -0.01
    for sx in (-1, 1):   # frame ribs either side and their rivets
        a.box((0.12, 0.08, H), (sx * (W / 2 - 0.06), -0.03, H / 2), colour=hp.shade(hull, 0.85), bevel=0.012, rust=0.35)
        for k in range(9):
            a.cyl(0.009, 0.008, (sx * (W / 2 - 0.06), -0.073, 0.12 + k * 0.18), rot=(90, 0, 0), colour=hp.shade(hull, 0.75),
                  sides=6, bevel=0.0, origin='center')
    a.box((W - 0.24, 0.05, 0.08), (0, -0.025 - 0.01, 0.2), colour=hp.shade(hull, 0.88), bevel=0.01, rust=0.3)
    O, R, U = (0, yf, 0), (1, 0, 0), (0, 0, 1)
    # Scratched through the paint to bright metal, at eye height for someone sitting on a bedroll.
    marks = tally_quads((-0.36, 0.92), 23, 0.13, random.Random(seed), w=0.008, gap=0.033, group_gap=0.07, lean=0.06)
    flat(a, marks, O, R, U, LAYER * 2, hp.mix("Steel", "CompanyWhite", 0.45))
    # each groove's darker shoulder of torn paint, a layer below (the same strokes, wider)
    halo = tally_quads((-0.36, 0.92), 23, 0.13, random.Random(seed), w=0.014, gap=0.033, group_gap=0.07, lean=0.06)
    flat(a, halo, O, R, U, LAYER, hp.shade(hull, 0.62))
    a.collider((0, -0.04, H / 2), (W, 0.1, H))
    return a.build(ao=AO, ao_distance=0.3)



# =================================================================================================================
# 7. Hardened tallow pool with teeth and finger bones set in it
# =================================================================================================================

def wax_pool_teeth(name, seed=79):
    """Hardened tallow with teeth, finger bones and a ring set in it. Plant Tier 3 and the Ribcage ONLY (WORLD-BIBLE
    5.5): teeth stay rare enough to shock."""
    a = Asset(name, seed)
    rng = a.rng
    blobs = [wax_blob(a, 0.0, 0.0, 0.62, 0.42, 0.06, "TallowAged", z0=-0.02, sides=16, rot=0.2),
             wax_blob(a, 0.48, 0.24, 0.3, 0.22, 0.045, "TallowAged", z0=-0.025, sides=12, rot=0.9),
             wax_blob(a, -0.44, -0.24, 0.28, 0.2, 0.04, "TallowDirty", z0=-0.03, sides=12, rot=2.1)]
    for b in blobs:
        flakes(b, "Grease", 0.12, scale=5.0, seed=rng.uniform(0, 9), test=lambda c, n: n.z > 0.5)
    for p, s in (((0.2, 0.1, 0.055), (0.09, 0.07, 0.022)), ((-0.25, 0.12, 0.05), (0.07, 0.06, 0.018)),
                 ((0.4, 0.3, 0.04), (0.06, 0.05, 0.016))):
        ellipsoid(a, p, s, "Tallow", sides=7)
    pool = bvh_of(blobs)

    def surface(x, y):
        loc, _, _, _ = pool.ray_cast(Vector((x, y, 1.0)), Vector((0, 0, -1)))
        return loc.z if loc is not None else 0.05
    for i, (x, y) in enumerate(((-0.12, -0.08), (0.05, -0.2), (0.32, -0.05), (-0.3, 0.05), (0.12, 0.22), (0.55, 0.2),
                                (-0.5, -0.3), (0.02, 0.05))):
        z = surface(x, y)
        s = rng.uniform(0.022, 0.028)
        tooth(a, (x, y, z - s * 0.35), s, rot=(rng.uniform(-50, 50), rng.uniform(-50, 50), rng.uniform(0, 360)), molar=i % 3 == 0)
    # Part of a row of teeth still in order, as they came out of a jaw: this is what reads as teeth from 1 m.
    for k in range(6):
        t = -0.9 + 1.8 * k / 5
        x, y = 0.22 + math.sin(t) * 0.045, -0.2 + (1 - math.cos(t)) * 0.04
        z = surface(x, y)
        tooth(a, (x, y, z - 0.008), 0.024 if 1 <= k <= 4 else 0.026, rot=(math.degrees(t) * 0.3, -12, math.degrees(-t)),
              molar=k in (0, 5))
    # A finger lying in the wax (three small bones in a row), one more bone loose.
    x, y = -0.05, 0.16
    d = Vector((math.cos(0.5), math.sin(0.5), 0))
    p = Vector((x, y, 0))
    for L, r in ((0.042, 0.0075), (0.028, 0.0065), (0.02, 0.0058)):
        q = p + d * L
        za, zb = surface(p.x, p.y) - 0.002, surface(q.x, q.y) - 0.002
        phalanx(a, (p.x, p.y, za), (q.x, q.y, zb), r)
        p = q + d * 0.004
        d = Vector((math.cos(0.5 + 0.35), math.sin(0.5 + 0.35), 0)) if L > 0.04 else Vector((math.cos(1.1), math.sin(1.1), 0))
    z = surface(0.3, -0.22)
    phalanx(a, (0.3, -0.22, z - 0.002), (0.335, -0.2, z - 0.003), 0.007)
    # A wedding ring and a screw.
    z = surface(-0.2, -0.18)
    revolve(a, [(0.008, -0.0022), (0.0105, -0.0022), (0.0105, 0.0022), (0.008, 0.0022)], "Steel", loc=(-0.2, -0.18, z + 0.002),
            rot=(70, 0, 30), sides=10, smooth=True)
    z = surface(0.42, 0.05)
    a.cyl(0.003, 0.03, (0.42, 0.05, z - 0.01), rot=(0, 70, 20), colour="Steel", sides=5, bevel=0.0, origin='center')
    a.cyl(0.006, 0.003, (0.405, 0.045, z + 0.002), rot=(0, 70, 20), colour="Steel", sides=6, bevel=0.0, origin='center')
    return a.build(ao=AO, ao_distance=0.2)


# =================================================================================================================
# 8. Drag marks: greasy heel tracks, a smear and claw scratches, leading towards +y
# =================================================================================================================

def drag_marks(name, seed=83):
    a = Asset(name, seed)
    rng = a.rng
    layer = [0]

    def track(x0, x1, y0, y1, w0, w1, top, colour, wob=0.02, n=18):
        pts, widths = [], []
        for i in range(n + 1):
            t = i / n
            pts.append((x0 + (x1 - x0) * t + math.sin(t * 5.0 + x0 * 30) * wob + rng.uniform(-0.004, 0.004),
                        y0 + (y1 - y0) * t))
            widths.append((w0 + (w1 - w0) * t) * rng.uniform(0.75, 1.2))
        zb = -0.01 - 0.0025 * layer[0]      # every strip's hidden bottom on its own plane too
        layer[0] += 1
        a.prism(ribbon_poly(pts, widths, taper=0.3), top - zb, loc=(0, 0, zb), colour=colour, bevel=0.0, centered=False)
    smear = hp.mix("Grease", "Dust", 0.3)
    track(0.0, 0.02, -1.55, -0.25, 0.22, 0.34, 0.004, smear, wob=0.05)
    track(0.03, 0.0, 0.35, 1.7, 0.3, 0.16, 0.004, smear, wob=0.05)
    heel = hp.mix("Grease", "Soot", 0.55)
    for x, segs in ((-0.13, ((-2.0, -0.95), (-0.75, 0.45), (0.6, 1.98))), (0.13, ((-1.85, -0.25), (-0.05, 1.15), (1.35, 2.0)))):
        for y0, y1 in segs:
            track(x, x + rng.uniform(-0.03, 0.03), y0, y1, rng.uniform(0.05, 0.09), rng.uniform(0.07, 0.12), 0.007, heel)
    # Fingernails dragged through the dust where it started.
    pale = hp.mix("Dust", "Tallow", 0.5)
    for k, (x0, y0, L) in enumerate([(-0.06 + j * 0.032, -2.0, 0.75) for j in range(4)] +
                                    [(0.05 + j * 0.03, 0.42, 0.45) for j in range(4)]):
        j = k % 4
        pts = [(x0 + math.sin(t * 2.0) * 0.01 + t * 0.03 * (j - 1.5) / 1.5, y0 + t * L) for t in (0, 0.25, 0.5, 0.75, 1.0)]
        zb = -0.01 - 0.0025 * layer[0]
        layer[0] += 1
        a.prism(ribbon_poly(pts, [0.004, 0.007, 0.007, 0.006, 0.003], taper=0.6), 0.011 - zb, loc=(0, 0, zb), colour=pale,
                bevel=0.0, centered=False)
    # Flecks of tallow along the way.
    for _ in range(9):
        x, y = rng.uniform(-0.2, 0.2), rng.uniform(-1.8, 1.9)
        ellipsoid(a, (x, y, 0.004), (rng.uniform(0.008, 0.016), rng.uniform(0.008, 0.016), 0.006), "TallowAged", sides=6)
    return a.build(ao=AO, ao_distance=0.15)


# =================================================================================================================
# 9. A photo pinned under a stone; a child's crayon drawing
# =================================================================================================================

def photo_stone(name, seed=85):
    a = Asset(name, seed)
    rng = a.rng
    i0 = len(a.parts)
    W, H = 0.15, 0.115
    slab(a, [(-W / 2, -H / 2, 0.0015), (W / 2, -H / 2, 0.0015), (W / 2, H / 2, 0.0015), (-W / 2, H / 2, 0.0015)], 0.003, "PhotoBorder")
    O = (0, 0, 0.003)
    x0, x1, y0, y1 = -W / 2 + 0.008, W / 2 - 0.008, -H / 2 + 0.024, H / 2 - 0.008
    hz = y0 + (y1 - y0) * 0.38
    flat(a, [[(x0, hz), (x1, hz), (x1, y1), (x0, y1)]], O, (1, 0, 0), (0, 1, 0), LAYER, "PhotoSky")
    flat(a, [[(x0, y0), (x1, y0), (x1, hz), (x0, hz)]], O, (1, 0, 0), (0, 1, 0), LAYER, "PhotoGround")
    figs = ((-0.035, 0.07, "PhotoA"), (-0.008, 0.064, "PhotoB"), (0.02, 0.04, "PhotoC"))
    for fx, fh, c in figs:
        base = y0 + 0.012
        body = [(fx - fh * 0.2, base), (fx + fh * 0.2, base), (fx + fh * 0.15, base + fh * 0.72), (fx - fh * 0.15, base + fh * 0.72)]
        head = ellipse(fx, base + fh * 0.85, fh * 0.12, fh * 0.13, 10)
        flat(a, [body, head], O, (1, 0, 0), (0, 1, 0), LAYER * 2, c)
    # Faded and creased: a pale band across it.
    flat(a, [[(x0, -0.004), (x1 - 0.03, 0.009), (x1 - 0.03, 0.0115), (x0, -0.0015)]], O, (1, 0, 0), (0, 1, 0), LAYER * 3,
         hp.mix("PhotoBorder", "PhotoSky", 0.3))
    group_transform(a, i0, Matrix.Translation((-0.06, -0.06, 0.012)) @ Matrix.Rotation(math.radians(-20), 4, 'Z')
                    @ Matrix.Rotation(math.radians(-6), 4, 'X'))
    a.rock((0.2, 0.16, 0.09), (0.04, 0.03, 0), (0, 0, 25), colour=hp.mix("Concrete", "Steel", 0.4), top="Concrete",
           rough=0.22, detail=2, sink=0.15)
    for p, s in (((0.14, -0.05, 0), 0.05), ((-0.1, 0.08, 0), 0.04), ((0.07, 0.13, 0), 0.035)):
        a.rock((s, s * 0.8, s * 0.6), p, (0, 0, rng.uniform(0, 90)), colour="Dust", top="DustShadow", rough=0.25, sink=0.3)
    candle(a, (0.13, 0.04, 0.0), 0.022, 0.035, colour="TallowDirty", lit=False, drips=1, sides=7)
    return a.build(ao=AO, ao_distance=0.1)


def crayon_drawing(name, seed=87):
    """'COME HOME DADDY': a child's crayon drawing taped inside a locker (back on y = 0, front -y)."""
    a = Asset(name, seed)
    rng = a.rng
    W, H = 0.297, 0.21
    fold0, fold1 = (W / 2, 0.04), (W / 2 - 0.038, 0.0)
    paper = [(-W / 2, 0), (fold1[0], 0), (fold0[0], fold0[1]), (W / 2, H), (-W / 2, H)]
    slab(a, [(x, -0.001, z) for x, z in paper], 0.002, "Paper")
    f0, f1 = Vector((fold0[0], 0, fold0[1])), Vector((fold1[0], 0, fold1[1]))
    R = Matrix.Translation(f0) @ Matrix.Rotation(math.radians(-150), 4, (f1 - f0).normalized()) @ Matrix.Translation(-f0)
    slab(a, [R @ p + Vector((0, -0.002, 0)) for p in (f0, f1, Vector((W / 2 - 0.002, 0, 0.002)))], 0.002, "Paper")
    O = (0, -0.002, 0)

    def line(pts, w=0.003):
        q = []
        for i in range(2):   # crayon goes over its line twice, a little off
            P = [(x + rng.uniform(-0.0012, 0.0012), z + rng.uniform(-0.0012, 0.0012)) for x, z in pts]
            q += ribbon_quads(P, w * rng.uniform(0.8, 1.1), taper=0.7)
        return q

    def circle(cx, cz, r, n=12):
        return [(cx + math.cos(2 * math.pi * i / n) * r, cz + math.sin(2 * math.pi * i / n) * r) for i in range(n + 1)]
    col = {c: [] for c in ("CrayonYellow", "CrayonBlue", "CrayonRed", "CrayonGreen", "CrayonOrange")}
    # Sun, top left.
    col["CrayonYellow"] += line(circle(-0.118, 0.178, 0.014))
    for k in range(8):
        t = 2 * math.pi * k / 8
        col["CrayonYellow"] += line([(-0.118 + math.cos(t) * 0.02, 0.178 + math.sin(t) * 0.02),
                                     (-0.118 + math.cos(t) * 0.03, 0.178 + math.sin(t) * 0.03)], 0.0025)
    # The ship, top right, flying home: blue outline, orange colouring-in, a red exhaust.
    ship = [(0.06, 0.145), (0.12, 0.145), (0.138, 0.16), (0.12, 0.178), (0.07, 0.178), (0.06, 0.168), (0.06, 0.145)]
    col["CrayonBlue"] += line(ship) + line(circle(0.112, 0.162, 0.006, 8), 0.0022)
    for k in range(5):
        x = 0.066 + k * 0.007
        col["CrayonOrange"] += line([(x, 0.15), (x + 0.004, 0.172)], 0.0035)
    for dz in (-0.006, 0.0, 0.006):
        col["CrayonRed"] += line([(0.054, 0.161 + dz), (0.038, 0.161 + dz * 1.6)], 0.0025)
    # The ground.
    col["CrayonGreen"] += line([(-0.14 + 0.28 * i / 10, 0.028 + math.sin(i * 1.7) * 0.003) for i in range(11)], 0.004)
    # Dad (blue, in his yellow hard hat), Mum (red), the kid (green), holding hands.
    def person(cx, h, colour, dress=False):
        head = 0.0115 * h / 0.09
        hy = 0.034 + h - head
        col[colour] += line(circle(cx, hy, head, 10))
        neck, hip = hy - head, 0.034 + h * 0.38
        if dress:
            col[colour] += line([(cx, neck), (cx - h * 0.16, hip - 0.004), (cx + h * 0.16, hip - 0.004), (cx, neck)])
        else:
            col[colour] += line([(cx, neck), (cx, hip)])
        col[colour] += line([(cx - h * 0.1, 0.034), (cx, hip), (cx + h * 0.1, 0.034)])
        return hy, neck
    hy, neck = person(-0.075, 0.09, "CrayonBlue")
    col["CrayonYellow"] += line([(-0.091, hy + 0.012), (-0.088, hy + 0.019), (-0.075, hy + 0.024), (-0.062, hy + 0.019),
                                 (-0.059, hy + 0.012), (-0.093, hy + 0.012)])
    col["CrayonBlue"] += line([(-0.075, neck - 0.01), (-0.092, neck - 0.03)]) + line([(-0.075, neck - 0.01), (-0.054, neck - 0.024)])
    _, neck = person(-0.03, 0.082, "CrayonRed", dress=True)
    col["CrayonRed"] += line([(-0.03, neck - 0.01), (-0.049, neck - 0.022)]) + line([(-0.03, neck - 0.01), (-0.011, neck - 0.026)])
    _, neck = person(0.008, 0.056, "CrayonGreen")
    col["CrayonGreen"] += line([(0.008, neck - 0.008), (-0.006, neck - 0.018)]) + line([(0.008, neck - 0.008), (0.022, neck - 0.016)])
    # A heart, and the words.
    heart = [(0.04, 0.085), (0.03, 0.097), (0.031, 0.106), (0.036, 0.108), (0.04, 0.102), (0.044, 0.108), (0.049, 0.106),
             (0.05, 0.097), (0.04, 0.085)]
    col["CrayonRed"] += line(heart)
    col["CrayonRed"] += scrawl("COME HOME", (-0.012, 0.188), 0.017, rng, slant=0.0, jitter=0.06, width=0.17, spacing=0.35,
                               size_jitter=0.18)
    col["CrayonRed"] += scrawl("DADDY", (0.004, 0.142), 0.021, rng, slant=0.0, jitter=0.06, width=0.16, spacing=0.35,
                               size_jitter=0.2, angle=math.radians(4))
    for c, q in col.items():
        flat(a, q, O, (1, 0, 0), (0, 0, 1), LAYER, c)
    # Masking tape at the top corners.
    for sx in (-1, 1):
        cx, cz = sx * (W / 2 - 0.006), H - 0.006
        d = Vector((sx * 0.7, 0.7)).normalized()
        n2 = Vector((-d.y, d.x))
        pts = [Vector((cx, cz)) + d * u + n2 * v for u, v in ((-0.03, -0.01), (0.03, -0.01), (0.03, 0.01), (-0.03, 0.01))]
        slab(a, [(p.x, -0.002 - LAYER * 2 - 0.0006, p.y) for p in pts], 0.0012, "MaskTape")
    return a.build(ao=False)


# =================================================================================================================
# Main: build, check, render, export
# =================================================================================================================

BUILDERS = [
    ("wick_poster_defaced", lambda: poster_a("wick_poster_defaced")),
    ("wick_poster_torn", lambda: poster_b("wick_poster_torn")),
    ("caged_candle", lambda: caged_candle("caged_candle")),
    ("candle_post", lambda: candle_post("candle_post")),
    ("candle_stubs", lambda: candle_stubs("candle_stubs")),
    ("helmet_marker", lambda: helmet_marker("helmet_marker")),
    ("lost_boot", lambda: lost_boot("lost_boot")),
    ("incident_board", lambda: incident_board("incident_board")),
    ("wreck_tally_wall", lambda: wreck_tally_wall("wreck_tally_wall")),
    ("wax_pool_teeth", lambda: wax_pool_teeth("wax_pool_teeth")),
    ("drag_marks", lambda: drag_marks("drag_marks")),
    ("photo_stone", lambda: photo_stone("photo_stone")),
    ("crayon_drawing", lambda: crayon_drawing("crayon_drawing")),
]

WALL = {"wick_poster_defaced": 1.0, "wick_poster_torn": 1.0, "caged_candle": 1.7, "crayon_drawing": 1.25,
        "wreck_tally_wall": 0.0}   # mount heights
FLAT = ("wick_poster_defaced", "wick_poster_torn")   # flat prints: rendered without preview ink lines (one per halftone dot)
CAM = {   # yaw, pitch, lens, margin per close-up (yaw 0 = straight at the -y front)
    "wick_poster_defaced": (12, 3, 50, 0.95), "wick_poster_torn": (-16, 4, 50, 0.95), "wreck_tally_wall": (14, 4, 45, 1.0),
    "caged_candle": (38, 8, 60, 1.1), "candle_post": (30, 12, 50, 1.0), "candle_stubs": (25, 32, 60, 1.0),
    "helmet_marker": (28, 10, 50, 1.0), "lost_boot": (40, 22, 60, 1.0), "incident_board": (16, 6, 50, 0.95),
    "wax_pool_teeth": (20, 38, 45, 0.95), "drag_marks": (8, 30, 35, 1.0), "photo_stone": (15, 42, 60, 1.0),
    "crayon_drawing": (10, 2, 60, 0.95),
}


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def fit_report(ob, boxes, tol=0.06):
    if not boxes:
        print(f"[fit] {ob.name}: no collider")
        return
    worst, at = 0.0, None
    for v in ob.data.vertices:
        p = v.co
        best = 1e9
        for b in boxes:
            c, s = Vector(b["c"]), Vector(b["s"]) / 2
            d = p - c
            best = min(best, math.sqrt(max(0.0, abs(d.x) - s.x) ** 2 + max(0.0, abs(d.y) - s.y) ** 2 + max(0.0, d.z - s.z) ** 2))
        if best > worst:
            worst, at = best, p.copy()
    print(f"[fit] {ob.name}: worst {worst:.2f} m outside its boxes at {tuple(round(c, 2) for c in at)}")


def backdrop(kind, z):
    """A wall (or a locker door) behind a wall-mounted model, for its render only."""
    a = Asset("_backdrop_" + kind, 5)
    if kind == "locker":
        a.box((0.62, 0.3, 2.0), (0, 0.15, 0), colour="YardTeal", origin='bottom', bevel=0.01, rust=0.15)
        for k in range(6):
            a.box((0.3, 0.004, 0.018), (0, -0.002, 1.75 + k * 0.035), colour="OilBlack", bevel=0.0)
        a.box((0.03, 0.03, 0.18), (0.26, -0.015, 1.0), colour="Steel", bevel=0.005)
    else:
        a.box((3.2, 0.25, 3.0), (0, 0.125, 0), colour=hp.mix("Concrete", "Dust", 0.35), origin='bottom', bevel=0.02, dent=0.02)
    return a.build(ao=False)


def place(ob, loc, yaw=0.0):
    c = ob.copy()
    c.name = ob.name + "_copy"
    c.location = loc
    c.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(c)
    c.hide_render = False
    return c


def flame_lights(obs, energy=40.0, colour=(1.0, 0.62, 0.3)):
    """A small warm point light in every glowing flame (faces with the glow flag)."""
    lights = []
    for ob in obs:
        mw = ob.matrix_world
        col_attr = ob.data.color_attributes["Col"]
        pts = [mw @ p.center for p in ob.data.polygons if col_attr.data[p.loop_indices[0]].color[3] < 0.5]
        clusters = []
        for p in pts:
            for c in clusters:
                if (c[0] / c[1] - p).length < 0.08:
                    c[0] += p
                    c[1] += 1
                    break
            else:
                clusters.append([p.copy(), 1])
        for s, n in clusters:
            d = bpy.data.lights.new("Flame", 'POINT')
            d.energy = energy
            d.color = colour
            d.shadow_soft_size = 0.02
            d.use_shadow = False   # many small lights: soft round pools, and EEVEE's shadow buffer stays within limits
            lo = hp.link(bpy.data.objects.new("Flame", d))
            lo.location = s / n + Vector((0, 0, 0.02))
            lights.append(lo)
    print(f"[lights] {len(lights)} flame lights: " + ", ".join(str(tuple(round(c, 2) for c in l.location)) for l in lights[:6]))
    return lights


DUSK = dict(light=(0.95, 0.6, 0.46), shadow=(0.28, 0.25, 0.38), haze="#4A2A22", sky_top="#2E1C1A", fog=(3.0, 22.0, 0.97),
            sun_colour=(1.0, 0.4, 0.26), sun_energy=0.7, sun_elevation=5, world=0.32)
# Last light: the sun is nearly gone, so only what the candles reach rises into the toon shader's lit band.
LAST_LIGHT = dict(light=(1.0, 0.62, 0.36), shadow=(0.26, 0.22, 0.34), haze="#3E2420", sky_top="#24161A", fog=(3.0, 20.0, 0.97),
                  sun_colour=(1.0, 0.36, 0.22), sun_energy=0.12, sun_elevation=4, world=0.2)


def memorial(b):
    """A candle-lit memorial at dusk at the quarry edge: helmet markers, stubs and the reset incident board."""
    need = ("helmet_marker", "incident_board", "candle_stubs", "candle_post")
    if not all(k in b for k in need):
        return None, []
    obs = [place(b["incident_board"], (0.3, 1.6, 0), -4),
           place(b["helmet_marker"], (-0.85, 0.85, 0), 12), place(b["helmet_marker"], (0.62, 0.55, 0), -18),
           place(b["helmet_marker"], (1.55, 1.3, 0), -40), place(b["helmet_marker"], (-1.75, 1.55, 0), 35),
           place(b["candle_stubs"], (0.0, 0.12, 0), 0), place(b["candle_stubs"], (-0.8, 0.2, 0), 140),
           place(b["candle_stubs"], (1.15, 0.05, 0), 60),
           place(b["candle_post"], (-2.15, 0.55, 0), 0), place(b["candle_post"], (2.35, 0.85, 0), 30)]

    if "lost_boot" in b:
        obs.append(place(b["lost_boot"], (0.85, -0.55, 0), 125))
    if "photo_stone" in b:
        obs.append(place(b["photo_stone"], (-0.5, -0.5, 0), 15))
    if "drag_marks" in b:
        obs.append(place(b["drag_marks"], (1.95, 3.9, 0), -22))

    bpy.context.view_layer.update()
    cam = hp.camera("Cam_Memorial", (0.4, 1.4, 0.8), 4.4, yaw=-6, pitch=6, lens=30)
    return cam, flame_lights(obs, energy=45.0)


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
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    hp.setup_look()
    # Preview ink lines on silhouettes and creases only: flat decals are open sheets, and outlining every border
    # would draw a dark line round each stroke and print dot (the game's ink pass does not).
    bpy.context.scene.view_layers[0].freestyle_settings.linesets[0].select_border = False
    hp.ground(600.0, lumps=0.0)

    if "norender" not in ARGS:
        for name, ob in built.items():
            for other in built.values():
                other.hide_render = other is not ob
            extra = None
            if name in WALL:
                ob.location = (0, 0, WALL[name])
                if "nobackdrop" not in ARGS:
                    extra = backdrop("locker" if name == "crayon_drawing" else "wall", WALL[name])
            else:
                ob.location = (0, 0, 0)
            bpy.context.view_layer.update()
            yaw, pitch, lens, margin = CAM.get(name, (25, 15, 50, 1.0))
            cam = hp.frame(ob, yaw=yaw, pitch=pitch, lens=lens, margin=margin)
            d = (cam.location - ob.location).length
            hp.set_fog(d * 1.6, d * 8.0, 0.7)
            bpy.context.scene.render.use_freestyle = name not in FLAT
            hp.render(cam, os.path.join(OUT, f"{name}.png"))
            bpy.context.scene.render.use_freestyle = True
            if extra is not None:
                me = extra.data
                bpy.data.objects.remove(extra)
                bpy.data.meshes.remove(me)
            ob.location = (0, 0, 0)
        for ob in built.values():
            ob.hide_render = True


        if "helmet_marker" in built:   # the worn Mr. Wick sticker on the grave-marker helmet
            hm = built["helmet_marker"]
            hm.hide_render = False
            hp.set_fog(6.0, 40.0, 0.7)
            navy = hp.col(wa.COLOUR["badge"])
            attr = hm.data.color_attributes["Col"]
            fs = [f for f in hm.data.polygons
                  if max(abs(attr.data[f.loop_indices[0]].color_srgb[i] - navy[i]) for i in range(3)) < 0.06]
            cen = sum((f.center for f in fs), Vector()) / max(1, len(fs))
            nrm = sum((f.normal * f.area for f in fs), Vector()).normalized()
            cd = bpy.data.cameras.new("Cam_Sticker")
            cd.lens = 60
            cd.clip_start = 0.01
            cam = hp.link(bpy.data.objects.new("Cam_Sticker", cd))
            cam.location = cen + nrm * 0.22 + Vector((0, 0, 0.03))
            cam.rotation_euler = (cen - cam.location).to_track_quat('-Z', 'Y').to_euler()
            hp.render(cam, os.path.join(OUT, "helmet_marker_sticker.png"))
            hm.hide_render = True
        if "wax_pool_teeth" in built:
            wp = built["wax_pool_teeth"]
            wp.hide_render = False
            hp.set_fog(6.0, 40.0, 0.7)
            cam = hp.camera("Cam_Teeth", (0.14, -0.12, 0.05), 0.62, yaw=18, pitch=40, lens=50)
            hp.render(cam, os.path.join(OUT, "wax_pool_teeth_close.png"))
            wp.hide_render = True

        cam, lights = memorial(built)
        if cam is not None:
            hp.set_mood(**LAST_LIGHT)
            hp.render(cam, os.path.join(OUT, "memorial_dusk.png"))
            for l in lights:
                l.hide_render = True
            for o in list(bpy.context.scene.objects):
                if "_copy" in o.name:
                    o.hide_render = True


    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        for name, ob in built.items():
            ob.location = (0, 0, 0)
            ob.hide_render = False
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
        hp.merge_colliders(os.path.join(FBX, "colliders_kit.json"), list(built))
        print("exported", len(built), "models")

    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "dross_horror_kit.blend"))


if __name__ == "__main__":
    main()
