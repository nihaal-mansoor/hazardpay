"""
The Contractor in the Tallow & Sons company uniform (docs/art/COMPANY-STYLE.md, TVA-inspired: mid-century utility wear).

  blender -b -P tools/blender/company/crew_company.py -- [noao] [only=shot,shot] [norender]

Importable (the scene is only touched by the functions you call, never at import):

  import crew_company as cc
  root = cc.build_crew(suit=(r, g, b) | None, ao=True)     # character at the origin, feet on z = 0, facing Blender +y
  cc.pose(root, "stand" | "walk" | "carry" | "sitting" | "lying" | "facedown" | "crouch")
  cc.place(root, (x, y, z), yaw_degrees)                     # location + yaw, keeps the pose's own tilt and lift
  c = cc.clone(root, "tag", suit=(r, g, b), accent=None)     # another copy (suit meshes retinted from the neutral grey)

Same joint skeleton as World/CrewModel.cs (Hips, Thigh/Knee L/R, Spine, Head, Shoulder/Elbow L/R; Unity local positions,
Blender = (x, z, y)). Every segment is one mesh whose origin is its joint pivot, with a child mesh '<Segment>_suit' holding
only the suit fabric (and the helmet stripe) in neutral grey 0.8, so the game can tint each crew member. The cream trim,
leather, brass and the face are never tinted.
"""
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
for _p in (HERE, TOOLS):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402

import company as co  # noqa: E402
import hp  # noqa: E402
from hp import Asset  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)


