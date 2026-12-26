"""
Mr. Wick, the Tallow & Sons mascot (docs/DESIGN-V2.md section 9.1, docs/WORLD-BIBLE.md section 6).
  blender -b -P tools/blender/mr_wick.py -- [only=name,name] [noao] [norender] [flat]
Renders go to docs/art/renders/mrwick/ (the .blend next to them). Renders only: nothing is exported.

What it builds:
  * the 3D character (modern design): a stout, slightly tapered tallow candle with a melted shoulder drooping to one
    side, a curled wick with a two-tone teardrop flame (glow = vertex alpha 0), big glossy eyes, wax-drip eyebrows,
    rosy cheeks, an open smile, thick drips with beads, white four-finger gloves, a paper collar, a deep teal bow
    tie and a navy name badge. Poses: idle, wave, thumbsup, point, shh, clipboard, salute. Variants: snuffed
    (charred wick, smoke), hard hat (the flame through a hole), nervous sweat (more drips), v1 (the founding-era
    design: thin, long, painted eyes, stiff smile, faded).
  * the ramp statue (waving, on a small base with the plaque "MR. WICK SAYS: NO WASTE"), lit and snuffed.
  * posters in one mid-century print style (mr_wick_art.py), an EXIT sign (v1) and a sticker.

Axes as the other Dross scripts: Blender x right, y forward, z up; the front faces -y. Free-standing models stand
on z = 0 at the origin; wall pieces have their back on y = 0 and the origin at the bottom centre of the back.

Importable: other scripts can `import mr_wick` (nothing runs on import) and call poster(...), sticker(...),
character(...) or statue(...).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402
import mr_wick_art as wa  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "mrwick")
FONTS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "UI", "Fonts", "World")
STENCIL = "SairaStencilOne-Regular.ttf"     # headlines, plates (the game's paint font)
PAPER = "SpecialElite-Regular.ttf"          # small print (the game's paper font)

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS

for _k, _v in {
    "Tallow": "#E9DFBE", "TallowAged": "#D6C48A", "TallowDirty": "#A89468", "Grease": "#7A6A48", "Soot": "#2A2420",
    # Mr. Wick (9.1 point 6): cream wax warming towards the flame, deep navy/teal accents so he pops on Dross.
    "WickCream": "#F2E8CC", "WickWarm": "#F7D49A", "WickWax": "#EFE0B8", "WickDrip": "#F5EBD2",
    "WickNavy": "#1D3550", "WickTeal": "#1F5560", "WickGold": "#D4A73C", "WickGlove": "#FFFFFF",
    "WickCuff": "#F4F1E8", "WickCheek": "#EE8E80", "WickMouth": "#5C1E22", "WickTongue": "#D4626A",
    "WickEye": "#16141A", "WickBrow": "#B97A3E", "Clipboard": "#7A5232", "WickShine": "#FFFFFF", "WickBlack": "#1C1816", "WickChar": "#3A3230", "WickAsh": "#8E8680",
    "FlameEdge": "#E85A0C", "FlameCore": "#FFD25C", "Smoke": "#B9B2AA", "HatYellow": "#E8B530",
    # v1: sun-faded, yellowed
    "V1Body": "#D9CBA0", "V1Teal": "#5F7E78", "V1Flame": "#D08A52", "V1Core": "#E2BE78", "V1Glove": "#E3DCCB",
    "V1Eye": "#F1ECDF", "V1Cheek": "#C9776A",
    "Paper": "#E2D6B8", "PaperOld": "#CDBE97", "Scratch": "#3A302A", "ScratchPale": "#E0D6C0",
}.items():
    hp.PALETTE.setdefault(_k, _v)

LAYER = 0.0021   # decal layers 2.1 mm apart: more than the audit's 2 mm plane tolerance, never coplanar


# =================================================================================================================
# Shape helpers (everything goes through Asset._finish, so it is painted and audited)
# =================================================================================================================

def _mk(a, bm, colour, edge=None, bevel=0.0, rust=0.0, smooth=False, glow=False, angle=40):
    return a._finish(bm, Matrix.Identity(4), colour, edge, bevel, 1, rust, smooth, glow, angle, 0)


def loft(a, rings, colour, caps=True, **kw):
    """Skins rings (lists of 3D points, same count) into a closed solid."""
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
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, **kw)


def frames(path):
    """Rotation-minimising frames along a polyline: [(point, tangent, side, up)]."""
    path = [Vector(p) for p in path]
    out, side = [], None
    for i, p in enumerate(path):
        t = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
        if side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            s2 = side - t * side.dot(t)
            side = s2.normalized() if s2.length > 1e-6 else side
        out.append((p, t, side, side.cross(t)))
    return out


def tube(a, path, radii, colour, sides=8, smooth=True, glow=False, squash=1.0, end_caps=True):
    """A round tube along a path; radii per point. Rounded ends come from radii going to ~0."""
    rings = []
    for (p, t, s, u), r in zip(frames(path), radii):
        r = max(r, 0.0008)
        rings.append([p + (s * math.cos(2 * math.pi * k / sides) + u * squash * math.sin(2 * math.pi * k / sides)) * r
                      for k in range(sides)])
    return loft(a, rings, colour, caps=end_caps, smooth=smooth, glow=glow)


def rounded_tube(a, path, r, colour, sides=8, tip=True, base=True, **kw):
    """A tube of radius r (number or list) with hemispherical ends (fingers, wick, drips)."""
    P = [Vector(p) for p in path]
    radii = list(r) if isinstance(r, (list, tuple)) else [r] * len(P)
    if tip:
        d = (P[-1] - P[-2]).normalized()
        rt = radii[-1]
        end = P[-1].copy()
        for k, f in ((0.45, 0.89), (0.78, 0.62), (0.95, 0.3)):
            P.append(end + d * rt * k)
            radii.append(rt * f)
    if base:
        d = (P[0] - P[1]).normalized()
        rb = radii[0]
        pre, prer = [], []
        for k, f in ((0.95, 0.3), (0.78, 0.62), (0.45, 0.89)):
            pre.append(P[0] + d * rb * k)
            prer.append(rb * f)
        P = pre + P
        radii = prer + radii
    return tube(a, P, radii, colour, sides=sides, **kw)


def ellipsoid(a, centre, size, colour, rot=None, sides=12, rings=7, glow=False, smooth=True, matrix=None):
    """An ellipsoid (UV sphere scaled by size), optionally rotated by a 3x3 matrix 'rot' (columns = axes)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=sides, v_segments=rings, radius=1.0)
    M = Matrix.Diagonal((*size, 1.0))
    if rot is not None:
        M = rot.to_4x4() @ M
    M = Matrix.Translation(Vector(centre)) @ M
    if matrix is not None:
        M = matrix @ M
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    return _mk(a, bm, colour, smooth=smooth, glow=glow)


def slab(a, pts, thick, colour, **kw):
    """A flat plate: a planar outline (3D points, in order) thickened by 'thick' about its plane."""
    P = [Vector(p) for p in pts]
    n = Vector((0.0, 0.0, 0.0))
    for i in range(len(P)):
        p, q = P[i], P[(i + 1) % len(P)]
        n.x += (p.y - q.y) * (p.z + q.z)
        n.y += (p.z - q.z) * (p.x + q.x)
        n.z += (p.x - q.x) * (p.y + q.y)
    n.normalize()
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


def flat(a, polys, origin, right, up, lift, colour, glow=False):
    """One-sided flat 2D polygons on the plane through origin spanned by right/up, 'lift' towards the viewer."""
    o, r, u = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    bm = bmesh.new()
    for poly in polys:
        poly = wa.dedupe(poly)
        if len(poly) < 3 or abs(wa.area2(poly)) < 1e-10:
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
    # Concave outlines: triangulate here (Blender does it right; the game would drop concave ngons).
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='EAR_CLIP')
    for f in bm.faces:
        f.normal_update()
        if f.normal.dot(n) < 0:
            f.normal_flip()
    return _mk(a, bm, colour, glow=glow)


def recolour(ob, colour, test):
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    for p in ob.data.polygons:
        if test(p.center, p.normal):
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def paint_by(ob, fn):
    """Per-corner colour: fn(position, normal) -> (r, g, b). Keeps the glow flag (alpha)."""
    attr = ob.data.color_attributes["Col"]
    me = ob.data
    for p in me.polygons:
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index]
            c = fn(v.co, p.normal)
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


def stick(a, bvh, centre, u, v, poly, lift, colour, seg=0.008, rings=3, glow=False):
    """A 2D shape projected onto a curved surface: concentric rings of quads hugging it, 'lift' off it."""
    c, u, v = Vector(centre), Vector(u), Vector(v)
    pts = []
    for i in range(len(poly)):   # subdivide the outline
        p, q = Vector(poly[i]), Vector(poly[(i + 1) % len(poly)])
        k = max(1, int(math.ceil((q - p).length / seg)))
        pts += [tuple(p.lerp(q, j / k)) for j in range(k)]
    bm = bmesh.new()
    nrm_dir = u.cross(v).normalized()

    def proj(x, y):
        q = c + u * x + v * y
        hit = bvh.ray_cast(q + nrm_dir * 0.2, -nrm_dir)
        if hit[0] is None:
            hit = bvh.find_nearest(q)
        return hit[0] + hit[1] * lift, hit[1]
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
    return _mk(a, bm, colour, glow=glow)

# ---- lettering ----------------------------------------------------------------------------------------------------

_fonts = {}


def text_bm(s, font):
    """A text line as a flat bmesh (cap height about 1, centred on x, baseline at 0) and its bounds."""
    if font not in _fonts:
        _fonts[font] = bpy.data.fonts.load(os.path.join(FONTS, font))
    cu = bpy.data.curves.new("_txt", 'FONT')
    cu.body = s
    cu.font = _fonts[font]
    cu.size = 1.0 / 0.7
    cu.resolution_u = 3
    cu.align_x = 'CENTER'
    ob = hp.link(bpy.data.objects.new("_txt", cu))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(8), verts=bm.verts[:], edges=bm.edges[:])
    xs = [v.co.x for v in bm.verts] or [0]
    ys = [v.co.y for v in bm.verts] or [0]
    return bm, (min(xs), min(ys), max(xs), max(ys))


LAYOUT = []   # text boxes placed by the last poster: [(label, x0, y0, x1, y1)] for the overlap check


def text_box(a, lines, font, box, origin, right, up, lift, colour, align='CENTER', lead=0.32, cap=None, label="text"):
    """Lines of text fitted inside box (x0, y0, x1, y1) on a plane: one cap height for all lines, as big as fits
    (or 'cap' if given and smaller). The real glyph bounds are recorded in LAYOUT."""
    x0, y0, x1, y1 = box
    meshes = [text_bm(s, font) for s in lines]
    widths = [b[2] - b[0] for _, b in meshes]
    n = len(lines)
    fit = min((y1 - y0) / (n + (n - 1) * lead), min((x1 - x0) / max(w, 1e-6) for w in widths))
    c = min(fit, cap) if cap else fit
    o, r, u = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = r.cross(u)
    total = c * (n + (n - 1) * lead)
    top = (y0 + y1) / 2 + total / 2
    parts = []
    for k, (bm, b) in enumerate(meshes):
        base = top - c * (k + 1) - c * lead * k
        if align == 'LEFT':
            xo = x0 - b[0] * c
        elif align == 'RIGHT':
            xo = x1 - b[2] * c
        else:
            xo = (x0 + x1) / 2 - (b[0] + b[2]) / 2 * c
        m = Matrix(((r.x * c, u.x * c, nrm.x, 0), (r.y * c, u.y * c, nrm.y, 0), (r.z * c, u.z * c, nrm.z, 0), (0, 0, 0, 1)))
        bmesh.ops.transform(bm, matrix=Matrix.Translation(o + r * xo + u * base + nrm * lift) @ m, verts=bm.verts)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        for f in bm.faces:
            f.normal_update()
            if f.normal.dot(nrm) < 0:
                f.normal_flip()
        LAYOUT.append((f"{label}:{lines[k]}", xo + b[0] * c, base + b[1] * c, xo + b[2] * c, base + b[3] * c))
        parts.append(_mk(a, bm, colour))
    return c


# ---- hand-scrawled lettering (rough strokes, never a font) ------------------------------------------------------

