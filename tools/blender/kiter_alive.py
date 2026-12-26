"""
The living Kiter, in the same style as kiter_carcass.py: a preview for approval, nothing is exported to Unity.

  blender -b -P tools/blender/kiter_alive.py -- [shot=herd] [shot=colours] [noao] [fast]

Renders go to docs/art/renders/carcass/ (kiter_alive.png, kiter_colours_1..3.png).
The animal stands at the origin, head toward -x, 2.4 m tall with its bladder; the wind blows toward +x.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
import kiter_carcass as kc  # noqa: E402
from kiter_carcass import V, ball, edge, fuse, leaf, take_bm, tree_of, tube  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOTS = [a[5:] for a in ARGS if a.startswith("shot=")] or ["herd", "colours"]
AO = "noao" not in ARGS
FAST = "fast" in ARGS
H = 1.06                                # height of the trunk's centre above the ground

TEAL = dict(hide="#4E8580", dark="#2F5A5E", belly="#EAD9B0", spot="#79AFA2", leg="#4B3A5C", hoof="#E0B65A", bead="#F6E7B8",
            sac="#E0A53F", sac_low="#F2C868", sac_top="#B9702C", vein="#FBE6A6", ribbon="#E2705A")
CORAL = dict(hide="#E08A66", dark="#B4553F", belly="#F6E6C6", spot="#F3B48E", leg="#3D4A6B", hoof="#F0D9A0", bead="#FFF3CF",
             sac="#9CCBA6", sac_low="#CFE6B8", sac_top="#5C9A8A", vein="#F3F7D6", ribbon="#F2C14E")
CHALK = dict(hide="#E9DEC6", dark="#A8432F", belly="#FBF4E2", spot="#C86A4C", leg="#2B2A33", hoof="#C9A24B", bead="#A8432F",
             sac="#D9573C", sac_low="#F08A5A", sac_top="#8E2F2C", vein="#F9D9A8", ribbon="#3F7F86")


def raw(name, bm, colour, smooth=True):
    """bmesh -> object with the toon look; colour(point, None) -> (r, g, b), worked out once per vertex."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = hp.mesh_object(name, bm)
    me = ob.data
    paint = [(*colour(v.co, None), 1.0) for v in me.vertices]
    attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    index = [0] * len(me.loops)
    me.loops.foreach_get("vertex_index", index)
    attr.data.foreach_set("color_srgb", [x for i in index for x in paint[i]])
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    me.materials.append(hp.toon_material())
    return ob


def curve(pts, radii, n=6):
    """Catmull-Rom through the points, so necks and legs bend instead of kinking."""
    P = [Vector(p) for p in pts]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out, rad = [], []
    for i in range(1, len(P) - 2):
        a, b, c, d = P[i - 1:i + 3]
        for k in range(n):
            t = k / n
            out.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
            rad.append(radii[i - 1] + (radii[i] - radii[i - 1]) * t)
    return out + [P[-2]], rad + [radii[-1]]


POSES = {  # neck points above the chest, head pitch, muzzle direction
    "look": dict(neck=[(-0.3, 0, H + 0.1), (-0.5, 0, H + 0.27), (-0.555, 0, H + 0.52), (-0.6, 0, H + 0.76), (-0.665, 0, H + 0.87)], head=14),
    "graze": dict(neck=[(-0.3, 0, H + 0.08), (-0.56, 0, H + 0.1), (-0.8, 0, H - 0.14), (-0.93, 0, H - 0.46), (-0.99, 0, H - 0.68)], head=66),
}
NECK_R = [0.165, 0.112, 0.08, 0.07, 0.074]