def _lib(name):
    """Another batch script's helpers, without running its main()."""
    path = os.path.join(TOOLS, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


B2 = _lib("dross_batch2.py")
loft, slab, tube, strap, _mk = (B2[k] for k in ("loft", "slab", "tube", "strap", "_mk"))

SUIT = (0.8, 0.8, 0.8)           # the tinted fabric
SUIT_SEAM = (0.66, 0.66, 0.66)   # pockets, flaps
SUIT_DEEP = (0.5, 0.5, 0.5)      # knee pads, turn-ups, elbow patches

hp.PALETTE.update(co.EXTRA)
for _n, _h, _r in co.CORE:
    hp.PALETTE[_n] = _h
hp.PALETTE.update({
    "Skin": "#C9966C", "SkinShade": "#B58157", "Lip": "#8E4A38", "Tooth": "#EFE4C8",
    "Leather": "#6A4129", "LeatherLight": "#86563A", "LeatherDark": "#45291A", "Sole": "#2E2018",
    "Brass": "#B08D57", "BrassLight": "#CFB079", "BrassDark": "#7E6239",
    "Glass": "#1B2A2C", "GlassGlint": "#8DB0AA", "Lens": "#FFE9B8", "AmberGlass": "#6E4116", "AmberGlint": "#E0A04A",
})

# ---------------------------------------------------------------------------------------------------------------
# Skeleton (the same as crew_contractor.py / CrewModel.cs)
# ---------------------------------------------------------------------------------------------------------------
JOINTS = [
    ("Hips", None, (0.0, 0.92, 0.0)),
    ("ThighL", "Hips", (-0.11, -0.02, 0.0)), ("KneeL", "ThighL", (0.0, -0.44, 0.0)),
    ("ThighR", "Hips", (0.11, -0.02, 0.0)), ("KneeR", "ThighR", (0.0, -0.44, 0.0)),
    ("Spine", "Hips", (0.0, 0.1, 0.0)),
    ("Head", "Spine", (0.0, 0.6, 0.0)),
    ("ShoulderL", "Spine", (-0.28, 0.5, 0.0)), ("ElbowL", "ShoulderL", (0.0, -0.32, 0.0)),
    ("ShoulderR", "Spine", (0.28, 0.5, 0.0)), ("ElbowR", "ShoulderR", (0.0, -0.32, 0.0)),
]
SEGMENTS = [j[0] for j in JOINTS]
PARENT = {j[0]: j[1] for j in JOINTS}


def u2b(v):
    return Vector((v[0], v[2], v[1]))


PIVOT = {}
for _n, _p, _l in JOINTS:
    PIVOT[_n] = (PIVOT[_p] if _p else Vector()) + u2b(_l)


def urot(x=0.0, y=0.0, z=0.0):
    """Unity Quaternion.Euler(x, y, z) as a Blender rotation."""
    R = (Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')
         @ Matrix.Rotation(math.radians(z), 3, 'Z'))
    M = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
    return (M @ R @ M).to_quaternion()


# ---------------------------------------------------------------------------------------------------------------
# Shape helpers
# ---------------------------------------------------------------------------------------------------------------

def ell(c, rx, ryf, ryb=None, n=12):
    """A horizontal ring at c: rx across, ryf to the front (+y), ryb to the back."""
    ryb = ryf if ryb is None else ryb
    pts = []
    for i in range(n):
        ang = 2 * math.pi * i / n
        s, c_ = math.sin(ang), math.cos(ang)
        pts.append((c[0] + s * rx, c[1] + c_ * (ryf if c_ > 0 else ryb), c[2]))
    return pts


class Skin:
    """A loft of ell() rings, so decals and trim can sit flush on its facets. rings: (z, rx, ryf[, ryb])."""

    def __init__(self, rings, n=12):
        self.rings = sorted((r[0], r[1], r[2], r[3] if len(r) > 3 else r[2]) for r in rings)
        self.n = n
        self.step = 360.0 / n

    def _v(self, ring, k):
        z, rx, ryf, ryb = ring
        a = 2 * math.pi * k / self.n
        s, c = math.sin(a), math.cos(a)
        return Vector((s * rx, c * (ryf if c > 0 else ryb), z))

    def S(self, th, z):
        R = self.rings
        z = min(max(z, R[0][0]), R[-1][0])
        k = 0
        while k < len(R) - 2 and z > R[k + 1][0]:
            k += 1
        t = (z - R[k][0]) / (R[k + 1][0] - R[k][0])
        i0 = math.floor(th / self.step + 1e-9)
        s = th / self.step - i0
        lo = self._v(R[k], i0).lerp(self._v(R[k], i0 + 1), s)
        hi = self._v(R[k + 1], i0).lerp(self._v(R[k + 1], i0 + 1), s)
        return lo.lerp(hi, t)

    def normal(self, th, z):
        a = self.S(th + 0.05, z) - self.S(th - 0.05, z)
        b = self.S(th, z + 0.0004) - self.S(th, z - 0.0004)
        n = b.cross(a).normalized()
        out = Vector((self.S(th, z).x, self.S(th, z).y, 0.0))
        return -n if n.dot(out) < 0 else n

    def P(self, th, z, off=0.0):
        n = (self.normal(th - 0.6, z) + self.normal(th + 0.6, z)).normalized()
        return self.S(th, z) + n * off

    def pad(self, a, th, z, size, off, colour, **kw):
        """A box w x h x d lying on the surface at (th, z), standing 'off' proud of it."""
        n = (self.normal(th - 0.6, z) + self.normal(th + 0.6, z)).normalized()
        yaw = math.degrees(math.atan2(-n.x, n.y))
        pos = self.S(th, z) + n * (off + size[2] / 2)
        return a.box((size[0], size[2], size[1]), tuple(pos), (0, 0, yaw), colour=colour, **kw)


def band(a, centre, r, h, colour, sides=10):
    return a.cyl(r, h, centre, colour=colour, sides=sides, bevel=0.0, origin='center')


def snap(a, p, colour="Brass", r=0.008, yaw=0.0, pitch=-90.0, h=0.005):
    """A brass snap or button facing along (yaw, pitch) (default: forward, +y)."""
    return a.cyl(r, h, p, rot=(pitch, 0, yaw), colour=colour, sides=8, bevel=0.0, origin='center')


def letters(a, text, box, origin, right, up, colour, font=co.STENCIL, lift=0.0025):
    return co.letters(a, [text], box, origin, right, up, colour, font=font, lift=lift)


# ---------------------------------------------------------------------------------------------------------------
# Hips: coverall waist, leather utility belt, brass buckle, three pouches
# ---------------------------------------------------------------------------------------------------------------
HIP_RINGS = [(0.775, 0.05, 0.04), (0.80, 0.13, 0.085), (0.85, 0.19, 0.12), (0.92, 0.2, 0.135), (1.0, 0.185, 0.13, 0.125),
             (1.07, 0.165, 0.115)]


def build_hips(a, s):
    loft(s, [ell((0, 0, r[0]), *r[1:]) for r in HIP_RINGS], SUIT, smooth=True)
    # Belt: wide leather, a cream keeper stitch line top and bottom, brass oval buckle with a tongue.
    loft(a, [ell((0, 0, 0.962), 0.206, 0.146, 0.141), ell((0, 0, 1.026), 0.2, 0.142, 0.137)], "Leather", edge="LeatherLight")
    a.box((0.078, 0.02, 0.064), (0, 0.154, 0.994), colour="Brass", edge="BrassLight", bevel=0.01)
    a.box((0.046, 0.024, 0.036), (0, 0.157, 0.994), colour="LeatherDark", bevel=0.0)
    a.box((0.012, 0.026, 0.05), (0.0, 0.158, 0.994), colour="BrassLight", bevel=0.0)
    # Right hip: a deep pouch with a flap, brass snap and a cream T&S tab.
    a.box((0.06, 0.11, 0.115), (0.2, 0.045, 0.95), rot=(0, 0, 16), colour="Leather", edge="LeatherLight", bevel=0.014)
    a.box((0.068, 0.118, 0.034), (0.202, 0.046, 0.996), rot=(0, 0, 16), colour="LeatherLight", bevel=0.004)
    snap(a, (0.236, 0.048, 0.99), yaw=16 + 90, pitch=0, r=0.009)
    # Left hip: two small cartridge-style pouches.
    for k, y in enumerate((0.01, 0.075)):
        a.box((0.05, 0.05, 0.085), (-0.2, y, 0.955), rot=(0, 0, -16), colour="Leather", edge="LeatherLight", bevel=0.012)
        a.box((0.054, 0.054, 0.024), (-0.2, y, 0.992), rot=(0, 0, -16), colour="LeatherLight", bevel=0.004)
    # Back: a flat tool roll under the pack.
    a.box((0.15, 0.05, 0.085), (0, -0.152, 0.965), colour="Leather", edge="LeatherLight", bevel=0.014)
    a.box((0.156, 0.056, 0.026), (0, -0.153, 1.0), colour="LeatherLight", bevel=0.004)


# ---------------------------------------------------------------------------------------------------------------
# Legs: straight mid-century trousers with a cream outseam stripe, turn-ups, lace-up work boots
# ---------------------------------------------------------------------------------------------------------------
TH_Z = [1.0, 0.97, 0.9, 0.78, 0.64, 0.53, 0.46, 0.415, 0.392]
TH_Y = [0, 0, 0.005, 0.012, 0.012, 0.005, 0, 0, 0]
TH_R = [0.05, 0.088, 0.104, 0.103, 0.092, 0.08, 0.074, 0.055, 0.025]


def build_thigh(a, s, sx):
    x = sx * 0.11
    tube(s, [(x, y, z) for y, z in zip(TH_Y, TH_Z)], TH_R, SUIT, sides=10)
    # Cream outseam piping (down the outside of the leg, just proud of the facet).
    pts = [(x + sx * (0.951 * r + 0.001), y, z) for z, y, r in zip(TH_Z, TH_Y, TH_R) if 0.54 <= z <= 0.92]
    tube(a, pts, [0.0055] * len(pts), "Cream", sides=4, smooth=False)
    if sx < 0:
        # Cargo pocket with a flap on the left thigh and a brass snap.
        s.box((0.016, 0.13, 0.15), (x + sx * 0.09, 0.01, 0.69), colour=SUIT_SEAM, bevel=0.005)
        s.box((0.02, 0.136, 0.045), (x + sx * 0.0915, 0.01, 0.762), colour=SUIT_DEEP, bevel=0.0)
        snap(a, (x + sx * 0.1035, 0.01, 0.745), yaw=(90 if sx > 0 else -90), pitch=0, r=0.01)
    else:
        # Right thigh: a rule pocket (slim) with a brass rule tip showing.
        s.box((0.016, 0.05, 0.19), (x + sx * 0.088, 0.045, 0.7), colour=SUIT_SEAM, bevel=0.005)
        a.box((0.012, 0.014, 0.04), (x + sx * 0.09, 0.045, 0.812), colour="BrassLight", bevel=0.002)


SH_Z = [0.525, 0.5, 0.46, 0.38, 0.3, 0.22, 0.16]
SH_R = [0.025, 0.062, 0.078, 0.08, 0.075, 0.068, 0.066]
SH_Y = [0, 0, 0, -0.005, -0.01, -0.005, 0]


def build_shin(a, s, sx):
    x = sx * 0.11
    tube(s, [(x, y, z) for y, z in zip(SH_Y, SH_Z)], SH_R, SUIT, sides=10)
    # Outseam piping again, and a trouser turn-up (cuff) over the boot top.
    pts = [(x + sx * (0.951 * r + 0.001), y, z) for z, y, r in zip(SH_Z, SH_Y, SH_R) if 0.28 <= z <= 0.46]
    tube(a, pts, [0.0055] * len(pts), "Cream", sides=4, smooth=False)
    loft(s, [ell((x, -0.006, 0.205), 0.086, 0.086, n=12), ell((x, -0.006, 0.225), 0.092, 0.092, n=12),
             ell((x, -0.006, 0.265), 0.088, 0.088, n=12)], SUIT_SEAM, smooth=False)
    # Knee patch (a darker suit panel) on the front of the knee.
    s.box((0.105, 0.03, 0.125), (x, 0.072, 0.46), rot=(-6, 0, 0), colour=SUIT_DEEP, bevel=0.016)
    snap(a, (x, 0.0895, 0.5), yaw=0, pitch=-90 - 6, r=0.006, h=0.006)
    # Lace-up work boot: chunky sole with a cream welt, leather upper, toe cap, heel, tongue and laces.
    a.box((0.126, 0.29, 0.045), (x, 0.035, 0.0225), colour="Sole", edge="Sole", bevel=0.008)
    a.box((0.118, 0.24, 0.085), (x, 0.03, 0.0875), colour="Leather", edge="LeatherLight", bevel=0.024)
    a.box((0.116, 0.09, 0.066), (x, 0.145, 0.078), colour="LeatherLight", edge="Leather", bevel=0.022)
    a.cyl(0.077, 0.16, (x, -0.012, 0.075), colour="Leather", edge="LeatherLight", sides=12, bevel=0.0)
    a.cyl(0.0775, 0.02, (x, -0.012, 0.21), colour="LeatherDark", sides=12, bevel=0.0)   # padded collar
    a.box((0.056, 0.026, 0.13), (x, 0.064, 0.158), rot=(-8, 0, 0), colour="LeatherLight", bevel=0.004)  # tongue
    for z in (0.11, 0.145, 0.18):
        yy = 0.081 + 0.139 * (z - 0.158)
        a.box((0.07, 0.007, 0.008), (x, yy + 0.003, z), rot=(-8, 0, 0), colour="Cream", bevel=0.0)
        for ex in (-0.034, 0.034):
            a.cyl(0.005, 0.006, (x + ex, yy - 0.001, z), rot=(-90, 0, 0), colour="Brass", sides=6, bevel=0.0, origin='center')
    a.box((0.034, 0.02, 0.05), (x, -0.098, 0.2), colour="LeatherDark", bevel=0.0)   # pull tab


# ---------------------------------------------------------------------------------------------------------------
# Torso: coverall with camp collar, placket and brass buttons, two chest pockets, badge, name tape, harness, satchel
# ---------------------------------------------------------------------------------------------------------------
TORSO_RINGS = [(0.99, 0.165, 0.115), (1.06, 0.175, 0.125, 0.12), (1.18, 0.182, 0.135, 0.125), (1.3, 0.19, 0.145, 0.13),
               (1.42, 0.198, 0.14, 0.13), (1.5, 0.2, 0.125, 0.12), (1.55, 0.18, 0.105), (1.59, 0.12, 0.085),
               (1.625, 0.065, 0.06)]
TORSO = Skin(TORSO_RINGS)


def build_torso(a, s):
    loft(s, [ell((0, 0, r[0]), *r[1:]) for r in TORSO_RINGS], SUIT, smooth=True)
    sk = TORSO
    # Placket: a cream strip down the front with brass buttons.
    pts = [(0, sk.S(0, z).y + 0.006, z) for z in (1.57, 1.42, 1.3, 1.18, 1.06, 0.995)]
    strap(a, pts, 0.04, (1, 0, 0), "Cream", thick=0.006)
    for z in (1.5, 1.4, 1.3, 1.2, 1.1, 1.02):
        snap(a, (0, sk.S(0, z).y + 0.0125, z), r=0.0085, h=0.006)
    # Camp collar: a stand ring of cream and two flat wings lying on the chest.
    loft(a, [ell((0, 0, 1.575), 0.1, 0.082, n=12), ell((0, 0, 1.615), 0.092, 0.08, n=12), ell((0, 0, 1.65), 0.082, 0.075, n=12)],
         "Cream", edge="CreamLight")
    # Chest pockets (suit panels with a cream piped flap and a brass snap).
    for sx in (-1, 1):
        th = sx * 27
        sk.pad(s, th, 1.33, (0.09, 0.1, 0.014), 0.001, SUIT_SEAM, bevel=0.006)
        sk.pad(a, th, 1.374, (0.094, 0.034, 0.006), 0.0145, "Cream", bevel=0.0)
        n = (sk.normal(th - 0.6, 1.33) + sk.normal(th + 0.6, 1.33)).normalized()
        p = sk.S(th, 1.355) + n * 0.0205
        snap(a, tuple(p), yaw=math.degrees(math.atan2(-n.x, n.y)) + 0, pitch=-90, r=0.007)
    # Between the straps and the placket: the Tallow & Sons badge (brass, stencilled T&S) on the right, a cream name tape
    # on the left (both lie on one facet of the chest, their text a hair above them).
    for th, size, colour, text, box, font in ((15, (0.05, 0.034, 0.006), "Brass", "T&S", (-0.02, -0.0105, 0.02, 0.0105), co.STENCIL),
                                              (-15, (0.052, 0.024, 0.005), "CreamShade", "CONTRACTOR", (-0.023, -0.006, 0.023, 0.006), co.PAPER)):
        sk.pad(a, th, 1.485, size, 0.0015, colour, bevel=0.003)
        nn = (sk.normal(th - 0.6, 1.485) + sk.normal(th + 0.6, 1.485)).normalized()
        c = sk.S(th, 1.485) + nn * (0.0015 + size[2])
        rt = Vector((-nn.y, nn.x, 0)).normalized()   # the viewer's right, looking at the surface from outside
        letters(a, text, box, tuple(c), tuple(rt), (0, 0, 1), "WalnutDark", font=font)
    for sx in (-1, 1):
        x = sx * 0.12
        strap(a, [(x, 0.158, 1.43), (x, 0.13, 1.52), (x, 0.078, 1.582), (x, -0.02, 1.604), (x, -0.1, 1.57), (x, -0.135, 1.5)],
              0.05, (1, 0, 0), "Leather", thick=0.012)
        a.box((0.036, 0.008, 0.044), (x, 0.158, 1.43), rot=(-5, 0, 0), colour="Brass", bevel=0.003)
    # Satchel: leather body with a cream-edged flap, two brass buckles and a rolled blanket across the top.
    a.box((0.31, 0.12, 0.33), (0, -0.2, 1.31), colour="Leather", edge="LeatherLight", bevel=0.03)
    a.box((0.318, 0.13, 0.14), (0, -0.2, 1.4), colour="LeatherLight", edge="Leather", bevel=0.022)
    a.box((0.31, 0.01, 0.014), (0, -0.2685, 1.332), colour="Cream", bevel=0.0)
    for sx in (-1, 1):
        a.box((0.03, 0.01, 0.12), (sx * 0.095, -0.274, 1.38), colour="LeatherDark", bevel=0.0)
        a.box((0.032, 0.012, 0.03), (sx * 0.095, -0.28, 1.335), colour="Brass", bevel=0.003)
    a.cyl(0.05, 0.34, (0, -0.205, 1.5), rot=(0, 90, 0), colour="Olive", edge="OliveLight", sides=10, bevel=0.0, origin='center')
    for sx in (-1, 1):
        a.cyl(0.0525, 0.026, (sx * 0.085, -0.205, 1.5), rot=(0, 90, 0), colour="LeatherDark", sides=10, bevel=0.0,
              origin='center')
    # T&S patch on the flap (stencilled, cream on teal).
    a.box((0.1, 0.006, 0.05), (0, -0.2635, 1.4), colour="Teal", bevel=0.002)
    letters(a, "T&S", (-0.04, -0.016, 0.04, 0.016), (0, -0.2665, 1.4), (1, 0, 0), (0, 0, 1), "Cream")


# ---------------------------------------------------------------------------------------------------------------
# Head: friendly face, round brass-rimmed goggles, a mid-century hard hat with brim ridge, brass lamp, crew stripe
# ---------------------------------------------------------------------------------------------------------------
HEAD_RINGS = [(1.60, 0.045, 0.045), (1.645, 0.062, 0.062), (1.675, 0.066, 0.082, 0.056), (1.71, 0.085, 0.095, 0.088),
              (1.76, 0.092, 0.1, 0.094), (1.80, 0.09, 0.098, 0.094), (1.84, 0.08, 0.085, 0.08), (1.88, 0.05, 0.055, 0.05)]
HEAD = Skin(HEAD_RINGS)
DOME = [(0.125, 0.0), (0.127, 0.02), (0.12, 0.05), (0.103, 0.085), (0.072, 0.112), (0.037, 0.127), (0.0, 0.132)]
DOME_Z, DOME_SY, DOME_N = 1.84, 1.08, 16
HEAD_SCALE = 1.1


def dome_r(h):
    for (r0, z0), (r1, z1) in zip(DOME, DOME[1:]):
        if z0 <= h <= z1:
            return r0 + (r1 - r0) * (h - z0) / (z1 - z0)
    return DOME[-1][0]


SHELL_LOW = [(0.075, 1.64), (0.098, 1.66), (0.112, 1.68), (0.122, 1.70), (0.13, 1.74), (0.132, 1.78), (0.13, 1.82), (0.126, 1.84)]
SHELL = SHELL_LOW + [(r, DOME_Z + z) for r, z in DOME[1:]]     # one closed rounded shell, neck seal to crown
HEAD_STYLE = "visor"   # default: "visor" (A: smoked amber visor) or "mask" (B: respirator + goggles); build_crew(head=...) overrides


def shell_r(z):
    for (r0, z0), (r1, z1) in zip(SHELL, SHELL[1:]):
        if z0 <= z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return SHELL[-1][0]


def crescent(s_or_a, levels, k0, k1, out, inn, colour):
    """A curved panel on the shell's front (lathe vertices k0..k1, 22.5 degrees apart, 90 degrees = straight ahead): a loft of thin
    crescent rings at the given profile heights, 'out' outside the shell and 'inn' inside it."""
    rings = []
    for z in levels:
        r = shell_r(z)
        pt = lambda k, o: (math.cos(2 * math.pi * k / DOME_N) * (r + o), math.sin(2 * math.pi * k / DOME_N) * (r + o) * DOME_SY, z)
        rings.append([pt(k, out) for k in range(k0, k1 + 1)] + [pt(k, inn) for k in range(k1, k0 - 1, -1)])
    loft(s_or_a, rings, colour, smooth=False)


def build_head(a, s, style=None):
    """A full-face retro helmet: no face at all. A: a cream rounded shell with a smoked amber visor in a brass rim; B: the same
    shell with brass-rimmed amber goggles and an olive respirator. Brass lamp housing, brim, crest ridge, stripe in the crew colour."""
    style = style or HEAD_STYLE

    def stretch(bm, rng):
        for v in bm.verts:
            v.co.y *= DOME_SY
    a.lathe([(r, z) for r, z in SHELL], (0, 0, 0), colour="Cream", edge="CreamLight", sides=DOME_N, squash=stretch)
    # Rubber neck seal (dark) where the shell meets the collar.
    a.cyl(0.084, 0.02, (0, 0, 1.628), colour="WalnutDark", sides=12, bevel=0.0)
    brim = [(0.0, 0.0), (0.147, 0.0), (0.162, 0.004), (0.167, 0.013), (0.158, 0.021), (0.0, 0.021)]

    def peaked(bm, rng):
        for v in bm.verts:
            v.co.y *= DOME_SY * (1.3 if v.co.y > 0 else 1.0)
    a.lathe(brim, (0, 0, DOME_Z - 0.006), colour="CreamShade", edge="Cream", sides=DOME_N, squash=peaked, smooth=False)
    path = [(0, r * DOME_SY + 0.004, DOME_Z + z + 0.004) for r, z in DOME[2:]] + \
           [(0, -r * DOME_SY - 0.004, DOME_Z + z + 0.004) for r, z in reversed(DOME[2:-1])]
    tube(a, path, [0.0105] * len(path), "CreamShade", sides=5, smooth=False)
    if style == "visor":
        crescent(a, (1.68, 1.70, 1.74, 1.78, 1.82, 1.84), 1, 7, 0.006, -0.003, "Brass")           # brass rim
        crescent(a, (1.70, 1.74, 1.78, 1.82), 2, 6, 0.0115, -0.003, "AmberGlass")                  # smoked amber glass
        def gp(k, z, o=0.0131):   # a point on the glass at fractional vertex index k (flat between lathe vertices)
            r = shell_r(z) + o
            k0 = math.floor(k)
            v = lambda kk: Vector((math.cos(2 * math.pi * kk / DOME_N) * r, math.sin(2 * math.pi * kk / DOME_N) * r * DOME_SY, z))
            return tuple(v(k0).lerp(v(k0 + 1), k - k0))
        slab(a, [gp(3.12, 1.806), gp(3.34, 1.806), gp(3.62, 1.783), gp(3.4, 1.783)], 0.0016, "AmberGlint")
        slab(a, [gp(3.7, 1.806), gp(3.8, 1.806), gp(3.9, 1.795), gp(3.8, 1.795)], 0.0016, "AmberGlint")
    else:
        for sx in (-1, 1):
            x = sx * 0.05
            y = shell_r(1.77) * DOME_SY + 0.012
            a.cyl(0.042, 0.022, (x, y, 1.77), rot=(-90, 0, 0), colour="Brass", edge="BrassLight", sides=14, bevel=0.0, origin='center')
            a.cyl(0.034, 0.027, (x, y + 0.0005, 1.77), rot=(-90, 0, 0), colour="AmberGlass", sides=14, bevel=0.0, origin='center')
        a.box((0.02, 0.014, 0.016), (0, y, 1.772), colour="Brass", bevel=0.002)
        oct_ = [(math.cos(2 * math.pi * i / 8), math.sin(2 * math.pi * i / 8)) for i in range(8)]
        loft(a, [[(x * 0.075, 0.135, 1.69 + z * 0.052) for x, z in oct_], [(x * 0.06, 0.18, 1.69 + z * 0.042) for x, z in oct_],
                 [(x * 0.035, 0.205, 1.69 + z * 0.026) for x, z in oct_]], "Olive", smooth=True)
        for sx in (-1, 1):
            p = Vector((sx * 0.085, 0.155, 1.688))
            d = Vector((sx * math.sin(math.radians(38)), math.cos(math.radians(38)), 0))
            rot = (-90, 0, sx * -38)
            a.cyl(0.036, 0.03, tuple(p), rot=rot, colour="Cream", sides=10, bevel=0.0, origin='center')
            a.cyl(0.038, 0.012, tuple(p + d * 0.02), rot=rot, colour="Brass", sides=10, bevel=0.0, origin='center')
        a.cyl(0.02, 0.016, (0, 0.213, 1.69), rot=(-90, 0, 0), colour="Brass", sides=8, bevel=0.0, origin='center')
    # Brass lamp housing on the front of the crown, with its glowing lens.
    a.box((0.05, 0.034, 0.05), (0, 0.128, 1.9), colour="BrassDark", bevel=0.004)
    a.cyl(0.032, 0.05, (0, 0.15, 1.9), rot=(-90, 0, 0), colour="Brass", edge="BrassLight", sides=12, bevel=0.0, origin='center')
    a.cyl(0.036, 0.012, (0, 0.18, 1.9), rot=(-90, 0, 0), colour="BrassLight", sides=12, bevel=0.0, origin='center')
    a.cyl(0.025, 0.006, (0, 0.1875, 1.9), rot=(-90, 0, 0), colour="Lens", sides=12, bevel=0.0, glow=True, origin='center')
    for sx in (-1, 1):   # rivet caps at the sides of the crown
        a.cyl(0.011, 0.01, (sx * (shell_r(DOME_Z + 0.045) + 0.006), 0.0, DOME_Z + 0.045), rot=(0, 90, 0), colour="Brass", sides=8,
              bevel=0.0, origin='center')
    # Stripe band (suit mesh: tinted per crew) round the crown, exactly on its facets.
    rings = []
    for h in (0.026, 0.046):
        r = shell_r(DOME_Z + h) + 0.0035
        rings.append([(math.cos(2 * math.pi * k / DOME_N) * r, math.sin(2 * math.pi * k / DOME_N) * r * DOME_SY, DOME_Z + h)
                      for k in range(DOME_N)])
    loft(s, rings, SUIT, smooth=False)
    pv = Vector((0, 0, 1.62))
    m = Matrix.Translation(pv) @ Matrix.Scale(HEAD_SCALE, 4) @ Matrix.Translation(-pv)
    for ob in list(a.parts) + list(s.parts):
        ob.data.transform(m)



# ---------------------------------------------------------------------------------------------------------------
# Arms: sleeves with cream shoulder yoke piping, knit cuffs, leather gloves; a brass wrist watch on the left
# ---------------------------------------------------------------------------------------------------------------
ARM_Z = [1.598, 1.585, 1.56, 1.52, 1.44, 1.33, 1.24, 1.2, 1.16]
ARM_R = [0.02, 0.04, 0.058, 0.066, 0.062, 0.057, 0.053, 0.051, 0.032]


def arm_r(z):
    for i in range(len(ARM_Z) - 1):
        z0, z1 = ARM_Z[i], ARM_Z[i + 1]
        if z1 <= z <= z0:
            return ARM_R[i] + (ARM_R[i + 1] - ARM_R[i]) * (z0 - z) / (z0 - z1)
    return ARM_R[-1]


def build_upper_arm(a, s, sx):
    x = sx * 0.28
    tube(s, [(x, 0, z) for z in ARM_Z], ARM_R, SUIT, sides=10)
    # Cream piping down the outer sleeve and a brass-snap shoulder tab.
    pts = [(x + sx * (0.951 * arm_r(z) + 0.001), 0, z) for z in (1.5, 1.44, 1.38, 1.3, 1.24)]
    tube(a, pts, [0.0055] * len(pts), "Cream", sides=4, smooth=False)
    # Tallow & Sons sleeve patch: a cream disc with a burnt-orange T&S, high on the outer arm.
    ro = 0.951 * arm_r(1.4) + 0.0015
    a.cyl(0.027, 0.006, (x + sx * ro, 0.0, 1.4), rot=(0, 90 * sx, 0), colour="Cream", sides=14, bevel=0.0, origin='center')
    letters(a, "T&S", (-0.019, -0.0075, 0.019, 0.0075), (x + sx * (ro + 0.0057), 0.0, 1.4), (0, sx, 0), (0, 0, 1),
            "BurntOrange")


def build_forearm(a, s, sx):
    x = sx * 0.28
    tube(s, [(x, 0, 1.255), (x, 0, 1.245), (x, 0, 1.225), (x, 0, 1.2), (x, 0.003, 1.12), (x, 0.005, 1.03), (x, 0.005, 0.98)],
         [0.018, 0.034, 0.048, 0.053, 0.051, 0.046, 0.043], SUIT, sides=10)
    # Elbow patch (darker suit panel), then a ribbed cream knit cuff over the wrist.
    s.box((0.04, 0.012, 0.09), (x, -0.052, 1.215), rot=(-4, 0, 0), colour=SUIT_DEEP, bevel=0.005)
    loft(a, [ell((x, 0.005, 0.925), 0.046, 0.046, n=10), ell((x, 0.005, 0.945), 0.056, 0.056, n=10),
             ell((x, 0.005, 1.0), 0.058, 0.058, n=10), ell((x, 0.005, 1.016), 0.052, 0.052, n=10)], "Cream", smooth=True)
    for z in (0.958, 0.976, 0.994):
        band(a, (x, 0.005, z), 0.0592, 0.0065, "CreamShade")
    # Leather work glove: padded fist, curled fingers, thumb, a brass snap on the back of the hand.
    a.box((0.064, 0.104, 0.1), (x, 0.012, 0.88), colour="Leather", edge="LeatherLight", bevel=0.02)
    a.box((0.062, 0.1, 0.066), (x - sx * 0.004, 0.024, 0.812), rot=(14, 0, 0), colour="Leather", edge="LeatherLight", bevel=0.02)
    a.box((0.034, 0.036, 0.07), (x - sx * 0.016, 0.068, 0.885), rot=(-28, 0, 0), colour="Leather", bevel=0.0)
    for z, w in ((0.9, 0.08), (0.855, 0.086)):
        a.box((0.008, w, 0.01), (x + sx * 0.0345, 0.014, z), colour="LeatherDark", bevel=0.0)
    snap(a, (x + sx * 0.034, 0.012, 0.915), yaw=(90 if sx > 0 else -90), pitch=0, r=0.0095)
    if sx < 0:
        # Brass wrist watch on the left wrist: leather strap, brass case, cream dial.
        band(a, (x, 0.005, 1.075), 0.0535, 0.024, "LeatherDark")
        a.cyl(0.03, 0.013, (x + sx * 0.052, 0.005, 1.075), rot=(0, 90, 0), colour="Brass", edge="BrassLight", sides=12, bevel=0.0,
              origin='center')
        a.cyl(0.024, 0.006, (x + sx * 0.0605, 0.005, 1.075), rot=(0, 90, 0), colour="Cream", sides=12, bevel=0.0, origin='center')
        a.box((0.003, 0.003, 0.019), (x + sx * 0.0645, 0.005, 1.0805), colour="WalnutDark", bevel=0.0)
        a.box((0.003, 0.012, 0.003), (x + sx * 0.0645, 0.011, 1.075), colour="WalnutDark", bevel=0.0)


# ---------------------------------------------------------------------------------------------------------------
# Finishing: dust, light gradient, ambient occlusion over the whole body, joints
# ---------------------------------------------------------------------------------------------------------------

def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def gradient(ob, amount=0.12):
    attr = ob.data.color_attributes["Col"]
    me = ob.data
    for p in me.polygons:
        if p.material_index == 1:
            continue
        up = 1.0 + amount * p.normal.z * 0.5
        for li in p.loop_indices:
            z = me.vertices[me.loops[li].vertex_index].co.z
            k = up * (1.0 - amount * 0.8 * (1.0 - min(1.0, z / 0.5)))
            c = attr.data[li].color_srgb
            attr.data[li].color_srgb = (min(1, c[0] * k), min(1, c[1] * k), min(1, c[2] * k), c[3])


def dust(ob, centre, radius, colour="Concrete", cap=0.4):
    """A little dust on the boots (blotches by distance from a point)."""
    attr = ob.data.color_attributes["Col"]
    for p in ob.data.polygons:
        if p.material_index == 1:
            continue
        f = max(0.0, 1.0 - (p.center - Vector(centre)).length / radius)
        if f < 0.25:
            continue
        for li in p.loop_indices:
            c = attr.data[li].color_srgb
            m = hp.mix((c[0], c[1], c[2]), colour, min(cap, f * 0.6))
            attr.data[li].color_srgb = (*m, c[3])


def bake_ao_group(objs, distance=0.3, strength=0.6):
    """hp.bake_ao, but with the whole body visible, so the arms shade the flanks and the pack shades the back."""
    scene = bpy.context.scene
    engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 64
    scene.cycles.device = 'CPU'
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = distance
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=50)
    floor = hp.mesh_object("_bake_floor", bm)
    floor.location.z = -0.002
    hidden = []
    for o in scene.objects:
        if o not in objs and o is not floor and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    for ob in objs:
        me = ob.data
        ao_attr = me.color_attributes.new("AO", 'BYTE_COLOR', 'CORNER')
        for o in scene.objects:
            o.select_set(False)
        me.color_attributes.active_color = ao_attr
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
        c_attr, ao_attr = me.color_attributes["Col"], me.color_attributes["AO"]
        for i in range(len(me.loops)):
            a = max(ao_attr.data[i].color[0], 0.4)
            k = 1.0 - strength * (1.0 - a)
            c = c_attr.data[i].color_srgb
            if c[3] < 0.5:
                continue
            c_attr.data[i].color_srgb = (c[0] * k, c[1] * k, c[2] * k, c[3])
        me.color_attributes.remove(me.color_attributes["AO"])
        me.color_attributes.active_color = me.color_attributes["Col"]
    fm = floor.data
    bpy.data.objects.remove(floor)
    bpy.data.meshes.remove(fm)
    for o in hidden:
        o.hide_render = False
    scene.render.engine = engine


