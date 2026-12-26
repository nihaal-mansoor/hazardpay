"""
Hunt concept renders (docs/BUILD-PLAN.md, task A1): approval art in the Moebius + Scavengers Reign style.
Flat pastel colour, clean ink outlines, strange and beautiful alien nature. No horror, nothing exported to Unity.

  blender -b -P tools/blender/hunt_concepts.py -- [only=palette,flats_mood,kiter,chameleon,bull_kiter,stalker,buggy] [noao]

Renders go to docs/art/renders/hunt/. Every creature faces Blender +y (the game's +z).
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector, noise  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "hunt")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:].split(",") for a in ARGS if a.startswith("only=")), None)
AO = "noao" not in ARGS
NAMES = ["palette", "flats_mood", "kiter", "chameleon", "bull_kiter", "stalker", "buggy"]


def wanted(n):
    return ONLY is None or n in ONLY


# ---------------------------------------------------------------------------------------------------------------
# Palettes
# ---------------------------------------------------------------------------------------------------------------

REGIONS = [
    ("THE FLATS", ["#B9B65A", "#F2E3A0", "#9FD3C9"]),
    ("BLOOMFEN", ["#4FA394", "#6B5BA8"]),
    ("THE RIBS", ["#D9825B", "#E9785F"]),
    ("GLASS DUNES", ["#7FB6D1", "#E3EEF2"]),
    ("THE CANOPY", ["#8A6BB8", "#C9B6F0"]),
    ("COMPANY", ["#C8962E", "#C4622D", "#8E3B26", "#5A3A24", "#E3D3B0", "#6E6A3A", "#2F6E6A", "#F2A93B", "#8A8478"]),
]
MUSTARD, ORANGE, WALNUT, CREAM, TEAL = "#C8962E", "#C4622D", "#5A3A24", "#E3D3B0", "#2F6E6A"
INK = "#2A2038"
hp.PALETTE.update({"Ink": INK, "Mustard": MUSTARD, "Orange": ORANGE, "Walnut": WALNUT, "Cream": CREAM, "Teal": TEAL})

MOOD_FLATS = dict(light=(1.0, 0.97, 0.88), shadow=(0.66, 0.62, 0.84), haze="#F4E6B4", sky_top="#8FCCD6",
                  fog=(45, 280, 0.8), sun_colour=(1.0, 0.96, 0.88), sun_energy=3.5, sun_elevation=38.0,
                  sun_azimuth=325.0, world=1.0)
MOOD_NIGHT = dict(light=(0.55, 0.62, 1.0), shadow=(0.22, 0.2, 0.42), haze="#3A4A86", sky_top="#0B0A22",
                  fog=(8, 60, 0.88), sun_colour=(0.7, 0.8, 1.0), sun_energy=3.0, sun_elevation=32.0,
                  sun_azimuth=180.0, world=0.6, ink=(0.02, 0.02, 0.07))


# ---------------------------------------------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------------------------------------------

def V(*a):
    return Vector(a)


def deg_rot(v):
    """Euler rotation (degrees) that turns Blender +z onto direction v."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(v).normalized())
    return tuple(math.degrees(x) for x in q.to_euler('XYZ'))


def ell(a, centre, radii, colour, rot=(0, 0, 0), sides=14, rings=7, glow=False):
    """A smooth ellipsoid (a lathed sphere scaled by radii)."""
    prof = []
    n = rings * 2 + 1
    for i in range(n):
        t = 0.1 + (math.pi - 0.2) * i / (n - 1)
        prof.append((math.sin(t), -math.cos(t)))
    return a.lathe(prof, loc=centre, rot=rot, colour=colour, sides=sides, glow=glow,
                   squash=lambda bm, rng: bmesh.ops.scale(bm, vec=Vector(radii), verts=bm.verts))


def taper(a, p0, p1, r0, r1, colour, sides=8):
    """A cone-limb from p0 (radius r0) to p1 (radius r1)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    sides = max(sides, 16)   # round enough that the ink lines do not trace facets
    return a.cyl(r0, d.length, loc=(p0 + p1) / 2, rot=deg_rot(d), colour=colour, sides=sides, radius2=r1,
                 bevel=0, origin='center')


def limb(a, pts, radii, colour, joints=True, sides=8):
    for i in range(len(pts) - 1):
        taper(a, pts[i], pts[i + 1], radii[i], radii[i + 1], colour, sides)
    if joints:
        for i in range(1, len(pts) - 1):
            ell(a, pts[i], (radii[i],) * 3, colour, sides=sides, rings=3)


def sp(c, r, th, ph, push=1.0):
    """A point on an ellipsoid surface (th around z, ph from the top) and its outward normal."""
    p = Vector((r[0] * math.sin(ph) * math.cos(th), r[1] * math.sin(ph) * math.sin(th), r[2] * math.cos(ph)))
    n = Vector((p.x / r[0] ** 2, p.y / r[1] ** 2, p.z / r[2] ** 2)).normalized()
    return Vector(c) + p * push, n


def patch(a, c, r, th, ph, size, colour, push=0.97, thick=0.03):
    """A big flat colour patch on a body: a flattened ellipsoid lying on the surface."""
    p, n = sp(c, r, th, ph, push)
    return ell(a, p, (size[0], size[1], thick), colour, rot=deg_rot(n), sides=10, rings=3)


def shot_cam(name, loc, target, lens=40.0):
    cam_data = bpy.data.cameras.new(name)
    cam_data.lens = lens
    cam_data.clip_end = 3000
    cam = hp.link(bpy.data.objects.new(name, cam_data))
    cam.location = Vector(loc)
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    return cam


def orbit(name, target, dist, yaw, pitch, lens=40.0):
    return hp.camera(name, target, dist, yaw, pitch, lens)


def raw_mesh(name, verts, faces, vcol, glow=False):
    """Mesh straight from lists, vertex colours (r, g, b) per vertex, drawn with the toon (or glow) material."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for lp in me.loops:
        attr.data[lp.index].color_srgb = (*vcol[lp.vertex_index], 0.0 if glow else 1.0)
    me.materials.append(hp.glow_material() if glow else hp.toon_material())
    return hp.link(bpy.data.objects.new(name, me))


