"""
The Due Diligence, round 2 of the company style: a company cargo HAULER (dropship), not a building. RENDERS ONLY.

  blender -b -P tools/blender/company/ship_hauler.py -- [noao] [only=exterior,interior] [norender]

Axes: Blender x right, y forward (the nose; Unity +z), z up. Origin = the Ship root on the landing pad (ground z = 0).
The hull is a lofted superellipse (rounded-square sections) from the tail (y -9.0) to the nose tip (y 11.25): a flat belly
0.75 m off the ground on four landing legs, a cream upper hull and a warm-grey lower hull split by a brass rail with the
three company bands along it, a multi-pane brass-framed canopy over the nose (the bridge), stub wings carrying the two
VTOL nacelles (EnginePod_L / EnginePod_R: origin = pod root, nacelle axis 1.55 m above it along y, nozzle at -y, turned
-90 degrees about x round that axis by ShipCinematic for the descent), two fixed main engines either side of the tail, a
dorsal fin with the beacon, radiators, a dish and a nose probe. The rear is a big cargo RAMP (its own model, origin = the
hinge) that lowers to the ground; the crew walks up it into the hold.

Interior (floor top at z = 1.2; walls ~3.06 m, ceiling 3.46 m above the floor; every doorway >= 2.6 m wide):
  cargo hold   y -8.75 .. -2.7   x +-5.0   ramp opening x +-2.0 (3.06 m tall)
  main cabin   y -2.5  ..  4.4   x +-5.0   aft doorway x +-1.5, forward doorway x +-1.3 (2.86 m tall)
  bridge       y  4.6  ..  9.4   x +-4.8 tapering to +-2.6, under the canopy from y 6.4
Interior models are built "on the ground" (floor top 0.04, as the station models already are) and lifted by FL = 1.16.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import company as co  # noqa: E402
import ship_company as sc  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

hp, Asset, mw = co.hp, co.Asset, co.mw
span, box, disc_on, plate, dial, lamp_dot = sc.span, sc.box, sc.disc_on, sc.plate, sc.dial, sc.lamp_dot
AO = co.AO
ARGS = co.ARGS
FL = 1.16            # floor lift (floor top 0.04 -> 1.2)
FLOOR = FL + 0.04
N = 4.0              # superellipse exponent (rounded-square hull sections)
SPLIT = 0.42         # where the upper hull (and the canopy) meets the lower hull, as a fraction of the section height
CANOPY_Y = [6.4, 7.3, 8.2, 9.0, 9.8, 10.5]

# Hull sections: y, half-width, belly z, top z (linear between them: the facets are the house style).
PROFILE = [(-9.0, 5.75, 0.95, 4.85), (-8.4, 6.1, 0.8, 5.1), (-6.0, 6.25, 0.75, 5.2), (3.0, 6.25, 0.75, 5.2),
           (5.0, 6.0, 0.77, 5.05), (7.0, 5.2, 0.82, 4.65), (8.6, 4.2, 0.9, 4.15), (9.8, 3.0, 1.05, 3.5),
           (10.0, 2.8, 1.08, 3.38), (10.6, 1.8, 1.3, 2.85), (11.0, 0.8, 1.55, 2.35), (11.25, 0.12, 1.85, 2.0)]


def prof(y):
    if y <= PROFILE[0][0]:
        return PROFILE[0][1:]
    for (y0, *v0), (y1, *v1) in zip(PROFILE, PROFILE[1:]):
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0)
            return tuple(p + (q - p) * t for p, q in zip(v0, v1))
    return PROFILE[-1][1:]


def sgnpow(v, e):
    return math.copysign(abs(v) ** e, v)


def ring_pt(y, t):
    a, zb, zt = prof(y)
    c, b = (zb + zt) / 2, (zt - zb) / 2
    return Vector((a * sgnpow(math.cos(t), 2 / N), y, c + b * sgnpow(math.sin(t), 2 / N)))


def ring_normal(y, t):
    a, zb, zt = prof(y)
    c, b = (zb + zt) / 2, (zt - zb) / 2
    p = ring_pt(y, t)
    gx = sgnpow(p.x, N - 1) / a ** N
    gz = sgnpow(p.z - c, N - 1) / b ** N
    return Vector((gx, 0, gz)).normalized()


T_R = math.asin(sgnpow(2 * SPLIT - 1, N / 2))     # right split angle (just under the equator)
T_L = math.pi - T_R


def low_ts(n=18):
    return [T_L + (2 * math.pi + T_R - T_L) * i / n for i in range(n + 1)]


def up_ts(n=10):
    return [T_R + (T_L - T_R) * i / n for i in range(n + 1)]


def zs(y):
    a, zb, zt = prof(y)
    return zb + SPLIT * (zt - zb)


def hull_x(y, z):
    a, zb, zt = prof(y)
    c, b = (zb + zt) / 2, (zt - zb) / 2
    u = min(1.0, abs(z - c) / b)
    return a * (1 - u ** N) ** (1 / N)


def side_normal(y, z):
    a, zb, zt = prof(y)
    c, b = (zb + zt) / 2, (zt - zb) / 2
    x = hull_x(y, z)
    return Vector((x ** (N - 1) / a ** N, 0, sgnpow(z - c, N - 1) / b ** N)).normalized()


def surface(a, rings, colour, loop=False, smooth=False, glow=False, edge=None):
    """Quads between consecutive rings (lists of points, same count). Open (no caps)."""
    bm = bmesh.new()
    vs = [[bm.verts.new(Vector(p)) for p in r] for r in rings]
    n = len(rings[0])
    for k in range(len(vs) - 1):
        for i in range(n if loop else n - 1):
            j = (i + 1) % n
            try:
                bm.faces.new((vs[k][i], vs[k][j], vs[k + 1][j], vs[k + 1][i]))
            except ValueError:
                pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    return a._finish(bm, Matrix.Identity(4), colour, edge, 0, 1, 0.0, smooth, glow, 40, 0)


def frange(a0, a1, step):
    out, v = [], a0
    while v < a1 - 1e-6:
        out.append(round(v, 4))
        v += step
    return out + [a1]


HULL_Y = sorted(set([-9.0, -8.7, -8.4] + frange(-7.6, 6.4, 0.8) + [3.0, 5.0] + CANOPY_Y))


# =================================================================================================================
# Exterior
# =================================================================================================================

def hull():
    a = Asset("hl_hull", 701)
    lt, ut = low_ts(), up_ts()
    # Lower hull (tail to the nose ring), upper hull (tail to the canopy), the nose cap.
    low = surface(a, [[ring_pt(y, t) for t in lt] for y in HULL_Y], "Concrete")
    mw.recolour(low, "ConcreteDark", lambda c, n: c.z < prof(c.y)[1] + 0.55)
    surface(a, [[ring_pt(y, t) for t in ut] for y in HULL_Y if y <= CANOPY_Y[0] + 1e-6], "CreamLight")
    full = lt[:-1] + ut[:-1]
    nose_y = [10.5, 10.75, 10.95, 11.1, 11.25]
    nose = surface(a, [[ring_pt(y, t) for t in full] for y in nose_y], "CreamLight", loop=True)
    mw.recolour(nose, "Concrete", lambda c, n: c.z < zs(min(c.y, 10.5)) + 0.02)      # the grey chin continues the lower hull
    mw.recolour(nose, "ConcreteDark", lambda c, n: c.z < prof(c.y)[1] + 0.3)
    a.cyl(0.07, 0.75, (0, 11.2, 1.93), (-90, 0, 0), colour="Brass", sides=8, bevel=0.0)                 # nose probe
    a.lathe([(0.0, -0.1), (0.09, -0.06), (0.1, 0.0), (0.07, 0.07), (0.0, 0.1)], (0, 12.0, 1.93), colour="BrassLight", sides=10)
    # Brass rail along the split (the canopy sill), the three company bands below it, belly ribs, roof ribs.
    def strip(z_of, h0, h1, colour, y0=-9.0, y1=10.0, off=0.02):
        ys = [y for y in frange(y0, y1, 0.4)]
        for side in (1, -1):
            rows = []
            for y in ys:
                z0, z1 = z_of(y) + h0, z_of(y) + h1
                p0 = Vector((side * hull_x(y, z0), y, z0)) + side_normal(y, z0) * off * Vector((side, 1, 1))
                p1 = Vector((side * hull_x(y, z1), y, z1)) + side_normal(y, z1) * off * Vector((side, 1, 1))
                rows.append([p0, p1])
            surface(a, rows, colour)
    strip(zs, -0.05, 0.05, "Brass", off=0.035)
    for h0, h1, c in ((-0.62, -0.42, "Mustard"), (-0.38, -0.22, "BurntOrange"), (-0.18, -0.1, "RustRed")):
        strip(zs, h0, h1, c, y1=10.45)
    for y in frange(-8.4, 9.0, 1.6):
        for ts, keep in ((lt, lambda p, y=y: p.z < zs(y) - 0.7), (ut, lambda p: p.z > 4.6)):
            run = [t for t in ts if keep(ring_pt(y, t))]
            if len(run) < 2 or (ts is ut and y > CANOPY_Y[0] - 0.2):
                continue
            r0 = [ring_pt(y, t) + ring_normal(y, t) * 0.03 for t in run]
            r1 = [ring_pt(y + 0.14, t) + ring_normal(y + 0.14, t) * 0.03 for t in run]
            surface(a, [r0, r1], "CreamShade" if ts is ut else "ConcreteLight")
    # Rear cap: two halves round the ramp opening (x +-2.0, z 1.2 .. 4.26).
    yb = -9.0
    a_, zb_, zt_ = prof(yb)
    half = [ring_pt(yb, -math.pi / 2 + math.pi * i / 24) for i in range(25)]
    right = [Vector((0, yb, zb_))] + half[1:-1] + [Vector((0, yb, zt_)), Vector((0, yb, FLOOR + 3.06)),
                                                  Vector((2.0, yb, FLOOR + 3.06)), Vector((2.0, yb, FLOOR)), Vector((0.0, yb, FLOOR))]
    right = [p for i, p in enumerate(right) if i == 0 or (p - right[i - 1]).length > 1e-4]
    mw.slab(a, [tuple(p) for p in right], 0.2, "Concrete")
    mw.slab(a, [(-p.x, p.y, p.z) for p in reversed(right)], 0.2, "Concrete")
    # The rear face in livery: cream above the split, the brass rail and the three bands below it (no blank face).
    zsb = zs(yb)
    O, R, U = (0, yb - 0.1, 0), (1, 0, 0), (0, 0, 1)
    up_r = [ring_pt(yb, t) for t in up_ts(16)]
    poly = [(2.12, zsb)] + [(p.x - 0.03, p.z - 0.02) for p in up_r if p.x >= -1e-6] + [(0.0, FLOOR + 3.14), (2.12, FLOOR + 3.14)]
    poly = [q for i, q in enumerate(poly) if i == 0 or abs(q[0] - poly[i - 1][0]) + abs(q[1] - poly[i - 1][1]) > 1e-4]
    co.flat(a, [poly, [(-x, z) for x, z in reversed(poly)]], O, R, U, co.mw.LAYER, "CreamLight")
    bands = []
    for h0, h1, c in ((-0.05, 0.05, "Brass"), (-0.62, -0.42, "Mustard"), (-0.38, -0.22, "BurntOrange"), (-0.18, -0.1, "RustRed")):
        z0, z1 = zsb + h0, zsb + h1
        xo0, xo1 = hull_x(yb, z0) - 0.03, hull_x(yb, z1) - 0.03
        q = [(2.12, z0), (xo0, z0), (xo1, z1), (2.12, z1)]
        co.flat(a, [q, [(-x, z) for x, z in reversed(q)]], O, R, U, co.mw.LAYER * 2, c)
    for sx in (-1, 1):   # brass trim round the opening
        span(a, sx * 2.0 - 0.06, sx * 2.0 + 0.06, -9.16, -9.08, FLOOR, FLOOR + 3.1, "Brass", bevel=0.01)
    span(a, -2.06, 2.06, -9.16, -9.08, FLOOR + 3.04, FLOOR + 3.12, "Brass", bevel=0.01)
    # Main engines either side of the tail: brass collars, dark bells, a dull glowing throat.
    for sx in (-1, 1):
        c = (sx * 4.05, -9.1, 3.25)
        a.cyl(0.85, 0.3, c, (90, 0, 0), colour="BrassDark", sides=16, bevel=0.0, origin='bottom')
        a.lathe([(0.42, 0.0), (0.5, 0.3), (0.66, 0.7), (0.82, 1.05), (0.74, 1.08), (0.6, 0.72), (0.44, 0.34), (0.36, 0.0)],
                (c[0], c[1] - 0.3, c[2]), (90, 0, 0), colour="Bakelite", sides=16, smooth=True)
        a.cyl(0.36, 0.04, (c[0], c[1] - 0.45, c[2]), (90, 0, 0), colour="#5A2410", glow=True, sides=16, bevel=0.0, origin='center')
        for k, col in enumerate(("Mustard", "BurntOrange", "RustRed")):
            a.cyl(0.88, 0.06, (c[0], c[1] + 0.02 - 0.07 * k, c[2]), (90, 0, 0), colour=col, sides=16, bevel=0.0, origin='center') if False else None
    # Stub wings carrying the nacelles (cream, a mustard leading edge, brass trunnion plates at the tips).
    for sx in (-1, 1):
        plan = [(6.0, -7.6), (7.65, -6.3), (7.65, -3.9), (6.0, -2.6)]
        pts = [(sx * x, y) for x, y in plan]
        if sx < 0:
            pts = list(reversed(pts))
        a.prism(pts, 0.34, (0, 0, 2.95), colour="CreamLight", bevel=0.05)
        lead = [(6.0, -2.6), (7.65, -3.9), (7.65, -3.65), (6.0, -2.32)]
        pts = [(sx * x, y) for x, y in lead]
        if sx < 0:
            pts = list(reversed(pts))
        a.prism(pts, 0.3, (0, 0, 2.95), colour="Mustard", bevel=0.03)
        disc_on(a, (sx * 7.65, -5.0, 2.95), (sx, 0, 0), 0.42, 0.06, "BrassDark", sides=16)
        a.lathe([(0.0, 0.0), (0.09, 0.0), (0.09, 0.08), (0.0, 0.14)], (sx * 7.7, -3.55, 2.95), (-90, 0, 0),
                colour="GreenLamp" if sx > 0 else "RedLamp", glow=True, sides=10)
    # Dorsal fin (burnt orange, a mustard leading edge) with the beacon; radiators; a dish; antennas.
    a.prism([(-9.3, 0.0), (-4.6, 0.0), (-7.6, 1.9), (-9.1, 2.0)], 0.3, (0, 0, 4.95), (90, 0, 90), colour="BurntOrange", bevel=0.05)
    a.prism([(-4.75, 0.0), (-4.55, 0.0), (-7.5, 1.95), (-7.75, 1.95)], 0.34, (0, 0, 4.95), (90, 0, 90), colour="Mustard", bevel=0.02)
    a.cyl(0.22, 0.14, (0, -8.6, 6.93), colour="Brass", sides=12, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.18, 0.0), (0.19, 0.16), (0.12, 0.3), (0.0, 0.34)], (0, -8.6, 7.07), colour="AmberGlow", glow=True, sides=12)
    for sx in (-1, 1):
        x0 = sx * 2.9
        span(a, x0 - 0.75, x0 + 0.75, -5.0, -1.2, 5.05, 5.2, "ConcreteDark", bevel=0.02)
        for k in range(7):
            x = x0 - 0.6 + k * 0.2
            span(a, x - 0.02, x + 0.02, -4.9, -1.3, 5.2, 5.58, "BrassDark", bevel=0.0)
    a.cyl(0.06, 1.1, (2.2, 2.4, 5.15), colour="BrassDark", sides=8, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.3, 0.06), (0.62, 0.22), (0.68, 0.28)], (2.2, 2.4, 6.3), (-50, 0, 30), colour="CreamLight", sides=16)
    a.beam((2.2, 2.4, 6.3), (2.2, 2.0, 6.75), 0.035, colour="Brass", kind='pipe', sides=6)
    for x, h in ((-1.6, 1.6), (-2.0, 1.1)):
        a.beam((x, 3.6, 5.15), (x, 3.3, 5.15 + h), 0.035, colour="BrassDark", kind='pipe', sides=6)
        a.lathe([(0.0, 0.0), (0.05, 0.0), (0.05, 0.05), (0.0, 0.08)], (x, 3.3, 5.15 + h), colour="RedLamp", glow=True, sides=8)
    # Landing lights under the nose, amber running lights along the lower hull.
    for sx in (-1, 1):
        n = side_normal(9.6, 1.6)
        disc_on(a, (sx * (hull_x(9.6, 1.6) + 0.01), 9.6, 1.6), (sx * n.x, 0.3, n.z), 0.16, 0.04, "LampWarm", sides=12, glow=True)
        for y in (-7.0, -3.0, 1.0, 5.0):
            z = 1.45
            n = side_normal(y, z)
            p = Vector((sx * (hull_x(y, z) + 0.02), y, z))
            box(a, (0.04, 0.5, 0.08), tuple(p), "AmberGlow", bevel=0.0, glow=True)
    # Landing gear: belly bay, brass oleo strut, knee brace, round pad.
    for gx, gy in ((2.6, 7.2), (-2.6, 7.2), (4.6, -6.6), (-4.6, -6.6)):
        zb = prof(gy)[1]
        sx = 1 if gx > 0 else -1
        span(a, gx - 0.45, gx + 0.45, gy - 0.65, gy + 0.65, zb - 0.12, zb + 0.25, "ConcreteDark", bevel=0.04)
        foot = Vector((gx + sx * 0.35, gy, 0.14))
        top = Vector((gx, gy, zb - 0.05))
        a.beam(top, top.lerp(foot, 0.45), 0.26, colour="ConcreteDeep", kind='pipe', sides=10)
        a.beam(top.lerp(foot, 0.4), foot, 0.15, colour="BrassLight", kind='pipe', sides=10)
        a.beam(Vector((gx, gy - 0.6, zb - 0.05)), top.lerp(foot, 0.6), 0.09, colour="Brass", kind='pipe', sides=8)
        a.cyl(0.52, 0.1, (foot.x, foot.y, 0.0), colour="ConcreteDeep", sides=14, bevel=0.0)
        a.cyl(0.4, 0.05, (foot.x, foot.y, 0.1), colour="Brass", sides=14, bevel=0.0)
        a.cyl(0.24, 0.12, (foot.x, foot.y, 0.1), colour="Mustard", sides=10, bevel=0.0)
    livery(a)
    return a.build(ao=AO, ao_distance=1.2, ao_strength=0.55)


def side_plane(side, y0, y1, z0, z1, lift=0.05):
    """A plane tangent-ish to the hull side over y0..y1, z0..z1 (tilted with the hull). Returns origin, right, up and the box
    (in plane coordinates) for that region."""
    ys = [y0 + (y1 - y0) * k / 6 for k in range(7)]
    x0 = max(hull_x(y, z0) for y in ys) + lift
    x1 = max(hull_x(y, z1) for y in ys) + lift
    # The hull bulges between z0 and z1 (convex sections): push the whole plane out by the worst bulge.
    bulge = max(max(hull_x(y, z0 + (z1 - z0) * k / 8) for y in ys) + lift - (x0 + (x1 - x0) * k / 8) for k in range(9))
    x0, x1 = x0 + max(0.0, bulge), x1 + max(0.0, bulge)
    up = Vector((side * (x1 - x0), 0, z1 - z0))
    L = up.length
    up.normalize()
    O = Vector((side * x0, 0, z0))
    if side > 0:
        return O, Vector((0, 1, 0)), up, (y0, 0.0, y1, L)
    return O, Vector((0, -1, 0)), up, (-y1, 0.0, -y0, L)


def livery(a):
    for side in (1, -1):
        O, R, U, b = side_plane(side, -2.6, 4.0, 3.55, 4.45)
        co.letters(a, ["DUE DILIGENCE"], b, tuple(O), tuple(R), tuple(U), "BurntOrange", lift=0.0, label="name")
        O, R, U, b = side_plane(side, -2.6, 1.4, 3.22, 3.44)
        co.letters(a, ["T&S CONTRACT VESSEL 7"], b, tuple(O), tuple(R), tuple(U), "WalnutDark", lift=0.0,
                   align='LEFT' if side > 0 else 'RIGHT', label="vessel")
        O, R, U, b = side_plane(side, 4.35, 5.55, 3.3, 4.65)
        cx = (b[0] + b[2]) / 2
        sc.brand_mark(a, tuple(O), tuple(R), tuple(U), cx, 0.55, 0.46, lift0=0.0)
        # Mr. Wick on the dorsal fin (both faces), small: a livery decal, not a billboard.
        O, R = Vector((side * 0.155, 0, 0)), Vector((0, 1, 0)) if side > 0 else Vector((0, -1, 0))
        x0 = -8.95 if side > 0 else 7.75
        sc.mr_wick_mural(a, tuple(O), tuple(R), (0, 0, 1), x0, 5.15, 1.25)


def pod(name):
    """VTOL nacelle (origin = the pod root; axis 1.55 above it along y; nozzle at -y). Cream torpedo, the three bands,
    a brass intake with a teal cone, two small fins, trunnion hubs on the swivel axis."""
    a = Asset(name, 702)
    h = 1.55
    prof_ = [(0.0, -1.8), (0.72, -1.8), (0.92, -1.62), (1.03, -1.25), (1.06, -0.6), (1.06, 0.7), (1.0, 1.2), (0.86, 1.55), (0.74, 1.75), (0.0, 1.75)]
    a.lathe(prof_, (0, 0, h), (90, 0, 0), colour="CreamLight", sides=18)
    for y, w, c in ((0.5, 0.16, "Mustard"), (0.28, 0.16, "BurntOrange"), (0.07, 0.12, "RustRed")):
        a.cyl(1.08, w, (0, y, h), (90, 0, 0), colour=c, sides=18, bevel=0.0, origin='center')
    a.lathe([(0.78, 0.0), (0.9, 0.05), (0.88, 0.28), (0.72, 0.3), (0.72, 0.04)], (0, -1.78, h), (90, 0, 0), colour="Teal", sides=18)
    a.cyl(0.66, 0.04, (0, -1.98, h), (90, 0, 0), colour="#7A3010", glow=True, sides=18, bevel=0.0, origin='center')
    a.cyl(0.8, 0.1, (0, 1.78, h), (90, 0, 0), colour="Brass", sides=18, bevel=0.0, origin='center')
    a.cyl(0.66, 0.05, (0, 1.85, h), (90, 0, 0), colour="Bakelite", sides=18, bevel=0.0, origin='center')
    a.lathe([(0.0, 0.0), (0.26, 0.0), (0.16, 0.22), (0.0, 0.3)], (0, 1.86, h), (-90, 0, 0), colour="Teal", sides=12)
    for sz in (1, -1):   # small fins top and bottom at the tail
        a.prism([(-1.7, 0.0), (-0.6, 0.0), (-1.2, 0.5), (-1.65, 0.55)], 0.08, (0, 0, h + sz * 1.0), (90 if sz > 0 else -90, 0, 90),
                colour="Mustard", bevel=0.02)
    for sx in (-1, 1):
        a.cyl(0.32, 0.14, (sx * 1.1, 0, h), (0, 90, 0), colour="Brass", sides=14, bevel=0.0, origin='center')
    return a.build(ao=AO, ao_distance=0.6)


def ramp():
    """The cargo ramp: origin = the hinge (x axis); built CLOSED (pointing up, local +z, 3.5 m); its walking face is +y
    (inside), the outer face -y carries the bands and the mark. Lowered = rotate 110 degrees about x (20 degree slope)."""
    a = Asset("hl_ramp", 703)
    span(a, -2.1, 2.1, -0.18, 0.0, 0.0, 3.5, "ConcreteDark", bevel=0.03)
    for k in range(11):   # treads on the walking face
        z = 0.2 + k * 0.3
        span(a, -1.85, 1.85, 0.0, 0.022, z, z + 0.07, "BrassDark", bevel=0.006)
    for sx in (-1, 1):
        span(a, sx * 1.95 - 0.1, sx * 1.95 + 0.1, 0.0, 0.03, 0.0, 3.5, "Mustard", bevel=0.008)
    span(a, -2.1, 2.1, -0.18, 0.02, 3.42, 3.5, "Brass", bevel=0.01)              # toe plate
    O, R, U = (0, -0.18, 0), (1, 0, 0), (0, 0, 1)
    for z0, z1, c in ((2.55, 2.75, "Mustard"), (2.79, 2.95, "BurntOrange"), (2.99, 3.07, "RustRed")):
        co.flat(a, [[(-2.08, z0), (2.08, z0), (2.08, z1), (-2.08, z1)]], O, R, U, co.mw.LAYER * 2, c)
    sc.brand_mark(a, O, R, U, 0.0, 1.5, 0.62, lift0=co.mw.LAYER * 2)
    co.letters(a, ["CREW 7"], (-0.9, 0.35, 0.9, 0.62), O, R, U, "Cream", lift=co.mw.LAYER * 4, label="crew7")
    return a.build(ao=AO, ao_distance=0.4)


RAMP_HINGE = (0.0, -9.15, FLOOR)
RAMP_DOWN = 110.0


# =================================================================================================================
# Canopy (frames: part of the bridge frame asset; glass: its own model so it can be hidden to look out)
# =================================================================================================================

def canopy_glass():
    a = Asset("hl_glass", 704)
    ut = up_ts()
    rows = [[ring_pt(y, t) for t in ut] for y in CANOPY_Y]
    for k in range(len(rows) - 1):
        for i in range(len(ut) - 1):
            q = [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]]
            ctr = sum(q, Vector()) / 4
            q = [ctr + (p - ctr) * 0.96 for p in q]
            glint = (k + i) % 4 == 1 and 2 < i < 8
            surface(a, [[q[0], q[1]], [q[3], q[2]]], "GlassGlint" if glint else "Glass")
    return a.build(ao=False)


def bridge_frame():
    """World-space bridge pieces: canopy frames, the header at y 6.4, the window sills, the nose bulkhead."""
    a = Asset("hl_bridge_frame", 705)
    ut = up_ts()
    rows = [[ring_pt(y, t) for t in ut] for y in CANOPY_Y]
    for r in rows:
        for i in range(len(r) - 1):
            a.beam(r[i], r[i + 1], 0.09, colour="Brass", kind='box', bevel=0.0)
    for i in range(len(ut)):
        for k in range(len(rows) - 1):
            a.beam(rows[k][i], rows[k + 1][i], 0.075 if 0 < i < len(ut) - 1 else 0.1, colour="Brass", kind='box', bevel=0.0)
    # Header (y 6.4): the frame between the bridge's rear room (walls to 4.46, ceiling) and the canopy.
    y = CANOPY_Y[0]
    a_, zb_, zt_ = prof(y)
    xw = bridge_half(y)
    top = FL + 3.38
    arc = [ring_pt(y, math.pi / 2 - (math.pi / 2 - T_R) * i / 12) for i in range(13)]
    right = [Vector((0, y, top)), Vector((0, y, zt_))] + arc[1:] + [Vector((xw, y, zs(y))), Vector((xw, y, top))]
    right = [p for i, p in enumerate(right) if i == 0 or (p - right[i - 1]).length > 1e-4]
    mw.slab(a, [tuple(p) for p in right], 0.08, "WalnutLight")
    mw.slab(a, [(-p.x, p.y, p.z) for p in reversed(right)], 0.08, "WalnutLight")
    # Window sills along both sides, from the bridge walls out to the hull at the split.
    ys = [6.4, 7.0, 7.6, 8.2, 8.8, 9.4]
    for sx in (-1, 1):
        for y0, y1 in zip(ys, ys[1:]):
            p = [(sx * bridge_half(y0), y0, zs(y0)), (sx * (hull_x(y0, zs(y0)) - 0.03), y0, zs(y0)),
                 (sx * (hull_x(y1, zs(y1)) - 0.03), y1, zs(y1)), (sx * bridge_half(y1), y1, zs(y1))]
            mw.slab(a, p if sx > 0 else list(reversed(p)), 0.05, "Walnut")
            a.beam((sx * bridge_half(y0), y0, zs(y0) + 0.03), (sx * bridge_half(y1), y1, zs(y1) + 0.03), 0.05, colour="Brass",
                   kind='pipe', sides=6)
    # Front ledge (y 9.4 .. 10.0) and the nose bulkhead at y 10.0 (with a brass T&S plate).
    y0, y1 = 9.4, 10.5
    mw.slab(a, [(-hull_x(y0, zs(y0)) + 0.03, y0, zs(y0)), (hull_x(y0, zs(y0)) - 0.03, y0, zs(y0)),
                (hull_x(y1, zs(y1)) - 0.03, y1, zs(y1)), (-hull_x(y1, zs(y1)) + 0.03, y1, zs(y1))], 0.05, "Walnut")
    arc = [ring_pt(10.5, t) for t in ut]
    nb = [tuple(p + Vector((0, 0.04, 0))) for p in arc]
    mw.slab(a, nb, 0.05, "WalnutDark")
    plate(a, "T&S", (0, 10.5, zs(10.5) + 0.3), "-y", 0.44, 0.14)
    return a.build(ao=AO, ao_distance=0.6)


def bridge_half(y):
    return 4.8 - 2.2 * (y - 4.6) / 4.8


# =================================================================================================================
# Interior (built with the floor top at 0.04, lifted by FL)
# =================================================================================================================

HOLD = (-8.75, -2.7)
CABIN = (-2.5, 4.4)
WALL_TOP, CEIL = 3.1, 3.5


def interior_floor():
    a = Asset("hl_floor", 711)
    rng = a.rng
    span(a, -5.05, 5.05, HOLD[0] - 0.05, CABIN[1] + 0.25, 0.0, 0.026, "ConcreteDark", bevel=0.0)
    ys = frange(HOLD[0], CABIN[1], 1.0)
    for i in range(10):
        for j in range(len(ys) - 1):
            x0, x1, y0, y1 = -5.0 + i + 0.006, -4.0 + i - 0.006, ys[j] + 0.006, ys[j + 1] - 0.006
            if y1 - y0 < 0.05:
                continue
            base = "#B9AD94" if (i + j) % 2 == 0 else "#A69A80"
            span(a, x0, x1, y0, y1, 0.026, 0.04, hp.mix(base, "#8F826A", rng.uniform(0.0, 0.18)), bevel=0.004)
    # Cargo bay (right side of the hold): olive matting in a mustard frame.
    x0, x1, y0, y1 = 1.7, 4.85, -8.5, -3.2
    span(a, x0, x1, y0, y1, 0.04, 0.046, "OliveDeep", bevel=0.0)
    for (bx0, bx1, by0, by1) in ((x0, x1, y0, y0 + 0.12), (x0, x1, y1 - 0.12, y1), (x0, x0 + 0.12, y0 + 0.12, y1 - 0.12), (x1 - 0.12, x1, y0 + 0.12, y1 - 0.12)):
        span(a, bx0, bx1, by0, by1, 0.046, 0.05, "Mustard", bevel=0.0)
    for k in range(9):
        y = y0 + 0.35 + k * 0.55
        span(a, x0 + 0.2, x1 - 0.2, y, y + 0.06, 0.046, 0.051, "Olive", bevel=0.0)
    co.letters(a, ["CARGO"], (-1.6, -0.5, 1.6, 0.5), ((x0 + x1) / 2, (y0 + y1) / 2, 0.0515), (0, 1, 0), (-1, 0, 0), "Mustard",
               lift=0.0005, label="cargo")
    # The carpet runner, ramp to bridge.
    cx0, cx1, cy0, cy1 = -1.0, 1.0, -8.6, 4.3
    span(a, cx0, cx1, cy0, cy1, 0.04, 0.052, "RustRed", bevel=0.004)
    O, R, U = (0, 0, 0.052), (1, 0, 0), (0, 1, 0)
    co.flat(a, [[(bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1)] for bx0, by0, bx1, by1 in
                ((cx0 + 0.07, cy0 + 0.07, cx1 - 0.07, cy0 + 0.13), (cx0 + 0.07, cy1 - 0.13, cx1 - 0.07, cy1 - 0.07),
                 (cx0 + 0.07, cy0 + 0.13, cx0 + 0.13, cy1 - 0.13), (cx1 - 0.13, cy0 + 0.13, cx1 - 0.07, cy1 - 0.13))], O, R, U, co.mw.LAYER, "Mustard")
    dia, dots, cores = [], [], []
    k = 0
    cy = cy0 + 0.55
    while cy < cy1 - 0.4:
        dia.append([(0, cy - 0.28), (0.38, cy), (0, cy + 0.28), (-0.38, cy)])
        cores.append(co.disc(0, cy, 0.1, 14))
        for sx in (-1, 1):
            dots.append(co.disc(sx * 0.66, cy, 0.055, 10))
        cy += 0.7
    co.flat(a, dia, O, R, U, co.mw.LAYER, "Teal")
    co.flat(a, dots, O, R, U, co.mw.LAYER, "Mustard")
    co.flat(a, cores, O, R, U, co.mw.LAYER * 2, "BurntOrange")
    for y in (cy0 - 0.03, cy1 + 0.03):
        span(a, cx0 - 0.03, cx1 + 0.03, y - 0.03, y + 0.03, 0.04, 0.056, "Brass", bevel=0.006)
    # Bridge floor: teal carpet on the tapering deck, a brass compass rose.
    poly = [(-4.8, 4.6, 0.0), (4.8, 4.6, 0.0), (2.6, 9.4, 0.0), (-2.6, 9.4, 0.0)]
    mw.slab(a, [(x, y, 0.02) for x, y, _ in poly], 0.04, "ConcreteDark")
    mw.slab(a, [(x * 0.99, y + (0.01 if y < 5 else -0.01), 0.047) for x, y, _ in poly], 0.012, "TealDeep")
    O = (0, 6.6, 0.053)
    co.flat(a, [co.disc(0, 0, 0.85, 32)], O, (1, 0, 0), (0, 1, 0), co.mw.LAYER, "Brass")
    co.flat(a, [co.disc(0, 0, 0.72, 32)], O, (1, 0, 0), (0, 1, 0), co.mw.LAYER * 2, "TealDeep")
    star = []
    for k in range(8):
        t = math.pi / 4 * k
        r = 0.68 if k % 2 == 0 else 0.4
        star += [(0, 0), (math.cos(t - 0.16) * 0.14, math.sin(t - 0.16) * 0.14), (math.cos(t) * r, math.sin(t) * r)]
    tris = [star[i:i + 3] for i in range(0, len(star), 3)]
    co.flat(a, [wa_ccw(t) for t in tris], O, (1, 0, 0), (0, 1, 0), co.mw.LAYER * 3, "Mustard")
    return a.build(ao=AO, ao_distance=0.5)


def wa_ccw(poly):
    import mr_wick_art as wa
    return wa.ccw(poly)


def interior_walls():
    a = Asset("hl_walls", 712)
    T = WALL_TOP
    pw = sc.panel_wall
    # Hold
    pw(a, 'y', -5.0, HOLD[0], HOLD[1], -1, skip=((-6.3, -4.1),), top=T)
    pw(a, 'y', 5.0, HOLD[0], HOLD[1], 1, top=T)
    pw(a, 'x', HOLD[0], -5.0, -2.0, -1, top=T)
    pw(a, 'x', HOLD[0], 2.0, 5.0, -1, top=T)
    pw(a, 'x', HOLD[1], -5.0, -1.5, 1, top=T)
    pw(a, 'x', HOLD[1], 1.5, 5.0, 1, top=T)
    # Cabin
    pw(a, 'x', CABIN[0], -5.0, -1.5, -1, top=T)
    pw(a, 'x', CABIN[0], 1.5, 5.0, -1, top=T)
    pw(a, 'y', -5.0, CABIN[0], CABIN[1], -1, skip=((0.25, 2.45),), top=T)
    pw(a, 'y', 5.0, CABIN[0], CABIN[1], 1, skip=((-1.7, 3.62),), top=T)
    pw(a, 'x', CABIN[1], -5.0, -1.3, 1, top=T)
    pw(a, 'x', CABIN[1], 1.3, 5.0, 1, top=T)
    # Bridge, aft face of the forward bulkhead (the bridge is narrower: +-4.8)
    pw(a, 'x', CABIN[1] + 0.2, -4.8, -1.3, -1, top=T)
    pw(a, 'x', CABIN[1] + 0.2, 1.3, 4.8, -1, top=T)
    # Lintels and door frames (walnut jambs, brass edges), the ramp opening's reveal.
    for (y0, y1, hw) in ((HOLD[1] - 0.02, CABIN[0] + 0.02, 1.5), (CABIN[1] - 0.02, CABIN[1] + 0.22, 1.3)):
        span(a, -hw, hw, y0 + 0.02, y1 - 0.02, 2.9, T, "Cream", bevel=0.0)
        for sx in (-1, 1):
            x0, x1 = (hw, hw + 0.2) if sx > 0 else (-hw - 0.2, -hw)
            span(a, x0, x1, y0, y1, 0.04, 2.92, "Walnut", bevel=0.015)
        span(a, -hw - 0.2, hw + 0.2, y0, y1, 2.9, 3.02, "Walnut", bevel=0.015)
        span(a, -hw - 0.02, hw + 0.02, y0 - 0.005, y1 + 0.005, 2.86, 2.9, "Brass", bevel=0.0)
    for sx in (-1, 1):
        x0, x1 = (2.0, 2.18) if sx > 0 else (-2.18, -2.0)
        span(a, x0, x1, HOLD[0] - 0.12, HOLD[0] + 0.06, 0.04, T, "Brass", bevel=0.01)
    # Gables (wall top to the chamfered ceiling) on the rear wall and both bulkheads; chamfers; ceiling.
    for y, th in ((HOLD[0] - 0.05, 0.1), ((HOLD[1] + CABIN[0]) / 2, 0.2), (CABIN[1] + 0.1, 0.2)):
        mw.slab(a, [(-5.0, y, T), (5.0, y, T), (4.55, y, CEIL), (-4.55, y, CEIL)], th, "Cream")
    for sx in (-1, 1):
        p = [(sx * 5.0, HOLD[0], T), (sx * 5.0, CABIN[1], T), (sx * 4.55, CABIN[1], CEIL), (sx * 4.55, HOLD[0], CEIL)]
        mw.slab(a, p if sx > 0 else list(reversed(p)), 0.06, "Cream")
    span(a, -4.6, 4.6, HOLD[0] - 0.1, CABIN[1] + 0.1, CEIL, CEIL + 0.1, "CreamLight", bevel=0.0)
    # Fuselage ribs: walnut pilasters, chamfer knees and ceiling beams; brass sconces on the free pilasters.
    def sconce(p, n):
        p, n = Vector(p), Vector(n)
        disc_on(a, p, n, 0.09, 0.02, "Brass", sides=12)
        a.beam(p + n * 0.02, p + n * 0.16 + Vector((0, 0, 0.05)), 0.03, colour="Brass", kind='pipe', sides=6)
        q = p + n * 0.18 + Vector((0, 0, 0.05))
        a.lathe([(0.0, 0.0), (0.04, 0.0), (0.13, 0.16), (0.0, 0.16)], tuple(q), colour="LampWarm", glow=True, sides=12)
    blocked = {-1: [(-6.4, -4.0), (0.2, 2.5)], 1: [(-1.8, 3.7)]}
    for y in (-7.4, -5.8, -4.2, -1.4, 1.4, 3.2):
        span(a, -4.55, 4.55, y - 0.12, y + 0.12, CEIL - 0.2, CEIL, "WalnutLight", bevel=0.02)
        for sx in (-1, 1):
            a.beam((sx * 4.95, y, T - 0.05), (sx * 4.5, y, CEIL - 0.08), 0.24, colour="WalnutLight", kind='box', bevel=0.02)
            if any(b0 < y < b1 for b0, b1 in blocked[sx]):
                continue
            span(a, sx * 4.86 if sx > 0 else -5.0, 5.0 if sx > 0 else -4.86, y - 0.13, y + 0.13, 0.04, T, "Walnut", bevel=0.02)
            sconce((sx * 4.86, y, 2.4), (-sx, 0, 0))
    # Ceiling lights.
    for y in (-8.1, -6.6, -5.0, -3.4, -0.6, 0.6, 2.3, 3.9):
        for x in (-2.2, 2.2):
            a.cyl(0.36, 0.05, (x, y, CEIL - 0.05), colour="Brass", sides=16, bevel=0.01)
            a.lathe([(0.0, CEIL - 0.14), (0.2, CEIL - 0.13), (0.31, CEIL - 0.1), (0.33, CEIL - 0.05), (0.0, CEIL - 0.05)], (x, y, 0),
                    colour="LampWarm", glow=True, sides=16)
    # Cargo net over the cargo bay (right wall of the hold).
    for i in range(6):
        y = -8.1 + i * 0.95
        span(a, 4.955, 4.985, y - 0.025, y + 0.025, 1.6, 2.9, "OliveDeep", bevel=0.004)
        span(a, 4.945, 4.995, y - 0.04, y + 0.04, 2.9, 2.98, "Brass", bevel=0.008)
    for i in range(2):
        z = 1.8 + i * 0.7
        span(a, 4.925, 4.955, -8.3, -3.2, z - 0.025, z + 0.025, "OliveDeep", bevel=0.004)
    return a.build(ao=AO, ao_distance=0.7, ao_strength=0.5)


def bridge_room():
    """Bridge walls (rear part full height with a ceiling; forward part walnut to the window sill), the front console,
    a captain's chair. Floor-space (lifted by FL)."""
    a = Asset("hl_bridge", 713)
    y0, ym, y1 = 4.6, CANOPY_Y[0], 9.4
    sill = lambda y: zs(y) - FL
    def wall(sx, ya, yb, za, zb, z0=0.04, colour="Walnut"):
        p = [(sx * bridge_half(ya), ya, z0), (sx * bridge_half(yb), yb, z0), (sx * bridge_half(yb), yb, zb), (sx * bridge_half(ya), ya, za)]
        mw.slab(a, p if sx > 0 else list(reversed(p)), 0.08, colour)
    for sx in (-1, 1):
        wall(sx, y0, ym, 1.3, 1.3, colour="Walnut")
        wall(sx, y0, ym, 3.38, 3.38, z0=1.3, colour="Cream")
        a.beam((sx * (bridge_half(y0) - 0.05), y0, 1.33), (sx * (bridge_half(ym) - 0.05), ym, 1.33), 0.06, colour="Brass", kind='box', bevel=0.0)
        for k, (h0, c) in enumerate(((1.42, "Mustard"), (1.55, "BurntOrange"), (1.66, "RustRed"))):
            a.beam((sx * (bridge_half(y0) - 0.045), y0, h0), (sx * (bridge_half(ym) - 0.045), ym, h0), 0.07 if k < 2 else 0.05,
                   colour=c, kind='box', bevel=0.0)
        wall(sx, ym, y1, sill(ym), sill(y1), colour="Walnut")
    mw.slab(a, [(-4.8, y0, 3.42), (4.8, y0, 3.42), (bridge_half(ym), ym, 3.42), (-bridge_half(ym), ym, 3.42)], 0.08, "CreamLight")
    a.cyl(0.36, 0.05, (0, 5.5, 3.33), colour="Brass", sides=16, bevel=0.01)
    a.lathe([(0.0, 3.24), (0.2, 3.25), (0.31, 3.28), (0.33, 3.33), (0.0, 3.33)], (0, 5.5, 0), colour="LampWarm", glow=True, sides=16)
    mw.slab(a, [(-2.6, y1, 0.04), (2.6, y1, 0.04), (2.6, y1, sill(y1)), (-2.6, y1, sill(y1))], 0.08, "Walnut")
    # Front console: walnut, a sloped cream instrument deck with gauges, toggles, lamps and a small CRT.
    span(a, -2.3, 2.3, 8.85, 9.34, 0.04, 0.9, "Walnut", bevel=0.02)
    span(a, -2.3, 2.3, 8.82, 8.86, 0.12, 0.82, "Mustard", bevel=0.0)
    deck = [(-2.35, 8.8, 0.9), (2.35, 8.8, 0.9), (2.35, 9.34, 1.08), (-2.35, 9.34, 1.08)]
    mw.slab(a, deck, 0.04, "Cream")
    n = Vector((0, -0.18, 0.54)).normalized()
    for k, x in enumerate((-1.8, -1.2, 1.2, 1.8)):
        dial(a, (x, 9.06, 0.99 + 0.025), tuple(n), 0.11)
    for x in (-0.6, -0.35, 0.35, 0.6):
        sc.toggle(a, (x, 8.96, 0.96))
    for k, x in enumerate((-0.9, -0.7, 0.7, 0.9)):
        lamp_dot(a, (x, 9.2, 1.06), tuple(n), 0.025, ("AmberGlow", "TealGlow", "GreenLamp", "AmberGlow")[k])
    span(a, -0.28, 0.28, 9.05, 9.32, 1.05, 1.42, "CreamShade", bevel=0.04)
    co.flat(a, [co.rrect(-0.2, -0.13, 0.2, 0.13, 0.04)], (0, 9.05, 1.235), (1, 0, 0), (0, 0, 1), 0.003, "#4A2E0C", glow=True)
    co.letters(a, ["DROSS", "LZ-1"], (-0.16, -0.1, 0.16, 0.1), (0, 9.05, 1.235), (1, 0, 0), (0, 0, 1), "AmberGlow", font=co.PAPER,
               lift=0.003 + co.mw.LAYER, lead=0.3, label="navcrt", glow=True)
    # Captain's chair: brass column, mustard leather seat and back, walnut arms.
    cx, cy = 2.1, 7.1
    a.cyl(0.32, 0.06, (cx, cy, 0.04), colour="Brass", sides=12, bevel=0.0)
    a.cyl(0.06, 0.4, (cx, cy, 0.1), colour="Brass", sides=8, bevel=0.0)
    span(a, cx - 0.3, cx + 0.3, cy - 0.28, cy + 0.28, 0.5, 0.62, "Mustard", bevel=0.05)
    span(a, cx - 0.3, cx + 0.3, cy - 0.36, cy - 0.24, 0.6, 1.25, "Mustard", bevel=0.05)
    for sx in (-1, 1):
        span(a, cx + sx * 0.34 - 0.04, cx + sx * 0.34 + 0.04, cy - 0.28, cy + 0.2, 0.62, 0.78, "Walnut", bevel=0.02)
    return a.build(ao=AO, ao_distance=0.5, ao_strength=0.5)