def tint(ob, colour):
    """What the game will do: the 0.8 suit grey becomes the crew colour (multiply by colour / 0.8), from the neutral copy."""
    me = ob.data
    if "ColN" not in me.color_attributes:
        return
    src, dst = me.color_attributes["ColN"], me.color_attributes["Col"]
    k = [1.0, 1.0, 1.0] if colour is None else [c / SUIT[0] for c in colour]
    for i in range(len(me.loops)):
        c = src.data[i].color_srgb
        dst.data[i].color_srgb = (min(1, c[0] * k[0]), min(1, c[1] * k[1]), min(1, c[2] * k[2]), c[3])


def build_crew(suit=None, ao=True, name="Crew", head=None):
    """Builds the 11 segments (+ their _suit meshes) and returns the root empty (at the origin, feet on z = 0, facing +y).
    suit: sRGB (r, g, b) 0-1 to tint the suit fabric, or None for the neutral grey the game tints itself."""
    assets = {}
    for n in SEGMENTS:
        assets[n] = (Asset(n, seed=sum(map(ord, n))), Asset(n + "_suit", seed=7 + len(n)))
    build_hips(*assets["Hips"])
    build_torso(*assets["Spine"])
    build_head(*assets["Head"], style=head)
    for sx, side in ((-1, "L"), (1, "R")):
        build_thigh(*assets["Thigh" + side], sx)
        build_shin(*assets["Knee" + side], sx)
        build_upper_arm(*assets["Shoulder" + side], sx)
        build_forearm(*assets["Elbow" + side], sx)

    whole = Asset("crew_all")
    whole.parts = [p for pair in assets.values() for a in pair for p in a.parts]
    found = whole.resolve()
    print(f"[z-fight] whole body: {found} unresolved coplanar pairs")
    Asset.issues += found

    objs = {}
    for n, (a, s) in assets.items():
        objs[n] = a.build(ao=False, gradient=0.0)
        objs[n + "_suit"] = s.build(ao=False, gradient=0.0)
    for side, sx in (("L", -1), ("R", 1)):
        dust(objs["Knee" + side], (sx * 0.11, 0.05, 0.0), 0.2)
    body = list(objs.values())
    for ob in body:
        gradient(ob)
    if ao:
        bake_ao_group(body)
    for n in SEGMENTS:   # the neutral grey, kept so a copy can be tinted again
        me = objs[n + "_suit"].data
        me.color_attributes.new("ColN", 'BYTE_COLOR', 'CORNER')
        for i in range(len(me.loops)):
            me.color_attributes["ColN"].data[i].color_srgb = me.color_attributes["Col"].data[i].color_srgb
        me.color_attributes.active_color = me.color_attributes["Col"]

    root = bpy.data.objects.new(name, None)
    root.empty_display_size = 0.3
    root.rotation_mode = 'QUATERNION'
    hp.link(root)
    for n in SEGMENTS:
        pv = PIVOT[n]
        for ob in (objs[n], objs[n + "_suit"]):
            ob.data.transform(Matrix.Translation(-pv))
            ob.rotation_mode = 'QUATERNION'
        main = objs[n]
        par = objs[PARENT[n]] if PARENT[n] else root
        main.parent = par
        main.location = pv - (PIVOT[PARENT[n]] if PARENT[n] else Vector())
        suit_ob = objs[n + "_suit"]
        suit_ob.parent = main
        suit_ob.location = (0, 0, 0)
    total = 0
    for n in SEGMENTS:
        t1, t2 = triangles(objs[n]), triangles(objs[n + "_suit"])
        total += t1 + t2
    print(f"[tris] crew total: {total}")
    root["tris"] = total
    if suit is not None:
        for n in SEGMENTS:
            tint(objs[n + "_suit"], suit)
    root["suit"] = list(suit) if suit is not None else [0.8, 0.8, 0.8]
    return root