def trunk(pose):
    bm = bmesh.new()
    ball(bm, (0.0, 0, H + 0.02), (0.44, 0.2, 0.25))
    ball(bm, (-0.22, 0, H + 0.02), (0.24, 0.2, 0.27))
    ball(bm, (0.27, 0, H + 0.05), (0.21, 0.19, 0.23))
    ball(bm, (0.02, 0, H - 0.13), (0.34, 0.15, 0.14))
    tube(bm, *curve([(0.42, 0, H + 0.14), (0.53, 0, H + 0.2), (0.6, 0, H + 0.3)], [0.07, 0.05, 0.03], 4))
    tube(bm, *curve(pose["neck"], NECK_R, 6))
    for s in (-1, 1):
        ball(bm, (-0.29, s * 0.115, H - 0.1), (0.1, 0.075, 0.13))
        ball(bm, (0.3, s * 0.115, H - 0.08), (0.11, 0.075, 0.14))
    top, pitch = Vector(pose["neck"][-1]), math.radians(pose["head"])
    ahead = V(-math.cos(pitch), 0, -math.sin(pitch))
    ball(bm, top + ahead * 0.07, (0.15, 0.085, 0.092), rot=(0, -pose["head"], 0))
    ball(bm, top + ahead * 0.2, (0.082, 0.058, 0.058), rot=(0, -pose["head"], 0))
    return fuse("Trunk", bm, 0.0105 if FAST else 0.0085, 12), top, ahead


def hide(c, top, ahead):
    """The carcass's hide standing up: dark saddle and nape, sand belly, freckles, sand muzzle."""
    up = V(-ahead.z, 0, ahead.x) if ahead.x > 0 else V(ahead.z, 0, -ahead.x)

    def paint(p, _):
        q = p - V(0, 0, H)
        wobble = 0.05 * noise.noise(p * 4.0)
        col = hp.col(c["hide"])
        if p.x > -0.34:
            col = hp.mix(col, c["dark"], edge(q.z + wobble - 0.155, 0.007))
            col = hp.mix(col, c["belly"], edge(-0.115 + 0.03 * math.sin(p.x * 17.0) - q.z, 0.006))
        else:
            along = min(1.0, (-0.34 - p.x) / 0.1)
            col = hp.mix(col, c["dark"], edge(behind(p, top, ahead) + wobble * 0.4 - 0.012 - (1 - along) * 0.1, 0.006))
        spots = edge(noise.noise(p * 12.0 + V(3, 1, 7)) - 0.42, 0.03)
        col = hp.mix(col, c["spot"], spots * edge(q.z + 0.03, 0.01))
        return hp.mix(col, c["belly"], edge((p - top).dot(ahead) - 0.155, 0.005))
    return paint


def behind(p, top, ahead):
    """How far a point lies on the nape side of the neck's centre line (metres)."""
    best = min(NECK_LINE, key=lambda s: (s[0] - p).length_squared)
    side = V(best[1].z, 0, -best[1].x)
    if side.x < 0 and abs(side.x) > abs(side.z):
        side = -side
    if abs(side.z) >= abs(side.x) and side.z < 0:
        side = -side
    return (p - best[0]).dot(side)


NECK_LINE = []


def leg(name, c, s, front):
    x = -0.29 if front else 0.3
    bend = -0.1 if front else 0.13
    pts = [(x, s * 0.125, H - 0.1), (x + bend * 0.55, s * 0.17, H - 0.32), (x + bend, s * 0.2, 0.56),
           (x + bend * 0.45, s * 0.215, 0.3), (x + bend * (-0.1 if front else 0.25), s * 0.225, 0.085)]
    bm = bmesh.new()
    tube(bm, *curve(pts, [0.078, 0.05, 0.034, 0.024, 0.021], 5))
    ball(bm, pts[2], (0.042, 0.04, 0.048))
    ball(bm, pts[4], (0.028, 0.028, 0.03))
    toe = Vector(pts[4])
    tube(bm, [toe, toe + V(-0.02, 0, -0.078)], [0.027, 0.034])
    ob = fuse(name, bm, 0.0085 if FAST else 0.0068, 4)
    hip = Vector(pts[0])

    def paint(p, _):
        col = hp.mix(c["hide"], c["leg"], edge((hip - p).z - 0.12 + 0.02 * math.sin(p.x * 60), 0.008))
        return hp.mix(col, c["hoof"], edge(0.07 - p.z, 0.004))
    return raw(name, take_bm(ob), paint)


LOBES = 8
BAG, BAG_SIZE, BAG_LEAN = V(0.06, 0, H + 0.98), (0.48, 0.44), 9.0


