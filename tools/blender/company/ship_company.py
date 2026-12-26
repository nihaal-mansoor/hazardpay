"""
The Due Diligence in the company style (TVA-inspired; docs/art/COMPANY-STYLE.md): the interior (a mid-century corporate
office in space) and two exterior variants, RENDERS ONLY for the user's approval (no export).

  blender -b -P tools/blender/company/ship_company.py -- [noao] [only=exterior,interior,stations] [variant=A|B] [norender]

Axes: Blender x right, y forward (= Unity +z: the door end), z up. Origin = the Ship root (middle of the floor, on the ground).
Kept from the game (Core/WorldBuilder.Ship.cs): interior faces x = +-6.0, y = +-8.0; floor top 0.04; ceiling 4.0, roof top 4.2;
exterior faces x = +-6.4, y = +-8.4; door opening x +-1.5, z 0 .. 3 at y = 8.2; stations at their group origins (terminal
(0, -7.3), intake (-4.3, -7.1), launch lever (3.6, 6.4), shift clock (5.92, 4.2) facing -x, nav table (-3.6, 6.4), notice
board (-3.95, 7.97, 3.08) facing -y, quota board (0, -7.96, 3.05), lockers (5.72, -3), jump seats on the left wall at
y 0.6 / 1.35 / 2.1, cargo hold x -5.6 .. -2.2, y -6 .. 1); engine pods at (+-3.6, -10.2), nacelle axis 1.55 m up along y,
nozzle at -y (ShipCinematic turns them -90 degrees about x round that axis for the VTOL descent).

Variants:
  A "Civic"      - Brutalist monolith: board-formed concrete, heavy plinth, cantilevered roof slab and porch canopy, fins,
                   faceted nacelles, a raised bridge with a walnut-and-brass ribbon window.
  B "Streamline" - streamline-modern: rounded corners, cream hull with three speed stripes, teal skirt and brass rub rail,
                   portholes, bullnose roof, rounded bridge, torpedo nacelles with fins.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import company as co  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

hp, Asset, mw = co.hp, co.Asset, co.mw
import mr_wick_art as wa  # noqa: E402

ARGS = co.ARGS
AO = co.AO
ONLY = co.ONLY
VARIANTS = next((a[8:].split(",") for a in ARGS if a.startswith("variant=")), ["A", "B"])
L = mw.LAYER   # decal layer step (2.1 mm)

# The company print palette (posters): mr_wick's three-colour print, moved onto our palette (teal key, orange, mustard, cream).
COMPANY_PRINT = dict(wa.PRINT)
COMPANY_PRINT.update({"key": "#1F4C49", "paper": "#EFE4C8", "flame": "#C4622D", "core": "#D9A73A", "shade": "#D9A73A",
                      "cheek": "#C4622D", "tie": "#1F4C49", "badge": "#1F4C49", "hat": "#D9A73A", "tongue": "#C4622D",
                      "hilite": "#EFE4C8", "board": "#8E3B26", "sheet": "#EFE4C8"})


def box(a, size, centre, colour, rot=(0, 0, 0), **kw):
    kw.setdefault("bevel", 0.01)
    return a.box(size, centre, rot, colour=colour, **kw)


def span(a, x0, x1, y0, y1, z0, z1, colour, **kw):
    """A box from its min/max corners."""
    return box(a, (x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), colour, **kw)


def cylx(a, r, length, centre, axis, colour, sides=12, **kw):
    rot = {"x": (0, 90, 0), "y": (90, 0, 0), "z": (0, 0, 0)}[axis]
    kw.setdefault("bevel", 0.0)
    return a.cyl(r, length, centre, rot, colour=colour, sides=sides, origin='center', **kw)


def disc_on(a, centre, normal, r, thick, colour, sides=16, **kw):
    """A flat disc (a dial face, a lamp lens, a rivet) lying on a surface with the given normal."""
    n = Vector(normal).normalized()
    q = Vector((0, 0, 1)).rotation_difference(n)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r, radius2=r, depth=thick)
    m = Matrix.Translation(Vector(centre) + n * thick / 2) @ q.to_matrix().to_4x4()
    return a._finish(bm, m, kw.get("colour_override", colour), None, kw.get("bevel", 0.0), 1, 0.0, False, kw.get("glow", False), 40, 0)


def art_on(a, art, palette, origin, right, up, at, scale, layer0, misregister=(0.0, 0.0)):
    """mr_wick_art artwork painted onto any plane (put_art only does the x-z plane)."""
    top = 0
    for layer, colour, polys in art.layers(palette, at=at, scale=scale, misregister=misregister):
        co.flat(a, polys, origin, right, up, L * (layer0 + layer), colour)
        top = max(top, layer)
    return top + 1


# Plane frames for the hull faces: (origin on the face, right, up) so that right x up = the outward normal.
def face_right(x=6.4):
    return (x, 0, 0), (0, 1, 0), (0, 0, 1)        # plane x = world y


def face_left(x=-6.4):
    return (x, 0, 0), (0, -1, 0), (0, 0, 1)       # plane x = -world y


def face_front(y=8.4):
    return (0, y, 0), (-1, 0, 0), (0, 0, 1)       # plane x = -world x


def face_back(y=-8.4):
    return (0, y, 0), (1, 0, 0), (0, 0, 1)


# =================================================================================================================
# Interior: floor (terrazzo tiles + the carpet runner), walls (walnut panelling, accent bands, cream upper walls),
# ceiling (concrete coffers and round lights)
# =================================================================================================================

def interior_floor():
    a = Asset("cs_floor", 601)
    rng = a.rng
    span(a, -6.36, 6.36, -8.36, 8.36, 0.0, 0.026, "ConcreteDark", bevel=0.0)
    # Terrazzo tiles, 1 m, two warm tones in a checker, each with a slight random shade (a mid-century lobby floor).
    xs = [-6.0 + i for i in range(13)]
    ys = [-8.0 + i * (16.0 / 16) for i in range(17)]
    for i in range(12):
        for j in range(16):
            x0, x1, y0, y1 = xs[i] + 0.006, xs[i + 1] - 0.006, ys[j] + 0.006, ys[j + 1] - 0.006
            base = "#B9AD94" if (i + j) % 2 == 0 else "#A69A80"
            c = hp.mix(base, "#8F826A", rng.uniform(0.0, 0.18))
            span(a, x0, x1, y0, y1, 0.026, 0.04, c, bevel=0.004)
    # The cargo hold: olive rubber matting framed by a mustard painted line.
    span(a, -5.6, -2.2, -6.0, 1.0, 0.04, 0.046, "OliveDeep", bevel=0.0)
    for x0, x1, y0, y1 in ((-5.6, -2.2, -6.0, -5.88), (-5.6, -2.2, 0.88, 1.0), (-5.6, -5.48, -5.88, 0.88), (-2.32, -2.2, -5.88, 0.88)):
        span(a, x0, x1, y0, y1, 0.046, 0.05, "Mustard", bevel=0.0)
    for k in range(12):   # matting ribs
        y = -5.6 + k * 0.55
        span(a, -5.4, -2.4, y, y + 0.06, 0.046, 0.051, "Olive", bevel=0.0)
    o, r, u = (-3.9, -2.5, 0.0515), (0, -1, 0), (1, 0, 0)    # 'CARGO' painted along the hold, read from the walkway
    co.letters(a, ["CARGO"], (-1.6, -0.45, 1.6, 0.45), o, (0, 1, 0), (-1, 0, 0), "Mustard", lift=0.0005, label="cargo")
    # The carpet runner: door to terminal, rust ground, mustard border, a teal diamond-and-orange-disc motif.
    x0, x1, y0, y1 = -1.1, 1.1, -6.7, 7.75
    span(a, x0, x1, y0, y1, 0.04, 0.052, "RustRed", bevel=0.004)
    O, R, U = (0, 0, 0.052), (1, 0, 0), (0, 1, 0)
    border = []
    for (bx0, by0, bx1, by1) in ((x0 + 0.08, y0 + 0.08, x1 - 0.08, y0 + 0.14), (x0 + 0.08, y1 - 0.14, x1 - 0.08, y1 - 0.08),
                                 (x0 + 0.08, y0 + 0.14, x0 + 0.14, y1 - 0.14), (x1 - 0.14, y0 + 0.14, x1 - 0.08, y1 - 0.14)):
        border.append([(bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1)])
    co.flat(a, border, O, R, U, L, "Mustard")
    diamonds, dots, cores, ticks = [], [], [], []
    n = int((y1 - y0 - 0.4) / 0.72)
    for k in range(n):
        cy = y0 + 0.2 + 0.36 + k * 0.72
        diamonds.append([(0, cy - 0.3), (0.42, cy), (0, cy + 0.3), (-0.42, cy)])
        cores.append(co.disc(0, cy, 0.11, 14))
        for sx in (-1, 1):
            dots.append(co.disc(sx * 0.72, cy, 0.06, 10))
            ticks.append([(sx * 0.72 - 0.015, cy + 0.17), (sx * 0.72 + 0.015, cy + 0.17), (sx * 0.72 + 0.015, cy + 0.36 - 0.02),
                          (sx * 0.72 - 0.015, cy + 0.36 - 0.02)])
    co.flat(a, [p if wa.area2(p) > 0 else list(reversed(p)) for p in diamonds], O, R, U, L, "Teal")
    co.flat(a, dots, O, R, U, L, "Mustard")
    co.flat(a, ticks, O, R, U, L, "OrangeLight")
    co.flat(a, cores, O, R, U, L * 2, "BurntOrange")
    # Brass carpet bars at both ends.
    for y in (y0 - 0.03, y1 + 0.03):
        span(a, x0 - 0.03, x1 + 0.03, y - 0.03, y + 0.03, 0.04, 0.056, "Brass", bevel=0.006)
    return a.build(ao=AO, ao_distance=0.5)


def panel_wall(a, axis, fixed, lo, hi, sign, skip=(), top=4.0, core=True):
    """Walnut panelling (0 .. 1.32), brass cap rail, the three accent bands, cream upper wall to the ceiling.
    axis 'x': a wall along x at y = fixed (facing sign*y); 'y': along y at x = fixed (facing sign*x).
    The cladding is 0.1 thick, its room face exactly at 'fixed'. skip: (a, b) gaps along the wall (no panelling there)."""
    rng = a.rng

    def seg(u0, u1, z0, z1, depth, colour, out=0.0, **kw):
        c0, c1 = fixed - sign * (out), fixed - sign * (out - depth)   # from the room face 'out' metres into the room
        d0, d1 = min(c0, c1), max(c0, c1)
        if axis == 'x':
            return span(a, u0, u1, d0, d1, z0, z1, colour, **kw)
        return span(a, d0, d1, u0, u1, z0, z1, colour, **kw)

    def pieces(u0, u1):
        cur = [(u0, u1)]
        for s0, s1 in skip:
            nxt = []
            for p0, p1 in cur:
                if s1 <= p0 or s0 >= p1:
                    nxt.append((p0, p1))
                    continue
                if s0 > p0:
                    nxt.append((p0, s0))
                if s1 < p1:
                    nxt.append((s1, p1))
            cur = nxt
        return [(p0, p1) for p0, p1 in cur if p1 - p0 > 0.05]

    # Core cladding: walnut below, cream above (the room faces are at 'fixed').
    if core:
        seg(lo, hi, 0.04, 1.32, 0.1, "WalnutDark", bevel=0.0)
        seg(lo, hi, 1.32, top, 0.1, "Cream", bevel=0.0)
    # Walnut boards: vertical, 0.3 m, each its own tone, proud by 12 mm (the grooves between them read as panelling).
    for p0, p1 in pieces(lo, hi):
        k = max(1, int(round((p1 - p0) / 0.3)))
        w = (p1 - p0) / k
        for i in range(k):
            c = hp.mix("Walnut", "WalnutLight" if rng.random() < 0.5 else "WalnutGrain", rng.uniform(0.1, 0.45))
            seg(p0 + i * w + 0.006, p0 + (i + 1) * w - 0.006, 0.16, 1.3, 0.012, c, out=0.012, bevel=0.004)
        seg(p0, p1, 0.04, 0.16, 0.03, "WalnutDark", out=0.03, bevel=0.006)              # skirting
        seg(p0, p1, 1.3, 1.36, 0.05, "Brass", out=0.05, bevel=0.01)                     # brass cap rail
        for z0, z1, c in ((1.4, 1.5, "Mustard"), (1.52, 1.6, "BurntOrange"), (1.62, 1.68, "RustRed")):   # the accent bands
            seg(p0, p1, z0, z1, 0.008, c, out=0.008, bevel=0.0)
        seg(p0, p1, top - 0.18, top - 0.1, 0.04, "WalnutLight", out=0.04, bevel=0.008)               # picture rail under the ceiling
    # Cream upper wall seams every 1.5 m (proud strips).
    u = math.ceil(lo / 1.5) * 1.5
    while u < hi - 0.1:
        if all(not (s0 - 0.1 < u < s1 + 0.1) for s0, s1 in skip):
            seg(u - 0.01, u + 0.01, 1.7, top - 0.2, 0.006, "CreamShade", out=0.006, bevel=0.0)
        u += 1.5


def interior_walls():
    a = Asset("cs_walls", 602)
    panel_wall(a, 'x', -8.0, -6.0, 6.0, -1, skip=((-5.32, -3.28),))            # back wall (skip behind the intake cabinet)
    panel_wall(a, 'y', -6.0, -8.0, 8.0, -1, skip=((0.25, 2.45),))               # left wall (jump seats)
    panel_wall(a, 'y', 6.0, -8.0, 8.0, 1, skip=((-5.65, -0.35),))               # right wall (lockers)
    panel_wall(a, 'x', 8.0, -6.0, -1.5, 1)                                       # front wall, left of the door
    panel_wall(a, 'x', 8.0, 1.5, 6.0, 1)                                         # right of the door
    # Above the door: the lintel cladding (cream), and the door frame: walnut jambs with brass edges, a brass header.
    span(a, -1.5, 1.5, 8.0, 8.1, 3.0, 4.0, "Cream", bevel=0.0)
    for sx in (-1, 1):
        span(a, sx * 1.5 - (0.16 if sx > 0 else 0) + (0.0 if sx > 0 else 0), sx * 1.5 + (0.16 if sx < 0 else 0) + 0.0, 7.82, 8.0, 0.04, 3.0,
             "Walnut", bevel=0.015) if False else None
        x0, x1 = (1.5, 1.72) if sx > 0 else (-1.72, -1.5)
        span(a, x0, x1, 7.8, 8.0, 0.04, 3.16, "Walnut", bevel=0.015)
        span(a, x0 + (0.0 if sx > 0 else 0.18), x1 - (0.18 if sx > 0 else 0.0), 7.78, 7.8, 0.04, 3.16, "Brass", bevel=0.0)
    span(a, -1.72, 1.72, 7.8, 8.0, 3.0, 3.16, "Walnut", bevel=0.015)
    span(a, -1.6, 1.6, 7.78, 7.8, 3.06, 3.1, "Brass", bevel=0.0)
    # Pilasters: walnut, every 2.2 m where the walls are free (the old ribs' rhythm), with brass sconces.
    def sconce(p, n):
        """A mid-century brass up-light: a wall plate, a short arm, a cream glass cone glowing upwards."""
        p, n = Vector(p), Vector(n)
        disc_on(a, p, n, 0.09, 0.02, "Brass", sides=12)
        a.beam(p + n * 0.02, p + n * 0.16 + Vector((0, 0, 0.05)), 0.03, colour="Brass", kind='pipe', sides=6)
        q = p + n * 0.18 + Vector((0, 0, 0.05))
        a.lathe([(0.0, 0.0), (0.04, 0.0), (0.13, 0.16), (0.0, 0.16)], tuple(q), colour="LampWarm", glow=True, sides=12)
        a.lathe([(0.03, -0.02), (0.05, -0.02), (0.05, 0.01), (0.03, 0.01)], tuple(q), colour="Brass", sides=12)

    for y in (-6.6, -4.4, 3.0, 5.2):
        if not (0.25 < y < 2.45):
            span(a, -6.0, -5.86, y - 0.14, y + 0.14, 0.04, 4.0, "Walnut", bevel=0.02)
            if y != -4.4:   # (that one would sit in the cargo net)
                sconce((-5.86, y, 2.7), (1, 0, 0))
    for y in (0.0, 2.2, 6.6):
        if not (-5.65 < y < -0.35) and not (3.4 < y < 5.0):
            span(a, 5.86, 6.0, y - 0.14, y + 0.14, 0.04, 4.0, "Walnut", bevel=0.02)
            sconce((5.86, y, 2.7), (-1, 0, 0))
    for x in (-3.0, 3.0):
        span(a, x - 0.14, x + 0.14, -8.0, -7.86, 0.04, 4.0, "Walnut", bevel=0.02)
        sconce((x, -7.86, 2.7), (0, 1, 0))
    # Back corners: rounded walnut posts.
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.cyl(0.12, 3.6, (sx * 5.9, sy * 7.9, 0.2), colour="WalnutDark", sides=10, bevel=0.0)
    # The cargo net over the hold (left wall): orange webbing, brass clips.
    for i in range(7):
        y = -5.2 + i * 0.9
        span(a, -5.985, -5.955, y - 0.025, y + 0.025, 1.75, 3.45, "OliveDeep", bevel=0.004)
        span(a, -5.995, -5.945, y - 0.04, y + 0.04, 3.45, 3.53, "Brass", bevel=0.008)
    for i in range(3):
        z = 1.9 + i * 0.7
        span(a, -5.955, -5.925, -5.5, 0.5, z - 0.025, z + 0.025, "OliveDeep", bevel=0.004)
    return a.build(ao=AO, ao_distance=0.7, ao_strength=0.5)


def interior_ceiling():
    a = Asset("cs_ceiling", 603)
    span(a, -6.1, 6.1, -8.1, 8.1, 4.0, 4.2, "CreamLight", bevel=0.0)
    # Concrete coffers: 3 beams across the width, 6 across the length (board-formed: light concrete).
    for x in (-3.0, 0.0, 3.0):
        span(a, x - 0.13, x + 0.13, -8.0, 8.0, 3.68, 4.0, "ConcreteLight", bevel=0.03)
    for y in (-5.4, -2.7, 0.0, 2.7, 5.4):
        span(a, -6.0, 6.0, y - 0.13, y + 0.13, 3.7, 4.0, "ConcreteLight", bevel=0.03)
    for x in (-6.0, 6.0):   # perimeter beams on the walls
        span(a, x - (0.0 if x > 0 else -0.0) - (0.2 if x > 0 else 0.0), x + (0.2 if x < 0 else 0.0), -8.0, 8.0, 3.9, 4.0, "ConcreteLight", bevel=0.02)
    # A round light in every coffer: a brass ring, a frosted dome glowing warm.
    lights = []
    for cx in (-4.5, -1.5, 1.5, 4.5):
        for cy in (-6.7, -4.05, -1.35, 1.35, 4.05, 6.7):
            a.cyl(0.36, 0.05, (cx, cy, 3.95), colour="Brass", sides=16, bevel=0.01)
            a.lathe([(0.0, 3.86), (0.2, 3.87), (0.31, 3.9), (0.33, 3.95), (0.0, 3.95)], (cx, cy, 0), colour="LampWarm", glow=True, sides=16)
            lights.append((cx, cy))
    return a.build(ao=AO, ao_distance=0.5, ao_strength=0.35, gradient=0.0), lights


# =================================================================================================================
# Stations
# =================================================================================================================

def keys_row(a, x0, y, z, n, pitch, r, colour="Bakelite", cap="CreamLight"):
    for k in range(n):
        x = x0 + k * pitch
        a.cyl(r, 0.025, (x, y, z), colour=colour, sides=10, bevel=0.0)
        a.cyl(r * 0.8, 0.006, (x, y, z + 0.025), colour=cap, sides=10, bevel=0.0)


def dial(a, centre, normal, r, face="CreamLight", rim="Brass", needle="RustRed", knob=False):
    """A round gauge (face + brass rim + needle) or a rotary knob (knob=True) on a surface."""
    n = Vector(normal).normalized()
    c = Vector(centre)
    disc_on(a, c, n, r * 1.12, 0.012, rim, sides=18)
    if knob:
        disc_on(a, c + n * 0.012, n, r * 0.8, 0.03, "Bakelite", sides=12)
        disc_on(a, c + n * 0.042, n, r * 0.5, 0.006, rim, sides=12)
        return
    disc_on(a, c + n * 0.012, n, r, 0.004, face, sides=18)
    t = n.orthogonal().normalized()
    b = n.cross(t)
    p0 = c + n * 0.019
    d = (t * math.cos(0.7) + b * math.sin(0.7)) * r * 0.8
    w = n.cross(d).normalized() * r * 0.05
    a.prism([(0, 0), (1, 0), (1, 1)], 0.001, colour=needle) if False else None
    co.flat(a, [[(0, -0.05), (0.8, 0.0), (0, 0.05)]], p0, d.normalized() * 1.0, w.normalized(), 0.0, needle) if False else None
    # needle as a thin slab
    bm = bmesh.new()
    pts = [p0 - w, p0 + d, p0 + w]
    vs = [bm.verts.new(p) for p in pts]
    vs2 = [bm.verts.new(p + n * 0.003) for p in pts]
    bm.faces.new(vs)
    bm.faces.new(list(reversed(vs2)))
    for i in range(3):
        j = (i + 1) % 3
        bm.faces.new((vs[i], vs[j], vs2[j], vs2[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    a._finish(bm, Matrix.Identity(4), needle, None, 0, 1, 0, False, False, 40, 0)
    disc_on(a, p0 + n * 0.003, n, r * 0.09, 0.004, rim, sides=8)
    # ticks
    for k in range(9):
        ang = -0.9 + k * (math.pi + 0.0) / 8 * 1.0
        q = c + n * 0.0165 + (t * math.cos(ang + 0.2) + b * math.sin(ang + 0.2)) * r * 0.86
        disc_on(a, q, n, r * 0.045, 0.002, "Bakelite", sides=6)


def toggle(a, base, colour="Brass"):
    """A chunky toggle switch on a horizontal panel: a brass plate, a bakelite boss, a lever tipped forward."""
    b = Vector(base)
    box(a, (0.05, 0.07, 0.008), b + Vector((0, 0, 0.004)), colour, bevel=0.002)
    a.cyl(0.014, 0.02, tuple(b + Vector((0, 0, 0.008))), colour="Bakelite", sides=8, bevel=0.0)
    a.beam(b + Vector((0, 0, 0.02)), b + Vector((0, 0.03, 0.075)), 0.012, colour=colour, kind='pipe', sides=6)


def lamp_dot(a, centre, normal, r, colour, lit=True):
    disc_on(a, centre, normal, r * 1.35, 0.008, "Brass", sides=12)
    a.lathe([(0.0, 0.0), (r, 0.0), (r * 0.9, r * 0.5), (0.0, r * 0.75)], tuple(Vector(centre) + Vector(normal) * 0.008),
            tuple(math.degrees(v) for v in Vector((0, 0, 1)).rotation_difference(Vector(normal)).to_euler()),
            colour=colour, glow=lit, sides=10)


def plate(a, text, centre, normal_axis, w, h, bg="Brass", ink="WalnutDark", font=co.STENCIL):
    """A small stamped plate (brass by default) with text, on a face: normal_axis is '+y', '-y', '+x' or '-x'."""
    c = Vector(centre)
    frames = {"+y": ((-1, 0, 0), (0, 1, 0)), "-y": ((1, 0, 0), (0, -1, 0)), "+x": ((0, 1, 0), (1, 0, 0)), "-x": ((0, -1, 0), (-1, 0, 0))}
    right, n = (Vector(v) for v in frames[normal_axis])
    size = Vector((abs(right.x) * w + abs(n.x) * 0.012, abs(right.y) * w + abs(n.y) * 0.012, h))
    box(a, tuple(size), c + n * 0.006, bg, bevel=0.003)
    mx, mz = min(0.03, w * 0.08), min(0.02, h * 0.18)
    co.letters(a, [text] if isinstance(text, str) else text, (-w / 2 + mx, -h / 2 + mz, w / 2 - mx, h / 2 - mz),
               tuple(c + n * 0.012), tuple(right), (0, 0, 1), ink, font=font, lift=0.0008, label=str(text))


def station_terminal():
    """Requisitions: a walnut desk with a mustard modesty panel and a chunky cream CRT terminal with an amber screen,
    rotary dials, toggles and a typewriter keyboard. Origin = the TerminalStation group (0, -7.3); the room is +y."""
    a = Asset("cs_terminal", 611)
    # Desk: walnut carcass, mustard front, brass foot rail, a thick walnut top with a rounded front edge.
    span(a, -1.2, 1.2, -0.45, 0.42, 0.08, 1.06, "Walnut", bevel=0.02)
    span(a, -1.06, 1.06, 0.42, 0.45, 0.18, 0.98, "Mustard", bevel=0.01)          # modesty panel
    for z in (0.3, 0.5, 0.7):                                                      # ribbed fluting on the panel
        span(a, -1.06, 1.06, 0.45, 0.458, z - 0.012, z + 0.012, "MustardDeep", bevel=0.0)
    span(a, -1.2, 1.2, -0.45, 0.45, 0.0, 0.08, "WalnutDark", bevel=0.01)          # plinth
    span(a, -1.22, 1.22, 0.45, 0.48, 0.02, 0.06, "Brass", bevel=0.008)           # foot rail
    span(a, -1.26, 1.26, -0.48, 0.5, 1.06, 1.12, "WalnutLight", bevel=0.025)      # top
    plate(a, "REQUISITIONS", (0, 0.458, 0.86), "+y", 1.2, 0.16)
    # CRT terminal: a deep cream housing, rounded screen bezel, amber screen with scan bars and a block cursor.
    span(a, -0.42, 0.42, -0.4, 0.12, 1.12, 1.74, "CreamShade", bevel=0.06)
    span(a, -0.3, 0.3, -0.42, -0.4, 1.2, 1.62, "CreamShade", bevel=0.0) if False else None
    span(a, -0.36, 0.36, 0.12, 0.16, 1.2, 1.68, "Cream", bevel=0.03)              # front bezel
    O, R, U = (0, 0.16, 1.44), (-1, 0, 0), (0, 0, 1)
    co.flat(a, [co.rrect(-0.29, -0.2, 0.29, 0.2, 0.06)], O, R, U, 0.003, "CRTGlass")
    co.flat(a, [co.rrect(-0.27, -0.185, 0.27, 0.185, 0.05)], O, R, U, 0.003 + L, "#4A2E0C", glow=True)
    co.letters(a, ["TALLOW & SONS", "REQUISITIONS", "CREDITS  0420"], (-0.22, -0.02, 0.22, 0.15), O, R, U, "AmberGlow", font=co.PAPER,
               align='LEFT', lead=0.45, lift=0.003 + 2 * L, label="crt", glow=True)
    co.letters(a, ["> PRESS E"], (-0.22, -0.15, 0.02, -0.08), O, R, U, "AmberGlow", font=co.PAPER, align='LEFT', lift=0.003 + 2 * L,
               label="crt2", glow=True)
    co.flat(a, [[(0.05, -0.15), (0.09, -0.15), (0.09, -0.085), (0.05, -0.085)]], O, R, U, 0.003 + 2 * L, "AmberGlow", glow=True)
    span(a, -0.25, 0.25, -0.44, -0.4, 1.3, 1.6, "CreamShade", bevel=0.02)          # the tube's back hump
    for k in range(5):
        span(a, -0.2, 0.2, -0.448, -0.44, 1.36 + k * 0.05, 1.38 + k * 0.05, "WalnutDark", bevel=0.0)   # vents
    plate(a, "T&S", (0.0, 0.16, 1.66), "+y", 0.16, 0.035, bg="Brass")
    # Control deck on the right: a sloped cream panel with two rotary dials and three toggles; a gauge on the left.
    span(a, 0.48, 1.1, -0.3, 0.3, 1.12, 1.22, "Cream", bevel=0.02)
    for x in (0.62, 0.9):
        dial(a, (x, 0.0, 1.22), (0, 0, 1), 0.07, knob=True)
    for k, x in enumerate((0.58, 0.76, 0.94)):
        toggle(a, (x, 0.2, 1.22))
    lamp_dot(a, (1.02, -0.2, 1.22), (0, 0, 1), 0.022, "AmberGlow")
    lamp_dot(a, (0.92, -0.2, 1.22), (0, 0, 1), 0.022, "TealGlow")
    span(a, -1.1, -0.5, -0.38, -0.12, 1.12, 1.52, "Walnut", bevel=0.02)          # gauge cabinet
    dial(a, (-0.8, -0.12, 1.32), (0, 1, 0), 0.11)
    # Keyboard: a walnut tray with three rows of round typewriter keys and a brass space bar.
    span(a, -0.5, 0.5, 0.16, 0.46, 1.12, 1.16, "WalnutDark", bevel=0.015)
    for r_, y in enumerate((0.22, 0.3, 0.38)):
        keys_row(a, -0.42 + r_ * 0.02, y, 1.16, 11, 0.078, 0.026)
    span(a, -0.22, 0.22, 0.42, 0.45, 1.16, 1.18, "Brass", bevel=0.005)
    # Desk clutter: a rubber stamp, a paper tray with forms, a capsule from the tube post.
    span(a, -1.12, -0.7, 0.05, 0.4, 1.12, 1.15, "Brass", bevel=0.005)
    span(a, -1.09, -0.73, 0.08, 0.37, 1.15, 1.175, "Paper", bevel=0.002)
    a.cyl(0.03, 0.06, (-0.6, 0.3, 1.12), colour="WalnutLight", sides=8, bevel=0.0)
    a.cyl(0.02, 0.06, (-0.6, 0.3, 1.18), colour="Bakelite", sides=8, bevel=0.0)
    a.cyl(0.05, 0.22, (1.0, -0.33, 1.12), colour="Brass", sides=12, bevel=0.0)
    a.cyl(0.052, 0.05, (1.0, -0.33, 1.2), colour="Mustard", sides=12, bevel=0.0)
    return a.build(ao=AO, ao_distance=0.4)


def quota_board():
    """The Quota Board on the back wall (0, -7.96, 3.05): a walnut-framed split-flap board. Origin at its centre; faces +y."""
    a = Asset("cs_quota", 612)
    # Kept under the coffer beam (3.68 m): the board's top edge is at 3.05 + 0.56.
    span(a, -1.6, 1.6, -0.06, 0.04, -0.6, 0.5, "Walnut", bevel=0.03)
    span(a, -1.48, 1.48, 0.04, 0.05, -0.5, 0.42, "Bakelite", bevel=0.0)
    span(a, -1.62, 1.62, -0.06, 0.08, 0.48, 0.56, "Brass", bevel=0.01)             # brass crown
    span(a, -1.62, 1.62, -0.06, 0.08, -0.64, -0.58, "Brass", bevel=0.01)
    co.letters(a, ["TALLOW & SONS  /  CYCLE QUOTA"], (-1.3, 0.3, 1.3, 0.38), (0, 0.05, 0), (-1, 0, 0), (0, 0, 1), "CreamShade",
               lift=0.001, label="q")

    def flaps(text, x0, z, w, h, gap=0.012, ink="Cream", tile="#2A2320"):
        for k, ch in enumerate(text):
            x = x0 + k * (w + gap)
            if ch == " ":
                continue
            span(a, -(x + w), -x, 0.05, 0.075, z - h / 2, z + h / 2, tile, bevel=0.006)
            span(a, -(x + w), -x, 0.075, 0.078, z - 0.004, z + 0.004, "#120E0C", bevel=0.0)   # the split
            co.letters(a, [ch], (x + 0.012, z - h / 2 + 0.02, x + w - 0.012, z + h / 2 - 0.02), (0, 0.078, 0), (-1, 0, 0), (0, 0, 1),
                       ink, lift=0.001, label="f" + ch)

    if co.GAME:   # the game prints the quota, days and slogan itself on the dark panel (ContractMonitor): no flaps, no lamps
        return a.build(ao=AO, ao_distance=0.3)
    flaps("0420", -1.38, 0.03, 0.17, 0.3, ink="MustardLight")
    co.letters(a, ["/"], (-0.62, -0.09, -0.5, 0.15), (0, 0.078, 0), (-1, 0, 0), (0, 0, 1), "CreamShade", lift=0.001, label="slash")
    flaps("0650", -0.46, 0.03, 0.17, 0.3)
    flaps("DAY", 0.42, 0.08, 0.11, 0.2, ink="Cream")
    co.letters(a, ["PAID"], (-1.2, -0.36, -0.8, -0.24), (0, 0.078, 0), (-1, 0, 0), (0, 0, 1), "CreamShade", font=co.PAPER,
               lift=0.001, label="paid")
    co.letters(a, ["QUOTA"], (-0.3, -0.36, 0.1, -0.24), (0, 0.078, 0), (-1, 0, 0), (0, 0, 1), "CreamShade", font=co.PAPER,
               lift=0.001, label="cq")
    for k in range(3):   # the shift lamps: day 1 of 3 lit
        lamp_dot(a, (-(0.52 + k * 0.28), 0.05, -0.22), (0, 1, 0), 0.05, "AmberGlow" if k < 1 else "#5A3A14", lit=k < 1)
    return a.build(ao=AO, ao_distance=0.3)


def station_chute(top=4.0):
    """The Intake: a pneumatic tube station. Origin = DepositChute (-4.3, -7.1); the room is +y. Walnut cabinet with brass
    corners and an orange hatch; three brass tubes with glass sections rise into the ceiling (a capsule in one)."""
    a = Asset("cs_chute", 613)
    span(a, -1.0, 1.0, -0.55, 0.55, 0.0, 0.1, "WalnutDark", bevel=0.01)
    span(a, -1.0, 1.0, -0.55, 0.55, 0.1, 1.3, "Walnut", bevel=0.03)
    span(a, -1.04, 1.04, -0.58, 0.58, 1.3, 1.4, "Brass", bevel=0.02)
    for sx in (-1, 1):
        span(a, sx * 1.0 - 0.05, sx * 1.0 + 0.05, 0.5, 0.6, 0.1, 1.3, "Brass", bevel=0.01)       # brass corner posts
    # The hatch: an orange rounded door in a brass frame, with a big brass pull handle and a small window.
    O, R, U = (0, 0.55, 0), (-1, 0, 0), (0, 0, 1)
    span(a, -0.62, 0.62, 0.55, 0.58, 0.32, 1.16, "Brass", bevel=0.01)
    span(a, -0.56, 0.56, 0.58, 0.62, 0.38, 1.1, "BurntOrange", bevel=0.03)
    span(a, -0.4, 0.4, 0.62, 0.635, 0.42, 0.5, "OrangeDeep", bevel=0.0)
    a.beam((-0.32, 0.68, 0.98), (0.32, 0.68, 0.98), 0.045, colour="Brass", kind='pipe', sides=8)
    for sx in (-1, 1):
        a.beam((sx * 0.32, 0.62, 0.98), (sx * 0.32, 0.68, 0.98), 0.04, colour="Brass", kind='pipe', sides=8)
    co.letters(a, ["INTAKE"], (-0.38, 0.72, 0.38, 0.86), (0, 0.62, 0), R, U, "Cream", lift=0.001, label="intake")
    plate(a, ["ALL COMPANY PROPERTY", "IS RETURNED"], (0, 0.55, 0.2), "+y", 0.9, 0.11, font=co.PAPER)
    # Pressure gauge and the READY / SENDING lamps on the cap.
    dial(a, (0.78, 0.6, 1.0), (0, 1, 0), 0.1)
    lamp_dot(a, (0.72, 0.3, 1.4), (0, 0, 1), 0.035, "AmberGlow")
    lamp_dot(a, (0.86, 0.3, 1.4), (0, 0, 1), 0.035, "TealGlow")
    # The manifold and the tubes: a brass drum on the cap, three tubes up to the ceiling (z 4.0 at the root's height 0).
    span(a, -0.8, 0.5, -0.42, -0.02, 1.4, 1.62, "BrassDark", bevel=0.04)
    for k, x in enumerate((-0.6, -0.15, 0.3)):
        y = -0.22
        a.cyl(0.125, 0.08, (x, y, 1.62), colour="Brass", sides=14, bevel=0.0)
        a.cyl(0.1, 0.55, (x, y, 1.7), colour="Brass", sides=14, bevel=0.0)
        a.cyl(0.12, 0.06, (x, y, 2.25), colour="BrassLight", sides=14, bevel=0.0)
        a.cyl(0.095, 0.7, (x, y, 2.31), colour="GlassGlint", sides=14, bevel=0.0)         # the glass section
        a.cyl(0.12, 0.06, (x, y, 3.01), colour="BrassLight", sides=14, bevel=0.0)
        a.cyl(0.1, top - 3.07, (x, y, 3.07), colour="Brass", sides=14, bevel=0.0)
        a.cyl(0.14, 0.05, (x, y, top - 0.05), colour="BrassDark", sides=14, bevel=0.0)   # ceiling collar
        for zz in (1.95, 3.45):
            a.cyl(0.108, 0.03, (x, y, zz), colour="BrassDark", sides=14, bevel=0.0)
        if k == 1:   # a mustard capsule riding up the glass
            a.lathe([(0.0, 2.45), (0.06, 2.47), (0.075, 2.52), (0.075, 2.8), (0.06, 2.85), (0.0, 2.87)], (x, y, 0),
                    colour="Mustard", sides=12) if False else a.lathe([(0.0, 0.0), (0.06, 0.02), (0.075, 0.07), (0.075, 0.33), (0.06, 0.38), (0.0, 0.4)],
                                                                      (x, y, 2.48), colour="Mustard", sides=12)
    return a.build(ao=AO, ao_distance=0.4)


def station_lever():
    """Launch lever pedestal: origin = LaunchLever (3.6, 6.4); the room is -y. The handle is a separate model."""
    a = Asset("cs_lever", 614)
    span(a, -0.38, 0.38, -0.38, 0.38, 0.0, 0.1, "WalnutDark", bevel=0.01)
    span(a, -0.33, 0.33, -0.33, 0.33, 0.1, 0.94, "Walnut", bevel=0.04)
    for z in (0.18, 0.86):
        span(a, -0.345, 0.345, -0.345, 0.345, z - 0.025, z + 0.025, "Brass", bevel=0.01)
    span(a, -0.4, 0.4, -0.4, 0.4, 0.94, 1.0, "Brass", bevel=0.02)
    span(a, -0.07, 0.07, -0.26, 0.26, 1.0, 1.012, "Bakelite", bevel=0.0)            # the slot
    for k, y in enumerate((-0.24, 0.24)):
        co.letters(a, ["LAND" if k == 0 else "LAUNCH"], (-0.2, -0.03, 0.2, 0.03), (0.23, y, 1.012), (0, 1, 0) if False else (1, 0, 0), (0, 1, 0),
                   "WalnutDark", font=co.STENCIL, lift=0.0008, label="ll") if False else None
    plate(a, "LAUNCH", (0, -0.33, 0.62), "-y", 0.46, 0.14)
    lamp_dot(a, (-0.18, -0.33, 0.42), (0, -1, 0), 0.03, "GreenLamp")
    lamp_dot(a, (0.18, -0.33, 0.42), (0, -1, 0), 0.03, "RedLamp", lit=False)
    return a.build(ao=AO, ao_distance=0.3)


def station_lever_handle():
    """Origin = the pivot (base of the arm, 1.0 m up at the pedestal top); points up; swings about x in the game."""
    a = Asset("cs_lever_handle", 615)
    a.cyl(0.075, 0.1, (0, 0, -0.02), colour="BrassDark", sides=12, bevel=0.0)
    a.cyl(0.03, 0.62, (0, 0, 0.05), colour="Brass", sides=10, bevel=0.0)
    a.cyl(0.036, 0.04, (0, 0, 0.3), colour="BrassLight", sides=10, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.06, 0.01), (0.095, 0.08), (0.095, 0.12), (0.07, 0.19), (0.0, 0.21)], (0, 0, 0.64), colour="RustRed", sides=14)
    return a.build(ao=AO, ao_distance=0.15)


def station_clock():
    """The Shift Clock: origin = ShiftClock (5.92, 4.2) on the right wall, facing -x. A walnut panel with a mid-century
    starburst clock above a row of four nixie tubes."""
    a = Asset("cs_clock", 616)
    span(a, -0.06, 0.08, -0.7, 0.7, 1.08, 2.66, "Walnut", bevel=0.03)

    # Starburst clock: brass rays round a cream face, walnut hands at 4 o'clock.
    c = Vector((-0.07, 0.0, 2.18))
    n = Vector((-1, 0, 0))
    for k in range(12):
        ang = 2 * math.pi * k / 12
        d = Vector((0, math.cos(ang), math.sin(ang)))
        ln = 0.42 if k % 3 == 0 else 0.34
        a.beam(c + d * 0.27, c + d * ln, 0.022 if k % 3 == 0 else 0.014, colour="Brass", kind='box', bevel=0.0)
        disc_on(a, c + d * ln + n * 0.0, n, 0.03 if k % 3 == 0 else 0.018, 0.02, "BrassLight", sides=8)
    disc_on(a, c, n, 0.27, 0.03, "Brass", sides=24)
    disc_on(a, c + n * 0.03, n, 0.24, 0.006, "CreamLight", sides=24)
    for k in range(12):
        ang = 2 * math.pi * k / 12
        d = Vector((0, math.cos(ang), math.sin(ang)))
        disc_on(a, c + n * 0.036 + d * 0.2, n, 0.016 if k % 3 else 0.024, 0.003, "WalnutDark", sides=6)
    p0 = c + n * 0.042
    for ang, ln, w in ((math.radians(90 - 120), 0.12, 0.018), (math.radians(90), 0.19, 0.012)):   # hour hand at 4, minute at 12
        d = Vector((0, math.cos(ang), math.sin(ang)))
        side = n.cross(d).normalized() * w
        bm = bmesh.new()
        pts = [p0 - side, p0 + d * ln, p0 + side, p0 - d * 0.03]
        vs = [bm.verts.new(p) for p in pts]
        vs2 = [bm.verts.new(p + n * 0.004) for p in pts]
        bm.faces.new(vs)
        bm.faces.new(list(reversed(vs2)))
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((vs[i], vs[j], vs2[j], vs2[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        a._finish(bm, Matrix.Identity(4), "WalnutDark", None, 0, 1, 0, False, False, 40, 0)
        p0 = p0 + n * 0.005
    disc_on(a, p0, n, 0.02, 0.005, "RustRed", sides=8)
    # Nixie tubes: a walnut-and-brass base, four glass tubes with glowing orange digits.
    span(a, -0.16, -0.06, -0.5, 0.5, 1.36, 1.46, "Brass", bevel=0.015)
    digits = "0400"
    for k, ch in enumerate(digits):
        y = 0.36 - k * 0.24 - (0.04 if k >= 2 else 0.0)   # first digit at +y: the viewer faces +x, so +y is on the left
        a.cyl(0.085, 0.3, (-0.16, y, 1.46), colour="#2A1C12", sides=12, bevel=0.0)          # the tube, dark inside
        a.lathe([(0.088, 0.0), (0.07, 0.05), (0.0, 0.07)], (-0.16, y, 1.76), colour="GlassGlint", sides=12)   # domed top
        a.cyl(0.092, 0.03, (-0.16, y, 1.46), colour="BrassDark", sides=12, bevel=0.0)        # brass socket ring
        co.letters(a, [ch], (-0.05, 0.06, 0.05, 0.25), (-0.246, y, 1.46), (0, -1, 0), (0, 0, 1), "Exhaust", lift=0.0,
                   label="nixie" + str(k), glow=True)
    for z in (1.58, 1.68):   # the colon
        disc_on(a, (-0.06, -0.02, z), (-1, 0, 0), 0.014, 0.004, "Exhaust", sides=6, glow=True)
    plate(a, "SHIFT CLOCK", (-0.06, 0.0, 1.22 + 0.0), "-x", 0.6, 0.0001 + 0.06) if False else None
    plate(a, "SHIFT CLOCK", (-0.06, 0.0, 1.22), "-x", 0.62, 0.1)
    return a.build(ao=AO, ao_distance=0.3)


def station_navtable():
    """Nav table: origin = StarMap (-3.6, 6.4). A walnut cabinet with a teal felt top and a brass orrery (the planets in
    company colours; the next planet's coordinates are what the crew earns)."""
    a = Asset("cs_navtable", 617)
    span(a, -0.8, 0.8, -0.6, 0.6, 0.0, 0.08, "WalnutDark", bevel=0.01)
    span(a, -0.74, 0.74, -0.54, 0.54, 0.08, 0.82, "Walnut", bevel=0.03)
    for sx in (-1, 1):   # tapered mid-century legs at the corners (proud of the cabinet)
        for sy in (-1, 1):
            a.cyl(0.05, 0.82, (sx * 0.72, sy * 0.52, 0.0), colour="WalnutLight", sides=8, radius2=0.04, bevel=0.0)
    span(a, -0.84, 0.84, -0.64, 0.64, 0.82, 0.9, "WalnutLight", bevel=0.025)
    span(a, -0.7, 0.7, -0.5, 0.5, 0.9, 0.912, "Felt" if False else "TealDeep", bevel=0.0)
    for y in (-0.53, 0.53):
        span(a, -0.78, 0.78, y - 0.012, y + 0.012, 0.9, 0.916, "Brass", bevel=0.0)
    plate(a, "NAV", (0, -0.6, 0.55), "-y", 0.34, 0.12)
    # Orrery: brass column, the sun (amber glow), two tilted rings, five planets.
    c = Vector((0, 0, 1.36))
    a.cyl(0.16, 0.03, (0, 0, 0.912), colour="Brass", sides=14, bevel=0.0)
    a.cyl(0.025, 0.42, (0, 0, 0.94), colour="Brass", sides=8, bevel=0.0)
    hp_ball = lambda p, r, colour, glow=False: a.lathe([(0.0, -r), (r * 0.72, -r * 0.7), (r, 0.0), (r * 0.72, r * 0.7), (0.0, r)],
                                                       tuple(p), colour=colour, sides=12, glow=glow)
    hp_ball(c, 0.09, "AmberGlow", True)
    for R_, tilt in ((0.3, 12), (0.46, -8)):
        co.ring_tube(a, tuple(c), R_, 0.008, "Brass", axis=(math.sin(math.radians(tilt)), 0, math.cos(math.radians(tilt))), sides=28, tsides=6)
    for k, (R_, ang, r, colour) in enumerate(((0.3, 30, 0.035, "TealLight"), (0.3, 200, 0.03, "RustRed"), (0.46, 100, 0.05, "Mustard"),
                                               (0.46, 260, 0.04, "BurntOrange"), (0.46, 340, 0.03, "Cream"))):
        t = math.radians(ang)
        tilt = math.radians(12 if R_ < 0.4 else -8)
        p = c + Vector((math.cos(t) * R_ * math.cos(tilt), math.sin(t) * R_, -math.cos(t) * R_ * math.sin(tilt)))
        hp_ball(p, r, colour)
    # A dividers-and-chart: a cream chart sheet and brass dividers lying on the felt.
    span(a, 0.3, 0.64, -0.42, -0.14, 0.912, 0.916, "Paper", bevel=0.0)
    a.beam((0.36, -0.2, 0.922), (0.58, -0.36, 0.922), 0.008, colour="Brass", kind='box', bevel=0.0)
    a.beam((0.36, -0.2, 0.93), (0.6, -0.26, 0.93), 0.008, colour="Brass", kind='box', bevel=0.0)
    return a.build(ao=AO, ao_distance=0.3)


def noticeboard():
    """Origin = NoticeBoard (-3.95, 7.97, 3.08); 3.8 x 1.7; faces -y (into the room). Walnut frame, cork, a mustard header,
    the welcome sheet, the Crew of the Month frame (six faded photos) and two memos."""
    a = Asset("cs_noticeboard", 618)
    span(a, -1.9, 1.9, -0.0, 0.05, -0.85, 0.85, "Cork", bevel=0.0)
    for (x0, x1, z0, z1) in ((-1.98, 1.98, 0.85, 0.97), (-1.98, 1.98, -0.97, -0.85), (-1.98, -1.86, -0.85, 0.85), (1.86, 1.98, -0.85, 0.85)):
        span(a, x0, x1, -0.04, 0.05, z0, z1, "Walnut", bevel=0.015)
    span(a, -1.98, 1.98, -0.05, 0.05, 0.97, 1.0, "Brass", bevel=0.005)
    O, R, U = (0, 0.0, 0), (1, 0, 0), (0, 0, 1)   # front face is -y: right = +x, up = +z -> normal -y
    # Header strip
    span(a, -1.84, 1.84, -0.012, 0.0, 0.62, 0.83, "Mustard", bevel=0.0)
    co.letters(a, ["NOTICES & ANNOUNCEMENTS"], (-1.6, 0.66, 1.6, 0.8), (0, -0.012, 0), R, U, "WalnutDark", lift=0.001, label="hdr")

    def sheet(x0, z0, x1, z1, colour="Paper", tilt=0.0, layer=1):
        span(a, x0, x1, -0.003 - 0.003 * layer, -0.0005 - 0.003 * (layer - 1), z0, z1, colour, bevel=0.0)
        return -0.003 - 0.003 * layer

    def pin(x, z, y, colour="RustRed"):
        a.lathe([(0.0, 0.0), (0.022, 0.0), (0.018, 0.02), (0.0, 0.026)], (x, y, z), (90, 0, 0), colour=colour, sides=8)

    # Welcome sheet (Mr. Wick's induction): typed, Special Elite.
    y = sheet(-1.75, -0.78, -0.25, 0.55)
    co.letters(a, ["MR. WICK SAYS:", "WELCOME ABOARD!"], (-1.68, 0.3, -0.32, 0.5), (0, y, 0), R, U, "Teal", lift=0.0008, label="w1")
    co.letters(a, ["1. LAND. HUNT. HAUL.", "2. SELL AT THE INTAKE.", "3. MEET THE QUOTA.", "4. BACK BY 04:00.", "   THE SHIP DOES NOT WAIT."],
               (-1.68, -0.62, -0.32, 0.22), (0, y, 0), R, U, "WalnutDark", font=co.PAPER, align='LEFT', lead=0.5, lift=0.0008, label="w2")
    pin(-1.0, 0.5, y - 0.001)
    # Crew of the Month: a walnut frame with six faded photos (sepia head-and-shoulders), a brass label.
    span(a, -0.1, 1.2, -0.035, -0.0, -0.6, 0.5, "WalnutLight", bevel=0.01)
    span(a, -0.04, 1.14, -0.04, -0.035, -0.54, 0.44, "CreamLight", bevel=0.0)
    co.letters(a, ["CREW OF THE MONTH"], (0.0, 0.31, 1.1, 0.41), (0, -0.04, 0), R, U, "RustRed", lift=0.0008, label="cotm")
    for k in range(6):
        px = 0.04 + (k % 3) * 0.36
        pz = -0.48 + (1 - k // 3) * 0.38
        span(a, px, px + 0.3, -0.043, -0.04, pz, pz + 0.32, hp.mix("#B49E78", "#D6C7A6", 0.1 * k), bevel=0.0)
        co.flat(a, [co.disc(px + 0.15, pz + 0.2, 0.055, 10), co.rrect(px + 0.06, pz + 0.02, px + 0.24, pz + 0.13, 0.04, 2)],
                (0, -0.043, 0), R, U, 0.0008, hp.mix("#7A6448", "#A08A66", 0.12 * k))
    # Memos
    y = sheet(1.3, -0.1, 1.78, 0.52, colour="CreamLight")
    co.letters(a, ["MEMO", "QUOTA", "RAISED", "x1.9"], (1.34, 0.0, 1.74, 0.46), (0, y, 0), R, U, "RustRed", font=co.PAPER, lead=0.3,
               lift=0.0008, label="memo")
    pin(1.54, 0.47, y - 0.001, "Teal")
    y = sheet(1.28, -0.78, 1.8, -0.2, colour="#E9C98A")
    co.letters(a, ["NIGHT SHIFT", "PAYS", "HAZARD PAY!"], (1.32, -0.7, 1.76, -0.28), (0, y, 0), R, U, "WalnutDark", font=co.PAPER, lead=0.3,
               lift=0.0008, label="memo2")
    pin(1.54, -0.25, y - 0.001)
    return a.build(ao=AO, ao_distance=0.2)


def lockers():
    """Crew lockers on the right wall: origin = Lockers (5.72, -3), floor at 0.045. Seven olive lockers, fronts face -x,
    walnut plinth and crown, brass vents, handles and name-card holders."""
    a = Asset("cs_lockers", 619)
    span(a, -0.28, 0.28, -2.625, 2.625, 0.0, 0.1, "WalnutDark", bevel=0.01)
    span(a, -0.3, 0.28, -2.65, 2.65, 2.0, 2.08, "WalnutLight", bevel=0.02)
    for i in range(7):
        y = -2.25 + i * 0.75
        c = "Olive" if i % 2 == 0 else "OliveLight"
        span(a, -0.27, 0.27, y - 0.37, y + 0.37, 0.1, 2.0, c, bevel=0.02)
        for k in range(5):   # vents
            span(a, -0.278, -0.27, y - 0.18, y + 0.18, 1.7 + k * 0.045, 1.72 + k * 0.045, "OliveDeep", bevel=0.0)
        span(a, -0.285, -0.27, y - 0.13, y + 0.13, 1.42, 1.52, "Brass", bevel=0.004)          # name card holder
        span(a, -0.29, -0.285, y - 0.11, y + 0.11, 1.435, 1.505, "Paper", bevel=0.0)
        a.beam((-0.3, y + 0.24, 0.95), (-0.3, y + 0.24, 1.18), 0.025, colour="Brass", kind='pipe', sides=8)
        for z in (0.95, 1.18):
            a.beam((-0.27, y + 0.24, z), (-0.3, y + 0.24, z), 0.02, colour="Brass", kind='pipe', sides=6)
        co.letters(a, [str(i + 1)], (-0.06, 0.28, 0.06, 0.4), (-0.27, y, 0), (0, -1, 0), (0, 0, 1), "Cream", lift=0.001, label="n")
    return a.build(ao=AO, ao_distance=0.3)


def jump_seats():
    """Three fold-down seats on the left wall (x -6.0, facing +x) at y 0.6 / 1.35 / 2.1: walnut backs, mustard cushions."""
    a = Asset("cs_seats", 620)
    span(a, -6.0, -5.97, 0.22, 2.48, 0.3, 1.75, "WalnutDark", bevel=0.0)
    for y in (0.6, 1.35, 2.1):
        span(a, -5.97, -5.88, y - 0.3, y + 0.3, 0.55, 1.6, "Walnut", bevel=0.03)
        span(a, -5.88, -5.8, y - 0.26, y + 0.26, 0.9, 1.5, "Mustard", bevel=0.04)
        span(a, -5.88, -5.4, y - 0.28, y + 0.28, 0.42, 0.52, "Mustard", bevel=0.04)
        for sy in (-1, 1):
            a.beam((-5.9, y + sy * 0.29, 0.9), (-5.45, y + sy * 0.29, 0.47), 0.025, colour="Brass", kind='pipe', sides=6)
        span(a, -5.8, -5.785, y - 0.02, y + 0.02, 0.9, 1.5, "LeatherDark", bevel=0.0)       # strap
        span(a, -5.79, -5.775, y - 0.04, y + 0.04, 1.15, 1.22, "Brass", bevel=0.0)          # buckle
    return a.build(ao=AO, ao_distance=0.3)


CRATE_SPOTS = ((-5.0, 3.2, 0.04, 1.0, 0), (-4.9, -4.6, 0.05, 0.9, 8), (-3.5, -4.9, 0.05, 0.75, -6), (-4.95, -4.55, 0.95, 0.7, 20))


def crates(spots=CRATE_SPOTS, name="cs_crates"):
    a = Asset(name, 621)
    for (x, y, z, s, yaw) in spots:
        r = math.radians(yaw)
        m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(r, 4, 'Z')
        n0 = len(a.parts)
        a.box((s, s, s * 0.8), (0, 0, s * 0.4), colour="WalnutLight", bevel=0.03)
        for zz in (0.08, s * 0.72):
            a.box((s + 0.02, s + 0.02, 0.06), (0, 0, zz), colour="Walnut", bevel=0.01)
        a.box((s * 0.5, 0.004, s * 0.3), (0, -s / 2 - 0.004, s * 0.42), colour="Mustard", bevel=0.0)
        for p in a.parts[n0:]:
            p.data.transform(m)
        co.letters(a, ["T&S"], (-s * 0.2, s * 0.3, s * 0.2, s * 0.54), tuple(m @ Vector((0, -s / 2 - 0.008, 0))),
                   tuple(Matrix.Rotation(r, 3, 'Z') @ Vector((1, 0, 0))), (0, 0, 1), "WalnutDark", lift=0.0, label="crate")
    return a.build(ao=AO, ao_distance=0.4)


def ship_door():
    """The door: origin = its centre (0, 8.2, 1.5); 3 x 3 x 0.28. Teal, a round brass porthole, brass kick plate, the crew
    number plate ("7" stencilled over a painted-out "6") on the outside."""
    a = Asset("cs_door", 622)
    span(a, -1.5, 1.5, -0.14, 0.14, -1.5, 1.5, "Teal", bevel=0.04)
    span(a, -0.012, 0.012, -0.15, 0.15, -1.45, 1.45, "TealDeep", bevel=0.0)         # the leaves' meeting line
    for sy in (-1, 1):
        span(a, -1.46, 1.46, sy * 0.14, sy * 0.155, -1.46, -1.06, "Brass", bevel=0.006)
        span(a, -1.46, 1.46, sy * 0.14, sy * 0.15, 1.12, 1.2, "Mustard", bevel=0.0)
        for sx in (-1, 1):
            n = Vector((0, sy, 0))
            disc_on(a, (sx * 0.62, sy * 0.14, 0.45), n, 0.3, 0.03, "Brass", sides=20)
            disc_on(a, (sx * 0.62, sy * 0.17, 0.45), n, 0.24, 0.004, "Glass", sides=20)
            span(a, sx * 0.62 - 0.14, sx * 0.62 + 0.05, sy * 0.174 - 0.002, sy * 0.176, 0.52, 0.56, "GlassGlint", bevel=0.0)
            a.beam((sx * 0.16, sy * 0.2, -0.3), (sx * 0.16, sy * 0.2, 0.3), 0.04, colour="Brass", kind='pipe', sides=8)
            for z in (-0.3, 0.3):
                a.beam((sx * 0.16, sy * 0.14, z), (sx * 0.16, sy * 0.2, z), 0.03, colour="Brass", kind='pipe', sides=6)
    # Crew plate (outside, +y): cream, CREW, a painted-out 6 (a cream patch) and the stencilled 7.
    span(a, 0.4, 1.3, 0.14, 0.152, -0.85, -0.2, "Cream", bevel=0.004)
    co.letters(a, ["CREW"], (-1.25, -0.42, -0.45, -0.28), (0, 0.152, 0), (-1, 0, 0), (0, 0, 1), "WalnutDark", lift=0.0008, label="crew")
    co.letters(a, ["6"], (-1.0, -0.8, -0.7, -0.45), (0, 0.152, 0), (-1, 0, 0), (0, 0, 1), "#C9B892", lift=0.0008, label="six")
    co.flat(a, [[(-1.04, -0.82), (-0.66, -0.82), (-0.66, -0.43), (-1.04, -0.43)]], (0, 0.152, 0), (-1, 0, 0), (0, 0, 1), 0.0008 + L,
            "CreamShade")
    co.letters(a, ["7"], (-1.02, -0.8, -0.68, -0.45), (0, 0.152, 0), (-1, 0, 0), (0, 0, 1), "RustRed", lift=0.0008 + 2 * L, label="seven")
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# Exterior, variant A: "Civic" (Brutalist monolith)
# =================================================================================================================

def mr_wick_mural(a, origin, right, up, x0, z0, height, palette=wa.COLOUR, pose="wave"):
    art = wa.figure(pose)
    art.items = [it for it in art.items if it[1] != "shade"]   # painted on the hull: flat colours, no print dots
    bx0, by0, bx1, by1 = art.bounds()
    s = height / (by1 - by0)
    at = (x0 - bx0 * s, z0 - by0 * s)
    x1 = x0 + (bx1 - bx0) * s
    # A sunburst badge behind him (like the posters), so his cream body reads against a cream wall.
    cx, cz, r = (x0 + x1) / 2, z0 + height * 0.5, height * 0.47
    co.flat(a, [co.disc(cx, cz, r, 40)], origin, right, up, L, "Mustard")
    rays = []
    for i in range(0, 24, 2):
        t0, t1 = 2 * math.pi * i / 24, 2 * math.pi * (i + 1) / 24
        rays.append([(cx, cz), (cx + math.cos(t0) * r * 0.94, cz + math.sin(t0) * r * 0.94), (cx + math.cos(t1) * r * 0.94, cz + math.sin(t1) * r * 0.94)])
    co.flat(a, rays, origin, right, up, L * 2, "MustardLight")
    art_on(a, art, palette, origin, right, up, at, s, 3)
    return (cx - r, z0, cx + r, z0 + height)


def brand_mark(a, origin, right, up, cx, cz, r, lift0=0.0):
    """The Tallow & Sons mark: a mustard disc in a burnt-orange ring with 'T&S' (stencil), a flame notch on top."""
    co.flat(a, [co.disc(cx, cz, r, 32)], origin, right, up, lift0 + L, "BurntOrange")
    co.flat(a, [co.disc(cx, cz, r * 0.84, 32)], origin, right, up, lift0 + 2 * L, "Mustard")
    flame = [(cx, cz + r * 1.32), (cx - r * 0.16, cz + r * 1.02), (cx - r * 0.12, cz + r * 0.9), (cx + r * 0.12, cz + r * 0.9),
             (cx + r * 0.16, cz + r * 1.02)]
    co.flat(a, [wa.ccw(flame)], origin, right, up, lift0 + L, "BurntOrange")
    co.letters(a, ["T&S"], (cx - r * 0.62, cz - r * 0.36, cx + r * 0.62, cz + r * 0.36), origin, right, up, "WalnutDark",
               lift=lift0 + 3 * L, label="mark")


def board_wall(a, u0, u1, z0, z1, place, colours=("ConcreteLight", "#B3AA98", "#9C9483"), h=0.3):
    """Board-formed concrete: horizontal boards, each a slightly different warm grey, bevelled so the joints read."""
    rng = a.rng
    z = z0
    while z < z1 - 0.01:
        zt = min(z1, z + h)
        c = hp.mix(colours[0], colours[1 + int(rng.random() * 2)], rng.uniform(0.15, 0.65))
        place(u0, u1, z, zt, c)
        z = zt


def hull_A():
    a = Asset("cs_hull_A", 631)
    # Plinth: a dark concrete base course, slightly proud, round the whole hull (split at the door).
    def plinth(x0, x1, y0, y1):
        span(a, x0, x1, y0, y1, 0.0, 0.62, "ConcreteDeep", bevel=0.03)
    plinth(-6.55, 6.55, -8.55, -8.1)
    plinth(-6.55, -6.1, -8.1, 8.1)
    plinth(6.1, 6.55, -8.1, 8.1)
    plinth(-6.55, -1.95, 8.1, 8.55)
    plinth(1.95, 6.55, 8.1, 8.55)
    # Accent bands above the plinth (mustard / burnt orange / rust), all round.
    def bands(place):
        for z0, z1, c in ((0.66, 0.84, "Mustard"), (0.88, 1.02, "BurntOrange"), (1.06, 1.16, "RustRed")):
            place(z0, z1, c)
    bands(lambda z0, z1, c: span(a, -6.43, 6.43, -8.43, -8.1, z0, z1, c, bevel=0.0))
    bands(lambda z0, z1, c: span(a, -6.43, -6.1, -8.1, 8.1, z0, z1, c, bevel=0.0))
    bands(lambda z0, z1, c: span(a, 6.1, 6.43, -8.1, 8.1, z0, z1, c, bevel=0.0))
    bands(lambda z0, z1, c: span(a, -6.43, -1.95, 8.1, 8.43, z0, z1, c, bevel=0.0))
    bands(lambda z0, z1, c: span(a, 1.95, 6.43, 8.1, 8.43, z0, z1, c, bevel=0.0))
    span(a, -6.4, 6.4, -8.4, 8.4, 0.62, 0.66, "ConcreteDark", bevel=0.0) if False else None
    # Board-formed walls (the skin between the cladding and the outside face).
    board_wall(a, 0, 0, 1.2, 4.2, lambda u0, u1, z0, z1, c: span(a, -6.4, 6.4, -8.4, -8.1, z0, z1, c, bevel=0.02))
    board_wall(a, 0, 0, 1.2, 4.2, lambda u0, u1, z0, z1, c: span(a, -6.4, -6.1, -8.1, 8.1, z0, z1, c, bevel=0.02))
    board_wall(a, 0, 0, 1.2, 4.2, lambda u0, u1, z0, z1, c: span(a, 6.1, 6.4, -8.1, 8.1, z0, z1, c, bevel=0.02))
    board_wall(a, 0, 0, 1.2, 4.2, lambda u0, u1, z0, z1, c: span(a, -6.4, -1.95, 8.1, 8.4, z0, z1, c, bevel=0.02))
    board_wall(a, 0, 0, 1.2, 4.2, lambda u0, u1, z0, z1, c: span(a, 1.95, 6.4, 8.1, 8.4, z0, z1, c, bevel=0.02))
    board_wall(a, 0, 0, 3.3, 4.2, lambda u0, u1, z0, z1, c: span(a, -1.95, 1.95, 8.1, 8.4, z0, z1, c, bevel=0.02))
    # Door portal: a deep concrete frame round the opening, a cantilevered porch canopy with downlights.
    for sx in (-1, 1):
        span(a, sx * 1.5, sx * 1.95, 8.1, 8.75, 0.0, 3.3, "ConcreteLight", bevel=0.04) if sx > 0 else span(a, -1.95, -1.5, 8.1, 8.75, 0.0, 3.3, "ConcreteLight", bevel=0.04)
    span(a, -1.5, 1.5, 8.1, 8.75, 3.0, 3.3, "ConcreteLight", bevel=0.04)
    span(a, -2.15, 2.15, 8.4, 10.0, 3.3, 3.6, "ConcreteLight", bevel=0.05)
    for z0, z1, c in ((3.36, 3.44, "Mustard"), (3.46, 3.54, "BurntOrange")):
        span(a, -2.17, 2.17, 9.98, 10.03, z0, z1, c, bevel=0.0)
    for x in (-1.6, 0.0, 1.6):
        disc_on(a, (x, 9.35, 3.3), (0, 0, -1), 0.14, 0.02, "LampWarm", sides=14, glow=True)
    # Threshold: a low brass-edged step plate outside the door (under 4 cm: the player walks over it).
    span(a, -1.5, 1.5, 8.4, 9.6, 0.0, 0.035, "ConcreteDark", bevel=0.01)
    span(a, -1.52, 1.52, 9.6, 9.66, 0.0, 0.035, "Brass", bevel=0.005)
    # Fins on the back half of each side (Brutalist rhythm), clear of the lettering.
    for sx in (-1, 1):
        for y in (-7.6, -5.9, -4.2, -2.5):
            x0, x1 = (6.4, 6.78) if sx > 0 else (-6.78, -6.4)
            span(a, x0, x1, y - 0.16, y + 0.16, 0.62, 4.2, "ConcreteLight", bevel=0.03)
    # Roof slab: thick, overhanging, with a mustard fascia band and a darker soffit.
    span(a, -6.4, 6.4, -8.4, 8.4, 4.2, 4.24, "ConcreteDark", bevel=0.0) if False else None
    span(a, -6.95, 6.95, -8.95, 8.95, 4.2, 4.78, "ConcreteLight", bevel=0.06)
    for (x0, x1, y0, y1) in ((-6.98, 6.98, 8.95, 8.98), (-6.98, 6.98, -8.98, -8.95), (-6.98, -6.95, -8.95, 8.95), (6.95, 6.98, -8.95, 8.95)):
        span(a, x0, x1, y0, y1, 4.4, 4.58, "Mustard", bevel=0.0)
    # The bridge: a raised block at the front with a walnut-and-brass ribbon window wrapping three sides.
    span(a, -3.4, 3.4, 4.2, 8.6, 4.78, 5.2, "ConcreteLight", bevel=0.04)
    span(a, -3.4, 3.4, 4.2, 8.6, 5.2, 5.26, "Walnut", bevel=0.01)                         # walnut sill band
    span(a, -3.32, 3.32, 4.28, 8.52, 5.26, 5.86, "Glass", bevel=0.0)                      # the glass box
    span(a, -3.5, 3.5, 4.1, 8.7, 5.86, 6.32, "ConcreteLight", bevel=0.05)                  # bridge roof
    span(a, -3.52, 3.52, 4.08, 8.72, 5.86, 5.92, "Brass", bevel=0.01)                      # brass head trim
    span(a, -3.42, 3.42, 4.18, 8.62, 5.26, 5.29, "Brass", bevel=0.0)
    for x in (-2.66, -1.33, 0.0, 1.33, 2.66):                                              # brass mullions, front
        span(a, x - 0.035, x + 0.035, 8.52, 8.56, 5.29, 5.86, "Brass", bevel=0.0)
    for sx in (-1, 1):
        for y in (5.4, 6.6, 7.6):
            span(a, sx * 3.32 - 0.02 + (0.0 if sx > 0 else -0.0), sx * 3.32 + 0.02 + (0.02 if sx > 0 else -0.02), y - 0.035, y + 0.035, 5.29, 5.86,
                 "Brass", bevel=0.0)
    for x0, x1 in ((-2.6, -1.4), (0.08, 1.26), (1.4, 2.6)):                                # warm-lit panes (the office is on)
        span(a, x0, x1, 8.525, 8.53, 5.32, 5.5, "LampWarm", bevel=0.0, glow=True)
    span(a, -3.0, 3.0, 8.525, 8.53, 5.68, 5.72, "GlassGlint", bevel=0.0)
    # Roof gear: a beacon on the bridge roof (brass cage, amber lens), a mast, a radiator grille, corner running lights.
    a.cyl(0.32, 0.16, (0, 6.4, 6.32), colour="Brass", sides=14, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.24, 0.0), (0.26, 0.2), (0.2, 0.42), (0.0, 0.48)], (0, 6.4, 6.48), colour="AmberGlow", glow=True, sides=14)
    for k in range(6):
        ang = 2 * math.pi * k / 6
        a.beam((math.cos(ang) * 0.3, 6.4 + math.sin(ang) * 0.3, 6.48), (math.cos(ang) * 0.2, 6.4 + math.sin(ang) * 0.2, 7.0), 0.025,
               colour="BrassDark", kind='pipe', sides=6)
    a.beam((2.6, 5.0, 6.32), (2.6, 5.0, 8.4), 0.07, colour="BrassDark", kind='pipe', sides=8)
    a.lathe([(0.0, 0.0), (0.08, 0.02), (0.09, 0.1), (0.0, 0.14)], (2.6, 5.0, 8.4), colour="RedLamp", glow=True, sides=8)
    span(a, -4.2, -1.2, -6.0, -1.5, 4.78, 5.1, "ConcreteDark", bevel=0.04)
    for k in range(12):
        span(a, -4.1, -1.3, -5.9 + k * 0.36, -5.78 + k * 0.36, 5.1, 5.16, "BrassDark", bevel=0.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            lamp = "GreenLamp" if sx > 0 else "RedLamp"
            a.cyl(0.16, 0.1, (sx * 6.7, sy * 8.7, 4.78), colour="Brass", sides=10, bevel=0.0)
            a.lathe([(0.0, 0.0), (0.12, 0.0), (0.12, 0.12), (0.0, 0.18)], (sx * 6.7, sy * 8.7, 4.88), colour=lamp if sy > 0 else "AmberGlow",
                    glow=True, sides=10)
    # Warm running lights along the plinth (amber slots under the bands).
    for sx in (-1, 1):
        for y in (-7.0, -3.4, 0.2, 3.8, 7.2):
            x = sx * 6.56
            span(a, x - 0.02, x + 0.02, y - 0.3, y + 0.3, 0.3, 0.38, "AmberGlow", bevel=0.0, glow=True)
    # Landing legs: concrete-clad trapezoid legs with a brass piston and a round foot.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 6.75, sy * 8.75
            a.cyl(0.75, 0.16, (cx, cy, 0.0), colour="ConcreteDeep", sides=12, bevel=0.0)
            a.cyl(0.5, 0.12, (cx, cy, 0.16), colour="Brass", sides=12, bevel=0.0)
            a.cyl(0.16, 1.4, (cx, cy, 0.28), colour="BrassLight", sides=10, bevel=0.0)
            a.cyl(0.32, 2.3, (cx, cy, 1.6), colour="ConcreteLight", sides=8, radius2=0.42, bevel=0.0)
            a.cyl(0.36, 0.14, (cx, cy, 2.0), colour="Mustard", sides=8, bevel=0.0)
            # brackets into the hull corner: a heavy concrete arm at the top and a knee brace lower down
            a.beam((sx * 6.25, sy * 8.25, 3.55), (cx, cy, 3.55), 0.5, colour="ConcreteLight", kind='box', bevel=0.03)
            a.beam((sx * 6.35, sy * 8.35, 2.6), (cx, cy, 3.1), 0.22, colour="ConcreteDark", kind='box', bevel=0.02)
    # Engine yokes on the back (static arms holding the pods' trunnions, so the pods can turn nozzle-down).
    for side in (-1, 1):
        cx = side * 3.6
        for k in (-1, 1):
            x = cx + k * 1.72
            span(a, x - 0.14, x + 0.14, -10.6, -8.4, 1.25, 1.85, "ConcreteLight", bevel=0.04)
            a.cyl(0.36, 0.3, (x, -10.2, 1.55), (0, 90, 0), colour="BrassDark", sides=14, bevel=0.0, origin='center')
        span(a, cx - 1.86, cx + 1.86, -8.75, -8.4, 1.1, 2.0, "ConcreteDark", bevel=0.04)
    lettering_A(a)
    return a.build(ao=AO, ao_distance=1.2, ao_strength=0.6)


def lettering_A(a):
    # Sides: DUE DILIGENCE in burnt orange on the board-formed concrete, the vessel line in walnut under it.
    for side in (1, -1):
        o, r, u = face_right(6.4) if side > 0 else face_left(-6.4)
        if side > 0:
            b1, b2 = (-1.6, 1.9, 7.7, 2.95), (-1.6, 1.45, 4.6, 1.75)
        else:
            b1, b2 = (-7.7, 1.9, 1.6, 2.95), (-4.6, 1.45, 1.6, 1.75)
        co.letters(a, ["DUE DILIGENCE"], b1, o, r, u, "BurntOrange", lift=0.004, label="name")
        co.letters(a, ["T&S CONTRACT VESSEL 7"], b2, o, r, u, "WalnutDark", lift=0.004, align='LEFT' if side > 0 else 'RIGHT', label="vessel")
        # the mark near the front end
        cx = 4.6 + 0.9 if side > 0 else -(4.6 + 0.9)
        brand_mark(a, o, r, u, cx * 1.0 + (1.0 if side > 0 else -1.0), 3.55 - 0.0, 0.42, lift0=0.004) if False else None
    # Front: the Tallow & Sons mark and name on the left panel, Mr. Wick waving on the right panel.
    o, r, u = face_front(8.4)
    # front-left panel (world x -6 .. -2): plane x = -world x, so 2.0 .. 6.0
    span(a, -5.9, -2.3, 8.4, 8.43, 1.45, 3.95, "Cream", bevel=0.01)
    brand_mark(a, (0, 8.43, 0), r, u, 5.05, 2.85, 0.5)
    co.letters(a, ["TALLOW", "& SONS"], (2.6, 2.1, 4.4, 2.95), (0, 8.43, 0), r, u, "RustRed", lift=0.003, lead=0.15, label="ts")
    co.letters(a, ["RENDERING SINCE THE FOUNDING"], (2.6, 1.7, 5.6, 1.92), (0, 8.43, 0), r, u, "WalnutDark", font=co.PAPER, lift=0.003,
               label="since")
    # front-right panel (world x 2.3 .. 5.9): plane x -5.9 .. -2.3
    span(a, 2.3, 5.9, 8.4, 8.43, 1.45, 3.95, "Cream", bevel=0.01)
    b = mr_wick_mural(a, (0, 8.43, 0), r, u, -5.8, 1.6, 2.25)
    co.letters(a, ["WELCOME", "ABOARD!"], (b[2] + 0.12, 1.75, -2.45, 2.55), (0, 8.43, 0), r, u, "Teal", lift=0.003, lead=0.2, label="welcome")
    # Back: the mark big between the yokes.
    o, r, u = face_back(-8.4)
    brand_mark(a, o, r, u, 0.0, 2.75, 0.7, lift0=0.0)


def pod_A():
    """Engine pod (origin = the pod root on the ground; nacelle axis 1.55 up along y, nozzle at -y). Faceted (octagonal)
    concrete-clad nacelle, mustard/orange bands, brass intake ring and trunnion hubs, a dark bell nozzle with a dull glow."""
    a = Asset("cs_pod_A", 632)
    h = 1.55
    prof = [(0.0, -1.8), (0.95, -1.8), (1.25, -1.6), (1.42, -1.3), (1.42, 1.25), (1.3, 1.6), (1.05, 1.75), (0.0, 1.75)]
    a.lathe(prof, (0, 0, h), (90, 0, 22.5), colour="ConcreteLight", sides=8, smooth=False)
    for y, w, c in ((0.75, 0.32, "Mustard"), (0.38, 0.22, "BurntOrange"), (0.1, 0.12, "RustRed")):
        a.cyl(1.47, w, (0, y, h), (90, 0, 22.5), colour=c, sides=8, bevel=0.0, origin='center', smooth=False)
    a.lathe([(1.12, 0.0), (1.24, 0.05), (1.2, 0.32), (0.98, 0.34), (1.0, 0.04)], (0, -1.78, h), (90, 0, 0), colour="Bakelite", sides=16)
    a.cyl(0.92, 0.04, (0, -1.95, h), (90, 0, 0), colour="#7A3010", glow=True, sides=16, bevel=0.0, origin='center')
    a.cyl(1.12, 0.12, (0, 1.8, h), (90, 0, 0), colour="Brass", sides=16, bevel=0.0, origin='center')
    a.cyl(0.96, 0.05, (0, 1.88, h), (90, 0, 0), colour="Bakelite", sides=16, bevel=0.0, origin='center')
    a.cyl(0.24, 0.12, (0, 1.9, h), (90, 0, 0), colour="Brass", sides=10, bevel=0.0, origin='center')
    for k in range(6):
        ang = math.radians(30 + 60 * k)
        a.box((0.06, 0.04, 0.7), (math.cos(ang) * 0.58, 1.9, h + math.sin(ang) * 0.58), (0, math.degrees(ang) + 90, 0), colour="BrassDark", bevel=0.0)
    for sx in (-1, 1):   # trunnion hubs (the swivel axis passes through them)
        a.cyl(0.3, 0.16, (sx * 1.48, 0, h), (0, 90, 0), colour="Brass", sides=14, bevel=0.0, origin='center')
    return a.build(ao=AO, ao_distance=0.7)


# =================================================================================================================
# Exterior, variant B: "Streamline"
# =================================================================================================================

def perimeter(hx, hy, r, n=6, gap=None):
    """A rounded-rectangle outline (CCW). With gap=g it is an open path starting at (-g, hy) and ending at (g, hy)."""
    arcs = [((-hx + r, hy - r), 90), ((-hx + r, -hy + r), 180), ((hx - r, -hy + r), 270), ((hx - r, hy - r), 0)]
    pts = []
    if gap is not None:
        pts.append((-gap, hy))
    for (cx, cy), a0 in arcs:
        for k in range(n + 1):
            t = math.radians(a0 + 90 * k / n)
            pts.append((cx + math.cos(t) * r, cy + math.sin(t) * r))
    if gap is not None:
        pts.append((gap, hy))
    return pts


def strip(a, outer, inner, z0, z1, colour, closed=True, **kw):
    """A wall band between two matching plan paths (outer and inner), from z0 to z1."""
    bm = bmesh.new()
    rings = []
    for (ox, oy), (ix, iy) in zip(outer, inner):
        rings.append([bm.verts.new((ix, iy, z0)), bm.verts.new((ox, oy, z0)), bm.verts.new((ox, oy, z1)), bm.verts.new((ix, iy, z1))])
    n = len(rings)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        for k in range(4):
            l = (k + 1) % 4
            bm.faces.new((rings[i][k], rings[j][k], rings[j][l], rings[i][l]))
    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return a._finish(bm, Matrix.Identity(4), colour, None, kw.get("bevel", 0.0), 1, 0.0, kw.get("smooth", True), kw.get("glow", False), 40, 0)


def hull_B():
    a = Asset("cs_hull_B", 641)
    R0 = 1.2
    NIN = (6.1, 8.1, 0.05)

    def ring(z0, z1, colour, out=6.4, outy=8.4, r=R0, door=True, smooth=True):
        gap = 1.5 if door else None
        o = perimeter(out, outy, r, gap=gap)
        i = perimeter(NIN[0], NIN[1], NIN[2], gap=gap)
        return strip(a, o, i, z0, z1, colour, closed=not door, smooth=smooth)

    # Teal skirt with a brass rub rail, the cream hull, three speed stripes (mustard / orange / rust) round the middle.
    ring(0.0, 0.7, "Teal")
    ring(0.7, 0.78, "Brass", out=6.45, outy=8.45, r=R0 + 0.05)
    ring(0.78, 1.5, "CreamLight")
    ring(1.5, 1.66, "Mustard", out=6.42, outy=8.42, r=R0 + 0.02)
    ring(1.66, 1.72, "CreamLight")
    ring(1.72, 1.88, "BurntOrange", out=6.42, outy=8.42, r=R0 + 0.02)
    ring(1.88, 1.94, "CreamLight")
    ring(1.94, 2.06, "RustRed", out=6.42, outy=8.42, r=R0 + 0.02)
    ring(2.06, 3.0, "CreamLight")
    ring(3.0, 4.2, "CreamLight", door=False)
    # Bullnose roof: a stack of shrinking rounded slabs (a quarter round in plan section).
    steps = [(4.2, 0.0), (4.32, 0.02), (4.44, 0.08), (4.54, 0.18), (4.6, 0.32)]
    for k in range(len(steps) - 1):
        z0, d0 = steps[k]
        z1, d1 = steps[k + 1]
        o = perimeter(6.45 - d1, 8.45 - d1, R0 + 0.05 - d1)
        bm_poly = [(x, y) for x, y in o]
        co.plate(a, bm_poly, z0, z1 - z0, "CreamLight", bevel=0.0)
    co.plate(a, perimeter(6.12, 8.12, R0 - 0.28), 4.6, 0.04, "CreamShade", bevel=0.0)
    # Brass rub rail round the roof edge.
    strip(a, perimeter(6.5, 8.5, R0 + 0.1), perimeter(6.38, 8.38, R0 - 0.02), 4.18, 4.26, "Brass")
    # Door surround: a rounded brass-trimmed teal frame.
    for sx in (-1, 1):
        x0, x1 = (1.5, 1.78) if sx > 0 else (-1.78, -1.5)
        span(a, x0, x1, 8.38, 8.52, 0.0, 3.0, "Teal", bevel=0.05)
        span(a, x0 + (0.0 if sx > 0 else 0.24), x1 - (0.24 if sx > 0 else 0.0), 8.52, 8.55, 0.0, 3.0, "Brass", bevel=0.0) if False else None
    span(a, -1.78, 1.78, 8.38, 8.52, 3.0, 3.25, "Teal", bevel=0.05)
    a.lathe([(0.0, 0.0), (1.9, 0.0), (1.9, 0.05), (1.6, 0.18), (0.0, 0.2)], (0, 9.0, 3.25), colour="CreamLight", sides=24,
            squash=None) if False else None
    # Awning: a rounded cream canopy over the door with three speed lines and downlights.
    co.plate(a, co.rrect(-2.3, 8.4, 2.3, 9.7, 0.6, 5), 3.3, 0.18, "CreamLight", bevel=0.04)
    for k, c in enumerate(("Mustard", "BurntOrange", "RustRed")):
        y = 9.66 - k * 0.0
    strip(a, [(x, y) for x, y in co.rrect(-2.32, 8.38, 2.32, 9.72, 0.62, 5)], [(x, y) for x, y in co.rrect(-2.28, 8.42, 2.28, 9.68, 0.58, 5)],
          3.38, 3.42, "BurntOrange")
    for x in (-1.4, 0.0, 1.4):
        disc_on(a, (x, 9.2, 3.3), (0, 0, -1), 0.13, 0.02, "LampWarm", sides=14, glow=True)
    span(a, -1.5, 1.5, 8.4, 9.6, 0.0, 0.035, "TealDeep", bevel=0.01)
    span(a, -1.52, 1.52, 9.6, 9.66, 0.0, 0.035, "Brass", bevel=0.005)
    # Portholes along both sides (brass rims, dark glass, a glint), above the stripes.
    for sx in (-1, 1):
        for y in (-5.6, -3.4, -1.2):
            c = (sx * 6.4, y, 2.75)
            n = (sx, 0, 0)
            disc_on(a, c, n, 0.42, 0.06, "Brass", sides=20)
            disc_on(a, (sx * 6.46, y, 2.75), n, 0.33, 0.01, "Glass", sides=20)
            disc_on(a, (sx * 6.47, y + 0.08 * sx, 2.86), n, 0.09, 0.004, "GlassGlint", sides=10)
    # Rounded bridge on the roof (rrect plan), wrap-around ribbon window, brass trim, a domed beacon.
    br = co.rrect(-3.2, 3.9, 3.2, 8.3, 1.4, 6)
    co.plate(a, br, 4.6, 0.5, "CreamLight", bevel=0.03)
    strip(a, [(x * 1.0, y) for x, y in co.rrect(-3.22, 3.88, 3.22, 8.32, 1.42, 6)], [(x, y) for x, y in co.rrect(-3.12, 3.98, 3.12, 8.22, 1.32, 6)],
          5.1, 5.16, "Walnut")
    strip(a, [(x, y) for x, y in co.rrect(-3.16, 3.94, 3.16, 8.26, 1.36, 6)], [(x, y) for x, y in co.rrect(-3.0, 4.1, 3.0, 8.1, 1.2, 6)],
          5.16, 5.72, "Glass")
    strip(a, [(x, y) for x, y in co.rrect(-3.24, 3.86, 3.24, 8.34, 1.44, 6)], [(x, y) for x, y in co.rrect(-3.1, 4.0, 3.1, 8.2, 1.3, 6)],
          5.72, 5.78, "Brass")
    co.plate(a, co.rrect(-3.3, 3.8, 3.3, 8.4, 1.5, 6), 5.78, 0.3, "CreamLight", bevel=0.08)
    for x0, x1 in ((-1.8, -0.6), (0.6, 1.8)):
        span(a, x0, x1, 8.258, 8.262, 5.22, 5.42, "LampWarm", bevel=0.0, glow=True)
    span(a, -2.0, 2.0, 8.262, 8.266, 5.58, 5.62, "GlassGlint", bevel=0.0)
    a.cyl(0.3, 0.12, (0, 5.8, 6.08), colour="Brass", sides=16, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.26, 0.0), (0.26, 0.12), (0.2, 0.3), (0.0, 0.38)], (0, 5.8, 6.2), colour="AmberGlow", glow=True, sides=16)
    a.beam((-2.2, 5.0, 6.08), (-2.2, 5.0, 7.8), 0.06, colour="Brass", kind='pipe', sides=8)
    a.lathe([(0.0, 0.0), (0.08, 0.02), (0.09, 0.1), (0.0, 0.14)], (-2.2, 5.0, 7.8), colour="RedLamp", glow=True, sides=8)
    # Tail fins on the roof's back corners (streamline flourish), with running lights.
    for sx in (-1, 1):
        # profile in (y, z), turned so its x runs along world y and its y up (rot 90, 0, 90); swept back like a tail fin
        a.prism([(-8.25, 0.0), (-5.2, 0.0), (-7.3, 1.35), (-8.15, 1.4)], 0.16, (sx * 5.0, 0, 4.64), (90, 0, 90), colour="Mustard", bevel=0.04)
        a.prism([(-8.2, 0.02), (-5.9, 0.02), (-6.3, 0.28), (-8.17, 0.28)], 0.2, (sx * 5.0, 0, 4.64), (90, 0, 90), colour="BurntOrange", bevel=0.02)
        lamp = "GreenLamp" if sx > 0 else "RedLamp"
        a.lathe([(0.0, 0.0), (0.1, 0.0), (0.1, 0.1), (0.0, 0.16)], (sx * 5.0, -7.85, 6.04), colour=lamp, glow=True, sides=10)
    # Warm running lights in the skirt.
    for sx in (-1, 1):
        for y in (-6.0, -2.0, 2.0, 6.0):
            span(a, sx * 6.42 - 0.02, sx * 6.42 + 0.02, y - 0.35, y + 0.35, 0.3, 0.38, "AmberGlow", bevel=0.0, glow=True)
    # Landing legs: slim teal fairings, brass pistons, round feet.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 6.45, sy * 8.45
            a.beam((sx * 5.9, sy * 7.9, 2.6), (cx, cy, 2.6), 0.34, colour="Teal", kind='pipe', sides=12)   # fairing arm into the hull
            a.cyl(0.6, 0.12, (cx, cy, 0.0), colour="TealDeep", sides=16, bevel=0.0)
            a.cyl(0.42, 0.1, (cx, cy, 0.12), colour="Brass", sides=16, bevel=0.0)
            a.cyl(0.11, 1.2, (cx, cy, 0.22), colour="BrassLight", sides=10, bevel=0.0)
            a.lathe([(0.2, 0.0), (0.3, 0.3), (0.32, 1.2), (0.36, 1.9), (0.0, 1.95)], (cx, cy, 1.3), colour="Teal", sides=12)
            a.cyl(0.34, 0.12, (cx, cy, 2.1), colour="Mustard", sides=12, bevel=0.0)
    # Engine yokes (streamline: rounded arms).
    for side in (-1, 1):
        cx = side * 3.6
        for k in (-1, 1):
            x = cx + k * 1.72
            a.beam((x, -8.4, 1.55), (x, -10.2, 1.55), 0.42, colour="CreamLight", kind='pipe', sides=12)
            a.cyl(0.34, 0.3, (x, -10.2, 1.55), (0, 90, 0), colour="BrassDark", sides=14, bevel=0.0, origin='center')
    lettering_B(a)
    return a.build(ao=AO, ao_distance=1.2, ao_strength=0.6)


