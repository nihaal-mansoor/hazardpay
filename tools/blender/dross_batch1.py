"""
Dross batch 1: the yard kit (docs/art/DROSS-THEME.md, section 7) with the horror layer (docs/art/HORROR-LAYER.md).
  blender -b -P tools/blender/dross_batch1.py -- [only=name,name] [noao] [norender] [plain] [export]
By default the models get the horror layer, dressed by the rules in docs/WORLD-BIBLE.md section 5: wax only where
rendering happened (the Yard's drums, the hanging container, the smelter), no teeth or bones (Tier 3 and the Ribcage
only), no handprints, no tally marks (the Wreck only), and the mascot Mr. Wick intact and cheerful (mr_wick_art.py).
'plain' builds the previous versions exactly (every horror part is added after the plain parts, with its own random
stream).
Renders go to docs/art/renders/horror/batch1/ (plain: .../horror/batch1/plain/), the .blend next to them, FBX (with
'export') to HazardPay/My project/Assets/_Project/Art/Models/Dross/.
"""
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402

import hp  # noqa: E402
import mr_wick_art as wa  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Dross")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS
HORROR = "plain" not in ARGS
OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "batch1", *([] if HORROR else ["plain"]))
FOCUS = {}   # asset name -> {detail: point}, where the close-up cameras look


# =================================================================================================================
# Horror kit (docs/art/HORROR-LAYER.md, dressed by docs/WORLD-BIBLE.md section 5). Wax, teeth, bones (kept in the
# kit for Tier 3 / the Ribcage; none of this batch uses them), stickers and scrawls, added onto an Asset after its
# plain parts. Every piece keeps its own surface: decal layers sit 3 mm apart and wax backs are tucked into the
# surface they grow from, so the audit finds no coplanar overlaps.
# =================================================================================================================

TALLOW, TALLOW_AGED, TALLOW_DIRTY = "#E9DFBE", "#D6C48A", "#A89468"
GREASE, SOOT, BONE, BONE_ROOT = "#7A6A48", "#2A2420", "#E7E0CB", "#B9AE92"
FLAME = "#FF9A3C"
WAX_HI = "#F7F0DC"         # the sheen on fresh fat (flanks of drips, tops of pools)
SOCKET = "#3A2E20"         # grease gone dark around what is set in the fat
HAT_WHITE, GLOVE, REFLECT = "#E0D8C8", "#4A4541", "#C9C6BC"   # the contractor's kit (crew_contractor.py)


def _on(horror):
    """A builder's horror argument: None follows the command line (on unless 'plain')."""
    return HORROR if horror is None else horror


def _clamp(x, lo=0.0, hi=1.0):
    return max(lo, min(hi, x))