# =================================================================================================================
# Assembly
# =================================================================================================================

def place(ob, loc, yaw=0.0, lift=True):
    ob.location = (loc[0], loc[1], loc[2] + (FL if lift else 0.0))
    ob.rotation_euler = (0, 0, math.radians(yaw))
    return ob


STATIONS = {}


def build_interior():
    """Interior models in ship space (z includes the floor lift). Returns {name: object} and the lamp spots."""
    o = {}
    for k, fn in (("floor", interior_floor), ("walls", interior_walls), ("bridge", bridge_room)):
        o[k] = place(fn(), (0, 0, 0))
    o["bridge_frame"] = bridge_frame()
    o["glass"] = canopy_glass()
    o["chute"] = place(sc.station_chute(top=CEIL - 0.04), (-4.42, -5.2, 0), -90)
    o["statue"] = place(mw.statue("hl_wick_statue"), (-3.1, -7.8, 0.04))
    o["terminal"] = place(sc.station_terminal(), (-3.36, -2.0, 0))
    o["quota"] = place(sc.quota_board(), (-3.36, -2.44, 2.45))
    o["clock"] = place(sc.station_clock(), (3.36, -2.42, -1.2 + 1.2), -90)
    o["lockers"] = place(sc.lockers(), (4.72, 0.95, 0.045))
    seats = sc.jump_seats()
    seats.location = (1.0, 0.0, FL)
    o["seats"] = seats
    nb = place(sc.noticeboard(), (-3.27, CABIN[1] - 0.045, 2.0))
    nb.scale = (0.85, 0.85, 0.85)
    o["noticeboard"] = nb
    o["crates"] = place(sc.crates(((3.0, -7.7, 0.05, 1.0, 4), (4.15, -6.4, 0.05, 0.9, -8), (2.9, -6.2, 0.05, 0.8, 12),
                                  (3.0, -7.7, 0.85, 0.75, -10)), name="hl_crates"), (0, 0, 0))
    o["lever"] = place(sc.station_lever(), (0, 8.2, 0))
    h = place(sc.station_lever_handle(), (0, 8.2, 1.0))
    h.rotation_euler = (math.radians(-28), 0, 0)
    o["lever_handle"] = h
    o["navtable"] = place(sc.station_navtable(), (-2.1, 6.0, 0))
    mw.INK = sc.COMPANY_PRINT
    posters = [("poster_welcome", dict(pose="wave", lines=["WELCOME TO", "DROSS!"], sub="EVERY GRAM FEEDS A FAMILY"), (-4.995, -7.7, 1.6), 90),
               ("poster_quota", dict(pose="clipboard", lines=["YOUR QUOTA", "IS A GOAL!"], sub="(IT IS ALSO A THREAT.)"), (-4.995, 1.35, 1.85), 90),
               ("poster_safety", dict(pose="thumbsup", hat=True, lines=["SAFETY IS A", "FAMILY VALUE"], sub="HARD HATS ON IN ALL WORK ZONES"),
                (3.0, CABIN[1] - 0.005, 1.5), 0),
               ("poster_launch", dict(pose="salute", sweat=True, clock=True, lines=["WE LAUNCH", "AT 04:00!"], sub="NO EXCEPTIONS. THANKS, TEAM!"),
                (3.0, CABIN[1] + 0.205, 1.6), 180)]
    for name, kw, loc, yaw in posters:
        p = mw.poster("hl_" + name, **kw)
        p.scale = (1.3, 1.3, 1.3)
        o[name] = place(p, loc, yaw)
    o["sticker"] = place(mw.sticker("hl_airlock_sticker", seed=123, scratched=True), (2.4, HOLD[0] + 0.001, 1.25), 180)
    return o