def blades(name, rng, spots, hrange, width, base, tip, lean=0.25, mid=None):
    """Grass blades: bent two-part strips, dark at the base and light at the tip. spots = [(x, y, z)]."""
    verts, faces, cols = [], [], []
    b, t = hp.col(base), hp.col(tip)
    m = hp.mix(base, tip, 0.5) if mid is None else hp.col(mid)
    for (x, y, z) in spots:
        h = rng.uniform(*hrange)
        w = width * rng.uniform(0.8, 1.2)
        yaw = rng.uniform(0, math.tau)
        d = Vector((math.cos(yaw), math.sin(yaw), 0))
        side = Vector((-d.y, d.x, 0))
        bend = d * h * lean * rng.uniform(0.2, 1.0)
        o = Vector((x, y, z - 0.03))
        i = len(verts)
        verts += [o - side * w, o + side * w,
                  o + bend * 0.45 + Vector((0, 0, h * 0.55)) - side * w * 0.6,
                  o + bend * 0.45 + Vector((0, 0, h * 0.55)) + side * w * 0.6,
                  o + bend + Vector((0, 0, h))]
        cols += [b, b, m, m, t]
        faces += [(i, i + 1, i + 3, i + 2), (i + 2, i + 3, i + 4)]
    return raw_mesh(name, verts, faces, cols)


def stars(name, rng, n, radius, colour="#F4F1FF"):
    verts, faces, cols = [], [], []
    for _ in range(n):
        d = Vector((rng.uniform(-1, 1), rng.uniform(0.15, 1), rng.uniform(0.15, 1))).normalized() * radius
        s = rng.uniform(0.5, 1.2) * radius / 330.0
        i = len(verts)
        side = Vector((1, 0, 0))
        up = Vector((0, 0, 1))
        verts += [d + side * s, d + up * s, d - side * s, d - up * s]
        faces.append((i, i + 1, i + 2, i + 3))
        cols += [hp.col(colour)] * 4
    return raw_mesh(name, verts, faces, cols, glow=True)


def ground2(name, size, cols, lumps, seed, hill=0.0, cells=90, freq=0.05):
    """A big patchy pastel ground (three colours blended by noise). Returns (object, height function)."""
    off = Vector((seed * 7.1, seed * 3.3, 0))

    def height(x, y):
        z = noise.noise(Vector((x * 0.03, y * 0.03, 0)) + off) * hill
        z += noise.noise(Vector((x * 0.11, y * 0.11, 0)) + off * 2) * lumps
        return z

    half = size / 2
    verts, faces, vc = [], [], []
    c0, c1, c2 = (hp.col(c) for c in cols)
    for j in range(cells + 1):
        for i in range(cells + 1):
            x = -half + size * i / cells
            y = -half + size * j / cells
            verts.append((x, y, height(x, y)))
            n = noise.noise(Vector((x * freq, y * freq, 0)) + off * 3)
            n2 = noise.noise(Vector((x * freq * 3.1, y * freq * 3.1, 0)) + off)
            t1 = min(1.0, max(0.0, (n + 0.25) * 1.3))
            c = tuple(c0[k] + (c1[k] - c0[k]) * t1 * 0.75 for k in range(3))
            t2 = min(1.0, max(0.0, (n2 - 0.1) * 2.2))
            vc.append(tuple(c[k] + (c2[k] - c[k]) * t2 * 0.3 for k in range(3)))
    for j in range(cells):
        for i in range(cells):
            a = j * (cells + 1) + i
            faces.append((a, a + 1, a + cells + 2, a + cells + 1))
    return raw_mesh(name, verts, faces, vc), height


def stitch(paths, out, gap=6):
    """Joins rendered PNGs side by side into one image."""
    arrs = []
    for p in paths:
        img = bpy.data.images.load(p)
        img.colorspace_settings.name = 'Non-Color'
        w, h = img.size
        a = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        arrs.append(a.reshape(h, w, 4))
        bpy.data.images.remove(img)
    hh = max(a.shape[0] for a in arrs)
    parts = []
    for k, a in enumerate(arrs):
        if a.shape[0] < hh:
            pad = np.ones((hh - a.shape[0], a.shape[1], 4), dtype=np.float32)
            a = np.concatenate([a, pad], axis=0)
        parts.append(a)
        if k < len(arrs) - 1:
            parts.append(np.ones((hh, gap, 4), dtype=np.float32) * np.array([0.16, 0.13, 0.22, 1.0], dtype=np.float32))
    full = np.concatenate(parts, axis=1)
    img = bpy.data.images.new("stitch", full.shape[1], full.shape[0], alpha=False)
    img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(full.reshape(-1))
    img.filepath_raw = out
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    print("stitched", out)


def shoot(name, cams, size, mood, fog=None):
    """Renders each camera at size, joins them into <name>.png."""
    scene = bpy.context.scene
    mood = dict(mood)
    ink = mood.pop("ink", (0.13, 0.08, 0.16))
    for ls in bpy.data.linestyles:
        ls.color = ink
    hp.set_mood(**mood)
    if fog is not None:
        hp.set_fog(*fog)
    scene.render.resolution_x, scene.render.resolution_y = size
    if len(cams) == 1:
        hp.render(cams[0], os.path.join(OUT, name + ".png"))
        return
    tmp = []
    for i, c in enumerate(cams):
        p = os.path.join(OUT, f"_{name}_{i}.png")
        hp.render(c, p)
        tmp.append(p)
    stitch(tmp, os.path.join(OUT, name + ".png"))
    for p in tmp:
        try:
            os.remove(p)
        except OSError:
            pass


