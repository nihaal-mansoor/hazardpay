"""
The Contractor: the Tallow & Sons hazard-suit worker (the player, co-op crewmates and the dead previous crews).
docs/art/CREATURES.md ("The contractor"), docs/art/DROSS-THEME.md (palette, look, dread layer).

  blender -b -P tools/blender/crew_contractor.py -- [plain] [noao] [norender] [only=shot,shot] [debug]
                                                    [export | export=<path.fbx>]

  plain: the pre-horror contractor (renders to docs/art/renders/crew/contractor/ as before). Without it the
  horror layer (docs/art/HORROR-LAYER.md, trimmed by docs/WORLD-BIBLE.md section 5) is added and renders go to
  docs/art/renders/horror/contractor/: a caged tallow candle stub taped to the hard hat (lit: glow faces), a
  little tallow set over the right toe cap (stood in it at the plant), lost crews' dog tags on the rig, the crew
  number on the right sleeve and an intact, cheerful Mr. Wick sticker on the hat (the company's own issue: no
  handprints, no tally marks, no teeth on the contractor). only= renders just the named shots of the horror sheet.

Rigid segments on the same joint skeleton as the code-built World/CrewModel.cs, so its procedural animation
(CrewModel.Walk / SetPose: joint rotations only) drives this model unchanged:
  Contractor (root, at the feet)
    Hips                     Unity (0, 0.92, 0)
      ThighL / ThighR        (-/+0.11, -0.02, 0)
        KneeL / KneeR        (0, -0.44, 0)       the shin and the boot (sole at the root's height)
      Spine                  (0, 0.1, 0)
        Head                 (0, 0.6, 0)
        ShoulderL / R        (-/+0.28, 0.5, 0)
          ElbowL / R         (0, -0.32, 0)       the forearm and the glove
Each segment is one mesh whose origin is its joint pivot, with a child mesh '<Segment>_suit' holding only the
suit fabric in light neutral grey (0.8), so the game can tint each crew member's suit.
Axes: Blender x right, y forward, z up; the game reads Blender (x, y, z) as Unity (x, z, y), so the character
faces Blender +y = Unity +Z, and its left side (the 'L' joints) is at -x in both.

Renders go to docs/art/renders/crew/contractor/ (with the .blend). FBX only with 'export' (to
HazardPay/My project/Assets/_Project/Art/Models/Crew/contractor.fbx) or 'export=<path>'.
"""
import math
import random
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Quaternion, Vector, noise  # noqa: E402
from mathutils.geometry import convex_hull_2d, tessellate_polygon  # noqa: E402

import hp  # noqa: E402
import mr_wick_art as wa  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Crew")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
HORROR = "plain" not in ARGS
OUT_PLAIN = os.path.join(ROOT, "docs", "art", "renders", "crew", "contractor")
OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "contractor") if HORROR else OUT_PLAIN