# ---------------------------------------------------------------------------------------------------------------
# Poses (CrewModel.Walk / SetPose), copies, placing
# ---------------------------------------------------------------------------------------------------------------

def joints(root):
    return {o.name.split(".")[0].split("#")[0]: o for o in [root] + list(root.children_recursive)}


LIFT = 0.2   # SetPose(Lying / FaceDown) lifts the root


def pose(root, kind):
    """stand, walk, carry, crouch, sitting, lying, facedown. Lying and facedown tip the root and lift it like SetPose;
    use place() to put it somewhere (it keeps that tilt and lift)."""
    j = joints(root)
    for n in SEGMENTS:
        j[n].rotation_quaternion = Quaternion()
    j["Hips"].location = PIVOT["Hips"]
    root.rotation_mode = 'QUATERNION'
    root.rotation_quaternion = Quaternion()
    root["pose"] = kind
    if kind == "walk":   # Walk at 4 m/s, mid-stride (phase 1.27)
        ph = 1.27
        s = math.sin(ph)
        swing = s * 32
        j["Hips"].location = Vector((0, 0, 0.92 + abs(s) * 0.035))
        j["ThighL"].rotation_quaternion = urot(-swing)
        j["ThighR"].rotation_quaternion = urot(swing)
        j["KneeL"].rotation_quaternion = urot(max(0.0, math.sin(ph + 1.3)) * 50)
        j["KneeR"].rotation_quaternion = urot(max(0.0, math.sin(ph + 1.3 + math.pi)) * 50)
        j["ShoulderL"].rotation_quaternion = urot(swing * 0.8, 0, -6)
        j["ShoulderR"].rotation_quaternion = urot(-swing * 0.8, 0, 6)
        j["ElbowL"].rotation_quaternion = urot(-12)
        j["ElbowR"].rotation_quaternion = urot(-12)
        j["Spine"].rotation_quaternion = urot(4)
        j["Head"].rotation_quaternion = urot(-4)
    elif kind in ("crouch", "carry"):
        crouch, hands = kind == "crouch", kind == "carry"
        j["Hips"].location = Vector((0, 0, 0.6 if crouch else 0.92))
        for t, k in (("ThighL", -55), ("ThighR", -55)):
            j[t].rotation_quaternion = urot(k if crouch else 0)
        j["KneeL"].rotation_quaternion = urot(85 if crouch else 0)
        j["KneeR"].rotation_quaternion = urot(85 if crouch else 0)
        j["ShoulderL"].rotation_quaternion = urot(-70, 0, -10) if hands else urot(0, 0, -6)
        j["ShoulderR"].rotation_quaternion = urot(-70, 0, 10) if hands else urot(0, 0, 6)
        j["ElbowL"].rotation_quaternion = urot(-40 if hands else -12)
        j["ElbowR"].rotation_quaternion = urot(-40 if hands else -12)
        lean = 18 if crouch else 0
        j["Spine"].rotation_quaternion = urot(lean)
        j["Head"].rotation_quaternion = urot(-lean)
    elif kind == "sitting":   # slumped against a wall: legs out in front, head lolled
        j["Hips"].location = Vector((0, 0, 0.16))
        j["ThighL"].rotation_quaternion = urot(-85, -8, 0)
        j["ThighR"].rotation_quaternion = urot(-70, 12, 0)
        j["KneeL"].rotation_quaternion = urot(15)
        j["KneeR"].rotation_quaternion = urot(45)
        j["Spine"].rotation_quaternion = urot(-18, 0, 0)
        j["Head"].rotation_quaternion = urot(28, 0, 22)
        j["ShoulderL"].rotation_quaternion = urot(-10, 0, -14)
        j["ShoulderR"].rotation_quaternion = urot(-30, 0, 12)
        j["ElbowL"].rotation_quaternion = urot(-20)
        j["ElbowR"].rotation_quaternion = urot(-35)
    elif kind in ("lying", "facedown"):
        back = kind == "lying"
        root.rotation_quaternion = urot(-90 if back else 90)
        j["ThighL"].rotation_quaternion = urot(0, 0, -12)
        j["ThighR"].rotation_quaternion = urot(0, 0, 16)
        j["KneeR"].rotation_quaternion = urot(-25 if back else 25)
        j["ShoulderL"].rotation_quaternion = urot(0, 0, -70)
        j["ShoulderR"].rotation_quaternion = urot(-40 if back else 40, 0, 30)
        j["ElbowR"].rotation_quaternion = urot(-30)
        j["Head"].rotation_quaternion = urot(0, 30, 0)


