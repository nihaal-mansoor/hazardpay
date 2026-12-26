"""
Mr. Wick as flat printed artwork (docs/DESIGN-V2.md 9.1, points 3-9): 2D polygons in layers, for posters, signs and
stickers. Pure geometry (only mathutils): import it from any Blender script.

    import mr_wick_art as wa
    art = wa.figure("wave")                       # modern Mr. Wick, waving
    for layer, colour, polys in art.layers(wa.PRINT, at=(x, y), scale=s):
        ...   # draw polys (lists of (x, y), counter-clockwise) on decal layer 'layer' in 'colour'

Units: the candle's body is 1.0 tall, origin at the bottom centre of the body, x right (viewer's right), y up.
The figure fits roughly in x -0.75..0.75, y -0.02..1.6 (the flame tip). bounds() gives the exact box.

Layers (0 = lowest; draw each one LAYER further off the surface than the one before):
  0 key line (navy outlines under everything)   1 fills (paper, flame orange)
  2 second inks (halftone, cheeks, flame core, bow tie, badge, hard hat)
  3 key details (eyes, brows, mouth, drips, contours; outlines of pieces in front of the body)
  4 front fills (a hand in front of the face) + paper details (eye highlights, tongue, folds)
  5 key details of the front pieces (finger lines)
Within one layer no two different colours overlap, so a layer can be one flat sheet per colour.
"""
import math

from mathutils import Vector

# ---------------------------------------------------------------------------------------------------------------
# Palettes: role -> sRGB hex. PRINT = the mid-century three-colour print (navy, orange, mustard on cream paper).
# ---------------------------------------------------------------------------------------------------------------

PRINT = {
    "key": "#22384F", "paper": "#EFE5C8", "flame": "#E2682C", "core": "#EDB740", "shade": "#EDB740",
    "cheek": "#E2682C", "tie": "#22384F", "badge": "#22384F", "hat": "#EDB740", "tongue": "#E2682C",
    "hilite": "#EFE5C8", "board": "#E2682C", "sheet": "#EFE5C8",
}
# The founding-era design as it survives on 40-year-old plant signage: sun-faded, yellowed.
VINTAGE = {
    "key": "#4A5A63", "paper": "#DDCCA3", "flame": "#C47C4E", "core": "#D3AE68", "shade": "#D3AE68",
    "cheek": "#C47C4E", "tie": "#5C7B77", "badge": "#5C7B77", "hat": "#D3AE68", "tongue": "#C47C4E",
    "hilite": "#DDCCA3", "board": "#C47C4E", "sheet": "#DDCCA3",
}
# Full colour (stickers, painted metal): the 3D statue's colours.
COLOUR = {
    "key": "#1B2C3E", "paper": "#F1E6C8", "flame": "#F07A22", "core": "#FFD45A", "shade": "#E9CF98",
    "cheek": "#E8837A", "tie": "#1F4E5A", "badge": "#1D3550", "hat": "#E8B530", "tongue": "#D0605A",
    "hilite": "#FFFFFF", "board": "#9A6A3E", "sheet": "#F4F0E4",
}


# ---------------------------------------------------------------------------------------------------------------
# 2D helpers
# ---------------------------------------------------------------------------------------------------------------

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
               for i in range(len(poly))) / 2


def ccw(poly):
    return list(poly) if area2(poly) >= 0 else list(reversed(poly))


def dedupe(poly, eps=1e-6):
    out = []
    for p in poly:
        if not out or (abs(p[0] - out[-1][0]) > eps or abs(p[1] - out[-1][1]) > eps):
            out.append((p[0], p[1]))
    while len(out) > 1 and abs(out[0][0] - out[-1][0]) <= eps and abs(out[0][1] - out[-1][1]) <= eps:
        out.pop()
    return out


def ellipse(cx, cy, rx, ry, n=14, rot=0.0):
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


def ribbon_sides(pts, widths, taper=1.0):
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


def ribbon_quads(pts, widths, taper=1.0):
    """A polyline -> quads (strokes)."""
    if len(pts) < 2:
        return []
    left, right = ribbon_sides(pts, widths, taper)
    return [[tuple(right[i]), tuple(right[i + 1]), tuple(left[i + 1]), tuple(left[i])] for i in range(len(pts) - 1)]


def ribbon_poly(pts, widths, taper=1.0):
    """A polyline -> one outline polygon."""
    left, right = ribbon_sides(pts, widths, taper)
    return ccw([tuple(p) for p in right] + [tuple(p) for p in reversed(left)])


