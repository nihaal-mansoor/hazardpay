"""
Kiter carcass, first model for the cutting redesign: the same body closed, half cut and open, on the cutting table.
A preview for approval; nothing is exported to Unity.

  blender -b -P tools/blender/kiter_carcass.py -- [stage=0|1|2] [noao]

Renders go to docs/art/renders/carcass/. The body lies on its side: head toward -x, belly toward -y (the player), table top at z = 0.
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
from mathutils.bvhtree import BVHTree  # noqa: E402

import hp  # noqa: E402

OUT = os.path.abspath(os.path.join(HERE, "..", "..", "docs", "art", "renders", "carcass"))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
STAGES = [int(a[6:]) for a in ARGS if a.startswith("stage=")] or [0, 1, 2]
AO = "noao" not in ARGS

HIDE, HIDE_DARK, BELLY, SPOT = "#4E8580", "#2F5A5E", "#EAD9B0", "#79AFA2"
SEAM, LEG, HOOF = "#F6E7B8", "#4B3A5C", "#E0B65A"
FAT, FLESH, DEEP, RIB = "#F7E3C0", "#E2776C", "#8E3148", "#FBEFD8"
SAC, SAC_LOW, SAC_TOP, VEIN, RIBBON = "#E0A53F", "#F2C868", "#B9702C", "#FBE6A6", "#E2705A"
SEAM_Y, SEAM_X = -0.05, 0.36            # the seam: a shallow curve along the flank


def V(*a):
    return Vector(a)


def seam_y(x):
    return SEAM_Y - 0.045 * math.cos(x / SEAM_X * math.pi / 2)


def raw(name, bm, colour, smooth=True, glow=False):
    """bmesh -> object with the toon look; colour(point, normal) -> (r, g, b)."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = hp.mesh_object(name, bm)
    me = ob.data
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for p in me.polygons:
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index]
            attr.data[li].color_srgb = (*colour(v.co, p), 0.0 if glow else 1.0)
        p.use_smooth = smooth
    me.materials.clear()
    me.materials.append(hp.glow_material() if glow else hp.toon_material())
    return ob


def ball(bm, centre, radii, rot=(0, 0, 0), sub=3):
    m = Matrix.Translation(Vector(centre)) @ hp.xform((0, 0, 0), rot) @ Matrix.Diagonal((*radii, 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0, matrix=m)


def tube(bm, pts, radii, steps=5, sides=14):
    """Overlapping balls along a smooth path: fused later by the remesh."""
    for i in range(len(pts) - 1):
        a, b = Vector(pts[i]), Vector(pts[i + 1])
        n = max(2, int((b - a).length / (min(radii[i], radii[i + 1]) * 0.45)))
        for k in range(n + 1):
            t = k / n
            r = radii[i] + (radii[i + 1] - radii[i]) * t
            ball(bm, a.lerp(b, t), (r, r, r), sub=2)


def fuse(name, bm, voxel, smooth=6):
    """One skin over all the balls."""
    ob = hp.mesh_object(name, bm)
    m = ob.modifiers.new("Remesh", 'REMESH')
    m.mode = 'VOXEL'
    m.voxel_size = voxel
    s = ob.modifiers.new("Smooth", 'SMOOTH')
    s.factor, s.iterations = 0.6, smooth
    hp.apply_modifiers(ob)
    return ob


def take_bm(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    me = ob.data
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    return bm


def tree_of(ob):
    me = ob.data
    return BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons])


# ---------------------------------------------------------------------------------------------------------------
# The body
# ---------------------------------------------------------------------------------------------------------------

def trunk():
    bm = bmesh.new()
    ball(bm, (0.0, 0.02, 0.2), (0.44, 0.25, 0.2))
    ball(bm, (-0.22, 0.03, 0.215), (0.24, 0.28, 0.215))      # chest
    ball(bm, (0.27, 0.06, 0.195), (0.21, 0.23, 0.195))       # haunch
    ball(bm, (0.02, -0.14, 0.17), (0.34, 0.14, 0.15))        # belly
    ball(bm, (0.51, 0.13, 0.17), (0.09, 0.05, 0.05), rot=(0, 0, 25))
    tube(bm, [(-0.36, 0.12, 0.22), (-0.6, 0.27, 0.17), (-0.83, 0.3, 0.12), (-1.0, 0.22, 0.1)], [0.15, 0.1, 0.082, 0.078])
    ball(bm, (-1.09, 0.15, 0.1), (0.15, 0.09, 0.088), rot=(0, 0, 38))
    ball(bm, (-1.19, 0.07, 0.085), (0.075, 0.062, 0.058), rot=(0, 0, 38))
    for hip in ((-0.3, -0.17, 0.18), (-0.22, -0.17, 0.12), (0.32, -0.13, 0.18), (0.24, -0.14, 0.12)):
        ball(bm, hip, (0.095, 0.11, 0.08))
    return fuse("Body", bm, 0.0085, 14)