def place(root, loc, yaw=0.0):
    """Puts the root at loc, turned by yaw degrees about z, keeping the tilt and the lift of a lying / facedown pose."""
    kind = root.get("pose", "stand")
    root.rotation_mode = 'QUATERNION'
    q = Quaternion((0, 0, 1), math.radians(yaw))
    lift = 0.0
    if kind in ("lying", "facedown"):
        q = q @ urot(-90 if kind == "lying" else 90)
        lift = LIFT
    root.rotation_quaternion = q
    root.location = (loc[0], loc[1], loc[2] + lift)


def tint_parts(root, suit, accent=None):
    """Retints a copy's suit meshes from the neutral grey; accent colours the helmet stripe on its own."""
    for ob in [root] + list(root.children_recursive):
        base = ob.name.split(".")[0].split("#")[0]
        if base.endswith("_suit"):
            tint(ob, accent if (accent is not None and base == "Head_suit") else suit)
    root["suit"] = list(suit) if suit is not None else [0.8, 0.8, 0.8]


def clone(root, tag, suit=None, accent=None):
    """A copy of the whole body (meshes shared, the suit meshes copied and tinted from the neutral grey when 'suit' is given)."""
    made = {}
    for ob in [root] + list(root.children_recursive):
        c = ob.copy()
        if ob.name.split(".")[0].split("#")[0].endswith("_suit"):
            c.data = ob.data.copy()
        c.name = ob.name.split("#")[0] + "#" + tag
        hp.link(c)
        made[ob] = c
    for ob, c in made.items():
        if ob.parent in made:
            c.parent = made[ob.parent]
            c.matrix_parent_inverse = ob.matrix_parent_inverse.copy()
    new = made[root]
    if suit is not None:
        tint_parts(new, suit, accent)
    return new