def _rot_to(n, spin=0.0):
    """Euler degrees (XYZ) turning +Z onto n, then spun around it."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(n).normalized()) @ Quaternion((0, 0, 1), math.radians(spin))
    return tuple(math.degrees(x) for x in q.to_euler('XYZ'))


def repaint(ob, fn):
    """Recolours a part per corner: fn(vertex position, polygon) -> colour. Keeps the glow flag (alpha)."""
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        for li in p.loop_indices:
            c = hp.col(fn(me.vertices[me.loops[li].vertex_index].co, p))
            attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def _circle(cx, cy, r, n=12, ry=None, start=0.0):
    ry = r if ry is None else ry
    return [(cx + math.cos(start + math.tau * k / n) * r, cy + math.sin(start + math.tau * k / n) * ry) for k in range(n)]


def _rrect(cx, cy, w, h, r, n=3, cut=None, cut_size=0.2):
    """Rounded rectangle outline (counter-clockwise); cut = corner index (0 bottom right, 1 top right...) to clip off."""
    pts = []
    corners = [(cx + w / 2 - r, cy - h / 2 + r, -90), (cx + w / 2 - r, cy + h / 2 - r, 0),
               (cx - w / 2 + r, cy + h / 2 - r, 90), (cx - w / 2 + r, cy - h / 2 + r, 180)]
    for k, (x, y, a0) in enumerate(corners):
        if k == cut:   # peeled: a straight diagonal where the corner tore away
            sx, sy = (1 if k < 2 else -1), (1 if k in (1, 2) else -1)
            c = cut_size * w
            first = (cx + sx * w / 2, cy + sy * (h / 2 - c))
            second = (cx + sx * (w / 2 - c), cy + sy * h / 2)
            pts += [first, second] if k in (1, 3) else [second, first]
            continue
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((x + math.cos(a) * r, y + math.sin(a) * r))
    return pts


def corr_surface(length, depth, pitch):
    """The outward offset of a corrugated wall made by corrugated() at local x = u, and the u of its folds."""
    n = max(1, int(length / pitch))
    step = length / n
    x0 = -length / 2
    folds = []
    for k in range(n):
        b = x0 + k * step
        folds += [b, b + 0.18 * step, b + 0.5 * step, b + 0.68 * step]
    folds.append(length / 2)

    def surf(u):
        f = (u - x0) / step
        f -= math.floor(f)
        if f < 0.18:
            return depth * f / 0.18
        if f < 0.5:
            return depth
        if f < 0.68:
            return depth * (0.68 - f) / 0.18
        return 0.0
    return surf, folds


class Face:
    """A surface to put decals on: origin, unit right / up / outward normal (right x up = normal), and for a
    corrugated or curved surface its outward offset surf(u) plus the u positions where it bends."""

    def __init__(self, origin, right, up, normal, surf=None, folds=()):
        self.o, self.r, self.u, self.n = (Vector(v) for v in (origin, right, up, normal))
        self.surf = surf
        self.folds = list(folds)

    def at(self, u, v, w=0.0):
        return self.o + self.r * u + self.u * v + self.n * (w + (self.surf(u) if self.surf else 0.0))


# Marker / scratch handwriting: polylines in a 0.65 x 1 box (rough strokes, not a font).
GLYPHS = {
    "K": [[(0.0, 0.0), (0.02, 1.0)], [(0.6, 1.0), (0.12, 0.48), (0.64, 0.0)]],
    "I": [[(0.12, 0.0), (0.14, 1.0)]],
    "M": [[(0.0, 0.0), (0.03, 1.0), (0.32, 0.4), (0.62, 1.0), (0.66, 0.0)]],
    "0": [[(0.34, 1.0), (0.08, 0.84), (0.0, 0.45), (0.12, 0.07), (0.36, 0.0), (0.58, 0.2), (0.62, 0.6), (0.5, 0.92)]],
    "7": [[(0.0, 1.0), (0.62, 0.98), (0.2, 0.0)]],
    "6": [[(0.55, 0.96), (0.22, 0.82), (0.04, 0.42), (0.1, 0.06), (0.38, 0.0), (0.6, 0.22), (0.48, 0.5), (0.12, 0.42)]],
}


class Rot:
    """Adds the horror layer to an Asset. Own random stream: the plain parts are never disturbed."""

    def __init__(self, a, seed=0):
        self.a = a
        self.rng = random.Random(seed * 7919 + 101)
        self.spots = []        # (point, outward normal) on the last wax piece, for setting teeth and bones
        self.start = len(a.parts)

    @staticmethod
    def place(M, loc, rot=(0, 0, 0)):
        """Location and Euler degrees of a local transform carried by matrix M (no scale)."""
        t, q, _ = (M @ hp.xform(loc, rot)).decompose()
        return tuple(t), tuple(math.degrees(x) for x in q.to_euler('XYZ'))

    # ---- tallow -------------------------------------------------------------------------------------------------

    def drip(self, top, length, r=0.025, sides=5, age=None, cheap=False):
        """A wax icicle hanging from 'top' (its root tucked into the surface above): thick at the root, tapering,
        a small rounded bead at the tip. Returns its tip."""
        rng = self.rng
        top = Vector(top)
        rb = r * rng.uniform(0.7, 0.9)
        L = max(length, r * 3.2)
        emb = rng.uniform(0.012, 0.035)
        if cheap:
            prof = [(0.0, -L), (rb, -L + rb), (r * 0.8, -L + rb * 2.3), (r, -L * 0.4), (r * 1.4, -min(0.03, L * 0.1)),
                    (r * 1.4, emb), (0.0, emb)]
        else:
            prof = [(0.0, -L), (rb * 0.75, -L + rb * 0.3), (rb, -L + rb * 0.95), (r * 0.8, -L + rb * 2.1),
                    (r * 0.84, -L * 0.55), (r, -L * 0.28), (r * 1.45, -min(0.03, L * 0.08)), (r * 1.45, emb), (0.0, emb)]
        clean = [prof[0]]
        for p in prof[1:]:
            if p[1] > clean[-1][1] + 0.002:
                clean.append(p)
        ob = self.a.lathe(clean, top, (0, 0, rng.uniform(0, 72)), colour=TALLOW, sides=sides, smooth=True)
        age = rng.random() * 0.6 if age is None else age
        base = hp.mix(TALLOW, TALLOW_AGED, age)

        def paint(co, p):
            t = _clamp((top.z - co.z) / L)
            c = hp.mix(GREASE, base, _clamp(t * 6.0))                   # the seam it runs from is greasy
            return hp.mix(c, WAX_HI, _clamp((t - 0.75) * 4.0) * 0.7)    # the bead is the freshest fat
        repaint(ob, paint)
        return Vector((top.x, top.y, top.z - L))

    def bead(self, at, rb):
        """A swollen drop of fat about to fall, hanging under 'at'."""
        ob = self.a.lathe([(0.0, -rb * 1.9), (rb * 0.75, -rb * 1.55), (rb, -rb * 0.95), (rb * 0.85, -rb * 0.3),
                           (rb * 0.55, 0.012), (0.0, 0.012)], Vector(at), colour=TALLOW, sides=6, smooth=True)
        repaint(ob, lambda co, p: WAX_HI if p.normal.z < -0.3 else TALLOW)

    def drips(self, a, b, count, length=(0.1, 0.6), r=(0.018, 0.03), cheap=False, near=None):
        """Drips hanging along the line a-b (both under a horizontal edge); near = u values (0..1) to bunch them at."""
        a, b = Vector(a), Vector(b)
        for _ in range(count):
            if near and self.rng.random() < 0.7:
                u = _clamp(self.rng.choice(near) + self.rng.gauss(0, 0.03))
            else:
                u = self.rng.random()
            L = self.rng.uniform(*length) * (1.7 if self.rng.random() < 0.15 else 1.0)
            self.drip(a.lerp(b, u), L, self.rng.uniform(*r), cheap=cheap)

    def curtain(self, origin, right, down, normal, width, length, thick=0.05, gap=-0.004, cols=None, fingers=0.3,
                beads=3, top_colour=TALLOW_DIRTY, min_len=0.3):
        """Fat run down a surface as fused candle drips: rounded ridges with valleys between, each ridge its own
        length, thin at the top and swelling into a rounded lobe (with a bead) at the bottom.
        origin is its top-left corner on the surface; the back sits 'gap' off it (negative = tucked in)."""
        rng = self.rng
        o, r, d, n = Vector(origin), Vector(right).normalized(), Vector(down).normalized(), Vector(normal).normalized()
        nr = cols or max(2, int(width / 0.09))           # ridges (one drip each)
        ridge, k = [], rng.uniform(0.55, 1.0)
        for i in range(nr):
            k = _clamp(k + rng.uniform(-0.35, 0.35), 0.3, 1.0)
            e = min(i + 0.5, nr - i - 0.5) / (nr / 2.0)
            v = max(min_len, k * (0.5 + 0.5 * _clamp(e * 2.0)))
            if rng.random() < fingers:
                v = min(1.0, v * rng.uniform(1.3, 1.8))
            ridge.append(v)
        nc = 2 * nr                                       # columns: valley, ridge, valley, ... valley
        ls, kind = [], []
        for i in range(nc + 1):
            if i % 2:
                ls.append(ridge[i // 2])
                kind.append(1.0)
            else:
                nb = [ridge[j] for j in (i // 2 - 1, i // 2) if 0 <= j < nr]
                ls.append(min(nb) * (0.45 if i in (0, nc) else rng.uniform(0.55, 0.8)))
                kind.append(0.15 if i in (0, nc) else 0.42)
        rows = 7
        bm = bmesh.new()
        F, B, tips = [], [], []
        self.spots = []
        for i in range(nc + 1):
            u = width * (i + (rng.uniform(-0.2, 0.2) if 0 < i < nc else 0.0)) / nc
            Li = max(0.04, length * ls[i])
            ph = rng.uniform(0, math.tau)
            fc, bc = [], []
            for j in range(rows + 1):
                t = j / rows
                th = thick * kind[i] * (0.22 + 0.78 * t ** 0.6) * (1.0 + 0.18 * math.sin(t * 9.0 + ph))
                if j == rows:
                    th *= 0.35
                elif j == rows - 1:
                    th *= 1.12
                p = o + r * u + d * (Li * t)
                bc.append(bm.verts.new(p + n * gap))
                fc.append(bm.verts.new(p + n * (gap + max(0.003, th))))
                if i % 2 and 0 < i < nc and rows // 2 <= j <= rows - 1:
                    self.spots.append((fc[-1].co.copy(), n.copy()))
            F.append(fc)
            B.append(bc)
            if i % 2:
                tips.append((ls[i], p + n * (gap + thick * kind[i] * 0.3), thick * kind[i]))
        for i in range(nc):
            for j in range(rows):
                bm.faces.new((F[i][j], F[i + 1][j], F[i + 1][j + 1], F[i][j + 1]))
                bm.faces.new((B[i][j + 1], B[i + 1][j + 1], B[i + 1][j], B[i][j]))
            bm.faces.new((B[i][0], B[i + 1][0], F[i + 1][0], F[i][0]))
            bm.faces.new((F[i][rows], F[i + 1][rows], B[i + 1][rows], B[i][rows]))
        for i in (0, nc):
            for j in range(rows):
                bm.faces.new((B[i][j], B[i][j + 1], F[i][j + 1], F[i][j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        ob = self.a._finish(bm, Matrix.Identity(4), TALLOW, TALLOW, 0, 1, 0.0, True, False, 40, 0)
        age = rng.uniform(0.0, 0.45)
        base = hp.mix(TALLOW, TALLOW_AGED, age)

        def paint(co, p):
            t = _clamp((co - o).dot(d) / max(0.05, length))
            c = hp.mix(top_colour, base, _clamp(t * 4.0))
            if p.normal.dot(n) < 0.6 and t > 0.2:        # the rounded flanks of each drip catch a sheen
                c = hp.mix(c, WAX_HI, 0.45)
            return hp.mix(c, WAX_HI, _clamp((t - 0.55) * 2.0) * 0.5)
        repaint(ob, paint)
        spots = self.spots
        if d.z < -0.7:   # beads swelling under the longest drips
            for _, tip, th in sorted(tips, key=lambda x: -x[0])[:beads]:
                self.bead(tip, max(0.008, th * 0.3))
        self.spots = spots
        return ob

    def pool(self, centre, radius, height=0.04, inner=0.0, stretch=(1.0, 1.0), yaw=0.0, sides=14, lumps=1.0,
             sink=None, colour=None, lobes=2, blobs=3):
        """Fat pooled and hardened on the ground (or a deck) around 'centre': a sunk base, a rounded creeping rim,
        an irregular outline, overflow lobes and congealed drops on top; where an object stands in it (inner =
        its radius) the fat climbs its foot like a melted candle."""
        rng = self.rng
        R, h = radius, height
        sink = rng.uniform(0.01, 0.018) if sink is None else sink
        prof = [(0.0, -sink), (R, -sink), (R, 0.003), (R * 0.985, h * 0.45), (R * 0.94, h * 0.78), (R * 0.85, h * 0.93),
                (R * 0.62, h)]
        if inner > 0:
            prof += [(inner + (R - inner) * 0.22, h * 1.35), (inner + 0.004, h * 2.3), (0.0, h * 2.3)]
        else:
            prof += [(R * 0.3, h * 1.08), (0.0, h * 1.1)]
        ph = [rng.uniform(0, math.tau) for _ in range(3)]
        am = [rng.uniform(0.08, 0.2) * lumps, rng.uniform(0.05, 0.12) * lumps, rng.uniform(0.03, 0.08) * lumps]

        def squash(bm, _r):
            for v in bm.verts:
                rr = math.hypot(v.co.x, v.co.y)
                if rr > inner + 0.01:
                    ang = math.atan2(v.co.y, v.co.x)
                    k = 1.0 + sum(am[i] * math.sin((i + 2) * ang + ph[i]) for i in range(3))
                    nr_ = max(inner + 0.02, rr * k)
                    v.co.x *= nr_ / rr * stretch[0]
                    v.co.y *= nr_ / rr * stretch[1]
                if v.co.z > 0.01:
                    v.co.z *= 1.0 + rng.uniform(-0.15, 0.2)
        ob = self.a.lathe(prof, centre, (0, 0, yaw), colour=TALLOW, sides=sides, smooth=True, squash=squash)
        top = hp.mix(TALLOW, TALLOW_AGED, rng.uniform(0.0, 0.6)) if colour is None else colour
        c = Vector(centre)

        def paint(co, p):
            t = _clamp((co.z - c.z) / h)
            col_ = hp.mix(hp.mix(GREASE, top, 0.45), top, _clamp(t * 1.8))   # thin rims look dark and greasy
            return hp.mix(col_, WAX_HI, 0.35) if p.normal.z > 0.92 and t > 0.6 else col_
        repaint(ob, paint)
        spots = [(v.co.copy(), v.normal.copy()) for v in ob.data.vertices
                 if v.co.z > c.z + h * 0.45 and (v.co - c).xy.length > inner + 0.05 and v.normal.z > 0.5]
        yr = math.radians(yaw)
        for _ in range(lobes):   # overflow lobes: the fat came out in more than one go
            a = rng.uniform(0, math.tau)
            dx, dy = math.cos(a) * R * 0.62 * stretch[0], math.sin(a) * R * 0.62 * stretch[1]
            p = c + Vector((dx * math.cos(yr) - dy * math.sin(yr), dx * math.sin(yr) + dy * math.cos(yr), 0.0))
            self.pool(p, R * rng.uniform(0.3, 0.42), h * rng.uniform(1.15, 1.45), sides=9, lumps=lumps,
                      sink=sink + rng.uniform(0.003, 0.008), colour=colour, lobes=0, blobs=0)
        for _ in range(blobs):   # congealed drops on top
            a = rng.uniform(0, math.tau)
            rr = rng.uniform(inner + 0.06, max(inner + 0.07, R * 0.7))
            dx, dy = math.cos(a) * rr * stretch[0], math.sin(a) * rr * stretch[1]
            p = c + Vector((dx * math.cos(yr) - dy * math.sin(yr), dx * math.sin(yr) + dy * math.cos(yr), h * 0.82))
            rb = min(0.07, max(0.02, R * rng.uniform(0.08, 0.14)))
            blob = self.a.lathe([(0.0, -0.012), (rb, -0.012), (rb * 0.9, rb * 0.22), (rb * 0.5, rb * 0.42), (0.0, rb * 0.46)],
                                p, colour=top, sides=6, smooth=True)
            repaint(blob, lambda co, q: top)
        self.spots = spots
        return ob

    def lump(self, loc, size, rot=(0, 0, 0)):
        """A clot of tallow (on a hook, in a heap): a lumpy rock in fat colours."""
        ob = self.a.rock(size, loc, rot, colour=TALLOW, rough=0.18, detail=2, sink=0.5)
        z0 = Vector(loc).z
        age = self.rng.uniform(0.1, 0.5)

        def paint(co, p):
            t = _clamp((co.z - z0) / size[2] + 0.5)
            c = hp.mix(hp.mix(TALLOW, TALLOW_AGED, age), GREASE, _clamp((t - 0.7) * 2.0) * 0.6)
            return hp.mix(c, WAX_HI, 0.4) if p.normal.z < -0.2 else c     # the sagging underside is freshest
        repaint(ob, paint)
        self.spots = [(v.co.copy(), v.normal.copy()) for v in ob.data.vertices if abs(v.normal.z) < 0.6]
        return ob

    # ---- things set in the wax ------------------------------------------------------------------------------------

    def socket(self, at, n, rs):
        """A dark greasy ring where something is set in the fat: the 'seed' you see from 5 m."""
        n = Vector(n).normalized()
        rng = self.rng
        k = [rng.uniform(0.7, 1.3) for _ in range(7)]
        sx = rng.uniform(1.0, 1.25)

        def smear(bm, _r):
            for v in bm.verts:
                a = math.atan2(v.co.y, v.co.x)
                f = k[int((a + math.pi) / math.tau * 7) % 7]
                v.co.x *= f * sx
                v.co.y *= f
        ob = self.a.lathe([(0.0, -0.008), (rs, -0.008), (rs * 0.96, 0.0012), (rs * 0.55, 0.003), (0.0, 0.0034)],
                          Vector(at) - n * 0.0015, _rot_to(n, rng.uniform(0, 360)), colour=SOCKET, sides=7, smooth=True,
                          squash=smear)
        repaint(ob, lambda co, p: SOCKET)

    def tooth(self, at, n, kind=None, scale=1.0, tilt=(50.0, 78.0), bury=0.3):
        """A human tooth half sunk in the wax at 'at', lying over on its side so crown and root both show
        (oversized x1.5 so it reads at 3-5 m), in a dark greasy socket."""
        rng = self.rng
        kind = kind or rng.choice(("molar", "incisor", "canine", "molar", "incisor"))
        s = 1.8 * scale
        n = Vector(n).normalized()
        side = n.orthogonal().normalized()
        side.rotate(Quaternion(n, rng.uniform(0, math.tau)))
        a = math.radians(rng.uniform(*tilt))
        d = (n * math.cos(a) + side * math.sin(a)).normalized()
        spin = rng.uniform(0, 360)
        if kind == "molar":   # a squat crown with two splayed roots
            crown = [(0.0, 0.0), (0.0095, 0.0), (0.0115, 0.003), (0.012, 0.008), (0.0105, 0.0115), (0.004, 0.0125),
                     (0.0, 0.0105)]
            crown = [(r_ * s, z * s) for r_, z in crown]
            base = Vector(at) - d * 0.006 * s

            def wide(bm, _r):
                for v in bm.verts:
                    v.co.x *= 1.15
            ob = self.a.lathe(crown, base, _rot_to(d, spin), colour=BONE, sides=6, smooth=True, squash=wide)
            repaint(ob, lambda co, p: BONE)
            q = Quaternion(d, math.radians(spin))
            ax = q @ Vector((1, 0, 0))
            for sx in (-1, 1):
                root = (-d + ax * sx * 0.35).normalized()
                rt = self.a.cyl(0.0042 * s, 0.014 * s, base + ax * sx * 0.005 * s + d * 0.002, _rot_to(root),
                                colour=BONE_ROOT, sides=5, radius2=0.0012 * s, bevel=0.0)
                repaint(rt, lambda co, p: BONE_ROOT)
            h = 0.0125 * s
        else:
            if kind == "incisor":
                prof = [(0.0, 0.0), (0.0025, 0.006), (0.004, 0.013), (0.0058, 0.02), (0.0068, 0.027), (0.0064, 0.031),
                        (0.0035, 0.0335), (0.0, 0.034)]
            else:
                prof = [(0.0, 0.0), (0.0028, 0.007), (0.0048, 0.016), (0.0062, 0.024), (0.0055, 0.031), (0.003, 0.037),
                        (0.0, 0.04)]
            prof = [(r_ * s, z * s) for r_, z in prof]
            h = prof[-1][1]
            base = Vector(at) - d * h * bury

            def flat(bm, _r):
                if kind == "incisor":
                    for v in bm.verts:
                        v.co.y *= 0.5
            ob = self.a.lathe(prof, base, _rot_to(d, spin), colour=BONE, sides=6, smooth=True, squash=flat)
            repaint(ob, lambda co, p: hp.mix(BONE_ROOT, BONE, _clamp(((co - base).dot(d) / h - 0.38) * 6.0)))
        self.socket(at, n, 0.0095 * s)
        return ob

    def finger(self, at, n, bones=3, scale=1.0):
        """Finger bones lying in the wax, pointing down the slope and curling into it at the tip."""
        rng = self.rng
        n = Vector(n).normalized()
        t = Vector((0, 0, -1)) - n * (-n.z)
        if t.length < 0.2:
            t = n.orthogonal()
        t = t.normalized()
        t.rotate(Quaternion(n, math.radians(rng.uniform(-35, 35))))
        p = Vector(at) - n * 0.003
        s = 1.3 * scale
        self.socket(p + t * 0.04 * s, n, 0.03 * s)
        for i, L in enumerate((0.046, 0.032, 0.025)[:bones]):
            L *= s
            r = 0.0078 * (1 - 0.12 * i) * s
            a = math.radians(4 + i * 18)
            d = (t * math.cos(a) - n * math.sin(a)).normalized()
            prof = [(0.0, 0.0), (r * 0.8, 0.002), (r, 0.006), (r * 0.62, 0.014), (r * 0.6, L - 0.01), (r * 0.9, L - 0.004),
                    (r * 0.7, L - 0.001), (0.0, L)]
            bone = self.a.lathe(prof, p, _rot_to(d, rng.uniform(0, 360)), colour=BONE, sides=6, smooth=True)
            repaint(bone, lambda co, q: BONE)
            p = p + d * (L + 0.003)
        return p

    def ring(self, at, n, r=0.012, colour="#A8873A"):
        """A wedding ring left in the wax (eight short tubes around an axis tilted off n)."""
        n = Vector(n).normalized()
        axis = (n + n.orthogonal().normalized() * 0.8).normalized()
        u = axis.orthogonal().normalized()
        v = axis.cross(u)
        c = Vector(at) + n * 0.002
        pts = [c + (u * math.cos(k * math.tau / 8) + v * math.sin(k * math.tau / 8)) * r for k in range(8)]
        for k in range(8):
            self.a.beam(pts[k], pts[(k + 1) % 8], 0.0045, colour=colour, kind='pipe', sides=4)

    def set_in(self, spots=None, teeth=2, fingers=0, rings=0, scale=1.0, keep=None):
        """Sets a few teeth / finger bones / rings into the wax at well-spaced spots (never a pile)."""
        rng = self.rng
        spots = list(self.spots if spots is None else spots)
        if keep:
            spots = [s for s in spots if keep(s[0], s[1])]
        rng.shuffle(spots)
        chosen = []
        for p, n in spots:
            if all((p - q).length > 0.09 * scale for q, _ in chosen):
                chosen.append((p, n))
        kinds = ["finger"] * fingers + ["ring"] * rings + ["tooth"] * teeth
        for (p, n), kind in zip(chosen, kinds):
            if kind == "finger":
                self.finger(p, n, scale=scale)
            elif kind == "ring":
                self.ring(p, n)
            else:
                self.tooth(p, n, scale=scale)
        return [p for p, _ in chosen[:len(kinds)]]

    # ---- decals: stickers, tape, scrawls ----------------------------------------------------------------------

    def decal(self, face, poly, layer=0, colour=SOOT, thick=0.0015, gap=0.004, glow=False):
        """A thin plate with the outline 'poly' (face u, v), 'layer' x 3 mm off the surface, folded over the
        surface's bends so it hugs corrugated or curved walls."""
        # Wound so every face points outwards from the start (normal recalculation is unreliable on thin plates).
        area = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                   for i in range(len(poly)))
        if area < 0:
            poly = list(reversed(poly))
        bm = bmesh.new()
        w0 = gap + layer * 0.003
        bot = [bm.verts.new((u, v, w0)) for u, v in poly]
        top = [bm.verts.new((u, v, w0 + thick)) for u, v in poly]
        bm.faces.new(top)
        bm.faces.new(list(reversed(bot)))
        for i in range(len(poly)):
            j = (i + 1) % len(poly)
            bm.faces.new((bot[i], bot[j], top[j], top[i]))
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        us = [p[0] for p in poly]
        for fu in face.folds:
            if min(us) + 1e-4 < fu < max(us) - 1e-4:
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(fu, 0, 0),
                                       plane_no=(1, 0, 0))
        for v in bm.verts:
            v.co = face.at(v.co.x, v.co.y, v.co.z)
        if face.r.cross(face.u).dot(face.n) < 0:   # a left-handed face frame mirrors the plate
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        return self.a._finish(bm, Matrix.Identity(4), colour, colour, 0, 1, 0.0, False, glow, 40, 0)

    def stroke(self, face, pts, w, layer=0, colour=SOOT, gap=0.004):
        """A rough stroke along a polyline: one strip per segment, alternating layers so joints never share a plane."""
        rng = self.rng
        for k in range(len(pts) - 1):
            p, q = Vector(pts[k]), Vector(pts[k + 1])
            d = q - p
            if d.length < 1e-5:
                continue
            d.normalize()
            nrm = Vector((-d.y, d.x))
            p2, q2 = p - d * w * 0.45, q + d * w * 0.45
            h0, h1 = w / 2 * rng.uniform(0.85, 1.1), w / 2 * rng.uniform(0.6, 1.0)
            poly = [tuple(p2 - nrm * h0), tuple(q2 - nrm * h1), tuple(q2 + nrm * h1), tuple(p2 + nrm * h0)]
            self.decal(face, poly, layer + k % 2, colour, gap=gap)

    def write(self, face, text, cu, cv, h, w, layer=0, colour=SOOT, gap=0.004):
        """Handwriting (marker or scratched) centred on (cu, cv), letters h tall."""
        rng = self.rng
        adv = h * 0.85
        x = cu - (len(text) * adv - h * 0.2) / 2
        for ch in text:
            for s, line in enumerate(GLYPHS.get(ch, [])):
                pts = [(x + gx * h + rng.uniform(-0.04, 0.04) * h, cv - h / 2 + gy * h + rng.uniform(-0.04, 0.04) * h)
                       for gx, gy in line]
                self.stroke(face, pts, w, layer + 2 * (s % 2), colour, gap)
            x += adv if ch != " " else adv * 0.6

    def flat(self, face, polys, level, colour, gap=0.004, glow=False):
        """One-sided flat artwork (polygons in face u, v; counter-clockwise, may be concave) on decal 'level': 3 mm
        per level off the surface, so levels stay more than the audit's 2 mm apart even on the tilted flanks of a
        corrugated wall. Folded over the surface's bends like decal()."""
        bm = bmesh.new()
        w = gap + level * 0.003
        for poly in polys:
            poly = wa.ccw(wa.dedupe(poly))
            if len(poly) < 3 or abs(wa.area2(poly)) < 1e-10:
                continue
            try:
                bm.faces.new([bm.verts.new((u, v, w)) for u, v in poly])
            except ValueError:
                continue
        if not bm.faces:
            bm.free()
            return None
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='EAR_CLIP')
        us = [v.co.x for v in bm.verts]
        for fu in face.folds:
            if min(us) + 1e-4 < fu < max(us) - 1e-4:
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(fu, 0, 0),
                                       plane_no=(1, 0, 0))
        for v in bm.verts:
            v.co = face.at(v.co.x, v.co.y, v.co.z)
        for f in bm.faces:
            f.normal_update()
            if f.normal.dot(face.n) < 0:
                f.normal_flip()
        return self.a._finish(bm, Matrix.Identity(4), colour, colour, 0, 1, 0.0, False, glow, 40, 0)

    def wick_sticker(self, face, cu, cv, height, pose="wave", version="modern", palette=None, head=False,
                     plate=False, gap=0.004):
        """Mr. Wick, the company mascot (docs/WORLD-BIBLE.md section 6), intact and cheerful: the printed artwork
        from mr_wick_art.py on a cream card with a border, centred on (cu, cv), 'height' tall. version 'v1' (with
        wa.VINTAGE) is the founding-era design on old site signage. plate=True mounts it on a small steel sign.
        Every art layer sits on its own decal level. Returns the card's (width, height)."""
        pal = palette or (wa.VINTAGE if version == "v1" else wa.COLOUR)
        art = wa.figure(pose, version=version, head=head)
        art.items = [it for it in art.items if it[1] != "shade"]   # the halftone dots are too fine at sticker size
        for bad in art.check(pal):
            print(f"[art] {self.a.name}: layer {bad[0]} has {bad[1]} over {bad[2]} (same plane)")
        x0, y0, x1, y1 = art.bounds()
        m = 0.1                                                     # card margin, art units
        s = height / (y1 - y0 + 2 * m)
        w = (x1 - x0 + 2 * m) * s
        b, r = 0.035 * height, 0.06 * height                        # border, corner radius
        g = gap
        if plate:
            self.decal(face, _rrect(cu, cv, w + 0.05, height + 0.05, 0.02), 0, "#8E8A84", thick=0.008, gap=g)
            g += 0.0115
        self.flat(face, [_rrect(cu, cv, w, height, r)], 0, pal["key"], g)
        self.flat(face, [_rrect(cu, cv, w - 2 * b, height - 2 * b, r - b * 0.5)], 1, pal["sheet"], g)
        at = (cu - (x0 + x1) / 2 * s, cv - height / 2 + (m - y0) * s)
        for layer, colour, polys in art.layers(pal, at=at, scale=s):
            self.flat(face, polys, 2 + layer, colour, g)
        return w, height

    def name_tape(self, face, cu, cv, text, length=0.3, height=0.07, angle=0.0, gap=0.004):
        """A strip of cloth tape with a name in marker."""
        rng = self.rng
        L, H = length, height
        pts = [(-L / 2, -H / 2), (L / 2 - 0.006, -H / 2), (L / 2 + 0.006, -H / 4), (L / 2 - 0.004, 0.0), (L / 2 + 0.005, H / 4),
               (L / 2, H / 2), (-L / 2 + 0.004, H / 2), (-L / 2 - 0.005, H / 5), (-L / 2 + 0.004, -H / 6)]
        c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))
        self.decal(face, [(cu + x * c - y * s, cv + x * s + y * c) for x, y in pts], 0, "#D8CDB4", gap=gap)
        self.write(face, text, cu, cv + rng.uniform(-0.004, 0.004), H * 0.6, H * 0.09, 1, "#1B1A1C", gap)

    # ---- lost crews and company candles -------------------------------------------------------------------------

    def caged_candle(self, M, lit=True, stub=0.0):
        """A Tallow & Sons company candle in a little steel cage (local origin: cage base centre, +Z up, the T&S
        plate on -Y). lit: the flame glows (vertex alpha 0)."""
        a, rng = self.a, self.rng

        def put(loc, rot=(0, 0, 0)):
            return self.place(M, loc, rot)
        t, r = put((0, 0, 0.008))
        a.box((0.15, 0.15, 0.016), t, r, colour="Gunmetal", bevel=0.003, rust=0.3)
        for sx in (-1, 1):
            for sy in (-1, 1):
                t, r = put((sx * 0.066, sy * 0.066, 0.016))
                a.box((0.012, 0.012, 0.248), t, r, colour="Steel", bevel=0.0)
        for (x, y) in ((0, 0.066), (0, -0.066), (0.066, 0), (-0.066, 0)):
            t, r = put((x, y, 0.016))
            a.cyl(0.0045, 0.248, t, r, colour="Steel", sides=5, bevel=0)
        t, r = put((0, 0, 0.27))
        a.box((0.15, 0.15, 0.012), t, r, colour=SOOT, bevel=0.002)
        t, r = put((0, 0, 0.2765), (0, 0, 45))
        a.cyl(0.106, 0.06, t, r, colour="Gunmetal", sides=4, radius2=0.016, bevel=0.0, rust=0.3)
        t, r = put((0, 0, 0.345), (90, 0, 0))
        a.cyl(0.016, 0.008, t, r, colour="Steel", sides=6, bevel=0, origin='center')
        h = 0.11 * (1.0 - stub)
        t, r = put((0, 0, 0.016))
        candle = a.cyl(0.04, h, t, r, colour=TALLOW, sides=8, bevel=0.0)
        repaint(candle, lambda co, p: TALLOW if p.normal.z < 0.7 else TALLOW_AGED)
        t, r = put((0, 0, 0.016 + h - 0.004))
        a.cyl(0.0035, 0.016, t, r, colour=SOOT, sides=4, bevel=0)
        if lit:
            t, r = put((0, 0, 0.016 + h + 0.006))
            a.lathe([(0.0, 0.0), (0.011, 0.008), (0.014, 0.019), (0.008, 0.033), (0.0, 0.048)], t, r, colour=FLAME,
                    sides=6, glow=True)
        t, _ = put((0, 0, 0.016))
        self.pool(t, 0.066, 0.014, inner=0.036, sink=0.005, sides=10, lumps=0.6, colour=TALLOW, lobes=0, blobs=0)
        for x in (-0.03, 0.035):
            t, _ = put((x, -0.07, 0.003))
            self.drip(t, rng.uniform(0.05, 0.12), 0.008, age=0.2)
        t, r = put((0, -0.075, 0.215))
        a.box((0.07, 0.006, 0.032), t, r, colour="TallowOrange", bevel=0.0)
        t, r = put((0, -0.0795, 0.207))
        a.box((0.058, 0.004, 0.007), t, r, colour="CompanyWhite", bevel=0.0)
        return M @ Vector((0, 0, 0.016 + h + 0.025))

    def helmet(self, M, number="6"):
        """A contractor's hard hat (crew_contractor.py look), hung on a post as a grave marker with a taped number."""
        a = self.a

        def stretch(bm, _r):
            for v in bm.verts:
                v.co.y *= 1.1
        hat = [(0.163, 0.0), (0.164, 0.025), (0.156, 0.06), (0.136, 0.1), (0.1, 0.135), (0.05, 0.158), (0.0, 0.165)]
        t, r = self.place(M, (0, 0, 0))
        a.lathe(hat, t, r, colour=HAT_WHITE, sides=12, squash=stretch)
        t, r = self.place(M, (0, 0, -0.004))
        a.lathe([(0.0, 0.0), (0.172, 0.0), (0.172, 0.022), (0.0, 0.022)], t, r, colour="#CFC6B4", sides=12, squash=stretch)
        t, r = self.place(M, (0, -0.205, 0.004), (-10, 0, 0))
        a.box((0.14, 0.07, 0.012), t, r, colour=HAT_WHITE, bevel=0.004)
        t, r = self.place(M, (0.0, 0.02, 0.148), (8, 0, 0))
        a.box((0.022, 0.2, 0.03), t, r, colour="#D6CDBB", bevel=0.006)          # centre ridge
        R3 = M.to_3x3()
        up = Vector((0, 0.23, 1.0)).normalized()
        face = Face(M @ Vector((0, -0.1757, 0.045)), R3 @ Vector((1, 0, 0)), R3 @ up, R3 @ Vector((1, 0, 0)).cross(up),
                    lambda u: -0.294 * abs(u), [0.0])
        self.name_tape(face, 0.0, 0.0, "", length=0.1, height=0.034, gap=0.003)
        self.write(face, number, 0.0, 0.0, 0.024, 0.0045, 1, "#1B1A1C", 0.003)

    def glove(self, M):
        """A work glove snagged on wire, hanging cuff up (local origin: the top of the cuff, glove hanging down -Z)."""
        a = self.a
        parts = [((0.1, 0.036, 0.065), (0, 0, -0.0325), (0, 0, 0), "#3D4144"),
                 ((0.106, 0.042, 0.016), (0, 0, -0.03), (0, 0, 0), REFLECT),
                 ((0.092, 0.03, 0.1), (0, 0.002, -0.112), (4, 0, 0), GLOVE),
                 ((0.024, 0.027, 0.064), (0.058, 0.004, -0.1), (0, -32, 0), GLOVE)]
        for k, x in enumerate((-0.033, -0.011, 0.011, 0.033)):
            L = (0.07, 0.082, 0.078, 0.062)[k]
            parts.append(((0.02, 0.026, L), (x * 1.08, 0.004 + 0.003 * k, -0.158 - L / 2), (6 + 3 * k, (k - 1.5) * 4, 0), GLOVE))
        for size, loc, rot, colour in parts:
            t, r = self.place(M, loc, rot)
            a.box(size, t, r, colour=colour, edge=hp.shade(colour, 1.12), bevel=0.006)

    # ---- checks ---------------------------------------------------------------------------------------------------

    def snag_report(self):
        """New geometry between 0.1 m and 1.8 m high that sticks out of the collision boxes (a player could walk
        into it without being stopped). Thin ground pools (< 0.1 m) are fine."""
        boxes = self.a.colliders
        n, worst = 0, 0.0
        for p in self.a.parts[self.start:]:
            for v in p.data.vertices:
                c = v.co
                if c.z > 1.8 or c.z < 0.1:
                    continue
                d = min((_box_out(c, b) for b in boxes), default=99.0)
                if d > 0.05:
                    n += 1
                    worst = max(worst, d)
        print(f"[snag] {self.a.name}: {n} new verts (0.1-1.8 m high, player height) more than 5 cm outside the boxes, worst {worst:.2f} m")