LEGS = [  # hip, knee, ankle, toe
    [(-0.31, -0.25, 0.19), (-0.5, -0.47, 0.18), (-0.36, -0.8, 0.09), (-0.33, -0.88, 0.05)],
    [(-0.22, -0.22, 0.11), (-0.32, -0.52, 0.07), (-0.12, -0.82, 0.05), (-0.08, -0.9, 0.04)],
    [(0.33, -0.21, 0.18), (0.5, -0.45, 0.17), (0.4, -0.78, 0.08), (0.38, -0.87, 0.05)],
    [(0.24, -0.2, 0.11), (0.33, -0.5, 0.06), (0.17, -0.8, 0.05), (0.14, -0.89, 0.04)],
]


def legs():
    made = []
    for i, pts in enumerate(LEGS):
        bm = bmesh.new()
        tube(bm, pts, [0.068, 0.043, 0.026, 0.03])
        ball(bm, pts[1], (0.052, 0.052, 0.05))
        ob = fuse(f"Leg{i}", bm, 0.009, 4)
        hip, toe = V(*pts[0]), V(*pts[3])
        def paint(p, _, hip=hip, toe=toe):
            d = (p - hip).length
            c = hp.mix(HIDE, LEG, edge(d - 0.125 + 0.018 * math.sin(math.atan2(p.z - hip.z, p.x - hip.x) * 5), 0.007))
            return hp.mix(c, HOOF, edge(0.055 - (p - toe).length, 0.004))
        made.append(raw(f"Leg{i}", take_bm(ob), paint))
    return made


def edge(d, soft):
    """0 to 1 across a clean painted edge."""
    return max(0.0, min(1.0, 0.5 + d / (2 * soft)))


def leaf(name, base, along, normal, length, width, colour, droop=0.0):
    """A cupped, pointed leaf: the ears."""
    along, normal = along.normalized(), normal.normalized()
    side = along.cross(normal).normalized()
    normal = side.cross(along).normalized()
    bm = bmesh.new()
    n, m = 14, 6
    rows = []
    for i in range(n + 1):
        t = i / n
        w = width * math.sin(math.pi * min(1.0, 0.1 + 0.9 * t) ** 0.75) * (1 if t < 0.999 else 0.02)
        rows.append([bm.verts.new(base + along * length * t + side * w * u + normal * (0.5 * w * u * u - droop * t * t))
                     for u in [k / m * 2 - 1 for k in range(m + 1)]])
    for i in range(n):
        for k in range(m):
            bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
    ob = hp.mesh_object(name, bm)
    mod = ob.modifiers.new("Solid", 'SOLIDIFY')
    mod.thickness, mod.offset = 0.012, 0.0
    hp.apply_modifiers(ob)
    return raw(name, take_bm(ob), lambda p, _: hp.col(colour))


def strip(name, pts, width, colour):
    """A flat ribbon lying along the points."""
    bm = bmesh.new()
    prev = None
    for i, p in enumerate(pts):
        d = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        w = width * (1 - 0.7 * i / (len(pts) - 1))
        o = Vector((-d.y, d.x, 0)) * w
        row = (bm.verts.new(Vector(p) + o), bm.verts.new(Vector(p) - o))
        if prev:
            bm.faces.new((prev[0], prev[1], row[1], row[0]))
        prev = row
    ob = hp.mesh_object(name, bm)
    m = ob.modifiers.new("Solid", 'SOLIDIFY')
    m.thickness, m.offset = 0.006, 0.0
    hp.apply_modifiers(ob)
    return raw(name, take_bm(ob), lambda p, _: hp.col(colour))


