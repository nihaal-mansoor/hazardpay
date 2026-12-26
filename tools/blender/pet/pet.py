"""
The ship pet: the user's own crocheted doll (photos in docs/art/pet/).
  blender -b -P tools/blender/pet/pet.py -- [noao] [norender] [export]
Renders go to docs/art/renders/pet/. 'export' writes one FBX per animated part to
HazardPay/My project/Assets/_Project/Art/Models/Pet/ plus colliders_pet.json.

Axes: Blender x right, y forward, z up; the doll faces -y. Every part is modelled around its own pivot (so it can
swing in Unity). Pivots, in body-centre coordinates, are in PIV. The body centre stands PET_H above the floor.
Character right = -x, character left = +x.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "pet")
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Pet")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS

hp.PALETTE.update({
    "Chenille": "#563CA8", "ChenilleLight": "#7C66C8", "ChenilleDark": "#412C86",
    "Pipe": "#17151C", "PipeFuzz": "#25222D",
    "Bead": "#0B0A10", "BeadShine": "#FFFFFF", "Blush": "#E2625C",
    "Pom": "#C4D63E", "PomDark": "#9DB02E",
    "Walnut": "#5A3A24", "WalnutLight": "#7A5436", "Mustard": "#C8962E", "MustardDark": "#A87A22", "Cream": "#E3D3B0",
})

RAD = (0.215, 0.185, 0.165)        # body ellipsoid radii: wide, deep, flattened
PET_H = 0.21                       # body centre above the floor
PIV = {
    "antenna": (0.0, 0.012, 0.15),
    "arm_l": (0.185, 0.0, 0.085), "arm_r": (-0.185, 0.0, 0.085),
    "leg_l": (0.125, -0.03, -0.115), "leg_r": (-0.125, -0.03, -0.115),
}
POM_AT = (0.0, -0.004, 0.122)      # pom-pom centre in antenna space


def surf_y(x, z, off=0.0):
    """Front surface y of the body at (x, z); off pushes outward."""
    k = max(0.0, 1.0 - (x / RAD[0]) ** 2 - (z / RAD[2]) ** 2)
    return -RAD[1] * math.sqrt(k) - off


def normal_at(p):
    n = Vector((p[0] / RAD[0] ** 2, p[1] / RAD[1] ** 2, p[2] / RAD[2] ** 2))
    return n.normalized()


def ico(a, name_pos, scale, rot=None, colour="Bead", sub=2, jitter=0.0, glow=False):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    if jitter:
        off = Vector((a.rng.random() * 30, a.rng.random() * 30, a.rng.random() * 30))
        for v in bm.verts:
            v.co *= 1.0 + noise.noise(v.co * 2.0 + off) * jitter
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    m = Matrix.Translation(Vector(name_pos))
    if rot is not None:
        m = m @ rot.to_matrix().to_4x4()
    return a._finish(bm, m, colour, colour, 0, 1, 0.0, False, glow, 40, 0)


def tube(a, pts, radius, c1="Pipe", c2="PipeFuzz", sides=6, fuzz=0.18, taper=0.0):
    """A fuzzy pipe-cleaner: a ring every step along pts, alternate rings a little fatter and twisted."""
    bm = bmesh.new()
    rings = []
    d0 = (pts[1] - pts[0]).normalized()
    ref = Vector((0, 1, 0)) if abs(d0.y) < 0.9 else Vector((1, 0, 0))
    u = d0.cross(ref).normalized()
    for k, p in enumerate(pts):
        d = ((pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)])).normalized()
        u = (u - d * u.dot(d)).normalized()
        w = d.cross(u)
        r = radius * (1.0 + fuzz * (k % 2)) * (1.0 - taper * k / (len(pts) - 1))
        tw = math.radians(30 * (k % 2))
        ring = []
        for s in range(sides):
            ang = 2 * math.pi * s / sides + tw
            ring.append(bm.verts.new(p + (u * math.cos(ang) + w * math.sin(ang)) * r))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for s in range(sides):
            t = (s + 1) % sides
            bm.faces.new((rings[k][s], rings[k][t], rings[k + 1][t], rings[k + 1][s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = a._finish(bm, Matrix.Identity(4), c1, c1, 0, 1, 0.0, False, False, 40, 0)
    attr = ob.data.color_attributes["Col"]
    for p in ob.data.polygons:
        if p.index < (len(pts) - 1) * sides and (p.index // sides) % 2 == 1:
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*hp.col(c2), 1.0)
    return ob


def lerp_path(f, n):
    return [Vector(f(i / (n - 1))) for i in range(n)]


# ---------------------------------------------------------------------------------------------------------------
# Parts
# ---------------------------------------------------------------------------------------------------------------

def make_body():
    a = Asset("pet_body", seed=4)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    off = Vector((7.3, 2.1, 5.5))
    for v in bm.verts:
        n = v.co.copy()
        lump = noise.noise(n * 6.0 + off) * 0.03 + noise.noise(n * 13.0 + off) * 0.014   # knit bumps, faceted
        k = 1.0 + lump
        v.co = Vector((n.x * RAD[0] * k, n.y * RAD[1] * k, n.z * RAD[2] * k))
    ob = a._finish(bm, Matrix.Identity(4), "Chenille", "Chenille", 0, 1, 0.0, False, False, 40, 0)
    me = ob.data
    attr = me.color_attributes["Col"]
    for p in me.polygons:
        c = p.center
        lat = math.asin(max(-1, min(1, c.z / RAD[2] / max(0.001, c.length / 1.0 * 0 + 1))) * 0.999) if False else math.atan2(c.z / RAD[2], math.hypot(c.x / RAD[0], c.y / RAD[1]))
        rows = 0.5 + 0.5 * math.sin(lat * 26.0 + noise.noise(c * 3.0) * 2.0)      # crochet rows
        n2 = noise.noise(c * 14.0 + off)
        t = max(0.0, min(1.0, 0.05 + 0.40 * rows + 0.55 * n2 + 0.22 * max(0.0, c.z / RAD[2])))   # a little lighter on top
        colour = hp.mix("ChenilleDark", "Chenille", min(1.0, t * 2.0)) if t < 0.5 else hp.mix("Chenille", "ChenilleLight", (t - 0.5) * 2.0)
        for li in p.loop_indices:
            attr.data[li].color_srgb = (*colour, 1.0)
        p.use_smooth = False
    return a


def make_eyes():
    a = Asset("pet_eyes", seed=5)
    for s in (-1, 1):
        x, z = s * 0.125, -0.02
        y = surf_y(x, z, 0.006)
        rot = normal_at((x, y, z)).rotation_difference(Vector((0, 1, 0))) if False else Vector((0, 1, 0)).rotation_difference(normal_at((x, y, z)))
        ico(a, (x, y, z), (0.021, 0.014, 0.027), rot, "Bead", sub=2)
        # glossy highlight: a small white bead on the upper inner side of the eye, proud of its surface
        n = normal_at((x, y, z))
        hl = Vector((x, y, z)) + Vector((-s * 0.006, 0, 0.010)) + n * 0.0135
        ico(a, tuple(hl), (0.0075, 0.0035, 0.0075), rot, "BeadShine", sub=1)
    a.collider((0, 0, 0), (0.01, 0.01, 0.01))
    return a


def make_eyes_closed():
    a = Asset("pet_eyes_closed", seed=6)
    for s in (-1, 1):
        pts = []
        for i in range(7):
            u = i / 6 * 2 - 1
            x = s * 0.125 + u * 0.026
            z = -0.016 - 0.011 * (1 - u * u)
            pts.append(Vector((x, surf_y(x, z, 0.004), z)))
        tube(a, pts, 0.0062, "Bead", "Bead", sides=5, fuzz=0.0, taper=0.0)
    return a


def make_blush():
    a = Asset("pet_blush", seed=7)
    for s in (-1, 1):
        x, z = s * 0.158, -0.064
        y = surf_y(x, z, -0.0012)
        n = normal_at((x, y, z))
        rot = Vector((0, 1, 0)).rotation_difference(n)
        from mathutils import Quaternion
        rot = rot @ Quaternion(Vector((0, 1, 0)), math.radians(s * 14))
        ico(a, (x, y, z), (0.021, 0.004, 0.009), rot, "Blush", sub=1)
    return a


def make_pom():
    a = Asset("pet_pom", seed=8)
    # a round bobble of lime yarn, a little taller than wide like the real one; the faint night glow is added in Unity
    ico(a, (0, 0, 0), (0.031, 0.031, 0.037), None, "Pom", sub=2, jitter=0.16)
    bm_attr = a.parts[0].data.color_attributes["Col"]
    for p in a.parts[0].data.polygons:
        t = 0.5 + 0.5 * noise.noise(p.center * 40.0)
        c = hp.mix("PomDark", "Pom", t)
        for li in p.loop_indices:
            bm_attr.data[li].color_srgb = (*c, 1.0)
    return a


def make_antenna():
    a = Asset("pet_antenna", seed=9)
    pts = lerp_path(lambda t: (0.0, -0.008 * t * t, -0.03 + 0.14 * t + 0.0 * math.sin(t * 6)), 8)
    tube(a, pts, 0.0095, fuzz=0.12)
    return a


def make_arm(s):
    a = Asset("pet_arm_" + ("l" if s > 0 else "r"), seed=10 + s)
    L = 0.27

    def f(t):
        x = s * (0.012 + 0.07 * t + 0.026 * math.sin(2 * math.pi * 1.5 * t + 0.7))
        y = 0.014 * math.sin(2 * math.pi * 1.1 * t + 1.0)
        z = -0.025 + L * t
        return (x, y, z)
    tube(a, lerp_path(f, 25), 0.0100, fuzz=0.12)
    return a


def make_leg(s):
    a = Asset("pet_leg_" + ("l" if s > 0 else "r"), seed=20 + s)

    def f(t):
        return (s * (0.006 * t + 0.02 * t * t + 0.04 * t ** 4), 0.01 * t, 0.018 - 0.078 * t)
    tube(a, lerp_path(f, 7), 0.0100, fuzz=0.12)
    return a

def make_basket():
    """A company-issue pet basket: a walnut slat bowl with a mustard cushion. Floor-standing, origin at the base centre."""
    a = Asset("pet_basket", seed=30)
    a.lathe([(0.001, 0.0), (0.33, 0.0), (0.40, 0.05), (0.42, 0.17), (0.37, 0.17), (0.34, 0.08), (0.001, 0.08)],
            colour="Walnut", edge="WalnutLight", sides=12, smooth=False)
    # two woven bands round the outside, a rim cap, and the company stripe (cream) on the cushion edge
    a.lathe([(0.402, 0.075), (0.426, 0.075), (0.426, 0.095), (0.402, 0.095)], colour="WalnutLight", sides=12, smooth=False)
    a.lathe([(0.412, 0.125), (0.432, 0.125), (0.432, 0.145), (0.412, 0.145)], colour="WalnutLight", sides=12, smooth=False)
    a.lathe([(0.001, 0.07), (0.30, 0.07), (0.325, 0.105), (0.30, 0.145), (0.001, 0.155)], colour="Mustard", edge="MustardDark", sides=12, smooth=False)
    a.lathe([(0.309, 0.098), (0.331, 0.098), (0.331, 0.112), (0.309, 0.112)], colour="Cream", sides=12, smooth=False)
    return a

# ---------------------------------------------------------------------------------------------------------------
# Scene + poses
# ---------------------------------------------------------------------------------------------------------------

def build_all():
    A = {
        "body": make_body(), "eyes": make_eyes(), "eyes_closed": make_eyes_closed(), "blush": make_blush(),
        "pom": make_pom(), "antenna": make_antenna(), "arm_l": make_arm(1), "arm_r": make_arm(-1),
        "leg_l": make_leg(1), "leg_r": make_leg(-1),
    }
    objs = {}
    A["basket"] = make_basket()
    for k, a in A.items():
        ao = AO and k in ("body",)
        objs[k] = a.build(ao=ao, ao_distance=0.25, ao_strength=0.6, gradient=0.12)
    objs["basket"].location = (0.9, 0, 0)
    body = objs["body"]
    body.location = (0, 0, PET_H)
    for k in ("eyes", "eyes_closed", "blush", "antenna", "arm_l", "arm_r", "leg_l", "leg_r"):
        objs[k].parent = body
        objs[k].location = PIV.get(k, (0, 0, 0))
    objs["pom"].parent = objs["antenna"]
    objs["pom"].location = POM_AT
    return A, objs


POSES = {
    # part: (location offset, rotation degrees XYZ, scale)
    "idle": {"body": ((0, 0, 0), (0, 0, 0), (1, 1, 1)), "arm_l": ((0, 0, 0), (0, -6, 0), None), "arm_r": ((0, 0, 0), (0, 6, 0), None),
             "antenna": ((0, 0, 0), (-4, 0, 3), None), "eyes": "open"},
    "happy": {"body": ((0, 0, 0.07), (0, 0, 8), (0.96, 0.96, 1.06)), "arm_l": ((0, 0, 0), (-12, 38, 0), None), "arm_r": ((0, 0, 0), (-12, -38, 0), None),
              "antenna": ((0, 0, 0), (10, 0, -14), None), "leg_l": ((0, 0, 0), (0, -22, 0), None), "leg_r": ((0, 0, 0), (0, 22, 0), None), "eyes": "open"},
    "sleep": {"body": ((0, 0, -0.045), (0, 0, 0), (1.06, 1.04, 0.80)), "arm_l": ((0, 0, 0), (0, 82, 0), None), "arm_r": ((0, 0, 0), (0, -82, 0), None),
              "antenna": ((0, 0, 0), (38, 0, 0), None), "leg_l": ((0, 0, 0), (0, -70, 0), None), "leg_r": ((0, 0, 0), (0, 70, 0), None), "eyes": "closed"},
    "curious": {"body": ((0.0, 0, 0.0), (0, 14, -10), (1, 1, 1)), "arm_l": ((0, 0, 0), (0, 22, 0), None), "arm_r": ((0, 0, 0), (0, 40, 0), None),
                "antenna": ((0, 0, 0), (0, 22, 0), None), "eyes": "open"},
}


def apply_pose(objs, name):
    pose = POSES[name]
    for k in ("body", "arm_l", "arm_r", "antenna", "leg_l", "leg_r"):
        base = (0, 0, PET_H) if k == "body" else PIV[k] if k in PIV else (0, 0, 0)
        loc, rot, scale = pose.get(k, ((0, 0, 0), (0, 0, 0), None))
        ob = objs[k]
        ob.location = tuple(base[i] + loc[i] for i in range(3))
        ob.rotation_euler = tuple(math.radians(r) for r in rot)
        ob.scale = scale if scale else (1, 1, 1)
    objs["eyes"].hide_render = pose["eyes"] != "open"
    objs["eyes_closed"].hide_render = pose["eyes"] != "closed"
    bl = pose.get("blush", 1.0)
    objs["blush"].scale = (bl, bl, bl)


def lights_and_ground():
    hp.reset_scene()
    hp.setup_look(sun_elevation=38, sun_azimuth=320, haze="#CDBFD6", fog=(40, 120, 0.2))
    g = hp.ground(30.0, colour="#C9B79C", patch="#A99578", lumps=0.0)
    return g


def shot(name, target, dist, yaw, pitch, lens=50):
    cam = hp.camera("Cam_" + name, target, dist, yaw, pitch, lens)
    hp.render(cam, os.path.join(OUT, name + ".png"))


def main():
    lights_and_ground()
    A, objs = build_all()
    for k, a in A.items():
        print(f"[audit] {k}: tris~{sum(len(p.vertices) for p in [objs[k].data])} verts")
    if "export" in ARGS:
        export(A, objs)
        return
    if "norender" in ARGS:
        return
    os.makedirs(OUT, exist_ok=True)
    c = (0, 0, PET_H + 0.1)
    apply_pose(objs, "idle")
    shot("front", c, 1.9, 0, 3)
    shot("three_quarter", c, 1.9, 38, 12)
    shot("side", c, 1.9, 90, 3)
    shot("back", c, 1.9, 180, 6)
    shot("top", c, 1.9, 20, 68)
    shot("basket", (0.9, 0, 0.1), 1.6, 30, 30)
    shot("photo_match", c, 1.7, 0, 0, lens=60)
    for pose in ("idle", "happy", "sleep", "curious"):
        apply_pose(objs, pose)
        shot("pose_" + pose, c, 1.9, 22, 8)
    apply_pose(objs, "sleep")
    objs["body"].location = (0.9, 0, 0.09 + PET_H - 0.045)
    shot("nap_in_basket", (0.9, 0, 0.18), 1.6, 25, 22)
    print("Asset.issues", Asset.issues)


def export(A, objs):
    os.makedirs(FBX, exist_ok=True)
    apply_pose(objs, "idle")
    names = []
    for k, ob in objs.items():
        ob.hide_render = False
        ob.parent = None
        ob.location = (0, 0, 0)
        ob.rotation_euler = (0, 0, 0)
        ob.scale = (1, 1, 1)
        hp.export_fbx(ob, os.path.join(FBX, ob.name + ".fbx"))
        names.append(ob.name)
        d = ob.dimensions
        print(f"[export] {ob.name}: {d.x:.3f} x {d.y:.3f} x {d.z:.3f} m, {len(ob.data.polygons)} faces")
    # the pet has no solid collider (it must never block a player); the basket carries its own
    hp.merge_colliders(os.path.join(FBX, "colliders_pet.json"), [n for n in names])


main()