GLYPHS = {
    'A': [[(0, 0), (0.3, 1), (0.6, 0)], [(0.13, 0.4), (0.47, 0.4)]],
    'E': [[(0.55, 1), (0, 1), (0, 0), (0.55, 0)], [(0, 0.52), (0.42, 0.52)]],
    'H': [[(0, 1), (0, 0)], [(0.55, 1), (0.55, 0)], [(0, 0.5), (0.55, 0.5)]],
    'I': [[(0.1, 1), (0.1, 0)]],
    'O': [[(0.3, 1), (0.07, 0.88), (0, 0.5), (0.07, 0.12), (0.3, 0), (0.53, 0.12), (0.6, 0.5), (0.53, 0.88), (0.3, 1)]],
    'R': [[(0, 0), (0, 1), (0.4, 1), (0.56, 0.88), (0.56, 0.64), (0.4, 0.52), (0, 0.52)], [(0.25, 0.52), (0.6, 0)]],
    'S': [[(0.56, 0.86), (0.42, 1), (0.14, 1), (0, 0.85), (0.04, 0.64), (0.3, 0.52), (0.54, 0.38), (0.58, 0.16),
           (0.42, 0), (0.14, 0), (0, 0.14)]],
    'T': [[(0, 1), (0.62, 1)], [(0.31, 1), (0.31, 0)]],
    'U': [[(0, 1), (0, 0.22), (0.14, 0), (0.44, 0), (0.58, 0.22), (0.58, 1)]],
    'Y': [[(0, 1), (0.3, 0.52), (0.6, 1)], [(0.3, 0.52), (0.3, 0)]],
    'N': [[(0, 0), (0, 1), (0.58, 0), (0.58, 1)]],
    'D': [[(0, 0), (0, 1), (0.3, 1), (0.55, 0.8), (0.6, 0.5), (0.55, 0.2), (0.3, 0), (0, 0)]],
    "'": [[(0.08, 1), (0.03, 0.72)]],
}


def scrawl(text, centre, cap, rng, angle=0.0, slant=0.12, jitter=0.05, width=0.13, spacing=0.3, drips=0,
           drip_len=(0.4, 1.2)):
    """Hand-painted capitals as rough strokes (2D quads) centred on 'centre', rotated by angle (radians).
    Returns (quads, bounds of the letters before the drips)."""
    strokes = []
    x = 0.0
    for ch in text:
        if ch == ' ':
            x += 0.5 * cap
            continue
        g = GLYPHS[ch]
        gw = max(px for s in g for px, _ in s)
        dy = rng.uniform(-0.06, 0.06) * cap
        sc = rng.uniform(0.92, 1.08)
        for s in g:
            strokes.append([(x + px * cap * sc + py * cap * slant + rng.uniform(-jitter, jitter) * cap,
                             py * cap * sc + dy + rng.uniform(-jitter, jitter) * cap) for px, py in s])
        x += (gw + spacing) * cap
    total = x - spacing * cap
    ca, sa = math.cos(angle), math.sin(angle)

    def T(px, py):
        px, py = px - total / 2, py - cap / 2
        return (centre[0] + px * ca - py * sa, centre[1] + px * sa + py * ca)
    quads, lows = [], []
    for pts in strokes:
        P = [T(px, py) for px, py in pts]
        quads += wa.ribbon_quads(P, width * cap * rng.uniform(0.85, 1.15), taper=0.55)
        lows.append(min(P, key=lambda p: p[1]))
    xs = [p[0] for q in quads for p in q]
    ys = [p[1] for q in quads for p in q]
    bounds = (min(xs), min(ys), max(xs), max(ys))
    for lo in rng.sample(lows, min(drips, len(lows))):
        L = rng.uniform(*drip_len) * cap
        w = width * cap * rng.uniform(0.35, 0.6)
        quads += wa.ribbon_quads([lo, (lo[0] + rng.uniform(-0.01, 0.01) * cap, lo[1] - L * 0.6), (lo[0], lo[1] - L)],
                                 [w, w * 0.8, w * 1.3], taper=1.0)
    return quads, bounds


def scribble(cx, cy, rx, ry, turns, rng, per=9):
    pts = []
    for i in range(int(turns * per)):
        t = 2 * math.pi * i / per + rng.uniform(-0.25, 0.25)
        k = rng.uniform(0.55, 1.15)
        pts.append((cx + math.cos(t) * rx * k, cy + math.sin(t) * ry * k))
    return pts


def overlaps(boxes, pad=0.004):
    """Pairs of overlapping boxes [(label, x0, y0, x1, y1)]."""
    bad = []
    for i in range(len(boxes)):
        for j in range(i + 1, len(boxes)):
            a, b = boxes[i], boxes[j]
            if a[1] < b[3] + pad and b[1] < a[3] + pad and a[2] < b[4] + pad and b[2] < a[4] + pad:
                bad.append((a[0], b[0]))
    return bad


# =================================================================================================================
# Flat artwork on a surface (posters, signs, stickers)
# =================================================================================================================

def put_art(a, art, palette, origin, at, scale, layer0, misregister=(0.0, 0.0)):
    """Draws a mr_wick_art.Art on the x-z plane at 'origin' (front towards -y); its layers start at layer0.
    Returns the number of layers used."""
    for bad in art.check(palette):
        print(f"[art] {a.name}: layer {bad[0]} has {bad[1]} over {bad[2]} (same plane)")
    top = 0
    for layer, colour, polys in art.layers(palette, at=at, scale=scale, misregister=misregister):
        flat(a, polys, origin, (1, 0, 0), (0, 0, 1), LAYER * (layer0 + layer), colour)
        top = max(top, layer)
    return top + 1



# ---- keep the whites white -------------------------------------------------------------------------------------
# The AO bake and the light gradient darken everything a little, which turned the white gloves and collar grey.
# Parts in these colours get their intended colour back (a "Keep" layer carries it through the join; creases keep
# a touch of the bake).
KEEP_NAMES = ("WickGlove", "WickCuff", "V1Glove")


def mark_keep(a):
    targets = [hp.col(c) for c in KEEP_NAMES] + [hp.shade("V1Glove", 0.92)]
    for p in a.parts:
        me = p.data
        base = me.color_attributes["Col"]
        c0 = base.data[0].color_srgb
        hit = None
        for t in targets:
            if math.dist(c0[:3], t) < 0.07:
                hit = t
                break
        k = me.color_attributes.new("Keep", 'FLOAT_COLOR', 'CORNER')
        val = (*hit, 1.0) if hit else (0.0, 0.0, 0.0, 0.0)
        for d in k.data:
            d.color = val


def apply_keep(ob, amount=0.9):
    me = ob.data
    k = me.color_attributes.get("Keep")
    if k is None:
        print("[keep] layer missing after the join")
        return
    col = me.color_attributes["Col"]
    n = 0
    for i in range(len(me.loops)):
        kc = k.data[i].color
        if kc[3] > 0.5:
            c = col.data[i].color_srgb
            kr = hp.col  # noqa: F841
            r, g, b = (c[j] + (_srgb(kc[j]) - c[j]) * amount for j in range(3))
            col.data[i].color_srgb = (r, g, b, c[3])
            n += 1
    me.color_attributes.remove(k)
    return n


def _srgb(x):
    """The Keep layer is a float colour (linear in Blender): convert back to the sRGB the palette used."""
    return 12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055


# =================================================================================================================
# The 3D character
# =================================================================================================================
# Arms: side -1 = his right (viewer's left, -x), +1 = his left. 'path' = control points from the shoulder (metres,
# Blender axes, his right arm given as it is; the left arm's x is NOT mirrored automatically). 'hand' = glove kind,
# 'back' = the way the back of the hand faces, 'fingers' = finger direction (default: along the forearm).

POSE3 = {
    "idle": dict(lean=(0.025, -0.03, 0.0), brows=((8, 0.0), (-8, 0.0)), mouth="open",
                 arms=[dict(side=-1, path=[(0, 0, 0), (-0.08, -0.01, -0.05), (-0.13, -0.04, -0.13), (-0.15, -0.07, -0.19)],
                            hand="relaxed", fingers=(-0.25, -0.3, -1), back=(-1, 0.2, 0)),
                       dict(side=1, path=[(0, 0, 0), (0.08, -0.01, -0.05), (0.13, -0.04, -0.13), (0.15, -0.07, -0.19)],
                            hand="relaxed", fingers=(0.25, -0.3, -1), back=(1, 0.2, 0))]),
    "wave": dict(lean=(0.04, -0.06, 0.0), brows=((14, 0.02), (-6, 0.0)), mouth="open",
                 arms=[dict(side=-1, path=[(0, 0, 0), (-0.1, 0.0, 0.04), (-0.19, -0.02, 0.15), (-0.24, -0.04, 0.29),
                                           (-0.25, -0.05, 0.39)], hand="open", fingers=(-0.2, -0.05, 1), back=(0.2, 1, 0.0)),
                       dict(side=1, path=[(0, 0, 0), (0.1, -0.02, -0.03), (0.17, -0.05, -0.12), (0.13, -0.1, -0.2)],
                            hand="fist", fingers=(-0.6, -0.2, -0.4), back=(0.3, -1, 0.1))]),
    "thumbsup": dict(lean=(0.03, 0.05, 0.02), brows=((10, 0.02), (-14, 0.035)), mouth="open", wink=1,
                     arms=[dict(side=-1, path=[(0, 0, 0), (-0.1, -0.03, -0.06), (-0.16, -0.12, -0.06), (-0.17, -0.22, 0.02)],
                                hand="thumb", fingers=(0.15, -1, 0.15), back=(-1, 0, 0.1)),
                           dict(side=1, path=[(0, 0, 0), (0.1, -0.02, -0.03), (0.17, -0.05, -0.12), (0.13, -0.1, -0.2)],
                                hand="fist", fingers=(-0.6, -0.2, -0.4), back=(0.3, -1, 0.1))]),
    "point": dict(lean=(0.035, 0.07, 0.0), brows=((4, 0.03), (-16, 0.0)), mouth="open",
                  arms=[dict(side=-1, path=[(0, 0, 0), (-0.12, -0.02, 0.02), (-0.26, -0.06, 0.06), (-0.38, -0.1, 0.1)],
                             hand="point", fingers=(-1, -0.2, 0.12), back=(0, 0.15, 1)),
                        dict(side=1, path=[(0, 0, 0), (0.1, -0.02, -0.03), (0.17, -0.05, -0.12), (0.13, -0.1, -0.2)],
                             hand="fist", fingers=(-0.6, -0.2, -0.4), back=(0.3, -1, 0.1))]),
    "shh": dict(lean=(-0.03, -0.04, 0.02), brows=((-6, 0.0), (-20, 0.045)), mouth="small", eyes="side",
                arms=[dict(side=-1, path=[(0, 0, 0), (-0.07, -0.08, -0.06), (0.02, -0.21, -0.02), (0.15, -0.28, 0.08)],
                           hand="shh", fingers=(0.05, -0.12, 1), back=(0, -1, 0.1)),
                      dict(side=1, path=[(0, 0, 0), (0.08, -0.01, -0.05), (0.13, -0.04, -0.13), (0.15, -0.07, -0.19)],
                           hand="relaxed", fingers=(0.25, -0.3, -1), back=(1, 0.2, 0))]),
    "clipboard": dict(lean=(0.03, -0.04, 0.0), brows=((22, 0.035), (-22, 0.035)), mouth="grin", sweat=True,
                      arms=[dict(side=-1, path=[(0, 0, 0), (-0.08, -0.06, -0.08), (-0.02, -0.2, -0.1), (0.09, -0.3, -0.07)],
                                 hand="point", fingers=(0.85, -0.2, -0.3), back=(0.1, -0.2, 1)),
                            dict(side=1, path=[(0, 0, 0), (0.08, -0.05, -0.08), (0.1, -0.16, -0.15), (0.06, -0.26, -0.17)],
                                 hand="grip", fingers=(-0.9, -0.3, 0.1), back=(0.2, -1, 0.1), board=True)]),
    "salute": dict(lean=(0.015, -0.02, -0.03), brows=((-4, 0.0), (-12, 0.0)), mouth="open",
                   arms=[dict(side=-1, path=[(0, 0, 0), (-0.14, -0.01, 0.07), (-0.25, -0.07, 0.22), (-0.23, -0.16, 0.36)],
                              hand="flat", fingers=(0.75, -0.25, 0.55), back=(-0.35, -0.55, 0.75)),
                         dict(side=1, path=[(0, 0, 0), (0.06, -0.01, -0.1), (0.08, -0.02, -0.22), (0.08, -0.03, -0.3)],
                              hand="flat", fingers=(0.05, -0.05, -1), back=(1, 0, 0))]),
}


def catmull(pts, per=5):
    P = [Vector(p) for p in pts]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-2])
    return out


def basis(fingers, back):
    """Hand frame: y = fingers, z = back of the hand, x = y x z (columns of the returned 3x3)."""
    y = Vector(fingers).normalized()
    z = Vector(back)
    z = (z - y * z.dot(y)).normalized()
    x = y.cross(z)
    return Matrix((x, y, z)).transposed()