def lettering_B(a):
    for side in (1, -1):
        o, r, u = face_right(6.4) if side > 0 else face_left(-6.4)
        b1 = (0.4, 2.35, 7.0, 3.25) if side > 0 else (-7.0, 2.35, -0.4, 3.25)
        co.letters(a, ["DUE DILIGENCE"], b1, o, r, u, "Teal", lift=0.003, label="name")
        b2 = (0.6, 1.0, 4.6, 1.34) if side > 0 else (-4.6, 1.0, -0.6, 1.34)
        co.letters(a, ["T&S CONTRACT VESSEL 7"], b2, o, r, u, "RustRed", lift=0.003, align='LEFT' if side > 0 else 'RIGHT', label="vessel")
    o, r, u = face_front(8.4)
    brand_mark(a, o, r, u, 3.6, 3.3, 0.5, lift0=0.0)
    co.letters(a, ["TALLOW & SONS"], (2.1, 2.3, 5.2, 2.7), o, r, u, "RustRed", lift=0.003, label="ts")
    b = mr_wick_mural(a, o, r, u, -5.0, 2.16, 1.95)
    co.letters(a, ["WELCOME", "ABOARD!"], (b[2] + 0.12, 2.6, -2.05, 3.5), o, r, u, "Teal", lift=0.003, lead=0.2, label="welcome")
    o, r, u = face_back(-8.4)
    brand_mark(a, o, r, u, 0.0, 3.0, 0.6, lift0=0.0)