def hide(p, normal_z=1.0):
    """Dark teal back, sand belly, pale freckles, and the seam: a natural pale line down the flank."""
    back = max(0.0, min(1.0, (p.y + 0.02 + 0.05 * noise.noise(p * 4.0)) / 0.24))
    c = hp.mix(HIDE, HIDE_DARK, edge(back - 0.72, 0.03))
    c = hp.mix(c, SPOT, edge(noise.noise(p * 13.0 + V(3, 1, 7)) - 0.42, 0.03) * edge(p.y + 0.02, 0.01))
    if p.x > -0.62:
        c = hp.mix(c, BELLY, edge(-0.15 + 0.03 * math.sin(p.x * 17.0) - p.y, 0.006))
    return hp.mix(c, BELLY, edge(-1.13 - p.x, 0.006))


def on_top(tree, x, y):
    hit = tree.ray_cast(V(x, y, 2.0), V(0, 0, -1))
    return hit[0] if hit[0] is not None else V(x, y, 0.2)


def opening(cut):
    """The open part of the seam: (from x, to x, half width) for how far it is cut (0..1)."""
    x0, x1 = -SEAM_X, -SEAM_X + 2 * SEAM_X * cut
    return x0, x1, 0.045 if cut < 0.99 else 0.145


def half_width(x, cut):
    x0, x1, w = opening(cut)
    if x <= x0 or x >= x1:
        return 0.0
    u = (x - x0) / (x1 - x0) * 2 - 1
    return w * (1 - abs(u) ** 2.4) ** 0.6


def body(cut):
    ob = trunk()
    tree = tree_of(ob)
    objs = []
    if cut > 0:
        # Carve the inside: an almond-shaped bowl under the seam.
        x0, x1, w = opening(cut)
        bm = bmesh.new()
        n, m = 40, 14
        rows = []
        for i in range(n + 1):
            x = x0 + (x1 - x0) * i / n
            h = max(0.0015, half_width(x, cut))
            depth = (0.3 if cut > 0.99 else 0.1) * (h / w) ** 0.5
            row = []
            for k in range(m + 1):
                a = math.pi * k / m
                row.append(bm.verts.new((x, seam_y(x) + h * 1.02 * math.cos(a), 0.41 + 0.05 - math.sin(a) ** 0.6 * (depth + 0.05))))
            rows.append(row)
        for i in range(n):
            for k in range(m):
                bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
            bm.faces.new((rows[i][m], rows[i][0], rows[i + 1][0], rows[i + 1][m]))
        bm.faces.new(rows[0])
        bm.faces.new(list(reversed(rows[n])))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        cutter = hp.mesh_object("Cutter", bm)
        b = ob.modifiers.new("Cut", 'BOOLEAN')
        b.operation, b.object, b.solver = 'DIFFERENCE', cutter, 'EXACT'
        hp.apply_modifiers(ob)
        bpy.data.objects.remove(cutter)

    def paint(p, poly):
        near = tree.find_nearest(p)
        under = near[3] if near[0] is not None else 0.0
        c = poly.center
        inside = cut > 0 and tree.find_nearest(c)[3] > 0.004
        if inside:
            return hp.mix(hp.mix(FLESH, DEEP, max(0.0, min(1.0, (under - 0.05) / 0.12))), FAT, edge(0.02 - under, 0.007))
        return hide(p)
    bm = take_bm(ob)
    objs.append(raw("Body", bm, paint))
    objs += seam(tree, cut)
    if cut > 0.99:
        objs += flaps(tree, cut) + inside(tree)
    return objs, tree


def seam(tree, cut):
    """The natural marking you cut along: pale beads, with a bright dash between them where the knife still has to go."""
    objs = []
    start = -SEAM_X + 2 * SEAM_X * cut
    n = 17
    for i in range(n):
        x = -SEAM_X + 2 * SEAM_X * i / (n - 1)
        if x < start - 0.001 and cut > 0:
            continue
        a, b = on_top(tree, x - 0.011, seam_y(x - 0.011)), on_top(tree, x + 0.011, seam_y(x + 0.011))
        bm = bmesh.new()
        mid, d = (a + b) / 2 + V(0, 0, 0.003), b - a
        end = i in (0, n - 1)
        r = (0.02, 0.02, 0.008) if end else (0.0155, 0.0085, 0.006)
        ball(bm, mid, r, rot=(0, -math.degrees(math.atan2(d.z, d.x)), math.degrees(math.atan2(d.y, d.x))), sub=2)
        objs.append(raw(f"Seam{i}", bm, lambda p, _: hp.col("#FFF2B0" if not end else "#FFC23C"), glow=False))
    return objs