def _lib(name):
    """Another batch script's helpers, without running its main()."""
    path = os.path.join(HERE, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


B2 = _lib("dross_batch2.py")
loft, slab, tube, strap, drips, ball, _mk = (B2[k] for k in ("loft", "slab", "tube", "strap", "drips", "ball", "_mk"))

# Character colours (sRGB). The suit is neutral grey: the game multiplies it by each crew member's suit colour.
SUIT = (0.8, 0.8, 0.8)
SUIT_SEAM = (0.66, 0.66, 0.66)
hp.PALETTE.update({
    "Rig": "#2F3235", "RigLight": "#3D4144", "Webbing": "#27262A",
    "Reflect": "#C9C6BC",          # silver reflective tape
    "Leather": "#4F3A2B", "LeatherLight": "#6E5340",
    "Glove": "#4A4541", "Visor": "#0F1418", "VisorHi": "#5B6B74", "Crack": "#8C979C",
    "HatWhite": "#E0D8C8", "Lens": "#FFE6A6", "Tag": "#D8CDB4",
    # The horror layer (HORROR-LAYER.md): tallow, soot; tape, tags (the Mr. Wick sticker uses mr_wick_art.COLOUR).
    "TallowAged": "#D6C48A", "Soot": "#2A2420",
    "Tape": "#8D8A82", "TagSteel": "#A29D92", "TagBrass": "#9A8450", "Flame": "#FFD27A",
})

# Crew suit colours from Scripts/Net/NetPlayer.cs (Suits; slot 0 is CrewModel.Suit).
SUITS = [(0.55, 0.47, 0.32), (0.3, 0.48, 0.5), (0.62, 0.36, 0.24), (0.38, 0.42, 0.58)]

# The joint skeleton, as in CrewModel.cs (Unity local positions).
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
    """Unity (x, y, z) -> Blender (x, z, y)."""
    return Vector((v[0], v[2], v[1]))


PIVOT = {}
for _n, _p, _l in JOINTS:
    PIVOT[_n] = (PIVOT[_p] if _p else Vector()) + u2b(_l)


def urot(x=0.0, y=0.0, z=0.0):
    """Unity Quaternion.Euler(x, y, z) (Z, then X, then Y) as a Blender rotation (mirrored through y <-> z)."""
    R = (Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')
         @ Matrix.Rotation(math.radians(z), 3, 'Z'))
    M = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
    return (M @ R @ M).to_quaternion()


# =================================================================================================================
# Shape helpers
# =================================================================================================================

def ell(c, rx, ryf, ryb=None, n=12):
    """A horizontal ring (ellipse) at c: rx across, ryf to the front (+y), ryb to the back."""
    ryb = ryf if ryb is None else ryb
    pts = []
    for i in range(n):
        ang = 2 * math.pi * i / n
        s, co = math.sin(ang), math.cos(ang)
        pts.append((c[0] + s * rx, c[1] + co * (ryf if co > 0 else ryb), c[2]))
    return pts


def shell(a, c, rx, ry, ang0, ang1, rows, thick, colour, cols=8, smooth=True, edge=None, rust=0.0, glow=False, off=0.0):
    """A curved plate on an elliptic cylinder around the vertical axis through c (angle 0 = +y, 90 = +x).
    rows: (z, scale[, dy]) from bottom to top; it starts 'off' outside that surface and is 'thick' thick."""
    c = Vector(c)
    bm = bmesh.new()

    def P(i, j, out):
        ang = math.radians(ang0 + (ang1 - ang0) * i / cols)
        row = rows[j]
        z, k = row[0], row[1]
        dy = row[2] if len(row) > 2 else 0.0
        return Vector((c.x + math.sin(ang) * (rx * k + out), c.y + dy + math.cos(ang) * (ry * k + out), z))

    nr = len(rows)
    inner = [[bm.verts.new(P(i, j, off)) for j in range(nr)] for i in range(cols + 1)]
    outer = [[bm.verts.new(P(i, j, off + thick)) for j in range(nr)] for i in range(cols + 1)]
    for i in range(cols):
        for j in range(nr - 1):
            bm.faces.new((outer[i][j], outer[i + 1][j], outer[i + 1][j + 1], outer[i][j + 1]))
            bm.faces.new((inner[i][j + 1], inner[i + 1][j + 1], inner[i + 1][j], inner[i][j]))
    for j in range(nr - 1):
        bm.faces.new((inner[0][j], outer[0][j], outer[0][j + 1], inner[0][j + 1]))
        bm.faces.new((inner[cols][j + 1], outer[cols][j + 1], outer[cols][j], inner[cols][j]))
    for i in range(cols):
        bm.faces.new((inner[i][0], inner[i + 1][0], outer[i + 1][0], outer[i][0]))
        bm.faces.new((outer[i][nr - 1], outer[i + 1][nr - 1], inner[i + 1][nr - 1], inner[i][nr - 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _mk(a, bm, colour, edge=edge, rust=rust, smooth=smooth, glow=glow)


def shell_point(c, rx, ry, ang, z, k, out):
    a = math.radians(ang)
    return (c[0] + math.sin(a) * (rx * k + out), c[1] + math.cos(a) * (ry * k + out), z)


def recolour(ob, colour, test):
    """Paints the faces of a finished part for which test(face) is true."""
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    for p in ob.data.polygons:
        if test(p):
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, attr.data[li].color_srgb[3])


def band(a, centre, r, h, colour, sides=10):
    """A strap or tape band round a vertical limb (a short cylinder just outside it)."""
    return a.cyl(r, h, centre, colour=colour, sides=sides, bevel=0.0, origin='center')


# Stencil digits (seven segments, with the stencil's bridges as gaps).
DIGITS = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc",
          "8": "abcdefg", "9": "abcdfg"}


def stencil(a, text, left, z0, y, w=0.046, h=0.08, t=0.012, gap=0.007, step=0.06, colour="CompanyWhite"):
    """Stencilled digits on a back-facing plane (normal -y) at depth y, reading left to right along +x."""
    for n, ch in enumerate(text):
        x0 = left + n * step
        segs = {
            "a": (x0 + gap, x0 + w - gap, z0 + h - t, z0 + h), "d": (x0 + gap, x0 + w - gap, z0, z0 + t),
            "g": (x0 + gap, x0 + w - gap, z0 + h / 2 - t / 2, z0 + h / 2 + t / 2),
            "f": (x0, x0 + t, z0 + h / 2 + gap * 0.6, z0 + h - gap), "b": (x0 + w - t, x0 + w, z0 + h / 2 + gap * 0.6, z0 + h - gap),
            "e": (x0, x0 + t, z0 + gap, z0 + h / 2 - gap * 0.6), "c": (x0 + w - t, x0 + w, z0 + gap, z0 + h / 2 - gap * 0.6),
        }
        for s in DIGITS[ch]:
            x1, x2, z1, z2 = segs[s]
            # Paint, so a single quad facing out (-y), 1.5 mm proud of the surface: 2 triangles per stroke.
            bm = bmesh.new()
            bm.faces.new([bm.verts.new(p) for p in ((x1, y, z1), (x2, y, z1), (x2, y, z2), (x1, y, z2))])
            _mk(a, bm, colour)


# =================================================================================================================
# The segments (built in place, standing at rest, feet at the origin)
# =================================================================================================================

def build_hips(a, s):
    loft(s, [ell((0, 0, 0.775), 0.05, 0.04), ell((0, 0, 0.80), 0.13, 0.085, 0.085), ell((0, 0, 0.85), 0.19, 0.12, 0.12),
             ell((0, 0, 0.92), 0.2, 0.135), ell((0, 0, 1.0), 0.185, 0.13, 0.125), ell((0, 0, 1.07), 0.165, 0.115)],
         SUIT, smooth=True)
    # Utility belt with a buckle, a hip pouch, a back pouch and a key clip.
    loft(a, [ell((0, 0, 0.962), 0.206, 0.146, 0.141), ell((0, 0, 1.024), 0.2, 0.142, 0.137)], "Webbing")
    a.box((0.075, 0.02, 0.052), (0, 0.153, 0.993), colour="Steel", bevel=0.006)
    a.box((0.045, 0.024, 0.028), (0, 0.157, 0.993), colour="Gunmetal", bevel=0.0)
    a.box((0.06, 0.1, 0.1), (0.2, 0.045, 0.955), rot=(0, 0, 18), colour="Rig", bevel=0.014, rust=0.1)
    a.box((0.066, 0.106, 0.03), (0.203, 0.046, 0.997), rot=(0, 0, 18), colour="RigLight", bevel=0.0)
    a.box((0.14, 0.05, 0.085), (0, -0.153, 0.965), colour="Rig", bevel=0.014)
    a.box((0.146, 0.056, 0.026), (0, -0.154, 1.0), colour="RigLight", bevel=0.0)
    # The tag: a paper tag on a wire from the left of the belt (the company tags everything, including you).
    tube(a, [(-0.17, 0.1, 0.975), (-0.178, 0.112, 0.93), (-0.182, 0.118, 0.9)], [0.003, 0.003, 0.003], "Steel", sides=4)
    tag = [(-0.165, 0.121, 0.902), (-0.2, 0.121, 0.902), (-0.205, 0.121, 0.885), (-0.205, 0.121, 0.83),
           (-0.16, 0.121, 0.83), (-0.16, 0.121, 0.885)]
    slab(a, tag, 0.004, "Tag")
    a.box((0.045, 0.004, 0.012), (-0.1825, 0.1235, 0.87), colour="TallowOrange", bevel=0.0)
    a.box((0.02, 0.004, 0.006), (-0.19, 0.1235, 0.85), colour="Dried", bevel=0.0)


def build_thigh(a, s, sx):
    x = sx * 0.11
    tube(s, [(x, 0, 1.0), (x, 0, 0.97), (x, 0.005, 0.9), (x, 0.012, 0.78), (x, 0.012, 0.64), (x, 0.005, 0.53),
             (x, 0, 0.46), (x, 0, 0.415), (x, 0, 0.392)],
         [0.05, 0.088, 0.104, 0.103, 0.092, 0.08, 0.074, 0.055, 0.025], SUIT, sides=10)
    if sx < 0:
        # Cargo pocket with a flap on the outside of the left thigh (suit fabric, a shade darker).
        a2 = s
        a2.box((0.03, 0.13, 0.15), (x + sx * 0.093, 0.01, 0.69), colour=SUIT_SEAM, bevel=0.01)
        a2.box((0.036, 0.136, 0.045), (x + sx * 0.096, 0.01, 0.762), colour=hp.shade(SUIT_SEAM, 0.92), bevel=0.0)
        # A knife sheath strapped on the front of the thigh (the starting knife lives here).
        band(a, (x, 0.008, 0.6), 0.096, 0.024, "Webbing")
        a.box((0.04, 0.022, 0.17), (x + sx * 0.035, 0.098, 0.64), rot=(-4, 0, sx * 20), colour="OilBlack", bevel=0.008)
        a.box((0.03, 0.03, 0.07), (x + sx * 0.036, 0.102, 0.755), rot=(-4, 0, sx * 20), colour="Gunmetal", bevel=0.0)
    else:
        # Drop-leg pouch on the right thigh, hung from the belt.
        band(a, (x, 0.008, 0.82), 0.109, 0.028, "Webbing")
        band(a, (x, 0.01, 0.66), 0.1, 0.028, "Webbing")
        a.box((0.05, 0.12, 0.16), (x + 0.112, 0.01, 0.74), colour="Rig", bevel=0.014, rust=0.1)
        a.box((0.056, 0.126, 0.04), (x + 0.115, 0.01, 0.81), colour="RigLight", bevel=0.0)
        a.box((0.012, 0.02, 0.02), (x + 0.145, 0.01, 0.8), colour="Steel", bevel=0.0)
        strap(a, [(x + 0.11, 0.01, 0.96), (x + 0.116, 0.01, 0.83)], 0.03, (0, 1, 0), "Webbing")


def build_shin(a, s, sx):
    x = sx * 0.11
    tube(s, [(x, 0, 0.525), (x, 0, 0.5), (x, 0, 0.46), (x, -0.005, 0.38), (x, -0.01, 0.3), (x, -0.005, 0.22),
             (x, 0, 0.16)], [0.025, 0.062, 0.078, 0.08, 0.075, 0.068, 0.066], SUIT, sides=10)
    # Knee pad (hard shell on a strap) and the shin's reflective tape.
    a.box((0.115, 0.05, 0.135), (x, 0.082, 0.462), rot=(-6, 0, 0), colour="Rig", edge="RigLight", bevel=0.024,
          rust=0.15)
    a.box((0.07, 0.012, 0.03), (x, 0.11, 0.47), rot=(-6, 0, 0), colour="Gunmetal", bevel=0.0)
    band(a, (x, -0.008, 0.29), 0.081, 0.034, "Reflect")
    # Heavy work boot: lug sole, leather upper, scuffed toe cap, padded collar, laces.
    a.box((0.13, 0.295, 0.045), (x, 0.035, 0.0225), colour="OilBlack", bevel=0.012)
    a.box((0.118, 0.13, 0.012), (x, -0.045, 0.051), colour="OilBlack", bevel=0.0)
    a.box((0.116, 0.235, 0.08), (x, 0.03, 0.082), colour="Leather", edge="LeatherLight", bevel=0.028)
    a.box((0.114, 0.08, 0.066), (x, 0.142, 0.075), colour="Leather", edge="Steel", bevel=0.028)
    a.cyl(0.077, 0.16, (x, -0.012, 0.06), colour="Leather", edge="LeatherLight", sides=10, bevel=0.0)
    a.cyl(0.083, 0.034, (x, -0.012, 0.2), colour="OilBlack", sides=10, bevel=0.0)
    a.box((0.05, 0.026, 0.13), (x, 0.066, 0.15), rot=(-8, 0, 0), colour="Leather", bevel=0.0)
    for k, z in enumerate((0.11, 0.145, 0.18)):
        a.box((0.058, 0.008, 0.009), (x, 0.082 + 0.139 * (z - 0.15), z), rot=(-8, 0, 0), colour="Tag", bevel=0.0)
    a.box((0.03, 0.02, 0.04), (x, -0.096, 0.215), colour="OilBlack", bevel=0.0)


def build_torso(a, s):
    # Coverall torso: waist, chest, shoulders sloping out to meet the arm domes, neck.
    loft(s, [ell((0, 0, 0.99), 0.165, 0.115), ell((0, 0, 1.06), 0.175, 0.125, 0.12),
             ell((0, 0, 1.18), 0.182, 0.135, 0.125), ell((0, 0, 1.3), 0.19, 0.145, 0.13),
             ell((0, 0, 1.42), 0.198, 0.14, 0.13), ell((0, 0, 1.5), 0.2, 0.125, 0.12),
             ell((0, 0, 1.55), 0.18, 0.105), ell((0, 0, 1.59), 0.12, 0.085), ell((0, 0, 1.625), 0.065, 0.06)],
         SUIT, smooth=True)
    # Neck seal and the waist's reflective tape.
    loft(a, [ell((0, 0, 1.565), 0.13, 0.1), ell((0, 0, 1.6), 0.112, 0.092), ell((0, 0, 1.632), 0.09, 0.082)], "OilBlack")
    loft(a, [ell((0, 0, 1.08), 0.186, 0.136, 0.131), ell((0, 0, 1.116), 0.188, 0.139, 0.133)], "Reflect")
    # Chest rig: a plate carrier with three pouches, an ID badge and a radio on the left strap.
    a.box((0.3, 0.045, 0.24), (0, 0.155, 1.31), rot=(-5, 0, 0), colour="Rig", edge="RigLight", bevel=0.016, rust=0.08)
    for px in (-0.1, 0.0, 0.1):
        a.box((0.085, 0.045, 0.1), (px, 0.197, 1.245), colour="RigLight", edge="Steel", bevel=0.012, rust=0.1)
        a.box((0.09, 0.05, 0.03), (px, 0.199, 1.302), colour="Rig", bevel=0.0)
    a.box((0.06, 0.006, 0.08), (0.095, 0.1815, 1.385), rot=(-5, 0, 0), colour="Tag", bevel=0.0)
    a.box((0.06, 0.004, 0.016), (0.095, 0.1855, 1.414), rot=(-5, 0, 0), colour="TallowOrange", bevel=0.0)
    a.box((0.026, 0.004, 0.03), (0.082, 0.1855, 1.377), rot=(-5, 0, 0), colour="Grime", bevel=0.0)
    # Shoulder straps from the plate over the shoulders to the backpack.
    for sx in (-1, 1):
        x = sx * 0.12
        strap(a, [(x, 0.16, 1.42), (x, 0.128, 1.52), (x, 0.078, 1.582), (x, -0.02, 1.604), (x, -0.1, 1.57),
                  (x, -0.135, 1.5)], 0.055, (1, 0, 0), "Webbing", thick=0.012)
    a.box((0.045, 0.032, 0.075), (-0.12, 0.148, 1.5), rot=(-35, 0, 0), colour="OilBlack", bevel=0.0)
    a.beam((-0.13, 0.14, 1.53), (-0.2, 0.085, 1.72), 0.009, colour="OilBlack", kind='pipe', sides=4)
    a.box((0.016, 0.016, 0.022), (-0.2, 0.085, 1.725), colour="OilBlack", bevel=0.0)
    # Backpack: body, lid, hanging flap, compression straps, the company stripe and the stencilled ID.
    a.box((0.3, 0.13, 0.34), (0, -0.2, 1.32), colour="Rig", edge="RigLight", bevel=0.028, rust=0.12)
    a.box((0.312, 0.142, 0.05), (0, -0.2, 1.495), colour="RigLight", bevel=0.016, rust=0.1)
    a.box((0.27, 0.012, 0.09), (0, -0.2725, 1.448), colour="RigLight", bevel=0.0)
    for sx in (-1, 1):
        a.box((0.03, 0.009, 0.3), (sx * 0.105, -0.2695, 1.3), colour="Webbing", bevel=0.0)
        a.box((0.03, 0.016, 0.02), (sx * 0.105, -0.279, 1.395), colour="Steel", bevel=0.0)
    a.box((0.17, 0.006, 0.022), (0, -0.2685, 1.365), colour="TallowOrange", bevel=0.0)
    # The ID: a white painted label with the number stencilled on in black (paint: single quads, 2.5 mm apart).
    bm = bmesh.new()
    bm.faces.new([bm.verts.new(p) for p in ((-0.087, -0.266, 1.228), (0.087, -0.266, 1.228), (0.087, -0.266, 1.312),
                                            (-0.087, -0.266, 1.312))])
    _mk(a, bm, "CompanyWhite")
    stencil(a, "0417", -0.073, 1.24, -0.2685, w=0.03, h=0.06, t=0.011, gap=0.005, step=0.04, colour="OilBlack")
    # Side pocket with a pry bar, and a rust run from the lid.
    a.box((0.04, 0.1, 0.16), (-0.165, -0.2, 1.25), colour="RigLight", bevel=0.01)
    a.beam((-0.168, -0.17, 1.27), (-0.168, -0.2, 1.52), 0.018, colour="YardRed", kind='pipe', sides=6, rust=0.5)
    drips(a, (0.07, -0.2715, 1.402), (1, 0, 0), (0, 0, -1), (0, -1, 0), 0.05, 2, length=(0.04, 0.09), wid=(0.005, 0.009))
    # The Tallow & Sons canister in its sleeve under the pack, with a hose up into the pack.
    a.cyl(0.056, 0.3, (0, -0.215, 1.1), rot=(0, 90, 0), colour="TallowOrange", edge=hp.shade("TallowOrange", 1.15),
          sides=10, bevel=0.008, origin='center', rust=0.1)
    for sx in (-1, 1):
        a.cyl(0.05, 0.03, (sx * 0.162, -0.215, 1.1), rot=(0, 90, 0), colour="Gunmetal", sides=8, bevel=0.0,
              origin='center')
    a.cyl(0.0575, 0.05, (0.0, -0.215, 1.1), rot=(0, 90, 0), colour="CompanyWhite", sides=10, bevel=0.0, origin='center')
    a.cyl(0.022, 0.03, (0.185, -0.215, 1.1), rot=(0, 90, 0), colour="Steel", sides=6, bevel=0.0, origin='center')
    tube(a, [(0.2, -0.215, 1.1), (0.215, -0.215, 1.12), (0.19, -0.22, 1.17), (0.16, -0.225, 1.2)],
         [0.012, 0.012, 0.012, 0.012], "OilBlack", sides=5)


HAT = [(0.163, 0.0), (0.164, 0.025), (0.156, 0.06), (0.136, 0.1), (0.1, 0.135), (0.05, 0.158), (0.0, 0.165)]
HAT_Z, HAT_Y, HAT_SY = 1.85, 0.008, 1.1
VC, VRX, VRY = (0, 0.0, 0), 0.134, 0.148
VROWS = [(1.655, 0.88, -0.004), (1.715, 1.0), (1.79, 1.03), (1.862, 0.97)]


def visor_k(z):
    for (z0, k0, *_), (z1, k1, *_) in zip(VROWS, VROWS[1:]):
        if z0 <= z <= z1:
            return k0 + (k1 - k0) * (z - z0) / (z1 - z0)
    return VROWS[-1][1]


def build_head(a, s):
    hood = [ell((0, -0.005, 1.6), 0.075, 0.075), ell((0, -0.005, 1.66), 0.1, 0.105), ell((0, -0.005, 1.73), 0.122, 0.128),
            ell((0, -0.005, 1.81), 0.128, 0.132), ell((0, -0.005, 1.88), 0.115, 0.12), ell((0, -0.005, 1.93), 0.07, 0.075)]
    loft(s, hood, SUIT, smooth=True)
    # The hood's back seam, and the hard hat's ratchet headband round the back of the head.
    seam = [(0, -0.005 - r - 0.002, z) for z, r in ((1.62, 0.08), (1.66, 0.105), (1.73, 0.128), (1.8, 0.132), (1.845, 0.127))]
    tube(s, seam, [0.005] * len(seam), SUIT_SEAM, sides=4)
    band_pts = [(math.sin(math.radians(t)) * 0.131, -0.005 + math.cos(math.radians(t)) * 0.135, 1.842)
                for t in range(115, 250, 27)]
    tube(a, band_pts, [0.007] * len(band_pts), "OilBlack", sides=4)
    a.box((0.055, 0.024, 0.032), (0, -0.142, 1.838), colour="OilBlack", bevel=0.0)
    a.cyl(0.016, 0.012, (0, -0.156, 1.838), rot=(90, 0, 0), colour="Gunmetal", sides=6, bevel=0.0, origin='center')

    # Hard hat (MSA V-Gard style): shell, rain-trough rim, front peak, centre ridge.
    def stretch(bm, rng):
        for v in bm.verts:
            v.co.y *= HAT_SY
    a.lathe(HAT, (0, HAT_Y, HAT_Z), colour="HatWhite", edge="CompanyWhite", sides=12, squash=stretch)
    a.lathe([(0.0, 0.0), (0.172, 0.0), (0.172, 0.022), (0.0, 0.022)], (0, HAT_Y, HAT_Z - 0.004), colour="HatWhite",
            sides=12, squash=stretch, smooth=False)
    # The peak: a crescent from inside the rim out to the front, tilted down a little.
    outer, inner = [], []
    for k in range(7):
        t = math.radians(-72 + 144 * k / 6)
        outer.append((math.sin(t) * 0.168, HAT_Y + math.cos(t) * (0.181 + 0.06 * math.cos(t) ** 2)))
        inner.append((math.sin(t) * 0.14, HAT_Y + math.cos(t) * 0.15))
    peak = [(px, py, HAT_Z + 0.008 - (py - 0.1) * 0.18) for px, py in outer + list(reversed(inner))]
    slab(a, peak, 0.014, "HatWhite")
    prof = HAT[2:]
    path = [(0, HAT_Y + r * HAT_SY + 0.004, HAT_Z + z + 0.006) for r, z in prof]
    path += [(0, HAT_Y - r * HAT_SY - 0.004, HAT_Z + z + 0.006) for r, z in reversed(prof[:-1])]
    tube(a, path, [0.017] * len(path), "HatWhite", sides=5)
    # Company plate on the left side and reflective tape at the back of the hat.
    shell(a, (0, HAT_Y, 0), 0.16, 0.16 * HAT_SY, -112, -78, [(HAT_Z + 0.03, 0.985), (HAT_Z + 0.075, 0.935)],
          0.006, "TallowOrange", cols=3)
    shell(a, (0, HAT_Y, 0), 0.16, 0.16 * HAT_SY, -98, -92, [(HAT_Z + 0.04, 0.99), (HAT_Z + 0.07, 0.955)], 0.009,
          "CompanyWhite", cols=1)
    shell(a, (0, HAT_Y, 0), 0.16, 0.16 * HAT_SY, -104, -86, [(HAT_Z + 0.062, 0.962), (HAT_Z + 0.07, 0.955)], 0.009,
          "CompanyWhite", cols=1)
    shell(a, (0, HAT_Y, 0), 0.16, 0.16 * HAT_SY, 160, 200, [(HAT_Z + 0.03, 0.985), (HAT_Z + 0.055, 0.96)], 0.006,
          "Reflect", cols=3)

    # Full-face visor (dark, faceless), its rubber gasket, two glints and a cracked corner.
    shell(a, VC, VRX, VRY, -80, 80, VROWS, 0.012, "Visor", cols=8)
    # Two slanted glints (the sky caught in the glass), as thin strips lying on the visor.
    for ang, z, w, L in ((22, 1.745, 7.0, 0.085), (33, 1.765, 3.5, 0.05)):
        pts = [shell_point(VC, VRX, VRY, ang + da, zz, visor_k(zz), 0.0135)
               for da, zz in ((0, z), (w, z), (w + 14 * L / 0.085, z + L), (14 * L / 0.085, z + L))]
        slab(a, pts, 0.002, "VisorHi")
    for ang in (-80, 80):
        tube(a, [shell_point(VC, VRX, VRY, ang, z, k, 0.006) for z, k, *_ in VROWS], [0.011] * len(VROWS), "OilBlack",
             sides=4)
    bottom = [shell_point(VC, VRX, VRY, -80 + 160 * i / 7, VROWS[0][0], VROWS[0][1], 0.006) for i in range(8)]
    bottom = [(p[0], p[1] - 0.004, p[2]) for p in bottom]
    tube(a, bottom, [0.011] * len(bottom), "OilBlack", sides=4)
    crack = [(-50, 1.845), (-44, 1.815), (-49, 1.79), (-41, 1.765), (-45, 1.742)]
    tube(a, [shell_point(VC, VRX, VRY, an, z, visor_k(z), 0.0135) for an, z in crack], [0.0028] * len(crack), "Crack",
         sides=3)
    tube(a, [shell_point(VC, VRX, VRY, an, z, visor_k(z), 0.0135) for an, z in ((-44, 1.815), (-36, 1.82), (-31, 1.808))],
         [0.0025] * 3, "Crack", sides=3)

    # Respirator: a snout under the visor, two filter cartridges and an exhale valve.
    loft(a, [[(x * 0.075, 0.118, 1.663 + z * 0.052) for x, z in OCT],
             [(x * 0.06, 0.168, 1.66 + z * 0.042) for x, z in OCT],
             [(x * 0.035, 0.192, 1.656 + z * 0.026) for x, z in OCT]], "Gunmetal", smooth=True)
    for sx in (-1, 1):
        rot = (-90, 0, sx * -42)
        p = Vector((sx * 0.078, 0.148, 1.648))
        d = Vector((sx * math.sin(math.radians(42)), math.cos(math.radians(42)), 0))
        a.cyl(0.042, 0.03, tuple(p), rot=rot, colour="OilBlack", sides=8, bevel=0.0, origin='center')
        a.cyl(0.044, 0.012, tuple(p + d * 0.004), rot=rot, colour="YardYellow", sides=8, bevel=0.0, origin='center')
        a.cyl(0.026, 0.01, tuple(p + d * 0.018), rot=rot, colour="Gunmetal", sides=6, bevel=0.0, origin='center')
    a.cyl(0.02, 0.016, (0, 0.196, 1.645), rot=(-90, 0, 0), colour="OilBlack", sides=6, bevel=0.0, origin='center')

    # Headlamp clipped on the right of the hat, its cable and battery pack at the back.
    a.box((0.03, 0.05, 0.034), (0.163, 0.035, 1.873), colour="Rig", bevel=0.0)
    a.cyl(0.029, 0.085, (0.188, 0.04, 1.876), rot=(-90, 0, 0), colour="Gunmetal", sides=8, bevel=0.006, origin='center')
    a.cyl(0.033, 0.016, (0.188, 0.08, 1.876), rot=(-90, 0, 0), colour="Rig", sides=8, bevel=0.0, origin='center')
    a.cyl(0.024, 0.006, (0.188, 0.0885, 1.876), rot=(-90, 0, 0), colour="Lens", sides=8, bevel=0.0, glow=True,
          origin='center')
    cable = []
    for k in range(5):
        t = math.radians(95 + 70 * k / 4)
        cable.append((math.sin(t) * 0.175, HAT_Y + math.cos(t) * 0.175 * HAT_SY, 1.862))
    tube(a, [(0.19, -0.005, 1.872)] + cable[1:], [0.006] * 5, "OilBlack", sides=4)
    a.box((0.08, 0.03, 0.045), (0.0, -0.192, 1.874), rot=(-12, 0, 0), colour="Rig", bevel=0.008)


OCT = [(math.cos(2 * math.pi * i / 8), math.sin(2 * math.pi * i / 8)) for i in range(8)]


ARM_Z = [1.598, 1.585, 1.56, 1.52, 1.44, 1.33, 1.24, 1.2, 1.16]
ARM_R = [0.02, 0.046, 0.067, 0.078, 0.073, 0.067, 0.062, 0.06, 0.036]


def arm_r(z):
    for i in range(len(ARM_Z) - 1):
        z0, z1 = ARM_Z[i], ARM_Z[i + 1]
        if z1 <= z <= z0:
            return ARM_R[i] + (ARM_R[i + 1] - ARM_R[i]) * (z0 - z) / (z0 - z1)
    return ARM_R[-1]


def build_upper_arm(a, s, sx):
    x = sx * 0.28
    # A round shoulder dome centred on the joint (no gap when the arm swings up), tapering to the elbow.
    tube(s, [(x, 0, z) for z in ARM_Z], ARM_R, SUIT, sides=10)
    # Tallow & Sons shoulder patch (orange, with a white T) wrapped round the outside of the arm.
    c = (x, 0, 0)
    pr = lambda z, o: (z, arm_r(z) + o)
    shell(a, c, 1.0, 1.0, sx * 90 - 36, sx * 90 + 36, [pr(1.37, 0.004), pr(1.42, 0.004), pr(1.47, 0.004)], 0.008,
          "TallowOrange", cols=6)
    shell(a, c, 1.0, 1.0, sx * 90 - 19, sx * 90 + 19, [pr(1.433, 0.008), pr(1.452, 0.008)], 0.008, "CompanyWhite", cols=3)
    shell(a, c, 1.0, 1.0, sx * 90 - 5.5, sx * 90 + 5.5, [pr(1.385, 0.008), pr(1.433, 0.008)], 0.008, "CompanyWhite", cols=1)


def build_forearm(a, s, sx):
    x = sx * 0.28
    tube(s, [(x, 0, 1.255), (x, 0, 1.245), (x, 0, 1.225), (x, 0, 1.2), (x, 0.003, 1.12), (x, 0.005, 1.03),
             (x, 0.005, 0.97)], [0.02, 0.04, 0.056, 0.062, 0.06, 0.054, 0.05], SUIT, sides=10)
    band(a, (x, 0.004, 1.085), 0.064, 0.03, "Reflect")
    # Orange gauntlet cuff with a strap.
    loft(a, [ell((x, 0.005, 0.925), 0.052, 0.052, n=10), ell((x, 0.005, 0.945), 0.06, 0.06, n=10),
             ell((x, 0.005, 1.0), 0.067, 0.067, n=10), ell((x, 0.005, 1.016), 0.06, 0.06, n=10)], "TallowOrange",
         smooth=True)
    band(a, (x, 0.005, 0.962), 0.0675, 0.016, "Webbing")
    # Thick work glove: a big padded fist (palm, curled fingers, thumb) with rubber knuckle guards.
    a.box((0.064, 0.104, 0.1), (x, 0.012, 0.88), colour="Glove", edge="RigLight", bevel=0.02)
    a.box((0.062, 0.1, 0.066), (x - sx * 0.004, 0.024, 0.812), rot=(14, 0, 0), colour="Glove", edge="RigLight",
          bevel=0.02)
    a.box((0.034, 0.036, 0.07), (x - sx * 0.016, 0.068, 0.885), rot=(-28, 0, 0), colour="Glove", bevel=0.0)
    for z, w in ((0.9, 0.08), (0.855, 0.086)):
        a.box((0.012, w, 0.028), (x + sx * 0.034, 0.014, z), colour="OilBlack", bevel=0.0)
    if sx < 0:
        # Dosimeter on the left wrist, its amber readout the only light on the suit besides the lamp.
        a.box((0.024, 0.05, 0.038), (x + sx * 0.066, 0.004, 1.045), colour="Rig", bevel=0.0)
        a.box((0.004, 0.03, 0.018), (x + sx * 0.0795, 0.006, 1.047), colour="Sodium", bevel=0.0, glow=True)


# =================================================================================================================
# The horror layer (docs/art/HORROR-LAYER.md): Tallow Rot, defaced cheer, traces of lost crews
# =================================================================================================================

class Surf:
    """A faceted surface of revolution exactly as the toolkit builds it (lathe, loft of ell rings, tube, cyl):
    rings (z, rx, ry[, cx, cy]) from bottom to top round a vertical axis through (cx, cy), n sides with vertices
    at phase + k * 360 / n degrees (angles from +y towards +x). Points between the vertices lie on the flat
    facets, so decals and wax sit flush on them."""

    def __init__(self, rings, n, cx=0.0, cy=0.0, phase=0.0):
        self.rings = sorted(tuple(r) if len(r) == 5 else (r[0], r[1], r[2], cx, cy) for r in rings)
        self.n, self.phase = n, phase
        self.step = 360.0 / n

    def _e(self, ring, th):
        z, rx, ry, cx, cy = ring
        t = math.radians(th)
        return Vector((cx + math.sin(t) * rx, cy + math.cos(t) * ry, z))

    def S(self, th, z):
        R = self.rings
        k = 0
        while k < len(R) - 2 and z > R[k + 1][0]:
            k += 1
        t = (z - R[k][0]) / (R[k + 1][0] - R[k][0])
        th0 = math.floor((th - self.phase) / self.step + 1e-9) * self.step + self.phase
        s = (th - th0) / self.step
        lo = self._e(R[k], th0).lerp(self._e(R[k], th0 + self.step), s)
        hi = self._e(R[k + 1], th0).lerp(self._e(R[k + 1], th0 + self.step), s)
        return lo.lerp(hi, t)

    def normal(self, th, z):
        a = self.S(th + 0.05, z) - self.S(th - 0.05, z)
        b = self.S(th, z + 0.0004) - self.S(th, z - 0.0004)
        return b.cross(a).normalized()

    def P(self, th, z, off=0.0):
        """The point 'off' outside the surface. On a facet line or corner the offset is mitred, so the point is
        exactly 'off' from every facet it touches (a blended normal would tilt the decal faces off their facets,
        and the audit, which compares plane distances, can then mistake them for faces lying on the hat)."""
        if off == 0.0:
            return self.S(th, z)
        ns = []
        for dth in (-0.4, 0.4):
            for dz in (-0.0015, 0.0015):
                n = self.normal(th + dth, z + dz)
                if all(n.dot(m) < 0.99999 for m in ns):
                    ns.append(n)
        if len(ns) == 1:
            d = ns[0]
        elif len(ns) == 2:
            d = (ns[0] + ns[1]) / (1.0 + ns[0].dot(ns[1]))
        else:   # a corner: least squares over the facets' planes
            A = Matrix(((0.0,) * 3,) * 3)
            for n in ns:
                A += Matrix(((n.x * n.x, n.x * n.y, n.x * n.z), (n.y * n.x, n.y * n.y, n.y * n.z),
                             (n.z * n.x, n.z * n.y, n.z * n.z)))
            try:
                d = A.inverted() @ sum(ns, Vector())
            except ValueError:
                d = sum(ns, Vector()).normalized()
        return self.S(th, z) + d * off

    def mapping3(self, th0, z0, rref):
        """Decal space (u to the right seen from outside, v up, in metres; origin at angle th0, height z0) ->
        this surface, o outside it: f(u, v, o); plus the lines to cut along (facet edges and rings), so that
        every face lies flat on one facet."""
        f = lambda u, v, o: self.P(th0 - math.degrees(u / rref), z0 + v, o)
        lines = [('u', math.radians(th0 - self.phase - k * self.step) * rref) for k in range(-2 * self.n, 2 * self.n)]
        lines = [ln for ln in lines if abs(ln[1]) < 0.25]
        lines += [('v', r[0] - z0) for r in self.rings]
        return f, lines

    def mapping(self, th0, z0, rref, off):
        f, lines = self.mapping3(th0, z0, rref)
        return (lambda u, v: f(u, v, off)), lines


def plane_map3(origin, U, V):
    """Decal space on a flat face: u along U (the viewer's right), v along V (up), o along the normal U x V."""
    O, U, V = Vector(origin), Vector(U).normalized(), Vector(V).normalized()
    N = U.cross(V).normalized()
    return (lambda u, v, o: O + U * u + V * v + N * o), []


def plane_map(origin, U, V, off):
    f, lines = plane_map3(origin, U, V)
    return (lambda u, v: f(u, v, off)), lines


def wax_shell(a, mapping3, shapes, colour, off=0.0024, thick=0.005):
    """Tallow poured over a surface: flat 2D outlines (u, v; concave is fine) laid on the surface 'off' above it
    and 'thick' thick, cut along the surface's facet lines so it hugs every facet. A closed solid."""
    f, lines = mapping3
    bm = bmesh.new()
    for poly in shapes:
        area = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                   for i in range(len(poly)))
        pts = poly if area > 0 else list(reversed(poly))
        # Triangulated with scanfill (bmesh's own triangulate fills in the notches of a concave outline).
        vs = [bm.verts.new((x, y, 0.0)) for x, y in pts]
        for tri in tessellate_polygon([[Vector((x, y, 0.0)) for x, y in pts]]):
            a_, b_, c_ = (pts[i] for i in tri)
            if (b_[0] - a_[0]) * (c_[1] - a_[1]) - (b_[1] - a_[1]) * (c_[0] - a_[0]) < 0:
                tri = tuple(reversed(tri))
            bm.faces.new([vs[i] for i in tri])
    for axis, val in lines:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7,
                               plane_co=(val, 0, 0) if axis == 'u' else (0, val, 0),
                               plane_no=(1, 0, 0) if axis == 'u' else (0, 1, 0))
    res = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:], use_keep_orig=True)
    for v in res["geom"]:
        if isinstance(v, bmesh.types.BMVert):
            v.co.z = 1.0
    # Face the right way, explicitly (recalc_face_normals can turn a thin solid inside out): the top away from
    # the surface, the bottom into it, every wall away from the shape.
    bm.normal_update()
    flip = []
    for fc in bm.faces:
        zs = [v.co.z for v in fc.verts]
        if min(zs) > 0.5:
            bad = fc.normal.z < 0
        elif max(zs) < 0.5:
            bad = fc.normal.z > 0
        else:
            e = next(e for e in fc.edges if all(v.co.z > 0.5 for v in e.verts))
            top = next(t for t in e.link_faces if t is not fc)
            out = (e.verts[0].co + e.verts[1].co) / 2 - top.calc_center_median()
            bad = fc.normal.x * out.x + fc.normal.y * out.y < 0
        if bad:
            flip.append(fc)
    if flip:
        bmesh.ops.reverse_faces(bm, faces=flip)
    # The underside lies against the surface and is never seen: leave it out.
    bmesh.ops.delete(bm, geom=[fc for fc in bm.faces if max(v.co.z for v in fc.verts) < 0.5], context='FACES_ONLY')
    if "debug" in ARGS:
        loose = [e for e in bm.edges if len(e.link_faces) == 1 and min(v.co.z for v in e.verts) > 0.5]
        tops = lambda fc: min(v.co.z for v in fc.verts) > 0.5
        bad = [e for e in bm.edges if len(e.link_faces) == 2 and all(tops(fc) for fc in e.link_faces)
               and e.link_faces[0].normal.dot(e.link_faces[1].normal) < 0.9]
        print(f"[wax] shell: {len(bm.faces)} faces, {len(loose)} open top edges, {len(bad)} folded top edges")
    for v in bm.verts:
        v.co = f(v.co.x, v.co.y, off + thick * v.co.z)
    bm.normal_update()
    return _mk(a, bm, colour)