def _box_out(c, b):
    """How far point c is outside an upright collision box b ({'c', 's', 'yaw'}), in metres."""
    dx, dy, dz = c.x - b["c"][0], c.y - b["c"][1], c.z - b["c"][2]
    y = math.radians(b["yaw"])
    lx = dx * math.cos(y) + dy * math.sin(y)
    ly = -dx * math.sin(y) + dy * math.cos(y)
    ex = max(0.0, abs(lx) - b["s"][0] / 2)
    ey = max(0.0, abs(ly) - b["s"][1] / 2)
    ez = max(0.0, abs(dz) - b["s"][2] / 2)
    return math.sqrt(ex * ex + ey * ey + ez * ez)


# =================================================================================================================
# Shipping container (6.06 x 2.44 x 2.59 m), long axis X, doors at +X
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


def container(name, paint="YardTeal", doors_open=0.0, seed=1, rust=0.22, horror=None, kim=False):
    a = Asset(name, seed)
    L, W, H = 6.06, 2.44, 2.59
    frame = hp.shade(paint, 0.82)
    post, rail = 0.17, 0.15

    # Corner posts, rails and castings.
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((post, post, H - 0.2), (sx * (L / 2 - post / 2), sy * (W / 2 - post / 2), 0.1), colour=frame,
                  origin='bottom', rust=rust)
            for z in (0.09, H - 0.09):
                a.box((0.22, 0.22, 0.18), (sx * (L / 2 - 0.1), sy * (W / 2 - 0.1), z), colour="Gunmetal", bevel=0.02)   # castings stand proud
    for sy in (-1, 1):
        for z in (0.09, H - rail / 2):
            a.box((L - 0.4, rail, rail * (1.4 if z < 1 else 1)), (0, sy * (W / 2 - rail / 2), z), colour=frame, rust=rust)
    for sx in (-1, 1):
        for z in (0.09, H - rail / 2):
            a.box((rail, W - 0.4, rail), (sx * (L / 2 - rail / 2), 0, z), colour=frame, rust=rust)

    # Corrugated side walls and the front end wall.
    wall_h = H - 0.3
    for sy in (-1, 1):
        a.prism(corrugated(L - 0.34, wall_h), wall_h, loc=(0, sy * (W / 2 - 0.06), 0.15), rot=(0, 0, 0 if sy < 0 else 180),
                colour=paint, bevel=0, rust=rust, centered=False)
    a.prism(corrugated(W - 0.34, wall_h, 0.04, 0.34), wall_h, loc=(-L / 2 + 0.06, 0, 0.15), rot=(0, 0, -90),
            colour=paint, bevel=0, rust=rust, centered=False)
    # Roof with shallow dents, floor.
    a.box((L - 0.3, W - 0.3, 0.06), (0, 0, H - 0.08), colour=paint, rust=rust * 1.3, dent=0.03, bevel=0.01)
    a.box((L - 0.3, W - 0.3, 0.12), (0, 0, 0.12), colour="OxideDark", bevel=0.01)

    # Doors (+X end): two leaves hinged at the sides, swinging out by doors_open (0..1).
    leaf_w = (W - 0.34) / 2
    for side in (-1, 1):
        theta = doors_open * 100.0                          # degrees the leaf swings out
        t = math.radians(side * theta)
        hinge = Vector((L / 2 - 0.04, side * (W / 2 - 0.17), 0.0))
        along = Vector((math.sin(math.radians(theta)), -side * math.cos(math.radians(theta)), 0.0))  # hinge -> middle
        out = Vector((math.cos(t), math.sin(t), 0.0))       # the leaf's outer face
        centre = hinge + along * (leaf_w / 2)
        if doors_open > 0:   # an open door is a wall you walk around
            a.collider((centre.x, centre.y, 1.3), (leaf_w, 0.12, 2.5), math.degrees(math.atan2(along.y, along.x)))
        a.prism(corrugated(leaf_w, wall_h, 0.03, 0.26), wall_h, loc=(centre.x, centre.y, 0.15),
                rot=(0, 0, 90 + side * theta), colour=paint, bevel=0, rust=rust, centered=False)
        # Locking bars with handles and cams.
        for u in (leaf_w * 0.28, leaf_w * 0.72):
            p = hinge + along * u + out * 0.06
            a.cyl(0.03, wall_h + 0.05, (p.x, p.y, 0.12), colour="Gunmetal", sides=8, bevel=0)
            q = p + out * 0.04
            a.box((0.1, 0.05, 0.32), (q.x, q.y, 1.05), rot=(0, 0, side * theta), colour="Gunmetal", bevel=0.01)
            for z in (0.18, H - 0.18):   # cams on the bar ends, keepers welded to the header and sill
                a.box((0.08, 0.1, 0.1), (p.x, p.y, z), rot=(0, 0, side * theta), colour="Steel", bevel=0.01)
                k = p + out * 0.02 + Vector((0, 0, 0.11 if z < 1 else -0.11))
                a.box((0.09, 0.07, 0.06), (k.x, k.y, z + (0.1 if z < 1 else -0.1)), rot=(0, 0, side * theta), colour="Gunmetal", bevel=0.008)
            r = p + out * 0.04 + along * 0.14   # handle retainer
            a.box((0.06, 0.05, 0.12), (r.x, r.y, 1.05), rot=(0, 0, side * theta), colour="Gunmetal", bevel=0.008)
        # Four hinges per leaf on the outer edge.
        for z in (0.35, 0.95, 1.65, 2.25):
            hp_ = hinge + out * 0.05 + along * 0.03
            a.cyl(0.035, 0.16, (hp_.x, hp_.y, z), colour="Gunmetal", sides=8, bevel=0, origin='center')
    # Dark interior (what you see through open doors).
    a.box((L - 0.5, W - 0.42, H - 0.45), (0, 0, 0.2), colour="OilBlack", origin='bottom', bevel=0.0)
    # Corner casting apertures (the oval holes twist-locks go into).
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (0.09, H - 0.09):
                a.box((0.11, 0.226, 0.05), (sx * (L / 2 - 0.1), sy * (W / 2 - 0.1), z), colour="OilBlack", bevel=0.0)
                a.box((0.226, 0.11, 0.06), (sx * (L / 2 - 0.1), sy * (W / 2 - 0.1), z), colour="OilBlack", bevel=0.0)
    # Rust weeping down from the roof rail and the corner posts.
    for sy in (-1, 1):
        a.streaks((-L / 2 + 0.3, sy * (W / 2 - 0.012), H - 0.16), (1, 0, 0), (0, 0, -1), (0, sy, 0), L - 0.6, 11,
                  length=(0.3, 1.5))
    a.streaks((-L / 2 + 0.012, -W / 2 + 0.3, H - 0.16), (0, 1, 0), (0, 0, -1), (-1, 0, 0), W - 0.6, 4, length=(0.3, 1.2))
    # Brand plate: Tallow & Sons orange with a white band (left side).
    a.box((1.1, 0.03, 0.55), (-1.6, -W / 2 + 0.005, 1.7), colour="TallowOrange", edge="CompanyWhite", bevel=0.01)
    a.box((1.0, 0.035, 0.12), (-1.6, -W / 2 + 0.003, 1.62), colour="CompanyWhite", bevel=0.0)
    a.collider((0, 0, 1.3), (6.1, 2.46, 2.6))
    if _on(horror):
        horror_container(a, L, W, H, doors_open, seed, kim)
    return a.build(ao=AO, ao_distance=0.8)