# ---------------------------------------------------------------------------------------------------------------
# Palette sheet (flat emission planes: exact colours)
# ---------------------------------------------------------------------------------------------------------------

def emit_mat(name, colour):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*hp._lin(hp.col(colour)), 1.0)
    em.inputs["Strength"].default_value = 1.0
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def plane(name, cx, cy, w, h, colour):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.5)
    bmesh.ops.scale(bm, vec=Vector((w, h, 1)), verts=bm.verts)
    ob = hp.mesh_object(name, bm)
    ob.location = (cx, cy, 0)
    ob.data.materials.append(emit_mat(name, colour))
    return ob


def text(body, x, y, size, colour, align='CENTER'):
    cu = bpy.data.curves.new("t", 'FONT')
    cu.body = body
    cu.size = size
    cu.align_x = align
    ob = hp.link(bpy.data.objects.new("t", cu))
    ob.location = (x, y, 0.01)
    ob.data.materials.append(emit_mat("tx", colour))
    return ob


def render_palette():
    scene = hp.reset_scene()
    scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in [e.identifier for e in
                                                                           bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE'
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.render.use_freestyle = False
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    scene.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.new("w")
    scene.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (*hp._lin(hp.col("#F4EFE4")), 1.0)
    plane("bg", 0, 0, 40, 40, "#F4EFE4").location.z = -0.01
    top = 3.45
    for r, (label, cols) in enumerate(REGIONS):
        y = top - r * 1.28
        text(label, -6.9, y - 0.05, 0.3, INK, 'LEFT')
        for i, c in enumerate(cols):
            x = -3.6 + i * 1.3
            plane(f"sw{r}_{i}", x, y, 1.0, 0.8, c)
            text(c, x, y - 0.6, 0.17, INK)
    cam_data = bpy.data.cameras.new("pc")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = 14.6
    cam = hp.link(bpy.data.objects.new("pc", cam_data))
    cam.location = (0.2, -0.15, 10)
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, "palette.png")
    bpy.ops.render.render(write_still=True)
    print("rendered palette")


# ---------------------------------------------------------------------------------------------------------------
# Concept builders (each returns the list of scene objects it made)
# ---------------------------------------------------------------------------------------------------------------

def finish(a, ao_distance=1.0, ao=True):
    return a.build(ao=AO and ao, ao_distance=ao_distance, ao_strength=0.5)


def kiter_asset(name, s=1.0, bull=False, seed=4):
    """The Kiter: a grazer on four very long thin legs under a gas bladder. s scales it; bull adds the boss traits."""
    a = Asset(name, seed)
    rng = random.Random(seed)

    def P(x, y, z):
        return V(x * s, y * s, z * s)

    def R(x, y, z):
        return (x * s, y * s, z * s)

    body, belly, leg, bladder, tether = "#E8B796", "#F6DDC4", "#8A6BB8", "#DDEB9D", "#C9B6F0"
    if bull:
        body, belly, leg = "#D9A07E", "#EBCBAE", "#6B5BA8"
    lt = (0.11 if bull else 0.05)
    bz = 1.95 if bull else 1.78      # bladder centre height
    nk = 1.5 if bull else 1.0        # neck / head heft
    # the small body
    bw = 1.35 if bull else 1.0
    ell(a, P(0, 0, 1.05), R(0.26 * bw, 0.48, 0.22 * bw), body)
    ell(a, P(0, 0.02, 0.97), R(0.2 * bw, 0.38, 0.14 * bw), belly)
    ell(a, P(0, -0.4, 1.1), R(0.2 * bw, 0.2, 0.2 * bw), body)
    # four long thin legs with a backwards knee, and flat pads
    for sx in (-1, 1):
        for sy, spread in ((0.3, 1.5), (-0.3, 1.55)):
            hip = P(sx * 0.2, sy, 1.0)
            knee = P(sx * 0.5, sy * 1.35, 0.58)
            foot = P(sx * 0.46, sy * spread, 0.03)
            limb(a, [hip, knee, foot], [lt * s * 1.2, lt * s, lt * s * 0.7], leg, sides=8)
            ell(a, P(sx * 0.46, sy * spread, 0.02), R(0.09, 0.12, 0.03), leg, rings=3)
    # neck and gentle head
    limb(a, [P(0, 0.4, 1.12), P(0, 0.62, 1.45), P(0, 0.9, 1.62)], [0.14 * s * nk, 0.11 * s * nk, 0.1 * s * nk], body)
    hc = P(0, 1.08, 1.62)
    ell(a, hc, R(0.12 * nk, 0.2, 0.11 * nk), body, rot=(-8, 0, 0))
    ell(a, P(0, 1.27, 1.58), R(0.07 * nk, 0.09, 0.06 * nk), belly)
    for sx in (-1, 1):
        ell(a, P(sx * 0.09 * nk, 1.12, 1.68), R(0.035, 0.035, 0.035), INK, rings=3, sides=8)
        ell(a, P(sx * 0.11 * nk, 0.95, 1.7), R(0.02, 0.13, 0.04), leg, rot=(-28, 0, sx * 25), rings=3)
    # tethers and the bladder (translucent: pale veins run over the skin)
    if bull:
        for sx in (-1, 1):
            ell(a, P(sx * 0.3, -0.05, bz), R(0.36, 0.55, 0.44), bladder)
            ell(a, P(sx * 0.3, -0.05, bz + 0.4), R(0.14, 0.2, 0.06), "#C5DC7B")
        ell(a, P(0, -0.05, bz - 0.12), R(0.2, 0.4, 0.3), "#C5DC7B")
    else:
        ell(a, P(0, -0.05, bz), R(0.5, 0.56, 0.46), bladder)
        ell(a, P(0, -0.05, bz + 0.4), R(0.14, 0.18, 0.06), "#C5DC7B")
    for k in range(7):
        th = k * math.tau / 7
        for sx in ((-1, 1) if bull else (0,)):
            vc = P(sx * 0.3, -0.05, bz)
            vr = R(0.36, 0.55, 0.44) if bull else R(0.5, 0.56, 0.46)
            pts = [sp(vc, vr, th, 0.35 + 0.35 * u, 1.015)[0] for u in range(6)]
            limb(a, pts, [0.012 * s] * 6, "#F4FBC8", joints=False, sides=5)
    top = 1.2 + (0.13 if bull else 0.0)
    for sx in (-1, 1):
        for sy in (-0.3, 0.1):
            taper(a, P(sx * 0.12, sy, top), P(sx * 0.14, sy, bz - 0.4), 0.025 * s, 0.018 * s, tether, sides=6)
    ell(a, P(0, -0.05, bz - 0.5), R(0.08, 0.1, 0.05), "#C5DC7B", rings=3)
    if bull:
        # scars: pale healed slashes over the bladder and flank, a heavy crest down the neck and back
        c, r = P(0.3, -0.05, bz), R(0.36, 0.55, 0.44)
        for k, (t0, p0, t1, p1) in enumerate([(0.4, 0.5, 0.7, 1.3), (0.15, 0.8, 0.35, 1.5), (-0.25, 0.7, 0.0, 1.3)]):
            pts = [sp(c, r, t0 + (t1 - t0) * u / 4, p0 + (p1 - p0) * u / 4, 1.03)[0] for u in range(5)]
            limb(a, pts, [0.03 * s] * 5, "#FFF3D6", joints=False, sides=5)
        pts = [sp(P(0, 0, 1.05), R(0.26, 0.48, 0.22), 1.2 + 0.25 * u, 1.6 + 0.2 * u, 1.04)[0] for u in range(5)]
        limb(a, pts, [0.018 * s] * 5, "#7A4E6B", joints=False, sides=5)
        for i in range(7):
            u = i / 6.0
            base = P(0, -0.35 + 0.8 * u, 1.27 + 0.4 * u * u) if u < 0.4 else P(0, 0.4 + 0.5 * (u - 0.4), 1.18 + 0.52 * u)
            a.cyl(0.055 * s, 0.26 * s, loc=base, rot=(-12, 0, 0), colour="#E9785F", sides=6, radius2=0.0, bevel=0)
    return a