def pod_B():
    """Torpedo nacelle: a smooth lathe in cream with the three speed stripes, a brass intake lip, four small fins, a teal
    nozzle ring; trunnion hubs on the axis."""
    a = Asset("cs_pod_B", 642)
    h = 1.55
    prof = [(0.0, -1.85), (0.9, -1.85), (1.18, -1.7), (1.38, -1.4), (1.45, -0.9), (1.45, 0.7), (1.38, 1.2), (1.2, 1.55), (0.98, 1.75), (0.0, 1.75)]
    a.lathe(prof, (0, 0, h), (90, 0, 0), colour="CreamLight", sides=18)
    for y, w, c in ((0.55, 0.16, "Mustard"), (0.33, 0.16, "BurntOrange"), (0.12, 0.12, "RustRed")):
        a.cyl(1.47, w, (0, y, h), (90, 0, 0), colour=c, sides=18, bevel=0.0, origin='center')
    a.lathe([(1.1, 0.0), (1.22, 0.05), (1.18, 0.3), (0.98, 0.32), (1.0, 0.04)], (0, -1.83, h), (90, 0, 0), colour="Teal", sides=18)
    a.cyl(0.92, 0.04, (0, -1.98, h), (90, 0, 0), colour="#7A3010", glow=True, sides=18, bevel=0.0, origin='center')
    a.cyl(1.02, 0.1, (0, 1.78, h), (90, 0, 0), colour="Brass", sides=18, bevel=0.0, origin='center')
    a.cyl(0.88, 0.05, (0, 1.85, h), (90, 0, 0), colour="Bakelite", sides=18, bevel=0.0, origin='center')
    a.lathe([(0.0, 0.0), (0.3, 0.0), (0.2, 0.25), (0.0, 0.35)], (0, 1.86, h), (-90, 0, 0), colour="Brass", sides=12)
    for k in range(4):
        ang = math.radians(45 + 90 * k)
        a.prism([(0.0, 0.0), (1.0, 0.0), (0.55, 0.45), (0.15, 0.45)], 0.08, (math.cos(ang) * 1.3, -1.6, h + math.sin(ang) * 1.3),
                (0, -(math.degrees(ang) - 90) + 0, 0), colour="Mustard", bevel=0.02) if False else None
    for sx in (-1, 1):
        a.cyl(0.3, 0.16, (sx * 1.48, 0, h), (0, 90, 0), colour="Brass", sides=14, bevel=0.0, origin='center')
    return a.build(ao=AO, ao_distance=0.7)


