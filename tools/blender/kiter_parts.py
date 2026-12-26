"""
The Kiter and the Bull Kiter for the game: the approved "teal and gold" animal (kiter_alive.py) cut into one mesh per joint.

  blender -b -P tools/blender/kiter_parts.py -- [export] [render] [only=kiter|bullkiter]

'export' writes one FBX per part to Assets/_Project/Art/Models/Creatures/. 'render' puts the parts together the way the game's rig
does (Creatures/CreatureModels.Kiter.cs: same joints, same two-bone legs) and saves docs/art/renders/carcass/<kind>_parts_*.png.

Everything is modelled like kiter_alive.py: head toward -x, H = the middle of the trunk. Each part is written with its joint at the
origin, facing the game's forward (Blender +y becomes Unity +z). A leg bone runs up from its joint (+z), its knee bulges toward -y.
If a number in JOINTS or LEG changes here, change it in CreatureModels.Kiter.cs too.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
import kiter_alive as ka  # noqa: E402
import kiter_carcass as kc  # noqa: E402
from kiter_carcass import V, ball, fuse, tree_of, tube  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX = os.path.abspath(os.path.join(HERE, "..", "..", "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Creatures"))
H = ka.H
FACE = Matrix.Rotation(math.radians(-90), 4, 'Z')      # head from -x to +y

LEG = dict(upper=0.49, lower=0.505, ankle=0.075, hip=(0.125, 0.29, -0.1), foot=(0.22, 0.33))
JOINTS = dict(neck=V(-0.40, 0, H + 0.185), mid=V(-0.545, 0, H + 0.46), head=V(-0.652, 0, H + 0.85))

TEAL = dict(ka.TEAL)
BULL = dict(ka.TEAL, hide="#3A6E72", dark="#1E444E", belly="#E6C27C", spot="#D8A23C", leg="#33254A", hoof="#F2BE45", bead="#FFE9A8",
            sac="#E39A2C", sac_low="#F5BC4C", sac_top="#A95F22", crest="#EDB03A")

KINDS = {
    "kiter": dict(c=TEAL, wide=1.0, thick=1.0, neck=1.0, bags=[(0.0, 0.0, 1.0)], crest=False),
    # The old bull: broad, heavy in the shoulders, thick legs, two smaller bags leaning apart, a golden crest.
    "bullkiter": dict(c=BULL, wide=1.36, thick=2.0, neck=1.5, bags=[(-0.3, -13.0, 0.72), (0.3, 13.0, 0.72)], crest=True),
}


# ---------------------------------------------------------------------------------------------------------------
# Clean painted edges on few triangles: the mesh is split along every colour border
# ---------------------------------------------------------------------------------------------------------------

def reduce(ob, tris):
    me = ob.data
    now = sum(len(p.vertices) - 2 for p in me.polygons)
    if now > tris:
        m = ob.modifiers.new("Less", 'DECIMATE')
        m.ratio = tris / now
        hp.apply_modifiers(ob)
    return ob


def split_along(bm, f):
    """The same surface with its triangles cut where f changes sign, so that none lies on both sides."""
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.verts.index_update()
    at = [v.co.copy() for v in bm.verts]
    tris = [tuple(v.index for v in face.verts) for face in bm.faces]
    val = [f(p) for p in at]
    val = [x if x != 0.0 else 1e-9 for x in val]

    def border(a, b):
        lo, hi = 0.0, 1.0
        for _ in range(12):
            mid = (lo + hi) / 2
            if (f(at[a].lerp(at[b], mid)) > 0) == (val[a] > 0):
                lo = mid
            else:
                hi = mid
        return (lo + hi) / 2

    def crosses(a, b):
        return val[a] * val[b] < 0
    edges = sorted({(min(a, b), max(a, b)) for t in tris for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0]))})
    for a, b in edges:                              # a border right by a corner moves the corner instead of leaving a sliver
        if crosses(a, b):
            t = border(a, b)
            if t < 0.12 or t > 0.88:
                k = a if t < 0.12 else b
                at[k] = at[a].lerp(at[b], t)
                val[k] = 0.0
    new = {}
    for a, b in edges:
        if crosses(a, b):
            new[(a, b)] = len(at)
            at.append(at[a].lerp(at[b], border(a, b)))
    out = []
    for t in tris:
        ring = []
        for k in range(3):
            a, b = t[k], t[(k + 1) % 3]
            ring.append(a)
            n = new.get((min(a, b), max(a, b)))
            if n is not None:
                ring.append(n)
        if len(ring) == 3:
            out.append(t)
        elif len(ring) == 4:                        # one cut, from a corner on the border to the far edge
            k = next(i for i, v in enumerate(ring) if v >= len(val))
            r = ring[k:] + ring[:k]
            out += [(r[0], r[1], r[2]), (r[0], r[2], r[3])]
        else:                                       # the corner cut off, and the rest
            k = next(i for i in range(5) if ring[i - 1] >= len(val) and ring[(i + 1) % 5] >= len(val) and ring[i] < len(val))
            r = ring[k:] + ring[:k]
            out += [(r[4], r[0], r[1]), (r[4], r[1], r[2]), (r[4], r[2], r[3])]
    bm.clear()
    verts = [bm.verts.new(p) for p in at]
    for t in out:
        if len(set(t)) == 3:
            try:
                bm.faces.new([verts[i] for i in t])
            except ValueError:
                pass


def paint(name, bm, base, layers, glow=1.0, shade=True):
    """bmesh -> object: 'layers' = [(f, colour)] painted over each other where f(point) > 0, borders sharp."""
    for f, _ in layers:
        if getattr(f, "small", False):             # round spots need finer triangles than the body has
            for reach, least in ((-6.0, 0.024), (-0.9, 0.014)):
                near = [e for e in bm.edges if max(f(e.verts[0].co), f(e.verts[1].co), f((e.verts[0].co + e.verts[1].co) / 2)) > reach and e.calc_length() > least]
                bmesh.ops.subdivide_edges(bm, edges=near, cuts=1, use_grid_fill=False)
                bmesh.ops.triangulate(bm, faces=bm.faces)
        split_along(bm, f)
    bmesh.ops.dissolve_degenerate(bm, dist=0.0004, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = hp.mesh_object(name, bm)
    me = ob.data
    attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for p in me.polygons:
        p.use_smooth = True
        c = hp.col(base)
        mid = p.center
        for f, colour in layers:
            if f(mid) > 0:
                c = hp.col(colour)
        for li in p.loop_indices:
            n = me.vertices[me.loops[li].vertex_index].normal
            k = 1.0 - 0.16 * max(0.0, -n.z) ** 1.5 if shade else 1.0      # the undersides sink a little
            attr.data[li].color_srgb = (c[0] * k, c[1] * k, c[2] * k, glow)
    me.materials.append(hp.toon_material())
    return ob


def take(ob):
    return kc.take_bm(ob)


# ---------------------------------------------------------------------------------------------------------------
# The parts, all standing together
# ---------------------------------------------------------------------------------------------------------------

# Pale freckles: middle (x, height above H) and half size, a different set on each flank.
SPOTS_R = [(-0.27, 0.12, 0.03, 0.045), (-0.13, 0.05, 0.026, 0.026), (0.0, 0.115, 0.034, 0.024), (0.09, 0.045, 0.028, 0.03), (0.2, 0.12, 0.028, 0.028),
           (0.31, 0.05, 0.026, 0.044), (0.47, 0.17, 0.024, 0.02), (-0.36, 0.0, 0.02, 0.024), (-0.49, 0.3, 0.02, 0.034), (-0.585, 0.62, 0.018, 0.028)]
SPOTS_L = [(-0.24, 0.05, 0.032, 0.032), (-0.1, 0.12, 0.03, 0.024), (0.03, 0.04, 0.024, 0.034), (0.14, 0.11, 0.034, 0.028), (0.27, 0.03, 0.024, 0.024),
           (0.34, 0.13, 0.026, 0.036), (0.5, 0.2, 0.022, 0.02), (-0.33, 0.13, 0.024, 0.036), (-0.505, 0.33, 0.022, 0.03), (-0.6, 0.66, 0.018, 0.024)]
NECK_PTS = [Vector(p) for p in ka.POSES["look"]["neck"]]


def neck_line(kind):
    line, rad = ka.curve(NECK_PTS, [r * (1 + (kind["neck"] - 1) * (1 - i / 6)) for i, r in enumerate(ka.NECK_R)], 10)
    return [Vector(p) for p in line], rad


def cut_line(line, rad, a, b):
    """The stretch of the neck between two joints (nearest points)."""
    i = min(range(len(line)), key=lambda k: (line[k] - a).length)
    j = min(range(len(line)), key=lambda k: (line[k] - b).length)
    return line[i:j + 1], rad[i:j + 1]


def chain(bm, pts, radii):
    for i in range(len(pts) - 1):
        tube(bm, [pts[i], pts[i + 1]], [radii[i], radii[i + 1]])


def hide_layers(c, top, ahead, line):
    ka.NECK_LINE[:] = [(line[i], (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()) for i in range(len(line))]

    def wobble(p):
        return 0.05 * noise.noise(p * 4.0)

    def saddle(p):
        return min(p.x + 0.43, p.z - H + wobble(p) - 0.155)

    def nape(p):
        along = max(0.0, min(1.0, (-0.34 - p.x) / 0.1))
        return min(-0.3 - p.x, ka.behind(p, top, ahead) + wobble(p) * 0.4 - 0.012 - (1 - along) * 0.1)

    def belly(p):
        return min(p.x + 0.34, -0.115 + 0.03 * math.sin(p.x * 17.0) - (p.z - H))

    def spots(p):
        return max(1.0 - ((p.x - x) / rx) ** 2 - ((p.z - H - z) / rz) ** 2 for x, z, rx, rz in (SPOTS_L if p.y > 0 else SPOTS_R))
    spots.small = True

    def muzzle(p):
        return (p - top).dot(ahead) - 0.155
    return dict(saddle=(saddle, c["dark"]), nape=(nape, c["dark"]), belly=(belly, c["belly"]), spots=(spots, c["spot"]), muzzle=(muzzle, c["belly"]))


def seam_beads(tree, c):
    """The pale beads along each flank, where the knife goes: low domes, one mesh."""
    bm = bmesh.new()
    n = 17
    for s in (-1, 1):
        out = V(0, s, 0)
        for i in range(n):
            x = -kc.SEAM_X + 2 * kc.SEAM_X * i / (n - 1)
            z = H + kc.seam_y(x) + 0.05
            a, na, _, _ = tree.ray_cast(V(x, s, z), V(0, -s, 0))
            if a is None:
                continue
            na = na if na.dot(out) > 0 else -na
            along = (V(1, 0, 0) - na * na.x).normalized()
            up = na.cross(along)
            w, h = (0.021, 0.021) if i in (0, n - 1) else (0.0165, 0.0095)
            ring = [bm.verts.new(a + (along * math.cos(k / 8 * math.tau) * w + up * math.sin(k / 8 * math.tau) * h) - na * 0.004) for k in range(8)]
            mid = [bm.verts.new(a + (along * math.cos(k / 8 * math.tau) * w + up * math.sin(k / 8 * math.tau) * h) * 0.66 + na * 0.0055) for k in range(8)]
            top = bm.verts.new(a + na * 0.008)
            for k in range(8):
                j = (k + 1) % 8
                bm.faces.new((ring[k], ring[j], mid[j], mid[k]))
                bm.faces.new((mid[k], mid[j], top))
    return paint("beads", bm, c["bead"], [], shade=False)


def bag_mesh(c, glow):
    """The gas bag of kiter_alive.py around its own middle, on few triangles."""
    lean = Matrix.Rotation(math.radians(-ka.BAG_LEAN), 3, 'Y')
    foot = V(0, 0, -ka.BAG_SIZE[1] * 1.16)
    bm = bmesh.new()
    n, m = ka.LOBES * 6, 14

    def at(i, k):
        return bm.verts.new(ka.on_bag(i / n * math.tau, math.pi * k / m) - ka.BAG)
    rows = [[at(i, k) for i in range(n)] for k in range(1, m)]
    cap, low = at(0, 0), at(0, m)
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((cap, rows[0][i], rows[0][j]))
        bm.faces.new((low, rows[-1][j], rows[-1][i]))

    def where(p):
        q = lean @ (p - foot) + foot
        a = math.atan2(q.y, q.x)
        return abs(math.cos(a * ka.LOBES / 2)), max(-1.0, min(1.0, q.z / ka.BAG_SIZE[1]))

    def low_part(p):
        rib, z = where(p)
        return 0.12 - z + 0.34 * (rib - 0.5)

    def top_part(p):
        rib, z = where(p)
        return z - 0.78 + 0.12 * rib

    def vein(p):
        rib, z = where(p)
        return min(0.17 - rib, 0.84 - z)

    def calyx(p):
        rib, z = where(p)
        return -0.72 - z + 0.2 * (1 - rib)
    return paint("bag", bm, c["sac"], [(low_part, c["sac_low"]), (top_part, c["sac_top"]), (vein, c["vein"]), (calyx, c["leg"])], glow, shade=False)


BAG_FOOT = ka.on_bag(0.0, math.pi) - ka.BAG


def bag_place(kind, i):
    """Where a bag's middle is, how far it leans sideways and its size."""
    y, lean, size = kind["bags"][i]
    if len(kind["bags"]) == 1:
        return Matrix.Translation(ka.BAG)
    root = V(0.05, y * 0.6, H + 0.36)              # its foot
    return Matrix.Translation(root) @ Matrix.Rotation(math.radians(-lean), 4, 'X') @ Matrix.Scale(size, 4) @ Matrix.Translation(-BAG_FOOT)