def person_asset(name="Crew1.8m"):
    """A 1.8 m box-person in mustard, for scale."""
    a = Asset(name, 2)
    for sx in (-1, 1):
        a.box((0.2, 0.22, 0.85), loc=(sx * 0.12, 0, 0), colour=MUSTARD, origin='bottom', bevel=0.01)
        a.box((0.14, 0.2, 0.62), loc=(sx * 0.36, 0, 0.88), colour=MUSTARD, origin='bottom', bevel=0.01)
    a.box((0.5, 0.28, 0.66), loc=(0, 0, 0.87), colour=MUSTARD, origin='bottom', bevel=0.01, edge=MUSTARD)
    a.box((0.26, 0.26, 0.27), loc=(0, 0, 1.55), colour=MUSTARD, origin='bottom', bevel=0.01)
    return a


def build_flats():
    rng = random.Random(11)
    g, height = ground2("FlatsGround", 360, ["#B9B65A", "#F2E3A0", "#9FD3C9"], 0.18, 5, hill=3.0, cells=120, freq=0.025)
    objs = [g]
    # stone fins
    fins = Asset("Fins", 3)
    for (x, y, h, wd, yaw) in [(-11, 20, 9.0, 2.0, 18), (8, 28, 13.0, 2.4, -25), (19, 15, 6.0, 1.7, 40),
                               (-26, 36, 11.0, 2.2, 8)]:
        z0 = height(x, y) - 0.6
        # a smooth blade of stone: wide, thin, barely tapering, with a rounded crown
        prof = []
        for i in range(13):
            u = i / 12.0
            prof.append((max(0.05, math.sqrt(max(0.0, 1 - u ** 6)) * (1 - 0.18 * u)), u * 1.05 - 0.05))
        fins.lathe(prof, loc=(x, y, z0), rot=(0, 0, yaw), colour="#D8C3C0", sides=22,
                   squash=lambda bm, r, wd=wd, h=h: bmesh.ops.scale(bm, vec=Vector((wd * 1.5, wd * 0.34, h)), verts=bm.verts))
    fo = finish(fins, 6.0)
    me = fo.data
    attr = me.color_attributes["Col"]
    base_r = hp.col("#D8C3C0")[0]
    for p in me.polygons:
        for li in p.loop_indices:
            z = me.vertices[me.loops[li].vertex_index].co.z
            s_ = math.sin(z * 1.1 + math.sin(z * 0.35) * 1.3)
            tone = "#F0DCC4" if s_ > 0.35 else ("#B9B4D6" if s_ < -0.45 else "#D8C3C0")
            ratio = attr.data[li].color_srgb[0] / base_r
            t = hp.col(tone)
            attr.data[li].color_srgb = (min(1, t[0] * ratio), min(1, t[1] * ratio), min(1, t[2] * ratio), attr.data[li].color_srgb[3])
    objs.append(fo)
    # bulbous plants
    pl = Asset("Bulbs", 6)
    pal = [("#4FA394", "#9FD3C9"), ("#6B5BA8", "#C9B6F0"), ("#E9785F", "#F2A28A"), ("#4FA394", "#F2E3A0")]
    for i in range(16):
        x = rng.uniform(-14, 16)
        y = rng.uniform(3, 26)
        z = height(x, y)
        h = rng.uniform(0.9, 2.6)
        c0, c1 = pal[i % len(pal)]
        lean = V(rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0)
        top = V(x, y, z + h) + lean
        limb(pl, [V(x, y, z - 0.1), V(x, y, z) + lean * 0.4 + V(0, 0, h * 0.5), top], [0.09, 0.07, 0.055], c1, sides=7)
        r = rng.uniform(0.35, 0.7)
        ell(pl, top + V(0, 0, r * 0.7), (r, r, r * 1.15), c0, sides=12, rings=5)
        for k in range(rng.randint(1, 3)):
            ang = rng.uniform(0, math.tau)
            rr = r * 0.55
            ell(pl, top + V(math.cos(ang) * r * 0.9, math.sin(ang) * r * 0.9, r * (0.3 + 0.3 * k)), (rr, rr, rr), c1,
                sides=9, rings=3)
    objs.append(finish(pl, 1.0))
    # grass tufts
    spots = []
    for _ in range(70):
        cx, cy = rng.uniform(-30, 30), rng.uniform(-6, 40)
        for _ in range(9):
            x, y = cx + rng.gauss(0, 0.6), cy + rng.gauss(0, 0.6)
            spots.append((x, y, height(x, y)))
    objs.append(blades("Tufts", rng, spots, (0.4, 1.0), 0.07, "#7FA24A", "#F2E3A0", lean=0.5))
    # sun, clouds and a faint second moon
    sky = Asset("SkyBits", 1)
    ell(sky, (-70, 380, 110), (16, 2, 16), "#FFF6D0", glow=True, rings=5)
    for (x, y, z, w) in [(60, 330, 95, 40), (-130, 340, 70, 30), (150, 350, 130, 36), (-20, 360, 150, 24)]:
        ell(sky, (x, y, z), (w, 4, w * 0.12), "#FFFFFF", glow=True, rings=3)
    objs.append(sky.build(ao=False))
    return objs