def flaps(tree, cut):
    """The hide folded back on both sides of the opening."""
    objs = []
    for side in (-1, 1):
        bm = bmesh.new()
        n, m = 44, 9
        rows = []
        for i in range(n + 1):
            x = -SEAM_X + 2 * SEAM_X * i / n
            h = max(0.001, half_width(x, cut))
            rim = on_top(tree, x, seam_y(x) + side * h * 0.99)
            width = max(0.0, h - 0.012) * 0.95 * (1 + 0.12 * noise.noise(V(x * 9, side, 0)))
            row = []
            for k in range(m + 1):
                v = k / m
                a = v * 2.2                       # rolls up and over
                r = width / 2.2
                row.append(bm.verts.new((x * (1 + 0.05 * v), rim.y + side * (r * math.sin(a) + 0.02 * v), rim.z - 0.004 + r * (1 - math.cos(a)) * 0.62)))
            rows.append(row)
        for i in range(n):
            for k in range(m):
                bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
        ob = hp.mesh_object("Flap", bm)
        s = ob.modifiers.new("Solid", 'SOLIDIFY')
        s.thickness, s.offset = 0.014, 0.0
        hp.apply_modifiers(ob)
        bm = take_bm(ob)
        bm.normal_update()

        def paint(p, poly, side=side):
            x = max(-SEAM_X, min(SEAM_X, p.x))
            out = side * (p.y - seam_y(x)) - half_width(x, cut)
            facing = poly.normal.z > 0.15 or side * poly.normal.y < -0.2
            if not facing:
                return hp.col(HIDE if side > 0 else BELLY)
            return hp.col(FAT) if out > half_width(x, cut) * 0.62 else hp.mix(FLESH, FAT, 0.35)
        objs.append(raw("Flap", bm, paint))
    return objs


def inside(tree):
    """Ribs like the segments of a fruit, and organs like stones in it: each one a clear shape and colour."""
    objs = []
    for i, x in enumerate((-0.26, -0.17, -0.08)):
        h = half_width(x, 1.0)
        bm = bmesh.new()
        pts = [V(x + 0.02 * math.sin(k * 0.5), seam_y(x) + h * 1.0 * math.cos(math.pi * k / 10), 0.33 - 0.185 * math.sin(math.pi * k / 10)) for k in range(1, 8)]
        tube(bm, pts, [0.015 - 0.0012 * k for k in range(7)])
        objs.append(raw(f"Rib{i}", bm, lambda p, _: hp.col(RIB)))

    def organ(name, parts, colour, light, glow=False, voxel=0.007):
        bm = bmesh.new()
        for c, r, rot in parts:
            ball(bm, c, r, rot)
        ob = fuse(name, bm, voxel, 3)
        top = max(v.co.z for v in ob.data.vertices)
        objs.append(raw(name, take_bm(ob), lambda p, _: hp.col(light) if p.z > top - 0.014 else hp.col(colour), glow=glow))

    y = seam_y(0)
    organ("Heart", [((-0.17, y + 0.02, 0.285), (0.062, 0.052, 0.05), (0, 0, 20)), ((-0.115, y + 0.0, 0.28), (0.04, 0.036, 0.036), (0, 0, 0))], "#C63D3B", "#F0785E")
    organ("Liver", [((0.02, y + 0.045, 0.275), (0.085, 0.055, 0.035), (0, 8, 12)), ((0.09, y + 0.02, 0.27), (0.06, 0.05, 0.034), (0, 0, 0))], "#6B3F86", "#9A6BB5")
    organ("Glands", [((0.0, y - 0.06, 0.28), (0.034, 0.03, 0.03), (0, 0, 0)), ((0.05, y - 0.065, 0.28), (0.03, 0.028, 0.028), (0, 0, 0)), ((0.095, y - 0.055, 0.275), (0.026, 0.024, 0.024), (0, 0, 0))], "#2F8F86", "#6CCBB8")
    organ("Pearl", [((0.215, y + 0.005, 0.3), (0.045, 0.045, 0.045), (0, 0, 0))], "#FFC23C", "#FFF2B0", glow=True)
    lamp = bpy.data.lights.new("PearlGlow", 'POINT')
    lamp.color, lamp.energy, lamp.shadow_soft_size = (1.0, 0.75, 0.3), 2.2, 0.05
    ob = bpy.data.objects.new("PearlGlow", lamp)
    ob.location = (0.215, y, 0.4)
    objs.append(hp.link(ob))
    return objs