def horror_container(a, L, W, H, doors_open, seed, kim=False):
    """Containers are everywhere (the Yard, every junk heap), so no wax and nothing defaced (WORLD-BIBLE section 5).
    The closed one carries an intact, cheerful Mr. Wick sticker (only container_teal_kim has the name tape "KIM 07",
    so it appears once on the map); the open one
    stays as it was (the wax spilling out of a container belongs to the Yard's hero, the hanging container)."""
    h = Rot(a, seed)
    leaf_w = (W - 0.34) / 2
    theta = doors_open * 100.0
    surf, folds = corr_surface(leaf_w, 0.03, 0.26)
    focus = FOCUS.setdefault(a.name, {})

    def leaf(side):
        hinge = Vector((L / 2 - 0.04, side * (W / 2 - 0.17), 0.0))
        along = Vector((math.sin(math.radians(theta)), -side * math.cos(math.radians(theta)), 0.0))
        c = hinge + along * (leaf_w / 2)
        rz = Matrix.Rotation(math.radians(90 + side * theta), 3, 'Z')
        return Face((c.x, c.y, 0.15), rz @ Vector((1, 0, 0)), (0, 0, 1), rz @ Vector((0, -1, 0)), surf, folds)

    if doors_open <= 0:
        focus["seam"] = Vector((L / 2, 0.0, 1.3))
        if kim:   # the one container with a lost contractor's name tape on its left door (container_teal_kim)
            h.name_tape(leaf(-1), 0.0, 1.47, "KIM 07", length=0.3, angle=-2)
            focus["kim"] = Vector((L / 2, -0.55, 1.47))
        # A Mr. Wick sticker on the side, clear of the rust streaks and the brand plate: the company's current
        # sticker (modern design, full colour), waving.
        sf, sfolds = corr_surface(L - 0.34, 0.045, 0.3)
        side = Face((0, -(W / 2 - 0.06), 0.15), (1, 0, 0), (0, 0, 1), (0, -1, 0), sf, sfolds)
        best = 0.2
        for u in (0.25, -0.3, 0.75, 1.25, -0.75, 1.75, 2.3):
            clear = True
            for p in a.parts[:h.start]:
                vs = [v.co for v in p.data.vertices]
                if max(v.y for v in vs) > -1.214:
                    continue
                if max(v.x for v in vs) > u - 0.24 and min(v.x for v in vs) < u + 0.24 and \
                        max(v.z for v in vs) > 1.1 and min(v.z for v in vs) < 1.82:
                    clear = False
                    break
            if clear and abs(u + 1.6) > 0.85:
                best = u
                break
        h.wick_sticker(side, best, 1.3, 0.56, pose="wave", version="modern")
        focus["tally"] = Vector((best, -W / 2, 1.45))
    else:
        focus["spill"] = Vector((L / 2 + 0.4, 0.0, 0.3))
    h.snag_report()


# =================================================================================================================
# Oil drums
# =================================================================================================================

def drum_profile(r=0.29, h=0.88):
    return [(0.0, 0.0), (r - 0.02, 0.0), (r, 0.02), (r, 0.03), (r + 0.012, 0.035), (r + 0.012, 0.05), (r, 0.055),
            (r, h * 0.32), (r + 0.018, h * 0.33), (r + 0.018, h * 0.35), (r, h * 0.36),
            (r, h * 0.64), (r + 0.018, h * 0.65), (r + 0.018, h * 0.67), (r, h * 0.68),
            (r, h - 0.055), (r + 0.012, h - 0.05), (r + 0.012, h - 0.035), (r, h - 0.03), (r - 0.02, h - 0.01),
            (r - 0.03, h - 0.02), (0.0, h - 0.02)]


def drum(name, paint="YardRed", band=None, seed=1, lying=False, crushed=False, rust=0.25, horror=None):
    a = Asset(name, seed)
    rot = (90, 0, 20) if lying else (0, 0, 0)
    loc = (0, 0, 0.3) if lying else (0, 0, 0)

    def squash(bm, rng):
        for v in bm.verts:
            if v.co.z > 0.35:
                v.co.z = 0.35 + (v.co.z - 0.35) * 0.55
                v.co.x *= 1.0 + (v.co.z - 0.35) * 0.5
            v.co.y *= 0.82
            v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.012

    a.lathe(drum_profile(), loc, rot, colour=paint, sides=16, rust=rust, squash=squash if crushed else None)
    if band and not crushed:
        b = [(0.296, 0.47), (0.296, 0.6)]
        a.lathe([(0.0, 0.47)] + b + [(0.0, 0.6)], loc, rot, colour=band, sides=16, rust=rust * 0.5)
    if not lying and not crushed:
        # Bungs on the lid.
        a.cyl(0.035, 0.03, (0.16, 0.0, 0.86), colour="Gunmetal", sides=8, bevel=0)
        a.cyl(0.025, 0.03, (-0.17, 0.05, 0.86), colour="Gunmetal", sides=8, bevel=0)
    if lying:
        a.collider((0.15, -0.41, 0.55), (0.62, 0.9, 1.1), 20)
    elif crushed:
        a.collider((0, 0, 0.55), (0.7, 0.55, 1.1))
    else:
        a.collider((0, 0, 0.55), (0.62, 0.62, 1.1))
    if _on(horror):
        horror_drum(a, seed, band, lying, crushed)
    return a.build(ao=AO, ao_distance=0.5)


def horror_drum(a, seed, band, lying, crushed):
    """Drums of rendered fat (the Yard staged tallow for orbit): it has leaked, pooled and hardened around them."""
    h = Rot(a, seed)
    rng = h.rng
    focus = FOCUS.setdefault(a.name, {})
    r, top = 0.29, 0.88
    if lying:   # leaking out of the lid end and spreading over the ground
        axis = Vector((math.sin(math.radians(20)), -math.cos(math.radians(20)), 0.0))
        side = Vector((-axis.y, axis.x, 0.0))
        lid = Vector((0, 0, 0.3)) + axis * 0.865
        h.curtain(lid - side * 0.09 + Vector((0, 0, 0.02)), side, (0, 0, -1), axis, 0.18, 0.34, thick=0.05, cols=4,
                  gap=0.0, beads=0)
        c = lid + axis * 0.3
        h.pool((c.x, c.y, 0.0), 0.48, 0.045, stretch=(1.3, 1.0), yaw=-70)
        focus["pool"] = Vector((c.x, c.y, 0.05))
        h.snag_report()
        return
    inner = 0.22 if crushed else 0.265
    h.pool((0, 0, 0), 0.5 if crushed else 0.56, 0.045, inner=inner, stretch=(1.15, 0.9) if crushed else (1.0, 1.0),
           yaw=rng.uniform(0, 360))
    focus["pool"] = Vector((0.35, -0.2, 0.05))
    rim_z = 0.62 if crushed else top - 0.045
    rim_r = 0.3 if crushed else r + 0.006
    for k in range(3 if crushed else 4):
        ang = math.radians(rng.uniform(-150, -20))
        h.drip((math.cos(ang) * rim_r * (1.15 if crushed else 1.0), math.sin(ang) * rim_r * (0.82 if crushed else 1.0),
                rim_z), rng.uniform(0.05, 0.3), 0.014)
    if band:   # this one is brim-full: fat crusted over the lid and running down the side
        ang = math.radians(-115)
        n = Vector((math.cos(ang), math.sin(ang), 0.0))
        t = Vector((-n.y, n.x, 0.0))
        h.curtain(n * r - t * 0.09 + Vector((0, 0, top - 0.01)), t, (0, 0, -1), n, 0.18, 0.62, thick=0.055, cols=4,
                  gap=-0.008, fingers=0.4)
        h.pool((0, 0, top - 0.03), 0.24, 0.035, sink=0.012, lumps=0.6)
    h.snag_report()