def curtain(width, top, drops, sag=0.002, seed=0):
    """The outline of a curtain of wax: a band from v=0 up to 'top' (its upper edge a little wavy), across
    'width' centred on u=0, with tongues hanging below v=0: drops = [(u, length, half width)], each ending in a
    fat bead. Returns one polygon (concave)."""
    rng = random.Random(seed)
    w = width / 2
    pts = [(-w, top), (-w * 0.98, 0.0)]
    for u, L, hw in sorted(drops):
        pts += [(u - hw * 1.25, -sag), (u - hw * 0.85, -L * 0.58), (u - hw * 1.12, -L * 0.86), (u, -L),
                (u + hw * 1.12, -L * 0.86), (u + hw * 0.85, -L * 0.58), (u + hw * 1.25, -sag)]
    pts += [(w * 0.98, 0.0), (w, top)]
    for k in range(3, 0, -1):
        pts.append((-w + width * k / 4 + rng.uniform(-0.003, 0.003), top + rng.uniform(-0.004, 0.003)))
    return pts


def xf2(shapes, ang=0.0, scale=1.0, at=(0.0, 0.0), mirror=False):
    """Moves 2D decal shapes: mirror (u -> -u), scale, rotate counter-clockwise by ang degrees, then move to 'at'."""
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    out = []
    for poly in shapes:
        pts = []
        for x, y in poly:
            x, y = (-x if mirror else x) * scale, y * scale
            pts.append((at[0] + x * c - y * s, at[1] + x * s + y * c))
        out.append(pts)
    return out