def extras():
    """Face, ears, the slack bladder behind the back."""
    objs = []
    bm = bmesh.new()
    ball(bm, (-1.115, 0.165, 0.176), (0.03, 0.019, 0.013), rot=(0, 0, 38))
    objs.append(raw("Eye", bm, lambda p, _: hp.col("#1E1626")))
    bm = bmesh.new()
    tube(bm, [(-1.14, 0.176, 0.187), (-1.09, 0.186, 0.189)], [0.005, 0.005])
    objs.append(raw("Lid", bm, lambda p, _: hp.col(SPOT)))
    for i, (base, along, normal) in enumerate(((V(-1.005, 0.245, 0.15), V(0.5, 0.8, 0.16), V(0.2, -0.1, 1.0)),
                                               (V(-0.975, 0.25, 0.07), V(0.85, 0.55, -0.02), V(0.0, 0.1, 1.0)))):
        objs.append(leaf(f"Ear{i}", base, along, normal, 0.24, 0.052, LEG, 0.03))
    bm = bmesh.new()
    n, m = 224, 44
    rows = []
    for k in range(m + 1):
        t = k / m * math.pi
        row = []
        for i in range(n):
            a = i / n * math.tau
            fold = 1 + 0.07 * math.cos(a * 7 + 0.6)
            r = math.sin(t) * fold
            row.append(bm.verts.new((0.02 + 0.33 * r * math.cos(a), 0.46 + 0.21 * r * math.sin(a), 0.058 - 0.056 * math.cos(t) * (1 + 0.35 * math.cos(a * 7 + 0.6) * math.sin(t)))))
        rows.append(row)
    for k in range(m):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)

    def paint(p, _):
        a = math.atan2((p.y - 0.46) / 0.21, (p.x - 0.02) / 0.33)
        r = math.hypot((p.y - 0.46) / 0.21, (p.x - 0.02) / 0.33)
        fold = math.cos(a * 7 + 0.6)
        c = hp.mix(SAC_LOW, SAC, edge(r - 0.66 + 0.1 * fold, 0.02))
        c = hp.mix(c, SAC_TOP, edge(r - 0.97 + 0.04 * fold, 0.015))
        c = hp.mix(c, VEIN, edge(-0.9 - fold, 0.03) * edge(0.9 - r, 0.03))
        return hp.mix(c, LEG, edge(0.42 - 0.13 * fold - r, 0.02))
    objs.append(raw("Bladder", bm, paint))
    bm = bmesh.new()
    tube(bm, [(0.0, 0.22, 0.15), (0.01, 0.3, 0.09), (0.02, 0.36, 0.08)], [0.035, 0.028, 0.035])
    objs.append(raw("Cord", bm, lambda p, _: hp.col(LEG)))
    for i, (x0, y0, dx, dy, ph) in enumerate(((0.3, 0.43, 0.62, 0.1, 0.3), (0.27, 0.38, 0.5, -0.05, 2.0))):
        pts = [(x0 + dx * k / 30, y0 + dy * k / 30 + 0.035 * math.sin(k * 0.33 + ph), 0.006 + 0.006 * i) for k in range(31)]
        objs.append(strip(f"Ribbon{i}", pts, 0.017, RIBBON))
    return objs