def on_bag(a, phi, out=1.0):
    """A point on the gas bag: angle around it, angle down from its top."""
    z = math.cos(phi)
    low = (1 - z) / 2
    lobe = int(math.floor(a / math.tau * LOBES + 0.5)) % LOBES
    fold = abs(math.cos(a * LOBES / 2)) ** 0.6
    r = math.sin(phi) ** 0.9 * (1 - 0.3 * low ** 2.2) * (0.84 + (0.16 + 0.045 * math.sin(lobe * 2.4)) * fold) * out
    p = V(math.cos(a) * r * BAG_SIZE[0], math.sin(a) * r * BAG_SIZE[0], (z - 0.16 * low ** 6 + 0.05 * max(0.0, z) ** 8 * (0.3 - fold)) * BAG_SIZE[1])
    foot = V(0, 0, -BAG_SIZE[1] * 1.16)
    return BAG + foot + Matrix.Rotation(math.radians(BAG_LEAN), 3, 'Y') @ (p - foot)


def bladder(c):
    """A ribbed gas bag like a paper-lantern fruit: uneven lobes, pale veins in the folds, a dark calyx where the stalk holds it."""
    bm = bmesh.new()
    n, m = LOBES * 16, 54
    rows = [[bm.verts.new(on_bag(i / n * math.tau, math.pi * k / m)) for i in range(n)] for k in range(1, m)]
    where = {}
    for k in range(1, m):
        for i in range(n):
            where[rows[k - 1][i]] = (i / n * math.tau, math.cos(math.pi * k / m))
    cap, foot = bm.verts.new(on_bag(0.0, 0.0)), bm.verts.new(on_bag(0.0, math.pi))
    where[cap], where[foot] = (0.0, 1.0), (0.0, -1.0)
    bm.verts.index_update()
    table = [None] * len(bm.verts)
    for v, w in where.items():
        table[v.index] = (v.co.copy(), w)
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((cap, rows[0][i], rows[0][j]))
        bm.faces.new((foot, rows[-1][j], rows[-1][i]))
    look_up = {tuple(round(x, 5) for x in co): w for co, w in table}

    def paint(p, _):
        a, z = look_up[tuple(round(x, 5) for x in p)]
        rib = abs(math.cos(a * LOBES / 2))
        col = hp.mix(c["sac"], c["sac_low"], edge(0.12 - z + 0.34 * (rib - 0.5), 0.03))
        col = hp.mix(col, c["sac_top"], edge(z - 0.8 + 0.12 * rib, 0.02))
        side_vein = abs(((z * 5.5 + 0.9 * (1 - rib) + 100) % 1) - 0.5) < 0.05 and rib < 0.86 and -0.55 < z < 0.7
        col = hp.mix(col, c["vein"], max(edge(0.15 - rib, 0.05) * edge(0.86 - z, 0.03), 0.5 if side_vein else 0.0))
        return hp.mix(col, c["leg"], edge(-0.8 - z + 0.17 * (1 - rib), 0.02))
    return raw("Bladder", bm, paint)


def ribbon(name, c, start, length, phase, droop):
    """A streamer that trails downwind: hunters can read the wind from it."""
    bm = bmesh.new()
    n = 40
    prev = None
    for i in range(n + 1):
        t = i / n
        w = 0.021 * (1 - 0.75 * t) + 0.003
        x = length * t
        mid = start + V(x, 0.07 * math.sin(t * 7 + phase) * t, -droop * t + 0.055 * math.sin(t * 9 + phase) * (0.3 + t))
        tilt = 0.5 * math.sin(t * 8 + phase)
        o = V(0, math.sin(tilt), math.cos(tilt)) * w
        row = (bm.verts.new(mid + o), bm.verts.new(mid - o))
        if prev:
            bm.faces.new((prev[0], prev[1], row[1], row[0]))
        prev = row
    ob = hp.mesh_object(name, bm)
    mod = ob.modifiers.new("Solid", 'SOLIDIFY')
    mod.thickness, mod.offset = 0.006, 0.0
    hp.apply_modifiers(ob)
    return raw(name, take_bm(ob), lambda p, _: hp.col(c["ribbon"]))