def decal(a, mapping, shapes, colour, cuts=()):
    """Paint on a surface: flat 2D shapes (u, v) cut along the surface's facet lines and mapped onto it, single
    faces facing out. 'cuts' are scratches (p0, p1, width) cut out of the paint (what is under it shows through)."""
    f, lines = mapping
    bm = bmesh.new()
    for poly in shapes:
        area = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                   for i in range(len(poly)))
        pts = poly if area > 0 else list(reversed(poly))
        bm.faces.new([bm.verts.new((x, y, 0.0)) for x, y in pts])

    def cut(co, no):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7, plane_co=co, plane_no=no)

    for p0, p1, w in cuts:
        p0, p1 = Vector((p0[0], p0[1], 0.0)), Vector((p1[0], p1[1], 0.0))
        d = p1 - p0
        L = d.length
        d.normalize()
        nn = Vector((-d.y, d.x, 0.0))
        for co, no in ((p0 + nn * w / 2, nn), (p0 - nn * w / 2, nn), (p0, d), (p1, d)):
            cut(co, no)
        dead = []
        for fc in bm.faces:
            c = fc.calc_center_median() - p0
            if abs(c.dot(nn)) < w / 2 and 0.0 < c.dot(d) < L:
                dead.append(fc)
        bmesh.ops.delete(bm, geom=dead, context='FACES')
    for axis, val in lines:
        cut((val, 0, 0) if axis == 'u' else (0, val, 0), (1, 0, 0) if axis == 'u' else (0, 1, 0))
    if not bm.faces:
        bm.free()
        return None
    for v in bm.verts:
        v.co = f(v.co.x, v.co.y)
    bm.normal_update()
    return _mk(a, bm, colour)