def stalk_mesh(kind, c):
    bm = bmesh.new()

    def pipe(pts, radii, sides=7):
        prev = None
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            u = d.cross(V(0, 1, 0.01)).normalized()
            w = d.cross(u)
            ring = [bm.verts.new(p + (u * math.cos(k / sides * math.tau) + w * math.sin(k / sides * math.tau)) * radii[i]) for k in range(sides)]
            if prev:
                for k in range(sides):
                    j = (k + 1) % sides
                    bm.faces.new((prev[k], prev[j], ring[j], ring[k]))
            prev = ring
    for i in range(len(kind["bags"])):
        place = bag_place(kind, i)
        size = kind["bags"][i][2]
        y = kind["bags"][i][0]
        foot = place @ BAG_FOOT
        up = (place.to_3x3() @ V(0, 0, 1)).normalized()
        pts, rad = ka.curve([V(0.02, y * 0.35, H + 0.17), V(0.035, y * 0.5, H + 0.29), foot + up * 0.05], [0.085, 0.045, 0.055], 4)
        pipe([Vector(p) for p in pts], rad, 9)
        cords = ((-0.26, 0.06, 157.5), (-0.26, -0.06, 202.5), (0.29, 0.06, 22.5), (0.29, -0.06, 337.5))
        for x, cy, angle in cords:
            if len(kind["bags"]) > 1 and cy * y < 0:
                continue
            a = V(x, cy * kind["wide"], H + 0.17)
            b = place @ (ka.on_bag(math.radians(angle), math.radians(122), 0.97) - ka.BAG)
            pts, rad = ka.curve([a, a.lerp(b, 0.55) + V(0, 0, -0.03), b], [0.018, 0.0095, 0.011], 3)
            pipe([Vector(p) for p in pts], rad, 5)
    return paint("stalk", bm, c["leg"], [])


