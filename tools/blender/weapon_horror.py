"""
Horror-layer helpers shared by the weapon scripts (weapon_severance.py = Combat Knife, weapon_notary.py = Service
Pistol). Brief: docs/art/HORROR-LAYER.md, narrowed by docs/WORLD-BIBLE.md section 5 (no handprints, no tally marks,
wax only where it has a story; player gear carries intact, cheerful Mr. Wick stickers).

Everything here returns plain bmesh solids in the caller's units (the knife works at 10x, the pistol in metres), so
each script keeps its own scale, parts and audit. Nothing is ever laid flush on top of another surface:
  - stickers are thin slabs UNIONED into the host part with an exact boolean (one closed surface, no hidden face
    under them); their artwork is a constrained Delaunay partition of the slab's top face, and every face keeps a
    "design" integer attribute (the boolean propagates it) so the art can be painted after the host's own paint;
  - drips and lumps are domed solids sunk into their host (their facets never lie parallel to it);
  - peeled sticker corners are separate flaps bent well away from the surface.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.geometry import delaunay_2d_cdt

import hp

# -------------------------------------------------------------------------------------------------------------
# Colours (HORROR-LAYER section 1, display sRGB)
# -------------------------------------------------------------------------------------------------------------
FRESH = "#E9DFBE"        # fresh tallow
AGED = "#D6C48A"         # aged / yellowed tallow
DIRTY = "#A89468"        # dirty tallow
GREASE = "#7A6A48"       # grease sheen on fresh drips
SOOT = "#2A2420"
TOOTH = "#E7E0CB"
ROOT = "#B9AE92"
PAPER = "#D9D1BF"        # sticker paper edge / backing
SCRAPE = "#C4BAA6"       # sticker paper scraped to fibre

DESIGN = "design"        # the face attribute that carries sticker artwork through booleans
SIDE = 999               # design value for a sticker's cut edge


def V2(x, y):
    return Vector((x, y))


def circle(cx, cy, r, n, start=90.0, squash=1.0):
    """A CCW polygon around (cx, cy)."""
    return [(cx + math.cos(math.radians(start + 360.0 * k / n)) * r,
             cy + math.sin(math.radians(start + 360.0 * k / n)) * r * squash) for k in range(n)]


def clip_halfplane(poly, a, b, c):
    """Keeps the part of a convex/concave polygon where a*x + b*y <= c (Sutherland-Hodgman, one edge)."""
    out = []
    n = len(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        fp, fq = a * p[0] + b * p[1] - c, a * q[0] + b * q[1] - c
        if fp <= 0:
            out.append(p)
        if (fp < 0 < fq) or (fq < 0 < fp):
            t = fp / (fp - fq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def stroke(p0, p1, w0, w1=None):
    """A tapered quad from p0 to p1 (a scratch, a gouge)."""
    w1 = w0 if w1 is None else w1
    d = V2(p1[0] - p0[0], p1[1] - p0[1]).normalized()
    nx, ny = -d.y, d.x
    return [(p0[0] - nx * w0 / 2, p0[1] - ny * w0 / 2), (p1[0] - nx * w1 / 2, p1[1] - ny * w1 / 2),
            (p1[0] + nx * w1 / 2, p1[1] + ny * w1 / 2), (p0[0] + nx * w0 / 2, p0[1] + ny * w0 / 2)]


def ccw(poly):
    a = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
            for i in range(len(poly)))
    return poly if a > 0 else list(reversed(poly))


# -------------------------------------------------------------------------------------------------------------
# Stencil glyphs (3 wide x 5 tall, few vertices; stencil gaps stand in for counters)
# -------------------------------------------------------------------------------------------------------------
GLYPHS = {
    "A": [[(0, 0), (1, 0), (1, 1.8), (1.35, 1.8), (1.35, 2.7), (1, 2.7), (1, 4), (1.35, 4), (1.35, 5), (0.7, 5),
           (0, 4.3)],
          [(3, 0), (3, 4.3), (2.3, 5), (1.65, 5), (1.65, 4), (2, 4), (2, 2.7), (1.65, 2.7), (1.65, 1.8), (2, 1.8),
           (2, 0)]],
    "D": [[(0, 0), (1, 0), (1, 5), (0, 5)],
          [(1.3, 0), (2.4, 0), (3, 0.6), (3, 4.4), (2.4, 5), (1.3, 5), (1.3, 4), (2, 4), (2, 1), (1.3, 1)]],
    "E": [[(0, 0), (3, 0), (3, 1), (1, 1), (1, 2), (2.4, 2), (2.4, 3), (1, 3), (1, 4), (3, 4), (3, 5), (0, 5)]],
    "H": [[(0, 0), (1, 0), (1, 2), (2, 2), (2, 0), (3, 0), (3, 5), (2, 5), (2, 3), (1, 3), (1, 5), (0, 5)]],
    "I": [[(1, 0), (2, 0), (2, 5), (1, 5)]],
    "L": [[(0, 0), (3, 0), (3, 1), (1, 1), (1, 5), (0, 5)]],
    "M": [[(0, 0), (0.9, 0), (0.9, 3.0), (1.5, 1.7), (2.1, 3.0), (2.1, 0), (3, 0), (3, 5), (2.2, 5), (1.5, 3.4),
           (0.8, 5), (0, 5)]],
    "N": [[(0, 0), (1, 0), (1, 2.8), (2, 0), (3, 0), (3, 5), (2, 5), (2, 2.2), (1, 5), (0, 5)]],
    "O": [[(0, 0.6), (0.6, 0), (1.3, 0), (1.3, 1), (1, 1), (1, 4), (1.3, 4), (1.3, 5), (0.6, 5), (0, 4.4)],
          [(1.7, 0), (2.4, 0), (3, 0.6), (3, 4.4), (2.4, 5), (1.7, 5), (1.7, 4), (2, 4), (2, 1), (1.7, 1)]],
    "R": [[(0, 0), (1, 0), (1, 5), (0, 5)],
          [(1.3, 5), (2.4, 5), (3, 4.4), (3, 3.0), (2.4, 2.4), (1.3, 2.4), (1.3, 3.3), (2, 3.3), (2, 4.1),
           (1.3, 4.1)],
          [(1.4, 2.1), (2.4, 2.1), (3, 0), (2, 0)]],
    "S": [[(0, 0), (2.4, 0), (3, 0.6), (3, 3), (1, 3), (1, 4), (3, 4), (3, 5), (0.6, 5), (0, 4.4), (0, 2), (2, 2),
           (2, 1), (0, 1)]],
    "T": [[(0, 5), (0, 4), (1, 4), (1, 0), (2, 0), (2, 4), (3, 4), (3, 5)]],
    "U": [[(0, 5), (0, 0.6), (0.6, 0), (2.4, 0), (3, 0.6), (3, 5), (2, 5), (2, 1), (1, 1), (1, 5)]],
    "!": [[(1, 1.6), (2, 1.6), (2.15, 5), (0.85, 5)], [(1, 0), (2, 0), (2, 0.9), (1, 0.9)]],
    "C": [[(0, 0.6), (0.6, 0), (3, 0), (3, 1), (1, 1), (1, 4), (3, 4), (3, 5), (0.6, 5), (0, 4.4)]],
    "W": [[(0, 5), (0.5, 0), (1.25, 0), (1.5, 1.8), (1.75, 0), (2.5, 0), (3, 5), (2.15, 5), (1.95, 2.0), (1.5, 4.3),
           (1.05, 2.0), (0.85, 5)]],
    "6": [[(0, 0.6), (0.6, 0), (1.3, 0), (1.3, 1), (1, 1), (1, 2), (1.3, 2), (1.3, 3), (1, 3), (1, 4), (3, 4), (3, 5),
           (0.6, 5), (0, 4.4)],
          [(1.7, 0), (2.4, 0), (3, 0.6), (3, 2.4), (2.4, 3), (1.7, 3), (1.7, 2), (2, 2), (2, 1), (1.7, 1)]],
    "0": [[(0, 0.6), (0.6, 0), (1.3, 0), (1.3, 1), (1, 1), (1, 4), (1.3, 4), (1.3, 5), (0.6, 5), (0, 4.4)],
          [(1.7, 0), (2.4, 0), (3, 0.6), (3, 4.4), (2.4, 5), (1.7, 5), (1.7, 4), (2, 4), (2, 1), (1.7, 1)]],
    "1": [[(1, 0), (2, 0), (2, 5), (1, 5), (0, 4), (1, 4)]],
    "8": [[(0, 0.6), (0.6, 0), (1.3, 0), (1.3, 1), (1, 1), (1, 2), (1.3, 2), (1.3, 3), (1, 3), (1, 4), (1.3, 4), (1.3, 5),
           (0.6, 5), (0, 4.4), (0, 2.8), (0.3, 2.5), (0, 2.2)],
          [(3, 0.6), (3, 2.2), (2.7, 2.5), (3, 2.8), (3, 4.4), (2.4, 5), (1.7, 5), (1.7, 4), (2, 4), (2, 3), (1.7, 3),
           (1.7, 2), (2, 2), (2, 1), (1.7, 1), (1.7, 0), (2.4, 0)]],
    "3": [[(0, 0), (2.4, 0), (3, 0.6), (3, 4.4), (2.4, 5), (0, 5), (0, 4), (2, 4), (2, 3), (0.8, 3), (0.8, 2), (2, 2),
           (2, 1), (0, 1)]],
    " ": [],
}
GLYPH_W = {" ": 1.6, "I": 3, "!": 3}


def text_polys(text, height, gap=0.8, centre=(0.0, 0.0)):
    """Glyph polygons for text, reading along +x, cap height 'height', centred on 'centre'."""
    u = height / 5.0
    widths = [GLYPH_W.get(ch, 3) for ch in text]
    total = sum(widths) + gap * (len(text) - 1)
    x0 = -total / 2
    out = []
    for ch, w in zip(text, widths):
        for poly in GLYPHS[ch]:
            out.append(ccw([((px + x0) * u + centre[0], (py - 2.5) * u + centre[1]) for px, py in poly]))
        x0 += w + gap
    return out, total * u


# -------------------------------------------------------------------------------------------------------------
# Mr. Wick, the mascot (docs/WORLD-BIBLE.md section 6), as sticker artwork: the head crop of mr_wick_art's
# figure("wave", head=True), hand-simplified for 7-14 mm stickers. A stout cream candle with its shoulder melted
# over the viewer's right, a curled black wick and a two-tone flame whose tip curls over, big glossy eyes with two
# highlight dots, amber wax-drip brows, rosy cheeks, a round open smile, a white collar and a deep teal bow tie,
# on a navy disc with a cream die-cut edge. Player gear is not a desperate place: the sticker is intact and
# cheerful (worn and peeling is fine, never defaced; WORLD-BIBLE 5.6).
# Unit design: the sticker is a disc of diameter 1 centred at the origin.
# -------------------------------------------------------------------------------------------------------------

try:
    import mr_wick_art as _wa
    _C = _wa.COLOUR
except ImportError:          # the shared reference palette (mr_wick_art.COLOUR) as of 2026-12-20
    _C = {"key": "#1B2C3E", "paper": "#F1E6C8", "flame": "#F07A22", "core": "#FFD45A", "cheek": "#E8837A",
          "tie": "#1F4E5A", "tongue": "#D0605A", "hilite": "#FFFFFF"}

WICK_COLOURS = {"rim": "#F4F0E4", "bg": _C["key"], "body": _C["paper"], "wick": _C["key"], "flame": _C["flame"],
                "core": _C["core"], "brow": "#E39A2E", "eye": _C["key"], "hilite": _C["hilite"],
                "cheek": _C["cheek"], "mouth": _C["key"], "tongue": _C["tongue"], "collar_line": _C["key"],
                "collar": _C["hilite"], "tie": _C["tie"], "crease": _C["key"], "side": PAPER, "back": PAPER}


def clip_convex(poly, convex):
    """The part of a polygon inside a convex CCW polygon (one half-plane per edge)."""
    out = list(poly)
    for i in range(len(convex)):
        (px, py), (qx, qy) = convex[i], convex[(i + 1) % len(convex)]
        a, b = qy - py, -(qx - px)
        out = clip_halfplane(out, a, b, a * px + b * py)
        if len(out) < 3:
            return []
    return out


def wick_layers(peel=None, n=12, tiny=False):
    """[(polygon, key)], bottom first; layer 0 is the outline. tiny: the 7 mm emblem (candle top, curled wick,
    two-tone flame, eyes with one highlight, smile, bow tie). peel: (a, b, c) half-plane a*x + b*y <= c that
    keeps the stuck-down part."""
    layers = _wick_layers(n, tiny)
    if not peel:
        return layers
    out = []
    for pts, key in layers:
        pts = clip_halfplane(pts, *peel)
        if len(pts) >= 3:
            out.append((pts, key))
    return out


def _wick_layers(n, tiny):
    L = [(circle(0, 0, 0.5, n), "rim"), (circle(0, 0, 0.455, n), "bg")]
    inner = circle(0, 0, 0.41, n)
    # The candle, cropped by the disc: the rim has sagged on the viewer's right and rolls over the side in a lobe.
    body = [(-0.215, -0.6), (0.215, -0.6), (0.208, -0.232), (0.236, -0.243), (0.266, -0.222), (0.288, -0.17),
            (0.298, -0.09), (0.292, -0.02), (0.268, 0.03), (0.226, 0.056), (0.17, 0.072), (0.09, 0.088), (0.0, 0.094),
            (-0.08, 0.094), (-0.145, 0.089), (-0.182, 0.074), (-0.199, 0.044), (-0.205, 0.0)]
    L.append((ccw(clip_convex(ccw(body), inner)), "body"))
    if not tiny:        # the crease where the melted shoulder rolls over the side
        for p0, p1, w0, w1 in (((0.14, 0.074), (0.196, 0.012), 0.008, 0.014), ((0.196, 0.012), (0.214, -0.09), 0.014, 0.012),
                               ((0.214, -0.09), (0.212, -0.19), 0.012, 0.006)):
            L.append((ccw(stroke(p0, p1, w0, w1)), "crease"))
    if not tiny:
        # The paper collar: white wing points flaring out either side of the tie, outlined in navy.
        ty = -0.30
        for sx in (-1, 1):
            wing = [(sx * 0.02, ty + 0.012), (sx * 0.165, ty + 0.03), (sx * 0.062, ty - 0.078)]
            cx_, cy_ = sum(p[0] for p in wing) / 3, sum(p[1] for p in wing) / 3
            L.append((ccw([(cx_ + (x - cx_) * 1.28, cy_ + (y - cy_) * 1.28) for x, y in wing]), "collar_line"))
            L.append((ccw(wing), "collar"))
    # The curled wick (behind the flame): up from the rim, hooking over to the viewer's right.
    for p0, p1, w0, w1 in (((0.0, 0.07), (0.004, 0.128), 0.03, 0.026), ((0.002, 0.124), (0.03, 0.146), 0.026, 0.022),
                           ((0.027, 0.147), (0.052, 0.124), 0.022, 0.016)):
        L.append((ccw(stroke(p0, p1, w0, w1)), "wick"))
    # The flame: a fat teardrop whose tip curls over to the right, a yellow core.
    s, fx, fy = 0.62, 0.006, 0.142
    fl = [(0.0, -0.005), (0.085, 0.02), (0.13, 0.08), (0.135, 0.16), (0.11, 0.24), (0.075, 0.3), (0.065, 0.36),
          (0.085, 0.41), (0.12, 0.43), (0.095, 0.465), (0.04, 0.46), (0.005, 0.42), (-0.02, 0.36), (-0.07, 0.29),
          (-0.115, 0.2), (-0.135, 0.12), (-0.115, 0.05), (-0.07, 0.01)]
    core = [(0.0, 0.03), (0.05, 0.05), (0.07, 0.1), (0.06, 0.16), (0.03, 0.22), (0.015, 0.27), (-0.01, 0.22),
            (-0.05, 0.16), (-0.07, 0.1), (-0.05, 0.05)]
    if tiny:        # fewer points, a fatter core (it has to read at 7 mm)
        fl = [fl[i] for i in (0, 2, 4, 6, 8, 9, 10, 12, 14, 16)]
        core = [(0.0, 0.025), (0.075, 0.09), (0.06, 0.18), (0.02, 0.27), (-0.06, 0.18), (-0.075, 0.09)]
    L.append((ccw([(fx + x * s, fy + y * s) for x, y in fl]), "flame"))
    L.append((ccw([(fx + x * s, fy + y * s) for x, y in core]), "core"))
    # Eyes: big glossy navy ovals with highlight dots.
    ey = -0.06
    for sx in (-1, 1):
        ex = sx * 0.085
        L.append((circle(ex, ey, 0.052, 12 if not tiny else 8, squash=0.072 / 0.052), "eye"))
        L.append((circle(ex - 0.016, ey + 0.026, 0.019 if not tiny else 0.022, 7 if not tiny else 5), "hilite"))
        if not tiny:
            L.append((circle(ex + 0.017, ey - 0.026, 0.0095, 5), "hilite"))
    if not tiny:
        # Brows: little amber wax drips, each with a drop hanging from its outer half.
        for sx in (-1, 1):
            bx, by = sx * 0.088, 0.044
            L.append((ccw([(bx - 0.045, by - 0.004), (bx - 0.02, by + 0.012), (bx + 0.02, by + 0.012),
                           (bx + 0.045, by - 0.004), (bx + 0.02, by - 0.008), (bx - 0.02, by - 0.008)]), "brow"))
            hx = bx + sx * 0.024
            L.append((ccw([(hx - 0.009, by - 0.004), (hx + 0.009, by - 0.004), (hx + 0.0095, by - 0.026),
                           (hx, by - 0.036), (hx - 0.0095, by - 0.026)]), "brow"))
        # Rosy cheeks.
        for sx in (-1, 1):
            L.append((circle(sx * 0.158, -0.142, 0.036, 8, squash=0.72), "cheek"))
    # The round open smile (a tongue in it).
    my, w, d = -0.148, 0.075 if not tiny else 0.085, 0.072 if not tiny else 0.075
    mouth = ccw([(-w, my), (w, my)] + [(w * math.cos(math.radians(180 * k / 8)), my - d * math.sin(math.radians(180 * k / 8)))
                                       for k in range(1, 8)])
    L.append((mouth, "mouth"))
    if not tiny:
        tongue = clip_convex(circle(0.008, my - d * 0.8, 0.042, 8, squash=0.55), mouth)
        if len(tongue) >= 3:
            L.append((ccw(tongue), "tongue"))
    # The bow tie: two wings and a knot, deep teal.
    ty, tw = -0.30, 0.09 if not tiny else 0.11
    for sx in (-1, 1):
        L.append((ccw([(sx * 0.012, ty - 0.009), (sx * tw * 0.85, ty - 0.04), (sx * tw, ty - 0.024),
                       (sx * tw, ty + 0.024), (sx * tw * 0.85, ty + 0.04), (sx * 0.012, ty + 0.009)]), "tie"))
    L.append((ccw([(-0.02, ty - 0.024), (0.02, ty - 0.024), (0.024, ty), (0.02, ty + 0.024), (-0.02, ty + 0.024),
                   (-0.024, ty)]), "tie"))
    return L



def design_tris(layers):
    """Constrained Delaunay partition of the artwork: (verts2d, triangles, top layer index per triangle).
    Worked in a normalised range (the artwork may be in metres)."""
    k = 1.0 / max(max(abs(c) for p in layers[0][0] for c in p), 1e-9)
    layers = [([(x * k, y * k) for x, y in pts], key) for pts, key in layers]
    verts, faces = [], []
    for pts, _ in layers:
        idx = []
        for p in ccw(pts):
            verts.append(V2(*p))
            idx.append(len(verts) - 1)
        faces.append(idx)
    vco, _, tris, _, _, _ = delaunay_2d_cdt(verts, [], faces, 1, 1e-7)
    # Each triangle takes the topmost layer that contains its centroid (CDT's own face mapping drops some
    # overlapping faces, so this is decided here).
    keys = []
    for tri in tris:
        c = sum((vco[i] for i in tri), V2(0, 0)) / 3.0
        keys.append(next((j for j in range(len(layers) - 1, -1, -1) if inside(c, layers[j][0])), 0))
    return [v / k for v in vco], tris, keys


def inside(p, poly):
    """Even-odd point in polygon."""
    x, y = p[0], p[1]
    hit = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            hit = not hit
    return hit


def sticker(layers, matrix, top, bottom):
    """The sticker as a closed slab: its artwork-partitioned top face at local h = top, its walls down to h = bottom
    (below the host surface, so the union buries them). matrix maps local (s, t, h) to the part's space; s x t = h.
    Faces carry DESIGN = layer index + 1 (walls: SIDE). Returns a bmesh."""
    vco, tris, keys = design_tris(layers)
    bm = bmesh.new()
    lay = bm.faces.layers.int.new(DESIGN)
    vs = [bm.verts.new(matrix @ Vector((p.x, p.y, top))) for p in vco]
    up = (matrix.to_3x3() @ Vector((0, 0, 1))).normalized()
    for tri, k in zip(tris, keys):
        try:
            f = bm.faces.new([vs[i] for i in tri])
        except ValueError:
            continue
        f[lay] = k + 1
        f.normal_update()
        if f.normal.dot(up) < 0:
            f.normal_flip()
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-9)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    tops = list(bm.faces)
    boundary = [e for e in bm.edges if e.is_boundary]
    ret = bmesh.ops.extrude_edge_only(bm, edges=boundary)
    drop = (matrix.to_3x3() @ Vector((0, 0, bottom - top)))
    for g in ret["geom"]:
        if isinstance(g, bmesh.types.BMVert):
            g.co += drop
    new_edges = [e for e in bm.edges if e.is_boundary]
    bmesh.ops.holes_fill(bm, edges=new_edges, sides=0)
    for f in bm.faces:
        if f not in tops:
            f[lay] = SIDE
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def flap(poly, hinge_a, hinge_b, angle, matrix, lift, thick):
    """A peeled sticker corner: the polygon (sticker 2D space) bent up about the hinge line by 'angle' degrees,
    hinge at local h = lift, 'thick' thick. Faces carry DESIGN 'back' on the side that now faces out."""
    ha, hb = Vector((*hinge_a, 0.0)), Vector((*hinge_b, 0.0))
    axis = (hb - ha).normalized()
    # Rotate so the free part lifts off the surface (+h).
    probe = Vector((*poly[len(poly) // 2], 0.0))
    rot = Matrix.Rotation(math.radians(angle), 4, axis)
    if (rot @ (probe - ha)).z < 0:
        rot = Matrix.Rotation(math.radians(-angle), 4, axis)
    m = matrix @ Matrix.Translation(Vector((0, 0, lift))) @ Matrix.Translation(ha) @ rot @ Matrix.Translation(-ha)
    bm = bmesh.new()
    lay = bm.faces.layers.int.new(DESIGN)
    lo = [bm.verts.new(m @ Vector((x, y, 0.0))) for x, y in ccw(poly)]
    hi = [bm.verts.new(m @ Vector((x, y, thick))) for x, y in ccw(poly)]
    f_top = bm.faces.new(hi)
    f_bot = bm.faces.new(list(reversed(lo)))
    f_top[lay] = 1       # the printed side, now turned toward the surface it was stuck to
    f_bot[lay] = 2       # the paper backing, now facing out
    for i in range(len(lo)):
        j = (i + 1) % len(lo)
        f = bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        f[lay] = SIDE
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def paint_design(ob, colours, layer_keys, seed=0, grease=0.25, scale=1.0):
    """Paints sticker faces by their DESIGN attribute: colours maps a layer key ('bg', 'body', ...) to a colour;
    layer_keys is the key of each layer (index order). Adds a light, uneven yellowing from age and fat."""
    me = ob.data
    if DESIGN not in me.attributes:
        return 0
    attr = me.color_attributes["Col"]
    des = me.attributes[DESIGN].data
    n = 0
    off = Vector((seed * 3.7, seed * 1.3, seed * 5.1))
    for p in me.polygons:
        d = des[p.index].value
        if d <= 0:
            continue
        key = "side" if d == SIDE else layer_keys[d - 1]
        c = hp.col(colours.get(key, PAPER))
        for li in p.loop_indices:
            # Smooth across the artwork's triangles (per corner, not per face, so the partition never shows).
            k = noise.noise(me.vertices[me.loops[li].vertex_index].co * (250.0 / scale) + off)
            cc = hp.mix(c, AGED, max(0.0, 0.1 + k * 0.2) * grease * 2)          # yellowed with age and fat
            attr.data[li].color_srgb = (*cc, 1.0)
        n += 1
    return n


# -------------------------------------------------------------------------------------------------------------
# Tallow: drips, lumps, teeth
# -------------------------------------------------------------------------------------------------------------

def drip(origin, down, normal, length, width, height, bead=1.35, sink=None, arc=3, short=False):
    """A hardened tallow drip lying on a surface: starts at origin, runs 'length' along 'down', 'width' wide and
    'height' proud, swelling into a bead at the end. Its back is sunk 'sink' into the host (default height/2), its
    cross-section is a faceted half-dome, so no facet is parallel to the host surface for long. Returns a bmesh."""
    o, d, n = Vector(origin), Vector(down).normalized(), Vector(normal).normalized()
    side = d.cross(n).normalized()
    sink = height * 0.5 if sink is None else sink
    #        t     width  height
    prof = [(0.0, 0.55, 0.35), (0.16, 1.0, 1.0), (0.55, 0.72, 0.8), (0.80, bead, bead * 1.05), (0.93, bead * 0.8,
            bead * 0.8)]
    if short:                      # a stubby drip: no waist
        prof = [prof[0], (0.22, 1.0, 1.0), (0.72, bead, bead * 1.05), (0.9, bead * 0.8, bead * 0.8)]
    bm = bmesh.new()
    rings = []
    for t, w, h in prof:
        c = o + d * (length * t)
        ring = [bm.verts.new(c - n * sink)]
        for k in range(arc + 1):
            a = math.pi * k / arc
            ring.append(bm.verts.new(c + side * (math.cos(a) * width * w / 2) + n * (math.sin(a) * height * h)))
        rings.append(ring)
    tip = bm.verts.new(o + d * length + n * (height * 0.25))
    m = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(m):
            j = (i + 1) % m
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(list(reversed(rings[0])))
    for i in range(m):
        j = (i + 1) % m
        bm.faces.new((rings[-1][i], rings[-1][j], tip))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def tooth(base, axis, length, width, flat=0.72, sides=5, roll=0.0):
    """A small human tooth (a canine: pointed crown, tapering root), root at 'base', crown toward base + axis.
    Returns (bmesh, neck distance along the axis) so the caller can paint crown and root."""
    a = Vector(axis).normalized()
    prof = [(0.0, 0.0), (0.30, 0.36), (0.42, 0.52), (0.52, 0.70), (0.30, 0.92), (0.0, 1.0)]
    bm = bmesh.new()
    ref = Vector((0, 0, 1)) if abs(a.z) < 0.9 else Vector((1, 0, 0))
    u = a.cross(ref).normalized()
    u = (Matrix.Rotation(math.radians(roll), 3, a) @ u)
    v = a.cross(u)
    rings = []
    for r, z in prof:
        if r == 0.0:
            rings.append([bm.verts.new(Vector(base) + a * (z * length))])
            continue
        ring = []
        for k in range(sides):
            ang = 2 * math.pi * k / sides
            ring.append(bm.verts.new(Vector(base) + a * (z * length) + u * (math.cos(ang) * r * width)
                                     + v * (math.sin(ang) * r * width * flat)))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        if len(r0) == 1:
            for k in range(sides):
                bm.faces.new((r0[0], r1[k], r1[(k + 1) % sides]))
        elif len(r1) == 1:
            for k in range(sides):
                bm.faces.new((r0[k], r0[(k + 1) % sides], r1[0]))
        else:
            for k in range(sides):
                j = (k + 1) % sides
                bm.faces.new((r0[k], r0[j], r1[j], r1[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm, 0.5 * length


def molar(centre, crown_dir, lateral, width, depth, crown_h, root_l, splay=0.3):
    """A small human molar, the tooth everyone recognises: a boxy crown with four cusps and two splayed roots.
    centre = the neck (where crown meets roots); the crown grows along crown_dir, its width along 'lateral'.
    The cusps show in profile when seen across 'lateral x crown_dir'. Returns (bmesh, test(point) -> True on
    the crown)."""
    a = Vector(crown_dir).normalized()
    u = Vector(lateral)
    u = (u - a * u.dot(a)).normalized()
    v = a.cross(u)
    c = Vector(centre)

    def P(s, x, y):
        return c + a * s + u * x + v * y

    hw, hd = width / 2, depth / 2
    shape = [(1.0, -0.6), (1.0, 0.6), (0.6, 1.0), (-0.6, 1.0), (-1.0, 0.6), (-1.0, -0.6), (-0.6, -1.0), (0.6, -1.0)]
    bm = bmesh.new()
    neck = [bm.verts.new(P(0.0, x * hw * 0.8, y * hd * 0.8)) for x, y in shape]
    wide = [bm.verts.new(P(crown_h * 0.45, x * hw, y * hd)) for x, y in shape]
    top = [bm.verts.new(P(crown_h * (1.0 if abs(x) > 0.9 else 0.84), x * hw * 0.92, y * hd * 0.9)) for x, y in shape]
    fossa = bm.verts.new(P(crown_h * 0.74, 0.0, 0.0))
    for r0, r1 in ((neck, wide), (wide, top)):
        for i in range(8):
            j = (i + 1) % 8
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    for i in range(8):
        bm.faces.new((top[i], top[(i + 1) % 8], fossa))
    bm.faces.new(list(reversed(neck)))
    for side in (-1, 1):
        cx = side * hw * 0.42
        base = [bm.verts.new(P(crown_h * 0.2, cx + x * hw * 0.34, y * hd * 0.62)) for x, y in
                ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        tip = bm.verts.new(P(-root_l, side * hw * (0.42 + splay), 0.0))
        bm.faces.new(base)
        for i in range(4):
            bm.faces.new((base[i], base[(i + 1) % 4], tip))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm, (lambda p: (Vector(p) - c).dot(a) > -1e-9)


def paint_tallow(ob, seed=0, base=AGED, scale=1.0, low_axis=None):
    """Hardened tallow: fresh to dirty, a darker greasy sheen on the tops of fresh drips, flat per face."""
    me = ob.data
    attr = me.color_attributes["Col"]
    off = Vector((seed * 5.3, seed * 2.9, seed * 7.1))
    for p in me.polygons:
        k = noise.noise(p.center * (300.0 / scale) + off)
        c = hp.mix(base, FRESH, max(0.0, k) * 0.8)
        c = hp.mix(c, DIRTY, max(0.0, -k) * 0.9)
        if low_axis is not None and p.normal.dot(Vector(low_axis)) > 0.55:
            c = hp.mix(c, DIRTY, 0.35)      # undersides pick up dirt
        if 0.25 < k < 0.45:
            c = hp.mix(c, GREASE, 0.35)
        for li in p.loop_indices:
            attr.data[li].color_srgb = (*c, 1.0)


# -------------------------------------------------------------------------------------------------------------
# Booleans and checks
# -------------------------------------------------------------------------------------------------------------

def boolean(bm, others, op='UNION'):
    """Exact boolean of a bmesh with other bmeshes; attributes (colours, DESIGN) are carried through."""
    me = bpy.data.meshes.new("_hbool")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(None)
    me.materials.append(None)
    ob = hp.link(bpy.data.objects.new("_hbool", me))
    temp = []
    for cb in others:
        cm = bpy.data.meshes.new("_hother")
        cb.to_mesh(cm)
        cb.free()
        co = hp.link(bpy.data.objects.new("_hother", cm))
        temp.append(co)
        m = ob.modifiers.new("Bool", 'BOOLEAN')
        m.operation = op
        m.object = co
        m.solver = 'EXACT'
    hp.apply_modifiers(ob)
    out = bmesh.new()
    out.from_mesh(ob.data)
    for o in temp + [ob]:
        d = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(d)
    return out


def bvh(ob, matrix=None):
    from mathutils.bvhtree import BVHTree
    m = matrix if matrix is not None else Matrix.Identity(4)
    me = ob.data
    return BVHTree.FromPolygons([m @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons])


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)