def kiter(c, pose_name="look", detail=True):
    """One animal as one object."""
    pose = POSES[pose_name]
    line, _ = curve(pose["neck"], NECK_R, 10)
    NECK_LINE[:] = [(line[i], (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()) for i in range(len(line))]
    ob, top, ahead = trunk(pose)
    tree = tree_of(ob)
    objs = [raw("Trunk", take_bm(ob), hide(c, top, ahead))]
    objs += [leg(f"Leg{s}{f}", c, s, f) for s in (-1, 1) for f in (True, False)]
    soft = list(objs)
    up = V(0, 1, 0).cross(ahead).normalized()
    if up.z < 0 and pose_name == "look":
        up = -up
    if pose_name == "graze":
        up = V(-abs(up.x), 0, abs(up.z)) if up.x > 0 else up
    for s in (-1, 1):
        out = V(0, s, 0)
        eye = tree.ray_cast(top + ahead * 0.085 + up * 0.022 + out * 0.4, -out)[0] or top + ahead * 0.085 + out * 0.08
        bm = bmesh.new()
        m = Matrix((ahead, up, out)).transposed().to_4x4()
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0, matrix=Matrix.Translation(eye - out * 0.006) @ m @ Matrix.Diagonal((0.034, 0.028, 0.02, 1)))
        objs.append(raw("Eye", bm, lambda p, _: hp.col("#1E1626")))
        bm = bmesh.new()
        ball(bm, eye + out * 0.0135 + up * 0.011 + ahead * 0.008, (0.0065, 0.0065, 0.0065), sub=2)
        objs.append(raw("Glint", bm, lambda p, _: hp.col("#FFFDF2")))
        bm = bmesh.new()
        tube(bm, [eye + ahead * k + up * (0.027 - 9 * k * k) + out * 0.003 for k in (-0.032, -0.016, 0.0, 0.016, 0.032)], [0.0055] * 5)
        objs.append(raw("Lid", bm, lambda p, _: hp.col(c["dark"])))
        objs.append(leaf("Ear", top - ahead * 0.045 + up * 0.055 + out * 0.055, -ahead * 0.75 + up * 0.75 + out * 0.42, out * 0.9 + ahead * 0.5,
                         0.2, 0.042, c["leg"], 0.02))
        # The seam you cut along: a natural line of pale beads on each flank.
        if detail:
            n = 17
            for i in range(n):
                x = -kc.SEAM_X + 2 * kc.SEAM_X * i / (n - 1)
                z = H + kc.seam_y(x) + 0.05
                a = tree.ray_cast(V(x - 0.01, s, z), V(0, -s, 0))[0]
                b = tree.ray_cast(V(x + 0.01, s, z), V(0, -s, 0))[0]
                if a is None or b is None:
                    continue
                d = b - a
                bm = bmesh.new()
                r = (0.0185, 0.007, 0.0185) if i in (0, n - 1) else (0.0145, 0.0055, 0.0075)
                ball(bm, (a + b) / 2 + out * 0.002, r, rot=(0, 0, math.degrees(math.atan2(d.y, d.x))), sub=2)
                objs.append(raw("Bead", bm, lambda p, _: hp.col(c["bead"])))
    objs.append(bladder(c))
    foot = on_bag(0.0, math.pi)
    bm = bmesh.new()
    tube(bm, *curve([(0.02, 0, H + 0.2), (0.035, 0, H + 0.32), foot + V(0, 0, 0.03)], [0.085, 0.04, 0.05], 6))
    objs.append(raw("Stalk", bm, lambda p, _: hp.col(c["leg"])))
    for x, y, angle in ((-0.26, 0.06, 157.5), (-0.26, -0.06, 202.5), (0.29, 0.06, 22.5), (0.29, -0.06, 337.5)):
        a = V(x, y, H + 0.2)                      # a cord from the back into a fold of the bag, up along the fold
        b = on_bag(math.radians(angle), math.radians(124), 0.985)
        bm = bmesh.new()
        tube(bm, *curve([a, a.lerp(b, 0.55) + V(0, 0, -0.03), b], [0.018, 0.0085, 0.01], 7))
        objs.append(raw("Cord", bm, lambda p, _: hp.col(c["leg"])))
    objs.append(ribbon("RibbonA", c, foot + V(0.03, 0.02, 0.03), 0.95, 0.4, 0.3))
    objs.append(ribbon("RibbonB", c, foot + V(0.03, -0.03, 0.01), 0.72, 2.3, 0.36))
    if AO:
        for o in soft:
            hp.bake_ao(o, 0.3, 0.4)
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = "Kiter_" + pose_name
    return objs[0]