def ribbon_mesh(c):
    """Two streamers, trailing toward +x from the origin."""
    bm = bmesh.new()
    for start, length, phase, droop in ((V(0.0, 0.02, 0.0), 0.95, 0.4, 0.3), (V(0.0, -0.03, -0.02), 0.72, 2.3, 0.36)):
        n = 16
        prev = None
        for i in range(n + 1):
            t = i / n
            w = 0.023 * (1 - 0.75 * t) + 0.003
            mid = start + V(length * t, 0.07 * math.sin(t * 7 + phase) * t, -droop * t + 0.055 * math.sin(t * 9 + phase) * (0.3 + t) - 0.055 * math.sin(phase) * 0.3)
            tilt = 0.5 * math.sin(t * 8 + phase)
            o, side = V(0, math.sin(tilt), math.cos(tilt)) * w, V(0, math.cos(tilt), -math.sin(tilt)) * 0.003
            row = [bm.verts.new(mid + p) for p in (o + side, -o + side, -o - side, o - side)]
            if prev:
                for k in range(4):
                    j = (k + 1) % 4
                    bm.faces.new((prev[k], prev[j], row[j], row[k]))
            else:
                bm.faces.new(row)
            prev = row
        bm.faces.new(prev)
    return paint("ribbon", bm, c["ribbon"], [], shade=False)