GLOVE = dict(open=dict(curl=(0.05, 0.0, 0.05), fan=1.0, thumb=(0.85, 0.5, 0.05), tbend=10),
             flat=dict(curl=(0.03, 0.03, 0.03), fan=-0.25, thumb=(0.3, 0.95, -0.05), tbend=0),
             relaxed=dict(curl=(0.25, 0.3, 0.38), fan=0.3, thumb=(0.55, 0.75, -0.3), tbend=15),
             fist=dict(curl=(1.0, 1.0, 1.0), fan=0.0, thumb=(-0.55, 0.55, -0.62), tbend=20),
             grip=dict(curl=(0.8, 0.82, 0.85), fan=0.0, thumb=(-0.45, 0.6, -0.65), tbend=20),
             point=dict(curl=(0.0, 1.0, 1.0), fan=0.0, thumb=(-0.5, 0.6, -0.62), tbend=25),
             shh=dict(curl=(0.0, 1.0, 1.0), fan=0.0, thumb=(-0.5, 0.6, -0.62), tbend=25),
             thumb=dict(curl=(1.0, 1.0, 1.0), fan=0.0, thumb=(1.0, 0.12, 0.15), tbend=0))


def glove(a, kind, wrist, fingers, back, side, colour="WickGlove", cuff_colour="WickCuff", stitches="WickNavy", s=1.0):
    """A white four-finger mascot glove (three fingers and a thumb) with a rolled cuff, at 'wrist'. In the hand
    frame: y = fingers, z = back of the hand; the thumb is on the side 'side' (his right hand: -x)."""
    g = GLOVE[kind]
    i0 = len(a.parts)
    ts = side
    # Cuff: a short flared roll round the wrist (along local y).
    prof = [(0.044, -0.045), (0.05, -0.04), (0.062, -0.012), (0.064, 0.002), (0.056, 0.014), (0.04, 0.014)]
    cuff = a.lathe(prof, colour=cuff_colour, sides=14, smooth=True)
    cuff.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))
    if stitches:   # a thin teal band at the wrist edge of the cuff so it reads against the sleeve
        ring = [(0.0492 + 0.0036 * math.cos(math.radians(a_)), -0.0425 + 0.0036 * math.sin(math.radians(a_)))
                for a_ in range(0, 360, 45)]
        band = revolve(a, ring, "WickTeal", sides=14, smooth=True)
        band.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))
    # Palm: a soft mitt.
    ellipsoid(a, (0, 0.066, 0.0), (0.058, 0.064, 0.032), colour, sides=14, rings=8)
    r = 0.0185
    for k in range(3):                       # index (k = 0, next to the thumb), middle, ring
        x = ts * (0.034 - 0.034 * k)
        base = Vector((x, 0.1, 0.002))
        lean = ts * (1 - k) * 0.32 * g["fan"]
        d = Vector((lean, 1.0, 0.0)).normalized()
        pts = [base - d * 0.02, base]
        p = base
        for seg, bend in zip((0.042, 0.033, 0.026), (80, 95, 75)):
            ang = math.radians(bend * g["curl"][k])
            axis = d.cross(Vector((0, 0, 1))).normalized() if abs(d.z) < 0.99 else Vector((1, 0, 0))
            d = (Matrix.Rotation(-ang * 0.5, 3, axis) @ d).normalized()
            p = p + d * seg * 0.5
            pts.append(p.copy())
            d = (Matrix.Rotation(-ang * 0.5, 3, axis) @ d).normalized()
            p = p + d * seg * 0.5
            pts.append(p.copy())
        rounded_tube(a, pts, r * (1.0 - 0.04 * k), colour, sides=8, base=False)
    # Thumb: two segments from the side of the palm.
    tb = Vector((ts * 0.045, 0.045, -0.012))
    td = Vector((ts * g["thumb"][0], g["thumb"][1], g["thumb"][2])).normalized()
    axis = td.cross(Vector((0, 0, 1))).normalized() if abs(td.z) < 0.99 else Vector((1, 0, 0))
    t1 = tb + td * 0.035
    td2 = (Matrix.Rotation(math.radians(g["tbend"]) * -ts, 3, Vector((0, 0, 1))) @ td).normalized()
    t2 = t1 + td2 * 0.035
    rounded_tube(a, [tb - td * 0.012, tb, t1, t2], [0.019, 0.02, 0.019, 0.018], colour, sides=8, base=False)
    # Three stitches on the back of the hand.
    if stitches and kind in ("open", "flat", "relaxed", "fist", "grip", "point", "shh", "thumb"):
        for k in (-1, 0, 1):
            xs = k * 0.019
            pts = []
            for yy in (0.034, 0.05, 0.066, 0.08):
                zz = 0.032 * math.sqrt(max(0.0, 1 - (xs / 0.058) ** 2 - ((yy - 0.066) / 0.064) ** 2)) + 0.0012
                pts.append((xs, yy, zz))
            rounded_tube(a, pts, 0.0026, stitches, sides=5)
    M = Matrix.Translation(Vector(wrist)) @ basis(fingers, back).to_4x4() @ Matrix.Diagonal((s, s, s, 1.0))
    group_transform(a, i0, M)


def flame_loft(a, base, path, radii, depth, colour, glow=True, sides=14):
    """A flame: a tube along a path in the x-z plane, flattened front to back (depth = y scale of the rings)."""
    pts = [Vector(base) + Vector(p) for p in path]
    rings = []
    ny = Vector((0, 1, 0))
    for i, p in enumerate(pts):
        t = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        t.normalize()
        w = ny.cross(t).normalized()
        r = max(radii[i], 0.0008)
        rings.append([p + w * r * math.cos(2 * math.pi * k / sides) + ny * r * depth * math.sin(2 * math.pi * k / sides)
                      for k in range(sides)])
    return loft(a, rings, colour, smooth=True, glow=glow)


FLAME_PATH = [(0, 0, -0.03), (0, 0, -0.005), (0.0, 0, 0.04), (0.0, 0, 0.1), (0.003, 0, 0.16), (0.012, 0, 0.215),
              (0.03, 0, 0.262), (0.055, 0, 0.295), (0.082, 0, 0.31), (0.1, 0, 0.3), (0.105, 0, 0.285)]
FLAME_R = [0.012, 0.055, 0.098, 0.118, 0.106, 0.08, 0.055, 0.036, 0.024, 0.016, 0.008]
FLAME_V1_PATH = [(0, 0, -0.02), (0, 0, 0.0), (0, 0, 0.04), (0, 0, 0.09), (0, 0, 0.15), (0, 0, 0.21), (0, 0, 0.27)]
FLAME_V1_R = [0.01, 0.04, 0.065, 0.068, 0.05, 0.026, 0.006]


SHOULDER_TH, SAG, SAG_OUT, LIP_OUT = 0.35, 0.16, 0.0, 0.055   # where the rim slumped, how far it sagged / bulged