def build_kiter():
    g, _ = ground2("KiterGround", 160, ["#B9B65A", "#F2E3A0", "#9FD3C9"], 0.0, 2, cells=50, freq=0.12)
    rng = random.Random(3)
    spots = []
    for _ in range(45):
        cx, cy = rng.uniform(-9, 9), rng.uniform(-6, 6)
        for _ in range(6):
            spots.append((cx + rng.gauss(0, 0.4), cy + rng.gauss(0, 0.4), 0.0))
    return [g, finish(kiter_asset("Kiter"), 0.8), blades("KTufts", rng, spots, (0.15, 0.4), 0.05, "#7FA24A", "#F2E3A0")]


def chameleon_asset(name, blended, seed):
    a = Asset(name, seed)
    rng = random.Random(seed)
    if blended:
        base, pats, eye_ring = "#B9B65A", ["#F2E3A0", "#9FD3C9", "#8E8D43", "#CFCB74"], "#F2E3A0"
    else:
        base, pats, eye_ring = "#6B5BA8", ["#E9785F", "#D9825B", "#F2A28A", "#4B3E85"], "#E9785F"
    bc, br = V(0, 0, 0.4), (0.42, 1.0, 0.2)
    ell(a, bc, br, base, sides=18, rings=8)
    hc, hr = V(0, 1.05, 0.42), (0.28, 0.45, 0.16)
    ell(a, hc, hr, base, sides=14)
    ell(a, V(0, 1.42, 0.38), (0.15, 0.2, 0.09), base, sides=10, rings=4)
    # legs, splayed like a lizard's
    for sx in (-1, 1):
        for sy, fx in ((0.55, 0.12), (-0.5, -0.1)):
            hip = V(sx * 0.36, sy, 0.34)
            elb = V(sx * 0.78, sy, 0.3)
            foot = V(sx * 0.8, sy + fx, 0.04)
            limb(a, [hip, elb, foot], [0.12, 0.095, 0.075], base, sides=8)
            ell(a, V(sx * 0.82, sy + fx * 1.5, 0.03), (0.13, 0.17, 0.035), pats[0], rings=3, sides=10)
    # tail: a curl in the vertical plane
    C = V(0, -1.0, 0.93)
    pts, rads = [], []
    steps = 12
    for i in range(steps + 1):
        u = i / steps
        ang = u * 1.75 * math.pi
        r = 0.62 * (1 - 0.5 * u)
        pts.append(C + V(0, -r * math.sin(ang), -r * math.cos(ang)))
        rads.append(0.2 * (1 - u) + 0.04 * u)
    for i in range(steps):
        taper(a, pts[i], pts[i + 1], rads[i], rads[i + 1], pats[i % 2] if i % 3 == 0 else base, sides=8)
        ell(a, pts[i + 1], (rads[i + 1],) * 3, pats[(i + 1) % 2] if (i + 1) % 3 == 0 else base, rings=3, sides=8)
    # big flat skin patches
    for i in range(16):
        th = rng.uniform(0, math.tau)
        ph = rng.uniform(0.3, 1.2) if i % 2 else rng.uniform(1.7, 2.3)
        patch(a, bc, br, th, ph, (rng.uniform(0.1, 0.2), rng.uniform(0.14, 0.3)), pats[i % len(pats)])
    for i in range(5):
        patch(a, hc, hr, rng.uniform(0, math.tau), rng.uniform(0.4, 1.8), (0.08, 0.12), pats[(i + 1) % len(pats)])
    # a row of low spines along the back
    for i in range(9):
        y = -0.8 + i * 0.2
        zt = 0.4 + 0.2 * math.sqrt(max(0.0, 1 - (y / 1.0) ** 2))
        a.cyl(0.045, 0.18, loc=(0, y, zt - 0.02), rot=(-8, 0, 0), colour=pats[0], sides=6, radius2=0.0, bevel=0)
    # turret eyes on short stalks, turning on their own
    looks = {-1: V(-0.5, -0.5, 0.8), 1: V(0.6, 0.9, 0.15)}
    for sx in (-1, 1):
        base_p = V(sx * 0.16, 1.1, 0.52)
        eye_c = V(sx * 0.22, 1.1, 0.7)
        taper(a, base_p, eye_c - V(0, 0, 0.06), 0.08, 0.07, base, sides=8)
        ell(a, eye_c, (0.13, 0.13, 0.13), eye_ring, sides=12, rings=5)
        d = looks[sx].normalized()
        ell(a, eye_c + d * 0.1, (0.065, 0.065, 0.065), INK, sides=8, rings=3)
        ell(a, eye_c + V(0, 0, 0.055), (0.145, 0.145, 0.085), base, sides=12, rings=3)   # the lid
    return a