def lowest(root):
    bpy.context.view_layer.update()
    return min((o.matrix_world @ v.co).z for o in root.children_recursive if o.type == 'MESH' for v in o.data.vertices)


# ---------------------------------------------------------------------------------------------------------------
# Renders
# ---------------------------------------------------------------------------------------------------------------
SUB = "crew"
MUSTARD, ORANGE, TEAL, CREAM = ((0.784, 0.588, 0.18), (0.769, 0.384, 0.176), (0.231, 0.518, 0.494), (0.863, 0.796, 0.643))
CREW4 = [hp.col(h) for _, h in co.CREW]


def show(objs, ground="Ground"):
    keep = set()
    for o in objs:
        keep.add(o)
        keep.update(o.children_recursive)
    for o in bpy.context.scene.objects:
        if o.type in ('MESH', 'EMPTY') and o.name not in ("Ground", "Ground2"):
            o.hide_render = o not in keep
    for g in ("Ground", "Ground2"):
        if g in bpy.data.objects:
            bpy.data.objects[g].hide_render = g != ground


def ortho(name, target, yaw, pitch, scale, dist=12.0):
    cam = hp.camera(name, target, dist, yaw, pitch)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = scale
    return cam


def resolution(w, h):
    r = bpy.context.scene.render
    r.resolution_x, r.resolution_y = w, h