def smooth01(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


class Body:
    """The candle's body: a lofted tube along a leaning spine, with the melted shoulder on the +x side."""

    def __init__(self, v1=False, lean=(0.0, 0.0, 0.0)):
        self.v1 = v1
        if v1:
            self.H, self.R0, self.R1, self.depth = 1.25, 0.2, 0.19, 0.96
        else:
            self.H, self.R0, self.R1, self.depth = 1.0, 0.3, 0.265, 0.93
        self.sway, self.tilt, self.fwd = lean

    def C(self, h):
        t = h / self.H
        return Vector((self.sway * math.sin(math.pi * t) + self.tilt * t * t, self.fwd * t * t, h))

    def frame(self, h):
        """Spine point, tangent (up), x (his left / viewer's right) and y (backwards) at height h."""
        d = self.C(min(h + 0.01, self.H)) - self.C(max(h - 0.01, 0.0))
        T = d.normalized()
        X = Vector((1, 0, 0))
        X = (X - T * X.dot(T)).normalized()
        Y = T.cross(X)
        return self.C(min(max(h, 0.0), self.H)), T, X, Y

    def R(self, h):
        return self.R0 + (self.R1 - self.R0) * min(1.0, h / self.H)

    def build(self, a, colour="WickCream", warm="WickWarm", sides=32):
        H = self.H
        if self.v1:
            prof = [(1.06, 0.0), (1.04, 0.015), (1.0, 0.04), (1.0, 0.3), (1.0, 0.6), (1.0, 0.9), (1.0, H - 0.06),
                    (0.97, H - 0.02), (0.88, H), (0.6, H - 0.006), (0.35, H - 0.018), (0.12, H - 0.022)]
        else:
            prof = [(1.11, 0.0), (1.095, 0.016), (1.04, 0.042), (1.005, 0.085), (1.0, 0.2), (1.0, 0.35), (1.0, 0.5),
                    (1.0, 0.6), (1.0, 0.66), (1.0, 0.71), (1.0, 0.76), (1.0, 0.8), (1.0, 0.84), (1.002, 0.875), (1.006, 0.905), (1.018, 0.93),
                    (1.035, 0.955), (1.025, 0.975), (0.99, 0.991), (0.93, 1.001), (0.84, 1.005), (0.7, 1.0), (0.55, 0.986),
                    (0.36, 0.968), (0.12, 0.96)]
        rings = []
        for k, (f, h) in enumerate(prof):
            hh = min(h, H)
            c, T, X, Y = self.frame(hh)
            r = self.R(hh) * f
            ring = []
            for i in range(sides):
                th = 2 * math.pi * i / sides
                # The melted shoulder: on the +x side the rim has slumped like a candle top gone soft. One smooth
                # (gaussian) field: the rim sags, the top face tilts down towards it, and the wax rolls out into a
                # fat rounded lip that hangs over the side.
                dth = (th - SHOULDER_TH + math.pi) % (2 * math.pi) - math.pi
                S = math.exp(-(dth / 0.95) ** 2) if not self.v1 else 0.0
                q = smooth01((h - 0.55) / 0.45)
                fr = min(1.0, f)
                rimw = smooth01((fr - 0.5) / 0.5)
                lipg = math.exp(-((h - 0.83) / 0.14) ** 2)
                dz = -SAG * S * q ** 1.5 * fr ** 2
                dr = S * rimw * (SAG_OUT * q ** 1.3 + LIP_OUT * lipg)
                # A soft, irregular melt: the rim never quite round.
                dz += (noise.noise(Vector((math.cos(th) * 2.1, math.sin(th) * 2.1, 3.0))) * 0.01 * q) if not self.v1 else 0.0
                rr = r + dr
                p = c + X * rr * math.cos(th) + Y * rr * self.depth * math.sin(th) + T * (h - hh + dz)
                ring.append(p)
            rings.append(ring)
        ob = loft(a, rings, colour, smooth=True)
        z_warm = 0.5 * H

        def grad(p, n):
            t = max(0.0, min(1.0, (p.z - z_warm) / (H - z_warm)))
            c = hp.mix(colour, warm, t ** 1.4)
            if p.z > H - 0.06 and n.z > 0.6 and (p - self.C(H)).length < self.R1 * 0.5:
                c = hp.mix(c, "WickWarm", 0.7)       # the melt pool round the wick
            return c
        paint_by(ob, grad)
        self.ob = ob
        self.bvh = bvh_of([ob])
        return ob

    def rim_z(self, th):
        """Height of the rim's top at angle th (0 = +x, -pi/2 = front): the drips start just under it."""
        if not hasattr(self, "_rim"):
            c = self.C(self.H)
            self._rim = []
            for v in self.ob.data.vertices:
                d = v.co - c
                if math.hypot(d.x, d.y) > self.R1 * 0.7 and v.co.z > self.H * 0.7:
                    self._rim.append((math.atan2(d.y, d.x), v.co.z))
        best = -1.0
        for a_, z in self._rim:
            if abs((a_ - th + math.pi) % (2 * math.pi) - math.pi) < 0.12:
                best = max(best, z)
        return best if best > 0 else self.H

    def lip_h(self, th):
        """Spine height (the h that around()/frame() use) of the widest point of the rolled lip at angle th."""
        best, bh = -1.0, self.H * 0.95
        for i in range(0, 41):
            h = self.H * 0.8 + self.H * 0.2 * i / 40
            p, n = self.around(th, h)
            c, T, X, Y = self.frame(h)
            d = X * math.cos(th) + Y * math.sin(th)
            r = (p - c).dot(d)
            if r > best + 1e-5:
                best, bh = r, h
        return bh

    def surf(self, u, h, side_dir=None):
        """The body's surface at lateral offset u (along x) and height h, seen from the front: (point, normal)."""
        c, T, X, Y = self.frame(h)
        o = c + X * u - Y * 1.0
        loc, nrm, _, _ = self.bvh.ray_cast(o, Y)
        if loc is None:
            loc, nrm, _, _ = self.bvh.find_nearest(c + X * u - Y * self.R(h))
        return loc, nrm

    def around(self, th, h):
        """Surface point at angle th (radians, 0 = +x, -pi/2 = front) and height h, from outside."""
        c, T, X, Y = self.frame(h)
        d = X * math.cos(th) + Y * math.sin(th)
        loc, nrm, _, _ = self.bvh.ray_cast(c + d * 1.0, -d)
        if loc is None:
            loc, nrm, _, _ = self.bvh.find_nearest(c + d * self.R(h))
        return loc, nrm


def face_frame(n, T):
    """Columns (right, up, normal) for a feature on the surface with normal n, 'up' along T."""
    n = Vector(n).normalized()
    u = (Vector(T) - n * Vector(T).dot(n)).normalized()
    r = u.cross(n)
    return Matrix((r, u, n)).transposed()


def drip3(a, body, th, length, w, colour="WickDrip", wobble=0.0, merge=None):
    """One continuous soft flow of wax: wide where it leaves the rolled rim, narrowing gently (never pinched) and
    swelling into a bead that is part of the same body. Closed loft of half-lens rings ray-cast onto the body, so it
    hugs the curvature (edges sink 4 mm, the back is buried). merge=th2: the flow drifts sideways to angle th2 and ends
    inside the drip that runs there (two flows becoming one)."""
    hc = body.lip_h(th)
    h_top = min(hc + 0.035, body.H - 0.004)
    rb = w * 1.18                                  # bead radius
    dc = length - rb                               # bead centre
    rows = [(0.0, 0.3 * w, 0.0015), (0.008, 0.8 * w, 0.006), (0.018, 1.15 * w, 0.0125), (0.034, 1.4 * w, 0.0168),
            (0.056, 1.3 * w, 0.0172)]
    if merge is None:
        a0 = -40.0
        d_join = dc + rb * math.sin(math.radians(a0))
        n_neck = 6
        for i in range(1, n_neck + 1):
            t = i / n_neck
            k = smooth01(t)
            rows.append((0.056 + (d_join - 0.056) * t, w * (1.3 - 0.36 * k) * (1 + 0.05 * math.sin(t * 5 + th)), 0.0172 - 0.0018 * k))
        for ang in (-40, -10, 20, 45, 65, 80):
            r_ = math.radians(ang)
            rows.append((dc + rb * math.sin(r_), max(0.0008, rb * math.cos(r_) * 1.02), max(0.0008, rb * 0.82 * math.cos(r_))))
        rows.append((length, 0.0008, 0.0008))
    else:   # a short tributary: no bead, it fades into the main flow
        n_neck = 6
        for i in range(1, n_neck + 1):
            t = i / n_neck
            rows.append((0.056 + (length - 0.056) * t, w * (1.3 - 0.3 * t), 0.0172 * 0.8 * (1.0 - 0.3 * t)))
    if merge is not None:   # the tributary sits a little lower and flatter than the flow it joins
        h_top -= 0.018
        rows = [(d, W, T * 0.78) for d, W, T in rows]
    nf = 9
    rings = []
    for d, W, Tk in rows:
        h = h_top - d
        tt = th + wobble * math.sin(d * 14.0) / body.R(h)
        if merge is not None:
            tt += (merge - th) * smooth01(d / length)
        Rh = body.R(h)
        ring = []
        for k in range(nf):
            u = -1.0 + 2.0 * k / (nf - 1)
            ang = tt + u * W / Rh
            p, n = body.around(ang, h)
            c, T_, X_, Y_ = body.frame(h)
            dd = X_ * math.cos(ang) + Y_ * math.sin(ang)
            nn = (n + dd).normalized()
            off = Tk * math.sqrt(max(0.0, 1.0 - u * u)) - (0.004 if abs(u) > 0.99 else 0.0)
            ring.append(p + nn * off)
        for u in (0.6, 0.0, -0.6):
            ang = tt + u * W / Rh
            p, n = body.around(ang, h)
            ring.append(p - n * 0.012)
        rings.append(ring)
    ob = loft(a, rings, colour, smooth=True)
    return ob


def mouth_shape(kind):
    """The mouth in face units (metres): (outline, tongue, teeth) as 2D polygons, centred at the mouth's top middle."""
    if kind == "open":
        w, d = 0.098, 0.088
        top = [(-w + 2 * w * i / 10, 0.004 * (1 - abs(-1 + 2 * i / 10)) ** 0.5 * 0) for i in range(11)]
        top = [(x, 0.006 * (abs(x) / w) ** 3) for x, _ in top]
        bot = [(w * math.cos(math.radians(180 * i / 14)), -d * math.sin(math.radians(180 * i / 14))) for i in range(1, 14)]
        outline = wa.ccw(top + bot)
        tongue = wa.clip(wa.ccw(wa.ellipse(0.012, -d * 0.76, w * 0.52, d * 0.3, 14)), outline)
        teeth = wa.clip(wa.ccw([(-w * 0.72, -0.024), (w * 0.72, -0.024), (w * 0.72, 0.02), (-w * 0.72, 0.02)]), outline)
        return outline, tongue, teeth
    if kind == "grin":
        w, d = 0.11, 0.055
        outline = wa.ccw(wa.rounded_rect(-w, -d, w, 0.006, 0.022, 3))
        teeth = wa.ccw([(-w + 0.022, -d + 0.01), (w - 0.022, -d + 0.01), (w - 0.022, -0.004), (-w + 0.022, -0.004)])
        return outline, None, teeth
    return None, None, None


def character(name, pose="idle", version="modern", snuffed=False, hat=False, sweat=None, base=0.0, seed=91,
              colours=None, build=True, a=None):
    """Mr. Wick in 3D. Stands on z = base. Returns the built object (or the Asset when build=False)."""
    P = POSE3[pose]
    v1 = version == "v1"
    sweat = P.get("sweat", False) if sweat is None else sweat
    a = a or Asset(name, seed)
    rng = a.rng
    i_start = len(a.parts)
    cream, warm = ("V1Body", hp.mix("V1Body", "V1Core", 0.35)) if v1 else ("WickCream", "WickWarm")
    tie_c = "V1Teal" if v1 else "WickTeal"
    glove_c = "V1Glove" if v1 else "WickGlove"
    body = Body(v1, (0.0, 0.0, 0.0) if v1 else tuple(k * 1.6 for k in P["lean"]))
    body.build(a, cream, warm)
    H = body.H

    # ---- the wick: a curled cowlick, black (charred and ashy when snuffed) ----
    c_top, T_top, X_top, Y_top = body.frame(H)
    floor = c_top + T_top * (-0.04)
    if v1:
        wick = [floor, floor + T_top * 0.03, floor + T_top * 0.075]
    elif hat:
        wick = [floor, floor + T_top * 0.08, floor + T_top * 0.17, floor + T_top * 0.255]
    else:
        wick = [floor + X_top * 0 + T_top * 0.0, floor + T_top * 0.035 + X_top * 0.003,
                floor + T_top * 0.065 + X_top * 0.014, floor + T_top * 0.088 + X_top * 0.03,
                floor + T_top * 0.1 + X_top * 0.042 - Y_top * 0.006, floor + T_top * 0.098 + X_top * 0.054 - Y_top * 0.01]
    rounded_tube(a, wick, 0.0085 if not v1 else 0.007, "WickChar" if snuffed else "WickBlack", sides=7, base=False)
    tip = Vector(wick[-1])
    if snuffed:
        ellipsoid(a, tip + (tip - Vector(wick[-2])).normalized() * 0.006, (0.009, 0.009, 0.009), "WickAsh", sides=8, rings=5)
        for k, (dx, ph) in enumerate(((0.0, 0.0), (0.02, 1.7))):   # two wisps of smoke curling up
            pts, radii = [], []
            for i in range(11):
                t = i / 10
                pts.append(tip + Vector((dx + math.sin(t * 5.5 + ph) * 0.03 * t + t * 0.03, math.cos(t * 4 + ph) * 0.012,
                                         0.015 + t * (0.32 if k == 0 else 0.22))))
                radii.append(0.004 + 0.016 * math.sin(math.pi * min(1.0, t * 1.15)) * (1.0 if k == 0 else 0.7))
            rounded_tube(a, pts, radii, "Smoke", sides=7, base=False)
        # a scorch of soot in the melt pool
        recolour(body.ob, hp.mix("WickWarm", "Soot", 0.45), lambda c, n: c.z > H - 0.05 and n.z > 0.7 and
                 (c - body.C(H)).length < body.R1 * 0.35)
    else:
        fb = Vector(wick[-2]) if not hat else Vector(wick[-1]) + Vector((0, 0, 0.012))
        fb = fb + Vector((0.004, 0, -0.004))
        if v1:
            flame_loft(a, fb, FLAME_V1_PATH, FLAME_V1_R, 0.7, "V1Flame")
            flame_loft(a, fb, [(x, y, z * 0.72) for x, y, z in FLAME_V1_PATH], [r * 0.6 for r in FLAME_V1_R], 1.25, "V1Core")
        else:
            flame_loft(a, fb, FLAME_PATH, FLAME_R, 0.62, "FlameEdge", sides=16)
            core_path = [(x * 0.62, y, z * 0.74 + 0.004) for x, y, z in FLAME_PATH[:-2]]
            core_r = [r * f for r, f in zip(FLAME_R, (0.5, 0.56, 0.58, 0.6, 0.62, 0.62, 0.58, 0.5, 0.3))]
            flame_loft(a, fb, core_path, core_r, 1.22, "FlameCore", sides=16)
        a.flame_at = fb + Vector((0, 0, 0.1))

    # ---- face ----
    T_face = body.frame(0.76)[1]
    ey = 0.76 if not v1 else 0.98
    ex = 0.105 if not v1 else 0.072
    eyes = {}
    for k, sx in enumerate((-1, 1)):
        p, n = body.surf(sx * ex, ey)
        F = face_frame(n, body.frame(ey)[1])
        eyes[sx] = (p, F)
        if v1:   # painted eyes: flat white ovals with tiny pupils
            ellipsoid(a, p - F.col[2] * 0.004, (0.042, 0.052, 0.008), "V1Eye", rot=F, sides=16, rings=6)
            ellipsoid(a, p + F.col[2] * 0.0035 + F.col[0] * 0.003 - F.col[1] * 0.006, (0.008, 0.008, 0.003), "WickEye",
                      rot=F, sides=8, rings=4)
            continue
        if P.get("wink") == k:   # a closed, happy eye: an arc
            pts = []
            for i in range(9):
                t = math.radians(20 + 140 * i / 8)
                q, qn = body.surf(sx * ex + math.cos(t) * 0.05, ey - 0.02 + math.sin(t) * 0.042)
                pts.append(q + qn * 0.006)
            rounded_tube(a, pts, 0.0105, "WickEye", sides=7)
            continue
        ellipsoid(a, p - F.col[2] * 0.012, (0.056, 0.076, 0.03), "WickEye", rot=F, sides=18, rings=9)
        gx = -0.018 if P.get("eyes") != "side" else 0.012
        for (hx, hy, hr) in ((gx, 0.03, 0.017), (gx + 0.03, -0.026, 0.0085)):   # the two highlight dots
            zz = 0.03 * math.sqrt(max(0.0, 1 - (hx / 0.056) ** 2 - (hy / 0.076) ** 2)) - 0.012
            q = p + F.col[0] * hx + F.col[1] * hy + F.col[2] * (zz - 0.0005)
            ellipsoid(a, q, (hr, hr * 1.15, 0.0045), "WickShine", rot=F, sides=10, rings=5)
    if not v1:   # eyebrows: little amber wax drips, posed per expression
        for k, sx in enumerate((-1, 1)):
            tilt_b, raise_ = P["brows"][k]
            t = math.radians(tilt_b)
            cxb, cyb = sx * ex, ey + 0.112 + raise_
            pts = []
            for i in range(5):
                s_ = -1 + 2 * i / 4
                u = cxb + math.cos(t) * 0.045 * s_
                v = cyb + math.sin(t) * 0.045 * s_ + 0.012 * (1 - s_ * s_)
                q, qn = body.surf(u, v)
                pts.append(q + qn * 0.006)
            rounded_tube(a, pts, [0.011, 0.0135, 0.0145, 0.0135, 0.011], "WickBrow", sides=8)
            hang = pts[0] if sx < 0 else pts[-1]
            q0 = Vector(hang)
            hu = q0 + Vector((0, 0, -0.016))
            hl, hn = body.bvh.find_nearest(hu)[:2]
            q1 = hl + hn * 0.006
            ql, qn2 = body.bvh.find_nearest(q0 + Vector((0, 0, -0.034)))[:2]
            q2 = ql + qn2 * 0.008
            rounded_tube(a, [q0, q1, q2], [0.0085, 0.0065, 0.0105], "WickBrow", sides=7, base=False)
    # Cheeks: rosy lenses.
    cy_ = 0.655 if not v1 else 0.9
    for sx in (-1, 1):
        p, n = body.surf(sx * (0.172 if not v1 else 0.118), cy_)
        F = face_frame(n, body.frame(cy_)[1])
        if v1:
            ellipsoid(a, p - F.col[2] * 0.004, (0.022, 0.022, 0.007), "V1Cheek", rot=F, sides=12, rings=5)
        else:
            ellipsoid(a, p - F.col[2] * 0.0075, (0.05, 0.034, 0.012), "WickCheek", rot=F, sides=14, rings=6)
    # Mouth.
    my = 0.632 if not v1 else 0.86
    p, n = body.surf(0.0, my)
    Tm = body.frame(my)[1]
    F = face_frame(n, Tm)
    U, V = F.col[0], F.col[1]
    kind = "stiff" if v1 else P.get("mouth", "open")
    if kind in ("open", "grin"):
        outline, tongue, teeth = mouth_shape(kind)
        if kind == "open":
            stick(a, body.bvh, p, U, V, outline, 0.0044, "WickMouth", seg=0.006, rings=7)
            stick(a, body.bvh, p, U, V, tongue, 0.0044 + 0.0032, "WickTongue", seg=0.006, rings=5)
            stick(a, body.bvh, p, U, V, teeth, 0.0044 + 0.0032, "WickShine", seg=0.006, rings=5)
        else:   # the nervous grin: clenched white teeth, the gaps between them drawn on top
            stick(a, body.bvh, p, U, V, outline, 0.0044, "WickShine", seg=0.006, rings=7)
            for i in range(1, 6):
                x = -0.11 + 0.22 * i / 6
                stick(a, body.bvh, p, U, V, [(x - 0.0035, -0.045), (x + 0.0035, -0.045), (x + 0.0035, -0.004), (x - 0.0035, -0.004)],
                      0.0035 + 0.0035, "WickMouth", seg=0.006, rings=2)
            stick(a, body.bvh, p, U, V, [(-0.094, -0.0285), (-0.0758, -0.0285), (-0.0758, -0.0215), (-0.094, -0.0215)],
                  0.0035 + 0.0035, "WickMouth", seg=0.006, rings=1)
            for k in range(5):   # the line between the rows, in the gaps between the tooth lines
                x0 = -0.11 + 0.22 * (k + 1) / 6 + 0.006
                x1 = -0.11 + 0.22 * (k + 2) / 6 - 0.006
                stick(a, body.bvh, p, U, V, [(x0, -0.0285), (x1, -0.0285), (x1, -0.0215), (x0, -0.0215)],
                      0.0035 + 0.0035, "WickMouth", seg=0.006, rings=1)        # A rolled lip of wax round the edge: the smile is sculpted, not painted.
        lip = []
        for x, y in wa.dedupe(outline):
            q, qn = body.bvh.find_nearest(p + U * x + V * y)[:2]
            lip.append(q + qn * 0.004)
        lip.append(lip[0])
        tube(a, lip + [lip[1]], [0.0065] * (len(lip) + 1), hp.mix(cream, warm, 0.35), sides=6, end_caps=True)
        for sx in (-1, 1):   # dimples
            w = 0.1 if kind == "open" else 0.112
            pts = []
            for t in (0.0, 0.5, 1.0):
                q, qn = body.bvh.find_nearest(p + U * sx * (w + 0.004 + 0.012 * t) + V * (-0.008 + 0.024 * t))[:2]
                pts.append(q + qn * 0.004)
            rounded_tube(a, pts, 0.0055, hp.mix(cream, "WickMouth", 0.35), sides=6)
    elif kind == "small":
        pts = []
        for i in range(7):
            t = math.radians(205 + 130 * i / 6)
            q, qn = body.surf(0.02 + math.cos(t) * 0.055, my + 0.035 + math.sin(t) * 0.04)
            pts.append(q + qn * 0.005)
        rounded_tube(a, pts, 0.009, "WickMouth", sides=7)
    else:   # v1: a stiff painted smile
        pts = []
        for x, y in ((-0.08, 0.012), (-0.07, 0.0), (-0.03, -0.004), (0.03, -0.004), (0.07, 0.0), (0.08, 0.012)):
            q, qn = body.surf(x, my + y)
            pts.append(q + qn * 0.004)
        rounded_tube(a, pts, 0.0055, "WickEye", sides=6)

    # ---- collar, bow tie, badge ----
    col_h = 0.5 if not v1 else 0.72
    sides = 32
    prof = [(-0.002, -0.028), (0.011, -0.03), (0.017, 0.03), (0.006, 0.034), (-0.004, 0.032)]
    rings = []
    for dr, dh in prof:
        c, T, X, Y = body.frame(col_h + dh)
        r = body.R(col_h + dh) + dr
        rings.append([c + X * r * math.cos(2 * math.pi * i / sides) + Y * r * body.depth * math.sin(2 * math.pi * i / sides)
                      for i in range(sides)])
    rings.append(rings[0])
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings[:-1]]
    m = len(vs)
    for k in range(m):
        l2 = (k + 1) % m
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((vs[k][i], vs[k][j], vs[l2][j], vs[l2][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    _mk(a, bm, "WickGlove" if not v1 else "V1Glove", smooth=False)
    c, T, X, Y = body.frame(col_h)
    for sx in (-1, 1):   # the collar's two points, folded down over the chest
        p0, n0 = body.surf(sx * 0.03, col_h + 0.03)
        p1, n1 = body.surf(sx * 0.165, col_h + 0.032)
        p2, n2 = body.surf(sx * 0.1, col_h - 0.085)
        q = [p0 + n0 * 0.018, p1 + n1 * 0.02, p2 + n2 * 0.03]
        slab(a, q, 0.006, "WickGlove" if not v1 else "V1Glove")
    tie_h = col_h - 0.035
    p, n = body.surf(0.0, tie_h)
    F = face_frame(n, body.frame(tie_h)[1])
    tc = p + F.col[2] * 0.04
    tw = 0.12 if not v1 else 0.075
    for sx in (-1, 1):   # wings: pinched at the knot, fat at the ends
        rings = []
        for i in range(7):
            t = i / 6
            xh = sx * (0.012 + (tw - 0.012) * t)
            hh = 0.018 + 0.03 * math.sin(min(1.0, t * 1.15) * math.pi * 0.5) ** 1.3 if not v1 else 0.012 + 0.02 * t
            dd = 0.016 + 0.006 * t
            cen = tc + F.col[0] * xh - F.col[2] * 0.004 * t * t + F.col[1] * (0.004 * sx * t)
            ring = []
            for j in range(10):
                ang = 2 * math.pi * j / 10
                ring.append(cen + F.col[1] * hh * math.sin(ang) + F.col[2] * dd * math.cos(ang) * (0.8 + 0.2 * abs(math.sin(ang))))
            rings.append(ring)
        ob = loft(a, rings, tie_c, smooth=True)
    ellipsoid(a, tc + F.col[2] * 0.008, (0.026, 0.028, 0.026), hp.shade(tie_c, 0.88), rot=F, sides=12, rings=7)
    a.badge = None
    if not v1:
        bh = 0.33
        p, n = body.surf(0.135, bh)
        F = face_frame(n, body.frame(bh)[1])
        R_, U_, N_ = F.col[0], F.col[1], F.col[2]
        o = p + N_ * 0.004

        def rect(w, h, d):
            return [o + N_ * d + R_ * x + U_ * y for x, y in wa.rounded_rect(-w / 2, -h / 2, w / 2, h / 2, 0.012, 2)]
        slab(a, rect(0.142, 0.084, -0.001), 0.004, "WickGold")
        slab(a, rect(0.13, 0.072, 0.0), 0.01, "WickNavy")
        front = o + N_ * 0.005
        text_box(a, ["MR. WICK"], STENCIL, (-0.056, 0.002, 0.056, 0.026), front, R_, U_, LAYER, "WickGold", label="badge")
        text_box(a, ["EMPLOYEE", "OF THE MONTH"], PAPER, (-0.052, -0.03, 0.052, -0.004), front, R_, U_, LAYER,
                 "WickCream", lead=0.25, label="badge")
        # a little gold star on the pin
        star = []
        for i in range(10):
            ang = math.pi / 2 + math.pi * i / 5
            rr = 0.012 if i % 2 == 0 else 0.005
            star.append((-0.073 + math.cos(ang) * rr, 0.03 + math.sin(ang) * rr))
        slab(a, [o + N_ * 0.009 + R_ * x + U_ * y for x, y in star], 0.004, "WickGold")
        a.badge = (o, R_, U_, N_)

    # ---- arms and gloves ----
    sh = 0.452 if not v1 else 0.64
    for arm in P["arms"] if not v1 else V1_ARMS:
        side = arm["side"]
        c, T, X, Y = body.frame(sh)
        shoulder = c + X * side * body.R(sh) * (0.93 if not v1 else 0.8)
        arm_c = hp.mix(cream, warm, 0.1)
        if not v1:   # a soft round shoulder that rises out of the body's side, just under the collar
            ellipsoid(a, shoulder + Vector((0, 0, 0.004)), (0.062, 0.064, 0.066), arm_c, sides=14, rings=9)
        pts = [shoulder + Vector(p) * (1.0 if not v1 else 1.05) for p in arm["path"]]
        path = catmull(pts, 4)
        n = len(path)
        r0, r1 = (0.056, 0.045) if not v1 else (0.03, 0.026)
        radii = [r0 + (r1 - r0) * (i / (n - 1)) ** 0.7 for i in range(n)]
        rounded_tube(a, path, radii, hp.mix(cream, warm, 0.1), sides=10, tip=False, base=True)
        wrist = path[-1]
        fingers = Vector(arm.get("fingers") or (path[-1] - path[-2]))
        glove(a, arm["hand"], wrist + fingers.normalized() * 0.012, fingers, arm["back"], side, colour=glove_c,
              cuff_colour="WickCuff" if not v1 else hp.shade("V1Glove", 0.92), stitches=None if v1 else "WickNavy",
              s=1.12 if not v1 else 0.85)
        if arm.get("board"):   # the quota clipboard, held against the chest
            clipboard(a, body)

    # ---- the drips: thick, rounded, with beads ----
    if not v1:
        # Few drips, all clear of the face (the front +-0.65 rad) and of the slumped shoulder: the left side and the back.
        drips = [(-2.5, 0.27, 0.022, 0.007, None), (-3.0, 0.34, 0.026, -0.007, None), (2.7, 0.23, 0.02, 0.005, None),
                 (2.7 - 0.19, 0.12, 0.018, 0.0, 2.7), (2.15, 0.3, 0.024, -0.005, None), (1.85, 0.14, 0.018, 0.0, None)]
        if sweat:   # nervous: more drips, running further
            drips = [(th, L * 1.3, w, wb, m) for th, L, w, wb, m in drips] + [(-2.3, 0.16, 0.018, 0.0, None),
                                                                              (-2.78, 0.2, 0.02, 0.005, None)]
        for th, L, w, wb, mg in drips:
            drip3(a, body, th, L, w, wobble=wb, merge=mg)
        if sweat:   # sweat drops flying off the head
            for th, h, s_ in ((-2.6, 0.95, 0.024), (-0.4, 0.9, 0.02), (-2.9, 0.8, 0.016)):
                p, n = body.around(th, h)
                q = p + n * 0.09 + Vector((0, 0, 0.02))
                d = (n + Vector((0, 0, 0.9))).normalized()
                F = face_frame(-d.cross(Vector((0, 1, 0))).normalized() if abs(d.y) < 0.9 else Vector((1, 0, 0)), d)
                bm = bmesh.new()
                prof = [(0.0, -1.0), (0.7, -0.75), (1.0, -0.2), (0.75, 0.4), (0.35, 0.95), (0.0, 1.5)]
                ob = a.lathe(prof, colour="WickDrip", sides=10)
                ob.data.transform(Matrix.Translation(q) @ Matrix.Rotation(Vector((0, 0, 1)).angle(d), 4,
                                  Vector((0, 0, 1)).cross(d).normalized() if Vector((0, 0, 1)).cross(d).length > 1e-6 else Vector((1, 0, 0)))
                                  @ Matrix.Diagonal((s_, s_, s_, 1.0)))
                bm.free()

    # ---- hard hat with the flame through a hole ----
    if hat:
        hard_hat(a, body)

    if base:
        group_transform(a, i_start, Matrix.Translation((0, 0, base)))
        if hasattr(a, "flame_at"):
            a.flame_at = a.flame_at + Vector((0, 0, base))
    a.body = body
    if not build:
        return a
    a.collider((0, 0, (base + 1.35) / 2), (0.72, 0.6, base + 1.35))
    mark_keep(a)
    ob = a.build(ao=AO, ao_distance=0.35, ao_strength=0.45)
    apply_keep(ob)
    return ob


V1_ARMS = [dict(side=-1, path=[(0, 0, 0), (-0.09, -0.01, 0.06), (-0.17, -0.03, 0.17), (-0.21, -0.04, 0.3)], hand="flat",
                fingers=(-0.1, -0.05, 1), back=(0.2, 1, 0)),
           dict(side=1, path=[(0, 0, 0), (0.07, -0.01, -0.08), (0.09, -0.02, -0.2), (0.09, -0.03, -0.3)], hand="flat",
                fingers=(0.05, -0.05, -1), back=(1, 0, 0))]


def clipboard(a, body):
    """The quota clipboard held flat against the chest, tilted back a little."""
    h = 0.28
    p, n = body.surf(0.06, h)
    F = face_frame(n, body.frame(h)[1])
    R_, U_, N_ = F.col[0], F.col[1], F.col[2]
    tilt = Matrix.Rotation(math.radians(-10), 3, R_)
    U_, N_ = tilt @ U_, tilt @ N_
    o = p + N_ * 0.085

    def rect(x0, y0, x1, y1, d, r=0.012):
        return [o + N_ * d + R_ * x + U_ * y for x, y in wa.rounded_rect(x0, y0, x1, y1, r, 2)]
    slab(a, rect(-0.12, -0.16, 0.12, 0.16, 0.0), 0.012, "Clipboard")
    slab(a, [o + N_ * 0.0085 + R_ * x + U_ * y for x, y in [(-0.105, -0.145), (0.105, -0.145), (0.105, 0.12), (-0.105, 0.12)]],
         0.004, "WickGlove")
    slab(a, rect(-0.05, 0.11, 0.05, 0.165, 0.009, 0.01), 0.014, "Steel")
    front = o + N_ * 0.0105
    text_box(a, ["QUOTA"], STENCIL, (-0.085, 0.07, 0.085, 0.105), front, R_, U_, LAYER, "WickNavy", label="clip")
    for k in range(4):   # lines of figures, the last one circled in red
        y = 0.045 - k * 0.042
        flat(a, [[(-0.085, y - 0.004), (0.03 + (k % 2) * 0.03, y - 0.004), (0.03 + (k % 2) * 0.03, y + 0.004), (-0.085, y + 0.004)]],
             front, R_, U_, LAYER, "WickNavy")
    flat(a, wa.ring(wa.ellipse(0.0, -0.13, 0.075, 0.018, 14), 0.006), front, R_, U_, LAYER * 2, "YardRed")


def hard_hat(a, body):
    """A company hard hat on the melted top, tipped back a little, the flame through a hole in the crown."""
    H = body.H
    c, T, X, Y = body.frame(H)
    i0 = len(a.parts)
    prof = [(0.3, 0.0), (0.305, 0.014), (0.245, 0.024), (0.24, 0.075), (0.205, 0.16), (0.13, 0.215), (0.05, 0.232),
            (0.046, 0.222), (0.12, 0.2), (0.185, 0.15), (0.215, 0.075), (0.218, 0.012), (0.26, 0.006)]
    revolve(a, prof, "HatYellow", sides=24)
    # ridge from front to back, and a T&S plate on the front
    for sx in (-1, 1):
        pts = []
        for i in range(9):
            t = math.radians(-80 + 160 * i / 8)
            pts.append((sx * 0.025, -math.sin(t) * 0.2 * 1.0 * (1.0 if abs(t) < 1.3 else 1.0) * (0.98), 0.03 + math.cos(t) * 0.19))
        rounded_tube(a, [(x, y, z) for x, y, z in pts if math.hypot(x, y) > 0.05], 0.012, hp.shade("HatYellow", 0.92), sides=6)
    tilt = Matrix.Translation(c + T * (-0.035)) @ Matrix((X, Y, T)).transposed().to_4x4() @ \
        Matrix.Rotation(math.radians(-8), 4, 'X') @ Matrix.Rotation(math.radians(5), 4, 'Y')
    group_transform(a, i0, tilt)


def revolve(a, profile, colour, sides=12, smooth=True):
    """Spins a CLOSED (radius, z) outline around Z with no caps: a ring (a hole in the middle)."""
    bm = bmesh.new()
    rings = []
    for s in range(sides):
        ang = 2 * math.pi * s / sides
        rings.append([bm.verts.new((math.cos(ang) * r, math.sin(ang) * r, z)) for r, z in profile])
    m = len(profile)
    for s in range(sides):
        t = (s + 1) % sides
        for k in range(m):
            l2 = (k + 1) % m
            bm.faces.new((rings[s][k], rings[t][k], rings[t][l2], rings[s][l2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, smooth=smooth)


# =================================================================================================================
# Posters, the EXIT sign and the sticker: one mid-century print style (mr_wick_art.PRINT: navy, orange and mustard
# on cream, halftone dots, plates a little off register, worn paper). Fixed grid, so text never meets text:
#   speech bubble  z 0.615-0.805   "MR. WICK SAYS:" + the slogan (2 lines max)
#   figure box     z 0.135-0.585   Mr. Wick (and a prop on the right)
#   footer band    z 0.035-0.115   TALLOW & SONS + one small line
# Wall pieces: back on y = 0, front towards -y, origin at the bottom centre of the back.
# =================================================================================================================

PW, PH_, PF = 0.6, 0.85, 0.022   # poster width, height, frame width
INK = wa.PRINT


def _clock(cx, cz, r, hour=4):
    """A wall clock showing 'hour' o'clock: (key polys, face polys, detail polys)."""
    key = [wa.ellipse(cx, cz, r + 0.006, r + 0.006, 28)]
    face = [wa.ellipse(cx, cz, r, r, 28)]
    det = []
    for k in range(12):
        t = math.pi / 2 - 2 * math.pi * k / 12
        a0, a1 = r * (0.78 if k % 3 else 0.68), r * 0.9
        det += wa.ribbon_quads([(cx + math.cos(t) * a0, cz + math.sin(t) * a0), (cx + math.cos(t) * a1, cz + math.sin(t) * a1)],
                               r * (0.06 if k % 3 else 0.09))
    th = math.pi / 2 - 2 * math.pi * hour / 12
    det += wa.ribbon_quads([(cx, cz), (cx + math.cos(th) * r * 0.5, cz + math.sin(th) * r * 0.5)], r * 0.1, taper=0.6)
    det += wa.ribbon_quads([(cx, cz), (cx, cz + r * 0.74)], r * 0.07, taper=0.6)
    return key, face, det


def poster(name, pose, lines, sub, hat=False, sweat=None, defaced=False, clock=False, seed=101, frame=True):
    """A framed company poster. Returns the built object; prints the layout check."""
    del LAYOUT[:]
    a = Asset(name, seed)
    rng = a.rng
    W, H, F, D = PW, PH_, PF, 0.024
    if frame:
        for x0, z0, w, h in ((-W / 2, 0, W, F), (-W / 2, H - F, W, F), (-W / 2, F, F, H - 2 * F), (W / 2 - F, F, F, H - 2 * F)):
            a.box((w - 0.002, D, h - 0.002), (x0 + w / 2, -D / 2, z0 + h / 2), colour="WickNavy", bevel=0.005)
        a.box((W - 2 * F - 0.004, 0.004, H - 2 * F - 0.004), (0, -0.002, H / 2), colour="OilBlack", bevel=0.0)
        for sx in (-1, 1):
            for z in (F / 2, H - F / 2):
                a.cyl(0.006, 0.005, (sx * (W / 2 - F / 2), -D - 0.0015, z), rot=(90, 0, 0), colour="Steel", sides=6,
                      bevel=0.0, origin='center')
    yp = -0.007
    xl, xr, zb, zt = -W / 2 + F + 0.004, W / 2 - F - 0.004, F + 0.004, H - F - 0.004
    slab(a, [(xl, yp + 0.001, zb), (xr, yp + 0.001, zb), (xr, yp + 0.001, zt), (xl, yp + 0.001, zt)], 0.002, INK["paper"])
    O = (0, yp, 0)
    R, U = (1, 0, 0), (0, 0, 1)

    def L(n):
        return LAYER * n

    # Layer 1: sunburst rays (mustard) in the figure box, the navy footer band and the navy key line round the bubble.
    fx0, fz0, fx1, fz1 = xl + 0.016, 0.135, xr - 0.016, 0.585
    box_poly = [(fx0, fz0), (fx1, fz0), (fx1, fz1), (fx0, fz1)]
    art = wa.figure(pose, hat=hat, sweat=sweat)
    bx0, by0, bx1, by1 = art.bounds()
    room_x = (fx1 - fx0) * (0.62 if clock else 0.96)
    s = min((fz1 - fz0 - 0.01) / (by1 - by0), room_x / (bx1 - bx0))
    cx_fig = (fx0 + 0.01 + room_x / 2) if clock else (fx0 + fx1) / 2
    at = (cx_fig - (bx0 + bx1) / 2 * s, fz0 + 0.004 - by0 * s)
    face = Vector(art.marks["eyes"][0]).lerp(Vector(art.marks["eyes"][1]), 0.5)
    sun = (at[0] + face.x * s, at[1] + face.y * s)
    rays = []
    for i in range(0, 24, 2):
        t0, t1 = 2 * math.pi * i / 24 + 0.13, 2 * math.pi * (i + 1) / 24 + 0.13
        tri = [sun, (sun[0] + math.cos(t0) * 2, sun[1] + math.sin(t0) * 2), (sun[0] + math.cos(t1) * 2, sun[1] + math.sin(t1) * 2)]
        rays.append(wa.clip(wa.ccw(tri), box_poly))
    flat(a, rays, O, R, U, L(1), hp.mix(INK["paper"], INK["core"], 0.55))
    band = [(xl + 0.012, 0.035), (xr - 0.012, 0.035), (xr - 0.012, 0.115), (xl + 0.012, 0.115)]
    flat(a, [band], O, R, U, L(1), INK["key"])
    bub = wa.rounded_rect(xl + 0.016, 0.615, xr - 0.016, 0.805, 0.03, 4)
    tail_tip = (sun[0] + 0.12 * s / 0.28, min(fz1 + 0.012, sun[1] + 0.2))
    tail = [(sun[0] + 0.06, 0.62), (sun[0] + 0.15, 0.62), tail_tip]
    flat(a, [wa.offset_poly(bub, 0.006), wa.offset_poly(wa.ccw(tail), 0.006)], O, R, U, L(2), INK["key"])
    flat(a, [bub, wa.ccw(tail)], O, R, U, L(3), INK["paper"])

    # Layers 2-10: Mr. Wick (key line on 2, paper on 3, inks on 4 ...), slightly off register.
    top = put_art(a, art, INK, O, at, s, 2, misregister=(0.012, -0.009))
    LAYOUT.append(("figure", at[0] + bx0 * s, at[1] + by0 * s, at[0] + bx1 * s, at[1] + by1 * s))
    if clock:
        ccx, ccz, cr = fx1 - 0.085, 0.4, 0.068
        k_, f_, d_ = _clock(ccx, ccz, cr)
        flat(a, k_, O, R, U, L(2), INK["key"])
        flat(a, f_, O, R, U, L(3), INK["paper"])
        flat(a, d_, O, R, U, L(4), INK["key"])
        flat(a, [wa.ellipse(ccx, ccz, cr * 0.12, cr * 0.12, 10)], O, R, U, L(5), INK["flame"])
        LAYOUT.append(("clock", ccx - cr, ccz - cr, ccx + cr, ccz + cr))

    # Text (layer 3, navy on the bubble's paper; the footer knocked out in paper on the navy band).
    text_box(a, ["MR. WICK SAYS:"], PAPER, (xl + 0.05, 0.758, xr - 0.05, 0.788), O, R, U, L(4), INK["key"], label="says")
    text_box(a, lines, STENCIL, (xl + 0.045, 0.632, xr - 0.045, 0.748), O, R, U, L(4), INK["key"], lead=0.22, label="slogan")
    text_box(a, ["TALLOW & SONS"], STENCIL, (xl + 0.05, 0.077, xr - 0.05, 0.103), O, R, U, L(2), INK["paper"], label="brand")
    text_box(a, [sub], PAPER, (xl + 0.05, 0.047, xr - 0.05, 0.066), O, R, U, L(2), INK["paper"], label="sub")

    # Paper wear: scuffs and a fold, the ink lifted back to bare paper (the top printed layer).
    wear = []
    inner = [(xl, zb), (xr, zb), (xr, zt), (xl, zt)]
    for _ in range(26):
        side = rng.randrange(4)
        u = rng.uniform(0.0, 1.0)
        p = [(xl + (xr - xl) * u, zb + 0.004), (xr - 0.004, zb + (zt - zb) * u), (xl + (xr - xl) * u, zt - 0.004),
             (xl + 0.004, zb + (zt - zb) * u)][side]
        r = rng.uniform(0.004, 0.014)
        blob = [(p[0] + math.cos(t) * r * rng.uniform(0.6, 1.3), p[1] + math.sin(t) * r * rng.uniform(0.6, 1.3))
                for t in (2 * math.pi * k / 9 for k in range(9))]
        wear.append(wa.clip(wa.ccw(blob), inner))
    zf = H * 0.47 + rng.uniform(-0.01, 0.01)
    for k in range(18):   # the fold: a broken pale line where the ink cracked
        x0 = xl + (xr - xl) * k / 18 + rng.uniform(0, 0.006)
        if rng.random() < 0.75:
            wear += wa.ribbon_quads([(x0, zf + rng.uniform(-0.001, 0.001)), (x0 + (xr - xl) / 18 * rng.uniform(0.4, 0.9), zf)], 0.0016)
    wl = 2 + top + 1
    flat(a, wear, O, R, U, L(wl), hp.mix(INK["paper"], "#FFFFFF", 0.25))

    if defaced:   # eyes gouged to the paper, 'IT HEARS YOU' daubed across his body (clear of every line of print)
        scr = []
        er = art.marks["eye_r"]
        for ex, ey in art.marks["eyes"]:
            px, pz = at[0] + ex * s, at[1] + ey * s
            scr += wa.ribbon_quads(scribble(px, pz, er[0] * s * 1.25, er[1] * s * 1.15, 4, rng), 0.004, taper=0.4)
            for _ in range(4):
                x0 = px + rng.uniform(-er[0], er[0]) * s
                scr += wa.ribbon_quads([(x0, pz + er[1] * s * 1.6), (x0 + rng.uniform(-0.012, 0.012), pz - er[1] * s * 1.5)], 0.003,
                                       taper=0.3)
        flat(a, scr, O, R, U, L(wl + 1), "ScratchPale")
        q, bnd = scrawl("IT HEARS YOU", (cx_fig + 0.02, 0.215), 0.042, rng, angle=math.radians(7), width=0.16, drips=5,
                        drip_len=(0.4, 1.0))
        flat(a, q, O, R, U, L(wl + 2), "DriedLight" if "DriedLight" in hp.PALETTE else "#6B2416")
        LAYOUT.append(("scrawl", *bnd))
    texts = [b for b in LAYOUT if not b[0].startswith(("figure", "scrawl", "clock"))]
    bad = overlaps(texts) + [(t[0], o[0]) for t in texts for o in LAYOUT if o[0].startswith(("figure", "scrawl", "clock"))
                             for _ in [0] if overlaps([t, o])]
    print(f"[layout] {name}: {'OK, no text overlaps' if not bad else bad}")
    pre = a.audit(False)
    print(f"[audit] {name}: {pre} coplanar pairs before resolve")
    return a.build(ao=False)   # flat wall piece: AO would only darken the sheet from its corners


def exit_sign(name, seed=111):
    """Old plant signage: an enamelled steel EXIT plate with Mr. Wick v1 pointing the way. Faded, chipped."""
    del LAYOUT[:]
    a = Asset(name, seed)
    rng = a.rng
    W, H = 0.8, 0.3
    a.box((W, 0.012, H), (0, -0.006, H / 2), colour=hp.shade(wa.VINTAGE["tie"], 0.95), bevel=0.006, rust=0.25)
    for sx in (-1, 1):
        a.cyl(0.008, 0.006, (sx * (W / 2 - 0.022), -0.0135, H - 0.022), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0,
              origin='center')
        a.cyl(0.008, 0.006, (sx * (W / 2 - 0.022), -0.0135, 0.022), rot=(90, 0, 0), colour="Steel", sides=6, bevel=0.0,
              origin='center')
    O, R, U = (0, -0.012, 0), (1, 0, 0), (0, 0, 1)
    pal = dict(wa.VINTAGE)
    inner = wa.rounded_rect(-W / 2 + 0.035, 0.035, W / 2 - 0.035, H - 0.035, 0.02, 3)
    flat(a, wa.ring(inner, 0.008), O, R, U, LAYER, pal["paper"])
    art = wa.figure("point", version="v1")
    bx0, by0, bx1, by1 = art.bounds()
    s = (H - 0.08) / (by1 - by0)
    at = (W / 2 - 0.05 - bx1 * s, 0.045 - by0 * s)
    # the figure's plate: a cream panel behind him (so the pale wax reads on the teal enamel)
    panel = wa.rounded_rect(at[0] + bx0 * s - 0.012, 0.045, W / 2 - 0.045, H - 0.045, 0.015, 3)
    flat(a, [panel], O, R, U, LAYER, hp.mix(pal["paper"], pal["tie"], 0.2))
    top = put_art(a, art, pal, O, at, s, 2)
    LAYOUT.append(("figure", at[0] + bx0 * s, at[1] + by0 * s, at[0] + bx1 * s, at[1] + by1 * s))
    x_text1 = at[0] + bx0 * s - 0.025
    text_box(a, ["EXIT"], STENCIL, (-W / 2 + 0.16, 0.115, x_text1, 0.25), O, R, U, LAYER * 2, pal["paper"], label="exit")
    arrow = [(-W / 2 + 0.05, 0.18), (-W / 2 + 0.115, 0.245), (-W / 2 + 0.115, 0.205), (-W / 2 + 0.15, 0.205),
             (-W / 2 + 0.15, 0.155), (-W / 2 + 0.115, 0.155), (-W / 2 + 0.115, 0.115)]
    flat(a, [wa.ccw(arrow)], O, R, U, LAYER * 2, pal["flame"])
    LAYOUT.append(("arrow", -W / 2 + 0.05, 0.115, -W / 2 + 0.15, 0.245))
    text_box(a, ["THIS WAY, FRIENDS!"], PAPER, (-W / 2 + 0.05, 0.055, x_text1, 0.09), O, R, U, LAYER * 2, pal["paper"],
             label="sub")
    # Age: enamel chipped to bare rust along the edges and round the bolts (the top layer).
    chips = []
    for _ in range(30):
        side = rng.randrange(4)
        u = rng.uniform(0.02, 0.98)
        p = [(-W / 2 + W * u, 0.008), (W / 2 - 0.008, H * u), (-W / 2 + W * u, H - 0.008), (-W / 2 + 0.008, H * u)][side]
        r = rng.uniform(0.003, 0.011)
        chips.append(wa.clip(wa.ccw([(p[0] + math.cos(t) * r * rng.uniform(0.5, 1.3), p[1] + math.sin(t) * r * rng.uniform(0.5, 1.3))
                                     for t in (2 * math.pi * k / 8 for k in range(8))]),
                             [(-W / 2 + 0.002, 0.002), (W / 2 - 0.002, 0.002), (W / 2 - 0.002, H - 0.002), (-W / 2 + 0.002, H - 0.002)]))
    flat(a, chips, O, R, U, LAYER * (2 + top + 1), "Rust")
    bad = overlaps(LAYOUT)
    print(f"[layout] {name}: {'OK, no text overlaps' if not bad else bad}")
    print(f"[audit] {name}: {a.audit(False)} coplanar pairs before resolve")
    return a.build(ao=False)


def sticker(name, seed=121, r=0.05, pose="wave", scratched=False):
    """A small die-cut company sticker: navy disc, cream face, Mr. Wick's head and flame, 'T&S' under him."""
    a = Asset(name, seed)
    O, R, U = (0, -0.0007, 0), (1, 0, 0), (0, 0, 1)     # the sticker paper's front face
    slab(a, [(x, -0.0004, z) for x, z in wa.ellipse(0, r, r, r, 32)], 0.0006, wa.COLOUR["paper"])
    flat(a, [wa.ellipse(0, r, r - 0.0025, r - 0.0025, 32)], O, R, U, LAYER, wa.COLOUR["badge"])
    art = wa.figure(pose, head=True)
    bx0, by0, bx1, by1 = art.bounds()
    s = (r * 1.5) / (by1 - by0)
    at = (-(bx0 + bx1) / 2 * s, r * 0.32 - by0 * s)
    keep = [(l, rr, p) for l, rr, p in art.items if rr != "shade"]   # small: no print dots
    art.items = keep
    top = put_art(a, art, wa.COLOUR, O, at, s, 2)
    text_box(a, ["T&S"], STENCIL, (-r * 0.3, r * 0.1, r * 0.3, r * 0.27), O, R, U, LAYER * 2, wa.COLOUR["paper"], label="ts")
    if scratched:   # the airlock one: somebody scraped the face off with a key (the only horror aboard)
        rng = a.rng
        cx, cy = 0.0, r * 1.06
        bare, gashes = [], []
        for i in range(8):      # parallel scrapes down to the bare paper: side by side, never overlapping
            y = cy + (i - 3.5) * 0.115 * r
            x0, x1 = -rng.uniform(0.38, 0.5) * r, rng.uniform(0.38, 0.5) * r
            bare += wa.ribbon_quads([(x0, y + 0.1 * r), (x1, y - 0.06 * r)], 0.082 * r, 0.6)
        for i in range(4):      # deeper gouges across them
            x = (i - 1.5) * 0.2 * r + rng.uniform(-0.04, 0.04) * r
            gashes += wa.ribbon_quads([(x - 0.12 * r, cy + 0.5 * r), (x + 0.1 * r, cy - 0.5 * r)], 0.022 * r, 0.7)
        flat(a, bare, O, R, U, LAYER * 6, wa.COLOUR["paper"])
        flat(a, gashes, O, R, U, LAYER * 7, "Scratch")
    print(f"[audit] {name}: {a.audit(False)} coplanar pairs before resolve")
    return a.build(ao=False)


POSTERS = {
    "poster_welcome": dict(pose="wave", lines=["WELCOME TO", "DROSS!"], sub="EVERY GRAM FEEDS A FAMILY"),
    "poster_safety": dict(pose="thumbsup", hat=True, lines=["SAFETY IS A", "FAMILY VALUE"], sub="HARD HATS ON IN ALL WORK ZONES"),
    "poster_quiet": dict(pose="shh", lines=["QUIET ZONE,", "PLEASE!"], sub="LOUD NOISES DISTURB THE WILDLIFE"),
    "poster_quota": dict(pose="clipboard", lines=["YOUR QUOTA", "IS A GOAL!"], sub="(IT IS ALSO A THREAT.)"),
    "poster_launch": dict(pose="salute", sweat=True, clock=True, lines=["WE LAUNCH", "AT 04:00!"], sub="NO EXCEPTIONS. THANKS, TEAM!"),
    "poster_quiet_defaced": dict(pose="shh", defaced=True, lines=["QUIET ZONE,", "PLEASE!"], sub="LOUD NOISES DISTURB THE WILDLIFE"),
}


def wall(kind="ship"):
    a = Asset("_wall_" + kind, 5)
    if kind == "ship":
        a.box((2.4, 0.2, 2.2), (0, 0.1, -0.5), colour=hp.mix("Steel", "CompanyWhite", 0.35), origin='bottom', bevel=0.01)
        for z in (-0.2, 1.15):
            a.box((2.4, 0.03, 0.05), (0, -0.015, z), colour=hp.mix("Steel", "Gunmetal", 0.4), bevel=0.004)
    elif kind == "plant":
        a.box((2.4, 0.25, 2.2), (0, 0.125, -0.8), colour=hp.mix("Concrete", "Dust", 0.35), origin='bottom', bevel=0.02, dent=0.02)
    else:   # a locker door for the sticker
        a.box((0.5, 0.1, 0.5), (0, 0.05, -0.2), colour="YardTeal", origin='bottom', bevel=0.004, rust=0.1)
    return a.build(ao=False)


# =================================================================================================================
# Main
# =================================================================================================================

def ortho_cam(name, centre, width, yaw=0.0):
    cd = bpy.data.cameras.new(name)
    cd.type = 'ORTHO'
    cd.ortho_scale = width
    cam = hp.link(bpy.data.objects.new(name, cd))
    c = Vector(centre)
    cam.location = c + Vector((math.sin(math.radians(yaw)), -math.cos(math.radians(yaw)), 0)) * 5
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    return cam


def art_sheet():
    """All poses as flat print artwork side by side (a review sheet, not a game asset)."""
    a = Asset("art_sheet", 3)
    a.box((9.6, 0.01, 2.6), (3.6, 0.006, 0.9), colour=wa.PRINT["paper"], bevel=0.0)
    poses = ["idle", "wave", "thumbsup", "point", "shh", "clipboard", "salute"]
    for i, pose in enumerate(poses):
        art = wa.figure(pose)
        put_art(a, art, wa.PRINT, (0, 0, 0), (i * 1.2, 0.2), 0.75, 1, misregister=(0.006, -0.004))
    for i, (kw) in enumerate([dict(version="v1", pose="point"), dict(pose="thumbsup", hat=True),
                              dict(pose="wave", snuffed=True), dict(pose="wave", head=True)]):
        art = wa.figure(**kw)
        put_art(a, art, wa.PRINT if kw.get("version") != "v1" else wa.VINTAGE, (0, 0, 0), (i * 1.4 + 0.2, -1.2 + 0.2), 0.75, 1)
    return a.build(ao=False)


JOBS = {}


def job(name):
    def deco(fn):
        JOBS[name] = fn
        return fn
    return deco


def place(ob, loc, yaw=0.0):
    c = ob.copy()
    c.name = ob.name + "_copy"
    c.location = loc
    c.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(c)
    c.hide_render = False
    return c


def statue(name, snuffed=False, seed=95):
    """The ramp statue: modern Mr. Wick waving, on a small octagonal base with a brass plaque."""
    a = Asset(name, seed)
    PH = 0.19
    plinth = a.lathe([(0, 0), (0.4, 0), (0.4, 0.028), (0.384, 0.042), (0.384, 0.152), (0.4, 0.166), (0.4, PH), (0, PH)],
                     rot=(0, 0, 22.5), colour="WickNavy", sides=8, smooth=False)
    recolour(plinth, hp.shade("WickNavy", 0.8), lambda c, n: c.z < 0.03)
    revolve(a, [(0.381, 0.118), (0.39, 0.118), (0.39, 0.134), (0.381, 0.134)], "WickCream", sides=8, smooth=False)
    for p in a.parts[-1:]:
        p.data.transform(Matrix.Rotation(math.radians(22.5), 4, 'Z'))
    yf = -0.384 * math.cos(math.radians(22.5))
    a.box((0.3, 0.008, 0.088), (0, yf - 0.002, 0.08), colour="WickGold", bevel=0.002)
    py = yf - 0.006
    text_box(a, ["MR. WICK SAYS:"], STENCIL, (-0.12, 0.095, 0.12, 0.115), (0, py, 0), (1, 0, 0), (0, 0, 1), LAYER,
             "WickNavy", label="plaque")
    text_box(a, ["NO WASTE"], STENCIL, (-0.125, 0.046, 0.125, 0.085), (0, py, 0), (1, 0, 0), (0, 0, 1), LAYER,
             "WickNavy", label="plaque")
    for sx in (-1, 1):
        a.cyl(0.0045, 0.004, (sx * 0.138, py - 0.001, 0.08), rot=(90, 0, 0), colour=hp.shade("WickGold", 0.75), sides=6,
              bevel=0.0, origin='center')
    character(name, "wave", snuffed=snuffed, base=PH, a=a, build=False)
    a.collider((0, 0, 0.8), (0.8, 0.8, 1.6))
    mark_keep(a)
    ob = a.build(ao=AO, ao_distance=0.35, ao_strength=0.45)
    apply_keep(ob)
    ob["flame_at"] = tuple(getattr(a, "flame_at", Vector((0, 0, 0))))
    return ob


def frame_render(ob, name, yaw, pitch=8.0, lens=50.0, margin=1.12, fog=None):
    bpy.context.view_layer.update()
    cam = hp.frame(ob, yaw=yaw, pitch=pitch, lens=lens, margin=margin)
    d = (cam.location - ob.matrix_world.translation).length
    hp.set_fog(*(fog or (d * 1.8, d * 9.0, 0.6)))
    hp.render(cam, os.path.join(OUT, name + ".png"))
    return cam


def solo(obs, keep):
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and o.name != "Ground":
            o.hide_render = o not in keep


@job("statue")
def _statue():
    ob = statue("wick_statue")
    solo(None, [ob])
    frame_render(ob, "statue_front", 22, margin=0.85)
    frame_render(ob, "statue_side", 78, margin=0.85)
    cam = hp.camera("Cam_Face", (0.0, -0.2, 0.19 + 0.74), 1.05, yaw=14, pitch=4, lens=50)
    hp.set_fog(8.0, 40.0, 0.5)
    hp.render(cam, os.path.join(OUT, "statue_face.png"))
    frame_render(ob, "statue_back", 205, pitch=10, margin=0.85)
    cam = hp.camera("Cam_Melt", (0.12, 0.0, 0.19 + 0.86), 1.6, yaw=75, pitch=14, lens=50)
    hp.set_fog(8.0, 40.0, 0.5)
    hp.render(cam, os.path.join(OUT, "statue_melt.png"))
    cam = hp.camera("Cam_Drips", (-0.12, 0.05, 0.19 + 0.8), 1.4, yaw=-125, pitch=14, lens=50)
    hp.render(cam, os.path.join(OUT, "statue_drips.png"))
    return [ob]


DUSK = dict(light=(1.0, 0.62, 0.36), shadow=(0.26, 0.22, 0.34), haze="#3E2420", sky_top="#24161A", fog=(4.0, 24.0, 0.95),
            sun_colour=(1.0, 0.36, 0.22), sun_energy=0.15, sun_elevation=4, world=0.22)


@job("statue_dusk")
def _statue_dusk():
    ob = statue("wick_statue_dusk")
    solo(None, [ob])
    d = bpy.data.lights.new("Flame", 'POINT')
    d.energy, d.color, d.shadow_soft_size = 60.0, (1.0, 0.62, 0.3), 0.03
    lo = hp.link(bpy.data.objects.new("Flame", d))
    lo.location = Vector(ob["flame_at"]) + Vector((0, 0, 0.02))
    hp.set_mood(**DUSK)
    cam = hp.camera("Cam_Dusk", (0.0, 0.0, 1.0), 2.4, yaw=-18, pitch=4, lens=45)
    hp.render(cam, os.path.join(OUT, "statue_dusk.png"))
    lo.hide_render = True
    hp.set_mood(light=(1.0, 0.86, 0.7), shadow=(0.5, 0.46, 0.56), haze="Haze", sky_top=hp.shade("Haze", 0.72),
                fog=(25.0, 140.0, 0.85), sun_colour=(1.0, 1.0, 1.0), sun_energy=3.5, sun_elevation=28.0, world=1.0)   # back to daylight
    return [ob]


@job("statue_snuffed")
def _statue_snuffed():
    ob = statue("wick_statue_snuffed", snuffed=True)
    solo(None, [ob])
    frame_render(ob, "statue_snuffed", 28, margin=0.85)
    return [ob]


@job("turnaround")
def _turnaround():
    ob = character("wick_idle", "idle")
    copies = []
    for i, yaw in enumerate((0, 45, 90, 135, 180)):
        copies.append(place(ob, ((i - 2) * 0.95, 0, 0), yaw))
    ob.hide_render = True
    solo(None, copies)
    bpy.context.view_layer.update()
    cam = ortho_cam("Cam_Turn", (0, 0, 0.66), 5.0)
    cam.location.z += 0.0
    hp.set_fog(30.0, 90.0, 0.4)
    hp.render(cam, os.path.join(OUT, "turnaround.png"))
    return copies + [ob]


POSE_CAM = {"wave": 20, "thumbsup": 18, "point": -12, "shh": 22, "clipboard": 16, "salute": -18}


@job("poses")
def _poses():
    obs = []
    for pose, yaw in POSE_CAM.items():
        ob = character("wick_" + pose, pose)
        solo(None, [ob])
        frame_render(ob, "pose_" + pose, yaw, margin=0.85)
        obs.append(ob)
        ob.hide_render = True
    return obs


@job("hardhat")
def _hardhat():
    ob = character("wick_hardhat", "thumbsup", hat=True)
    solo(None, [ob])
    frame_render(ob, "pose_hardhat", 18, margin=0.85)
    return [ob]


@job("v1")
def _v1():
    v1 = character("wick_v1", "idle", version="v1")
    mod = character("wick_modern", "wave")
    a = place(v1, (-0.45, 0, 0), 0)
    b = place(mod, (0.45, 0, 0), 0)
    v1.hide_render = mod.hide_render = True
    solo(None, [a, b])
    bpy.context.view_layer.update()
    cam = hp.camera("Cam_V1", (0, 0, 0.72), 3.6, yaw=10, pitch=6, lens=50)
    hp.set_fog(20.0, 80.0, 0.5)
    hp.render(cam, os.path.join(OUT, "v1_vs_modern.png"))
    solo(None, [v1])
    v1.hide_render = False
    frame_render(v1, "v1_figure", 20, margin=0.85)
    return [v1, mod, a, b]


def wall_render(ob, kind, name, yaw=8.0, pitch=2.0, lens=50.0, margin=1.0, z=1.2):
    # Flat print: no preview ink lines (they would outline every halftone dot; the game's ink pass doesn't).
    bpy.context.scene.render.use_freestyle = False
    bk = wall(kind)
    ob.location = (0, 0, z)
    bk.location = (0, 0, z)
    solo(None, [ob, bk])
    bpy.context.view_layer.update()
    cam = hp.frame(ob, yaw=yaw, pitch=pitch, lens=lens, margin=margin)
    d = (cam.location - ob.location).length
    hp.set_fog(d * 2.0, d * 10.0, 0.5)
    hp.render(cam, os.path.join(OUT, name + ".png"))
    bk.hide_render = True
    bpy.context.scene.render.use_freestyle = True
    return bk


@job("posters")
def _posters():
    obs = []
    for name, kw in POSTERS.items():
        ob = poster(name, **kw)
        obs += [ob, wall_render(ob, "ship", name, yaw=(-7 if "quiet" in name else 7))]
        ob.hide_render = True
    return obs


@job("exit_sign")
def _exit():
    ob = exit_sign("sign_exit_v1")
    bk = wall_render(ob, "plant", "sign_exit_v1", yaw=-10, margin=1.1, z=1.9)
    return [ob, bk]


@job("sticker")
def _sticker():
    ob = sticker("sticker_wick")
    bk = wall_render(ob, "locker", "sticker", yaw=12, pitch=6, lens=60, margin=1.2, z=1.0)
    ob.hide_render = True
    bk.hide_render = True
    ob2 = sticker("airlock_sticker_scratched", seed=123, scratched=True)
    bk2 = wall_render(ob2, "locker", "sticker_scratched", yaw=12, pitch=6, lens=60, margin=1.2, z=1.0)
    return [ob, bk, ob2, bk2]


@job("art_poses3d")
def _poses3d():
    obs = []
    poses = ["idle", "wave", "thumbsup", "point", "shh", "clipboard", "salute"]
    for i, pose in enumerate(poses):
        ob = character("wick_" + pose, pose)
        ob.location = ((i - 3) * 0.95, 0, 0)
        obs.append(ob)
    ob = character("wick_v1", "idle", version="v1")
    ob.location = (3.8, 0, 0)
    obs.append(ob)
    bpy.context.view_layer.update()
    hp.set_fog(30.0, 90.0, 0.5)
    cam = hp.camera("Cam_Poses", (0.2, 0, 0.72), 7.6, yaw=12, pitch=6, lens=50)
    hp.render(cam, os.path.join(OUT, "art_poses3d.png"))
    cam = hp.camera("Cam_Poses2", (0.2, 0, 0.72), 7.6, yaw=-40, pitch=6, lens=50)
    hp.render(cam, os.path.join(OUT, "art_poses3d_b.png"))
    return obs


@job("art_sheet")
def _art_sheet():
    ob = art_sheet()
    cam = ortho_cam("Cam_Art", (3.6, 0, 0.35), 9.2)
    hp.render(cam, os.path.join(OUT, "art_sheet.png"))
    return [ob]


FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Dross")


def export_all():
    """Mr. Wick for the game: the ramp statue (lit and snuffed), the six posters, the EXIT sign and the stickers. Wall
    pieces have their back on y = 0. Collision boxes go into colliders_kit.json (merged with the kit's)."""
    built = []
    for fn in (lambda: statue("wick_statue"), lambda: statue("wick_statue_snuffed", snuffed=True),
               lambda: exit_sign("sign_exit_v1"), lambda: sticker("sticker_wick"),
               lambda: sticker("airlock_sticker_scratched", seed=123, scratched=True)):
        built.append(fn())
    for name, kw in POSTERS.items():
        built.append(poster(name, **kw))
    built = [ob for ob in built if not ONLY or ob.name in ONLY]   # only=a,b exports just those
    os.makedirs(FBX, exist_ok=True)
    for ob in built:
        hp.export_fbx(ob, os.path.join(FBX, ob.name + ".fbx"))
        d = ob.dimensions
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        print(f"[export] {ob.name}: {d.x:.3f} x {d.y:.3f} x {d.z:.3f} m, {tris} tris, boxes {len(hp.COLLIDERS.get(ob.name, []))}")
    hp.merge_colliders(os.path.join(FBX, "colliders_kit.json"), [ob.name for ob in built])
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    hp.setup_look()
    hp.ground(600.0, lumps=0.0)
    if "export" in ARGS:
        export_all()
        return
    for name, fn in JOBS.items():
        if ONLY and name not in ONLY:
            continue
        if not ONLY and name.startswith("art_"):
            continue
        print("job", name)
        obs = fn()
        for ob in obs or []:
            ob.hide_render = True
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")


if __name__ == "__main__":
    main()