def build_chameleon():
    g, _ = ground2("ChamGround", 200, ["#B9B65A", "#F2E3A0", "#9FD3C9"], 0.0, 7, cells=60, freq=0.1)
    rng = random.Random(8)
    spots = []
    for _ in range(45):
        cx, cy = rng.uniform(-9, 9), rng.uniform(-6, 6)
        if abs(cy) < 4.4 and abs(cx) < 2.6:
            continue
        for _ in range(6):
            spots.append((cx + rng.gauss(0, 0.5), cy + rng.gauss(0, 0.5), 0.0))
    tufts = blades("CTufts", rng, spots, (0.15, 0.4), 0.05, "#7FA24A", "#F2E3A0")
    b = finish(chameleon_asset("ChamBlended", True, 5), 0.8)
    r = finish(chameleon_asset("ChamRevealed", False, 9), 0.8)
    b.location, b.rotation_euler = (0, -2.7, 0), (0, 0, math.radians(-35))
    r.location, r.rotation_euler = (0, 2.7, 0), (0, 0, math.radians(-35))
    return [g, tufts, b, r]


def build_bull():
    g, _ = ground2("BullGround", 260, ["#B9B65A", "#F2E3A0", "#9FD3C9"], 0.0, 9, cells=70, freq=0.06)
    rng = random.Random(21)
    spots = []
    for _ in range(80):
        cx, cy = rng.uniform(-14, 14), rng.uniform(-12, 12)
        for _ in range(6):
            spots.append((cx + rng.gauss(0, 0.6), cy + rng.gauss(0, 0.6), 0.0))
    tufts = blades("BTufts", rng, spots, (0.3, 0.8), 0.09, "#7FA24A", "#F2E3A0")
    bull = finish(kiter_asset("BullKiter", s=2.7, bull=True, seed=12), 2.0)
    per = finish(person_asset(), 0.5, ao=True)
    per.location = (-3.6, 1.4, 0)
    return [g, tufts, bull, per]


def stalker_asset():
    a = Asset("Stalker", 31)
    body, rim = "#1B1530", "#2E2450"
    # legs and feet
    for sx in (-1, 1):
        limb(a, [V(sx * 0.1, 0, 1.28), V(sx * 0.14, 0.14, 0.7), V(sx * 0.13, 0.02, 0.06)], [0.075, 0.055, 0.04], body, sides=7)
        ell(a, V(sx * 0.13, 0.1, 0.03), (0.05, 0.16, 0.03), body, rings=3, sides=8)
    ell(a, V(0, 0, 1.3), (0.15, 0.11, 0.1), body)
    ell(a, V(0, 0.03, 1.74), (0.17, 0.1, 0.44), body, rot=(8, 0, 0), sides=12)
    ell(a, V(0, 0.05, 1.8), (0.13, 0.04, 0.3), rim, rot=(8, 0, 0), sides=10, rings=5)
    limb(a, [V(0, 0.08, 2.12), V(0, 0.14, 2.3)], [0.06, 0.045], body, joints=False, sides=7)
    ell(a, V(0, 0.22, 2.44), (0.09, 0.17, 0.12), body, rot=(-10, 0, 0))
    for sx in (-1, 1):
        ell(a, V(sx * 0.05, 0.37, 2.47), (0.032, 0.02, 0.032), "#FF7A5C", glow=True, rings=3, sides=8)
    # the long arms and fingers
    for sx in (-1, 1):
        sh, el, wr = V(sx * 0.2, 0.02, 2.06), V(sx * 0.46, 0.12, 1.36), V(sx * 0.42, 0.3, 0.7)
        limb(a, [sh, el, wr, V(sx * 0.38, 0.36, 0.4)], [0.06, 0.045, 0.035, 0.03], body, sides=7)
        for k in range(3):
            fx = sx * (0.35 + 0.03 * k)
            limb(a, [V(fx, 0.39, 0.4), V(fx + sx * 0.01, 0.43 + 0.02 * k, 0.2), V(fx + sx * 0.01, 0.45 + 0.03 * k, 0.04)],
                 [0.016, 0.012, 0.008], body, joints=False, sides=5)
    # a few dorsal spines
    for i in range(6):
        z = 1.5 + i * 0.13
        a.cyl(0.03, 0.2, loc=(0, -0.08 - 0.01 * i, z), rot=(-70, 0, 0), colour=rim, sides=5, radius2=0.0, bevel=0)
    return a


def build_stalker():
    rng = random.Random(41)
    g, height = ground2("NightGround", 300, ["#1F3A55", "#2C5F70", "#3A4A86"], 0.1, 4, hill=1.0, cells=90, freq=0.09)
    st = finish(stalker_asset(), 1.0)
    st.location = (0.0, 8.0, height(0, 8.0))
    st.rotation_euler = (0, 0, math.radians(190))   # facing the camera, a little turned
    spots = []
    # tall grass: a band in front that hides its legs, loose clumps beside and behind
    for _ in range(170):
        x, y = rng.uniform(-3.2, 3.2), rng.uniform(5.2, 7.4)
        spots.append((x, y, height(x, y)))
    for _ in range(26):
        cx, cy = rng.choice([-1, 1]) * rng.uniform(1.2, 6), rng.uniform(2.5, 14)
        for _ in range(7):
            x, y = cx + rng.gauss(0, 0.45), cy + rng.gauss(0, 0.45)
            spots.append((x, y, height(x, y)))
    grass = blades("NightGrass", rng, spots, (0.9, 1.7), 0.06, "#1A3047", "#7FB6C8", lean=0.35, mid="#2C5F70")
    back = [(rng.gauss(0, 1.2), rng.uniform(8.8, 9.8)) for _ in range(30)]
    grass2 = blades("NightGrassBack", rng, [(x, y, height(x, y)) for x, y in back], (0.7, 1.2), 0.06,
                    "#1A3047", "#7FB6C8", lean=0.35, mid="#2C5F70")
    sky = Asset("NightSky", 1)
    ell(sky, (-90, 330, 120), (16, 2, 16), "#EEF1FF", glow=True, rings=5)
    moon = sky.build(ao=False)
    return [g, st, grass, grass2, moon, stars("Stars", rng, 60, 700)]