def drum_pallet(name, seed=4, horror=None):
    a = Asset(name, seed)
    for i in range(5):
        a.box((1.2, 0.16, 0.04), (0, -0.48 + i * 0.24, 0.13), colour="Gunmetal", rust=0.4, bevel=0.008)
    for x in (-0.5, 0, 0.5):
        a.box((0.12, 1.1, 0.11), (x, 0, 0.055), colour="OxideDark", bevel=0.01)
    paints = [("YardYellow", "OilBlack"), ("YardRed", None), ("Rust", None), ("YardTeal", "CompanyWhite")]
    for i, (px, py) in enumerate([(-0.3, -0.3), (0.3, -0.3), (-0.3, 0.3), (0.3, 0.3)]):
        paint, band = paints[i]
        prof = drum_profile()
        a.lathe([(r, z + 0.15) for r, z in prof], (px, py, 0), (0, 0, i * 40), colour=paint, sides=16, rust=0.3)
        if band:
            a.lathe([(0.0, 0.62), (0.296, 0.62), (0.296, 0.75), (0.0, 0.75)], (px, py, 0), colour=band, sides=16)
    a.collider((0, 0, 0.55), (1.25, 1.15, 1.1))
    if _on(horror):
        h = Rot(a, seed)
        # The yellow drum overflowed: fat down its side, onto the deck, through the slats and onto the ground.
        n = Vector((math.cos(math.radians(-120)), math.sin(math.radians(-120)), 0.0))
        t = Vector((-n.y, n.x, 0.0))
        c = Vector((-0.3, -0.3, 0.0))
        h.curtain(c + n * 0.29 - t * 0.08 + Vector((0, 0, 1.02)), t, (0, 0, -1), n, 0.16, 0.86, thick=0.035, cols=3,
                  gap=-0.008, fingers=0.4, beads=0)
        h.pool((-0.3, -0.3, 0.99), 0.2, 0.03, sink=0.012, lumps=0.6)
        h.pool((-0.4, -0.45, 0.15), 0.2, 0.03, inner=0.0, stretch=(1.4, 0.7), sink=0.012)
        h.drips((-0.6, -0.556, 0.112), (0.1, -0.556, 0.112), 5, length=(0.03, 0.06), r=(0.008, 0.012))
        h.pool((-0.3, -0.7, 0.0), 0.28, 0.03, stretch=(1.6, 0.7))
        FOCUS.setdefault(a.name, {})["pool"] = Vector((-0.35, -0.6, 0.3))
        h.snag_report()
    return a.build(ao=AO, ao_distance=0.6)


# =================================================================================================================
# Tallow & Sons supply crate (fresh paint: the brand is the only clean thing)
# =================================================================================================================

def supply_crate(name, seed=2, horror=None):
    a = Asset(name, seed)
    L, W, H = 1.2, 0.8, 0.8
    a.box((L - 0.06, W - 0.06, H - 0.06), (0, 0, H / 2), colour="TallowOrange", edge=hp.shade("TallowOrange", 1.15), bevel=0.02)
    # White frame on the edges.
    t = 0.07
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((t, t, H), (sx * (L / 2 - t / 2), sy * (W / 2 - t / 2), H / 2), colour="CompanyWhite", bevel=0.012)
        for z in (t / 2, H - t / 2):
            a.box((t - 0.008, W - 2 * t, t - 0.008), (sx * (L / 2 - t / 2), 0, z), colour="CompanyWhite", bevel=0.01)   # butts into the posts
    for sy in (-1, 1):
        for z in (t / 2, H - t / 2):
            a.box((L - 2 * t, t - 0.008, t - 0.008), (0, sy * (W / 2 - t / 2), z), colour="CompanyWhite", bevel=0.01)
    # Steel corner caps.
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (0.06, H - 0.06):
                a.box((0.13, 0.13, 0.13), (sx * (L / 2 - 0.05), sy * (W / 2 - 0.05), z), colour="Gunmetal", bevel=0.015)
    # Handles and a latch.
    for sx in (-1, 1):
        a.box((0.04, 0.3, 0.05), (sx * (L / 2 + 0.02), 0, H * 0.62), colour="Gunmetal", bevel=0.01)
        for sy in (-1, 1):
            a.box((0.06, 0.04, 0.08), (sx * (L / 2 + 0.005), sy * 0.13, H * 0.62), colour="Gunmetal", bevel=0.008)
    a.box((0.14, 0.04, 0.12), (0, -W / 2 - 0.01, H - 0.12), colour="Steel", bevel=0.01)
    # Logo plate: white square with an orange "T" and a stripe.
    a.box((0.34, 0.02, 0.34), (-0.25, -W / 2 - 0.005, H * 0.45), colour="CompanyWhite", bevel=0.008)
    a.box((0.22, 0.025, 0.05), (-0.25, -W / 2 - 0.01, H * 0.45 + 0.09), colour="TallowOrange", bevel=0)
    a.box((0.06, 0.025, 0.2), (-0.25, -W / 2 - 0.01, H * 0.45 - 0.02), colour="TallowOrange", bevel=0)
    a.box((0.42, 0.02, 0.07), (0.22, -W / 2 - 0.005, H * 0.33), colour="CompanyWhite", bevel=0.005)
    a.box((0.42, 0.02, 0.03), (0.22, -W / 2 - 0.005, H * 0.24), colour="CompanyWhite", bevel=0.0)
    a.collider((0, 0, 0.55), (1.24, 0.84, 1.1))
    # No horror dressing: the company's crate is the cleanest thing in the yard (no prints, and no wax away from
    # the rendering sites), so 'horror' changes nothing here.
    return a.build(ao=AO, ao_distance=0.5)


# =================================================================================================================
# Sodium lamp post (5 m)
# =================================================================================================================

def lamp_post(name, seed=5, horror=None):
    a = Asset(name, seed)
    a.box((0.7, 0.7, 0.4), (0, 0, 0), colour="Concrete", origin='bottom', bevel=0.04, rust=0.0, dent=0.02)
    a.box((0.34, 0.34, 0.06), (0, 0, 0.4), colour="Gunmetal", origin='bottom', bevel=0.01)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.cyl(0.025, 0.06, (sx * 0.12, sy * 0.12, 0.45), colour="Steel", sides=6, bevel=0)
    a.cyl(0.09, 4.6, (0, 0, 0.45), colour="YardYellow", sides=8, radius2=0.07, rust=0.35, bevel=0.01)
    a.box((0.22, 0.14, 0.34), (0, -0.11, 1.1), colour="Gunmetal", origin='bottom', bevel=0.015, rust=0.3)   # junction box
    a.cyl(0.02, 0.7, (0, -0.11, 0.42), colour="OilBlack", sides=6, bevel=0)                                   # conduit
    # Mast arm (a rising curve, like a real street light) and a cobra-head luminaire.
    arm = [(0.0, 4.75), (0.35, 4.98), (0.8, 5.12), (1.3, 5.18), (1.55, 5.18)]
    for i in range(len(arm) - 1):
        a.beam((arm[i][0], 0, arm[i][1]), (arm[i + 1][0], 0, arm[i + 1][1]), 0.075, colour="YardYellow", rust=0.35,
               kind='pipe', sides=8)
    a.cyl(0.06, 0.12, (0, 0, 5.05), colour="Gunmetal", sides=8)

    def cobra(bm, rng):   # stretch the round lathe into the long teardrop of a cobra head
        for v in bm.verts:
            v.co.x *= 2.3 if v.co.x > 0 else 1.2
            v.co.y *= 1.0
    head = [(0.0, 0.0), (0.2, 0.0), (0.24, 0.04), (0.23, 0.1), (0.17, 0.15), (0.08, 0.18), (0.0, 0.185)]
    a.lathe(head, (1.62, 0, 5.08), (0, 4, 0), colour="Gunmetal", sides=12, rust=0.25, squash=cobra)
    a.lathe([(0.0, 0.0), (0.16, 0.0), (0.18, 0.025), (0.0, 0.03)], (1.68, 0, 5.05), (0, 4, 0), colour="Sodium",
            sides=12, glow=True, squash=cobra)
    # A dead bird's nest of wire in the arm, and the lamp leans a little: nobody maintains this.
    a.box((0.18, 0.14, 0.1), (0.42, 0.02, 5.04), rot=(10, 20, 30), colour="Grime", dent=0.03, bevel=0.0)
    a.streaks((-0.0, -0.09, 4.3), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.05, 2, length=(0.6, 1.6))
    a.collider((0, 0, 2.6), (0.72, 0.72, 5.2))
    if _on(horror):
        # No dressing (WORLD-BIBLE section 5: no wax on lamps; the caged candles belong to the plant's Tier 3).
        # The close-up still looks where the caged candle used to be.
        FOCUS.setdefault(a.name, {})["candle"] = Vector((0.25, 0.0, 1.75))
    return a.build(ao=AO, ao_distance=1.0)


# =================================================================================================================
# Scrap heap
# =================================================================================================================

def scrap_heap(name, radius=3.0, height=2.2, seed=7, horror=None):
    """A heap made of junk: plates, girders, pipes, drums, tyres and machine parts piled on a low slag mound."""
    a = Asset(name, seed)
    rng = a.rng
    a.rock((radius * 2.1, radius * 1.8, height * 0.45), (0, 0, 0), colour="Slag", rough=0.15, detail=2, sink=0.5)

    def surface(d):
        return height * 0.8 * max(0.0, 1.0 - (d / radius) ** 1.7)

    paints = ["Rust", "Rust", "Rust", "OxideDark", "YardYellow", "YardTeal", "YardRed", "Gunmetal"]
    n = int(radius * radius * 6)
    for i in range(n):
        ang = rng.uniform(0, math.tau)
        d = radius * math.sqrt(rng.random()) * 0.95
        x, y = math.cos(ang) * d, math.sin(ang) * d * 0.85
        z = surface(d) * rng.uniform(0.55, 1.0)
        kind = rng.random()
        paint = rng.choice(paints)
        tilt = (rng.uniform(-55, 55), rng.uniform(-55, 55), rng.uniform(0, 360))
        if kind < 0.3:       # bent sheet / panel
            a.box((rng.uniform(0.8, 2.0), rng.uniform(0.5, 1.3), 0.06), (x, y, z), rot=tilt, colour=paint, rust=0.5,
                  dent=0.08, bevel=0.012)
        elif kind < 0.48:    # girder
            l = rng.uniform(1.4, 3.2)
            h = rng.uniform(-0.2, 1.2)
            dx, dy = math.cos(ang + 1.3) * l / 2, math.sin(ang + 1.3) * l / 2
            a.beam((x - dx, y - dy, z - 0.3), (x + dx, y + dy, z + h), rng.uniform(0.16, 0.24), colour="Rust", kind='i', rust=0.6)
        elif kind < 0.6:     # pipe
            l = rng.uniform(1.0, 2.4)
            dx, dy = math.cos(ang) * l / 2, math.sin(ang) * l / 2
            a.beam((x - dx, y - dy, z), (x + dx, y + dy, z + rng.uniform(-0.3, 0.5)), rng.uniform(0.14, 0.3),
                   colour=rng.choice(["Rust", "Gunmetal", "YardYellow"]), kind='pipe', rust=0.4, sides=10)
        elif kind < 0.72:    # drum
            a.lathe(drum_profile(), (x, y, z - 0.2), (rng.uniform(50, 110), 0, rng.uniform(0, 360)),
                    colour=rng.choice(["YardRed", "Rust", "YardYellow", "YardTeal"]), sides=12, rust=0.5)
        elif kind < 0.82:    # tyre
            prof = [(0.25, -0.15), (0.42, -0.16), (0.48, -0.08), (0.48, 0.08), (0.42, 0.16), (0.25, 0.15)]
            a.lathe(prof, (x, y, z), (rng.uniform(30, 90), 0, rng.uniform(0, 360)), colour="OilBlack", sides=14)
        else:                # machine part / engine block
            a.box((rng.uniform(0.5, 1.1), rng.uniform(0.4, 0.9), rng.uniform(0.35, 0.7)), (x, y, z),
                  rot=(rng.uniform(-25, 25), rng.uniform(-25, 25), rng.uniform(0, 360)), colour="Gunmetal", rust=0.45, bevel=0.03)
    # Something big sticking out of the top: a girder pointing at the sky.
    a.beam((0.2, 0.0, height * 0.3), (0.9, 0.5, height * 1.35), 0.26, colour="Rust", kind='i', rust=0.6)
    a.auto_collider = True   # one box over the whole visible heap: nothing to walk into
    # No horror dressing: junk heaps are everywhere, away from the rendering sites ('horror' changes nothing here).
    return a.build(ao=AO, ao_distance=1.0)

# =================================================================================================================
# Chain-link fence (real reference: line posts ~60 mm every 3 m, top rail, tension wire at the bottom, 45-degree
# extension arms carrying three strands of barbed wire; razor-wire coil on the worst ones)
# =================================================================================================================