def slack_mesh(c):
    """The empty bag of a dead animal: a flat, pleated flower that hangs from the back by its cord (hanging toward +z, flat across y)."""
    bm = bmesh.new()
    n, m = 56, 10
    mid = V(0.02, 0, 0.27)

    def at(i, k):
        a, t = i / n * math.tau, k / m * math.pi
        fold = math.cos(a * 7 + 0.6)
        r = math.sin(t) * (1 + 0.07 * fold)
        return bm.verts.new(mid + V(0.33 * r * math.cos(a), -0.05 * math.cos(t) * (1 + 0.35 * fold * math.sin(t)), 0.21 * r * math.sin(a)))
    rows = [[at(i, k) for i in range(n)] for k in range(1, m)]
    a, b = at(0, 0), at(0, m)
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a, rows[0][j], rows[0][i]))
        bm.faces.new((b, rows[-1][i], rows[-1][j]))

    def polar(p):
        x, z = (p.x - mid.x) / 0.33, (p.z - mid.z) / 0.21
        return math.hypot(x, z), math.cos(math.atan2(z, x) * 7 + 0.6)
    layers = [(lambda p: polar(p)[0] - 0.66 + 0.1 * polar(p)[1], c["sac"]), (lambda p: polar(p)[0] - 0.97 + 0.04 * polar(p)[1], c["sac_top"]),
              (lambda p: min(-0.88 - polar(p)[1], 0.9 - polar(p)[0]), c["vein"]), (lambda p: 0.42 - 0.13 * polar(p)[1] - polar(p)[0], c["leg"])]
    bag = paint("slack", bm, c["sac_low"], layers, shade=False)
    bm = bmesh.new()
    tube(bm, [(0.0, 0, -0.03), (0.01, 0, 0.08), (0.02, 0, 0.17)], [0.036, 0.03, 0.036])
    cord = paint("cord", take(reduce(fuse("cord", bm, 0.01, 3), 160)), c["leg"], [])
    tails = ribbon_mesh(c)
    tails.data.transform(Matrix.Translation(V(0.24, 0, 0.2)) @ Matrix.Scale(0.62, 4) @ Matrix.Scale(0.35, 4, V(0, 1, 0)))
    return join("slack", [bag, cord, tails])