# =================================================================================================================
# Assembly and renders
# =================================================================================================================

def place(ob, loc, yaw=0.0):
    ob.location = loc
    ob.rotation_euler = (0, 0, math.radians(yaw))
    return ob


def build_interior():
    """Every interior model placed in ship space. Returns {name: object} and the ceiling light spots."""
    objs = {}
    objs["floor"] = interior_floor()
    objs["walls"] = interior_walls()
    objs["ceiling"], lights = interior_ceiling()
    objs["terminal"] = place(station_terminal(), (0, -7.3, 0))
    objs["quota"] = place(quota_board(), (0, -7.96, 3.05))
    objs["chute"] = place(station_chute(), (-4.3, -7.1, 0))
    objs["lever"] = place(station_lever(), (3.6, 6.4, 0))
    objs["lever_handle"] = place(station_lever_handle(), (3.6, 6.4, 1.0))
    objs["lever_handle"].rotation_euler = (math.radians(-28), 0, 0)
    objs["clock"] = place(station_clock(), (5.92, 4.2, 0))
    objs["navtable"] = place(station_navtable(), (-3.6, 6.4, 0))
    objs["noticeboard"] = place(noticeboard(), (-3.95, 7.97, 3.08))
    objs["lockers"] = place(lockers(), (5.72, -3.0, 0.045))
    objs["seats"] = jump_seats()
    objs["crates"] = crates()
    objs["door"] = place(ship_door(), (0, 8.2, 1.5))
    mw.INK = COMPANY_PRINT
    statue = mw.statue("cs_wick_statue")
    objs["statue"] = place(statue, (2.2, 7.25, 0.04))
    posters = [("poster_quota", dict(pose="clipboard", lines=["YOUR QUOTA", "IS A GOAL!"], sub="(IT IS ALSO A THREAT.)"), (-5.995, 4.2, 1.85), 90),
               ("poster_launch", dict(pose="salute", sweat=True, clock=True, lines=["WE LAUNCH", "AT 04:00!"], sub="NO EXCEPTIONS. THANKS, TEAM!"),
                (5.995, 1.0, 1.85), -90),
               ("poster_safety", dict(pose="thumbsup", hat=True, lines=["SAFETY IS A", "FAMILY VALUE"], sub="HARD HATS ON IN ALL WORK ZONES"),
                (-1.9, -7.995, 1.85), 180),
               ("poster_welcome", dict(pose="wave", lines=["WELCOME TO", "DROSS!"], sub="EVERY GRAM FEEDS A FAMILY"), (2.0, -7.995, 1.85), 180)]
    for name, kw, loc, yaw in posters:
        p = mw.poster("cs_" + name, **kw)
        p.scale = (1.45, 1.45, 1.45)
        objs[name] = place(p, loc, yaw)
    stk = mw.sticker("cs_airlock_sticker", seed=123, scratched=True)
    objs["sticker"] = place(stk, (1.9, 7.799, 1.35), 0)   # on the inside face of the right door jamb (easy to miss)
    return objs, lights