def sun(elevation, azimuth, energy=3.4):
    s = bpy.data.objects["Sun"]
    s.rotation_euler = (math.radians(90 - elevation), 0, math.radians(azimuth))
    s.data.energy = energy


def line_of(root, suits, accents, spacing, tag, yaw, poses=None):
    out = []
    n = len(suits)
    for i, c in enumerate(suits):
        k = clone(root, f"{tag}{i}", c, accents[i] if accents else None)
        if poses:
            pose(k, poses[i])
        place(k, ((i - (n - 1) / 2) * spacing, 0, 0), yaw)
        out.append(k)
    return out


def render_all(root):
    want = lambda n: ONLY is None or n in ONLY
    co.setup(co.STUDIO, lines=True, line_px=1.5)
    g = co.studio_floor()
    g.name = "Ground"
    g2 = hp.ground(260.0, colour="DrossGround", patch="DrossRock", lumps=0.0)
    g2.name = "Ground2"
    R = lambda cam, name: co.render(cam, SUB, name)
    resolution(1600, 900)
    hp.set_fog(60, 400, 0.3)

    if want("crew_turnaround"):
        cs = []
        for i, yaw in enumerate((180, 140, 90, 0)):   # front, 3/4, side, back (facing +y: the camera sits at -y looking +y)
            c = clone(root, f"turn{i}", MUSTARD)
            place(c, (2.1 - i * 1.4, 0, 0), yaw - 180)
            cs.append(c)
        show(cs)
        R(ortho("Cam_Turn", (0, 0, 0.98), 180, 0, 6.1), "crew_turnaround")

    hero = clone(root, "hero", MUSTARD)
    place(hero, (0, 0, 0), 0)
    if want("crew_hero"):
        show([hero])
        sun(34, 150)
        R(hp.camera("Cam_Hero", (0, 0, 0.98), 4.8, 150, 3, lens=42), "crew_hero")
        R(hp.camera("Cam_Chest", (0.0, 0.1, 1.42), 1.7, 160, 5, lens=50), "crew_chest")
    if want("crew_face"):
        show([hero])
        resolution(1600, 900)
        R(hp.camera("Cam_Face", (0.0, 0.05, 1.75), 0.95, 158, 5, lens=60), "crew_face")
    if want("crew_details"):
        show([hero])
        R(hp.camera("Cam_Boots", (0.0, 0.05, 0.2), 1.4, 150, 14, lens=50), "crew_boots")
        R(hp.camera("Cam_Back", (0.0, -0.1, 1.35), 1.9, 20, 8, lens=50), "crew_back")
        R(hp.camera("Cam_Arm", (0.28, 0.0, 1.2), 1.1, 90, 6, lens=50), "crew_arm")

    if want("crew_options"):
        # Option B (respirator + goggles) for comparison; A (smoked visor) is the default.
        rb = build_crew(None, ao=AO, name="CrewMask", head="mask")
        hb = clone(rb, "heroB", MUSTARD)
        place(hb, (0, 0, 0), 0)
        show([hb])
        sun(34, 150)
        R(hp.camera("Cam_FaceB", (0.0, 0.05, 1.78), 0.95, 158, 5, lens=60), "crew_face_mask")
        R(hp.camera("Cam_HeroB", (0, 0, 0.98), 4.8, 150, 3, lens=42), "crew_hero_mask")
        cs = line_of(rb, CREW4, [None] * 4, 1.2, "m4", 14)
        show(cs, ground="Ground2")
        co.mood(co.NIGHT)
        lamp = co.point((1.5, 2.6, 2.3), colour="LampWarm", energy=900.0, radius=0.3, name="NightLampB")
        sun(30, 140, 0.6)
        hp.set_fog(20, 120, 0.9)
        R(hp.camera("Cam_L4MN", (0, 0, 0.98), 7.0, 168, 4, lens=50), "crew_lineup4_night_mask")
        bpy.data.objects.remove(lamp)
        co.mood(co.STUDIO)
        hp.set_fog(60, 400, 0.3)

    if want("crew_colourways"):
        cs = line_of(root, [MUSTARD, ORANGE, TEAL], [None, None, None], 1.5, "cw", 20)
        # C is a two-tone: teal coverall, burnt-orange helmet stripe.
        tint_parts(cs[2], TEAL, ORANGE)
        show(cs)
        R(hp.camera("Cam_CW", (0, 0, 0.98), 6.4, 165, 4, lens=50), "crew_colourways")

    if want("crew_lineup4"):
        cs = line_of(root, CREW4, [None] * 4, 1.2, "l4", 14)
        show(cs)
        R(hp.camera("Cam_L4", (0, 0, 0.98), 7.0, 168, 4, lens=50), "crew_lineup4")

    if want("crew_lineup4_night"):
        cs = line_of(root, CREW4, [None] * 4, 1.2, "n4", 14)
        show(cs, ground="Ground2")
        co.mood(co.NIGHT)
        lamp = co.point((1.5, 2.6, 2.3), colour="LampWarm", energy=900.0, radius=0.3, name="NightLamp")
        sun(30, 140, 0.6)
        hp.set_fog(20, 120, 0.9)
        R(hp.camera("Cam_L4N", (0, 0, 0.98), 7.0, 168, 4, lens=50), "crew_lineup4_night")
        # Further out: how they read at 20 m.
        R(hp.camera("Cam_L4F", (0, 0, 0.98), 20.0, 168, 2, lens=50), "crew_lineup4_20m")
        bpy.data.objects.remove(lamp)
        co.mood(co.STUDIO)
        hp.set_fog(60, 400, 0.3)

    if want("crew_poses"):
        cs = []
        # x positions along the shot (the lying ones are turned to lie across it); yaw in degrees
        spots = {"stand": (7.2, 20), "walk": (5.0, 20), "carry": (2.8, 20), "sitting": (0.5, 90), "lying": (-3.0, 90), "facedown": (-6.4, 90)}
        for kind, (px, yaw) in spots.items():
            c = clone(root, "p" + kind, MUSTARD)
            pose(c, kind)
            place(c, (0, 0, 0), yaw)
            low = 0.0 if kind == "sitting" else lowest(c)   # the sitting pose sits on the ground by itself (Hips 0.16)
            place(c, (px, 0.0, -low), yaw)
            cs.append(c)
        wall = Asset("pose_wall", 5)
        wall.box((0.12, 2.6, 1.9), (0.06, 0, 0.95), colour="Cream", edge="CreamLight", bevel=0.01)
        wall.box((0.13, 2.6, 0.7), (0.055, 0, 0.35), colour="Walnut", edge="WalnutLight", bevel=0.01)
        wo = wall.build(ao=False, gradient=0.1)
        wo.name = "PoseWall"
        wo.location = (0.9, 0, 0)
        cs.append(wo)
        show(cs)
        resolution(2400, 900)
        R(hp.camera("Cam_Poses", (0.0, 0, 0.5), 25.0, 175, 6, lens=50), "crew_poses")
        resolution(1600, 900)