def join(name, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = name
    return objs[0]


def build(kind_name):
    """name -> (object with its joint at the origin, facing the game's forward)."""
    kind = KINDS[kind_name]
    c = kind["c"]
    line, rad = neck_line(kind)
    top, pitch = Vector(NECK_PTS[-1]), math.radians(ka.POSES["look"]["head"])
    ahead = V(-math.cos(pitch), 0, -math.sin(pitch))
    lay = hide_layers(c, top, ahead, line)
    wide = kind["wide"]
    parts = {}

    # The trunk, with the root of the neck.
    bm = bmesh.new()
    ball(bm, (0.0, 0, H + 0.02), (0.44, 0.2 * wide, 0.25))
    ball(bm, (-0.22, 0, H + 0.02 + (wide - 1) * 0.1), (0.24, 0.2 * wide, 0.27 + (wide - 1) * 0.12))
    ball(bm, (0.27, 0, H + 0.05), (0.21, 0.19 * wide, 0.23))
    ball(bm, (0.02, 0, H - 0.13), (0.34, 0.15 * wide, 0.14))
    tube(bm, *ka.curve([(0.42, 0, H + 0.14), (0.53, 0, H + 0.2), (0.6, 0, H + 0.3)], [0.07, 0.05, 0.03], 4))
    stump, srad = cut_line(line, rad, line[0], JOINTS["neck"])
    chain(bm, stump, srad)
    hip = LEG["hip"]
    for s in (-1, 1):
        ball(bm, (-hip[1], s * 0.115 * wide, H + hip[2]), (0.1, 0.075 * wide, 0.13))
        ball(bm, (0.3, s * 0.115 * wide, H - 0.08), (0.11, 0.075 * wide, 0.14))
    body = reduce(fuse("body", bm, 0.0105, 12), 1400)
    tree = tree_of(body)
    parts["body"] = (paint("body", take(body), c["hide"], [lay["saddle"], lay["nape"], lay["belly"], lay["spots"]]), V(0, 0, H))
    parts["beads"] = (seam_beads(tree, c), V(0, 0, H))

    # The neck in two lengths. Each starts as a ball just inside the piece before it.
    for name, a, b, tris in (("neck", "neck", "mid", 520), ("neck_top", "mid", "head", 460)):
        pts, r = cut_line(line, rad, JOINTS[a], JOINTS[b])
        r = [x * (0.975 if i == 0 else 1.0) for i, x in enumerate(r)]
        bm = bmesh.new()
        chain(bm, pts, r)
        layers = [lay["nape"], lay["spots"]]
        if kind["crest"]:
            layers = [lay["nape"]]
        ob = paint(name, take(reduce(fuse(name, bm, 0.009, 5), tris)), c["hide"], layers)
        if kind["crest"]:
            ob = join(name, [ob, crest(c, pts, r, 3 if name == "neck" else 4)])
        parts[name] = (ob, JOINTS[a])

    # The head: skull, muzzle, eyes with a lid and a glint, leaf ears.
    big = 1 + (kind["neck"] - 1) * 0.35
    bm = bmesh.new()
    ball(bm, JOINTS["head"], (rad[-1] * 1.0,) * 3)
    ball(bm, top + ahead * 0.07, (0.15 * big, 0.085 * big, 0.092 * big), rot=(0, -math.degrees(pitch), 0))
    ball(bm, top + ahead * 0.2, (0.082 * big, 0.058 * big, 0.058 * big), rot=(0, -math.degrees(pitch), 0))
    skull = reduce(fuse("head", bm, 0.0085, 8), 620)
    htree = tree_of(skull)
    objs = [paint("head", take(skull), c["hide"], [lay["nape"], lay["spots"], lay["muzzle"]])]
    up = V(0, 1, 0).cross(ahead).normalized()
    up = up if up.z > 0 else -up
    for s in (-1, 1):
        out = V(0, s, 0)
        eye = htree.ray_cast(top + ahead * 0.085 + up * 0.022 + out * 0.4, -out)[0] or top + ahead * 0.085 + out * 0.08
        m = Matrix((ahead, up, out)).transposed().to_4x4()
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0, matrix=Matrix.Translation(eye - out * 0.006) @ m @ Matrix.Diagonal((0.034, 0.028, 0.02, 1)))
        objs.append(paint("eye", bm, "#1E1626", [], shade=False))
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.0075, matrix=Matrix.Translation(eye + out * 0.0125 + up * 0.011 + ahead * 0.008))
        objs.append(paint("glint", bm, "#FFFDF2", [], glow=0.6, shade=False))
        bm = bmesh.new()
        tube(bm, [eye + ahead * k + up * (0.027 - 9 * k * k) + out * 0.003 for k in (-0.032, -0.012, 0.012, 0.032)], [0.0055] * 4)
        objs.append(paint("lid", take(reduce(fuse("lid", bm, 0.004, 1), 60)), c["dark"], []))
        ear = kc.leaf("ear", top - ahead * 0.045 + up * 0.055 + out * 0.055 * big, -ahead * 0.75 + up * 0.75 + out * 0.42, out * 0.9 + ahead * 0.5,
                      0.2 * big, 0.042 * big, c["leg"], 0.02)
        objs.append(paint("ear", take(reduce(ear, 90)), c["leg"], []))
    if kind["crest"]:
        objs.append(crest(c, [top - ahead * 0.06 + up * 0.03, top + ahead * 0.05 + up * 0.05, top + ahead * 0.12 + up * 0.05], [0.07, 0.07, 0.06], 3))
    parts["head"] = (join("head", objs), JOINTS["head"])

    # Legs: a thigh in front and behind, one shin and one hoof for all four.
    t = kind["thick"]
    for name, fat in (("thigh_front", 0.95), ("thigh_back", 1.1)):
        L = LEG["upper"]
        bm = bmesh.new()
        soft = 1 + (t - 1) * 0.55
        tube(bm, *ka.curve([(0, 0.0, 0.0), (0, 0.006, L * 0.34), (0, 0.0, L * 0.72), (0, 0, L)],
                           [0.076 * fat * soft, 0.056 * fat * (1 + (t - 1) * 0.8), 0.035 * t, 0.034 * t], 4))
        ball(bm, (0, -0.007 * t, L), (0.038 * t, 0.042 * t, 0.045 * (1 + (t - 1) * 0.6)))
        ob = reduce(fuse(name, bm, 0.0085, 4), 420)
        cuff = 0.15 if t < 1.5 else 0.2
        parts[name] = (paint(name, take(ob), c["hide"], [(lambda p, cuff=cuff: p.z - cuff + 0.025 * math.sin(math.atan2(p.y, p.x) * 5), c["leg"])]), None)
    L = LEG["lower"]
    bm = bmesh.new()
    tube(bm, *ka.curve([(0, 0, 0), (0, 0.004, L * 0.3), (0, 0, L * 0.75), (0, 0, L)], [0.034 * t, 0.032 * t, 0.024 * t, 0.024 * t], 4))
    ball(bm, (0, 0, L), (0.03 * t, 0.03 * t, 0.031 * (1 + (t - 1) * 0.6)))
    parts["shin"] = (paint("shin", take(reduce(fuse("shin", bm, 0.0075, 4), 320)), c["leg"], []), None)
    bm = bmesh.new()
    a = LEG["ankle"]
    rings = [(a, 0.021 * t, 0.0), (a * 0.72, 0.028 * t, 0.004), (0.012, 0.037 * t, 0.014), (0.0, 0.034 * t, 0.014)]
    prev = None
    for z, r, fwd in rings:                         # already facing the game's forward
        ring = [bm.verts.new((math.cos(k / 10 * math.tau) * r, math.sin(k / 10 * math.tau) * r * 1.12 + fwd, z)) for k in range(10)]
        if prev:
            for k in range(10):
                j = (k + 1) % 10
                bm.faces.new((prev[k], ring[k], ring[j], prev[j]))
        else:
            bm.faces.new(list(reversed(ring)))
        prev = ring
    bm.faces.new(prev)
    parts["hoof"] = (paint("hoof", bm, c["hoof"], []), None)

    parts["bag"] = (bag_mesh(c, 0.86), V(0, 0, 0))
    parts["stalk"] = (stalk_mesh(kind, c), V(0, 0, H))
    parts["ribbon"] = (ribbon_mesh(c), V(0, 0, 0))
    parts["slack"] = (slack_mesh(c), V(0, 0, 0))

    out = {}
    for name, (ob, joint) in parts.items():
        if joint is not None:                        # thighs, shins and hooves are already in the bone's own frame
            ob.data.transform(FACE @ Matrix.Translation(-joint))
        ob.name = f"{kind_name}_{name}"
        ob.data.name = ob.name
        out[name] = ob
    return out