def build_exterior(v):
    hull = hull_A() if v == "A" else hull_B()
    pod = pod_A() if v == "A" else pod_B()
    pods = []
    for side in (-1, 1):
        p = pod if side < 0 else pod.copy()
        if side > 0:
            hp.link(p)
        p.name = f"cs_pod_{v}_{'L' if side < 0 else 'R'}"
        p.location = (side * 3.6, -10.2, 0)
        pods.append(p)
    return hull, pods


def tilt_pods(pods, tilt):
    """ShipCinematic.SetPodTilt: Unity Euler(-90 * tilt, 0, 0) about the nacelle centre (0, 1.55, 0) -> Blender: about x
    through (0, 0, 1.55). Unity -90 about x (left-handed) swings the -z nozzle down: Blender +90 about x swings -y down."""
    for p in pods:
        base = Vector((p.location.x, -10.2, 0))
        ang = math.radians(90 * tilt)
        R = Matrix.Rotation(ang, 4, 'X')
        c = Vector((0, 0, 1.55))
        off = c - (R @ c)
        p.rotation_euler = (ang, 0, 0)
        p.location = base + off


def interior_lights(lights):
    out = []
    for k, (cx, cy) in enumerate(lights):
        lamp = co.point((cx, cy, 3.7), "LampWarm", energy=110.0, radius=0.3, name="CeilingLamp")
        lamp.data.use_shadow = abs(cx) < 2.0     # the middle row casts shadows; the rest only fill (EEVEE's shadow pool is small)
        out.append(lamp)
    out.append(co.point((0, -6.7, 1.7), "AmberGlow", energy=25.0, radius=0.2, name="CRTGlow"))
    out.append(co.point((-4.3, -6.4, 1.6), "AmberGlow", energy=12.0, radius=0.2, name="ChuteGlow"))
    return out