def table():
    a = hp.Asset("Table", 3)
    a.box((2.9, 1.9, 0.07), loc=(-0.25, -0.12, -0.036), colour="#8E9A98", edge="#C4CCC6", bevel=0.012)
    a.box((0.62, 0.9, 0.012), loc=(0.82, -0.1, 0.006), colour="#5E6C6C", edge="#8E9A98", bevel=0.004)
    for sx, sy, w, d in ((0, 0.45, 0.62, 0.02), (0, -0.45, 0.62, 0.02), (0.31, 0, 0.02, 0.92), (-0.31, 0, 0.02, 0.92)):
        a.box((w, d, 0.045), loc=(0.82 + sx, -0.1 + sy, 0.022), colour="#7D8A89", edge="#C4CCC6", bevel=0.004)
    a.box((3.02, 0.06, 0.1), loc=(-0.25, 0.862, -0.02), colour="#5A3A24", edge="#8A5E3C", bevel=0.01)
    a.box((3.02, 0.06, 0.1), loc=(-0.25, -1.102, -0.02), colour="#5A3A24", edge="#8A5E3C", bevel=0.01)
    for x in (-1.55, 1.05):
        a.box((0.12, 0.12, 0.85), loc=(x, 0.72, -0.5), colour="#5A3A24", edge="#8A5E3C", bevel=0.01)
        a.box((0.12, 0.12, 0.85), loc=(x, -0.96, -0.5), colour="#5A3A24", edge="#8A5E3C", bevel=0.01)
    a.box((9, 9, 0.05), loc=(0, 0, -0.95), colour="#B9A67C", bevel=0)
    for i in range(-4, 5):
        a.box((0.03, 9, 0.004), loc=(i * 0.9, 0, -0.918), colour="#8F7C56", bevel=0)
    return [a.build(ao=False)]


def knife(x, tree):
    """The issue knife, its point in the seam."""
    p = on_top(tree, x, seam_y(x))
    a = hp.Asset("Knife", 5)
    a.prism([(0, 0), (0.05, 0.012), (0.2, 0.02), (0.2, -0.018), (0.07, -0.02)], 0.006, colour="#D8DEDC", edge="#F4F7F2", bevel=0.002)
    a.box((0.016, 0.06, 0.03), loc=(0.206, 0, 0), colour="#C8962E", edge="#F0C868", bevel=0.004)
    a.box((0.13, 0.034, 0.028), loc=(0.279, 0, 0), colour="#5A3A24", edge="#8A5E3C", bevel=0.01)
    ob = a.build(ao=False)
    ob.matrix_world = Matrix.Translation(p + V(0, 0, -0.012)) @ hp.xform((0, 0, 0), (90, 0, 0)).to_4x4()
    ob.matrix_world = Matrix.Translation(p + V(0, 0, -0.012)) @ Matrix.Rotation(math.radians(-62), 4, 'Z') @ Matrix.Rotation(math.radians(-38), 4, 'Y') @ Matrix.Rotation(math.radians(90), 4, 'X')
    return [ob]


def main():
    os.makedirs(OUT, exist_ok=True)
    for stage in STAGES:
        hp.reset_scene()
        cut = (0.0, 0.5, 1.0)[stage]
        objs, tree = body(cut)
        objs += legs() + extras()
        if AO:
            for o in objs:
                if o.type == 'MESH' and o.name.startswith(("Body", "Flap", "Leg", "Bladder")):
                    hp.bake_ao(o, 0.35, 0.45)
        table()
        if stage < 2:
            knife(-SEAM_X + 2 * SEAM_X * cut, tree)
        hp.setup_look(lines=True, line_px=1.7)
        for ls in bpy.data.linestyles:
            ls.color = (0.09, 0.06, 0.12)
        hp.set_mood(light=(1.0, 0.95, 0.84), shadow=(0.6, 0.5, 0.62), haze="#C9A36A", sky_top="#8A6A48", fog=(20, 80, 0.4),
                    sun_colour=(1.0, 0.95, 0.85), sun_energy=3.4, sun_elevation=52.0, sun_azimuth=300.0, world=1.0)
        sc = bpy.context.scene
        sc.render.resolution_x, sc.render.resolution_y = 1500, 940
        data = bpy.data.cameras.new("Cam")
        data.lens = 38
        cam = hp.link(bpy.data.objects.new("Cam", data))
        target = V(-0.2, -0.2, 0.05)
        cam.location = target + V(0.05, -1.3, 2.05)
        cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
        hp.render(cam, os.path.join(OUT, f"kiter_{stage + 1}.png"))
        print("rendered", stage)


if __name__ == "__main__":
    main()