def crest(c, pts, radii, count):
    """Golden blades along the nape."""
    bm = bmesh.new()
    for i in range(count):
        t = (i + 0.5) / count
        k = min(len(pts) - 2, int(t * (len(pts) - 1)))
        p = Vector(pts[k]).lerp(Vector(pts[k + 1]), t * (len(pts) - 1) - k)
        d = (Vector(pts[k + 1]) - Vector(pts[k])).normalized()
        n = V(d.z, 0, -d.x)
        if n.x < 0 and abs(n.x) > abs(n.z) or abs(n.z) >= abs(n.x) and n.z < 0:
            n = -n
        r = radii[k]
        base, tip = p + n * r * 0.6, p + n * (r + 0.13) - d * 0.07
        w, th = d * 0.05, V(0, 0.014, 0)
        q = [bm.verts.new(v) for v in (base + w, base + th, base - w, base - th)]
        m = [bm.verts.new(v) for v in (base.lerp(tip, 0.5) + w * 0.8, base.lerp(tip, 0.5) + th, base.lerp(tip, 0.5) - w * 0.5, base.lerp(tip, 0.5) - th)]
        e = bm.verts.new(tip)
        for a in range(4):
            b = (a + 1) % 4
            bm.faces.new((q[a], q[b], m[b], m[a]))
            bm.faces.new((m[a], m[b], e))
    ob = paint("crest", bm, c["crest"], [])
    for p in ob.data.polygons:
        p.use_smooth = False
    return ob