def build_exterior():
    h = hull()
    p = pod("hl_pod")
    pods = []
    for side in (-1, 1):
        q = p if side < 0 else p.copy()
        if side > 0:
            hp.link(q)
        q.name = "EnginePod_" + ("L" if side < 0 else "R")
        q.location = (side * 8.75, -5.0, 2.95 - 1.55)
        pods.append(q)
    r = ramp()
    r.name = "CargoRamp"
    r.location = RAMP_HINGE
    return h, pods, r


def set_ramp(r, down):
    r.rotation_euler = (math.radians(RAMP_DOWN if down else 0.0), 0, 0)


def tilt_pods(pods, tilt):
    for p in pods:
        base = Vector((p.location.x, -5.0, 2.95 - 1.55))
        ang = math.radians(90 * tilt)
        R = Matrix.Rotation(ang, 4, 'X')
        c = Vector((0, 0, 1.55))
        p.rotation_euler = (ang, 0, 0)
        p.location = base + (c - R @ c)


def interior_lamps():
    out = []
    for y in (-8.1, -6.6, -5.0, -3.4, -0.6, 0.6, 2.3, 3.9):
        for x in (-2.2, 2.2):
            l = co.point((x, y, FL + CEIL - 0.3), "LampWarm", energy=85.0, radius=0.3, name="CeilingLamp")
            l.data.use_shadow = x < 0
            out.append(l)
    out.append(co.point((0, 5.5, FL + 3.0), "LampWarm", energy=120.0, radius=0.3, name="BridgeLamp"))
    out.append(co.point((0, 8.4, FL + 2.2), "LampWarm", energy=60.0, radius=0.3, name="BridgeFill"))
    out.append(co.point((-3.36, -1.4, FL + 1.7), "AmberGlow", energy=20.0, radius=0.2, name="CRTGlow"))
    return out


