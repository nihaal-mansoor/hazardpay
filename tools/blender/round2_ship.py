"""
The ship "Due Diligence" (round 2): the hull, interior and stations as Blender models in the house style (rounded, cheerful,
bolted company look: cream hull plates, teal dado, Tallow & Sons orange, hazard yellow). Replaces the code-built boxes of
Core/WorldBuilder.Ship.cs (floor, walls, ceiling beams, pipes, roof, wings, legs, engine pods, door, stations).

  blender -b -P tools/blender/round2_ship.py -- [only=a,b] [noao] [norender] [export]

All models are in ship-local space (origin = the Ship root: the middle of the floor, on the ground), Unity axes (x right,
y up, z forward) mapped to Blender (x, z, y): the front door is at Blender +y = Unity +z. Models that belong to a station
(terminal, chute, lever, clock, nav table, notice board, door, engine pod, monitors) have their origin at that station's
group origin (see the notes on each builder). Everything is visual only: the code keeps its collision boxes (floor, walls,
lintel, roof, desk, stations, struts, pods, door) and only drops their renderers.

Fixed by the code, and kept: interior faces of the walls at x = +-6.0, z = +-8.0; floor top 0.04; roof underside 4.0, top 4.2;
exterior faces at x = +-6.4, z = +-8.4 (the SignPlates and painted names sit on them); the door opening (x +-1.5, y 0 .. 3).
Renders go to docs/art/renders/round2/, FBX (with 'export') to HazardPay/My project/Assets/_Project/Art/Models/Ship/ and
colliders_round2.json is not needed for these (no collision of their own).
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Ship")
OUT = os.path.join(ROOT, "docs", "art", "renders", "round2")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS

hp.PALETTE.update({
    "ShipCream": "#C9C1AB", "ShipCreamDark": "#A59D88", "HullWhite": "#D3CCBA", "ShipTeal": "#3F6B6A", "ShipTealDark": "#2C4B4C",
    "ShipTealLight": "#5C8F8A", "DarkSteel": "#34373B", "PlateDark": "#3A3E41", "PlateMid": "#454A4D", "PlateWalk": "#2C3033",
    "Hazard": "#D6A31E", "OrangeDeep": "#B8561E", "ShipGlass": "#1B2A2D", "GlassGlint": "#5E7F84", "Black": "#1A1918",
    "LampWhite": "#FFE9C0", "Red": "#C2362B", "RedGlow": "#FF3B2A", "GreenGlow": "#46FF7A", "AmberGlow": "#FFB347",
    "BlueGlow": "#6C8DFF", "ScreenGreen": "#2FD97A", "Cork": "#9A7448", "Frame": "#6B4A2E", "Paper": "#D8D0B4",
    "Rubber": "#232120", "Bronze": "#8F6B34",
})


def ub(a, size, centre, colour, rot=(0, 0, 0), **kw):
    """A box in Unity axes: size (x, y, z) and centre (x, y, z); rot is a Blender euler in degrees (about Blender x, y, z)."""
    return a.box((size[0], size[2], size[1]), (centre[0], centre[2], centre[1]), rot, colour=colour, **kw)


def ucyl(a, radius, length, centre, axis, colour, sides=12, radius2=None, **kw):
    """A cylinder through 'centre' with its axis along Unity 'x', 'y' or 'z'."""
    c = (centre[0], centre[2], centre[1])
    rot = {"x": (0, 90, 0), "y": (0, 0, 0), "z": (90, 0, 0)}[axis]   # z (Unity) = Blender y
    return a.cyl(radius, length, c, rot, colour=colour, sides=sides, radius2=radius2, origin='center', **kw)


def prismU(a, plan, thick, base_y, colour, **kw):
    """A plan-view outline (Unity x, z points) extruded up by 'thick' from base_y."""
    return a.prism([(x, z) for x, z in plan], thick, (0, 0, base_y), colour=colour, centered=False, **kw)


# =================================================================================================================
# Floor
# =================================================================================================================

def ship_floor():
    a = Asset("ship_floor", 501)
    rng = a.rng
    ub(a, (12.72, 0.03, 16.72), (0, 0.015, 0), "Slag", bevel=0.0)

    def plates(xe, ze, base, walk=False):
        for i in range(len(xe) - 1):
            for j in range(len(ze) - 1):
                x0, x1, z0, z1 = xe[i] + 0.015, xe[i + 1] - 0.015, ze[j] + 0.015, ze[j + 1] - 0.015
                c = hp.mix(base, "Slag", rng.uniform(0.0, 0.22))
                ub(a, (x1 - x0, 0.02, z1 - z0), ((x0 + x1) / 2, 0.03, (z0 + z1) / 2), c, bevel=0.006, edge=None)
                if walk:   # grate slots on the walkway plates
                    for s in range(3):
                        ub(a, ((x1 - x0) * 0.62, 0.004, 0.03), ((x0 + x1) / 2, 0.0415, z0 + (z1 - z0) * (0.25 + 0.25 * s)), "Black", bevel=0.0)

    zrows = [-8.0, -6.667, -5.333, -4.0, -2.667, -1.333, 0.0, 1.333, 2.667, 4.0, 5.333, 6.667, 8.0]
    plates([-6.0, -5.6], zrows, "PlateDark")
    plates([-5.6, -4.467, -3.333, -2.2], [-8.0, -7.0, -6.0], "PlateMid")          # in front of the hold, the back strip
    plates([-5.6, -4.467, -3.333, -2.2], [1.0, 2.4, 3.8, 5.2, 6.6, 8.0], "PlateDark")
    plates([-2.2, -1.0, 0.2], zrows, "PlateMid")
    plates([0.2, 1.4, 2.6], zrows, "PlateWalk", walk=True)                           # the walkway: darker, with grate slots
    plates([2.6, 3.8, 5.0, 6.0], zrows, "PlateDark")
    # The cargo hold (x -5.6 .. -2.2, z -6 .. 1): a hazard-yellow frame and plain plates inside.
    plates([-5.4, -4.4, -3.4, -2.4], [-5.8, -4.5, -3.2, -1.9, -0.6, 0.8], "PlateMid")
    for (cx, cz, sx, sz) in ((-3.9, -5.9, 3.4, 0.2), (-3.9, 0.9, 3.4, 0.2), (-5.5, -2.5, 0.2, 6.6), (-2.3, -2.5, 0.2, 6.6)):
        ub(a, (sx, 0.02, sz), (cx, 0.031, cz), "Hazard", bevel=0.005, rust=0.15)
    # The threshold: a steel sill plate, then hazard chevrons on the plates just inside.
    ub(a, (3.0, 0.014, 0.4), (0, 0.033, 8.2), "Steel", bevel=0.004)
    for i in range(6):
        ub(a, (0.5, 0.01, 0.4), (-1.25 + i * 0.5, 0.045, 7.6), "Hazard" if i % 2 == 0 else "Black", bevel=0.0)
    return a.build(ao=AO, ao_distance=0.6)


# =================================================================================================================
# Walls: core + inner cladding, seams, ribs, door frame, corner trims, cargo net, outside stripes and rivets
# =================================================================================================================

def ship_walls():
    a = Asset("ship_walls", 502)
    rng = a.rng
    # ---- wall cores (the exterior skin): lower band dark steel, upper hull white ----
    cores = [("back", (12.76, 0.3), (0, -8.25), True), ("left", (0.3, 16.76), (-6.25, 0), False), ("right", (0.3, 16.76), (6.25, 0), False)]
    for name, (sx, sz), (cx, cz), _ in cores:
        ub(a, (sx, 0.9, sz), (cx, 0.45, cz), "DarkSteel", bevel=0.012)
        ub(a, (sx, 3.1, sz), (cx, 2.45, cz), "HullWhite", bevel=0.012)
    for sx in (-1, 1):   # front, either side of the door
        ub(a, (4.88, 0.9, 0.3), (sx * 3.94, 0.45, 8.25), "DarkSteel", bevel=0.012)
        ub(a, (4.88, 3.1, 0.3), (sx * 3.94, 2.45, 8.25), "HullWhite", bevel=0.012)
    ub(a, (3.0, 1.0, 0.3), (0, 3.5, 8.25), "HullWhite", bevel=0.012)    # lintel
    # ---- inner cladding (faces at exactly +-6.0 / +-8.0): teal dado below, cream above ----
    def clad(cx, cz, sx, sz):
        ub(a, (sx, 0.95, sz), (cx, 0.475, cz), "ShipTeal", bevel=0.0, rust=0.0)
        ub(a, (sx, 3.05, sz), (cx, 2.475, cz), "ShipCream", bevel=0.0)
    clad(0, -8.05, 12.0, 0.1)
    clad(-6.05, 0, 0.1, 16.0)
    clad(6.05, 0, 0.1, 16.0)
    for sx in (-1, 1):
        clad(sx * 3.75, 8.05, 4.5, 0.1)
    ub(a, (3.0, 1.0, 0.1), (0, 3.5, 8.05), "ShipCream", bevel=0.0)        # lintel inside
    # A cap rail along the top of the dado (a thin proud line, clear of everything mounted on the walls).
    # Seams: thin proud strips every 1.5 m on the inner and outer faces.
    for k in range(-4, 5):
        z = k * 1.5
        for sx in (-1, 1):
            ub(a, (0.006, 3.05, 0.02), (sx * 5.997, 2.475, z), "ShipCreamDark", bevel=0.0)
            ub(a, (0.006, 3.1, 0.02), (sx * 6.403, 2.45, z), "ShipCreamDark", bevel=0.0)
    for k in range(-4, 5):
        x = k * 1.5
        ub(a, (0.02, 3.05, 0.006), (x, 2.475, -7.997), "ShipCreamDark", bevel=0.0)
        ub(a, (0.02, 3.1, 0.006), (x, 2.45, -8.403), "ShipCreamDark", bevel=0.0)
        if abs(x) > 1.8:
            ub(a, (0.02, 3.05, 0.006), (x, 2.475, 7.997), "ShipCreamDark", bevel=0.0)
            ub(a, (0.02, 3.1, 0.006), (x, 2.45, 8.403), "ShipCreamDark", bevel=0.0)
    # Rivet rows on the outside faces (two courses), flat discs.
    def rivets_x(face_x, sign, z0, z1, y, step=0.42):
        z = z0
        while z <= z1:
            ucyl(a, 0.03, 0.012, (face_x + sign * 0.004, y, z), "x", "ShipCreamDark", sides=6, bevel=0.0, smooth=False)
            z += step
    def rivets_z(face_z, sign, x0, x1, y, step=0.42):
        x = x0
        while x <= x1:
            if abs(x) > 1.75 or y > 3.1:
                ucyl(a, 0.03, 0.012, (x, y, face_z + sign * 0.004), "z", "ShipCreamDark", sides=6, bevel=0.0, smooth=False)
            x += step
    for y in (1.0, 3.85):
        rivets_x(6.4, 1, -8.0, 8.0, y)
        rivets_x(-6.4, -1, -8.0, 8.0, y)
        rivets_z(-8.4, -1, -6.0, 6.0, y)
        rivets_z(8.4, 1, -6.0, 6.0, y)
    # Orange hull stripes along both sides (outside), and a teal one under the roof edge on the back.
    for sx in (-1, 1):
        ub(a, (0.04, 0.4, 16.8), (sx * 6.43, 2.9, 0), "TallowOrange", bevel=0.01)
    # ---- the door frame: hazard stripes either side outside, yellow jamb posts inside, a header band ----
    for i in range(6):
        y = 0.25 + i * 0.5
        ub(a, (0.22, 0.5, 0.04), (-1.62, y, 8.43), "Hazard" if i % 2 == 0 else "Black", bevel=0.006)
        ub(a, (0.22, 0.5, 0.04), (1.62, y, 8.43), "Black" if i % 2 == 0 else "Hazard", bevel=0.006)
    for sx in (-1, 1):
        ub(a, (0.14, 3.0, 0.22), (sx * 1.57, 1.5, 7.9), "Hazard", bevel=0.02, rust=0.1)           # jamb posts (inside)
        ub(a, (0.04, 3.0, 0.06), (sx * 1.5, 1.5, 7.775), "Black", bevel=0.0)                      # door seal lip
    ub(a, (3.28, 0.16, 0.22), (0, 3.08, 7.9), "Hazard", bevel=0.02, rust=0.1)                     # header (inside)
    for sx in (-1, 1):   # door alarm lamps on the lintel: caged, glowing red
        ub(a, (0.3, 0.3, 0.1), (sx * 1.1, 3.55, 8.45), "DarkSteel", bevel=0.03)
        a.lathe([(0.0, 0.0), (0.1, 0.0), (0.12, 0.05), (0.09, 0.1), (0.0, 0.12)], (sx * 1.1, 8.52, 3.55), (-90, 0, 0), colour="RedGlow", glow=True, sides=8)
    # ---- wall ribs inside (the code's skip rules: seats, lockers, poster, clock) ----
    for z in [-6.6 + 2.2 * i for i in range(7)]:
        left_blocked = (-0.5 < z < 2.6) or (3.4 < z < 5.0)
        right_blocked = (-5.8 < z < -0.2) or (3.3 < z < 5.1)
        if not left_blocked:
            ub(a, (0.18, 3.9, 0.3), (-5.93, 2.0, z), "ShipTealDark", bevel=0.02)
        if not right_blocked:
            ub(a, (0.18, 3.9, 0.3), (5.93, 2.0, z), "ShipTealDark", bevel=0.02)
    # Corner posts: back corners full height, front corners narrow (clear of the notice board).
    for sx in (-1, 1):
        ub(a, (0.28, 3.95, 0.28), (sx * 5.86, 2.0, -7.86), "ShipTealDark", bevel=0.03)
        ub(a, (0.12, 3.95, 0.12), (sx * 5.94, 2.0, 7.94), "ShipTealDark", bevel=0.02)
    # A small junction box and conduit by the back-left corner, a breaker panel by the door.
    ub(a, (0.3, 0.4, 0.14), (-5.35, 1.6, -7.93), "DarkSteel", bevel=0.02)
    ub(a, (0.04, 0.04, 0.04), (-5.32, 1.68, -7.855), "Red", bevel=0.0, glow=False)
    a.beam((-5.35, -7.93, 1.8), (-5.35, -7.93, 3.9), 0.05, colour="DarkSteel", kind='pipe', sides=6, rust=0.0)
    # ---- the cargo net on the left wall above the hold: orange webbing, dark clips ----
    for i in range(7):
        z = -5.2 + i * 0.9
        ub(a, (0.03, 1.8, 0.05), (-5.965, 2.6, z), "OrangeDeep", bevel=0.004)
        ub(a, (0.05, 0.06, 0.07), (-5.965, 3.52, z), "DarkSteel", bevel=0.008)
    for i in range(3):
        ub(a, (0.03, 0.05, 5.5), (-5.935, 1.9 + i * 0.7, -2.5), "OrangeDeep", bevel=0.004)
        for j in range(7):
            ub(a, (0.04, 0.07, 0.07), (-5.93, 1.9 + i * 0.7, -5.2 + j * 0.9), "DarkSteel", bevel=0.01)
    return a.build(ao=AO, ao_distance=0.8)


# =================================================================================================================
# Ceiling: roof slab, beams, light fixtures, pipes
# =================================================================================================================

def ship_ceiling():
    a = Asset("ship_ceiling", 503)
    rng = a.rng
    ub(a, (12.8, 0.2, 16.8), (0, 4.1, 0), "ShipCream", bevel=0.01)
    # Ceiling panel seams along the length, proud of the underside by 6 mm.
    for k in range(-3, 4):
        ub(a, (0.02, 0.006, 16.0), (k * 1.5, 3.997, 0), "ShipCreamDark", bevel=0.0)
    # Cross beams every 2.2 m (embedded 2 cm into the roof), a flange along the bottom, bolts on the web.
    for z in [-6.6 + 2.2 * i for i in range(7)]:
        ub(a, (11.86, 0.24, 0.3), (0, 3.9, z), "DarkSteel", bevel=0.015)
        ub(a, (11.86, 0.04, 0.46), (0, 3.78, z), "PlateMid", bevel=0.01)
        for x in (-5.2, -2.6, 0.0, 2.6, 5.2):
            ucyl(a, 0.03, 0.01, (x, 3.9, z - 0.155), "z", "Steel", sides=6, bevel=0.0, smooth=False)
    # Light panels between the beams: a housing and a glowing lens.
    for z in (-3.3, 3.3):
        ub(a, (1.5, 0.14, 0.56), (0, 3.93, z), "DarkSteel", bevel=0.03)
        ub(a, (1.3, 0.03, 0.4), (0, 3.835, z), "LampWhite", bevel=0.0, glow=True)
    # Pipes along the length: a fat steel main, an orange service line, a slim cable conduit.
    def run(x, y, r, colour, z0=-8.05, z1=7.05):
        ucyl(a, r, z1 - z0, (x, y, (z0 + z1) / 2), "z", colour, sides=10, bevel=0.0)
        for z in [-6.6 + 2.2 * i for i in range(7) if -6.6 + 2.2 * i < z1]:      # flanges at the beams
            ucyl(a, r + 0.035, 0.08, (x, y, z + 0.35), "z", "Steel", sides=10, bevel=0.0)
        ucyl(a, r + 0.025, 0.05, (x, y, z1 - 0.1), "z", "Steel", sides=10, bevel=0.0)
        a.cyl(r, 4.0 - (y), (x, z1, y), (0, 0, 0), colour=colour, sides=10, bevel=0.0, origin='bottom')   # up into the ceiling
        a.lathe([(0.0, -0.16), (0.1, -0.14), (0.16, -0.05), (0.16, 0.05), (0.1, 0.14), (0.0, 0.16)], (x, z1, y), colour=colour, sides=8)  # elbow
    run(-4.6, 3.65, 0.14, "Steel")
    run(4.8, 3.65, 0.11, "OrangeDeep")
    run(4.4, 3.7, 0.07, "DarkSteel")
    # A valve wheel on the orange line, with its spindle, and two cable clamps.
    a.cyl(0.1, 0.03, (4.8, -2.4, 3.8), (0, 0, 0), colour="Red", sides=10, bevel=0.0, origin='center')
    ucyl(a, 0.015, 0.14, (4.8, 3.72, -2.4), "y", "Steel", sides=6, bevel=0.0)
    return a.build(ao=AO, ao_distance=0.7)


# =================================================================================================================
# Exterior: roof top, wings, legs, windows, brow
# =================================================================================================================

def wing(a, side):
    """A swept stub wing: plan outline from the hull at x = 6.35 out to x = 8.9, drooping 10 degrees, with a running light."""
    plan = [(0.0, -2.0 - 2.5 * 0.5), (0.0, 0.5 + 0.0), (2.55, -0.55), (2.55, -2.9)]   # (distance from hull, z)
    pts = [(side * d, z) for d, z in plan]
    if side < 0:
        pts = list(reversed(pts))
    a.prism(pts, 0.28, (side * 6.35, 0.0, 3.4), (0, side * 10, 0), colour="HullWhite", centered=False, bevel=0.035, rust=0.0)
    # leading-edge stripe, underside rib, and the running light at the tip
    col = "RedGlow" if side < 0 else "GreenGlow"
    tipx = side * 8.85
    ub(a, (0.28, 0.2, 0.44), (tipx, 3.1, -2.0), "DarkSteel", bevel=0.03)
    ub(a, (0.22, 0.14, 0.36), (tipx + side * 0.1, 3.11, -2.0), col, bevel=0.0, glow=True)


def ship_exterior():
    a = Asset("ship_exterior", 504)
    rng = a.rng
    # ---- roof: raised spine, chamfered edge strips, vents, antenna and dish, beacon ----
    ub(a, (3.0, 0.7, 14.0), (0, 4.55, -0.5), "HullWhite", bevel=0.14, segments=2)
    ub(a, (2.7, 0.05, 13.6), (0, 4.915, -0.5), "ShipCreamDark", bevel=0.0)
    for k in range(7):
        ub(a, (3.02, 0.12, 0.14), (0, 4.62, -6.6 + k * 2.2), "TallowOrange" if k in (0, 6) else "ShipCreamDark", bevel=0.02)
    for sx in (-1, 1):
        ub(a, (0.9, 0.5, 16.9), (sx * 6.1, 4.15, 0), "HullWhite", rot=(0, sx * 35, 0), bevel=0.06)
    for z in (-4.0, 2.0):
        ub(a, (1.2, 0.5, 1.2), (-3.0, 4.45, z), "DarkSteel", bevel=0.05)
        for s in range(5):
            ub(a, (1.0, 0.04, 0.05), (-3.0, 4.71, z - 0.4 + s * 0.2), "Black", bevel=0.0)
    ucyl(a, 0.07, 3.0, (4.0, 5.7, -5.0), "y", "Steel", sides=8, bevel=0.0)
    ucyl(a, 0.22, 0.2, (4.0, 4.3, -5.0), "y", "DarkSteel", sides=8, bevel=0.0)
    a.lathe([(0.0, 0.0), (0.28, 0.07), (0.6, 0.24), (0.65, 0.3)], (4.0, -4.55, 6.5), (-55, 0, 0), colour="HullWhite", sides=14)   # the dish
    a.beam((4.0, -5.0, 6.45), (4.0, -4.35, 6.9), 0.04, colour="DarkSteel", kind='pipe', sides=6)
    a.lathe([(0.0, -0.1), (0.1, -0.08), (0.11, 0.0), (0.1, 0.08), (0.0, 0.1)], (4.0, -5.0, 7.3), colour="RedGlow", glow=True, sides=8)   # the beacon
    # ---- stub wings with running lights ----
    wing(a, -1)
    wing(a, 1)
    # ---- the cockpit brow over the door and the four front windows ----
    ub(a, (12.9, 0.45, 0.5), (0, 4.05, 8.55), "HullWhite", bevel=0.1, segments=2)
    ub(a, (12.9, 0.08, 0.52), (0, 3.85, 8.55), "TallowOrange", bevel=0.02)
    for wx in (-4.6, -2.4, 2.4, 4.6):
        rz = 4 if wx < 0 else -4
        ub(a, (2.0, 0.55, 0.05), (wx, 3.45, 8.425), "DarkSteel", bevel=0.03)
        ub(a, (1.84, 0.4, 0.03), (wx, 3.45, 8.452), "ShipGlass", bevel=0.0)
        ub(a, (1.5, 0.05, 0.034), (wx - 0.1, 3.55, 8.455), "GlassGlint", bevel=0.0)
    # ---- the four hydraulic landing legs: foot pad, strut, piston, hazard band, brace to the hull ----
    for (lx, lz) in ((-6.6, -8.6), (6.6, -8.6), (-6.6, 8.6), (6.6, 8.6)):
        a.cyl(0.66, 0.16, (lx, lz, 0.0), colour="DarkSteel", sides=10, bevel=0.015, rust=0.2)
        ub(a, (0.6, 2.0, 0.6), (lx, 1.0, lz), "PlateDark", bevel=0.05, rust=0.15)
        ub(a, (0.66, 0.12, 0.66), (lx, 1.2, lz), "Hazard", bevel=0.02)
        a.cyl(0.17, 1.4, (lx, lz, 2.0), colour="Steel", sides=8, bevel=0.0)
        a.cyl(0.24, 0.3, (lx, lz, 3.3), colour="DarkSteel", sides=8, bevel=0.0)
        ub(a, (0.5, 0.5, 0.5), (lx - math.copysign(0.2, lx), 2.6, lz - math.copysign(0.45, lz)), "PlateMid", bevel=0.03, rust=0.0)
    return a.build(ao=AO, ao_distance=1.0)


# =================================================================================================================
# Engine pod (origin = the pod root on the ground; the nacelle's axis is at height 1.55 along Blender y (Unity z); nozzle at -y)
# =================================================================================================================

def ship_engine_pod():
    a = Asset("ship_engine_pod", 505)
    h = 1.55
    def Z(r, length, y, colour, **kw):   # a cylinder along the nacelle's axis
        return a.cyl(r, length, (0, y, h), (90, 0, 0), colour=colour, origin='center', **kw)
    # barrel: a lathe along the axis (profile z becomes -y after the 90 degree turn: +z is the nozzle end)
    a.lathe([(0.0, -1.75), (0.9, -1.75), (1.2, -1.62), (1.4, -1.35), (1.45, -1.0), (1.45, 1.1), (1.38, 1.45), (1.22, 1.65), (0.0, 1.65)],
            (0, 0, h), (90, 0, 0), colour="HullWhite", sides=14, rust=0.0)
    Z(1.495, 0.42, 0.55, "TallowOrange", sides=14, bevel=0.0, smooth=False)                      # the company band (forward of centre)
    Z(1.48, 0.07, -0.2, "ShipCreamDark", sides=14, bevel=0.0, smooth=False)                       # panel ring lines
    Z(1.48, 0.07, 1.15, "ShipCreamDark", sides=14, bevel=0.0, smooth=False)
    Z(1.47, 0.07, -0.9, "ShipCreamDark", sides=14, bevel=0.0, smooth=False)
    # nozzle: a dark bell, with the (dull) glowing throat inside
    a.lathe([(1.2, 0.0), (1.3, 0.06), (1.22, 0.25), (1.02, 0.25), (1.02, 0.2), (1.1, 0.06), (1.1, 0.0)], (0, -1.62, h), (90, 0, 0), colour="DarkSteel", sides=14)
    a.cyl(0.92, 0.04, (0, -1.835, h), (90, 0, 0), colour="#7A3010", glow=True, sides=14, bevel=0.0, origin="center")
    # intake at the front: a dark mouth with a hub and four vanes
    a.cyl(0.95, 0.05, (0, 1.77, h), (90, 0, 0), colour="Black", sides=14, bevel=0.0, origin='center')
    a.cyl(0.22, 0.1, (0, 1.78, h), (90, 0, 0), colour="Steel", sides=8, bevel=0.0, origin='center')
    for k in range(4):
        ang = math.radians(45 + 90 * k)
        a.box((0.06, 0.04, 0.8), (math.cos(ang) * 0.55, 1.77, h + math.sin(ang) * 0.55), (0, math.degrees(ang) + 90, 0), colour="Steel", bevel=0.0)
    # heat fins along the top and sides, bolts on the band
    for k in range(5):
        y = -1.0 + k * 0.45
        a.box((0.05, 0.22, 0.2), (0, y, h + 1.47), colour="ShipCreamDark", bevel=0.01)
    for k in range(14):
        ang = math.radians(360.0 / 14 * k)
        a.cyl(0.035, 0.03, (math.cos(ang) * 1.5, 0.55, h + math.sin(ang) * 1.5), (0, 90, 0) if False else (0, 0, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    # saddle: the pylon block down to the ground and the front mount flange against the hull
    a.box((1.6, 3.2, 0.3), (0, 0.0, 0.15), colour="DarkSteel", bevel=0.03, rust=0.1)
    a.box((0.9, 2.6, 0.5), (0, 0.0, 0.5), colour="PlateDark", bevel=0.03)
    a.box((2.2, 0.14, 2.2), (0, 1.9, h), colour="DarkSteel", bevel=0.03)
    return a.build(ao=AO, ao_distance=0.7)


# =================================================================================================================
# The door: origin = the door's centre (0, 1.5, 8.2); 3 x 3 x 0.3
# =================================================================================================================

def ship_door():
    a = Asset("ship_door", 506)
    ub(a, (3.0, 3.0, 0.28), (0, 0, 0), "ShipTeal", bevel=0.04)
    ub(a, (2.7, 0.05, 0.3), (0, 0.55, 0), "ShipTealDark", bevel=0.0)            # panel seams
    ub(a, (2.7, 0.05, 0.3), (0, -0.5, 0), "ShipTealDark", bevel=0.0)
    ub(a, (0.05, 3.0, 0.3), (0, 0.0, 0), "ShipTealDark", bevel=0.0)             # the middle seam where the leaves would meet
    ub(a, (2.9, 0.5, 0.31), (0, -1.2, 0), "Black", bevel=0.02)                   # kick plate
    for i in range(7):
        ub(a, (0.2, 0.46, 0.32), (-1.3 + i * 0.43, -1.2, 0), "Hazard", rot=(0, 35, 0) if False else (0, 0, 0), bevel=0.0)
    ub(a, (1.2, 0.34, 0.31), (0, 0.65, 0), "ShipGlass", bevel=0.03)             # window slit
    ub(a, (1.0, 0.06, 0.32), (-0.05, 0.75, 0), "GlassGlint", bevel=0.0)
    ub(a, (2.9, 0.12, 0.3), (0, 1.38, 0), "TallowOrange", bevel=0.02)           # orange header band
    # handles on both faces and a release wheel inside
    ub(a, (0.08, 0.7, 0.06), (1.15, 0.0, 0.185), "Steel", bevel=0.015)
    ub(a, (0.08, 0.7, 0.06), (1.15, 0.0, -0.185), "Steel", bevel=0.015)
    a.lathe([(0.0, -0.01), (0.2, -0.01), (0.22, 0.0), (0.2, 0.01), (0.0, 0.01)], (-1.0, -0.2, 0.15), (90, 0, 0), colour="Red", sides=12)
    for k in range(4):
        ub(a, (0.04, 0.04, 0.06), (-1.0, 0.0 + (k - 1.5) * 0.0, -0.2), "Red", bevel=0.0) if False else None
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# Monitors (origin = the middle of the housing; front = Unity +z for the terminal, -z for the wall board: the caller turns it)
# =================================================================================================================

def monitor(name, w, h, d, seed):
    a = Asset(name, seed)
    bw = 0.08
    ub(a, (w, h, d), (0, 0, 0), "DarkSteel", bevel=0.03)                          # housing: its front face is at z = +d/2
    f = d / 2 + 0.006
    ub(a, (w, bw, 0.012), (0, h / 2 - bw / 2, f), "PlateMid", bevel=0.01)      # bezel bars proud of the front face by 12 mm
    ub(a, (w, bw, 0.012), (0, -h / 2 + bw / 2, f), "PlateMid", bevel=0.01)
    ub(a, (bw, h - 2 * bw, 0.012), (-w / 2 + bw / 2, 0, f), "PlateMid", bevel=0.01)
    ub(a, (bw, h - 2 * bw, 0.012), (w / 2 - bw / 2, 0, f), "PlateMid", bevel=0.01)
    ub(a, (0.1, 0.02, 0.014), (w / 2 - 0.2, -h / 2 + bw / 2, f + 0.001), "TallowOrange", bevel=0.0)   # brand mark
    ub(a, (0.025, 0.025, 0.014), (w / 2 - 0.1, -h / 2 + bw / 2, f + 0.001), "GreenGlow", bevel=0.0, glow=True)   # power light
    for k in range(6):                                                              # vents on the back
        ub(a, (w * 0.5, 0.025, 0.01), (0, -h * 0.3 + k * 0.05, -d / 2 - 0.004), "Black", bevel=0.0)
    return a.build(ao=AO, ao_distance=0.3)


# =================================================================================================================
# Terminal station (origin = (0, 0, -7.3)); chute (-4.3, 0, -7.1); lever; clock; nav table; notice board
# =================================================================================================================

def ship_terminal():
    a = Asset("ship_terminal", 507)
    rng = a.rng
    ub(a, (2.4, 1.1, 0.9), (0, 0.55, 0), "PlateDark", bevel=0.03)                 # desk body: its front face (z = +0.45) stays flat for the plate
    ub(a, (2.42, 0.14, 0.92), (0, 0.07, 0), "Black", bevel=0.01)                  # toe-kick
    ub(a, (2.46, 0.05, 0.96), (0, 1.125, 0), "Steel", bevel=0.02)                 # top
    ub(a, (2.43, 0.06, 0.04), (0, 1.1, 0.46), "TallowOrange", bevel=0.01)         # orange lip under the top edge, front
    for sx in (-1, 1):
        for k in range(4):
            ub(a, (0.004, 0.05, 0.4), (sx * 1.2, 0.5 + 0.12 * k - 0.1, 0.0), "Black", bevel=0.0)   # side vents
    ub(a, (1.0, 0.04, 0.3), (0, 1.17, 0.2), "Rubber", bevel=0.01)                 # keyboard
    for row in range(3):
        for key in range(12):
            ub(a, (0.06, 0.012, 0.06), (-0.44 + key * 0.08, 1.196, 0.11 + row * 0.09), "PlateMid", bevel=0.004)
    ub(a, (0.45, 0.02, 0.28), (0, 1.16, -0.2), "DarkSteel", bevel=0.01)           # stand foot
    ub(a, (0.12, 0.38, 0.07), (0, 1.36, -0.2), "DarkSteel", bevel=0.01)           # neck
    # desk clutter: a paper stack with a stamp, a mug
    ub(a, (0.26, 0.07, 0.34), (0.85, 1.185, 0.15), "Paper", bevel=0.004)
    ub(a, (0.1, 0.07, 0.1), (0.9, 1.255, 0.2), "Red", bevel=0.015)
    a.cyl(0.055, 0.1, (-0.95, 0.15, 1.15), colour="HullWhite", sides=10, bevel=0.005)
    return a.build(ao=AO, ao_distance=0.4)


def ship_chute():
    a = Asset("ship_chute", 508)
    ub(a, (2.0, 1.4, 1.1), (0, 0.7, 0), "TallowOrange", bevel=0.04)               # body: the front face (z = +0.55) stays flat around the INTAKE plate
    ub(a, (2.02, 0.12, 1.12), (0, 0.06, 0), "DarkSteel", bevel=0.02)              # base
    ub(a, (2.05, 0.18, 1.15), (0, 1.32, 0), "DarkSteel", bevel=0.03)              # cap
    for i in range(5):
        ub(a, (0.2, 0.012, 1.0), (-0.8 + i * 0.4, 1.415, 0), "Hazard" if i % 2 == 0 else "Black", bevel=0.0)    # hazard chevrons on the cap
    ub(a, (1.6, 0.5, 0.5), (0, 1.05, 0.4), "DarkSteel", rot=(-35, 0, 0), bevel=0.04)   # hopper lip
    ub(a, (1.4, 0.12, 0.04), (0, 1.15, 0.56), "AmberGlow", bevel=0.0, glow=True)  # the slot
    for sx in (-1, 1):
        ub(a, (0.06, 0.5, 0.06), (sx * 0.95, 0.9, 0.56), "Black", bevel=0.01)     # rubber door flaps' side guides
        ub(a, (0.1, 0.1, 0.1), (sx * 0.85, 1.52, 0.3), "RedGlow", bevel=0.02, glow=True) if False else None
    for sx in (-1, 1):
        for sy in (0.25, 1.15):
            ub(a, (0.04, 0.04, 0.04), (sx * 0.93, sy, 0.56), "Steel", bevel=0.0)
    ub(a, (0.7, 0.03, 0.01), (-0.5, 0.2, 0.555), "Black", bevel=0.0)
    return a.build(ao=AO, ao_distance=0.4)


def ship_lever():
    a = Asset("ship_lever", 509)
    ub(a, (0.7, 1.0, 0.7), (0, 0.5, 0), "PlateDark", bevel=0.04)                   # pedestal: the -z face (z = -0.35) stays flat for the LAUNCH plate
    ub(a, (0.76, 0.12, 0.76), (0, 0.06, 0), "Black", bevel=0.01)
    for i in range(4):
        ub(a, (0.7, 0.1, 0.002), (0, 0.18 + i * 0.0, 0.355), "Hazard", bevel=0.0) if False else None
    ub(a, (0.8, 0.06, 0.8), (0, 1.02, 0), "Hazard", bevel=0.02)                    # top plate
    ub(a, (0.18, 0.04, 0.5), (0, 1.06, 0), "Black", bevel=0.0)                     # the slot
    for sx in (-1, 1):
        for sz in (-1, 1):
            ucyl(a, 0.03, 0.02, (sx * 0.34, 1.055, sz * 0.34), "y", "Steel", sides=6, bevel=0.0, smooth=False)
    return a.build(ao=AO, ao_distance=0.3)


def ship_lever_handle():
    """The lever arm: origin = the pivot (base of the arm), pointing up (+Blender z); in the game it swings about x."""
    a = Asset("ship_lever_handle", 510)
    a.cyl(0.04, 0.55, (0, 0, 0.05), colour="Steel", sides=8, bevel=0.0)
    a.cyl(0.075, 0.12, (0, 0, 0.0), colour="OrangeDeep", sides=8, bevel=0.01)          # rubber boot at the base
    a.lathe([(0.0, 0.0), (0.07, 0.02), (0.1, 0.1), (0.07, 0.18), (0.0, 0.2)], (0, 0, 0.55), colour="GreenGlow", glow=True, sides=10)   # glowing grip knob
    ub(a, (0.1, 0.012, 0.012), (0, 0.55, 0.0), "Rubber", bevel=0.0) if False else None
    return a.build(ao=AO, ao_distance=0.15)


def ship_clock():
    """Origin = the ShiftClock group (5.92, 0, 4.2); the face looks -x. The panel is at x -0.06 .. +0.06 around the group origin."""
    a = Asset("ship_clock", 511)
    ub(a, (0.12, 1.0, 1.3), (0, 1.75, 0), "PlateDark", bevel=0.03)                 # housing
    ub(a, (0.02, 0.56, 1.1), (-0.07, 1.78, 0), "ShipGlass", bevel=0.0)             # dark glass for the digits (text floats 1.5 cm in front)
    for k in range(2):
        ub(a, (0.025, 0.04, 1.1), (-0.07, 1.78 + (0.3 if k == 0 else -0.3), 0), "ShipTealDark", bevel=0.0)
    ub(a, (0.04, 0.1, 0.9), (-0.07, 1.38, 0), "BlueGlow", bevel=0.0, glow=True)     # the night lamp
    for sz in (-0.58, 0.58):
        for sy in (1.4, 2.1):
            ucyl(a, 0.025, 0.02, (-0.065, sy, sz), "x", "Steel", sides=6, bevel=0.0, smooth=False)
    return a.build(ao=AO, ao_distance=0.3)


def ship_navtable():
    a = Asset("ship_navtable", 512)
    ub(a, (1.6, 0.9, 1.2), (0, 0.45, 0), "PlateDark", bevel=0.04)                  # the -z face (z = -0.6) stays flat for the NAV plate
    ub(a, (1.66, 0.06, 1.26), (0, 0.915, 0), "ShipTealDark", bevel=0.02)
    ub(a, (1.64, 0.12, 1.24), (0, 0.06, 0), "Black", bevel=0.01)
    a.cyl(0.55, 0.025, (0, 0, 0.955), colour="#2E9BD6", glow=True, sides=18, bevel=0.0, origin="bottom")    # the hologram projector pad (cyan like the hologram)
    for k in range(6):
        ang = math.radians(60 * k)
        ub(a, (0.06, 0.05, 0.06), (math.cos(ang) * 0.62, 0.95, math.sin(ang) * 0.62), "Steel", bevel=0.01)
    return a.build(ao=AO, ao_distance=0.3)


def ship_noticeboard():
    """Origin = the NoticeBoard group; the board is 3.8 x 1.7 x 0.05 and faces -z. Frame bars and pins only (the sheet is code)."""
    a = Asset("ship_noticeboard", 513)
    ub(a, (3.8, 1.7, 0.05), (0, 0, 0), "Cork", bevel=0.01)
    ub(a, (3.8, 0.125, 0.04), (0, 0.7875, -0.04), "Frame", bevel=0.015)
    ub(a, (3.8, 0.125, 0.04), (0, -0.7875, -0.04), "Frame", bevel=0.015)
    ub(a, (0.125, 1.45, 0.04), (-1.8375, 0, -0.04), "Frame", bevel=0.015)
    ub(a, (0.125, 1.45, 0.04), (1.8375, 0, -0.04), "Frame", bevel=0.015)
    for (x, y) in ((-1.7, 0.66), (1.7, 0.66), (-1.7, -0.66), (1.7, -0.66)):
        a.lathe([(0.0, 0.0), (0.03, 0.0), (0.025, 0.03), (0.0, 0.035)], (x, -0.055, y), (90, 0, 0), colour="Red", sides=8)
    return a.build(ao=AO, ao_distance=0.2)


BUILDERS = [
    ("ship_floor", ship_floor), ("ship_walls", ship_walls), ("ship_ceiling", ship_ceiling), ("ship_exterior", ship_exterior),
    ("ship_engine_pod", ship_engine_pod), ("ship_door", ship_door),
    ("ship_monitor", lambda: monitor("ship_monitor", 1.6, 0.95, 0.08, 520)),
    ("ship_monitor_wall", lambda: monitor("ship_monitor_wall", 3.0, 1.1, 0.08, 521)),
    ("ship_terminal", ship_terminal), ("ship_chute", ship_chute), ("ship_lever", ship_lever), ("ship_lever_handle", ship_lever_handle),
    ("ship_clock", ship_clock), ("ship_navtable", ship_navtable), ("ship_noticeboard", ship_noticeboard),
]


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built = {}
    for name, make in BUILDERS:
        if ONLY and name not in ONLY and name[5:] not in ONLY:
            continue
        print("building", name, flush=True)
        ob = make()
        ob.name = name
        built[name] = ob
        d = ob.dimensions
        print(f"[size] {name}: {d.x:.2f} x {d.y:.2f} x {d.z:.2f}; tris {sum(len(p.vertices) - 2 for p in ob.data.polygons)}", flush=True)
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    if "export" in ARGS:
        os.makedirs(FBX, exist_ok=True)
        for name, ob in built.items():
            hp.export_fbx(ob, os.path.join(FBX, name + ".fbx"))
    if "norender" not in ARGS:
        hp.setup_look(sun_elevation=34, sun_azimuth=325)
        hp.ground(80.0, lumps=0.0)
        shell = [built[n] for n in ("ship_floor", "ship_walls", "ship_ceiling", "ship_exterior") if n in built]
        door = built.get("ship_door")
        if door:
            door.location = (0, 8.2, 1.5)
        pods = []
        if "ship_engine_pod" in built:
            pod = built["ship_engine_pod"]
            pod.location = (-3.6, -10.2, 0)
            p2 = pod.copy()
            hp.link(p2)
            p2.location = (3.6, -10.2, 0)
            pods = [pod, p2]
        if shell:
            for ob in built.values():
                if ob not in shell and ob not in pods and ob is not door:
                    ob.hide_render = True
            shots = [("ship_outside_front", (0, 2.0, 2), 30, 28, 10, 40), ("ship_outside_back", (0, -3, 2), 32, 205, 12, 40),
                     ("ship_outside_side", (0, 0, 2), 36, 90, 8, 38)]
            for name, tgt, dist, yaw, pitch, lens in shots:
                cam = hp.camera("Cam_" + name, tgt, dist, yaw=yaw, pitch=pitch, lens=lens)
                hp.set_fog(dist * 2.5, dist * 9, 0.5)
                hp.render(cam, os.path.join(OUT, name + ".png"))
            # Inside: hide the roof slab and the far side wall for a cutaway? Render from the door end and the back corner instead.
            for ob in built.values():
                ob.hide_render = ob.name not in ("ship_floor", "ship_walls", "ship_ceiling", "ship_door", "ship_terminal", "ship_chute", "ship_lever",
                                                 "ship_lever_handle", "ship_clock", "ship_navtable", "ship_noticeboard", "ship_monitor", "ship_monitor_wall")
            placements = {"ship_terminal": (0, -7.3, 0), "ship_chute": (-4.3, -7.1, 0), "ship_lever": (3.6, 6.4, 0), "ship_clock": (5.92, 4.2, 0),
                          "ship_navtable": (-3.6, 6.4, 0), "ship_noticeboard": (-3.95, 7.97, 3.08), "ship_monitor_wall": (0, -7.96, 3.05)}
            for n, loc in placements.items():
                if n in built:
                    built[n].location = loc
            if "ship_lever_handle" in built:
                built["ship_lever_handle"].location = (3.6, 6.4, 1.0)
            if "ship_monitor" in built:
                built["ship_monitor"].location = (0, -7.5, 1.84)
            hp.setup_look(sun_elevation=60, sun_azimuth=325)
            # open the roof for the preview light by lifting nothing: the ceiling is part of the picture, so light from a lamp
            hp.lamp_light((0, 0, 3.5), colour="LampWhite", energy=1500, size=3, name="Fill")
            hp.lamp_light((0, -4, 3.5), colour="LampWhite", energy=900, size=3, name="Fill2")
            inside = [("ship_inside_spawn", (0.0, 3.0, 1.6), 0.01, 0, 0, 28), ("ship_inside_door", (0.0, 3.0, 1.6), 0.01, 180, 0, 28),
                      ("ship_inside_back", (-3.0, -5.0, 1.6), 0.01, 0, 0, 30)]
            for name, tgt, dist, yaw, pitch, lens in inside:
                cam = bpy.data.objects.new("Cam_" + name, bpy.data.cameras.new("Cam_" + name))
                hp.link(cam)
                cam.data.lens = lens
                cam.data.clip_end = 400
                cam.data.clip_start = 0.1
                import math as m
                if name == "ship_inside_spawn":       # standing at the spawn point looking at the front wall
                    cam.location = (2.5, -1.0, 1.65)
                    look = Vector((-1.0, 8.0, 2.0))
                elif name == "ship_inside_door":      # at the door looking back at the terminal
                    cam.location = (0.0, 7.0, 1.65)
                    look = Vector((-0.5, -8.0, 1.6))
                else:
                    cam.location = (5.2, 7.0, 1.65)
                    look = Vector((-4.0, -3.0, 1.3))
                cam.rotation_euler = (look - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
                hp.set_fog(60, 200, 0.2)
                hp.render(cam, os.path.join(OUT, name + ".png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "round2_ship.blend"))


main()
