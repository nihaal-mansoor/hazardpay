"""
First-person arms in the Tallow & Sons company uniform (docs/art/COMPANY-STYLE.md): a leather work glove, a cream knit cuff
with a brass snap, the coverall sleeve (neutral grey '_suit' mesh, tinted by the game like the crew's suits), a cream
piping ring on the sleeve, and a brass wrist watch on the left. Replaces the round-2 arms (round2_arms.py) for the new
company look.

  blender -b -P tools/blender/company/arms_company.py -- [noao] [norender]

Models: fparm_r, fparm_l (each a glove mesh + a child mesh named *_suit), same axes as round2_arms.py:
  origin = the centre of the closed fist (where the grip passes through it), +Y forward (Unity +Z), +Z up.
  The fist closes round a grip running along Y (the knife handle); the knuckles face forward, the thumb on the inner side.
  The forearm runs back (-Y) from the wrist and drops a little, ending open 0.56 m behind the fist, below the camera.
Importable: build_arms() -> {"fparm_r": (glove, suit), "fparm_l": (glove, suit)}, tint(ob, colour), import_weapon(name).
Renders go to docs/art/renders/company/arms/ (no FBX, nothing is exported).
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
from mathutils import Matrix, Vector  # noqa: E402

import company as co  # noqa: E402
import hp  # noqa: E402
from hp import Asset  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
ROOT = co.ROOT
WEAPONS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Weapons")
WS = 4.0   # built at 4x so the audit's tolerances mean something at glove size
SUB = "arms"


def _lib(name):
    path = os.path.join(TOOLS, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


B2 = _lib("dross_batch2.py")
tube, loft = B2["tube"], B2["loft"]

SUIT = (0.8, 0.8, 0.8)
hp.PALETTE.update(co.EXTRA)
for _n, _h, _r in co.CORE:
    hp.PALETTE[_n] = _h
hp.PALETTE.update({"Leather": "#6A4129", "LeatherLight": "#86563A", "LeatherDark": "#45291A",
                   "Brass": "#B08D57", "BrassLight": "#CFB079", "Cream": "#E3D3B0", "CreamShade": "#CDBB95"})


def S(v):
    return tuple(x * WS for x in v)


def arm(sx):
    """sx = +1 right arm, -1 left. Returns (glove asset, suit asset), built at WS x."""
    name = "fparm_r" if sx > 0 else "fparm_l"
    g = Asset(name, 7 + sx)
    s = Asset(name + "_suit", 9 + sx)

    def box(size, loc, rot=(0, 0, 0), colour="Leather", edge="LeatherLight", bevel=0.007):
        return g.box(S(size), S((loc[0] * sx, loc[1], loc[2])), rot, colour=colour, edge=edge, bevel=bevel * WS)

    def cyl(r, h, loc, rot, colour, sides=10):
        return g.cyl(r * WS, h * WS, S((loc[0] * sx, loc[1], loc[2])), rot=rot, colour=colour, sides=sides, bevel=0.0,
                     origin='center')

    # Back of the hand and the padded palm heel; the glove's wrist.
    box((0.088, 0.085, 0.05), (0.0, -0.012, 0.010), bevel=0.012)
    box((0.052, 0.036, 0.006), (0.0, -0.006, 0.0365), colour="LeatherLight", edge=None, bevel=0.002)     # stitched back-of-hand pad
    cyl(0.0075, 0.006, (0.0, -0.006, 0.0405), (0, 0, 0), "Brass")                                        # brass snap
    box((0.078, 0.06, 0.058), (0.0, -0.075, 0.0), bevel=0.012)
    # Four curled fingers (3 segments each), the little finger smaller.
    xs = (-0.0345, -0.0115, 0.0115, 0.0345)
    lens = (1.0, 1.04, 1.0, 0.86)
    for x, k in zip(xs, lens):
        w = 0.0205 if k > 0.9 else 0.019
        box((w, 0.040 * k, 0.026), (x, 0.043, 0.020), (-8, 0, 0), bevel=0.006)
        box((w, 0.026 * k, 0.024), (x, 0.0645, -0.002), (-55, 0, 0), bevel=0.006)
        box((w, 0.024 * k, 0.020), (x, 0.0545, -0.0285), (-125, 0, 0), bevel=0.005)
    # A stitched leather knuckle band across the top of the fingers.
    box((0.080, 0.014, 0.007), (0.0, 0.054, 0.0355), colour="LeatherDark", edge=None, bevel=0.002)
    # Thumb on the inner side: wrapped over the curled fingers' side.
    ix = -0.056
    box((0.026, 0.042, 0.028), (ix, 0.004, 0.016), (0, 0, 14), bevel=0.008)
    box((0.023, 0.036, 0.024), (ix - 0.004, 0.040, 0.012), (-12, 0, 10), bevel=0.007)
    box((0.020, 0.024, 0.02), (ix - 0.004, 0.064, 0.0), (-45, 0, 8), bevel=0.006)
    # A dark leather grip patch on the outer side of the glove.
    box((0.010, 0.05, 0.026), (0.0468, -0.006, 0.0), colour="LeatherDark", edge=None, bevel=0.003)

    # Cream knit cuff over the wrist: ribs, and a brass snap on the outside. Then the coverall sleeve.
    wrist = [(0.0, -0.100, -0.004), (0.0, -0.118, -0.007), (0.0, -0.150, -0.012), (0.0, -0.172, -0.016)]
    tube(g, [S((sx * p[0], p[1], p[2])) for p in wrist], [r * WS for r in (0.043, 0.050, 0.054, 0.048)], "Cream", sides=12)
    for y, z in ((-0.126, -0.0085), (-0.141, -0.0105), (-0.156, -0.0135)):
        tube(g, [S((0.0, y, z)), S((0.0, y - 0.009, z - 0.0012))], [0.0556 * WS, 0.0556 * WS], "CreamShade", sides=12)
    cyl(0.0095, 0.007, (0.0555, -0.138, -0.0105), (0, 90, 0), "Brass")
    path = [(0.0, -0.172, -0.016), (0.002, -0.26, -0.032), (0.005, -0.38, -0.058), (0.009, -0.47, -0.085), (0.013, -0.56, -0.12)]
    radii = [0.046, 0.051, 0.057, 0.062, 0.066]
    tube(s, [S((sx * p[0], p[1], p[2])) for p in path], [r * WS for r in radii], SUIT, sides=12)

    def r_at(y):
        for i in range(len(path) - 1):
            if path[i + 1][1] <= y <= path[i][1]:
                t = (path[i][1] - y) / (path[i][1] - path[i + 1][1])
                p = [path[i][k] + (path[i + 1][k] - path[i][k]) * t for k in range(3)]
                return radii[i] + (radii[i + 1] - radii[i]) * t, p
        return radii[-1], path[-1]
    # Cream piping ring on the sleeve.
    r0, p0 = r_at(-0.30)
    r1, p1 = r_at(-0.314)
    tube(g, [S((sx * p0[0], -0.30, p0[2])), S((sx * p1[0], -0.314, p1[2]))], [(r0 + 0.004) * WS, (r1 + 0.004) * WS], "Cream", sides=12)
    if sx < 0:
        # Brass wrist watch on the left sleeve: leather strap, brass case, cream dial.
        r, p = r_at(-0.215)
        zc = p[2]
        tube(g, [S((p[0] * sx, -0.2, p[2])), S((p[0] * sx, -0.23, p[2] - 0.001))], [(r + 0.0035) * WS] * 2, "LeatherDark", sides=12)
        g.cyl(0.025 * WS, 0.013 * WS, S((p[0] * sx, -0.215, zc + r + 0.0095)), rot=(0, 0, 0), colour="Brass", edge="BrassLight",
              sides=12, bevel=0.0, origin='center')
        g.cyl(0.0195 * WS, 0.006 * WS, S((p[0] * sx, -0.215, zc + r + 0.0165)), rot=(0, 0, 0), colour="Cream", sides=12, bevel=0.0,
              origin='center')
        g.box(S((0.0035, 0.015, 0.0035)), S((p[0] * sx, -0.2195, zc + r + 0.0204)), colour="WalnutDark", bevel=0.0)
        g.box(S((0.011, 0.0035, 0.0035)), S((p[0] * sx - 0.0055, -0.215, zc + r + 0.0204)), colour="WalnutDark", bevel=0.0)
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


# ---------------------------------------------------------------------------------------------------------------
# Pistol hold: both gloves built round the Notary (notary.fbx), in ITS frame (origin = the grip centre, barrel +Y).
# The grip axis is raked 15 degrees (weapon_notary.py GRIP_ANGLE): AX up the grip, FX forward across it.
# ---------------------------------------------------------------------------------------------------------------
GA = math.radians(15)
AXV = Vector((0.0, math.sin(GA), math.cos(GA)))
FXV = Vector((0.0, math.cos(GA), -math.sin(GA)))


def L(c, b, a):
    """Grip-frame (across x, forward b, up the grip a) -> pistol frame."""
    return Vector((c, 0.0, 0.0)) + FXV * b + AXV * a


def forearm_from(g, s, W, d, sx, watch=False):
    """Cream knit cuff, ribs, brass snap and the coverall sleeve from the wrist W backwards along direction d."""
    d = Vector(d).normalized()
    P = lambda t: tuple((W + d * t) * WS)
    tube(g, [P(t) for t in (0.0, 0.018, 0.05, 0.072)], [r * WS for r in (0.043, 0.05, 0.054, 0.048)], "Cream", sides=12)
    for t in (0.03, 0.045, 0.06):
        tube(g, [P(t), P(t + 0.009)], [0.0556 * WS, 0.0556 * WS], "CreamShade", sides=12)
    ts = (0.072, 0.16, 0.28, 0.37, 0.46)
    radii = (0.046, 0.051, 0.057, 0.062, 0.066)
    tube(s, [P(t) for t in ts], [r * WS for r in radii], SUIT, sides=12)
    tube(g, [P(0.24), P(0.254)], [0.0602 * WS, 0.0612 * WS], "Cream", sides=12)
    out = Vector((sx, 0, 0))
    g.cyl(0.0095 * WS, 0.007 * WS, tuple((W + d * 0.04 + out * 0.0555) * WS), rot=(0, 90, 0), colour="Brass", sides=10,
          bevel=0.0, origin='center')
    if watch:
        c = W + d * 0.16 + Vector((0, 0, 0.056))
        g.cyl(0.025 * WS, 0.013 * WS, tuple(c * WS), rot=(0, 0, 0), colour="Brass", edge="BrassLight", sides=12, bevel=0.0,
              origin='center')
        g.cyl(0.0195 * WS, 0.006 * WS, tuple((c + Vector((0, 0, 0.0065))) * WS), colour="Cream", sides=12, bevel=0.0,
              origin='center')


def hand_pistol(sx):
    """sx = +1: the right (shooting) hand closed round the grip; sx = -1: the left support hand cupping under and round it."""
    name = "fparm_r_pistol" if sx > 0 else "fparm_l_pistol"
    g = Asset(name, 17 + sx)
    s = Asset(name + "_suit", 19 + sx)
    rot = (-15, 0, 0)

    def box(size, pos, colour="Leather", edge="LeatherLight", bevel=0.006, r=rot):
        return g.box(S(size), S(tuple(pos)), r, colour=colour, edge=edge, bevel=bevel * WS)

    if sx > 0:
        box((0.056, 0.034, 0.082), L(0.006, -0.0425, -0.012))
        box((0.006, 0.034, 0.05), L(0.0375, -0.038, -0.01), colour="LeatherLight", edge=None, bevel=0.002)
        g.cyl(0.0075 * WS, 0.006 * WS, S(tuple(L(0.0425, -0.038, -0.01))), rot=(0, 90, 0), colour="Brass", sides=10, bevel=0.0,
              origin='center')
        for a, k in ((-0.016, 1.0), (-0.039, 1.0), (-0.061, 0.85)):   # middle, ring, little finger round the front
            w = 0.021 * k
            box((0.018, 0.046, w), L(0.0285, -0.004, a), bevel=0.005)
            box((0.054, 0.018, w), L(0.0055, 0.0315, a), bevel=0.005)
            box((0.02, 0.026, w), L(-0.0215, 0.026, a), bevel=0.005)
        box((0.016, 0.075, 0.018), (0.0285, 0.043, 0.040), bevel=0.004, r=(0, 0, 0))    # index along the frame
        box((0.02, 0.03, 0.03), L(0.0285, -0.03, 0.03), bevel=0.006)
        box((0.016, 0.062, 0.02), (-0.0285, 0.022, 0.038), bevel=0.005, r=(8, 0, 0))     # thumb on the left side
        box((0.022, 0.034, 0.036), (-0.026, -0.03, 0.026), bevel=0.007)
        box((0.056, 0.05, 0.05), (0.008, -0.07, 0.016), bevel=0.012, r=(20, 0, 0))       # glove wrist
        forearm_from(g, s, Vector((0.008, -0.085, 0.013)), (0.04, -0.93, -0.36), sx)
    else:
        # Support hand: palm under the grip's heel, fingers over the right fingers' fronts, thumb along the left side.
        box((0.058, 0.05, 0.034), (-0.004, -0.028, -0.095), bevel=0.01, r=(0, 0, 0))
        box((0.05, 0.022, 0.024), (0.004, 0.04, -0.052), bevel=0.006, r=(0, 0, 0))
        box((0.05, 0.022, 0.024), (0.004, 0.044, -0.078), bevel=0.006, r=(0, 0, 0))
        box((0.022, 0.05, 0.024), (-0.03, 0.03, -0.065), bevel=0.006, r=(0, 0, 0))
        box((0.02, 0.06, 0.022), (-0.034, 0.0, -0.035), bevel=0.006, r=(0, 0, 0))
        box((0.054, 0.05, 0.05), (-0.022, -0.078, -0.098), bevel=0.012, r=(20, 0, 0))
        forearm_from(g, s, Vector((-0.022, -0.092, -0.1)), (-0.3, -0.88, -0.36), sx, watch=True)
    return g, s


def build_arms(hold="knife"):
    """hold 'knife': the fist closed round a grip along Y (origin = fist centre). hold 'pistol': the gloves built round the
    Notary in its own frame (origin = the pistol's grip centre; the right glove holds it, the left supports it)."""
    built = {}
    if hold == "pistol":
        for sx in (1, -1):
            g, s = hand_pistol(sx)
            go, so = finish(g, s)
            built["fparm_r" if sx > 0 else "fparm_l"] = (go, so)
        return built
    for sx in (1, -1):
        g, s = arm(sx)
        built[g.name] = finish(g, s)
    return built

def tint(ob, colour):
    attr = ob.data.color_attributes["Col"]
    k = [c / SUIT[0] for c in colour]
    for d in attr.data:
        c = d.color_srgb
        d.color_srgb = (min(1, c[0] * k[0]), min(1, c[1] * k[1]), min(1, c[2] * k[2]), c[3])


def import_weapon(name):
    """Imports Weapons/<name>.fbx (read-only), gives every mesh the house toon material and returns the new objects."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(WEAPONS, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    toon = hp.toon_material()
    glow = hp.glow_material()
    for o in new:
        if o.type == 'MESH':
            me = o.data
            if "Col" not in me.color_attributes and len(me.color_attributes):
                me.color_attributes[0].name = "Col"
            me.materials.clear()
            me.materials.append(toon)
            me.materials.append(glow)
            attr = me.color_attributes.get("Col")
            for p in me.polygons:
                p.material_index = 1 if attr is not None and attr.data[p.loop_indices[0]].color[3] < 0.5 else 0
    return new


def export_arm(go, so, path):
    """Glove mesh + its _suit child as one FBX (like round2_arms.export)."""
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


def main():
    out = os.path.join(co.OUT, SUB)
    os.makedirs(out, exist_ok=True)
    hp.reset_scene()
    knife_arms = build_arms("knife")
    pistol_arms = build_arms("pistol")
    if "export" in ARGS:
        for grp, suffix in ((knife_arms, ""), (pistol_arms, "_pistol")):
            for n, (go, so) in grp.items():
                export_arm(go, so, os.path.join(co.FBX_DIR, f"co_{n}{suffix}.fbx"))
        return
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    for grp in (knife_arms, pistol_arms):
        for n, (go, so) in grp.items():
            t = sum(len(p.vertices) - 2 for p in go.data.polygons) + sum(len(p.vertices) - 2 for p in so.data.polygons)
            print(f"[tris] {go.name}: {t}")
    if "norender" in ARGS:
        return
    mustard = (0.784, 0.588, 0.18)
    for grp in (knife_arms, pistol_arms):
        for n, (go, so) in grp.items():
            tint(so, mustard)
    co.setup(co.STUDIO, lines=True, line_px=1.2)
    g = co.studio_floor()
    g.name = "Ground"
    kr, kl = knife_arms["fparm_r"][0], knife_arms["fparm_l"][0]
    pr, pl = pistol_arms["fparm_r"][0], pistol_arms["fparm_l"][0]
    knife = import_weapon("severance")
    pistol = import_weapon("notary")
    knife_top = [o for o in knife if o.parent is None]
    pistol_top = [o for o in pistol if o.parent is None]

    def hide(objs, flag):
        for o in objs:
            o.hide_render = flag
            for c in o.children_recursive:
                c.hide_render = flag

    def put(objs, loc, yaw=0.0):
        for o in objs:
            r = o.rotation_euler
            o.location = loc
            o.rotation_euler = (r.x, r.y, math.radians(yaw))

    for o in pistol_top + knife_top:      # the imported weapons keep their 90 degree import turn
        o.rotation_euler = (math.radians(90), 0, 0)

    def only(objs):
        hide(knife + pistol + [kr, kl, pr, pl], True)
        hide(objs, False)

    hp.set_fog(60, 200, 0.2)

    def fp_cam(lens=14.5):
        cam = hp.camera("Cam_fp", (0.0, 0.5, 1.5), 0.5, yaw=0, pitch=0, lens=lens)   # 14.5 mm on the 36 mm sensor = 70 degrees VERTICAL, like Unity's fieldOfView
        cam.location = (0.0, 0.0, 1.5)
        cam.rotation_euler = (math.radians(90), 0, 0)
        return cam

    # First person. The camera sits at (0, 0, 1.5) looking along +Y; Unity camera-local (right, down, forward) = (x, -z, y).
    # Knife: the right fist low and to the right, the left hand out of frame.
    only(knife_top + [kr])
    g.hide_render = True
    put([kr], (0.2, 0.44, 1.5 - 0.27))
    put(knife_top, (0.2, 0.44, 1.5 - 0.27 - 0.012))
    co.render(fp_cam(), SUB, "arms_fp_knife")
    cam = fp_cam(24.0)
    cam.rotation_euler = (math.radians(70), 0, math.radians(-8))
    co.render(cam, SUB, "arms_fp_knife_close")
    # Pistol: the suggested FP_GRIP (0.12, -0.18, 0.30), yawed -9 degrees (muzzle turned in a touch), both hands.
    only(pistol_top + [pr, pl])
    g.hide_render = True
    gp = (0.12, 0.30, 1.5 - 0.18)
    for o in pistol_top + [pr, pl]:
        o.location = gp
        r = o.rotation_euler
        o.rotation_euler = (r.x, r.y, math.radians(9))
    co.render(fp_cam(), SUB, "arms_fp_pistol")
    cam = fp_cam(24.0)
    cam.rotation_euler = (math.radians(70), 0, math.radians(-8))
    co.render(cam, SUB, "arms_fp_pistol_close")

    # Three-quarter shots (from behind, right and above).
    g.hide_render = False
    for o in pistol_top + [pr, pl]:
        o.location = (0.0, 0.0, 0.25)
        r = o.rotation_euler
        o.rotation_euler = (r.x, r.y, 0.0)
    only(pistol_top + [pr, pl])
    cam = hp.camera("Cam_tq", (0.0, -0.1, 0.22), 0.85, yaw=40, pitch=20, lens=50)
    co.render(cam, SUB, "arms_three_quarter_pistol")
    only(knife_top + [kr, kl])
    put([kr], (0.0, 0.0, 0.25))
    put([kl], (0.3, 0.0, 0.25))
    put(knife_top, (0.0, 0.0, 0.25 - 0.012))
    cam = hp.camera("Cam_tq2", (0.15, -0.15, 0.25), 0.95, yaw=35, pitch=22, lens=50)
    co.render(cam, SUB, "arms_three_quarter")
    # Side view of the pistol hold, to check the gun sits in the hand.
    only(pistol_top + [pr, pl])
    cam = hp.camera("Cam_side", (0.0, 0.0, 0.25), 0.6, yaw=90, pitch=5, lens=50)
    co.render(cam, SUB, "arms_pistol_side")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "arms_company.blend"))


if __name__ == "__main__":
    main()