def capsule(p0, p1, w, n=6):
    """A rounded stroke from p0 to p1 (one convex polygon): fingers, thumbs, arms' ends."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-9:
        return ellipse(p0.x, p0.y, w / 2, w / 2, 2 * n)
    a = math.atan2(d.y, d.x)
    r = w / 2
    pts = []
    for i in range(n + 1):
        t = a - math.pi / 2 + math.pi * i / n
        pts.append((p1.x + math.cos(t) * r, p1.y + math.sin(t) * r))
    for i in range(n + 1):
        t = a + math.pi / 2 + math.pi * i / n
        pts.append((p0.x + math.cos(t) * r, p0.y + math.sin(t) * r))
    return ccw(dedupe(pts))


def offset_poly(poly, d):
    """Grows a polygon outwards by d (mitred, clamped): the key line under a fill."""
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
        out.append(tuple(p1 + b * (d / max(0.5, b.dot(n0)))))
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


def inside(poly, p):
    x, y = p
    c = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            c = not c
    return c


def seg_dist(p, a, b):
    p, a, b = Vector(p), Vector(a), Vector(b)
    d = b - a
    t = 0.0 if d.length_squared < 1e-12 else max(0.0, min(1.0, (p - a).dot(d) / d.length_squared))
    return (a + d * t - p).length


def edge_dist(poly, p):
    return min(seg_dist(p, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))


def ring(poly, w):
    """A closed outline stroke along a polygon (quads), centred on its edge."""
    pts = list(poly) + [poly[0], poly[1]]
    q = ribbon_quads(pts, w)
    return q[:-1] if len(q) > 1 else q


def arc(cx, cy, rx, ry, a0, a1, n=8, rot=0.0):
    c, s = math.cos(rot), math.sin(rot)
    pts = []
    for i in range(n + 1):
        t = math.radians(a0 + (a1 - a0) * i / n)
        x, y = math.cos(t) * rx, math.sin(t) * ry
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    return pts


def bezier(p0, p1, p2, p3, n=10):
    p0, p1, p2, p3 = (Vector(p) for p in (p0, p1, p2, p3))
    return [tuple(p0 * (1 - t) ** 3 + p1 * 3 * t * (1 - t) ** 2 + p2 * 3 * t * t * (1 - t) + p3 * t ** 3)
            for t in (i / (n - 1) for i in range(n))]


def halftone(test, x0, y0, x1, y1, pitch, radius, sides=6, angle=math.radians(15)):
    """Print dots on a rotated grid: radius(x, y) -> dot radius (0 = none); test(x, y, r) -> keep it."""
    out = []
    c, s = math.cos(angle), math.sin(angle)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    span = math.hypot(x1 - x0, y1 - y0) / 2 + pitch
    k = int(span / pitch) + 1
    for i in range(-k, k + 1):
        for j in range(-k, k + 1):
            u, v = i * pitch + (pitch / 2 if j % 2 else 0.0), j * pitch * 0.866
            x, y = cx + u * c - v * s, cy + u * s + v * c
            if not (x0 <= x <= x1 and y0 <= y <= y1):
                continue
            r = radius(x, y)
            if r < pitch * 0.08 or not test(x, y, r):
                continue
            out.append(ellipse(x, y, r, r, sides, rot=0.3))
    return out


# ---------------------------------------------------------------------------------------------------------------
# The drawing
# ---------------------------------------------------------------------------------------------------------------

class Art:
    """Layered flat artwork: (layer, role, polygon) items."""

    def __init__(self):
        self.items = []
        self.marks = {}      # named points for the caller (eye centres, the flame tip, the mouth ...)

    def add(self, layer, role, polys):
        for p in polys:
            p = dedupe(p)
            if len(p) >= 3 and abs(area2(p)) > 1e-10:
                self.items.append((layer, role, ccw(p)))

    def key(self, layer, polys, d):
        self.add(layer, "key", [offset_poly(p, d) for p in polys])

    def transform(self, fn):
        self.items = [(l, r, [fn(p) for p in poly]) for l, r, poly in self.items]
        self.marks = {k: (fn(v) if isinstance(v, tuple) else v) for k, v in self.marks.items()}

    def check(self, palette, eps=1e-4):
        """Same-layer overlaps between different colours (they would share a plane): [(layer, colour, colour)]."""
        def bb(p):
            xs, ys = [q[0] for q in p], [q[1] for q in p]
            return min(xs), min(ys), max(xs), max(ys)

        def cross(a, b, c, d):
            def o(p, q, r):
                return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
            return o(a, b, c) * o(a, b, d) < -eps * eps and o(c, d, a) * o(c, d, b) < -eps * eps

        def hit(p, q):
            if any(inside(q, v) for v in p) or any(inside(p, v) for v in q):
                return True
            return any(cross(p[i], p[(i + 1) % len(p)], q[j], q[(j + 1) % len(q)])
                       for i in range(len(p)) for j in range(len(q)))
        bad = set()
        by_layer = {}
        for layer, role, poly in self.items:
            by_layer.setdefault(layer, []).append((palette.get(role, role), poly, bb(poly)))
        for layer, rows in by_layer.items():
            rows.sort(key=lambda r: r[2][0])
            for i in range(len(rows)):
                ci, pi, bi = rows[i]
                for j in range(i + 1, len(rows)):
                    cj, pj, bj = rows[j]
                    if bj[0] > bi[2]:
                        break
                    if ci == cj or bj[1] > bi[3] or bi[1] > bj[3]:
                        continue
                    if hit(pi, pj):
                        bad.add((layer, ci, cj))
        return sorted(bad)

    def bounds(self):
        xs = [p[0] for _, _, poly in self.items for p in poly]
        ys = [p[1] for _, _, poly in self.items for p in poly]
        return min(xs), min(ys), max(xs), max(ys)

    def layers(self, palette, at=(0.0, 0.0), scale=1.0, misregister=(0.0, 0.0), shift_roles=("shade", "cheek", "core", "flame", "hat")):
        """[(layer, colour, polys)] sorted by layer, mapped to 'at' and 'scale'. misregister (art units) shifts the
        coloured inks against the key line, like a print whose plates were not quite aligned."""
        out = {}
        for layer, role, poly in self.items:
            dx, dy = misregister if role in shift_roles else (0.0, 0.0)
            pts = [(at[0] + (x + dx) * scale, at[1] + (y + dy) * scale) for x, y in poly]
            colour = palette.get(role, role)
            out.setdefault((layer, colour), []).append(pts)
        return [(l, c, p) for (l, c), p in sorted(out.items(), key=lambda kv: kv[0][0])]


# ---- poses ------------------------------------------------------------------------------------------------------
# Arms: 'path' = points relative to the shoulder (x outwards for the left arm is mirrored automatically: give the
# right arm's points with x towards the viewer's left as negative). 'hand' = glove kind, 'angle' = finger
# direction in degrees (0 = viewer's right, 90 = up), 'front' = drawn in front of the body.
# Brows: (tilt degrees, raise) for the viewer's left and right brow. lean: (sway, tilt) of the S-curve.

POSES = {
    "idle": dict(lean=(0.03, -0.03), brows=((8, 0.0), (-8, 0.0)), mouth="open",
                 arms=[dict(side=-1, path=[(-0.05, 0.0), (-0.13, -0.12), (-0.15, -0.25)], hand="relaxed", angle=-95,
                            front=False),
                       dict(side=1, path=[(0.05, 0.0), (0.13, -0.12), (0.15, -0.25)], hand="relaxed", angle=-85,
                            front=False)]),
    "wave": dict(lean=(0.045, -0.06), brows=((14, 0.02), (-6, 0.0)), mouth="open",
                 arms=[dict(side=-1, path=[(-0.05, 0.02), (-0.2, 0.1), (-0.3, 0.3), (-0.33, 0.48)], hand="open", angle=100,
                            front=False, facing="palm"),
                       dict(side=1, path=[(0.05, 0.0), (0.17, -0.06), (0.16, -0.17), (0.07, -0.2)], hand="fist", angle=200,
                            front=True, hip=True)]),
    "thumbsup": dict(lean=(0.03, 0.05), brows=((10, 0.02), (-14, 0.035)), mouth="open", wink=1,
                     arms=[dict(side=-1, path=[(-0.05, 0.0), (-0.17, -0.08), (-0.22, 0.04), (-0.21, 0.13)], hand="thumb",
                                angle=0, front=False),
                           dict(side=1, path=[(0.05, 0.0), (0.17, -0.06), (0.16, -0.17), (0.07, -0.2)], hand="fist",
                                angle=200, front=True, hip=True)]),
    "point": dict(lean=(0.04, 0.06), brows=((4, 0.03), (-16, 0.0)), mouth="open",
                  arms=[dict(side=-1, path=[(-0.05, 0.01), (-0.2, 0.06), (-0.36, 0.1), (-0.48, 0.13)], hand="point",
                             angle=172, front=False),
                        dict(side=1, path=[(0.05, 0.0), (0.17, -0.06), (0.16, -0.17), (0.07, -0.2)], hand="fist",
                             angle=200, front=True, hip=True)]),
    "shh": dict(lean=(-0.03, -0.04), brows=((-6, 0.0), (-20, 0.045)), mouth="small", eyes="side",
                arms=[dict(side=-1, path=[(-0.05, 0.0), (-0.13, -0.05), (-0.13, 0.08), (-0.05, 0.13)], hand="shh",
                           angle=90, front=True, to_mouth=True),
                      dict(side=1, path=[(0.05, 0.0), (0.12, -0.12), (0.14, -0.25)], hand="relaxed", angle=-80,
                           front=False)]),
    "clipboard": dict(lean=(0.035, -0.04), brows=((22, 0.035), (-22, 0.035)), mouth="grin", sweat=True, board=True,
                      arms=[dict(side=-1, path=[(-0.05, 0.0), (-0.15, -0.07), (-0.13, -0.02), (-0.04, 0.03)],
                                 hand="point", angle=-15, front=True),
                            dict(side=1, path=[(0.05, 0.0), (0.15, -0.09), (0.12, -0.16), (0.03, -0.16)], hand="grip",
                                 angle=170, front=True, board=True)]),
    "salute": dict(lean=(0.02, -0.025), brows=((-4, 0.0), (-12, 0.0)), mouth="open", proud=True,
                   arms=[dict(side=-1, path=[(-0.05, 0.02), (-0.18, 0.1), (-0.2, 0.26), (-0.11, 0.36)], hand="flat",
                              angle=30, front=True, facing="palm", brow=True),
                         dict(side=1, path=[(0.05, 0.0), (0.09, -0.13), (0.1, -0.26)], hand="flat", angle=-90,
                              front=False)]),
}


def _glove(kind, wrist, angle, side, facing="back", s=1.0):
    """A white four-finger mascot glove (three fingers and a thumb) with a rolled cuff.
    Returns (fills, lines): polygons of the glove and its detail strokes (finger gaps, the three stitches)."""
    a = math.radians(angle)
    u = Vector((math.cos(a), math.sin(a)))
    v = Vector((-u.y, u.x))
    w = Vector(wrist)
    ts = -side if facing == "back" else side        # the thumb's side across the hand
    fills, lines = [], []

    def P(du, dv):
        return w + u * du * s + v * dv * s

    # Cuff: a rolled band across the wrist, flaring a little.
    cuff = [P(-0.02, -0.06), P(0.03, -0.068), P(0.03, 0.068), P(-0.02, 0.06)]
    fills.append([tuple(p) for p in cuff])
    lines += ribbon_quads([tuple(P(0.005, -0.06)), tuple(P(0.008, 0.0)), tuple(P(0.005, 0.06))], 0.008 * s)
    pc = P(0.085, 0.0)
    fw = 0.042 * s                                    # finger width
    if kind in ("open", "flat", "relaxed"):
        fills.append(ellipse(pc.x, pc.y, 0.066 * s, 0.068 * s, 16, rot=a))
        if kind == "open":
            angs, length, gap = (-30, -3, 24), 0.1, 0.0
        elif kind == "flat":
            angs, length, gap = (0, 0, 0), 0.098, 0.038
        else:
            angs, length, gap = (-14, -2, 10), 0.075, 0.0
        for k, da in enumerate(angs):
            off = (k - 1) * gap
            d = Vector((math.cos(a + math.radians(da)), math.sin(a + math.radians(da))))
            base = pc + v * off * s + d * 0.03 * s + v * (k - 1) * 0.012 * s * (gap == 0)
            tip = base + d * length * s
            fills.append(capsule(tuple(base), tuple(tip), fw))
            if k < 2:
                if gap:   # gaps between the straight fingers
                    m0 = pc + v * (off + gap / 2) * s + u * 0.045 * s
                    lines += ribbon_quads([tuple(m0), tuple(m0 + u * (length * 0.85) * s)], 0.008 * s)
        if kind != "flat":
            for k in (0, 1):
                d0 = Vector((math.cos(a + math.radians((angs[k] + angs[k + 1]) / 2)), math.sin(a + math.radians((angs[k] + angs[k + 1]) / 2))))
                m0 = pc + v * ((k - 0.5) * 0.012) * s + d0 * 0.055 * s
                lines += ribbon_quads([tuple(m0), tuple(m0 - d0 * 0.03 * s)], 0.008 * s, taper=0.4)
        ta = a + ts * math.radians(70 if kind == "open" else (25 if kind == "flat" else 40))
        td = Vector((math.cos(ta), math.sin(ta)))
        tb = pc + v * ts * 0.04 * s
        fills.append(capsule(tuple(tb), tuple(tb + td * (0.075 if kind != "flat" else 0.06) * s), fw * 0.95))
        if facing == "back" and kind != "relaxed":   # the three stitches on the back of the hand
            for k in (-1, 0, 1):
                m0 = pc + v * k * 0.022 * s - u * 0.03 * s
                lines += ribbon_quads([tuple(m0), tuple(m0 + u * 0.045 * s)], 0.007 * s, taper=0.5)
    else:   # a fist, maybe with a finger or the thumb out
        fills.append(rounded_rect(-0.065, -0.07, 0.065, 0.07, 0.04, 3))
        fills[-1] = [tuple(pc + u * x * s + v * y * s) for x, y in fills[-1]]
        out = kind in ("point", "shh")
        for k in range(3):   # curled fingers: knuckle bumps along the front
            dv = (k - 1) * 0.04
            if out and k == 2 - (ts < 0) * 2:
                continue
            c = pc + u * 0.055 * s + v * dv * s
            fills.append(ellipse(c.x, c.y, 0.026 * s, 0.022 * s, 10, rot=a))
            if k < 2:
                m0 = pc + u * 0.03 * s + v * (dv + 0.02) * s
                lines += ribbon_quads([tuple(m0), tuple(m0 + u * 0.05 * s)], 0.008 * s, taper=0.5)
        if out:   # the index finger, out straight
            base = pc + v * (-ts) * 0.04 * s * -1 + u * 0.04 * s
            fills.append(capsule(tuple(base), tuple(base + u * 0.11 * s), fw))
        if kind == "thumb":
            base = pc + v * ts * 0.035 * s - u * 0.01 * s
            up = Vector((0, 1))
            fills.append(capsule(tuple(base), tuple(base + up * 0.1 * s), fw * 1.05))
            lines += ribbon_quads([tuple(base + up * 0.02 * s - v * ts * 0.0 * s + u * 0.03 * s),
                                   tuple(base + up * 0.02 * s + u * 0.075 * s)], 0.008 * s, taper=0.5)
        else:   # the thumb wrapped over the front of the fist
            base = pc + v * ts * 0.06 * s - u * 0.02 * s
            fills.append(capsule(tuple(base), tuple(base + u * 0.06 * s - v * ts * 0.03 * s), fw * 0.95))
    return fills, lines


def _drip_line(x0, y0, x1, drips, w):
    """The rim's edge across the body as one continuous line that runs down into each drip, round its bead and
    back up: [(x, length, width)]. Returns (points, [])."""
    pts = [(x0, y0)]
    for x, L, dw in sorted(drips):
        nw, rb = dw * 0.36, dw * 0.58               # neck half-width, bead radius
        cy = y0 - L + rb
        a0 = math.degrees(math.acos(nw / rb))
        pts += [(x - dw * 1.3, y0 - 0.003), (x - dw * 0.62, y0 - 0.012), (x - nw * 1.05, y0 - L * 0.35),
                (x - nw, cy + rb * 0.9)]
        for i in range(1, 12):                      # round the bead, through its bottom
            t = math.radians(180 - a0 + (180 + 2 * a0) * i / 12)   # from the neck's left round to its right
            pts.append((x + math.cos(t) * rb, cy + math.sin(t) * rb))
        pts += [(x + nw, cy + rb * 0.9), (x + nw * 1.05, y0 - L * 0.35), (x + dw * 0.62, y0 - 0.012),
                (x + dw * 1.3, y0 - 0.003)]
    pts.append((x1, y0))
    return pts, []


def figure(pose="wave", version="modern", hat=False, snuffed=False, sweat=None, defaced=None, head=False):
    """Mr. Wick in a pose. version 'modern' or 'v1' (the founding-era design). head=True: the sticker crop (head,
    flame and bow tie). defaced: None, 'eyes' (scratched out) or 'face' (scribbled over)."""
    P = POSES[pose]
    art = Art()
    v1 = version == "v1"
    sweat = P.get("sweat", False) if sweat is None else sweat
    if v1:
        H, R0, R1 = 1.22, 0.19, 0.185
        sway, tilt = 0.0, 0.0
    else:
        H, R0, R1 = 1.0, 0.3, 0.265
        sway, tilt = P["lean"]

    def cx(y):
        t = y / H
        return sway * math.sin(math.pi * t) + tilt * t * t

    def hw(y):
        t = y / H
        r = R0 + (R1 - R0) * t
        if not v1 and y < 0.07:
            r += 0.055 * (1 - y / 0.07) ** 2           # the foot melts out onto the floor
        return r

    def D(x, y):
        return (x + cx(y), y)

    def DP(poly):
        return [D(x, y) for x, y in poly]

    # ---- body outline (with the melted shoulder drooping over the right side, like a quiff) ----
    ys = [i * H / 24 for i in range(25)]
    right = [(hw(y), y) for y in ys[:17]] if not v1 else [(hw(y), y) for y in ys[:-3]]
    left = [(-hw(y), y) for y in reversed(ys[:-3])]
    top = H
    rr = 0.07 if not v1 else 0.04
    if v1:
        cap = [(R1, top - rr), (R1 - rr * 0.3, top - rr * 0.3), (R1 - rr, top), (0.0, top + 0.012), (-R1 + rr, top),
               (-R1 + rr * 0.3, top - rr * 0.3), (-R1, top - rr)]
    else:
        # The shoulder: the rim has sagged on the viewer's right and rolls over the side in a soft lobe.
        cap = bezier((hw(top - 0.3), top - 0.3), (R1 + 0.075, top - 0.21), (R1 + 0.07, top - 0.01), (R1 - 0.07, top + 0.008), 12)
        cap += bezier((R1 - 0.07, top + 0.008), (0.1, top + 0.035), (-0.12, top + 0.035), (-R1 + rr, top + 0.01), 10)[1:]
        cap += arc(-R1 + rr, top - rr + 0.01, rr, rr, 90, 180, 5)[1:]
    body = DP(right + cap + left)
    art.key(0, [body], 0.018)
    art.add(1, "paper", [body])
    art.marks["top"] = D(0.0, top)

    # ---- the flame (or the snuffed wick) on a curled wick ----
    tx, ty = D(0.0, top - 0.01)
    lean_top = math.atan(cx(H) - cx(H - 0.05)) if not v1 else 0.0
    wick = [(tx, ty), (tx + 0.004, ty + 0.035), (tx + 0.022, ty + 0.06), (tx + 0.03, ty + 0.085), (tx + 0.012, ty + 0.1),
            (tx - 0.004, ty + 0.088)]
    if v1:
        wick = [(tx, ty), (tx, ty + 0.07)]
    fb = Vector((tx + 0.01, ty + 0.06 if not hat else ty + 0.2))
    if not snuffed:
        if v1:   # the old flame: a plain symmetric teardrop
            fl = [(0.0, 0.0), (0.07, 0.03), (0.09, 0.09), (0.07, 0.17), (0.0, 0.32), (-0.07, 0.17), (-0.09, 0.09),
                  (-0.07, 0.03)]
            core = [(0.0, 0.03), (0.04, 0.06), (0.045, 0.1), (0.0, 0.2), (-0.045, 0.1), (-0.04, 0.06)]
        else:   # the modern flame: a fat teardrop whose tip curls over to the right
            fl = [(0.0, -0.005), (0.085, 0.02), (0.13, 0.08), (0.135, 0.16), (0.11, 0.24), (0.075, 0.3), (0.065, 0.36),
                  (0.085, 0.41), (0.12, 0.43), (0.095, 0.465), (0.04, 0.46), (0.005, 0.42), (-0.02, 0.36),
                  (-0.07, 0.29), (-0.115, 0.2), (-0.135, 0.12), (-0.115, 0.05), (-0.07, 0.01)]
            core = [(0.0, 0.03), (0.05, 0.05), (0.07, 0.1), (0.06, 0.16), (0.03, 0.22), (0.015, 0.27), (-0.01, 0.22),
                    (-0.05, 0.16), (-0.07, 0.1), (-0.05, 0.05)]
        flame = [(fb.x + x, fb.y + y) for x, y in fl]
        art.key(0, [flame], 0.018)
        art.add(1, "flame", [flame])
        art.add(2, "core", [[(fb.x + x, fb.y + y) for x, y in core]])
        art.marks["flame_tip"] = (fb.x + 0.06, fb.y + 0.47)
    else:   # a charred wick and a wisp of smoke
        art.marks["flame_tip"] = (tx, ty + 0.3)
    if not hat:
        art.add(3, "key", ribbon_quads(wick, 0.022 if not v1 else 0.016, taper=0.7))
        if snuffed:
            wisp = [(tx - 0.004 + math.sin(i * 0.9) * 0.025 + i * 0.004, ty + 0.11 + i * 0.03) for i in range(9)]
            art.add(1, "key", ribbon_quads(wisp, [0.012 - i * 0.0011 for i in range(9)], taper=0.5))
            wisp2 = [(tx + 0.04 + math.sin(i * 1.1 + 1) * 0.018, ty + 0.16 + i * 0.026) for i in range(6)]
            art.add(1, "key", ribbon_quads(wisp2, [0.008 - i * 0.001 for i in range(6)], taper=0.5))

    # ---- rim edge, crater and drips (the top seen a little from above) ----
    if not hat:
        if v1:
            art.add(3, "key", ring(DP(ellipse(0.0, top - 0.012, R1 - 0.03, 0.018, 16)), 0.01))
        else:
            art.add(3, "key", ribbon_quads(DP(arc(-0.015, top - 0.008, R1 - 0.06, 0.028, 180, 360, 12)), 0.012, taper=0.6))
    k_ = 1.6 if sweat else 1.0
    drips = [] if v1 else [(-0.232, 0.13 * k_, 0.05), (0.0, 0.055, 0.04), (0.22, 0.1 * k_, 0.046)]
    if drips:
        line, _ = _drip_line(-R1 + 0.012, top - 0.065, R1 - 0.03, drips, 0.012)
        art.add(3, "key", ribbon_quads(DP(line), 0.013, taper=0.4))
        art.marks["drips"] = [D(x, top - 0.065 - L) for x, L, _ in drips]

    # ---- face ----
    ey = 0.76 if not v1 else 0.98
    ex = 0.105 if not v1 else 0.075
    eyes = []
    eye_polys = []
    for k, sx in enumerate((-1, 1)):
        c = (sx * ex, ey)
        eyes.append(D(*c))
        if v1:   # painted eyes: white with tiny pupils
            eye_polys.append(ccw(DP(ellipse(c[0], c[1], 0.05, 0.06, 16))))
            art.add(3, "key", ring(DP(ellipse(c[0], c[1], 0.045, 0.055, 16)), 0.012))
            art.add(3, "key", [DP(ellipse(c[0] + 0.004, c[1] - 0.006, 0.009, 0.009, 8))])
            continue
        if P.get("wink") == k:
            art.add(3, "key", ribbon_quads(DP(arc(c[0], c[1] - 0.02, 0.05, 0.05, 20, 160, 8)), 0.02, taper=0.5))
            continue
        art.add(3, "key", [DP(ellipse(c[0], c[1], 0.058, 0.082, 18))])
        gx = -0.018 if P.get("eyes") != "side" else 0.006
        art.add(4, "hilite", [DP(ellipse(c[0] + gx, c[1] + 0.032, 0.02, 0.024, 10)),
                              DP(ellipse(c[0] + gx + 0.03, c[1] - 0.026, 0.01, 0.01, 8))])
    art.marks["eyes"] = eyes
    art.marks["eye_r"] = (0.058, 0.082) if not v1 else (0.045, 0.055)
    if not v1:   # eyebrows: little wax drips
        for k, sx in enumerate((-1, 1)):
            tilt_b, raise_ = P["brows"][k]
            c = Vector((sx * ex, ey + 0.115 + raise_))
            t = math.radians(tilt_b)
            d = Vector((math.cos(t), math.sin(t)))
            b0, b1 = c - d * 0.045, c + d * 0.045
            mid = (b0 + b1) / 2 + Vector((0, 0.012))
            art.add(3, "key", [ribbon_poly([tuple(b0), tuple(mid), tuple(b1)], [0.014, 0.03, 0.014], taper=0.8)])
            hang = b0.lerp(b1, 0.25 if sx < 0 else 0.75) + Vector((0, 0.002))   # a drip hangs from its outer half
            art.add(3, "key", [capsule(tuple(hang), (hang.x, hang.y - 0.03), 0.012),
                               ellipse(hang.x, hang.y - 0.032, 0.0095, 0.0105, 10)])
    # Cheeks: rosy halftone (modern), painted circles (v1).
    cy_ = 0.655 if not v1 else 0.9
    cheeks = [(sx * (0.175 if not v1 else 0.12), cy_) for sx in (-1, 1)]
    cheek_polys = []
    for c in cheeks:
        if v1:
            cheek_polys.append(DP(ellipse(c[0], c[1], 0.022, 0.022, 12)))
        else:
            cheek_polys.append(DP(ellipse(c[0], c[1], 0.058, 0.04, 14)))
    if v1:
        art.add(2, "cheek", cheek_polys)
    else:
        for poly in cheek_polys:
            xs, ys2 = [p[0] for p in poly], [p[1] for p in poly]
            art.add(2, "cheek", halftone(lambda x, y, r, poly=poly: inside(poly, (x, y)) and edge_dist(poly, (x, y)) > r,
                                         min(xs), min(ys2), max(xs), max(ys2), 0.018,
                                         lambda x, y: 0.0072))
    # Mouth.
    my = 0.635 if not v1 else 0.86
    mouth = P.get("mouth", "open") if not v1 else "stiff"
    mouth_poly = None
    if mouth == "open":
        w, d = 0.105, 0.095
        top_e = [(-w + 2 * w * i / 10, my) for i in range(11)]
        bot = [(w * math.cos(math.radians(180 + 180 * i / 14)) * -1, my - d * math.sin(math.radians(180 * i / 14)))
               for i in range(1, 14)]
        mouth_poly = DP(top_e + bot)
        art.add(3, "key", [mouth_poly])
        art.add(4, "tongue", [clip(ccw(DP(ellipse(0.012, my - d * 0.78, w * 0.55, d * 0.32, 14))), ccw(mouth_poly))])
        art.add(4, "hilite", [clip(ccw(DP([(-w * 0.75, my - 0.025), (w * 0.75, my - 0.025), (w * 0.75, my + 0.01),
                                            (-w * 0.75, my + 0.01)])), ccw(mouth_poly))])
        for sx in (-1, 1):   # dimples at the corners
            art.add(3, "key", ribbon_quads(DP([(sx * (w + 0.008), my - 0.012), (sx * (w + 0.022), my + 0.012)]), 0.012, taper=0.5))
    elif mouth == "grin":    # a nervous, toothy grin
        w, d = 0.115, 0.06
        mouth_poly = DP(rounded_rect(-w, my - d, w, my + 0.01, 0.025, 3))
        art.add(3, "key", [mouth_poly])
        art.add(4, "hilite", [clip(ccw(DP([(-w + 0.012, my - d + 0.012), (w - 0.012, my - d + 0.012), (w - 0.012, my - 0.002),
                                            (-w + 0.012, my - 0.002)])), ccw(mouth_poly))])
        teeth = []
        for k in range(1, 6):
            x = -w + 2 * w * k / 6
            teeth += ribbon_quads(DP([(x, my - d + 0.012), (x, my - 0.002)]), 0.007)
        art.add(5, "key", teeth)
        art.add(5, "key", ribbon_quads(DP([(-w + 0.012, my - d / 2 + 0.005), (w - 0.012, my - d / 2 + 0.005)]), 0.007))
    elif mouth == "small":
        art.add(3, "key", ribbon_quads(DP(arc(0.02, my + 0.03, 0.06, 0.04, 200, 340, 8)), 0.018, taper=0.5))
    else:   # v1: a stiff painted smile
        art.add(3, "key", ribbon_quads(DP([(-0.085, my + 0.012), (-0.075, my), (0.075, my), (0.085, my + 0.012)]), 0.01, taper=0.8))
    art.marks["mouth"] = D(0.0, my - 0.04)

    # ---- collar, bow tie, badge ----
    col_y = 0.5 if not v1 else 0.72
    tie_y = col_y - 0.035
    tw = 0.12 if not v1 else 0.07
    # The paper collar: a band round the neck (its front edge dips towards us) and two wing points flaring out
    # either side of the bow tie. Lines stop short of the tie, which sits on top.
    bw = hw(col_y)
    top_arc = arc(0.0, col_y + 0.065, bw, 0.035, 180, 360, 20)
    bot_arc = arc(0.0, col_y + 0.005, bw, 0.035, 180, 360, 20)
    for a_ in (top_arc, bot_arc):
        for sgn in (-1, 1):
            seg = [p for p in a_ if p[0] * sgn > tw + 0.012]
            if len(seg) > 1:
                art.add(3, "key", ribbon_quads(DP(seg), 0.011, taper=0.6))
    collar = []
    for sx in (-1, 1):
        collar.append(DP([(sx * (tw + 0.012), col_y + 0.012), (sx * (tw + 0.09), col_y + 0.022),
                          (sx * (tw + 0.035), col_y - 0.075)]))
    art.add(3, "key", [q for c in collar for q in ring(ccw(c), 0.011)])
    wings = []
    for sx in (-1, 1):
        wings.append(DP([(sx * 0.015, tie_y - 0.012), (sx * tw * 0.85, tie_y - 0.05), (sx * tw, tie_y - 0.03),
                         (sx * tw, tie_y + 0.03), (sx * tw * 0.85, tie_y + 0.05), (sx * 0.015, tie_y + 0.012)]))
    knot = DP(rounded_rect(-0.024, tie_y - 0.028, 0.024, tie_y + 0.028, 0.01, 2))
    art.add(2, "tie", wings + [knot])
    art.add(4, "hilite", [q for sx in (-1, 1) for q in ribbon_quads(DP([(sx * 0.04, tie_y + 0.012), (sx * tw * 0.7, tie_y + 0.028)]), 0.007, taper=0.5)])
    badge = None
    if not v1 and not head and not P.get("board"):
        badge = DP(rounded_rect(0.08, 0.29, 0.22, 0.365, 0.015, 2))
        art.add(2, "badge", [badge])
        art.add(4, "hilite", [ellipse(*D(0.1, 0.327), 0.011, 0.011, 5)] +
                ribbon_quads(DP([(0.12, 0.338), (0.205, 0.338)]), 0.009) + ribbon_quads(DP([(0.12, 0.315), (0.19, 0.315)]), 0.007))
    excl = [ccw(w_) for w_ in wings] + [ccw(knot)] + [ccw(c) for c in cheek_polys] + eye_polys
    if badge:
        excl.append(ccw(badge))
    band_poly = DP(bot_arc + list(reversed(top_arc)))

    # ---- arms and gloves ----
    fronts = []
    if not head:
        for arm in P["arms"]:
            side = arm["side"]
            sy = 0.44 if not v1 else 0.64
            sh = Vector(D(side * (hw(sy) - 0.035), sy))
            path = [tuple(sh + Vector(p) * (0.85 if v1 else 1.0)) for p in arm["path"]]
            wrist = Vector(path[-1])
            d = (wrist - Vector(path[-2])).normalized()
            hand = arm["hand"]
            ang = arm["angle"]
            if v1:
                hand = {"open": "flat", "thumb": "fist", "grip": "fist", "shh": "point"}.get(hand, hand)
            fills, lines = _glove(hand, tuple(wrist), ang, side, arm.get("facing", "back"), s=0.85 if v1 else 1.0)
            aw = (0.07, 0.06) if not v1 else (0.04, 0.036)
            arm_poly = ribbon_poly(path, [aw[0]] + [aw[1]] * (len(path) - 1), taper=1.0)
            if arm["front"]:
                fl = 6 if P.get("board") else 3     # over the clipboard: three layers higher
                art.key(fl, [arm_poly] + fills, 0.016)
                art.add(fl + 1, "paper", [arm_poly] + fills)
                art.add(fl + 2, "key", lines)
                fronts += [arm_poly] + fills
            else:
                art.key(0, [arm_poly], 0.016)
                art.add(1, "paper", [arm_poly])
                art.key(0, fills, 0.016)
                art.add(1, "paper", fills)
                art.add(3, "key", lines)
    if P.get("board") and not head:     # the quota clipboard, held against the chest (layers 3-6)
        bc = Vector(D(0.07, 0.24))
        board = [tuple(bc + Vector(p)) for p in rounded_rect(-0.13, -0.17, 0.13, 0.17, 0.02, 2)]
        sheet = [tuple(bc + Vector(p)) for p in [(-0.11, -0.15), (0.11, -0.15), (0.11, 0.13), (-0.11, 0.13)]]
        clipp = [tuple(bc + Vector(p)) for p in rounded_rect(-0.05, 0.13, 0.05, 0.19, 0.012, 2)]
        art.key(3, [board, clipp], 0.016)
        art.add(4, "board", [board])
        art.add(5, "sheet", [sheet])
        rows = []
        for k in range(5):
            y = 0.085 - k * 0.048
            rows += ribbon_quads([tuple(bc + Vector((-0.085, y))), tuple(bc + Vector((0.045 - (k % 2) * 0.04, y)))], 0.012)
        art.add(6, "key", [clipp] + rows)
        art.add(6, "flame", ribbon_quads([tuple(bc + Vector((0.06, -0.1))), tuple(bc + Vector((0.072, -0.118))),
                                           tuple(bc + Vector((0.098, -0.07)))], 0.014))   # a tick, in red
        fronts += [board]
    art.marks["fronts"] = fronts

    # ---- the hard hat (safety posters) ----
    if hat:
        hc = Vector(D(0.0, top + 0.01))
        brim = [tuple(hc + Vector((x, y))) for x, y in rounded_rect(-0.34, -0.03, 0.34, 0.025, 0.02, 2)]
        dome = [tuple(hc + Vector((math.cos(math.radians(t)) * 0.25, 0.0 + math.sin(math.radians(t)) * 0.2)))
                for t in range(0, 181, 12)]
        dome = [tuple(hc + Vector((0.25, 0.0)))] + dome[1:-1] + [tuple(hc + Vector((-0.25, 0.0)))]
        hole = ellipse(hc.x + 0.01, hc.y + 0.19, 0.045, 0.014, 10)
        art.add(2, "hat", [ccw(dome), ccw(brim)])
        art.add(3, "key", ring(ccw(dome), 0.014) + ring(ccw(brim), 0.014) + [hole] +
                ribbon_quads([tuple(hc + Vector((0.0, 0.03))), tuple(hc + Vector((0.0, 0.17)))], 0.035) )
        art.add(4, "hilite", ribbon_quads([tuple(hc + Vector((-0.17, 0.06))), tuple(hc + Vector((-0.13, 0.13)))], 0.018, taper=0.5))
        fronts.append(ccw(dome))
        fronts.append(ccw(brim))

    # ---- sweat: drops flicking off the head ----
    if sweat and not v1:
        for x, y, r, rot in ((-0.33, 0.95, 0.03, 0.5), (0.36, 0.86, 0.026, -0.6), (-0.4, 0.8, 0.02, 0.8)):
            drop = [(x + math.sin(rot) * r * 1.8, y + math.cos(rot) * r * 1.8)] + \
                   [(x + math.cos(t) * r, y + math.sin(t) * r) for t in (math.radians(a) for a in range(200, 341, 20))]
            drop = ccw(drop) if False else ccw([(x, y + r * 2.0)] + ellipse(x, y, r, r, 12)[7:] + ellipse(x, y, r, r, 12)[:6])
            art.key(0, [drop], 0.012)
            art.add(1, "paper", [drop])

    # ---- halftone: the cream of the wax (light dots), heavier towards the shaded side and under the rim ----
    if not v1 or True:
        bx = [p[0] for p in body]
        by = [p[1] for p in body]
        avoid = excl + [ccw(band_poly)] + [ccw(c) for c in collar]

        def keep(x, y, r):
            if not inside(body, (x, y)) or edge_dist(body, (x, y)) < r + 0.006:
                return False
            for e in avoid:
                if inside(e, (x, y)) or edge_dist(e, (x, y)) < r + 0.006:
                    return False
            return True

        def rad(x, y):
            u = (x - cx(y)) / max(0.05, hw(y))
            k = 0.0028 + 0.0075 * max(0.0, u + 0.2) ** 1.6
            if y < 0.12:
                k += 0.004 * (1 - y / 0.12)
            return min(k, 0.0105)
        art.add(2, "shade", halftone(keep, min(bx), min(by), max(bx), max(by), 0.028, rad, sides=6))

    if head:   # sticker crop: everything above the collar line
        cut = col_y - 0.07
        kept = []
        for l, r, poly in art.items:
            if all(p[1] < cut for p in poly):
                continue
            if any(p[1] < cut for p in poly):
                poly = clip(poly, [(-9, cut), (9, cut), (9, 9), (-9, 9)])
                if len(poly) < 3:
                    continue
            kept.append((l, r, poly))
        art.items = kept

    # ---- defaced ----
    art.marks["defaced"] = defaced
    return art