# ---------------------------------------------------------------------------------------------------------------
# Putting it together like the game's rig (x right, y forward, z up here = x, z, y there)
# ---------------------------------------------------------------------------------------------------------------

def to_game(p):
    return (FACE @ (Vector(p) - V(0, 0, H)).to_4d()).to_3d()


def rot_x(deg):
    """Unity's Euler(x): positive tips forward and down."""
    return Matrix.Rotation(math.radians(-deg), 4, 'X')


def bone(frm, to, bend):
    d = (to - frm).normalized()
    y = -(bend - d * bend.dot(d)).normalized()
    return Matrix.Translation(frm) @ Matrix((y.cross(d), y, d)).transposed().to_4x4()


def assemble(kind_name, parts, neck=(0, 0, 0), feet=None, body=V(0, 0, 1.1), bags=True):
    kind = KINDS[kind_name]
    made = []

    def put(name, m):
        o = hp.link(bpy.data.objects.new(name, parts[name].data))
        o.matrix_world = m
        made.append(o)
    root = Matrix.Translation(body)
    put("body", root)
    put("beads", root)
    j = {k: to_game(v) for k, v in JOINTS.items()}
    a = root @ Matrix.Translation(j["neck"]) @ rot_x(neck[0])
    b = a @ Matrix.Translation(j["mid"] - j["neck"]) @ rot_x(neck[1])
    h = b @ Matrix.Translation(j["head"] - j["mid"]) @ rot_x(neck[2])
    put("neck", a)
    put("neck_top", b)
    put("head", h)
    for s in (-1, 1):
        for f in (1, -1):
            hip = root @ V(s * LEG["hip"][0] * (1 + (kind["wide"] - 1) * 0.8), f * LEG["hip"][1], LEG["hip"][2])
            foot = V(s * LEG["foot"][0] * (1 + (kind["wide"] - 1) * 0.8), f * LEG["foot"][1] + (feet[(s, f)] if feet else 0), 0)
            ankle = foot + V(0, 0, LEG["ankle"])
            u, l = LEG["upper"], LEG["lower"]
            way = ankle - hip
            d = max(abs(u - l) + 0.01, min(u + l - 0.001, way.length))
            way.normalize()
            pole = V(s * 0.2, f * 0.8, 0.6).normalized()
            bend = (pole - way * pole.dot(way)).normalized()
            x = (u * u - l * l + d * d) / (2 * d)
            knee = hip + way * x + bend * math.sqrt(max(0.0, u * u - x * x))
            put("thigh_front" if f > 0 else "thigh_back", bone(hip, knee, bend))
            put("shin", bone(knee, hip + way * d, bend))
            put("hoof", Matrix.Translation(hip + way * d - V(0, 0, LEG["ankle"])))
    if bags:
        put("stalk", root)
        for i in range(len(kind["bags"])):
            w = FACE @ Matrix.Translation(V(0, 0, -H)) @ bag_place(kind, i) @ FACE.inverted()
            put("bag", root @ w)
            put("ribbon", root @ Matrix.Translation((w @ (FACE @ BAG_FOOT.to_4d())).to_3d()))
    else:
        put("slack", root @ Matrix.Translation(V(0, 0, 0.2)))
    return made


