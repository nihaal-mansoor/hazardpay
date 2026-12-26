"""
First-person arms (round 2): the contractor's forearm and thick work glove, seen from behind and above, holding the knife,
pistol, medkit and two-handed loads. Replaces the code-built glove blob + orange cuff + flat sleeve block in
Player/WeaponController.cs (Hand()).

  blender -b -P tools/blender/round2_arms.py -- [noao] [norender] [export]

Same look as the contractor (crew_contractor.py build_forearm): olive suit sleeve (neutral grey here, tinted by the game like the
crew's suits: the '_suit' mesh), reflective tape ring, orange gauntlet cuff with a webbing strap, a thick charcoal work glove with
curled fingers, a thumb and rubber knuckle guards; the left wrist carries the amber dosimeter.

Models: fparm_r, fparm_l (each exports glove mesh + a child mesh named *_suit). Axes (Blender; Unity is (x, z, y)):
  origin = the centre of the closed fist (where the grip passes through it), +Y forward (Unity +Z), +Z up.
  The fist closes round a grip running along Y (the knife handle); the knuckles face forward, the thumb lies along the inner side.
  The forearm runs back (-Y) from the wrist and drops a little, ending open 0.56 m behind the fist, below the camera.
FBX to HazardPay/My project/Assets/_Project/Art/Models/Crew/ (with 'export'); renders to docs/art/renders/round2/.
"""
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Crew")
OUT = os.path.join(ROOT, "docs", "art", "renders", "round2")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS

WS = 4.0   # built at 4x so the audit's tolerances mean something at glove size