def fence(name, torn=False, razor=True, seed=21, horror=None):
    a = Asset(name, seed)
    rng = a.rng
    W, H, pitch = 3.0, 2.1, 0.19
    post = "Steel"
    for x in (0.0,):   # one post per panel (at its start): neighbouring panels never stack two posts in one spot
        a.cyl(0.045, H + 0.05, (x, 0, 0), colour=post, sides=8, bevel=0, rust=0.4)
        a.cyl(0.06, 0.04, (x, 0, H + 0.05), colour=post, sides=8, bevel=0)
        a.beam((x, 0, H), (x, 0.42, H + 0.42), 0.04, colour=post, bevel=0.0)          # extension arm, leaning out
    a.beam((0, 0, H - 0.04), (W, 0, H - 0.04), 0.045, colour=post, kind='pipe', sides=6, rust=0.4)   # top rail
    sag = 0.25 if torn else 0.0
    a.beam((0, 0, 0.06), (W, 0, 0.06 + (0.15 if torn else 0.0)), 0.012, colour=post, kind='pipe', sides=4)
    for k in range(3):                                                                # barbed strands
        z, y = H + 0.12 + k * 0.13, 0.12 + k * 0.13
        a.beam((0, y, z), (W, y, z - (0.05 if k == 1 else 0.0)), 0.012, colour="Gunmetal", kind='pipe', sides=4)
        for b in range(12):
            bx = (b + 0.5) * W / 12
            a.box((0.05, 0.012, 0.012), (bx, y, z), rot=(0, 45 if b % 2 else -45, 0), colour="Gunmetal", bevel=0.0)

    # The mesh: two families of diagonal wires, clipped to the panel. A torn panel has a ragged hole and a curled corner.
    hole = (1.9, 0.75, 0.55)
    z0, z1 = 0.08, H - 0.08

    def lift(x, z):
        """Torn panels: the bottom right corner curls outwards."""
        if not torn:
            return 0.0
        t = max(0.0, (x - 1.6) / 1.4) * max(0.0, (1.1 - z) / 1.1)
        return t * t * 0.9

    def wire(p, q, off=0.0):   # the two wire families sit 8 mm apart, so they never share a plane
        if torn:
            steps = max(1, int((Vector(q) - Vector(p)).length / 0.45))
            for i in range(steps):
                s0, s1 = i / steps, (i + 1) / steps
                x0, zz0 = p[0] + (q[0] - p[0]) * s0, p[1] + (q[1] - p[1]) * s0
                x1, zz1 = p[0] + (q[0] - p[0]) * s1, p[1] + (q[1] - p[1]) * s1
                mx, mz = (x0 + x1) / 2, (zz0 + zz1) / 2
                if math.hypot(mx - hole[0], mz - hole[1]) < hole[2] * rng.uniform(0.8, 1.25):
                    continue
                a.beam((x0, off - lift(x0, zz0), zz0 - sag * math.sin(math.pi * x0 / W) * 0.3),
                       (x1, off - lift(x1, zz1), zz1 - sag * math.sin(math.pi * x1 / W) * 0.3), 0.012, colour=post, bevel=0.0)
        else:
            a.beam((p[0], off, p[1]), (q[0], off, q[1]), 0.012, colour=post, bevel=0.0)

    c = -W - H
    while c < W + H:
        for slope in (1, -1):
            # z = slope * x + c  (for slope -1 use c' = c + W so the families cover the panel symmetrically)
            cc = c if slope == 1 else c + H
            xs = sorted([(z0 - cc) / slope, (z1 - cc) / slope])
            xa, xb = max(0.0, xs[0]), min(W, xs[1])
            if xb - xa > 0.02:
                wire((xa, slope * xa + cc), (xb, slope * xb + cc), 0.0 if slope == 1 else 0.008)
        c += pitch * math.sqrt(2)

    if razor:   # concertina coil along the arms
        loops, segs, r = int(W / 0.22), 7, 0.24
        prev = None
        for i in range(loops * segs + 1):
            t = i / segs
            ang = t * math.tau
            p = Vector((t * 0.22, 0.3 + math.cos(ang) * r, H + 0.32 + math.sin(ang) * r))
            if prev is not None:
                a.beam(prev, p, 0.014, colour="Steel", kind='pipe', sides=4)
            prev = p
    if torn:   # a scrap of cloth snagged on the wire
        a.box((0.22, 0.02, 0.3), (hole[0] + 0.4, -0.05, hole[1] + 0.45), rot=(0, 25, 10), colour="DustShadow", dent=0.02, bevel=0.0)
    a.collider((W / 2, 0.05, 1.3), (W, 0.2, 2.6))
    if _on(horror):
        h = Rot(a, seed)
        focus = FOCUS.setdefault(a.name, {})   # no wax on fences: only the traces of lost crews
        if torn:   # a work glove caught on the razor wire, hanging by its cuff
            p = Vector((9 * 0.22, 0.54, H + 0.33))
            h.glove(Matrix.Translation(p) @ Matrix.Rotation(math.radians(-18), 4, 'Z') @
                    Matrix.Rotation(math.radians(10), 4, 'X'))
            focus["glove"] = p - Vector((0, 0, 0.12))
        h.snag_report()
    return a.build(ao=False)



def fence_helmet_6(name, seed=24, horror=None):
    """The grave-marker helmet with the taped crew number "6": one prop, so it exists once on the map. Origin = the
    base of the hat's brim; place it on top of a fence post at (post x, post y - 0.02, 2.135), yawed like the fence."""
    a = Asset(name, seed)
    h = Rot(a, seed)
    h.helmet(Matrix.Rotation(math.radians(-14), 4, 'Z') @ Matrix.Rotation(math.radians(-9), 4, 'X') @
             Matrix.Rotation(math.radians(5), 4, 'Y'), "6")
    FOCUS.setdefault(name, {})["helmet"] = Vector((0.0, -0.1, 0.1))
    return a.build(ao=False)


def fence_post(name, seed=23, horror=None):
    """The post that closes the end of a fence run (panels only carry the post at their start)."""
    a = Asset(name, seed)
    H = 2.1
    a.cyl(0.045, H + 0.05, (0, 0, 0), colour="Steel", sides=8, bevel=0, rust=0.4)
    a.cyl(0.06, 0.04, (0, 0, H + 0.05), colour="Steel", sides=8, bevel=0)
    a.beam((0, 0, H), (0, 0.42, H + 0.42), 0.04, colour="Steel", bevel=0.0)
    a.collider((0, 0.05, 1.3), (0.2, 0.2, 2.6))
    # No horror dressing: no wax on fences ('horror' changes nothing here).
    return a.build(ao=False)

# =================================================================================================================
# Rocks and slag
# =================================================================================================================

def rocks(name, seed=11, horror=None):
    a = Asset(name, seed)
    rng = a.rng
    a.rock((2.6, 2.0, 1.9), (0, 0, 0), (0, 0, 20), colour="DustShadow", top="RustLight", rough=0.3, detail=2)
    a.rock((1.4, 1.2, 1.1), (1.6, 0.6, 0), (0, 0, 70), colour="DustShadow", top="Dust", rough=0.3, detail=2)
    a.rock((0.8, 0.7, 0.6), (-1.5, -0.7, 0), colour="OxideDark", top="RustLight", rough=0.35, detail=2)
    for i in range(6):
        a.rock((rng.uniform(0.25, 0.5),) * 2 + (rng.uniform(0.2, 0.35),),
               (rng.uniform(-2.5, 2.5), rng.uniform(-1.8, 1.8), 0), colour="Slag", top="DustShadow", rough=0.4, detail=1)
    a.auto_collider = True   # one box over the whole cluster: no wedge gaps, nothing to walk into
    # No horror dressing: natural rock, nowhere near a rendering site ('horror' changes nothing here).
    return a.build(ao=AO, ao_distance=0.8)


# =================================================================================================================
# Gantry crane (hero landmark): 16 m span, 11 m tall, a container still hanging
# =================================================================================================================

def gantry_crane(name, seed=13, horror=None):
    a = Asset(name, seed)
    span, height, depth = 16.0, 11.0, 7.0
    Y = "YardYellow"
    for sx in (-1, 1):
        x = sx * span / 2
        # Bogie beam on rails, with wheel sets.
        a.box((1.2, depth + 2.0, 0.7), (x, 0, 0.55), colour=Y, rust=0.35, bevel=0.05)
        for sy in (-1, 1):
            for k in (0, 1):
                a.cyl(0.32, 0.25, (x, sy * (depth / 2 + 0.3) + (k - 0.5) * 1.0, 0.32), rot=(0, 90, 0), colour="Gunmetal",
                      sides=12, origin='center', bevel=0.02)
            a.box((0.6, 0.5, 0.5), (x, sy * (depth / 2 + 0.6), 0.9), colour="Gunmetal", bevel=0.03, rust=0.3)
        # Two legs per side (A-frame), cross braces.
        for sy in (-1, 1):
            a.beam((x, sy * depth / 2, 0.9), (x, sy * (depth / 2 - 0.8), height - 0.6), 0.7, colour=Y, rust=0.3, bevel=0.04)
        a.beam((x, -depth / 2 + 0.3, 3.0), (x, depth / 2 - 0.3, 3.0), 0.4, colour=Y, rust=0.3)
        a.beam((x - 0.07, -depth / 2 + 0.4, 3.2), (x - 0.07, depth / 2 - 0.6, height - 1.2), 0.28, colour=Y, rust=0.3)
        a.beam((x + 0.07, depth / 2 - 0.4, 3.2), (x + 0.07, -depth / 2 + 0.6, height - 1.2), 0.28, colour=Y, rust=0.3)
        # Rail under the bogie (short section) and hazard-striped buffers on the bogie ends.
        a.box((0.16, depth + 4.0, 0.14), (x, 0, 0.0), colour="Steel", origin="bottom", bevel=0.01, rust=0.4)   # rail, just past the wheels
        for sy in (-1, 1):
            a.box((0.5, 0.3, 0.5), (x, sy * (depth / 2 + 1.15), 0.55), colour="OilBlack", bevel=0.03)
            for k in range(3):
                a.box((0.52, 0.32, 0.1), (x, sy * (depth / 2 + 1.15), 0.4 + k * 0.15), colour=Y, bevel=0.0)
    # Top girders (two box girders) and end ties.
    for sy in (-1, 1):
        a.box((span + 2.0, 0.8, 1.3), (0, sy * (depth / 2 - 0.8), height), colour=Y, rust=0.3, bevel=0.05)
        for k in range(9):     # girder stiffener ribs
            a.box((0.08, 0.86, 1.2), (-span / 2 + k * span / 8, sy * (depth / 2 - 0.8), height), colour=hp.shade(Y, 0.85), bevel=0)
    for sx in (-1, 1):
        a.box((1.2, depth - 0.8, 1.0), (sx * span / 2, 0, height + 0.1), colour=Y, rust=0.3, bevel=0.05)
    # Access, as on a real rail-mounted gantry: a caged ladder up the outside of the left leg frame with rest
    # landings, a top landing, and a grated footwalk with guardrails along the front girder.
    top = height + 0.65
    fy = depth / 2 - 0.8 + 0.4 + 0.45                                                        # footwalk, outboard of the rear girder
    walk = top - 0.6
    lx, ly = span / 2 + 1.6, 3.0
    a.caged_ladder((lx, ly, 0.0), walk, (1, 0, 0), colour=Y, landing_every=3.6)
    for bz in (2.0, 4.5, 7.0, 9.5):   # brackets tying the ladder to the leg
        a.beam((span / 2 + 0.3, ly, bz), (lx - 0.05, ly, bz), 0.07, colour=Y, bevel=0.0)
    a.grating((lx + 0.1, ly - 0.6, walk), (lx + 0.1, fy + 0.4, walk), 1.2)                   # top landing to the footwalk
    a.rail((lx + 0.75, ly - 0.6, walk), (lx + 0.75, fy + 0.4, walk), 1.1, Y)
    a.rail((lx - 0.5, ly - 0.6, walk), (lx + 0.75, ly - 0.6, walk), 1.1, Y)
    a.grating((-span / 2 - 0.6, fy, walk), (span / 2 + 1.1, fy, walk), 0.8)
    for k in range(9):    # brackets under the footwalk
        bx = -span / 2 + k * span / 8
        a.beam((bx, fy - 0.4, walk - 0.6), (bx, fy + 0.35, walk - 0.02), 0.08, colour=Y, bevel=0.0)
    a.rail((-span / 2 - 0.6, fy + 0.42, walk), (span / 2 + 1.0, fy + 0.42, walk), 1.1, Y, post_every=2.0)
    # Rust bleeding down the face of the front girder.
    a.streaks((-span / 2 - 0.9, -depth / 2 + 0.8 - 0.41, height + 0.55), (1, 0, 0), (0, 0, -1), (0, -1, 0), span + 1.8, 16,
              length=(0.25, 1.15))
    a.streaks((-span / 2 - 0.9, depth / 2 - 0.8 + 0.41, height + 0.55), (1, 0, 0), (0, 0, -1), (0, 1, 0), span + 1.8, 10,
              length=(0.25, 1.15))
    # Chains left hanging from the rear girder: one with a meat hook, still swaying a little.
    hooks = [a.chain((-4.2, depth / 2 - 0.8, height - 0.65), 4.6, sway=(4, -3))]
    a.hook(hooks[0], 0.5, yaw=30)
    a.chain((-2.9, depth / 2 - 0.8, height - 0.65), 2.4, sway=(-2, 2))
    hooks.append(a.chain((5.8, depth / 2 - 0.8, height - 0.65), 3.4, sway=(2, 3)))
    a.hook(hooks[1], 0.4, yaw=-60)

    # Trolley with the operator cab hanging under it.
    tx = 2.5
    a.box((2.6, depth - 0.6, 0.9), (tx, 0, height + 1.1), colour=Y, rust=0.25, bevel=0.05)
    a.box((1.6, 2.0, 1.2), (tx + 0.4, 1.0, height + 2.1), colour="Gunmetal", bevel=0.05, rust=0.3)   # winch house
    a.cyl(0.35, 1.6, (tx - 0.6, 1.0, height + 1.9), rot=(90, 0, 0), colour="OilBlack", sides=12, origin='center')
    # Operator cab hung from the trolley, outboard of the front girder (it travels with the load).
    cab_z, cab_x, cab_y = height - 1.9, tx + 0.6, -depth / 2 - 0.45
    a.box((1.8, 1.7, 2.0), (cab_x, cab_y, cab_z), colour="CompanyWhite", edge="Rust", bevel=0.06, rust=0.3)
    a.box((1.84, 1.3, 0.85), (cab_x, cab_y - 0.05, cab_z + 0.25), colour="Glass", bevel=0.0)
    a.box((1.5, 1.74, 0.85), (cab_x, cab_y, cab_z + 0.25), colour="Glass", bevel=0.0)
    a.box((1.3, 0.06, 0.5), (cab_x, cab_y - 0.88, cab_z - 0.55), colour="Glass", bevel=0.0)    # floor window
    a.box((1.9, 1.8, 0.12), (cab_x, cab_y, cab_z + 1.06), colour="TallowOrange", bevel=0.02)
    for dx in (-0.7, 0.7):
        a.beam((cab_x + dx, cab_y, cab_z + 1.1), (cab_x + dx, -depth / 2 + 1.0, height + 1.1), 0.16, colour="Gunmetal", kind='i')
    a.streaks((cab_x - 0.85, cab_y - 0.86, cab_z + 0.95), (1, 0, 0), (0, 0, -1), (0, -1, 0), 1.7, 4, length=(0.3, 0.9))

    # No hanging load here: the Yard single hanging container is the story vignette, hung from this trolley in code.
    hang = 5.2
    # Collision: bogies (with buffers), the four legs, the caged ladder and its landings.
    for sx in (-1, 1):
        a.collider((sx * span / 2, 0, 0.55), (1.3, depth + 2.6, 1.1))
        for sy in (-1, 1):
            a.collider((sx * span / 2, sy * 3.1, 5.2), (0.8, 1.6, 10.4))
    a.collider((lx + 0.3, 3.6, walk / 2), (1.4, 2.0, walk))
    if _on(horror):
        horror_crane(a, seed, span, height, depth, hooks, tx, (cab_x, cab_y, cab_z), hang)
    return a.build(ao=AO, ao_distance=1.5)