def profile_map3(centre, prof, R=None):
    """Decal space over a box's bevelled edge: prof is the box's cross-section (local y, z) as a polyline going
    up the surface (front face, chamfer, top...); u runs across (the viewer's right, -x), v along the polyline
    (arc length from its first point), o out of the surface."""
    C, R = Vector(centre), (R or Matrix.Identity(3))
    P = [Vector(p) for p in prof]
    segs, s = [], 0.0
    for p, q in zip(P, P[1:]):
        L = (q - p).length
        d = (q - p) / L
        segs.append((s, s + L, p, d, Vector((d.y, -d.x))))
        s += L

    def f(u, v, o):
        i = 0
        while i < len(segs) - 1 and v > segs[i][1]:
            i += 1
        s0, s1, p, d, n = segs[i]
        q = p + d * (v - s0)
        if i > 0 and abs(v - s0) < 1e-6:
            n = (n + segs[i - 1][4]).normalized()
        elif i < len(segs) - 1 and abs(v - s1) < 1e-6:
            n = (n + segs[i + 1][4]).normalized()
        return C + R @ Vector((-u, q.x + n.x * o, q.y + n.y * o))
    return f, [('v', sg[1]) for sg in segs[:-1]]


def wax_boot(a, sx):
    """Stood in it at the plant: a little rendered fat set over the toe cap, run down the front in two drips."""
    x = sx * 0.11
    # The toe cap (build_shin): a box 0.114 x 0.08 x 0.066 with 0.028 chamfers; up its front, chamfer and top.
    toe = profile_map3((x, 0.142, 0.075), [(0.04, -0.005), (0.04, 0.005), (0.012, 0.033), (-0.02, 0.033)])
    wax_shell(a, toe, xf2([curtain(0.044, 0.024, [(-0.009, 0.018, 0.0055), (0.011, 0.026, 0.006)], seed=8)],
                          at=(0.0, 0.03)),
              "TallowAged", thick=0.005)


def tape(a, pts, width, inside, colour="Tape"):
    """Tape wrapped round something: a single-sided strip along pts (width up and down), facing away from the
    point 'inside'."""
    bm = bmesh.new()
    up = Vector((0, 0, width / 2))
    vs = [(bm.verts.new(Vector(p) - up), bm.verts.new(Vector(p) + up)) for p in pts]
    for (a0, a1), (b0, b1) in zip(vs, vs[1:]):
        bm.faces.new((a0, b0, b1, a1))
    bm.normal_update()
    flip = [f for f in bm.faces if f.normal.dot(f.calc_center_median() - Vector(inside)) < 0]
    if flip:
        bmesh.ops.reverse_faces(bm, faces=flip)
    return _mk(a, bm, colour)


def candle_cage(a, hat):
    """A company tallow candle in its little steel cage, taped to the right side of the hard hat behind the lamp:
    burnt down to a stub that still burns (the flame is glow), soot on the lid and up the hat."""
    th = 118.0
    zb = 1.869
    pb = hat.S(th, 1.876)
    nh = hat.normal(th, 1.876)
    nh.z = 0.0
    nh.normalize()
    t = Vector((0, 0, 1)).cross(nh)
    C = Vector((pb.x, pb.y, 0.0)) + nh * 0.027
    cx, cy = C.x, C.y
    yaw = math.degrees(math.atan2(-nh.x, nh.y))
    top = 1.936
    a.cyl(0.026, 0.007, (cx, cy, zb), colour="Gunmetal", sides=6, bevel=0.0, rot=(0, 0, yaw))
    a.cyl(0.026, 0.006, (cx, cy, top), colour="Soot", sides=6, bevel=0.0, rot=(0, 0, yaw))
    for k in range(3):
        ang = math.radians(90 + 120 * k + yaw)
        bx, by = cx + math.cos(ang) * 0.0205, cy + math.sin(ang) * 0.0205
        a.beam((bx, by, zb + 0.007), (bx, by, top), 0.0045, colour="Gunmetal", kind='pipe', sides=3)
    a.box((0.018, 0.002, 0.0075), tuple(C + nh * 0.0225)[:2] + (zb + 0.0035,), rot=(0, 0, yaw), colour="TallowOrange",
          bevel=0.0)
    # The stub, burnt down to a crater, with its wax spilt over the base plate and a drip hanging off the edge.
    rng = random.Random(5)

    def melt(bm, r):
        for v in bm.verts:
            if v.co.z > 0.012:
                v.co.z += rng.uniform(-0.002, 0.0015)
    a.lathe([(0.0262, 0.0), (0.0262, 0.0025), (0.0165, 0.0055), (0.0148, 0.0195), (0.0, 0.0165)],
            (cx, cy, zb + 0.007), colour="TallowAged", sides=6, squash=melt)
    a.lathe([(0.0, 0.0), (0.0058, 0.0055), (0.0042, 0.0125), (0.0, 0.025)], (cx, cy, zb + 0.0225), colour="Flame",
            sides=6, glow=True)
    # Grey tape round the cage above its base, out onto the hat on both sides.
    z = 1.886
    c3 = Vector((cx, cy, z))
    pts = [hat.P(th + 8, z, 0.0025), c3 - t * 0.0245 - nh * 0.019, c3 - t * 0.0235 + nh * 0.0085,
           c3 - t * 0.0085 + nh * 0.0235, c3 + t * 0.0085 + nh * 0.0235, c3 + t * 0.0235 + nh * 0.0085,
           c3 + t * 0.0245 - nh * 0.019, hat.P(th - 8, z, 0.0025)]
    tape(a, pts, 0.015, C - nh * 0.03 + Vector((0, 0, z)))
    # Soot from the flame, up the hat above the cage.
    plume = [(-0.015, 0.0), (0.015, 0.0), (0.02, 0.011), (0.016, 0.021), (0.006, 0.026), (-0.008, 0.025), (-0.018, 0.017),
             (-0.019, 0.007)]
    decal(a, hat.mapping(th, top + 0.004, 0.14, 0.0026), [plume], hp.mix("HatWhite", "Soot", 0.28))


def hull2(pts):
    """The convex hull of 2D points, counter-clockwise."""
    idx = convex_hull_2d([Vector(p) for p in pts])
    return wa.ccw([tuple(pts[i]) for i in idx])


def flat_pieces(poly, tol=0.00025):
    """A print polygon made ready for decal(): points closer than tol merged, slivers dropped, concave outlines
    ear-clipped into triangles (decal faces must be convex to render and export cleanly)."""
    pts = []
    for p in poly:
        if not pts or math.dist(p, pts[-1]) > tol:
            pts.append(tuple(p))
    while len(pts) > 2 and math.dist(pts[0], pts[-1]) <= tol:
        pts.pop()
    if len(pts) < 3 or abs(wa.area2(pts)) < tol * tol:
        return []
    pts = wa.ccw(pts)
    n = len(pts)
    convex = all((pts[(i + 1) % n][0] - pts[i][0]) * (pts[(i + 2) % n][1] - pts[i][1])
                 - (pts[(i + 1) % n][1] - pts[i][1]) * (pts[(i + 2) % n][0] - pts[i][0]) >= -1e-12 for i in range(n))
    if convex:
        return [pts]
    return [[pts[i] for i in tri] for tri in tessellate_polygon([[Vector((x, y, 0.0)) for x, y in pts]])]