def build_buggy():
    a = Asset("Buggy", 51)
    TYRE, BRASS = "#2B2A2C", "#B88A3A"
    ST = "#3A3330"
    # chassis, tub, hood
    a.box((1.3, 4.5, 0.14), loc=(0, -0.25, 0.42), colour=ST, bevel=0.02)
    a.box((1.5, 1.9, 0.42), loc=(0, 0.0, 0.64), colour=MUSTARD, bevel=0.04, edge=CREAM)
    a.box((1.46, 0.95, 0.5), loc=(0, 1.42, 0.68), colour=MUSTARD, bevel=0.05, edge=CREAM)
    a.box((0.3, 0.9, 0.02), loc=(0, 1.42, 0.95), colour=CREAM, bevel=0.0)
    a.box((1.0, 0.06, 0.3), loc=(0, 1.92, 0.68), colour=CREAM, bevel=0.015)
    for k in range(5):
        a.box((0.03, 0.07, 0.22), loc=(-0.36 + k * 0.18, 1.93, 0.68), colour=WALNUT, bevel=0.0)
    for sx in (-1, 1):
        a.cyl(0.19, 0.08, loc=(sx * 0.46, 1.9, 0.78), rot=(-90, 0, 0), colour=BRASS, sides=16, origin='center', bevel=0.01)
        a.cyl(0.14, 0.12, loc=(sx * 0.46, 1.93, 0.78), rot=(-90, 0, 0), colour="#FFE9A8", sides=16, origin='center', glow=True, bevel=0)
        # side trim: cream band over a burnt orange band
        a.box((0.04, 1.9, 0.09), loc=(sx * 0.775, 0.0, 0.68), colour=CREAM, bevel=0.005)
        a.box((0.04, 1.9, 0.06), loc=(sx * 0.775, 0.0, 0.56), colour=ORANGE, bevel=0.005)
        a.box((0.04, 0.95, 0.09), loc=(sx * 0.745, 1.42, 0.7), colour=CREAM, bevel=0.005)
    a.box((1.8, 0.14, 0.14), loc=(0, 2.04, 0.42), colour=BRASS, bevel=0.03)
    a.box((1.8, 0.14, 0.14), loc=(0, -2.52, 0.42), colour=BRASS, bevel=0.03)
    # dash and seats
    a.box((1.3, 0.22, 0.3), loc=(0, 0.88, 0.98), colour=TEAL, bevel=0.03)
    for sx in (-1, 1):
        for sy, tilt in ((0.28, 8), (-0.5, 8)):
            a.box((0.52, 0.5, 0.14), loc=(sx * 0.36, sy, 0.94), colour=TEAL, bevel=0.04, edge=CREAM)
            a.box((0.52, 0.1, 0.56), loc=(sx * 0.36, sy - 0.27, 1.2), rot=(-tilt, 0, 0), colour=TEAL, bevel=0.04, edge=CREAM)
    # the chunky roll cage
    cage = CREAM
    for y in (0.86, -0.9):
        for sx in (-1, 1):
            a.beam((sx * 0.72, y, 0.84), (sx * 0.72, y, 1.78), 0.1, colour=cage, kind='pipe', sides=8)
        a.beam((-0.72, y, 1.78), (0.72, y, 1.78), 0.1, colour=cage, kind='pipe', sides=8)
    for sx in (-1, 1):
        a.beam((sx * 0.72, 0.86, 1.78), (sx * 0.72, -0.9, 1.78), 0.1, colour=cage, kind='pipe', sides=8)
        a.beam((sx * 0.72, -0.9, 0.9), (sx * 0.72, 0.0, 1.78), 0.07, colour=cage, kind='pipe', sides=8)
        a.beam((sx * 0.72, 0.86, 1.78), (sx * 0.72, 1.1, 1.0), 0.07, colour=cage, kind='pipe', sides=8)
    a.beam((-0.72, -0.9, 1.35), (0.72, -0.9, 1.35), 0.07, colour=cage, kind='pipe', sides=8)
    a.box((1.6, 2.0, 0.05), loc=(0, -0.02, 1.86), colour=MUSTARD, bevel=0.02, edge=CREAM)
    for sx in (-1, 1):
        a.cyl(0.09, 0.1, loc=(sx * 0.4, 0.88, 1.92), rot=(-90, 0, 0), colour=BRASS, sides=14, origin='center', bevel=0.005)
        a.cyl(0.07, 0.1, loc=(sx * 0.4, 0.93, 1.92), rot=(-90, 0, 0), colour="#FFE9A8", sides=14, origin='center', glow=True, bevel=0)
    # flat cargo bed with walnut rails
    a.box((1.5, 1.5, 0.1), loc=(0, -1.7, 0.78), colour=WALNUT, bevel=0.015)
    for k in range(6):
        a.box((0.01, 1.4, 0.101), loc=(-0.6 + k * 0.24, -1.7, 0.785), colour="#43291A", bevel=0.0)
    for sx in (-1, 1):
        a.box((0.07, 1.5, 0.07), loc=(sx * 0.72, -1.7, 1.12), colour=WALNUT, bevel=0.015)
        for sy in (-0.95, -1.7, -2.45):
            a.box((0.09, 0.09, 0.34), loc=(sx * 0.72, sy, 0.95), colour=WALNUT, bevel=0.015)
        a.box((0.04, 1.4, 0.2), loc=(sx * 0.76, -1.7, 0.92), colour=MUSTARD, bevel=0.01)
    a.box((1.5, 0.07, 0.07), loc=(0, -2.45, 1.12), colour=WALNUT, bevel=0.015)
    a.box((1.5, 0.04, 0.2), loc=(0, -2.49, 0.92), colour=MUSTARD, bevel=0.01)
    a.box((0.45, 0.3, 0.3), loc=(-0.38, -2.0, 1.0), colour=ORANGE, bevel=0.03, edge=CREAM)   # a tool crate
    a.cyl(0.14, 0.4, loc=(0.4, -1.3, 0.83), colour=TEAL, sides=12, bevel=0.01)             # a canister
    # axles, fenders, wheels
    a.beam((-0.85, 1.35, 0.38), (0.85, 1.35, 0.38), 0.1, colour=ST, kind='pipe', sides=8)
    a.beam((-0.85, -1.45, 0.38), (0.85, -1.45, 0.38), 0.1, colour=ST, kind='pipe', sides=8)
    for sx in (-1, 1):
        for y in (1.35, -1.45):
            a.box((0.42, 0.95, 0.06), loc=(sx * 0.92, y, 0.9), colour=MUSTARD, bevel=0.02, edge=CREAM)
            a.cyl(0.38, 0.3, loc=(sx * 0.93, y, 0.38), rot=(0, 90, 0), colour=TYRE, sides=18, origin='center', bevel=0.03)
            a.cyl(0.2, 0.34, loc=(sx * 0.93, y, 0.38), rot=(0, 90, 0), colour=CREAM, sides=14, origin='center', bevel=0.01)
            a.cyl(0.07, 0.38, loc=(sx * 0.93, y, 0.38), rot=(0, 90, 0), colour=BRASS, sides=8, origin='center', bevel=0.0)
            for k in range(12):
                ang = k * 30.0
                yy = y + 0.4 * math.sin(math.radians(ang))
                zz = 0.38 + 0.4 * math.cos(math.radians(ang))
                a.box((0.3, 0.1, 0.09), loc=(sx * 0.93, yy, zz), rot=(-ang, 0, 0), colour=TYRE, bevel=0.01)
    ob = finish(a, 1.2)
    g, _ = ground2("BuggyGround", 120, ["#B9B65A", "#F2E3A0", "#9FD3C9"], 0.0, 12, cells=40, freq=0.15)
    return [g, ob]