def _lib(name):
    path = os.path.join(HERE, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


B2 = _lib("dross_batch2.py")
tube, loft = B2["tube"], B2["loft"]

SUIT = (0.8, 0.8, 0.8)
hp.PALETTE.update({
    "Glove": "#4A4541", "GloveLight": "#5C5650", "RigLight": "#3D4144", "Webbing": "#27262A", "Reflect": "#C9C6BC",
    "Rig": "#2F3235",
})


def S(v):
    return tuple(x * WS for x in v)


def arm(sx):
    """sx = +1 right arm, -1 left. Returns (glove object, suit object)."""
    name = "fparm_r" if sx > 0 else "fparm_l"
    g = Asset(name, 7 + sx)
    s = Asset(name + "_suit", 9 + sx)

    def box(size, loc, rot=(0, 0, 0), colour="Glove", edge="GloveLight", bevel=0.007):
        return g.box(S(size), S((loc[0] * sx, loc[1], loc[2])), rot, colour=colour, edge=edge, bevel=bevel * WS)

    # Back of the hand and the padded palm heel, wrist cuff of the glove.
    box((0.088, 0.085, 0.05), (0.0, -0.012, 0.010), bevel=0.012)
    box((0.070, 0.058, 0.009), (0.0, -0.004, 0.0385), colour="RigLight", edge=None, bevel=0.003)     # rubber back-of-hand pad
    box((0.078, 0.06, 0.058), (0.0, -0.075, 0.0), bevel=0.012)                                       # glove wrist
    # Four curled fingers (3 segments each), the little finger smaller.
    xs = (-0.0345, -0.0115, 0.0115, 0.0345)
    lens = (1.0, 1.04, 1.0, 0.86)
    for x, k in zip(xs, lens):
        w = 0.0205 if k > 0.9 else 0.019
        box((w, 0.040 * k, 0.026), (x, 0.043, 0.020), (-8, 0, 0), bevel=0.006)
        box((w, 0.026 * k, 0.024), (x, 0.0645, -0.002), (-55, 0, 0), bevel=0.006)
        box((w, 0.024 * k, 0.020), (x, 0.0545, -0.0285), (-125, 0, 0), bevel=0.005)
    # Rubber knuckle guard across the top of the fingers, with three ridges.
    box((0.084, 0.020, 0.010), (0.0, 0.052, 0.0365), colour="Rig", edge=None, bevel=0.004)
    # Thumb on the inner side: wrapped over the curled fingers' side.
    ix = -0.056
    box((0.026, 0.042, 0.028), (ix, 0.004, 0.016), (0, 0, 14), bevel=0.008)
    box((0.023, 0.036, 0.024), (ix - 0.004, 0.040, 0.012), (-12, 0, 10), bevel=0.007)
    box((0.020, 0.024, 0.02), (ix - 0.004, 0.064, 0.0), (-45, 0, 8), bevel=0.006)
    # Rubber grip patches on the outer side of the glove.
    box((0.010, 0.05, 0.026), (0.0468, -0.006, 0.0), colour="Rig", edge=None, bevel=0.003)

    # Orange gauntlet cuff with a webbing strap and buckle, then the sleeve with a reflective tape ring.
    wrist = [(0.0, -0.100, -0.004), (0.0, -0.118, -0.007), (0.0, -0.150, -0.012), (0.0, -0.172, -0.016)]
    tube(g, [S((sx * p[0], p[1], p[2])) for p in wrist], [r * WS for r in (0.043, 0.050, 0.054, 0.048)], "TallowOrange", sides=12)
    tube(g, [S((0.0, -0.1375, -0.0095)), S((0.0, -0.1465, -0.0115))], [0.0555 * WS, 0.0555 * WS], "Webbing", sides=12)
    path = [(0.0, -0.172, -0.016), (0.002, -0.26, -0.032), (0.005, -0.38, -0.058), (0.009, -0.47, -0.085), (0.013, -0.56, -0.12)]
    radii = [0.046, 0.051, 0.057, 0.062, 0.066]
    tube(s, [S((sx * p[0], p[1], p[2])) for p in path], [r * WS for r in radii], SUIT, sides=12)
    # Tape ring on the sleeve.
    def r_at(y):
        for i in range(len(path) - 1):
            if path[i + 1][1] <= y <= path[i][1]:
                t = (path[i][1] - y) / (path[i][1] - path[i + 1][1])
                p = [path[i][k] + (path[i + 1][k] - path[i][k]) * t for k in range(3)]
                return radii[i] + (radii[i + 1] - radii[i]) * t, p
        return radii[-1], path[-1]
    r0, p0 = r_at(-0.28)
    r1, p1 = r_at(-0.31)
    tube(g, [S((sx * p0[0], -0.28, p0[2])), S((sx * p1[0], -0.31, p1[2]))], [(r0 + 0.004) * WS, (r1 + 0.004) * WS], "Reflect", sides=12)
    if sx < 0:
        # Dosimeter strapped on the outside of the left wrist, its amber readout the only light on the suit.
        g.box(S((0.030, 0.052, 0.038)), S((-0.066, -0.135, -0.004)), colour="Rig", edge="RigLight", bevel=0.006 * WS)
        g.box(S((0.004, 0.03, 0.018)), S((-0.0825, -0.135, -0.002)), colour="Sodium", bevel=0.0, glow=True)
    return g, s


def finish(g, s):
    """Builds both meshes, scales them back to metres, names them (suit mesh is a child of the glove mesh)."""
    go = g.build(ao=AO, ao_distance=0.25 * WS)
    so = s.build(ao=AO, ao_distance=0.25 * WS)
    for ob in (go, so):
        for v in ob.data.vertices:
            v.co /= WS
        ob.data.update()
    so.parent = go
    hp.COLLIDERS[go.name] = []
    return go, so


def export(go, so, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    mods = []
    for o in (go, so):
        o.select_set(True)
        t = o.modifiers.new("Triangulate", 'TRIANGULATE')
        t.quad_method = 'BEAUTY'
        t.ngon_method = 'BEAUTY'
        mods.append((o, t))
    so.parent = None
    bpy.context.view_layer.objects.active = go
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z',
                             axis_up='Y', colors_type='SRGB', mesh_smooth_type='FACE', use_mesh_modifiers=True,
                             bake_space_transform=True, object_types={'MESH'}, add_leaf_bones=False)
    for o, t in mods:
        o.modifiers.remove(t)
    so.parent = go
    print("exported", path)


def tint(ob, colour):
    attr = ob.data.color_attributes["Col"]
    k = [c / SUIT[0] for c in colour]
    for d in attr.data:
        c = d.color_srgb
        d.color_srgb = (min(1, c[0] * k[0]), min(1, c[1] * k[1]), min(1, c[2] * k[2]), c[3])


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    built = {}
    for sx in (1, -1):
        g, s = arm(sx)
        built[g.name] = finish(g, s)
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    for n, (go, so) in built.items():
        tris = sum(len(p.vertices) - 2 for p in go.data.polygons) + sum(len(p.vertices) - 2 for p in so.data.polygons)
        print(f"[tris] {n}: {tris}")

    if "export" in ARGS:
        for n, (go, so) in built.items():
            export(go, so, os.path.join(FBX, n + ".fbx"))

    if "norender" not in ARGS:
        # Preview: tint the suit like the game does (CrewModel.Suit x 1.25) and show it all.
        for n, (go, so) in built.items():
            tint(so, tuple(min(1.0, c * 1.25) for c in (0.55, 0.47, 0.32)))
        hp.setup_look(sun_elevation=40, sun_azimuth=150, line_px=1.2)
        hp.ground(30.0, lumps=0.0)
        gr, sr = built["fparm_r"]
        gl, sl = built["fparm_l"]
        gl.location = (0.3, 0, 0)
        gr.location = (0, 0, 0)
        for ob in (gr, gl):
            ob.location.z = 0.25
        bpy.context.view_layer.update()
        shots = [("arms_side", (0.15, -0.2, 0.25), 0.9, 90, 10), ("arms_top", (0.15, -0.2, 0.25), 0.9, 0, 80),
                 ("arms_three_quarter", (0.15, -0.2, 0.25), 0.9, 35, 25), ("arms_front", (0.15, 0.0, 0.25), 0.8, 180, 15)]
        for name, tgt, dist, yaw, pitch in shots:
            cam = hp.camera("Cam_" + name, tgt, dist, yaw=yaw, pitch=pitch, lens=50)
            hp.set_fog(60, 200, 0.2)
            hp.render(cam, os.path.join(OUT, name + ".png"))
        # First-person: the camera behind the right fist as in the game (knife pose), 70 degrees.
        for ob, loc in ((gr, (0.17, 0.0, 1.5 - 0.22)), (gl, (-0.17, 0.0, 1.5 - 0.22))):
            ob.location = loc
        cam = hp.camera("Cam_fp", (0.0, 0.5, 1.5), 0.5, yaw=0, pitch=0, lens=24)
        cam.location = (0.0, -0.1, 1.5)
        cam.rotation_euler = (math.radians(86), 0, 0)
        hp.render(cam, os.path.join(OUT, "arms_fp.png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "round2_arms.blend"))


main()