def wick_sticker(a, hat):
    """A Mr. Wick sticker on the front left of the hard hat (mr_wick_art's sticker crop: head, flame, bow tie,
    waving). Intact and cheerful: the company issued it, and the player's own gear is no place where anyone
    despaired (WORLD-BIBLE.md 5.6), which is creepier. A round die-cut badge: a cream rim round a navy disc
    (the art's key-line layer, which it replaces), the bust cut by the disc's edge; every print layer above it
    sits on its own decal level, 2.4 mm apart (the audit's tolerance is 2 mm). Simplified for its 5 cm size:
    the halftone shading is left out and the halftone cheeks become solid blush."""
    th, z0, rr = -42.0, HAT_Z + 0.05, 0.165
    art = wa.figure("wave", head=True)
    x0, y0, x1, y1 = art.bounds()
    R, rim, s = 0.565, 0.05, 0.0415                    # art units; s: art units -> metres (5 cm across)
    ex = sum(e[0] for e in art.marks["eyes"]) / 2      # the face's centre line (the figure leans)
    cu, cv = ex, y0 + R + 0.004                         # the disc sits on the crop line
    circle = lambda r, n=28: [((cu + math.cos(2 * math.pi * i / n) * r) * s, (cv + math.sin(2 * math.pi * i / n) * r) * s)
                              for i in range(n)]
    disc, outer = circle(R), circle(R + rim)
    levels = {0: [(wa.COLOUR["key"], [disc]),
                  (wa.COLOUR["paper"], [[outer[i], outer[(i + 1) % 28], disc[(i + 1) % 28], disc[i]] for i in range(28)])]}
    for layer, colour, polys in art.layers(wa.COLOUR, scale=s):
        if colour == wa.COLOUR["shade"] or layer == 0:
            continue
        if colour == wa.COLOUR["cheek"]:
            dots = [p for poly in polys for p in poly]
            mid = sum(p[0] for p in dots) / len(dots)
            polys = [hull2([p for p in dots if (p[0] < mid) == left]) for left in (True, False)]
        pieces = []
        for poly in polys:
            for q in flat_pieces(poly):
                q = wa.clip(wa.ccw(q), disc)
                if len(q) >= 3 and abs(wa.area2(q)) > 1e-10:
                    pieces.append(q)
        if pieces:
            levels.setdefault(layer, []).append((colour, pieces))
    # Centre the badge on (th, z0).
    du, dv = -cu * s, -cv * s
    levels = {k: [(c, [[(x + du, y + dv) for x, y in q] for q in ps]) for c, ps in v] for k, v in levels.items()}
    for k, layer in enumerate(sorted(levels)):
        m = hat.mapping(th, z0, rr, 0.0025 + 0.0024 * k)
        for colour, pieces in levels[layer]:
            decal(a, m, pieces, colour)


def dog_tags(a):
    """The tags of earlier crew members, hanging off a clip on the top of the chest rig's plate."""
    R = Euler((math.radians(-5), 0, 0)).to_matrix()
    N, V, U = R @ Vector((0, 1, 0)), R @ Vector((0, 0, 1)), Vector((-1, 0, 0))
    face = Vector((0, 0.155, 1.31)) + N * 0.0225

    def at(u, v, d):
        return face + U * u + V * v + N * d
    a.box((0.013, 0.056, 0.014), tuple(Vector((0, 0.155, 1.31)) + R @ Vector((0.012, 0.0, 0.12))), rot=(-5, 0, 0),
          colour="Steel", bevel=0.0)
    outline = [(-0.012, 0.0), (0.012, 0.0), (0.012, -0.036), (0.0075, -0.042), (-0.0075, -0.042), (-0.012, -0.036)]
    # They hang straight off the clip's split ring, fanned out (no chain: at this size it would only be noise).
    tags = ((-0.002, 0.109, 24.0, 0.006, "TagSteel", "lines"), (-0.013, 0.107, 2.0, 0.011, "TagBrass", "lines"),
            (-0.024, 0.11, -22.0, 0.016, "TagSteel", "tape"))
    for ua, va, roll, depth, colour, mark in tags:
        r = math.radians(roll)
        Ur, Vr = U * math.cos(r) + V * math.sin(r), -U * math.sin(r) + V * math.cos(r)
        A = at(ua, va, depth)
        P = lambda x, y, d=0.0: A + Ur * x + Vr * y + N * d
        slab(a, [P(x, y) for x, y in outline], 0.0024, colour)
        # The stamped name lines, dark with grime (single faces, 2.4 mm proud of the tag's face).
        if mark == "lines":
            rows = ((-0.008, 0.006, -0.012), (-0.008, 0.008, -0.019), (-0.008, 0.002, -0.026))
        else:
            rows = ((-0.008, 0.005, -0.012),)
            slab(a, [P(-0.0122, -0.024, 0.00245), P(0.0122, -0.028, 0.00245), P(0.0122, -0.0355, 0.00245),
                     P(-0.0122, -0.0315, 0.00245)], 0.0024, "TallowOrange")
        for x0, x1, y0 in rows:
            bm = bmesh.new()
            bm.faces.new([bm.verts.new(p) for p in (P(x0, y0 - 0.0028, 0.0036), P(x1, y0 - 0.0028, 0.0036),
                                                     P(x1, y0, 0.0036), P(x0, y0, 0.0036))])
            bm.normal_update()
            bm.faces.ensure_lookup_table()
            if bm.faces[0].normal.dot(N) < 0:
                bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
            _mk(a, bm, "Grime")


def digit_shapes(text, w, h, t, gap, step):
    """Stencil digits (the same seven segments as stencil()) as 2D shapes centred on the origin."""
    left = -((len(text) - 1) * step + w) / 2
    out = []
    for n, ch in enumerate(text):
        x0, z0 = left + n * step, -h / 2
        segs = {
            "a": (x0 + gap, x0 + w - gap, z0 + h - t, z0 + h), "d": (x0 + gap, x0 + w - gap, z0, z0 + t),
            "g": (x0 + gap, x0 + w - gap, z0 + h / 2 - t / 2, z0 + h / 2 + t / 2),
            "f": (x0, x0 + t, z0 + h / 2 + gap * 0.6, z0 + h - gap), "b": (x0 + w - t, x0 + w, z0 + h / 2 + gap * 0.6, z0 + h - gap),
            "e": (x0, x0 + t, z0 + gap, z0 + h / 2 - gap * 0.6), "c": (x0 + w - t, x0 + w, z0 + gap, z0 + h / 2 - gap * 0.6),
        }
        for s in DIGITS[ch]:
            x1, x2, z1, z2 = segs[s]
            out.append([(x1, z1), (x2, z1), (x2, z2), (x1, z2)])
    return out


def horror_layer(assets):
    """Adds the horror layer to the segments (all on the main meshes: none of it takes the suit tint)."""
    head, spine = assets["Head"][0], assets["Spine"][0]
    hat = Surf([(HAT_Z + z, r, r * HAT_SY) for r, z in HAT], 12, cy=HAT_Y)
    arm = Surf([(z, r, r) for z, r in zip(ARM_Z, ARM_R)], 10, cx=0.28)
    cost = []

    def do(label, a, fn, *args, **kw):
        n0 = sum(triangles(p) for p in a.parts)
        fn(a, *args, **kw)
        cost.append(f"{label} {sum(triangles(p) for p in a.parts) - n0}")

    do("candle", head, candle_cage, hat)
    do("wick sticker", head, wick_sticker, hat)
    do("dog tags", spine, dog_tags)
    # Crew members are numbered like property: the number again, stencilled on the right sleeve.
    do("sleeve number", assets["ShoulderR"][0], decal, arm.mapping(100.0, 1.305, arm_r(1.305), 0.0025),
       digit_shapes("0417", 0.017, 0.034, 0.0058, 0.0035, 0.0215), "CompanyWhite")
    # The only tallow with a story: the right boot stood in it at the plant (wax goes where rendering happened).
    do("bootR", assets["KneeR"][0], wax_boot, 1)
    print("[tris] horror parts: " + ", ".join(cost))


# =================================================================================================================
# Finishing: grime, light gradient, ambient occlusion over the whole body, joints
# =================================================================================================================

GRIME = (0.4, 0.33, 0.27)
DUST = hp.col("Dust")


def grime(ob, spots, colour=GRIME, seed=0, cap=0.75, upto=None):
    """Dirt in flat blotches (per face, so it reads as cel-shaded colour blocks, like the props' rust).
    upto: only the first faces (the horror layer's parts come last and keep their own colours)."""
    attr = ob.data.color_attributes["Col"]
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.1))
    for p in ob.data.polygons:
        if p.material_index == 1 or (upto is not None and p.index >= upto):
            continue
        t = 0.0
        for cen, r, strength, facing in spots:
            f = max(0.0, 1.0 - (p.center - Vector(cen)).length / r)
            if facing is not None:
                f *= max(0.0, min(1.0, p.normal.dot(Vector(facing)) + 0.6))
            t = max(t, f * strength)
        if t <= 0:
            continue
        n = noise.noise(p.center * 22.0 + off) * 0.5 + 0.5
        t = t * (0.45 + n * 0.9)
        if t < 0.22:
            continue
        k = min(cap, t)
        for li in p.loop_indices:
            c = attr.data[li].color_srgb
            m = hp.mix((c[0], c[1], c[2]), colour, k)
            attr.data[li].color_srgb = (*m, c[3])