def all_objects(parts):
    out = []
    for v in parts:
        if isinstance(v, (list, tuple)):
            out += list(v)
        else:
            out.append(v)
    return out


def main():
    hp.reset_scene()
    co.setup(co.STUDIO, line_px=1.3)
    want = co.ONLY or ["exterior", "interior"]
    interior = build_interior()
    h, pods, r = build_exterior()
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    for name, ob in list(interior.items()) + [("hull", h), ("pod", pods[0]), ("ramp", r)]:
        print(f"[tris] {name}: {co.tris(ob)}")
    if "norender" in ARGS:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(co.OUT, "ship_hauler.blend"))
        return
    floor = co.studio_floor(260.0)
    floor.name = "Ground"
    lamps = interior_lamps()
    for l in lamps:
        l.hide_render = True
    ship = [h, r] + pods + list(interior.values())

    def shot(sub, name, tgt, dist, yaw, pitch, lens, fog=None):
        cam = hp.camera("Cam_" + name, tgt, dist, yaw=yaw, pitch=pitch, lens=lens)
        hp.set_fog(*(fog or (dist * 3, dist * 12, 0.4)))
        co.render(cam, sub, name)

    if "exterior" in want:
        hp.set_mood(**co.STUDIO)
        set_ramp(r, False)
        shot("exterior", "hauler_hero", (0, 0.5, 2.8), 40, 228, 14, 35)
        shot("exterior", "hauler_side", (0, 0.6, 2.8), 42, 270, 3, 35)
        shot("exterior", "hauler_front", (0, 2.0, 2.6), 36, 180, 5, 35)
        shot("exterior", "hauler_top", (0, 0.5, 2.0), 52, 210, 62, 35)
        set_ramp(r, True)
        for l in lamps:
            l.hide_render = False
        shot("exterior", "hauler_rear_ramp", (0, -7.5, 2.4), 30, 28, 10, 32)
        for l in lamps:
            l.hide_render = True
        set_ramp(r, False)
        tilt_pods(pods, 1.0)
        for ob in ship:
            ob.location.z += 4.0
        shot("exterior", "hauler_landing", (0, -1.0, 5.6), 40, 300, 4, 35)
        for ob in ship:
            ob.location.z -= 4.0
        tilt_pods(pods, 0.0)
    if "interior" in want:
        for l in lamps:
            l.hide_render = False
        set_ramp(r, True)
        hp.set_mood(**co.STUDIO)
        cam = co.cam_at("Cam_ramp", (0.4, -12.2, 1.75), (0.0, -2.0, FLOOR + 1.3), 24)
        hp.set_fog(80, 400, 0.3)
        co.render(cam, "interior", "hauler_int_ramp")
        hp.set_mood(**co.INTERIOR)
        hp.set_fog(60, 300, 0.05)
        floor.hide_render = True
        for name, loc, look, lens in (("hauler_int_hold", (3.8, -3.2, FLOOR + 1.65), (-2.5, -8.6, FLOOR + 1.1), 20),
                                      ("hauler_int_cabin", (2.8, -2.2, FLOOR + 1.65), (-1.6, 4.4, FLOOR + 1.6), 20),
                                      ("hauler_int_cabin_aft", (-1.5, 4.0, FLOOR + 1.65), (0.5, -2.5, FLOOR + 1.6), 20),
                                      ("hauler_int_bridge", (0.9, 4.9, FLOOR + 1.7), (-0.2, 10.0, FLOOR + 1.3), 20)):
            cam = co.cam_at("Cam_" + name, loc, look, lens)
            co.render(cam, "interior", name)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(co.OUT, "ship_hauler.blend"))