def place(ob, x, y, turn, scale=1.0):
    twin = hp.link(bpy.data.objects.new(ob.name + "_twin", ob.data))
    twin.matrix_world = Matrix.Translation(V(x, y, height(x, y))) @ Matrix.Rotation(math.radians(turn), 4, 'Z') @ Matrix.Scale(scale, 4)
    return twin


# ---------------------------------------------------------------------------------------------------------------
# The Flats: a wind-combed grass sea with stone fins
# ---------------------------------------------------------------------------------------------------------------

STRAW, SAGE, DEEP_SAGE, TIP = "#E2D594", "#B9C184", "#93A772", "#F6ECBC"


def height(x, y):
    d = math.hypot(x, y)
    return noise.noise(V(x * 0.045, y * 0.06, 4.2)) * 2.4 * min(1.0, max(0.0, (d - 6) / 30))


def grassland():
    bm = bmesh.new()
    n = 200 if FAST else 300
    size = 190.0
    rows = []
    for i in range(n + 1):
        y = -9 + (i / n) ** 2.2 * size
        rows.append([bm.verts.new((x, y, height(x, y))) for x in [((k / n) * 2 - 1) * (11 + (y + 9) * 1.35) + (y + 9) * 0.55 for k in range(n + 1)]])
    for i in range(n):
        for k in range(n):
            bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))

    def paint(p, _):
        comb = noise.noise(V(p.x * 0.11, p.y * 0.42, 1.3)) + 0.35 * noise.noise(V(p.x * 0.5, p.y * 1.6, 8.0))
        col = hp.mix(SAGE, STRAW, edge(comb - 0.08, 0.06))
        return hp.mix(col, DEEP_SAGE, edge(-0.26 - comb, 0.06))
    return raw("Ground", bm, paint)


def grass(count, seed, cam):
    """Tufts that lean with the wind, denser near the camera."""
    rng = random.Random(seed)
    kinds = []
    for k in range(5):
        bm = bmesh.new()
        for b in range(9):
            a, r = rng.uniform(0, math.tau), rng.uniform(0, 0.09)
            base = V(math.cos(a) * r, math.sin(a) * r, -0.03)
            tall, lean, w = rng.uniform(0.16, 0.36), rng.uniform(0.1, 0.26), rng.uniform(0.007, 0.012)
            turn = rng.uniform(-0.7, 0.7)
            side = V(-math.sin(turn), math.cos(turn), 0) * 0.35 + V(0.5, 0, 0)
            prev = None
            for s in range(5):
                t = s / 4
                mid = base + V(lean * t * t * math.cos(turn), lean * t * t * math.sin(turn), tall * (t - 0.18 * t * t))
                o = side.normalized() * w * (1 - t) ** 0.8
                row = (bm.verts.new(mid - o), bm.verts.new(mid + o))
                if prev:
                    bm.faces.new((prev[0], prev[1], row[1], row[0]))
                prev = row
        base_c = (DEEP_SAGE, SAGE, SAGE, STRAW, DEEP_SAGE)[k]
        ob = raw(f"Tuft{k}", bm, lambda p, _, c=base_c: hp.mix(c, TIP, max(0.0, min(1.0, (p.z - 0.1) / 0.2))), smooth=False)
        ob.hide_render = True
        kinds.append(ob)
    made = []
    for _ in range(count):
        d = 1.2 + rng.random() ** 1.7 * 30
        a = math.radians(rng.uniform(-42, 42)) + math.atan2(0 - cam.x, 0 - cam.y)
        x, y = cam.x + math.sin(a) * d, cam.y + math.cos(a) * d
        comb = noise.noise(V(x * 0.11, y * 0.42, 1.3))
        if comb < -0.35 and rng.random() < 0.6:
            continue
        ob = hp.link(bpy.data.objects.new("Tuft", kinds[rng.randrange(5)].data))
        k = rng.uniform(0.75, 1.35)
        ob.matrix_world = Matrix.Translation(V(x, y, height(x, y))) @ Matrix.Rotation(rng.uniform(-0.35, 0.35), 4, 'Z') @ Matrix.Scale(k, 4)
        made.append(ob)
    return made