# ---------------------------------------------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------------------------------------------

def solo(own, everything):
    keep = set(id(o) for o in own)
    for o in everything:
        o.hide_render = id(o) not in keep


def main():
    os.makedirs(OUT, exist_ok=True)
    if wanted("palette"):
        render_palette()
    builders = {"flats_mood": build_flats, "kiter": build_kiter, "chameleon": build_chameleon,
                "bull_kiter": build_bull, "stalker": build_stalker, "buggy": build_buggy}
    todo = [n for n in builders if wanted(n)]
    if not todo:
        return
    hp.reset_scene()
    made = {}
    for n in todo:
        print("building", n)
        made[n] = builders[n]()
    print(f"[z-fight] unresolved pairs: {Asset.issues}")
    hp.setup_look(lines=True, line_px=1.8)
    everything = [o for objs in made.values() for o in objs]
    # the ground carries no ink lines (they would trace every swell of the hills)
    noink = bpy.data.collections.new("NoInk")
    bpy.context.scene.collection.children.link(noink)
    for o in everything:
        if o.name.endswith("Ground"):
            for c in list(o.users_collection):
                c.objects.unlink(o)
            noink.objects.link(o)
    ls = bpy.context.scene.view_layers[0].freestyle_settings.linesets[0]
    ls.select_by_collection = True
    ls.collection = noink
    ls.collection_negation = 'EXCLUSIVE'

    for n in todo:
        solo(made[n], everything)
        for o in made[n]:
            if o.name.startswith("Stars"):
                o.hide_render = False
        if n == "flats_mood":
            cam = shot_cam("Cam", (-2, -14, 3.0), (0, 40, 11.0), 30)
            shoot(n, [cam], (1600, 900), MOOD_FLATS, fog=(60, 340, 0.85))
        elif n == "kiter":
            t = V(0, 0, 1.15)
            cams = [orbit("front", t, 5.6, 180, 6, 50), orbit("side", t, 5.6, 90, 6, 50), orbit("q", t, 5.6, 145, 10, 50)]
            shoot(n, cams, (800, 900), MOOD_FLATS, fog=(40, 300, 0.7))
        elif n == "chameleon":
            cam = orbit("c", V(0, 0.9, 0.5), 8.6, 96, 20, 36)
            shoot(n, [cam], (1600, 900), MOOD_FLATS, fog=(50, 300, 0.7))
        elif n == "bull_kiter":
            t = V(-0.5, 0, 3.0)
            cams = [orbit("q", t, 15.5, 140, 8, 40), orbit("side", t, 15.5, 90, 4, 40)]
            shoot(n, cams, (1000, 900), MOOD_FLATS, fog=(60, 400, 0.7))
        elif n == "stalker":
            cam = shot_cam("Cam", (1.0, 1.3, 1.25), (0, 8, 1.5), 30)
            shoot(n, [cam], (1600, 900), MOOD_NIGHT, fog=(7, 60, 0.88))
        elif n == "buggy":
            t = V(0, -0.2, 0.9)
            cams = [orbit("front", t, 8.2, 148, 14, 42), orbit("rear", t, 8.2, 32, 14, 42)]
            shoot(n, cams, (1000, 800), MOOD_FLATS, fog=(40, 300, 0.7))


main()