def horror_crane(a, seed, span, height, depth, hooks, tx, cab, hang):
    """The Yard's landmark. Wax only where the story puts it: the container still hanging from the spreader held
    the last shipment of tallow, and fat has run out through its floor. The rest of the crane stays clean (no wax,
    no teeth, no prints, no tally marks); the empty cab keeps its old company sign: Mr. Wick v1, faded, intact."""
    h = Rot(a, seed)
    focus = FOCUS.setdefault(a.name, {})
    # The close-ups still look where the hook clot and the ladder prints used to be.
    k = 0.5 / 0.45
    focus["hook"] = hooks[0] + Matrix.Rotation(math.radians(30), 3, 'Z') @ Vector((0.17 * k, 0, -0.6 * k))
    focus["ladder"] = Vector((span / 2 + 0.6, 3.4, 1.55))

    # The cab door (+X side): its outline and a handle, and beside it the founding-era company sign.
    cx, cy, cz_ = cab
    door = Face((cx + 0.9, cy, cz_), (0, 1, 0), (0, 0, 1), (1, 0, 0))
    h.stroke(door, [(-0.02, -0.19), (-0.02, -0.93), (0.64, -0.93), (0.64, -0.19)], 0.014, 0, "#3A2A22")
    a.box((0.04, 0.035, 0.13), door.at(0.56, -0.52, 0.02), colour="Gunmetal", bevel=0.006)
    h.wick_sticker(door, -0.46, -0.56, 0.4, pose="wave", version="v1", plate=True)
    focus["cab"] = door.at(0.05, -0.55)
    h.snag_report()


# =================================================================================================================
# Smelter stacks (hero landmark): furnace house, three chimneys, glowing mouth
# =================================================================================================================

def smelter(name, seed=17, horror=None):
    a = Asset(name, seed)
    # Furnace house: brick-dark base, rusted upper walls, sloped roof.
    a.box((14.0, 9.0, 1.2), (0, 0, 0), colour="Concrete", origin='bottom', bevel=0.06, dent=0.04)
    a.box((12.0, 8.0, 6.0), (0, 0, 1.2), colour="Rust", origin='bottom', bevel=0.06, rust=0.4)
    for k in range(13):     # vertical wall ribs
        x = -6.0 + k
        a.box((0.18, 8.3, 5.9), (x, 0, 1.25), colour="OxideDark", origin='bottom', bevel=0.02)
    roof = [(-6.4, 0.0), (6.4, 0.0), (6.4, 0.6), (-6.4, 2.4)]
    a.prism(roof, 8.6, loc=(0, -4.3, 7.2), rot=(-90, 0, 0), colour="Gunmetal", rust=0.5, bevel=0.04, centered=False)

    # Furnace mouth on the front: a thick arch frame, glowing slag inside, a pouring channel.
    fy = -4.05
    a.box((4.6, 1.2, 4.2), (0, fy - 0.3, 1.2), colour="OxideDark", origin='bottom', bevel=0.08)
    a.box((3.0, 0.4, 2.4), (0, fy - 0.75, 1.4), colour="Slag", origin='bottom', bevel=0.05)
    a.box((2.6, 0.3, 2.0), (0, fy - 0.85, 1.5), colour="SmeltGlow", origin='bottom', glow=True, bevel=0.0)
    a.box((1.0, 4.5, 0.35), (0, fy - 2.9, 1.1), rot=(-8, 0, 0), colour="OxideDark", bevel=0.04)          # channel
    a.box((0.6, 4.3, 0.1), (0, fy - 2.9, 1.3), rot=(-8, 0, 0), colour="SmeltGlow", glow=True, bevel=0.0)   # molten run
    a.rock((3.2, 2.6, 0.9), (0, fy - 5.6, 0), colour="Slag", top="OxideDark", rough=0.25, detail=1)          # slag puddle
    a.box((2.2, 1.6, 0.06), (0, fy - 5.6, 0.18), colour="SmeltGlow", glow=True, bevel=0.0)

    # Three chimneys of different heights with bands, soot tops and a catwalk on the tallest.
    for (x, y, h, r) in ((-3.8, 1.6, 22.0, 1.2), (0.0, 2.2, 26.0, 1.4), (3.8, 1.6, 19.0, 1.1)):
        prof = [(r * 1.25, 0.0), (r * 1.25, 1.2), (r, 1.6), (r * 0.82, h - 1.5), (r * 0.9, h - 1.2), (r * 0.9, h - 0.6),
                (r * 0.82, h - 0.5), (r * 0.82, h)]
        a.lathe(prof, (x, y, 7.0), colour="Rust", sides=14, rust=0.45)
        for t in (0.25, 0.5, 0.75):
            z = 7.0 + 1.6 + (h - 3.1) * t
            rr = r - (r - r * 0.82) * t + 0.04
            a.lathe([(0.0, z - 7.0), (rr, z - 7.0), (rr, z - 7.0 + 0.3), (0.0, z - 7.0 + 0.3)], (x, y, 7.0),
                    colour="OxideDark", sides=14)
        a.lathe([(0.0, h - 1.2), (r * 0.91, h - 1.2), (r * 0.91, h + 0.02), (0.0, h + 0.02)], (x, y, 7.0),
                colour="OilBlack", sides=14)    # soot
        if h > 24:
            cz = 7.0 + h * 0.62
            a.lathe([(r * 0.8, cz - 7.0), (r * 1.9, cz - 7.0), (r * 1.9, cz - 6.88), (r * 0.8, cz - 6.88)], (x, y, 7.0),
                    colour="Gunmetal", sides=16, smooth=False)
            for k in range(16):
                ang = k / 16 * math.tau
                a.cyl(0.03, 1.0, (x + math.cos(ang) * r * 1.85, y + math.sin(ang) * r * 1.85, cz + 0.1), colour="Gunmetal", sides=5, bevel=0)
            a.lathe([(r * 1.82, cz + 0.98 - 7.0), (r * 1.9, cz + 0.98 - 7.0), (r * 1.9, cz + 1.06 - 7.0), (r * 1.82, cz + 1.06 - 7.0)],
                    (x, y, 7.0), colour="Gunmetal", sides=16, smooth=False)
    # Pipes from the house into the chimneys and down the side.
    a.beam((-6.2, -2.0, 4.0), (-6.2, -2.0, -0.1), 0.6, colour="Gunmetal", kind='pipe', rust=0.4, sides=10)
    a.beam((-6.2, -2.0, 4.0), (-6.2, 3.0, 4.0), 0.6, colour="Gunmetal", kind='pipe', rust=0.4, sides=10)
    a.beam((6.2, 2.5, 5.5), (8.5, 2.5, 5.5), 0.8, colour="Rust", kind='pipe', rust=0.5, sides=10)
    a.beam((8.5, 2.5, 5.9), (8.5, 2.5, -0.1), 0.8, colour="Rust", kind='pipe', rust=0.5, sides=10)
    # Lit windows (sodium light inside: the yard's few warm windows), on both long walls.
    for sx in (-1, 1):
        for k in range(5):
            a.box((0.12, 0.9, 0.7), (sx * 6.02, -2.8 + k * 1.4, 4.6), colour="Sodium", glow=True, bevel=0.0)
            a.box((0.16, 1.1, 0.12), (sx * 6.05, -2.8 + k * 1.4, 4.2), colour="OxideDark", bevel=0.01)
    # Annex with a saw-tooth roof on the +X side.
    a.box((6.0, 7.0, 4.1), (9.0, 0.5, -0.1), colour="Gunmetal", origin="bottom", bevel=0.05, rust=0.45)
    for k in range(3):
        tooth = [(-1.0, 0.0), (1.0, 0.0), (1.0, 1.4), (0.6, 1.4)]
        a.prism(tooth, 7.0, loc=(7.0 + k * 2.0, 0.5, 4.0), rot=(90, 0, 0), colour="Rust", bevel=0.03, rust=0.4)
        a.box((0.08, 6.8, 1.1), (7.0 + k * 2.0 + 0.95, 0.5, 4.75), colour="Glass", bevel=0.0)
    a.box((2.6, 0.2, 3.0), (9.0, -3.05, 0.0), colour="YardYellow", origin='bottom', bevel=0.03, rust=0.5)      # roller door
    for k in range(7):
        a.box((2.62, 0.24, 0.05), (9.0, -3.07, 0.3 + k * 0.4), colour=hp.shade("YardYellow", 0.75), bevel=0.0)
    # Ore hopper on legs and the conveyor that feeds it from the ground.
    hx, hy = -4.0, -6.8
    a.lathe([(0.3, 0.0), (1.8, 2.2), (1.9, 2.2), (1.9, 3.6), (0.0, 3.6)], (hx, hy, 4.5), colour="Rust", sides=8, rust=0.5, smooth=False)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.beam((hx + sx * 1.4, hy + sy * 1.4, -0.1), (hx + sx * 1.3, hy + sy * 1.3, 6.2), 0.22, colour="Gunmetal", kind='i')
    a.beam((hx, hy - 12.0, 0.6), (hx, hy - 0.8, 8.4), 0.9, colour="Gunmetal", bevel=0.03)          # conveyor housing
    a.beam((hx, hy - 12.0, 1.05), (hx, hy - 0.8, 8.85), 0.6, colour="OilBlack", bevel=0.0)           # belt
    for k in range(4):
        t = (k + 0.5) / 4
        a.beam((hx, hy - 12.0 + 11.2 * t, -0.1), (hx, hy - 12.0 + 11.2 * t, 0.6 + 7.8 * t), 0.18, colour="Gunmetal", kind='i')
    # Stairs up the -X wall to a door.
    for k in range(14):
        a.box((1.1, 0.45, 0.2), (-6.7, -3.0 + k * 0.42, 0.2 + k * 0.32), colour="Gunmetal", bevel=0.01)
    a.box((1.2, 1.6, 0.12), (-6.7, 3.3, 4.6), colour="Gunmetal", bevel=0.01)
    a.box((0.1, 1.0, 2.1), (-6.03, 3.3, 4.66), colour="OxideDark", origin='bottom', bevel=0.01)
    a.beam((-7.25, -3.0, 1.2), (-7.25, 3.3, 5.6), 0.05, colour="YardYellow", kind='pipe', sides=6)    # hand rail
    # A big extractor fan in the annex wall: a dark throat, five blades, a hub and a guard grille.
    fx, fz = 12.06, 2.2
    a.cyl(1.25, 0.3, (fx - 0.1, 0.5, fz), rot=(0, 90, 0), colour="Gunmetal", sides=16, origin='center', rust=0.4)
    a.cyl(1.05, 0.34, (fx - 0.1, 0.5, fz), rot=(0, 90, 0), colour="OilBlack", sides=16, origin='center', bevel=0.0)
    for k in range(5):
        ang = k * 72 + 12
        a.box((0.06, 0.36, 0.95), (fx + 0.04, 0.5 + math.sin(math.radians(ang)) * 0.5, fz + math.cos(math.radians(ang)) * 0.5),
              rot=(ang, 18, 0), colour="Rust", bevel=0.01, rust=0.5)
    a.cyl(0.18, 0.2, (fx + 0.06, 0.5, fz), rot=(0, 90, 0), colour="Gunmetal", sides=10, origin='center')
    for k in range(-4, 5):
        a.box((0.03, 0.03, 2.1 * math.sqrt(max(0.0, 1 - (k / 4.6) ** 2))), (fx + 0.12, 0.5 + k * 0.23, fz), colour="Gunmetal", bevel=0.0)
    a.box((0.03, 2.1, 0.03), (fx + 0.12, 0.5, fz), colour="Gunmetal", bevel=0.0)
    # Rust weeping from the roofline and from under every window.
    a.streaks((-6.0, -4.0, 7.1), (1, 0, 0), (0, 0, -1), (0, -1, 0), 12.0, 18, length=(0.6, 2.6))
    for sx in (-1, 1):
        a.streaks((sx * 6.0, -3.4 if sx > 0 else 3.4, 4.2), (0, sx, 0), (0, 0, -1), (sx, 0, 0), 6.8, 9, length=(0.5, 2.2))
    a.streaks((12.0, -2.9, 3.95), (0, 1, 0), (0, 0, -1), (1, 0, 0), 6.8, 8, length=(0.4, 1.6))
    # Company sign over the mouth.
    a.box((6.0, 0.2, 1.1), (0, -4.2, 6.0), colour="TallowOrange", edge="CompanyWhite", bevel=0.04)
    a.box((5.4, 0.24, 0.25), (0, -4.2, 5.85), colour="CompanyWhite", bevel=0.0)
    # Collision (upright boxes, no-stuck rules): slab, house, furnace front, channel, slag, annex + fan, hopper,
    # conveyor, stairs.
    a.collider((0, 0, 0.6), (14.0, 9.0, 1.2))
    a.collider((0, 0, 4.2), (12.3, 8.3, 6.0))
    a.collider((0, -4.45, 2.7), (4.6, 1.3, 5.4))
    a.collider((0, -6.95, 0.75), (1.1, 4.6, 1.5))
    a.collider((0, -9.65, 0.55), (2.6, 2.0, 1.1))
    a.collider((9.15, 0.5, 2.0), (6.5, 7.0, 4.0))
    a.collider((-4.0, -6.8, 4.5), (3.0, 3.0, 9.0))
    a.collider((-4.0, -13.2, 4.5), (1.0, 11.2, 9.0))
    a.collider((-6.7, 0.15, 2.4), (1.3, 6.6, 4.8))
    if _on(horror):
        horror_smelter(a, seed)
    return a.build(ao=AO, ao_distance=2.0)