def fin(name, x, y, tall, wide, turn, seed, lean=0.16):
    """A standing blade of banded stone, worn thin by the wind."""
    bm = bmesh.new()
    n, m = 150, 24
    off = V(seed * 3.7, seed * 1.9, 0)

    def outline(t):
        half = wide / 2 * (1 - t ** 3.2) ** 0.55 * (1 - 0.25 * t)
        half *= 1 + 0.1 * noise.noise(V(t * 5, seed, 0)) + (0.035 if int(t * 16 + seed) % 2 else 0.0)
        return half, lean * tall * t * t
    front, back = [], []
    for i in range(n + 1):
        t = i / n
        half, shift = outline(t)
        thick = tall * 0.05 * (1 - 0.6 * t)
        f, b = [], []
        for k in range(m + 1):
            u = k / m * 2 - 1
            bulge = thick * max(0.0, 1 - abs(u) ** 2.6) ** 0.5
            z = tall * t - 0.5
            wear = 1 + 0.35 * noise.noise(V(u * 2.2, t * 9, seed) + off)
            f.append(bm.verts.new((u * half + shift, -bulge * wear - 0.02, z)))
            b.append(bm.verts.new((u * half + shift, bulge * wear + 0.02, z)))
        front.append(f)
        back.append(b)
    for rows, flip in ((front, False), (back, True)):
        for i in range(n):
            for k in range(m):
                q = (rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k])
                bm.faces.new(tuple(reversed(q)) if flip else q)
    for i in range(n):
        bm.faces.new((front[i][0], front[i + 1][0], back[i + 1][0], back[i][0]))
        bm.faces.new((front[i][m], back[i][m], back[i + 1][m], front[i + 1][m]))
    bands = ["#F0D9B6", "#DDA98C", "#B98FA0", "#F0D9B6", "#8D86A8", "#E7C39C", "#C98F7F"]

    def paint(p, _):
        t = p.z / tall + 0.018 * noise.noise(V(p.x * 0.35, 0, seed)) + 0.02 * p.x / wide
        k = t * 11 + seed
        i = int(math.floor(k))
        return hp.mix(bands[i % 7], bands[(i + 1) % 7], edge(k - i - 0.95, 0.03))
    ob = raw(name, bm, paint)
    ob.matrix_world = Matrix.Translation(V(x, y, height(x, y))) @ Matrix.Rotation(math.radians(turn), 4, 'Z')
    return ob


def disc(name, centre, radius, toward, colour, shade, light):
    """A pale giant planet low in the sky, half lost in the haze."""
    n = (toward - centre).normalized()
    side = V(0, 0, 1).cross(n).normalized()
    up = n.cross(side)
    bm = bmesh.new()
    rings, seg = 40, 120
    grid = [[bm.verts.new(centre + (side * math.cos(a / seg * math.tau) + up * math.sin(a / seg * math.tau)) * radius * r / rings) for a in range(seg)]
            for r in range(1, rings + 1)]
    mid = bm.verts.new(centre)
    for a in range(seg):
        bm.faces.new((mid, grid[0][a], grid[0][(a + 1) % seg]))
    for r in range(rings - 1):
        for a in range(seg):
            b = (a + 1) % seg
            bm.faces.new((grid[r][a], grid[r + 1][a], grid[r + 1][b], grid[r][b]))

    def paint(p, _):
        q = (p - centre) / radius
        x, y = q.dot(side), q.dot(up)
        lit = math.hypot(x - light[0], y - light[1])
        band = 0.5 + 0.5 * math.sin((y + 0.18 * x) * 17 + 2.2 * noise.noise(V(x * 1.5, y * 6, 2)))
        col = hp.mix(colour, shade, 0.35 * edge(band - 0.62, 0.05))
        return hp.mix(col, SKY_LOW, edge(lit - 0.98, 0.05))
    ob = raw(name, bm, paint)
    me = ob.data
    me.materials.clear()
    m = bpy.data.materials.new("Flat")
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    nodes.clear()
    a = nodes.new("ShaderNodeAttribute")
    a.attribute_name = "Col"
    e = nodes.new("ShaderNodeEmission")
    o = nodes.new("ShaderNodeOutputMaterial")
    links.new(a.outputs["Color"], e.inputs["Color"])
    links.new(e.outputs[0], o.inputs["Surface"])
    me.materials.append(m)
    ob.visible_shadow = False
    return ob