def main():
    hp.reset_scene()
    co.setup(co.STUDIO, line_px=1.3)
    want = ONLY or ["exterior", "interior", "stations"]
    interior, lights = build_interior()
    shells = {}
    for v in VARIANTS:
        shells[v] = build_exterior(v)
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    for name, ob in list(interior.items()) + [(k, h) for k, (h, p) in shells.items()]:
        if ob.type == 'MESH':
            print(f"[tris] {name}: {co.tris(ob)}")
    if "norender" in ARGS:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(co.OUT, "ship_company.blend"))
        return
    floor = co.studio_floor(160.0)
    floor.name = "Ground"
    lamps = []

    def show_variant(v, inside=False):
        for k, (h, pods) in shells.items():
            for ob in [h] + pods:
                ob.hide_render = k != v
        for ob in interior.values():
            ob.hide_render = False

    if "exterior" in want:
        for v in VARIANTS:
            show_variant(v)
            hull, pods = shells[v]
            tilt_pods(pods, 0.0)
            hp.set_mood(**co.STUDIO)
            for name, tgt, dist, yaw, pitch, lens in ((f"ext_{v}_front", (0, 3.0, 2.6), 33, 148, 9, 35),
                                                      (f"ext_{v}_back", (0, -4.0, 2.4), 34, -30, 12, 35),
                                                      (f"ext_{v}_side", (0, -1.0, 2.6), 34, 90, 4, 38),
                                                      (f"ext_{v}_door", (0, 8.4, 2.0), 12.5, 170, 4, 30)):
                cam = hp.camera("Cam_" + name, tgt, dist, yaw=yaw, pitch=pitch, lens=lens)
                hp.set_fog(dist * 3, dist * 12, 0.4)
                co.render(cam, "exterior", name)
            tilt_pods(pods, 1.0)
            cam = hp.camera("Cam_land", (0, -6.0, 2.2), 30, yaw=-50, pitch=10, lens=35)
            hp.set_fog(90, 360, 0.4)
            co.render(cam, "exterior", f"ext_{v}_landing")
            tilt_pods(pods, 0.0)

    if "interior" in want or "stations" in want:
        for k, (h, pods) in shells.items():
            for ob in [h] + pods:
                ob.hide_render = True
        hp.set_mood(**co.INTERIOR)
        hp.set_fog(60, 300, 0.05)
        lamps = interior_lights(lights)
        floor.hide_render = True
    if "interior" in want:
        shots = [("int_spawn", (2.5, -1.0, 1.65), (-1.2, 8.0, 1.9), 20.0),
                 ("int_door", (0.4, 7.1, 1.65), (-0.4, -8.0, 1.5), 20.0),
                 ("int_back_corner", (5.2, 6.6, 1.75), (-4.0, -4.0, 1.3), 18.0),
                 ("int_front_corner", (-4.8, -5.6, 1.7), (3.0, 7.0, 1.8), 18.0)]
        for name, loc, look, lens in shots:
            cam = co.cam_at("Cam_" + name, loc, look, lens)
            co.render(cam, "interior", name)
    if "stations" in want:
        for name, loc, look, lens in (("st_terminal", (0.9, -4.6, 1.75), (0.0, -7.5, 1.35), 28.0),
                                      ("st_chute", (-2.6, -4.4, 2.0), (-4.3, -7.2, 1.9), 22.0),
                                      ("st_lever", (2.4, 4.2, 1.6), (3.6, 6.5, 1.0), 30.0),
                                      ("st_clock", (3.6, 3.0, 1.85), (5.9, 4.2, 1.9), 30.0),
                                      ("st_navtable", (-2.0, 4.1, 1.8), (-3.6, 6.4, 1.1), 30.0),
                                      ("st_noticeboard", (-3.4, 4.2, 2.3), (-3.95, 8.0, 2.9), 26.0),
                                      ("st_quota", (0.0, -3.6, 2.2), (0.0, -8.0, 2.85), 30.0),
                                      ("st_statue", (1.0, 4.9, 1.4), (2.2, 7.3, 1.05), 30.0)):
            cam = co.cam_at("Cam_" + name, loc, look, lens)
            co.render(cam, "stations", name)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(co.OUT, "ship_company.blend"))


if __name__ == "__main__":
    main()