def horror_smelter(a, seed):
    """The worst of it outdoors (the furnace on the ridge belongs to the plant, so wax is allowed): the furnace
    mouth crusted in fat like a shrine of melted candles, stalactites hanging in front of the glow, a mound of it on
    the ground below, the chimney bases buried in it and the roofline weeping. No teeth or bones (Tier 3 and the
    Ribcage only), and the company sign stays clean."""
    h = Rot(a, seed)
    rng = h.rng
    focus = FOCUS.setdefault(a.name, {})
    fz = -4.95   # the furnace frame's front face
    h.curtain((-2.05, fz, 5.32), (1, 0, 0), (0, 0, -1), (0, -1, 0), 4.1, 1.75, thick=0.16, gap=-0.01, cols=22,
              fingers=0.4, beads=4)
    h.curtain((-1.3, -5.07, 3.75), (1, 0, 0), (0, 0, -1), (0, -1, 0), 2.6, 1.25, thick=0.09, gap=0.0, cols=18,
              fingers=0.55, beads=6, top_colour=TALLOW_AGED)
    eye = lambda p, n: 1.25 < p.z < 2.15
    left = []
    for x0 in (-2.28, 1.56):
        h.curtain((x0, fz, 5.05), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.72, 3.85, thick=0.13, gap=-0.01, cols=8,
                  fingers=0.5, beads=2, min_len=0.8)
        if not left:
            left = [p for p, n in h.spots if eye(p, n)]
    left = left or [Vector((-1.9, -5.1, 1.6))]
    focus["teeth"] = sum(left, Vector()) / len(left)    # the left curtain at eye height (where the teeth were)
    focus["mouth"] = Vector((0.0, -5.0, 2.6))
    # Stalactites off the frame's overhang, and the mound they built on the ground.
    for xa, xb in ((-2.1, -0.65), (0.65, 2.1)):
        h.drips((xa, -4.75, 1.21), (xb, -4.75, 1.21), 4, length=(0.2, 0.7), r=(0.03, 0.05))
    h.pool((0.0, -4.95, 0.0), 1.3, 0.06, stretch=(1.9, 0.75), lumps=0.8)
    # The chimney bases buried in crust (kept on the roof), and the roofline weeping between the wall ribs.
    for (x, y, R, inner, hh, sink, lumps) in ((-3.8, 1.6, 1.7, 1.47, 0.5, 0.02, 0.7), (0.0, 1.45, 2.0, 1.0, 0.55, 0.032, 0.6),
                                              (3.8, 1.6, 1.65, 1.35, 0.45, 0.026, 0.7)):
        h.pool((x, y, 7.2), R, hh, inner=inner, sink=sink, lumps=lumps, sides=20, lobes=0, blobs=4)
    for x0 in (-5.82, -3.82, 3.18, 4.18):
        h.curtain((x0, -4.0, 7.24), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.64, rng.uniform(1.0, 2.4), thick=0.1, cols=8,
                  fingers=0.4)
    # The hopper drips onto the conveyor feed.
    h.drips((-4.1, -6.8, 4.52), (-3.9, -6.8, 4.52), 2, length=(0.3, 0.8), r=(0.03, 0.04))
    h.snag_report()


# =================================================================================================================
# Main: build, lay out, render
# =================================================================================================================

BUILDERS = [   # each takes horror=True/False (None: the command line decides)
    ("container_teal", lambda **k: container("container_teal", "YardTeal", seed=1, **k)),
    ("container_red_open", lambda **k: container("container_red_open", "YardRed", doors_open=1.0, seed=2, **k)),
    ("drum_red", lambda **k: drum("drum_red", "YardRed", seed=3, **k)),
    ("drum_yellow", lambda **k: drum("drum_yellow", "YardYellow", band="OilBlack", seed=4, **k)),
    ("drum_lying", lambda **k: drum("drum_lying", "Rust", seed=5, lying=True, rust=0.6, **k)),
    ("drum_crushed", lambda **k: drum("drum_crushed", "YardTeal", seed=6, crushed=True, rust=0.4, **k)),
    ("drum_pallet", lambda **k: drum_pallet("drum_pallet", **k)),
    ("supply_crate", lambda **k: supply_crate("supply_crate", **k)),
    ("lamp_post", lambda **k: lamp_post("lamp_post", **k)),
    ("scrap_heap", lambda **k: scrap_heap("scrap_heap", 3.2, 2.4, seed=7, **k)),
    ("scrap_heap_small", lambda **k: scrap_heap("scrap_heap_small", 1.6, 1.3, seed=9, **k)),
    ("rocks", lambda **k: rocks("rocks", **k)),
    ("gantry_crane", lambda **k: gantry_crane("gantry_crane", **k)),
    ("smelter", lambda **k: smelter("smelter", **k)),
    ("fence", lambda **k: fence("fence", **k)),
    ("fence_torn", lambda **k: fence("fence_torn", torn=True, seed=22, **k)),
    ("fence_post", lambda **k: fence_post("fence_post", **k)),
    ("fence_helmet_6", lambda **k: fence_helmet_6("fence_helmet_6", **k)),
    ("container_teal_kim", lambda **k: container("container_teal_kim", "YardTeal", seed=1, kim=True, **k)),
]

# Cameras for the landmarks (target, distance, yaw, pitch, lens): framing by bounds leaves them tiny.
MODEL_CAMS = {
    "gantry_crane": ((0.5, 0.0, 6.0), 30.0, 38, 13, 35),
    "smelter": ((1.0, -3.0, 13.0), 62.0, 30, 9, 35),
}
# Close-ups of the strongest details: file, model, FOCUS key, offset, distance, yaw, pitch, lens.
# The file names are kept from the first horror pass; where a detail was removed by the WORLD-BIBLE cleanup (seam,
# spill, hook, ladder, lamp candle) the same camera shows the cleaned-up spot ("tally" is now the Mr. Wick sticker).
CLOSEUPS = [
    ("close_container_seam", "container_teal", "seam", (0, 0, 0), 2.8, 66, 6, 40),
    ("close_container_tally", "container_teal", "tally", (0, 0, 0), 1.9, 12, 4, 45),
    ("close_container_spill", "container_red_open", "spill", (0, 0, 0.3), 3.2, 62, 24, 40),
    ("close_smelter_mouth", "smelter", "mouth", (0, 0, 0), 7.5, 22, 4, 35),
    ("close_smelter_teeth", "smelter", "teeth", (0, 0, 0), 1.7, 20, 10, 45),
    ("close_crane_hook", "gantry_crane", "hook", (0, 0, -0.15), 2.0, 40, 2, 45),
    ("close_crane_cab", "gantry_crane", "cab", (0, 0, 0.1), 2.3, 80, 4, 40),
    ("close_crane_ladder", "gantry_crane", "ladder", (0, 0, 0), 2.4, 62, 4, 40),
    ("close_lamp_candle", "lamp_post", "candle", (0, 0, -0.05), 1.15, 70, 6, 50),
    ("close_drum_pool", "drum_red", "pool", (0, 0, 0), 1.4, 32, 32, 45),
    ("close_fence_helmet", "fence_helmet_6", "helmet", (0, 0, 0), 1.0, 14, 2, 50),
    ("close_container_kim", "container_teal_kim", "kim", (0, 0, 0), 1.6, 75, 4, 45),
    ("close_fence_glove", "fence_torn", "glove", (0, 0, 0), 1.2, 22, 3, 50),
]
BEFORE_AFTER = ("container_teal", "gantry_crane", "smelter")


def place(ob, loc, yaw=0.0, name=None):
    """A copy of an asset (sharing its mesh) placed in the diorama."""
    c = ob.copy()
    c.name = name or ob.name + "_copy"
    c.location = loc
    c.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(c)
    c.hide_render = False
    return c


def diorama(b):
    """A corner of the Container Yard: the money shot for the theme. Returns the camera and the lamp lights."""
    lights = []
    if not all(k in b for k in ("gantry_crane", "container_teal", "container_red_open", "smelter")):
        return None, lights
    place(b["smelter"], (-24, 92, 0), -25)
    place(b["gantry_crane"], (6, 34, 0), 8)
    place(b["container_teal"], (-9, 18, 0), 82)
    place(b["container_teal"], (-9, 18, 2.6), 86)
    place(b["container_red_open"], (-4.5, 21, 0), 95)
    place(b["container_teal"], (14, 22, 0), -4)
    place(b["container_red_open"], (16, 40, 0), 30)
    if "scrap_heap" in b:
        place(b["scrap_heap"], (8, 12, 0), 40)
        place(b["scrap_heap"], (-26, 40, 0), 140)
    if "scrap_heap_small" in b:
        place(b["scrap_heap_small"], (-3, 9, 0), 10)
    if "drum_pallet" in b:
        place(b["drum_pallet"], (-5.5, 12.5, 0), 20)
    for k, (x, y, yaw) in enumerate([(-3.2, 13.5, 0), (-2.4, 14.6, 40), (2.5, 8.5, 0)]):
        key = ("drum_red", "drum_yellow", "drum_lying")[k]
        if key in b:
            place(b[key], (x, y, 0), yaw)
    if "drum_crushed" in b:
        place(b["drum_crushed"], (0.6, 10.5, 0), 70)
    if "supply_crate" in b:
        place(b["supply_crate"], (3.6, 11.0, 0), -20)
        place(b["supply_crate"], (3.8, 11.1, 0.8), -12)
    if "lamp_post" in b:
        for (x, y, yaw) in ((-1.0, 17.0, 200), (12.0, 30.0, 160)):
            place(b["lamp_post"], (x, y, 0), yaw)
            r = math.radians(yaw)
            hx, hy = x + math.cos(r) * 1.66, y + math.sin(r) * 1.66
            lights.append(hp.lamp_light((hx, hy, 4.95)))
    if "fence" in b:
        # A fence line down the left of the yard, one panel torn open; another behind the heap.
        for run, (sx, sy, yaw, n, torn_at) in enumerate(((-7.5, 9.0, 80, 4, 1), (10.5, 15.0, 88, 4, -1))):
            d = (math.cos(math.radians(yaw)), math.sin(math.radians(yaw)))
            for i in range(n):
                key = "fence_torn" if i == torn_at and "fence_torn" in b else "fence"
                place(b[key], (sx + d[0] * 3.0 * i, sy + d[1] * 3.0 * i, 0), yaw)
    cam = hp.camera("Cam_Diorama", (1, 24, 3.2), 23, yaw=8, pitch=6, lens=26)
    return cam, lights


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def compare_colliders(names):
    """Checks the collision boxes against the ones the game uses now (colliders.json): footprints must not move."""
    try:
        with open(os.path.join(FBX, "colliders.json")) as fh:
            game = {m["name"]: m["boxes"] for m in json.load(fh)["models"]}
    except OSError:
        print("[colliders] no colliders.json to compare with")
        return
    for n in names:
        mine, theirs = hp.COLLIDERS.get(n, []), game.get(n)
        if theirs is None:
            print(f"[colliders] {n}: not in the game's colliders.json")
            continue
        worst = 0.0 if len(mine) == len(theirs) else 99.0
        for m, t in zip(mine, theirs):
            for x, y in zip(m["c"] + m["s"] + [m["yaw"]], t["c"] + t["s"] + [t["yaw"]]):
                worst = max(worst, abs(x - y))
        print(f"[colliders] {n}: {len(mine)} boxes, {'unchanged' if worst <= 0.005 else 'CHANGED'} (max diff {worst:.3f})")


def solo(ob, objects):
    for o in objects:
        o.hide_render = o is not ob


def model_cam(name, ob):
    if name in MODEL_CAMS:
        t, d, yaw, pitch, lens = MODEL_CAMS[name]
        return hp.camera("Cam_" + name, t, d, yaw, pitch, lens)
    big = max(ob.dimensions) > 12
    return hp.frame(ob, yaw=38, pitch=20 if big else 18, lens=40 if big else 50, margin=1.08)


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built, twins, stats = {}, {}, {}
    for name, make in BUILDERS:
        if ONLY and name not in ONLY:
            continue
        print("building", name)
        before = Asset.issues
        built[name] = make()
        stats[name] = (triangles(built[name]), Asset.issues - before)
    if HORROR and "norender" not in ARGS:   # the previous versions, for the before/after pairs
        for name, make in BUILDERS:
            if name in BEFORE_AFTER and name in built:
                print("building plain", name)
                before = Asset.issues
                twins[name] = make(horror=False)
                stats[name + " (plain)"] = (triangles(twins[name]), Asset.issues - before)
    for name, (tris, issues) in stats.items():
        print(f"[report] {name}: {tris} tris, {issues} unresolved coplanar pairs")
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    compare_colliders(list(built))
    hp.setup_look()
    hp.ground(600.0, lumps=0.0)

    if "norender" not in ARGS:
        everything = list(built.values()) + list(twins.values())
        # Each asset alone at the origin, with the haze pushed back so it reads clearly; the plain twin with the
        # same camera for the before/after pairs.
        for name, ob in built.items():
            solo(ob, everything)
            ob.location = (0, 0, 0)
            cam = model_cam(name, ob)
            d = (cam.location - Vector(ob.location)).length
            hp.set_fog(d * 1.6, d * 8.0, 0.7)
            hp.render(cam, os.path.join(OUT, f"{name}.png"))
            if name in twins:
                solo(twins[name], everything)
                twins[name].location = (0, 0, 0)
                hp.render(cam, os.path.join(OUT, f"before_{name}.png"))
        if HORROR:
            for fname, model, key, off, dist, yaw, pitch, lens in CLOSEUPS:
                p = FOCUS.get(model, {}).get(key)
                if model not in built or p is None:
                    continue
                solo(built[model], everything)
                cam = hp.camera("Cam_" + fname, Vector(p) + Vector(off), dist, yaw, pitch, lens)
                hp.set_fog(max(6.0, dist * 3.0), dist * 14.0 + 20.0, 0.7)
                hp.render(cam, os.path.join(OUT, fname + ".png"))
        for ob in everything:
            ob.hide_render = True

        # The yard diorama: by day (orange haze), then at dusk (thick fog, lamps on), and at dusk at eye
        # height by the teal container's doors.
        hp.set_fog(hp.LOOK["fog_start"], hp.LOOK["fog_end"], hp.LOOK["fog_max"])
        cam, lights = diorama(built)
        if cam is not None:
            for l in lights:
                l.hide_render = True
            hp.render(cam, os.path.join(OUT, "diorama_day.png"))
            for l in lights:
                l.hide_render = False
            hp.set_mood(light=(0.95, 0.6, 0.46), shadow=(0.3, 0.27, 0.4), haze="#5A3227", sky_top="#3E2520",
                        fog=(4.0, 48.0, 0.97), sun_colour=(1.0, 0.4, 0.26), sun_energy=1.3, sun_elevation=5, world=0.5)
            hp.render(cam, os.path.join(OUT, "diorama_dusk.png"))
            close = hp.camera("Cam_DuskClose", (17.0, 21.6, 1.25), 5.2, yaw=64, pitch=4, lens=30)
            hp.render(close, os.path.join(OUT, "diorama_dusk_close.png"))

    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        for name, ob in built.items():
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
        # Collision boxes per model, in Blender axes (x right, y forward, z up); the game converts them.
        hp.merge_colliders(os.path.join(FBX, "colliders.json"), list(built))

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "dross_batch1_horror.blend" if HORROR else "dross_batch1_plain.blend"))


main()