SKY_LOW, SKY_TOP = "#F4E2B8", "#8FC0BC"


def look(noink):
    hp.setup_look(lines=True, line_px=1.7)
    for ls in bpy.data.linestyles:
        ls.color = (0.09, 0.06, 0.12)
    sc = bpy.context.scene
    bucket = bpy.data.collections.new("NoInk")
    sc.collection.children.link(bucket)
    for o in noink:
        for col in list(o.users_collection):
            col.objects.unlink(o)
        bucket.objects.link(o)
    ls = sc.view_layers[0].freestyle_settings.linesets[0]
    ls.select_by_collection = True
    ls.collection = bucket
    ls.collection_negation = 'EXCLUSIVE'
    ls.select_crease = False
    hp.set_mood(light=(1.0, 0.95, 0.84), shadow=(0.62, 0.56, 0.7), haze=SKY_LOW, sky_top=SKY_TOP, fog=(16, 130, 0.82),
                sun_colour=(1.0, 0.95, 0.85), sun_energy=3.6, sun_elevation=38.0, sun_azimuth=318.0, world=0.9)
    return sc


def shoot(eye, target, lens, size, name):
    data = bpy.data.cameras.new("Cam")
    data.lens, data.clip_end = lens, 2000
    cam = hp.link(bpy.data.objects.new("Cam", data))
    cam.location = eye
    cam.rotation_euler = (target - eye).to_track_quat('-Z', 'Y').to_euler()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = size
    if FAST:
        sc.render.resolution_percentage = 60
    hp.render(cam, os.path.join(kc.OUT, name))


def herd():
    hp.reset_scene()
    eye, target = V(-3.0, -4.7, 1.5), V(0.45, 0, 1.2)
    a = kiter(TEAL, "look")
    b = kiter(TEAL, "graze", detail=False)
    ahead = (V(target.x, target.y, 0) - V(eye.x, eye.y, 0)).normalized()
    right = V(ahead.y, -ahead.x, 0)

    def spot(forward, sideways):
        p = V(eye.x, eye.y, 0) + ahead * forward + right * sideways
        return p.x, p.y
    place(a, *spot(24, -9.5), 200)
    place(a, *spot(37, 7.5), 15, 1.05)
    place(b, *spot(31, -3.0), 170)
    place(b, *spot(52, 17), 0)
    x, y = spot(13.5, 4.4)
    b.matrix_world = Matrix.Translation(V(x, y, height(x, y))) @ Matrix.Rotation(math.radians(-14), 4, 'Z')
    land = grassland()
    tufts = grass(500 if FAST else 2600, 5, eye)
    fins = [fin("FinA", *spot(78, -30), 26, 10, -40, 1), fin("FinB", *spot(120, -38), 38, 15, -34, 2), fin("FinC", *spot(100, 27), 22, 9, -30, 3),
            fin("FinD", *spot(135, 58), 34, 14, -36, 4), fin("FinE", *spot(150, 6), 25, 11, -32, 5)]
    planet = disc("Planet", eye + ahead * 420 + right * 95 + V(0, 0, 108), 78, eye, "#F1DDBB", "#D9BFA6", (-0.45, 0.4))
    look([land, planet] + tufts)
    shoot(eye, target, 40, (1600, 900), "kiter_alive.png")


def colours():
    for i, c in enumerate((TEAL, CORAL, CHALK)):
        hp.reset_scene()
        eye, target = V(-3.3, -5.4, 1.75), V(0.0, 0, 1.24)
        kiter(c, "look")
        land = grassland()
        look([land] + grass(300 if FAST else 900, 9, eye))
        shoot(eye, target, 72, (900, 1000), f"kiter_colours_{i + 1}.png")


if __name__ == "__main__":
    os.makedirs(kc.OUT, exist_ok=True)
    for shot in SHOTS:
        {"herd": herd, "colours": colours}[shot]()
        print("SHOT", shot, "done")