def gradient(ob, amount=0.14):
    """Light from above over the whole body: upward faces a touch lighter, the boots a touch darker."""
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


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def build_contractor(horror=HORROR):
    """Builds the 11 segments (+ their _suit meshes), with or without the horror layer, and returns the root
    empty 'Contractor' and the triangle count."""
    assets = {}
    for name in SEGMENTS:
        assets[name] = (Asset(name, seed=sum(map(ord, name))), Asset(name + "_suit", seed=7 + len(name)))
    build_hips(*assets["Hips"])
    build_torso(*assets["Spine"])
    build_head(*assets["Head"])
    for sx, side in ((-1, "L"), (1, "R")):
        build_thigh(*assets["Thigh" + side], sx)
        build_shin(*assets["Knee" + side], sx)
        build_upper_arm(*assets["Shoulder" + side], sx)
        build_forearm(*assets["Elbow" + side], sx)
    base = {name: sum(len(p.data.polygons) for p in a.parts) for name, (a, s) in assets.items()}
    if horror:
        def tris_by_segment():
            return {name: sum(triangles(p) for p in a.parts) for name, (a, s) in assets.items()}
        t0 = tris_by_segment()
        horror_layer(assets)
        t1 = tris_by_segment()
        print("[tris] horror layer adds " + ", ".join(f"{n} +{t1[n] - t0[n]}" for n in t0 if t1[n] != t0[n])
              + f" = +{sum(t1.values()) - sum(t0.values())}")

    # Overlap check across the whole body (parts of different segments can z-fight too).
    whole = Asset("contractor_all")
    whole.parts = [p for pair in assets.values() for a in pair for p in a.parts]
    found = whole.resolve()
    print(f"[z-fight] whole body: {found} unresolved coplanar pairs")
    Asset.issues += found

    objs = {}
    for name, (a, s) in assets.items():
        objs[name] = a.build(ao=False, gradient=0.0)
        objs[name + "_suit"] = s.build(ao=False, gradient=0.0)

    # Grime where a contractor gets dirty: knees, shins, seat, cuffs, gloves; dust on the boots.
    for side, sx in (("L", -1), ("R", 1)):
        x = sx * 0.11
        grime(objs["Thigh" + side + "_suit"], [((x, 0.09, 0.47), 0.12, 0.9, (0, 1, 0))], seed=1 + sx)
        grime(objs["Knee" + side + "_suit"], [((x, 0.08, 0.42), 0.12, 0.9, (0, 1, 0)), ((x, 0, 0.16), 0.12, 1.0, None)],
              seed=3 + sx)
        grime(objs["Knee" + side], [((x, 0.05, 0.0), 0.24, 0.9, None)], colour=DUST, seed=5 + sx, cap=0.55,
              upto=base["Knee" + side])
        grime(objs["Elbow" + side + "_suit"], [((sx * 0.28, 0.03, 0.96), 0.09, 0.8, None)], seed=7 + sx)
        grime(objs["Elbow" + side], [((sx * 0.28, 0.05, 0.82), 0.1, 0.8, None)], colour=DUST, seed=9 + sx, cap=0.45,
              upto=base["Elbow" + side])
    grime(objs["Spine"], [((0, -0.2, 1.15), 0.18, 0.6, (0, 0, -1))], colour=DUST, seed=13, cap=0.4, upto=base["Spine"])

    body = list(objs.values())
    for ob in body:
        gradient(ob)
    if AO:
        bake_ao_group(body)

    # Joints: each mesh's origin moves to its pivot; parent chain as in CrewModel.
    root = bpy.data.objects.new("Contractor", None)
    root.empty_display_size = 0.3
    hp.link(root)
    for name in SEGMENTS:
        pv = PIVOT[name]
        for ob in (objs[name], objs[name + "_suit"]):
            ob.data.transform(Matrix.Translation(-pv))
            ob.rotation_mode = 'QUATERNION'
        main = objs[name]
        par = objs[PARENT[name]] if PARENT[name] else root
        main.parent = par
        main.location = pv - (PIVOT[PARENT[name]] if PARENT[name] else Vector())
        suit = objs[name + "_suit"]
        suit.parent = main
        suit.location = (0, 0, 0)
    total = 0
    for name in SEGMENTS:
        t1, t2 = triangles(objs[name]), triangles(objs[name + "_suit"])
        total += t1 + t2
        print(f"[tris] {name}: {t1} + suit {t2}")
    print(f"[tris] contractor total: {total}")
    return root, total


# =================================================================================================================
# Poses (the game's own joint rotations, CrewModel.Walk / SetPose), copies and tints
# =================================================================================================================

def joints(root):
    return {o.name.split(".")[0].split("#")[0]: o for o in [root] + list(root.children_recursive)}


def pose(root, kind):
    j = joints(root)
    for name in SEGMENTS:
        j[name].rotation_quaternion = Quaternion()
    j["Hips"].location = PIVOT["Hips"]
    if kind == "walk":   # CrewModel.Walk at 4 m/s, walkPhase 1.27 (mid-stride)
        ph, stride = 1.27, 1.0
        s = math.sin(ph)
        swing = s * 32 * stride
        j["Hips"].location = Vector((0, 0, 0.92 + abs(s) * 0.035 * stride))
        j["ThighL"].rotation_quaternion = urot(-swing)
        j["ThighR"].rotation_quaternion = urot(swing)
        j["KneeL"].rotation_quaternion = urot(max(0.0, math.sin(ph + 1.3)) * 50 * stride)
        j["KneeR"].rotation_quaternion = urot(max(0.0, math.sin(ph + 1.3 + math.pi)) * 50 * stride)
        j["ShoulderL"].rotation_quaternion = urot(swing * 0.8, 0, -6)
        j["ShoulderR"].rotation_quaternion = urot(-swing * 0.8, 0, 6)
        j["ElbowL"].rotation_quaternion = urot(-12)
        j["ElbowR"].rotation_quaternion = urot(-12)
        j["Spine"].rotation_quaternion = urot(4 * stride)
        j["Head"].rotation_quaternion = urot(-4 * stride)
    elif kind in ("crouch", "carry"):
        crouch = kind == "crouch"
        hands = kind == "carry"
        j["Hips"].location = Vector((0, 0, 0.6 if crouch else 0.92))
        j["ThighL"].rotation_quaternion = urot(-55 if crouch else 0)
        j["ThighR"].rotation_quaternion = urot(-55 if crouch else 0)
        j["KneeL"].rotation_quaternion = urot(85 if crouch else 0)
        j["KneeR"].rotation_quaternion = urot(85 if crouch else 0)
        j["ShoulderL"].rotation_quaternion = urot(-70, 0, -10) if hands else urot(0, 0, -6)
        j["ShoulderR"].rotation_quaternion = urot(-70, 0, 10) if hands else urot(0, 0, 6)
        j["ElbowL"].rotation_quaternion = urot(-40 if hands else -12)
        j["ElbowR"].rotation_quaternion = urot(-40 if hands else -12)
        lean = 18 if crouch else 0
        j["Spine"].rotation_quaternion = urot(lean)
        j["Head"].rotation_quaternion = urot(-lean)
    elif kind == "dead":   # SetPose(Lying): the root tips onto its back, limbs splayed (jitter fixed)
        j["ThighL"].rotation_quaternion = urot(0, 0, -15)
        j["ThighR"].rotation_quaternion = urot(8, 0, 16)
        j["KneeR"].rotation_quaternion = urot(-25)
        j["ShoulderL"].rotation_quaternion = urot(0, 0, -78)
        j["ShoulderR"].rotation_quaternion = urot(-40, 0, 30)
        j["ElbowR"].rotation_quaternion = urot(-30)
        j["Head"].rotation_quaternion = urot(0, 38, 0)


def clone(root, tag, suit=None):
    """A copy of the whole body (meshes shared, the suit meshes copied and tinted when 'suit' is given)."""
    made = {}
    for ob in [root] + list(root.children_recursive):
        c = ob.copy()
        if suit is not None and ob.name.split(".")[0].endswith("_suit"):
            c.data = ob.data.copy()
            tint(c, suit)
        c.name = ob.name + "#" + tag
        hp.link(c)
        made[ob] = c
    for ob, c in made.items():
        if ob.parent in made:
            c.parent = made[ob.parent]
            c.matrix_parent_inverse = ob.matrix_parent_inverse.copy()
    return made[root]


def tint(ob, colour):
    """What the game will do: the 0.8 suit grey becomes exactly the crew colour (multiply by colour / 0.8)."""
    attr = ob.data.color_attributes["Col"]
    k = [c / SUIT[0] for c in colour]
    for d in attr.data:
        c = d.color_srgb
        d.color_srgb = (min(1, c[0] * k[0]), min(1, c[1] * k[1]), min(1, c[2] * k[2]), c[3])


def place(root, loc, yaw=0.0, tilt=None):
    root.rotation_mode = 'QUATERNION'
    q = Quaternion((0, 0, 1), math.radians(yaw))
    if tilt is not None:
        q = q @ tilt
    root.rotation_quaternion = q
    root.location = loc


def lowest(root, label):
    """Prints how far the posed body reaches below the ground (z = 0) and returns the lowest z."""
    bpy.context.view_layer.update()
    low = min((o.matrix_world @ v.co).z for o in root.children_recursive if o.type == 'MESH' for v in o.data.vertices)
    print(f"[pose] {label}: lowest point z = {low:+.3f} m")
    return low


def show(objs):
    keep = set()
    for o in objs:
        keep.add(o)
        keep.update(o.children_recursive)
    for o in bpy.context.scene.objects:
        if o.type in ('MESH', 'EMPTY') and o.name != "Ground":
            o.hide_render = o not in keep


def ortho(name, target, yaw, pitch, scale, dist=12.0):
    cam = hp.camera(name, target, dist, yaw, pitch)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = scale
    return cam


def resolution(w, h):
    r = bpy.context.scene.render
    r.resolution_x, r.resolution_y = w, h


def sun(elevation, azimuth, energy=3.5):
    s = bpy.data.objects["Sun"]
    s.rotation_euler = (math.radians(90 - elevation), 0, math.radians(azimuth))
    s.data.energy = energy


# =================================================================================================================
# Export (not run by default: 'export' writes into the Unity project)
# =================================================================================================================