# =================================================================================================================
# Export to the game (docs/art/COMPANY-STYLE.md; Unity side: Core/WorldBuilder.Ship.cs)
# =================================================================================================================
# Frames: ship-space models (hull, floor, walls, bridge, bridge frame, canopy glass) are baked at the ship origin (the landing pad
# centre on the ground, floor top 1.2). Stations are exported in their own frame: origin = where the table puts them, rotation 0
# (the game applies yaw, negated), the floor under them at local z 0.04 (the game puts the origin at FL = 1.16 above the pad).

def box_c(x0, x1, y0, y1, z0, z1, yaw=0.0):
    return (((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), yaw)


def hull_colliders():
    """The ship's whole collision: deck slabs, walls, bulkheads (doorways open), the hull's sides and nose as solid fill, the closed
    ramp's opening. Every box is upright and either < 0.35 m or >= 1.1 m tall (no-stuck rules)."""
    C = []
    TOP = 5.3
    C.append(box_c(-5.0, 5.0, -8.75, 4.6, 0.0, 1.2))                      # hold + cabin deck (you stand on z = 1.2)
    C.append(box_c(-2.0, 2.0, -9.2, -8.75, 0.0, 1.2))                      # the sill to the ramp hinge (hinge at -9.15)
    C.append(box_c(-4.8, 4.8, 4.6, 9.4, 0.0, 1.2))                         # bridge deck
    # Side walls and hull fill (interior face at x = +-5.0).
    for sx in (-1, 1):
        def sbox(x0, x1, y0, y1, z0=0.0, z1=TOP):
            a, b = (x0, x1) if sx > 0 else (-x1, -x0)
            C.append(box_c(a, b, y0, y1, z0, z1))
        sbox(5.0, 5.8, -9.2, -8.4)
        sbox(5.0, 6.15, -8.4, 4.6)
        # rear wall pieces beside the ramp opening (x 2.0 .. 5.0 + hull)
        a, b = (2.0, 5.8) if sx > 0 else (-5.8, -2.0)
        C.append(box_c(a, b, -9.2, -8.75, 0.0, TOP))
        # aft bulkhead (y -2.7 .. -2.5), doorway x +-1.5; forward bulkhead (y 4.4 .. 4.6), doorway x +-1.3
        a, b = (1.5, 5.0) if sx > 0 else (-5.0, -1.5)
        C.append(box_c(a, b, -2.7, -2.5, 0.0, 4.66))
        a, b = (1.3, 5.0) if sx > 0 else (-5.0, -1.3)
        C.append(box_c(a, b, 4.4, 4.6, 0.0, 4.66))
    # Bridge: the tapering walls (inner face on the line from (4.8, 4.6) to (2.6, 9.4)) and the hull between them and the outside.
    def bridge_wall(sx):
        p0, p1 = Vector((sx * 4.8, 4.6)), Vector((sx * 2.6, 9.4))
        d = (p1 - p0).normalized()
        n = Vector((d.y, -d.x)) if sx > 0 else Vector((-d.y, d.x))        # outward
        mid = (p0 + p1) / 2 + n * 0.15
        return ((mid.x, mid.y, TOP / 2), ((p1 - p0).length + 0.3, 0.3, TOP), math.degrees(math.atan2(d.y, d.x)))
    hull_pts = [(5.0, 6.0), (7.0, 5.2), (8.6, 4.2), (9.8, 3.0)]            # hull half-width by y over the bridge
    for sx in (-1, 1):
        C.append(bridge_wall(sx))
        for (ya, ha), (yb, hb) in zip(hull_pts, hull_pts[1:]):
            ha, hb = ha - 0.1, hb - 0.1
            wa_, wb_ = bridge_half(ya) + 0.3, bridge_half(yb) + 0.3
            gap = max(0.3, ((ha - wa_) + (hb - wb_)) / 2) + 0.15
            p0, p1 = Vector((sx * ha, ya)), Vector((sx * hb, yb))
            d = (p1 - p0).normalized()
            n = Vector((-d.y, d.x)) if sx > 0 else Vector((d.y, -d.x))      # inward
            mid = (p0 + p1) / 2 + n * (gap / 2)
            C.append(((mid.x, mid.y, TOP / 2), ((p1 - p0).length + 0.2, gap, TOP), math.degrees(math.atan2(d.y, d.x))))
    C.append(box_c(-3.3, 3.3, 9.4, 9.8, 0.0, TOP))                         # the nose bulkhead behind the canopy
    C.append(box_c(-2.9, 2.9, 9.8, 10.7, 0.0, 3.8))
    C.append(box_c(-1.5, 1.5, 10.7, 11.3, 0.0, 3.0))
    # The cargo ramp's closed position: the ramp model brings its own box; its opening needs nothing else.
    return C


def bridge_colliders():
    """Front console (under the canopy) and the captain's chair, in ship space (the bridge model is baked there)."""
    return [box_c(-2.45, 2.45, 8.8, 9.45, 1.2, 2.36), box_c(1.74, 2.46, 6.7, 7.5, 1.2, 2.5)]


def export_game():
    """Builds everything for the game and writes FBX + colliders_company.json to Art/Models/Company."""
    interior = build_interior()
    h, pods, r = build_exterior()
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    out = co.FBX_DIR
    os.makedirs(out, exist_ok=True)
    names = []

    def put(ob, name, colliders=None, ship_space=False, keep=False):
        ob.name = name
        if ship_space:
            co.bake_world(ob)
        elif not keep:
            co.bake(ob)
        if colliders is not None:
            co.set_collider(name, colliders)
        else:
            hp.COLLIDERS.setdefault(name, [])
        hp.export_fbx(ob, os.path.join(out, name + ".fbx"))
        names.append(name)
        d = ob.dimensions
        print(f"[export] {name}: {d.x:.2f} x {d.y:.2f} x {d.z:.2f}, tris {co.tris(ob)}, boxes {len(hp.COLLIDERS.get(name, []))}", flush=True)

    # Ship space.
    put(h, "hauler_hull", hull_colliders(), ship_space=True)
    put(interior["floor"], "hauler_floor", ship_space=True)
    put(interior["walls"], "hauler_walls", ship_space=True)
    put(interior["bridge"], "hauler_bridge", bridge_colliders(), ship_space=True)
    put(interior["bridge_frame"], "hauler_bridge_frame", ship_space=True)
    put(interior["glass"], "hauler_glass", ship_space=True)
    # The nacelle (origin = its root; the game places and swivels it), the ramp (origin = the hinge, built closed).
    pod = pods[0]
    pod.rotation_euler = (0, 0, 0)
    put(pod, "hauler_pod", [box_c(-1.1, 1.1, -1.85, 1.8, -1.4, 1.55 + 1.1)], keep=True)
    ramp_ob = r
    ramp_ob.rotation_euler = (0, 0, 0)
    put(ramp_ob, "hauler_ramp", [box_c(-2.1, 2.1, -0.18, 0.0, 0.0, 3.5)], keep=True)
    # Stations: own frames.
    put(interior["chute"], "hauler_chute", [box_c(-1.04, 1.04, -0.58, 0.58, 0.0, 1.62)])
    put(interior["terminal"], "hauler_terminal", [box_c(-1.26, 1.26, -0.48, 0.5, 0.0, 1.24)])
    put(interior["quota"], "hauler_quota")
    put(interior["clock"], "hauler_clock", [box_c(-0.06, 0.08, -0.7, 0.7, 1.04, 2.7)])
    put(interior["lockers"], "hauler_lockers", [box_c(-0.3, 0.28, -2.65, 2.65, 0.0, 2.08)])
    seats = interior["seats"]
    put(seats, "hauler_seats", [box_c(-6.0, -5.4, 0.25, 2.45, 0.0, 1.6)])
    put(interior["noticeboard"], "hauler_noticeboard")
    put(interior["crates"], "hauler_crates",
        [box_c(2.5, 3.5, -8.2, -7.2, 0.0, 1.7), box_c(3.7, 4.6, -6.85, -5.95, 0.0, 1.1), box_c(2.5, 3.3, -6.6, -5.8, 0.0, 1.1)])
    put(interior["lever"], "hauler_lever", [box_c(-0.4, 0.4, -0.4, 0.4, 0.0, 1.12)])
    handle = interior["lever_handle"]
    handle.rotation_euler = (0, 0, 0)
    put(handle, "hauler_lever_handle")
    put(interior["navtable"], "hauler_navtable", [box_c(-0.84, 0.84, -0.64, 0.64, 0.0, 1.12)])
    wick = interior["statue"]
    wick_flame = tuple(wick.get("flame_at", (0, 0, 1.45)))
    put(wick, "hauler_wick", [box_c(-0.4, 0.4, -0.4, 0.4, 0.0, 1.6)])
    print("[export] wick flame at", wick_flame)
    for k in ("poster_welcome", "poster_quota", "poster_safety", "poster_launch"):
        put(interior[k], "hauler_" + k)
    put(interior["sticker"], "hauler_sticker")
    hp.merge_colliders(os.path.join(out, "colliders_company.json"), names)
    print("[export] done:", len(names), "models")


if __name__ == "__main__":
    if "export" in ARGS:
        hp.reset_scene()
        co.setup(co.STUDIO, line_px=1.3)
        export_game()
    else:
        main()