def report(kind_name, parts):
    total = 0
    print(f"--- {kind_name}")
    for name, ob in parts.items():
        n = len(ob.data.polygons)
        total += n * (2 if name in ("thigh_front", "thigh_back") else 4 if name in ("shin", "hoof") else 1)
        d = ob.dimensions
        print(f"{ob.name:24s} {n:5d} tris  {d.x:.2f} x {d.y:.2f} x {d.z:.2f}")
    print("one animal:", total, "tris")
    for i in range(len(KINDS[kind_name]["bags"])):
        w = FACE @ Matrix.Translation(V(0, 0, -H)) @ bag_place(KINDS[kind_name], i) @ FACE.inverted()
        p, foot = w.to_translation(), (w @ (FACE @ BAG_FOOT.to_4d())).to_3d()
        print(f"bag {i}: middle ({p.x:.3f}, {p.z:.3f}, {p.y:.3f})  foot ({foot.x:.3f}, {foot.z:.3f}, {foot.y:.3f}) in game axes from the body pivot")
    for k, v in JOINTS.items():
        g = to_game(v)
        print(f"joint {k}: ({g.x:.3f}, {g.z:.3f}, {g.y:.3f})")


def render(kind_name, parts):
    for o in list(bpy.context.scene.objects):
        o.hide_render = True
    sets = {
        "rest": assemble(kind_name, parts, (14, 8, -22)),
        "look": assemble(kind_name, parts, (0, 0, 0)),
        "graze": assemble(kind_name, parts, (60, 42, -44), {(-1, 1): 0.2, (1, 1): -0.15, (-1, -1): -0.12, (1, -1): 0.15}),
        "dead": assemble(kind_name, parts, (14, 8, -22), body=V(0, 0, 1.1), bags=False),
    }
    hp.setup_look(lines=True, line_px=1.5)
    for ls in bpy.data.linestyles:
        ls.color = (0.09, 0.06, 0.12)
    hp.set_mood(light=(1.0, 0.95, 0.84), shadow=(0.62, 0.56, 0.7), haze="#F4E2B8", sky_top="#8FC0BC", fog=(16, 130, 0.5),
                sun_colour=(1.0, 0.95, 0.85), sun_energy=3.6, sun_elevation=38.0, sun_azimuth=60.0, world=0.9)
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=40)
    for f in bm.faces:
        f.normal_flip() if f.normal.z < 0 else None
    paint("ground", bm, "#D9CE92", [], shade=False)
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 900, 900
    shots = [("rest", 62, 10), ("rest", 150, 14), ("look", 90, 6), ("graze", 70, 10), ("dead", 90, 20)]
    for name, yaw, pitch in shots:
        for k, objs in sets.items():
            for o in objs:
                o.hide_render = k != name
        cam = hp.camera("Cam", (0, 0.1, 1.2), 7.0, yaw, pitch, lens=78)
        hp.render(cam, os.path.join(kc.OUT, f"{kind_name}_parts_{name}_{yaw}.png"))


if __name__ == "__main__":
    only = next((a[5:] for a in ARGS if a.startswith("only=")), None)
    for kind_name in KINDS:
        if only and only != kind_name:
            continue
        hp.reset_scene()
        parts = build(kind_name)
        report(kind_name, parts)
        if "export" in ARGS:
            os.makedirs(FBX, exist_ok=True)
            for ob in parts.values():
                hp.export_fbx(ob, os.path.join(FBX, ob.name + ".fbx"))
        if "render" in ARGS:
            render(kind_name, parts)