def export_fbx(root, path):
    """The hierarchy as one FBX: joints as nodes (origins at the pivots), the same options as hp.export_fbx."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    obs = [root] + list(root.children_recursive)
    mods = []
    for o in obs:
        o.select_set(True)
        if o.type == 'MESH':
            t = o.modifiers.new("Triangulate", 'TRIANGULATE')
            t.quad_method = 'BEAUTY'
            t.ngon_method = 'BEAUTY'
            mods.append((o, t))
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', colors_type='SRGB', mesh_smooth_type='FACE',
                             use_mesh_modifiers=True, bake_space_transform=False, object_types={'EMPTY', 'MESH'},
                             add_leaf_bones=False)
    for o, t in mods:
        o.modifiers.remove(t)
    print("exported", path)


# =================================================================================================================
# Main
# =================================================================================================================

def batch1_props():
    lib = _lib("dross_batch1.py")
    crate = lib["supply_crate"]("supply_crate")
    drum = lib["drum"]("drum_red", "YardRed", seed=3)
    return crate, drum


def loot_case():
    a = Asset("loot_case", 31)
    a.box((0.46, 0.32, 0.26), (0, 0, 0), colour="Gunmetal", edge="Steel", bevel=0.02, rust=0.3)
    a.box((0.47, 0.33, 0.05), (0, 0, 0.06), colour="TallowOrange", bevel=0.01)
    a.box((0.12, 0.34, 0.03), (0, 0, -0.06), colour="CompanyWhite", bevel=0.0)
    return a.build(ao=AO, ao_distance=0.3)


def export_segments(root, folder):
    """One FBX per segment (contractor_<Joint>.fbx: the segment and its _suit mesh unparented at the origin, vertices relative to
    the joint pivot). The game builds the joint hierarchy itself (World/CrewModel.cs), so the FBX exporter never has to carry a
    hierarchy through its axis conversion."""
    os.makedirs(folder, exist_ok=True)
    by_name = {o.name: o for o in root.children_recursive}
    for seg in SEGMENTS:
        obs = [by_name[seg], by_name[seg + "_suit"]]
        keep = [(o, o.parent, o.matrix_world.copy()) for o in obs]
        for o in obs:
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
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
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, f"contractor_{seg}.fbx"), use_selection=True,
                                 apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', colors_type='SRGB',
                                 mesh_smooth_type='FACE', bake_space_transform=True, use_mesh_modifiers=True,
                                 object_types={'MESH'}, add_leaf_bones=False)
        for o, t in mods:
            o.modifiers.remove(t)
        for o, par, mw in keep:
            o.parent = par
            o.matrix_world = mw
    print("exported segments to", folder)


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    root, total = build_contractor(HORROR)
    print(f"[z-fight] total unresolved pairs: {Asset.issues}" + (" (horror layer)" if HORROR else ""))

    exp = next((a for a in ARGS if a == "export" or a.startswith("export=")), None)
    if exp:
        export_segments(root, FBX)

    if "norender" not in ARGS:
        if HORROR:
            before = Asset.issues
            plain, _ = build_contractor(False)   # for the before/after pair
            print(f"[z-fight] plain build for the comparison: {Asset.issues - before} unresolved pairs")
            render_horror(root, plain)
        else:
            render_all(root)
    root.hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "crew_contractor.blend"))


def render_all(root):
    hp.setup_look(sun_elevation=34, sun_azimuth=150, line_px=1.5)
    g = hp.ground(120.0, lumps=0.0)
    g.name = "Ground"
    slot0 = SUITS[0]
    P = lambda n: os.path.join(OUT, n)

    # 1. Turnaround (orthographic): front, 3/4 front, side, back.
    copies = []
    for i, yaw in enumerate((0, -40, -90, 180)):
        c = clone(root, f"turn{i}", slot0)
        place(c, (2.25 - i * 1.5, 0, 0), yaw)
        copies.append(c)
    show(copies)
    resolution(2200, 1100)
    hp.set_fog(40, 300, 0.4)
    hp.render(ortho("Cam_Turn", (0, 0, 1.0), 180, 2, 6.2), P("turnaround.png"))

    # Single views, perspective, portrait.
    hero = clone(root, "hero", slot0)
    place(hero, (0, 0, 0), 0)
    show([hero])
    resolution(1100, 1400)
    for name, yaw, pitch, az in (("front", 180, 6, 150), ("three_quarter", 140, 9, 150), ("side", 90, 5, 120),
                                 ("back", 0, 9, 330)):
        sun(34, az)
        hp.render(hp.camera("Cam_" + name, (0, 0, 0.98), 3.5, yaw, pitch, lens=50), P(f"{name}.png"))
    sun(34, 150)

    # 2. Helmet close-up.
    resolution(1400, 1100)
    hp.render(hp.camera("Cam_Helmet", (0.03, 0.05, 1.79), 1.05, 156, 6, lens=60), P("helmet.png"))
    sun(30, 330)
    hp.render(hp.camera("Cam_HelmetBack", (0.0, -0.1, 1.55), 1.6, 25, 14, lens=50), P("back_detail.png"))
    sun(34, 150)

    # 3. Pose sheet.
    poses = []
    case = loot_case()
    for i, kind in enumerate(("stand", "walk", "crouch", "carry")):
        c = clone(root, "pose" + kind, slot0)
        place(c, (3.6 - i * 1.6, 0, 0), 32)
        pose(c, kind)
        poses.append(c)
        low = lowest(c, kind)
        c.location.z -= low   # the sheet stands every pose on the ground (the game's numbers are in the log)
    bpy.context.view_layer.update()
    hands = [o for o in poses[3].children_recursive if o.name.startswith(("ElbowL#", "ElbowR#")) and "_suit" not in o.name]
    mid = sum(((h.matrix_world @ Vector((0, 0.03, -0.3))) for h in hands), Vector()) / 2
    case.location = mid + Vector((0, 0.06, 0))
    dead = clone(root, "posedead", slot0)
    pose(dead, "dead")
    place(dead, (-2.3, 0.2, 0.2), -90, urot(-90))   # the game's Lying pose lifts the root 0.2 m
    low = lowest(dead, "dead (root lifted 0.2 as in CrewModel.SetPose)")
    dead.location.z -= low   # rest it on the ground for the sheet
    poses += [dead, case]
    show(poses)
    resolution(2200, 1000)
    hp.render(hp.camera("Cam_Poses", (0.1, 0, 0.75), 12.0, 168, 12, lens=45), P("poses.png"))

    # 4. Scale check next to batch 1's supply crate and a drum.
    crate, drum = batch1_props()
    crate.location = (1.1, 0.2, 0)
    crate.rotation_euler = (0, 0, math.radians(192))   # logo side to the camera
    drum.location = (-0.85, 0.1, 0)
    sc = clone(root, "scale", slot0)
    place(sc, (0, 0, 0), 0)
    show([sc, crate, drum])
    resolution(1600, 1000)
    hp.render(ortho("Cam_Scale", (0.15, 0, 1.0), 165, 3, 3.6), P("scale.png"))

    # 5. Suit tints (NetPlayer.Suits).
    tints = []
    for i, colour in enumerate(SUITS):
        c = clone(root, f"tint{i}", colour)
        place(c, (-2.1 + i * 1.4, 0, 0), -18)
        tints.append(c)
    show(tints)
    resolution(2000, 1000)
    hp.render(hp.camera("Cam_Tints", (0, 0, 1.0), 7.6, 172, 6, lens=50), P("tints.png"))

    # 6. Readability: 20 m away in the day haze, and at dusk with the headlamp on.
    far = clone(root, "far", slot0)
    place(far, (0, 0, 0), -30)
    show([far])
    resolution(1600, 900)
    hp.set_fog(hp.LOOK["fog_start"], hp.LOOK["fog_end"], hp.LOOK["fog_max"])
    hp.render(hp.camera("Cam_Far", (0, 0, 1.0), 20.0, 160, 3, lens=50), P("distance_20m.png"))
    lamp = bpy.data.lights.new("Headlamp", 'SPOT')
    lamp.energy = 0   # the glow of the lens only: a spot pool reads as a blob in this fog
    lamp.color = hp.col("Lens")
    lamp.spot_size = math.radians(42)
    lamp.spot_blend = 0.5
    lamp.shadow_soft_size = 0.02
    lob = bpy.data.objects.new("Headlamp", lamp)
    hp.link(lob)
    head = next(o for o in far.children_recursive if o.name.startswith("Head#"))
    lob.parent = head
    lob.location = Vector((0.188, 0.095, 1.876)) - PIVOT["Head"]
    lob.rotation_euler = (math.radians(52), 0, 0)   # forward and down: a pool of light ahead
    hp.set_mood(light=(0.95, 0.6, 0.46), shadow=(0.3, 0.27, 0.4), haze="#5A3227", sky_top="#3E2520",
                fog=(4.0, 48.0, 0.97), sun_colour=(1.0, 0.4, 0.26), sun_energy=1.3, sun_elevation=5, sun_azimuth=150,
                world=0.5)
    hp.set_fog(6.0, 40.0, 0.95)   # a little more ground around the feet than the diorama's dusk
    hp.render(hp.camera("Cam_Dusk", (0.2, 0.5, 0.9), 4.6, 150, 12, lens=35), P("dusk.png"))


SHOTS = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)   # only=helmet_sticker,chest ...


def render_horror(root, plain):
    """The horror pass's sheet: turnaround, singles, close-ups, before/after, tints, 20 m and dusk."""
    hp.setup_look(sun_elevation=34, sun_azimuth=150, line_px=1.5)
    g = hp.ground(120.0, lumps=0.0)
    g.name = "Ground"
    slot0 = SUITS[0]
    P = lambda n: os.path.join(OUT, n)
    want = lambda n: SHOTS is None or n in SHOTS

    if want("turnaround"):
        copies = []
        for i, yaw in enumerate((0, -40, -90, 180)):
            c = clone(root, f"turn{i}", slot0)
            place(c, (2.25 - i * 1.5, 0, 0), yaw)
            copies.append(c)
        show(copies)
        resolution(2200, 1100)
        hp.set_fog(40, 300, 0.4)
        hp.render(ortho("Cam_Turn", (0, 0, 1.0), 180, 2, 6.2), P("turnaround.png"))

    hero = clone(root, "hero", slot0)
    place(hero, (0, 0, 0), 0)
    show([hero])
    hp.set_fog(40, 300, 0.4)
    resolution(1100, 1400)
    for name, yaw, pitch, az in (("front", 180, 6, 150), ("three_quarter", 140, 9, 150), ("side", 90, 5, 120),
                                 ("back", 0, 9, 330)):
        if want(name):
            sun(34, az)
            hp.render(hp.camera("Cam_" + name, (0, 0, 0.98), 3.5, yaw, pitch, lens=50), P(f"{name}.png"))

    # Close-ups (sun from where it lights the detail).
    resolution(1400, 1100)
    for name, target, dist, yaw, pitch, lens, az in (
            ("helmet_sticker", (-0.05, 0.05, 1.82), 0.95, 212, 8, 60, 200),
            ("sticker_macro", (-0.107, 0.139, 1.9), 0.32, 222, 10, 60, 210),
            ("helmet_candle", (0.1, -0.03, 1.84), 0.95, 62, 8, 60, 70),
            ("chest_tags", (0.0, 0.17, 1.37), 0.75, 172, 6, 50, 160),
            ("pack", (0.12, -0.2, 1.33), 0.9, 75, 6, 50, 80),
            ("knees_boots", (0.0, 0.08, 0.3), 1.35, 160, 14, 50, 150)):
        if want(name):
            sun(34, az)
            hp.render(hp.camera("Cam_" + name, target, dist, yaw, pitch, lens=lens), P(f"{name}.png"))
    sun(34, 150)

    # Before / after at the same angle.
    if want("before_after"):
        resolution(1100, 1400)
        cam = hp.camera("Cam_BA", (0, 0, 1.05), 3.1, 148, 8, lens=50)
        before = clone(plain, "before", slot0)
        place(before, (0, 0, 0), 0)
        show([before])
        hp.render(cam, P("before_plain.png"))
        show([hero])
        hp.render(cam, P("after_horror.png"))
        cam2 = hp.camera("Cam_BA2", (0, 0, 1.05), 3.1, 20, 8, lens=50)
        sun(34, 330)
        show([before])
        hp.render(cam2, P("before_plain_back.png"))
        show([hero])
        hp.render(cam2, P("after_horror_back.png"))
        sun(34, 150)

    if want("tints"):
        tints = []
        for i, colour in enumerate(SUITS):
            c = clone(root, f"tint{i}", colour)
            place(c, (-2.1 + i * 1.4, 0, 0), -18)
            tints.append(c)
        show(tints)
        resolution(2000, 1000)
        hp.render(hp.camera("Cam_Tints", (0, 0, 1.0), 7.6, 172, 6, lens=50), P("tints.png"))

    if want("distance_20m") or want("dusk"):
        far = clone(root, "far", slot0)
        place(far, (0, 0, 0), -30)
        show([far])
        resolution(1600, 900)
        hp.set_fog(hp.LOOK["fog_start"], hp.LOOK["fog_end"], hp.LOOK["fog_max"])
        if want("distance_20m"):
            hp.render(hp.camera("Cam_Far", (0, 0, 1.0), 20.0, 160, 3, lens=50), P("distance_20m.png"))
        if want("dusk"):
            hp.set_mood(light=(0.95, 0.6, 0.46), shadow=(0.3, 0.27, 0.4), haze="#5A3227", sky_top="#3E2520",
                        fog=(4.0, 48.0, 0.97), sun_colour=(1.0, 0.4, 0.26), sun_energy=1.3, sun_elevation=5,
                        sun_azimuth=150, world=0.5)
            hp.set_fog(6.0, 40.0, 0.95)
            hp.render(hp.camera("Cam_Dusk", (0.06, 0.0, 1.62), 1.7, 58, 8, lens=40), P("dusk.png"))


main()