def export_segments(root, folder, prefix="crew_"):
    """One FBX per joint segment (crew_<Joint>.fbx: the segment and its _suit mesh unparented, vertices relative to the joint pivot;
    same layout as crew_contractor.export_segments). World/CrewModel.cs builds the joint hierarchy and tints the _suit meshes."""
    os.makedirs(folder, exist_ok=True)
    by_name = {o.name: o for o in root.children_recursive}
    for seg in SEGMENTS:
        obs = [by_name[seg], by_name[seg + "_suit"]]
        keep = [(o, o.parent, o.matrix_world.copy()) for o in obs]
        for o in obs:
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
            if "ColN" in o.data.color_attributes:
                o.data.color_attributes.remove(o.data.color_attributes["ColN"])
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        mods = []
        for o in obs:
            o.select_set(True)
            t = o.modifiers.new("Triangulate", 'TRIANGULATE')
            t.quad_method = 'BEAUTY'
            t.ngon_method = 'BEAUTY'
            mods.append((o, t))
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, f"{prefix}{seg}.fbx"), use_selection=True,
                                 apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', colors_type='SRGB',
                                 mesh_smooth_type='FACE', bake_space_transform=True, use_mesh_modifiers=True,
                                 object_types={'MESH'}, add_leaf_bones=False)
        for o, t in mods:
            o.modifiers.remove(t)
        for o, par, mwx in keep:
            o.parent = par
            o.matrix_world = mwx
    print("exported segments to", folder)


def main():
    out = os.path.join(co.OUT, SUB)
    os.makedirs(out, exist_ok=True)
    hp.reset_scene()
    root = build_crew(None, ao=AO)
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    if "export" in ARGS:
        export_segments(root, co.FBX_DIR)
        return
    if "norender" not in ARGS:
        render_all(root)
    root.hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "crew_company.blend"))


if __name__ == "__main__":
    main()
