"""
Notary: the Tallow & Sons company-issue .38 sidearm (docs/NAMES.md), a chunky pressed-steel service pistol.
Real-world feel: a Makarov / CZ-52 / Hi-Power cross with a toolbox finish: serrated slide, exposed spur hammer,
lanyard ring, T&S stamped serial, an orange company-property stripe, bakelite grip panels with screws, worn bluing
gone silver on the edges, a little dried grime.

  blender -b -P tools/blender/weapon_notary.py -- [plain] [noao] [norender] [shots=a,b] [out=<dir>] [export | export=<path.fbx>]

Default: the horror-layer version (docs/art/HORROR-LAYER.md as narrowed by docs/WORLD-BIBLE.md section 5), renders in
docs/art/renders/horror/weapons/pistol/: hardened tallow packed in some slide serrations and the hammer's spur notches
(from the carcass work) with stubby drips run out of them, an intact Mr. Wick sticker over the left grip medallion, a
cheerful SMILE! sticker on the dust cover, a previous owner's CREW 6 dog tag on the lanyard ring. No handprints, no
tally marks. 'plain' builds the pre-horror pistol exactly (renders in docs/art/renders/weapons/notary/).

Objects (Blender axes: x right, y forward = the barrel, z up; the game reads Blender (x, y, z) as Unity (x, z, y),
so the barrel points along Unity +Z, the right side is Unity +X):
  Frame      origin at the grip centre (where the hand holds it); the frame, barrel, trigger, grip panels,
             slide stop, pins and the lanyard ring
    Slide    origin AT THE FRAME ORIGIN (local position 0 at rest), so the game's existing animation
             (slide.localPosition = (0, 0, -0.035 * s)) cycles it straight back
    Hammer   origin at its pivot pin; modelled cocked. Rotating it about local X (Unity -X) tips it further
             back; about 38 degrees clears the slide at full travel
    Magazine origin at the bottom of the grip (the middle of the magazine well mouth); slides out along
             the grip axis, Unity direction (0, -0.966, -0.259) in Frame space (15 degree grip angle)
    Muzzle   empty at the barrel exit, pointing forward (Unity +Z)
    EjectPort empty at the ejection port on the right side of the slide
No object is rotated: every part keeps identity rotation, so local axes are the Frame's axes.

Renders go to docs/art/renders/weapons/notary/ (with the .blend). FBX only with 'export' (to
HazardPay/My project/Assets/_Project/Art/Models/Weapons/notary.fbx) or 'export=<path>'.
"""
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector, noise  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "docs", "art", "renders", "weapons", "notary")
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Weapons", "notary.fbx")
FONTS = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "UI", "Fonts")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS
SHOTS = next((a[6:].split(",") for a in ARGS if a.startswith("shots=")), None)   # render only these views
HORROR = "plain" not in ARGS
OLD_OUT = OUT
if HORROR:
    OUT = os.path.join(ROOT, "docs", "art", "renders", "horror", "weapons", "pistol")
OUT = next((os.path.abspath(a[4:]) for a in ARGS if a.startswith("out=")), OUT)
if HORROR:
    import weapon_horror as wh  # noqa: E402


def want(name):
    return SHOTS is None or name in SHOTS

# Finish colours (palette shades): blued steel, its silvered wear, bakelite, brass.
hp.PALETTE.setdefault("Glove", "#4A4541")
BLUED = hp.col("Gunmetal")                           # the slide
FRAME_BLUE = hp.shade("Gunmetal", 0.86)               # the frame a shade darker, so slide and frame read apart
WORN = hp.mix("Steel", "CompanyWhite", 0.38)         # bare steel where the bluing is handled off
EDGE = hp.mix("Gunmetal", "Steel", 0.65)             # ordinary edges: lighter than the flats, not yet bare
BAKELITE = hp.mix("OxideDark", "Rust", 0.2)
BAKELITE_EDGE = hp.mix("OxideDark", "RustLight", 0.45)
BRASS = hp.mix("YardYellow", "RustLight", 0.25)
GRIME = hp.mix("Grime", "Dust", 0.25)

B = 0.0012           # bevel width (1.2 mm: at 0.4 m in first person that is about 2 px, enough to catch light)

# ---------------------------------------------------------------------------------------------------------------
# Layout (gun space: bore axis at z = 0, slide rear face at y = 0)
# ---------------------------------------------------------------------------------------------------------------

SW = 0.0165          # slide half width (33 mm: chunky, reads in first person)
FW = 0.0148          # frame half width (29.6 mm)
SLIDE_TOP, SLIDE_BOT, SLIDE_FRONT = 0.021, -0.011, 0.188
FRAME_TOP = -0.0115  # 0.5 mm under the slide: a visible seam, never a shared face
GRIP_ANGLE = math.radians(15)
AX = Vector((0.0, math.sin(GRIP_ANGLE), math.cos(GRIP_ANGLE)))     # up the grip
FX = Vector((0.0, math.cos(GRIP_ANGLE), -math.sin(GRIP_ANGLE)))    # forward across the grip
GRIP_LEN, GRIP_DEPTH = 0.090, 0.034
B0 = Vector((0.0, -0.012, -0.022))                                 # top of the backstrap
B1 = B0 - AX * GRIP_LEN                                            # heel


def gp(u, v, x=0.0):
    """Grip space -> gun space: u forward across the grip (0 = backstrap), v up the grip (0 = base)."""
    return Vector((x, 0, 0)) + B1 + FX * u + AX * v


GRIP_M = Matrix(((1, 0, 0, 0), (0, FX.y, AX.y, B1.y), (0, FX.z, AX.z, B1.z), (0, 0, 0, 1)))   # (x, u, v) -> gun
CENTRE = gp(GRIP_DEPTH / 2, GRIP_LEN / 2)       # Frame origin: where the hand holds it
MAG_PIVOT = gp(GRIP_DEPTH / 2, 0.0)             # Magazine origin: the well mouth
HAMMER_PIVOT = Vector((0.0, -0.0075, -0.0185))
HAMMER_COCK = 40.0                              # degrees back from upright, the rest pose
PORT_X = 0.0055                                  # the ejection port floor (the chamber hood shows there)
MUZZLE = Vector((0.0, 0.1905, 0.0))
EJECT = Vector((SW, 0.089, 0.0115))
SLIDE_TRAVEL = 0.035
HAMMER_CLEAR = 50.0                             # extra degrees back that clear the slide at full travel
FP_GRIP = (0.12, -0.18, 0.30)                   # suggested first-person grip position, Unity camera-local
FP_YAW = -9.0                                   # and yaw (degrees, Unity): the muzzle turned in a touch


# ---------------------------------------------------------------------------------------------------------------
# Geometry helpers
# ---------------------------------------------------------------------------------------------------------------

def _mk(a, bm, colour, edge=None, bevel=B, smooth=False, angle=40, matrix=None):
    return a._finish(bm, matrix or Matrix.Identity(4), colour, edge, bevel, 1, 0.0, smooth, False, angle, 0)


def extrude(prof, a0, a1, axis='x'):
    """A bmesh solid: a 2D outline extruded along an axis. axis 'x': outline in (y, z); 'y': (x, z); 'z': (x, y)."""
    bm = bmesh.new()

    def P(p, s):
        if axis == 'x':
            return (s, p[0], p[1])
        if axis == 'y':
            return (p[0], s, p[1])
        return (p[0], p[1], s)
    lo = [bm.verts.new(P(p, a0)) for p in prof]
    hi = [bm.verts.new(P(p, a1)) for p in prof]
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    n = len(prof)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cube(lo, hi):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    lo, hi = Vector(lo), Vector(hi)
    for v in bm.verts:
        v.co = Vector((lo.x if v.co.x < 0 else hi.x, lo.y if v.co.y < 0 else hi.y, lo.z if v.co.z < 0 else hi.z))
    return bm


def cylinder(r, p0, p1, sides=12, r1=None):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r,
                          radius2=r if r1 is None else r1, depth=d.length)
    m = Matrix.Translation((p0 + p1) / 2) @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return bm


def ring(profile, sides, matrix):
    """Spins a CLOSED (radius, z) outline around Z with no caps (a tube or a ring), then places it."""
    bm = bmesh.new()
    rings = []
    for s in range(sides):
        ang = 2 * math.pi * (s + 0.5) / sides
        rings.append([bm.verts.new((math.cos(ang) * r, math.sin(ang) * r, z)) for r, z in profile])
    m = len(profile)
    for s in range(sides):
        t = (s + 1) % sides
        for k in range(m):
            l = (k + 1) % m
            bm.faces.new((rings[s][k], rings[t][k], rings[t][l], rings[s][l]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
    return bm


def tube(path, radii, sides=8):
    """A round tube along a path (fingers, the sleeve), closed at both ends."""
    path = [Vector(p) for p in path]
    rings, side = [], None
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            side = (side - t * side.dot(t)).normalized()
        up = side.cross(t)
        rings.append([p + (side * math.cos(2 * math.pi * k / sides) + up * math.sin(2 * math.pi * k / sides)) * radii[i]
                      for k in range(sides)])
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    for k in range(len(vs) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((vs[k][i], vs[k][j], vs[k + 1][j], vs[k + 1][i]))
    bm.faces.new(list(reversed(vs[0])))
    bm.faces.new(vs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bisect(bm, co, no):
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(co), plane_no=Vector(no))


def prebevel(bm, width, angle):
    """Bevels a solid before it is cut (same settings as the toolkit: bevel faces get material 1 = worn edge colour),
    so later boolean cuts stay sharp and cheap."""
    me = bpy.data.meshes.new("_bev")
    bm.to_mesh(me)
    bm.free()
    ob = hp.link(bpy.data.objects.new("_bev", me))
    me.materials.append(None)
    me.materials.append(None)
    m = ob.modifiers.new("Bevel", 'BEVEL')
    m.width = width
    m.segments = 1
    m.limit_method = 'ANGLE'
    m.angle_limit = math.radians(angle)
    m.material = 1
    m.use_clamp_overlap = True
    hp.apply_modifiers(ob)
    out = bmesh.new()
    out.from_mesh(ob.data)
    d = ob.data
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(d)
    return out


def boolean(bm, cutters, op='DIFFERENCE'):
    """Runs Blender's exact boolean on a bmesh (cuts, pockets, holes; or a union) and returns the result."""
    me = bpy.data.meshes.new("_bool")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(None)               # keep the bevel faces' material index (1) through the cut
    me.materials.append(None)
    ob = hp.link(bpy.data.objects.new("_bool", me))
    temp = []
    for cb in cutters:
        cm = bpy.data.meshes.new("_cutter")
        cb.to_mesh(cm)
        cb.free()
        co = hp.link(bpy.data.objects.new("_cutter", cm))
        temp.append(co)
        m = ob.modifiers.new("Bool", 'BOOLEAN')
        m.operation = op
        m.object = co
        try:
            m.solver = 'EXACT'
        except TypeError:
            pass
    hp.apply_modifiers(ob)
    out = bmesh.new()
    out.from_mesh(ob.data)
    for o in temp + [ob]:
        d = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(d)
    return out


_fonts = {}


def text(s, font, cap, origin, right, up, lift=0.00015):
    """Stamped or painted lettering: flat glyphs (one-sided, cheap) lying 'lift' off a surface (origin on it,
    facing right x up). Each triangle is a sliver of a letter, far smaller than the audit's 4 mm overlap limit."""
    if font not in _fonts:
        _fonts[font] = bpy.data.fonts.load(os.path.join(FONTS, font))
    cu = bpy.data.curves.new("_txt", 'FONT')
    cu.body = s
    cu.font = _fonts[font]
    cu.size = cap / 0.7
    cu.resolution_u = 1
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    ob = hp.link(bpy.data.objects.new("_txt", cu))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(10), verts=bm.verts[:], edges=bm.edges[:])
    r, u = Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    m = Matrix(((r.x, u.x, n.x, 0), (r.y, u.y, n.y, 0), (r.z, u.z, n.z, 0), (0, 0, 0, 1)))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(origin) + n * lift) @ m, verts=bm.verts)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    return bm


def paint(ob, colour, test):
    """Recolours the faces of a part where test(centre, normal) is true (flat colour blocks, cel style)."""
    attr = ob.data.color_attributes["Col"]
    c = hp.col(colour)
    for p in ob.data.polygons:
        if test(p.center, p.normal):
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, 1.0)


def is_colour(ob, p, colour, tol=0.02):
    c = ob.data.color_attributes["Col"].data[p.loop_indices[0]].color_srgb
    k = hp.col(colour)
    return all(abs(c[i] - k[i]) < tol for i in range(3))


# ---------------------------------------------------------------------------------------------------------------
# Horror layer (docs/art/HORROR-LAYER.md); only built without 'plain'
# ---------------------------------------------------------------------------------------------------------------

STATS = {}
NEW = {}                 # group name -> indices of the horror parts (for the moving-parts clearance check)


def lifted(polys, origin, right, up, lift=0.00015):
    """Flat glyph/scratch polygons lying 'lift' off a surface (like the gun's other stamped markings): triangulated
    flat in millimetres (bmesh's ear clipping needs face normals and sane sizes), then placed."""
    o, r, u = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    bm = bmesh.new()
    for poly in polys:
        bm.faces.new([bm.verts.new((px * 1000.0, py * 1000.0, 0.0)) for px, py in wh.ccw(poly)])
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for v in bm.verts:
        v.co = o + r * (v.co.x / 1000.0) + u * (v.co.y / 1000.0) + n * lift
    return bm


PACKED = {-1: (1, 2, 4), 1: (0, 3, 5)}                  # serration grooves packed with hardened tallow
SLIDE_DRIPS = [(-1, 0.0126, 0.0040), (-1, 0.0172, 0.0032)]


def tallow_part(a, bm, seed, base=None):
    ob = _mk(a, bm, wh.AGED, bevel=0.0)
    wh.paint_tallow(ob, seed=seed, base=base or wh.AGED, scale=0.6, low_axis=(0, 0, -1))
    return ob


def build_slide_tallow(a):
    """Fat run out of the packed serrations: stubby drips down the flank, their beads hanging off the slide's
    lower edge (outside the frame, which is narrower: they clear it and the slide stop at full travel)."""
    for k, (side, y, length) in enumerate(SLIDE_DRIPS):
        tallow_part(a, wh.drip((side * SW, y, -0.0080), (0, 0, -1), (side, 0, 0), length, 0.0022, 0.0007, bead=1.45,
                               sink=0.0004, arc=2, short=True), seed=20 + k, base=wh.FRESH if k % 2 else wh.AGED)


def build_ear_tallow(a):
    """Tallow run down the frame's rear ears either side of the hammer, onto the top of the backstrap."""
    for k, x in enumerate((-0.0089, 0.0086)):
        top = Vector((x, -0.0138, -0.0129))
        bot = Vector((x, -0.0121, -0.0212 + 0.0008 * k))
        d = bot - top
        n = Vector((0.0, -d.normalized().z, d.normalized().y))
        if n.y > 0:
            n = -n
        tallow_part(a, wh.drip(top, d, n, d.length, 0.0026, 0.0008, bead=1.45, sink=0.0005, arc=2, short=True),
                    seed=30 + k, base=wh.AGED if k else wh.FRESH)


# The Mr. Wick sticker on the left grip panel, over the company medallion: intact and cheerful (player gear).
STICKER_D = 0.0142
STICKER_COLOURS = wh.WICK_COLOURS if HORROR else {}


def sticker_layers():
    return [([(x * STICKER_D, y * STICKER_D) for x, y in pts], key) for pts, key in wh.wick_layers(n=14)]


def sticker_frame(x_out, centre):
    """Left panel: s = -FX (the viewer's right), t = AX (up the grip), h = -X (out of the panel)."""
    s, t, h = -FX, AX, Vector((-1.0, 0.0, 0.0))
    return Matrix(((s.x, t.x, h.x, x_out), (s.y, t.y, h.y, centre.y), (s.z, t.z, h.z, centre.z), (0, 0, 0, 1)))


# A cheerful SMILE! sticker on the frame's left dust cover (intact: player gear is not a desperate place).
SMILE_C = (0.1125, -0.0186)
SMILE_COLOURS = {"bg": "#EFE3C4", "text": "TallowOrange", "side": "#D9D1BF"}


def smile_layers():
    w, h = 0.0300, 0.0086
    L = [([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], "bg")]
    polys, _ = wh.text_polys("SMILE!", 0.0050, gap=0.8, centre=(0.0004, 0.0))
    L += [(p, "text") for p in polys]
    return L


def smile_frame():
    return Matrix(((0, 0, -1, -FW), (-1, 0, 0, SMILE_C[0]), (0, 1, 0, SMILE_C[1]), (0, 0, 0, 1)))


def build_dog_tag(a):
    """A previous owner's dog tag on a short ball chain from the lanyard ring, hanging straight down behind the
    heel (well clear of the magazine's path), stamped CREW 6."""
    heel = gp(-0.0005, 0.0045)
    rc = Vector((0, heel.y - 0.0105, heel.z - 0.0042))
    th = math.radians(205)
    p0 = rc + Vector((0, math.cos(th), math.sin(th))) * 0.0058             # on the ring's wire, rear and low
    top = p0 + Vector((0, -0.0022, -0.0072))                                 # the tag's top edge centre
    W, H, C, T = 0.0135, 0.0230, 0.0026, 0.0003
    centre = top + Vector((0, 0, -H / 2 + 0.0004))
    # Ball chain: four beads from the ring to the tag.
    for k in range(4):
        b = p0.lerp(top, (k + 0.5) / 4.0)
        bm = bmesh.new()
        r = 0.00082
        vs = [bm.verts.new(b + Vector(d) * r) for d in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1),
                                                         (0, 0, -1))]
        for i, j, kk in ((0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)):
            bm.faces.new((vs[i], vs[j], vs[kk]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        _mk(a, bm, hp.mix("Steel", "CompanyWhite", 0.3), bevel=0.0)
    # The tag: a rounded steel plate in the YZ plane; the stamped side faces left (-X).
    pts = [(-W / 2 + C, -H / 2), (W / 2 - C, -H / 2), (W / 2, -H / 2 + C), (W / 2, H / 2 - C), (W / 2 - C, H / 2),
           (-W / 2 + C, H / 2), (-W / 2, H / 2 - C), (-W / 2, -H / 2 + C)]
    prof = [(centre.y - s, centre.z + t) for s, t in pts]                    # s runs toward -Y (the viewer's right)
    tag = _mk(a, extrude(prof, -T, T, 'x'), hp.mix("Steel", "CompanyWhite", 0.38), hp.mix("Steel", "CompanyWhite", 0.6),
              bevel=0.0)
    # Stamped letters (dark with grime), flat glyphs 0.15 mm off the face like the gun's other markings.
    polys, _ = wh.text_polys("CREW 6", 0.0028, gap=0.7, centre=(0.0, 0.0030))
    bm = bmesh.new()
    for poly in polys:
        bm.faces.new([bm.verts.new((px * 1000.0, py * 1000.0, 0.0)) for px, py in poly])
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for v in bm.verts:
        s, t = v.co.x / 1000.0, v.co.y / 1000.0
        v.co = Vector((-T - 0.00015, centre.y - s, centre.z + t))
    for f in bm.faces:
        f.normal_update()
        if f.normal.x > 0:
            f.normal_flip()
    _mk(a, bm, hp.mix("Grime", "Steel", 0.25), bevel=0.0)
    global TAG_CENTRE
    TAG_CENTRE = centre
    return centre


TAG_CENTRE = Vector((0, -0.03, -0.11))


def clearance_check(a, groups):
    """Moves the slide, hammer and magazine through their full travel and counts triangle intersections between
    the horror parts and anything they could meet. Every count must be 0."""
    from mathutils.bvhtree import BVHTree

    def tree(idx, m=None):
        vs, fs = [], []
        for i in idx:
            me = a.parts[i].data
            o = len(vs)
            vs += [(m @ v.co) if m is not None else v.co.copy() for v in me.vertices]
            fs += [tuple(o + j for j in p.vertices) for p in me.polygons]
        return BVHTree.FromPolygons(vs, fs) if fs else None

    rng = {name: list(range(n0, n1)) for name, n0, n1 in groups}
    new = {name: [i for i in rng[name] if i in NEW.get(name, ())] for name in rng}
    old = {name: [i for i in rng[name] if i not in NEW.get(name, ())] for name in rng}
    hits = {}

    def count(key, t1, t2):
        if t1 is None or t2 is None:
            return
        hits[key] = max(hits.get(key, 0), len(t1.overlap(t2)))

    frame_new, frame_all = tree(new["Frame"]), tree(rng["Frame"])
    for k in range(11):
        f = k / 10.0
        ms = Matrix.Translation((0, -SLIDE_TRAVEL * f, 0))
        mh = (Matrix.Translation(HAMMER_PIVOT) @ Matrix.Rotation(math.radians(HAMMER_CLEAR * f), 4, 'X')
              @ Matrix.Translation(-HAMMER_PIVOT))
        mm = Matrix.Translation(-AX * (0.10 * f))
        count("slide drips vs frame", tree(new["Slide"], ms), frame_all)
        count("slide vs frame tallow/tag", tree(rng["Slide"], ms), frame_new)
        count("hammer vs frame tallow/tag", tree(rng["Hammer"], mh), frame_new)
        count("hammer vs slide drips", tree(rng["Hammer"], mh), tree(new["Slide"], ms))
        count("magazine vs frame tallow/tag", tree(rng["Magazine"], mm), frame_new)
    for key, n in hits.items():
        print(f"[clearance] {key}: {n} intersecting triangle pairs over the full travel")
    return sum(hits.values())


# ---------------------------------------------------------------------------------------------------------------
# Parts
# ---------------------------------------------------------------------------------------------------------------

def build_slide(a):
    prof = [(0.0, SLIDE_BOT), (0.183, SLIDE_BOT), (SLIDE_FRONT, -0.0085), (SLIDE_FRONT, 0.016), (0.1835, SLIDE_TOP),
            (0.004, SLIDE_TOP), (0.0, 0.0175)]
    bm = extrude(prof, -SW, SW, 'x')
    # Edges for the upper chamfers and the painted company stripe (flush paint: no decal layer to z-fight).
    bisect(bm, (0, 0, 0.0125), (0, 0, 1))
    for y in (0.050, 0.168):
        bisect(bm, (0, y, 0), (0, 1, 0))
    for z in (-0.0085, -0.0015):           # stripe edges only between its ends (keeps the serrations clean)
        mid = [f for f in bm.faces if 0.050 < f.calc_center_median().y < 0.168]
        geom = list({v for f in mid for v in f.verts}) + list({e for f in mid for e in f.edges}) + mid
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    for v in bm.verts:
        if v.co.z > 0.0126:
            v.co.x *= 0.70                     # the slide's top flats taper in: CZ-52 / Hi-Power chamfers
    cutters = []
    for side in (-1, 1):
        for i in range(6):                     # rear cocking serrations: V grooves that fade out into the chamfer
            y = 0.0080 + i * 0.0046
            tri = [(side * (SW - 0.0015), y), (side * (SW + 0.0012), y - 0.0027), (side * (SW + 0.0012), y + 0.0027)]
            cutters.append(extrude(tri, -0.0085, 0.03, 'z'))
    port_cut = cube((PORT_X, 0.0735, 0.0045), (0.03, 0.1045, 0.03))              # ejection port (right), its walls
    for v in port_cut.verts:                                                     # flared so they show from the side
        if v.co.x > 0.02:
            v.co.y = 0.068 if v.co.y < 0.09 else 0.110
            if v.co.z < 0.01:
                v.co.z = -0.002
    cutters.append(port_cut)
    cutters.append(cylinder(0.0068, (0, 0.150, 0), (0, 0.2, 0), sides=10))     # muzzle opening around the barrel
    bm = boolean(prebevel(bm, B, 50), cutters)          # cuts stay crisp: no bevel churn inside the grooves
    slide = _mk(a, bm, BLUED, EDGE, bevel=0.0)

    def stripe(c, n):
        return abs(n.x) > 0.9 and -0.0085 < c.z < -0.0015 and 0.050 < c.y < 0.168
    paint(slide, "TallowOrange", stripe)
    paint(slide, hp.mix(BLUED, "Steel", 0.32), lambda c, n: c.y > 0.1685 and abs(n.y) < 0.99)    # holster wear at the nose
    def port(c):
        return 0.0705 < c.y < 0.1070 and PORT_X - 0.0003 < c.x < SW - 0.0002 and c.z > 0.0012
    paint(slide, "OilBlack", lambda c, n: port(c) and n.x < 0.9)                                  # port walls
    paint(slide, hp.mix("Steel", "Gunmetal", 0.25), lambda c, n: port(c) and n.x > 0.9 and c.x < PORT_X + 0.0004)               # chamber hood
    paint(slide, hp.shade(BLUED, 0.55), lambda c, n: 0.003 < c.y < 0.036 and abs(n.y) > 0.4 and abs(c.x) > SW - 0.002
          and c.z < 0.0125)                                                                       # serration walls
    paint(slide, "OilBlack", lambda c, n: c.y > 0.149 and (c.x * c.x + c.z * c.z) < 0.0069 ** 2 and abs(n.y) < 0.9)
    if HORROR:
        attr = slide.data.color_attributes["Col"]
        for p in slide.data.polygons:                                            # serrations packed with tallow
            c, n = p.center, p.normal
            if not (0.003 < c.y < 0.036 and abs(n.y) > 0.4 and abs(c.x) > SW - 0.002 and c.z < 0.0125):
                continue
            side = 1 if c.x > 0 else -1
            if round((c.y - 0.008) / 0.0046) not in PACKED[side]:
                continue
            k = noise.noise(c * 500.0)
            col = hp.mix(wh.AGED, wh.FRESH if k > 0 else wh.DIRTY, abs(k))
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*col, 1.0)

    # Sights: a ramped front blade with an orange face, a notched rear block with two white dots.
    fs = extrude([(0.171, 0.0198), (0.1835, 0.0198), (0.1835, 0.0275), (0.1758, 0.0275)], -0.0016, 0.0016, 'x')
    front = _mk(a, fs, BLUED, EDGE, bevel=0.0)
    paint(front, "TallowOrange", lambda c, n: n.y < -0.3)
    rs = extrude([(-0.0095, 0.0199), (0.0095, 0.0199), (0.0095, 0.0262), (0.0024, 0.0262), (0.0016, 0.0228),
                  (-0.0016, 0.0228), (-0.0024, 0.0262), (-0.0095, 0.0262)], 0.0055, 0.0155, 'y')
    _mk(a, rs, BLUED, EDGE, bevel=0.0)
    for x in (-0.0057, 0.0057):
        _mk(a, cylinder(0.00095, (x, 0.0058, 0.0236), (x, 0.0049, 0.0236), sides=6), "CompanyWhite", bevel=0.0)
    # Extractor claw beside the port.
    _mk(a, extrude([(0.058, 0.0062), (0.0715, 0.0062), (0.0715, 0.0097), (0.058, 0.0094)], SW - 0.0006, SW + 0.0007, 'x'),
        BLUED, EDGE, bevel=0.0)
    # Company stencil on the left flank (reads left to right with the muzzle on the left).
    _mk(a, text("T&S", "World/SairaStencilOne-Regular.ttf", 0.0062, (-SW, 0.126, 0.0058), (0, -1, 0), (0, 0, 1)),
        "CompanyWhite", bevel=0.0)
    if HORROR:
        n0 = len(a.parts)
        build_slide_tallow(a)
        NEW.setdefault("Slide", set()).update(range(n0, len(a.parts)))


def build_frame(a):
    tang = [(-0.0128, FRAME_TOP), (0.170, FRAME_TOP), (0.170, -0.022), (0.166, -0.0255), (0.026, -0.0255)]
    grip = [gp(GRIP_DEPTH, GRIP_LEN), gp(GRIP_DEPTH, 0.0), gp(0.0, 0.0), gp(-0.0016, GRIP_LEN * 0.5), B0]
    tail = [(-0.0138, -0.0170), (-0.0137, -0.0123)]
    prof = tang + [(p.y, p.z) for p in grip] + tail
    bm = extrude(prof, -FW, FW, 'x')
    cutters = [
        cube((-0.0038, -0.045, -0.030), (0.0038, 0.001, 0.01)),                  # hammer slot through the tang ears
    ]
    well = cube((-0.0062, 0.0035, -0.01), (0.0062, 0.0305, 0.024))               # magazine well mouth
    bmesh.ops.transform(well, matrix=GRIP_M, verts=well.verts)
    cutters.append(well)
    bm = boolean(prebevel(bm, B, 40), cutters)
    smile = [k for _, k in smile_layers()] if HORROR else []
    if HORROR:                       # the SMILE! sticker, unioned in: one closed surface, nothing laid on the steel
        bm = boolean(bm, [wh.sticker(smile_layers(), smile_frame(), 0.00025, -0.0004)], op='UNION')
    body = _mk(a, bm, FRAME_BLUE, EDGE, bevel=0.0)
    if HORROR:
        wh.paint_design(body, SMILE_COLOURS, smile, seed=7, grease=0.35, scale=0.5)

    def in_well(c, n):
        u, v = (c - B1).dot(FX), (c - B1).dot(AX)
        return abs(c.x) < 0.0064 and 0.003 < u < 0.031 and v < 0.0245 and not (v < 0.0015 and n.dot(AX) < -0.9)
    paint(body, "OilBlack", in_well)
    paint(body, "OilBlack", lambda c, n: abs(c.x) < 0.0039 and c.y < 0.0015 and c.z < -0.0114 and abs(n.x) > 0.9)

    # Trigger guard: a narrower squared bow set into the frame and the front strap.
    # Big and square: contractors shoot in work gloves.
    outer = [(0.024, -0.022), (0.110, -0.022), (0.1085, -0.030), (0.105, -0.058), (0.098, -0.067), (0.088, -0.0705),
             (0.008, -0.0705), (0.006, -0.050)]
    hole = [(0.0230, -0.0235), (0.0975, -0.0235), (0.0985, -0.030), (0.0975, -0.0545), (0.0925, -0.0615),
            (0.084, -0.0635), (0.0120, -0.0635)]
    guard = boolean(extrude(outer, -0.0075, 0.0075, 'x'), [extrude(hole, -0.01, 0.01, 'x')])
    _mk(a, guard, FRAME_BLUE, EDGE)

    # Trigger: a curved steel blade.
    trig = [(0.0385, -0.0236), (0.0465, -0.0236), (0.0455, -0.032), (0.0415, -0.0425), (0.0355, -0.0505),
            (0.0318, -0.0498), (0.0352, -0.0418), (0.0383, -0.0328)]
    _mk(a, extrude(trig, -0.0031, 0.0031, 'x'), hp.mix("Steel", "Gunmetal", 0.4), WORN, bevel=0.0007)

    # Barrel: fixed in the frame (Makarov style), so it shows when the slide runs back. Dark bore, bright crown.
    prof = [(0.0046, 0.105), (0.0061, 0.105), (0.0061, 0.1888), (0.0056, MUZZLE.y), (0.0046, MUZZLE.y)]
    barrel = _mk(a, ring(prof, 10, hp.xform(rot=(-90, 0, 0))), hp.mix("Steel", "Gunmetal", 0.35), bevel=0.0, smooth=True)
    paint(barrel, "OilBlack", lambda c, n: (c.x * c.x + c.z * c.z) < 0.0049 ** 2 and abs(n.y) < 0.5)
    paint(barrel, WORN, lambda c, n: c.y > 0.1886)
    _mk(a, cylinder(0.0047, (0, 0.180, 0), (0, 0.182, 0), sides=8), "OilBlack", bevel=0.0)

    # Slide stop on the left, its cross pin on the right; the hammer and trigger pins.
    stop = [(0.022, -0.0131), (0.068, -0.0131), (0.0712, -0.0165), (0.068, -0.0202), (0.034, -0.0197), (0.0285, -0.0232),
            (0.0215, -0.0215)]
    _mk(a, extrude(stop, -FW - 0.0022, -FW + 0.0005, 'x'), FRAME_BLUE, WORN, bevel=0.0006)
    _mk(a, cylinder(0.0017, (FW - 0.0005, 0.064, -0.0168), (FW + 0.0008, 0.064, -0.0168), sides=6), EDGE, bevel=0.0)
    for side in (-1, 1):
        x0 = side * (FW - 0.0005)
        _mk(a, cylinder(0.0018, (x0, HAMMER_PIVOT.y, HAMMER_PIVOT.z), (side * (FW + 0.0008), HAMMER_PIVOT.y, HAMMER_PIVOT.z),
                        sides=6), EDGE, bevel=0.0)
        _mk(a, cylinder(0.0014, (x0, 0.0425, -0.021), (side * (FW + 0.0006), 0.0425, -0.021), sides=6), EDGE, bevel=0.0)

    # Stamped serial on the right flank of the dust cover.
    if HORROR:                   # same serial in the cheap stencil glyphs (the font version costs 167 triangles)
        _mk(a, lifted(wh.text_polys("0381", 0.0027, gap=0.7)[0], (FW, 0.122, -0.0186), (0, 1, 0), (0, 0, 1)), WORN,
            bevel=0.0)
    else:
        _mk(a, text("T&S 0381", "World/ShareTechMono-Regular.ttf", 0.0027, (FW, 0.122, -0.0186), (0, 1, 0), (0, 0, 1)), WORN, bevel=0.0)

    # Bakelite grip panels: ribbed below, a screw, the T&S medallion at the top.
    for side in (-1, 1):
        x_in, x_out = side * (FW - 0.0005), side * (FW + 0.0035)
        uv = [(0.0060, 0.0040), (0.0290, 0.0040), (0.0305, 0.0065), (0.0305, 0.0700), (0.0280, 0.0735),
              (0.0085, 0.0735), (0.0040, 0.0690), (0.0035, 0.0065)]
        pts = [gp(u, v) for u, v in uv]
        panel = extrude([(p.y, p.z) for p in pts], min(x_in, x_out), max(x_in, x_out), 'x')
        med_c = gp(0.0175, 0.0615)
        if HORROR and side < 0:
            # Mr. Wick, stuck over the company medallion on the side the player sees.
            st = wh.sticker(sticker_layers(), sticker_frame(x_out, med_c), 0.00025, -0.0004)
            panel = boolean(prebevel(panel, 0.0009, 40), [st], op='UNION')
            po = _mk(a, panel, BAKELITE, BAKELITE_EDGE, bevel=0.0)
            wh.paint_design(po, STICKER_COLOURS, [k for _, k in sticker_layers()], seed=3, grease=0.3, scale=0.5)
        else:
            disc = cylinder(0.0046, (x_out - side * 0.001, med_c.y, med_c.z), (x_out + side * 0.0006, med_c.y, med_c.z),
                            sides=10)
            panel = boolean(prebevel(panel, 0.0009, 40), [disc], op='UNION')
            po = _mk(a, panel, BAKELITE, BAKELITE_EDGE, bevel=0.0)
            paint(po, "TallowOrange", lambda c, n, m=med_c, xo=x_out: (Vector((0, c.y, c.z)) - Vector((0, m.y, m.z))).length < 0.0047
                  and side * c.x > side * xo + 0.0001)
            _mk(a, text("T", "World/SairaStencilOne-Regular.ttf", 0.0044, (x_out + side * 0.0006, med_c.y, med_c.z),
                        FX * (1 if side > 0 else -1), AX), "CompanyWhite", bevel=0.0)
        for i in range(5):                       # grip ribs (raised bars across the panel)
            v = 0.0110 + i * 0.0062
            xa, xb = x_out - side * 0.0003, x_out + side * 0.0008     # sunk 0.3 mm, standing 0.8 mm proud
            rib = cube((min(xa, xb), 0.0085, v - 0.0007), (max(xa, xb), 0.0265, v + 0.0007))
            bmesh.ops.transform(rib, matrix=GRIP_M, verts=rib.verts)
            _mk(a, rib, BAKELITE, BAKELITE_EDGE, bevel=0.0)
        sc = gp(0.0175, 0.0475)
        screw = a.lathe([(0.0027, -0.0006), (0.0027, 0.0004), (0.0019, 0.0010), (0.0, 0.0012)], (0, 0, 0),
                        colour=EDGE, sides=8, smooth=True)
        rot = Matrix.Rotation(math.radians(90 * side), 4, 'Y')
        screw.data.transform(Matrix.Translation((x_out - side * 0.0002, sc.y, sc.z)) @ rot)
        slot = cube((-0.0028, -0.0003, 0.0005), (0.0028, 0.0003, 0.00118))
        bmesh.ops.transform(slot, matrix=Matrix.Translation((x_out - side * 0.0002, sc.y, sc.z)) @ rot
                            @ Matrix.Rotation(math.radians(35), 4, 'Z'), verts=slot.verts)
        _mk(a, slot, "OilBlack", bevel=0.0)

    # Lanyard staple on the heel and its ring.
    heel = gp(-0.0005, 0.0045)
    _mk(a, cube((-0.0022, heel.y - 0.0062, heel.z - 0.0016), (0.0022, heel.y + 0.0015, heel.z + 0.0016)), EDGE, WORN,
        bevel=0.0004)
    rc = Vector((0, heel.y - 0.0105, heel.z - 0.0042))
    m = Matrix.Translation(rc) @ Matrix.Rotation(math.radians(-25), 4, 'X') @ Matrix.Rotation(math.radians(90), 4, 'Y')
    prof = [(0.0058 + 0.0011 * math.cos(t), 0.0011 * math.sin(t)) for t in [2 * math.pi * (k + 0.5) / 4 for k in range(4)]]
    _mk(a, ring(prof, 8, m), hp.mix("Steel", "CompanyWhite", 0.15), bevel=0.0, smooth=True)
    if HORROR:
        n0 = len(a.parts)
        build_ear_tallow(a)
        build_dog_tag(a)
        NEW.setdefault("Frame", set()).update(range(n0, len(a.parts)))


NOTCHES = []         # the hammer spur's grip notches: (y, z) of each notch on the edge, pivot space


def build_hammer(a):
    # Upright (decocked) outline around the pivot: a broad tapered body and a spur that hooks back for the thumb,
    # its top cut with three grip notches. Modelled cocked (HAMMER_COCK degrees back).
    prof = [(0.0045, -0.002), (0.0042, 0.017), (0.0026, 0.026), (-0.0010, 0.0315), (-0.0080, 0.0325),
            (-0.0112, 0.0300), (-0.0100, 0.0262), (-0.0062, 0.0235), (-0.0056, 0.010), (-0.0050, -0.0040),
            (-0.0020, -0.0058), (0.0022, -0.0058)]
    bm = extrude(prof, -0.0034, 0.0034, 'x')
    notches = []
    for y in (-0.0026, -0.0049, -0.0072):
        z = 0.0315 + (0.0325 - 0.0315) * (y + 0.001) / -0.007       # along the sloping top edge
        NOTCHES.append((y, z))
        notches.append(extrude([(y - 0.0009, z + 0.002), (y, z - 0.0009), (y + 0.0009, z + 0.002)], -0.01, 0.01, 'x'))
    bm = boolean(prebevel(bm, 0.0008, 40), notches)
    m = Matrix.Translation(HAMMER_PIVOT) @ Matrix.Rotation(math.radians(HAMMER_COCK), 4, 'X')
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    ob = _mk(a, bm, BLUED, WORN, bevel=0.0)
    if HORROR:                       # tallow packed into the spur notches (a gloved thumb from the carcass work)
        attr = ob.data.color_attributes["Col"]
        minv = m.inverted()
        rinv = m.to_3x3().inverted()
        for p in ob.data.polygons:
            lc, ln = minv @ p.center, rinv @ p.normal
            k = noise.noise(p.center * 420.0 + Vector((3.0, 1.0, 2.0)))
            if abs(ln.x) < 0.6 and any(abs(lc.y - y) < 0.0006 and zn - 0.0011 < lc.z < zn + 0.0003 for y, zn in NOTCHES):
                col = hp.mix(wh.AGED, wh.DIRTY, max(0.0, k))
                for li in p.loop_indices:
                    attr.data[li].color_srgb = (*col, 1.0)
                STATS["hammer_notch_faces"] = STATS.get("hammer_notch_faces", 0) + 1
        print(f"[horror] hammer notch faces packed with tallow: {STATS.get('hammer_notch_faces', 0)}")
    return ob


def build_magazine(a):
    def G(lo, hi):
        bm = cube(lo, hi)
        bmesh.ops.transform(bm, matrix=GRIP_M, verts=bm.verts)
        return bm
    plate = extrude([(-0.0015, -0.0004), (0.0355, -0.0004), (0.0378, -0.0038), (0.0345, -0.0060), (0.0005, -0.0060),
                     (-0.0025, -0.0034)], -FW - 0.0004, FW + 0.0004, 'x')
    # The outline above is (u, v); map it like the grip (x stays).
    for v in plate.verts:
        v.co = GRIP_M @ Vector((v.co.x, v.co.y, v.co.z))
    _mk(a, plate, hp.mix("Gunmetal", "OilBlack", 0.4), EDGE, bevel=0.0009)
    _mk(a, G((-0.0058, 0.0040, -0.003), (0.0058, 0.0300, 0.086)), hp.mix("Steel", "Gunmetal", 0.5), EDGE, bevel=0.0006)


def build_glove(a):
    """A placeholder gloved right hand (first-person mock): palm on the right panel, fingers round the front strap,
    the thumb along the left side, an orange cuff and the suit sleeve."""
    G = lambda x, u, v: gp(u, v, x)  # noqa: E731
    for centre, radii in (((0.013, 0.004, 0.046), (0.017, 0.024, 0.043)),     # palm over the right panel and backstrap
                          ((-0.005, -0.006, 0.072), (0.013, 0.013, 0.019))):   # the web of the thumb, behind the hammer
        blob = bmesh.new()
        bmesh.ops.create_uvsphere(blob, u_segments=10, v_segments=7, radius=1.0)
        bmesh.ops.transform(blob, matrix=GRIP_M @ Matrix.Translation(centre) @ Matrix.Diagonal((*radii, 1.0)),
                            verts=blob.verts)
        _mk(a, blob, "Glove", bevel=0.0)
    for v in (0.040, 0.024, 0.009):
        path = [G(0.024, 0.026, v), G(0.020, 0.040, v), G(0.007, 0.046, v), G(-0.010, 0.044, v), G(-0.021, 0.034, v),
                G(-0.022, 0.022, v)]
        _mk(a, tube(path, [0.0085, 0.0085, 0.0085, 0.0082, 0.0078, 0.0072], 8), "Glove", bevel=0.0)
    _mk(a, tube([G(0.020, 0.028, 0.079), G(0.012, 0.046, 0.083), G(0.004, 0.056, 0.083), G(0.0, 0.058, 0.077)],
                [0.0075, 0.0072, 0.0068, 0.0062], 8), "Glove", bevel=0.0)
    _mk(a, tube([G(-0.014, -0.010, 0.080), G(-0.023, 0.010, 0.089), G(-0.023, 0.032, 0.093)], [0.0095, 0.0088, 0.0078], 8),
        "Glove", bevel=0.0)
    w = G(0.010, -0.012, 0.042)
    d = Vector((0.12, -0.9, -0.42)).normalized()
    _mk(a, tube([w - d * 0.01, w + d * 0.035], [0.026, 0.027], 10), "TallowOrange", bevel=0.0)
    _mk(a, tube([w + d * 0.03, w + d * 0.33], [0.032, 0.040], 10), (0.55, 0.47, 0.32), bevel=0.0)


# ---------------------------------------------------------------------------------------------------------------
# Assembly
# ---------------------------------------------------------------------------------------------------------------

def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def join(name, parts):
    bm = bmesh.new()
    for p in parts:
        bm.from_mesh(p.data)
    for p in parts:
        me = p.data
        bpy.data.objects.remove(p)
        bpy.data.meshes.remove(me)
    ob = hp.mesh_object(name, bm)
    me = ob.data
    me.materials.clear()
    me.materials.append(hp.toon_material())
    me.materials.append(hp.glow_material())
    me.color_attributes.active_color = me.color_attributes["Col"]
    return ob


def wear(ob, seed):
    """Bluing handled off to bare steel where hands and holsters rub (slide top and front, muzzle, frame front,
    the guard's front and bottom, the grip heel); elsewhere the edges stay a darker, still-blued grey."""
    attr = ob.data.color_attributes["Col"]
    zones = [((0, 0.17, 0.012), 0.035), ((0, 0.10, 0.02), 0.05), ((0, 0.03, 0.02), 0.03), ((0, 0.16, -0.02), 0.03),
             ((0, 0.10, -0.06), 0.03), (tuple(gp(0.0, 0.0)), 0.02), ((0, -0.03, -0.01), 0.02)]
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for p in ob.data.polygons:
        if not is_colour(ob, p, EDGE):
            continue
        hit = 0.0
        for c, r in zones:
            hit = max(hit, 1.0 - (Vector((0, p.center.y, p.center.z)) - Vector(c)).length / r)
        if hit + noise.noise(p.center * 300 + off) * 0.35 > 0.25:
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*hp.col(WORN), 1.0)


def grime(ob, spots, colour=GRIME, seed=0):
    """Dried dirt in flat blotches (per face, like the props' rust): in corners hands don't reach."""
    attr = ob.data.color_attributes["Col"]
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.1))
    for p in ob.data.polygons:
        if is_colour(ob, p, "TallowOrange") or is_colour(ob, p, "CompanyWhite"):
            continue
        t = 0.0
        for cen, r, strength in spots:
            t = max(t, max(0.0, 1.0 - (p.center - Vector(cen)).length / r) * strength)
        if t <= 0:
            continue
        t *= 0.5 + (noise.noise(p.center * 400.0 + off) * 0.5 + 0.5) * 0.9
        if t < 0.2:
            continue
        for li in p.loop_indices:
            c = attr.data[li].color_srgb
            attr.data[li].color_srgb = (*hp.mix((c[0], c[1], c[2]), colour, min(0.7, t)), c[3])


def light_from_above(ob, amount=0.12):
    attr = ob.data.color_attributes["Col"]
    for p in ob.data.polygons:
        k = 1.0 + amount * p.normal.z * 0.5
        for li in p.loop_indices:
            c = attr.data[li].color_srgb
            attr.data[li].color_srgb = (min(1, c[0] * k), min(1, c[1] * k), min(1, c[2] * k), c[3])


def bake_ao(objs, distance=0.012, strength=0.55):
    """Cycles AO into the vertex colours with all the gun's parts visible (the slide shades the frame top)."""
    scene = bpy.context.scene
    engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 64
    scene.cycles.device = 'CPU'
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = distance
    hidden = []
    for o in scene.objects:
        if o not in objs and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    for ob in objs:
        me = ob.data
        ao = me.color_attributes.new("AO", 'BYTE_COLOR', 'CORNER')
        for o in scene.objects:
            o.select_set(False)
        me.color_attributes.active_color = ao
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
        c_attr, ao = me.color_attributes["Col"], me.color_attributes["AO"]
        for i in range(len(me.loops)):
            k = 1.0 - strength * (1.0 - max(ao.data[i].color[0], 0.4))
            c = c_attr.data[i].color_srgb
            c_attr.data[i].color_srgb = (c[0] * k, c[1] * k, c[2] * k, c[3])
        me.color_attributes.remove(me.color_attributes["AO"])
        me.color_attributes.active_color = me.color_attributes["Col"]
    for o in hidden:
        o.hide_render = False
    scene.render.engine = engine


def build_notary():
    a = Asset("notary", seed=38)
    groups = []
    for name, fn in (("Frame", build_frame), ("Slide", build_slide), ("Hammer", build_hammer), ("Magazine", build_magazine)):
        n0 = len(a.parts)
        fn(a)
        groups.append((name, n0, len(a.parts)))
    if "parts" in ARGS:
        rows = sorted(((triangles(p), i) for i, p in enumerate(a.parts)), reverse=True)
        for t, i in rows[:30]:
            c = sum((v.co for v in a.parts[i].data.vertices), Vector()) / max(1, len(a.parts[i].data.vertices))
            print(f"[parts] {t:5d} part{i} at {tuple(round(x, 3) for x in c)}")
    print("[audit] notary at rest (all parts, moving parts included):")
    before = a.audit()
    unresolved = a.resolve()
    Asset.issues += unresolved
    print(f"[audit] notary: {before} coplanar overlapping pairs found, {unresolved} unresolved")
    if HORROR:
        hits = clearance_check(a, groups)
        print(f"[clearance] total: {hits} (slide 0..{SLIDE_TRAVEL} m, hammer 0..{HAMMER_CLEAR} deg, magazine 0..0.10 m)")

    objs = {}
    for name, n0, n1 in groups:
        objs[name] = join(name, a.parts[n0:n1])
    a.parts = []
    for name in ("Frame", "Slide", "Magazine"):
        wear(objs[name], seed=len(name))
    grime(objs["Frame"], [((0, 0.06, -0.064), 0.018, 0.9), ((0, 0.10, -0.03), 0.012, 0.6),
                          (tuple(gp(0.034, 0.0)), 0.014, 0.8), (tuple(gp(0.0, 0.012)), 0.012, 0.6),
                          ((0, 0.165, -0.025), 0.01, 0.6)], seed=1)
    grime(objs["Slide"], [((0, 0.02, -0.006), 0.02, 0.8), ((0, 0.186, -0.004), 0.012, 0.9)]
          + [((0, 0.09, 0.004), 0.012, 0.6)], seed=2)
    grime(objs["Slide"], [((0, 0.188, 0.0), 0.0085, 1.0)], colour="OilBlack", seed=3)          # powder soot at the nose
    grime(objs["Magazine"], [(tuple(gp(0.017, -0.004)), 0.02, 0.6)], seed=4)
    grime(objs["Frame"], [(tuple(gp(-0.002, 0.02)), 0.008, 0.9)], colour="Dried", seed=5)
    for ob in objs.values():
        light_from_above(ob)
    if AO:
        bake_ao(list(objs.values()))

    # Pivots: the Frame at the grip centre; the Slide shares it (rest = local zero); Hammer at its pin;
    # Magazine at the well mouth. No rotations anywhere.
    pivots = {"Frame": CENTRE, "Slide": CENTRE, "Hammer": HAMMER_PIVOT, "Magazine": MAG_PIVOT}
    for name, ob in objs.items():
        ob.data.transform(Matrix.Translation(-pivots[name]))
    frame = objs["Frame"]
    frame.location = (0, 0, 0)
    for name in ("Slide", "Hammer", "Magazine"):
        ob = objs[name]
        ob.parent = frame
        ob.location = pivots[name] - CENTRE
    for name, at in (("Muzzle", MUZZLE), ("EjectPort", EJECT)):
        e = hp.link(bpy.data.objects.new(name, None))
        e.empty_display_type = 'SINGLE_ARROW' if name == "Muzzle" else 'PLAIN_AXES'
        e.empty_display_size = 0.02
        e.parent = frame
        e.location = at - CENTRE
        objs[name] = e
    return objs


def pose(objs, slide=0.0, hammer=0.0, mag=0.0):
    """slide: metres back; hammer: extra degrees back; mag: metres out along the grip axis."""
    objs["Slide"].location = Vector((0, -slide, 0))
    objs["Hammer"].rotation_euler = (math.radians(hammer), 0, 0)
    objs["Magazine"].location = (MAG_PIVOT - CENTRE) - AX * mag


def glove():
    a = Asset("glove", seed=7)
    build_glove(a)
    ob = join("Glove", a.parts)
    a.parts = []
    light_from_above(ob)
    ob.data.transform(Matrix.Translation(-CENTRE))
    return ob


# ---------------------------------------------------------------------------------------------------------------
# Renders
# ---------------------------------------------------------------------------------------------------------------

def _lib(name):
    path = os.path.join(HERE, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


def look_at(cam, target):
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()


def cam_at(name, loc, target, lens=50.0, clip=0.01):
    d = bpy.data.cameras.new(name)
    d.lens = lens
    d.clip_start = clip
    d.clip_end = 500
    c = hp.link(bpy.data.objects.new(name, d))
    c.location = loc
    look_at(c, target)
    return c


def orbit(name, target, dist, yaw, pitch, lens):
    t = Vector(target)
    y, p = math.radians(yaw), math.radians(pitch)
    loc = t + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * dist
    return cam_at(name, loc, t, lens)


def sun(elevation, azimuth, energy=3.5):
    s = bpy.data.objects["Sun"]
    s.rotation_euler = (math.radians(90 - elevation), 0, math.radians(azimuth))
    s.data.energy = energy


def show(objs, visible):
    for o in bpy.context.scene.objects:
        if o.type in ('MESH', 'CURVE', 'FONT'):
            o.hide_render = o not in visible


def gun_meshes(objs):
    return [objs[k] for k in ("Frame", "Slide", "Hammer", "Magazine")]


def render_all(objs):
    os.makedirs(OUT, exist_ok=True)
    hp.setup_look(line_px=1.4)
    scene = bpy.context.scene
    gun = gun_meshes(objs)
    centre = Vector((0, (SLIDE_FRONT - 0.03) / 2 - CENTRE.y, (SLIDE_TOP + gp(0, 0).z) / 2 - CENTRE.z))
    hp.set_fog(50.0, 200.0, 0.8)
    show(objs, gun)
    shots = [("left", -90, 2, 135, (70, 300)), ("right", 90, 2, 135, (70, 40)), ("three_quarter", -128, 20, 90, (40, 250)),
             ("top", 0.01, 89.5, 120, (70, 300))]
    for name, yaw, pitch, lens, (el, az) in shots:
        if not want(name) or (HORROR and name == "top"):
            continue
        sun(el, az)
        cam = orbit("Cam_" + name, centre, 1.25 if lens >= 120 else 0.8, yaw, pitch, lens)
        if name == "top":
            cam.rotation_euler = (0, 0, math.radians(90))
            cam.location = centre + Vector((0, 0, 1.25))
        hp.render(cam, os.path.join(OUT, name + ".png"))

    # Close-up: the slide's rear, the serrations, the cocked hammer and the rear sight, from behind and left.
    if want("closeup_slide_hammer"):
        sun(45, 250)
        cam = orbit("Cam_close", Vector((0, 0.004, -0.006)) - CENTRE, 0.5, -40, 24, 100)
        hp.render(cam, os.path.join(OUT, "closeup_slide_hammer.png"))

    # Action: slide locked back, hammer pushed back, magazine half out.
    if want("action"):
        pose(objs, slide=SLIDE_TRAVEL, hammer=HAMMER_CLEAR, mag=0.045)
        sun(40, 250)
        cam = orbit("Cam_action", centre + Vector((0, 0, -0.029)), 1.05, 115, 14, 90)
        hp.render(cam, os.path.join(OUT, "action.png"))
        pose(objs)

    if HORROR:
        # Close-ups of the horror layer (all from the left: the side the player sees).
        for key, target, dist, yaw, pitch, (el, az) in (
                ("closeup_grip", gp(0.0175, 0.050, -0.018), 0.20, -72, 6, (35, 250)),
                ("closeup_flank", Vector((-0.016, 0.098, -0.006)), 0.36, -84, 4, (40, 230)),
                ("closeup_tag", TAG_CENTRE + Vector((0, 0.004, 0.006)), 0.22, -62, 8, (38, 250)),
                ("closeup_drips", Vector((-0.014, 0.004, -0.016)), 0.20, -38, -10, (35, 250))):
            if not want(key):
                continue
            sun(el, az)
            cam = orbit("Cam_" + key, Vector(target) - CENTRE, dist, yaw, pitch, 100)
            cam.data.clip_start = 0.005
            hp.render(cam, os.path.join(OUT, key + ".png"))

    # First person: the camera at a player's eye, the pistol where the game holds it (lower right).
    # Game: pistol group at camera-local Unity (0.17, -0.15, 0.42), hand (= grip centre) at (0, -0.075, -0.035) in it.
    hand = glove()
    lib = _lib("dross_batch1.py")
    props = [lib["drum"]("fp_drum", "YardRed", seed=3), lib["supply_crate"]("fp_crate"), lib["lamp_post"]("fp_lamp")]
    props[0].location = (-1.6, 4.5, 0)
    props[1].location = (1.6, 7.0, 0)
    props[1].rotation_euler = (0, 0, math.radians(-20))
    props[2].location = (-2.6, 11.0, 0)
    ground = hp.ground(200.0)
    eye = Vector((0, 0, 1.62))
    frame = objs["Frame"]
    hand.parent = frame
    hand.location = (0, 0, 0)
    d = bpy.data.cameras.new("Cam_fp")
    d.sensor_fit = 'VERTICAL'
    d.angle_y = math.radians(80)
    d.clip_start = 0.01
    d.clip_end = 500
    fp = hp.link(bpy.data.objects.new("Cam_fp", d))
    fp.location = eye
    fp.rotation_euler = (math.radians(90), 0, 0)
    hp.set_fog(25.0, 140.0, 0.85)
    sun(28, 325)
    show(objs, gun + [hand, ground] + props)
    for key, (ux, uy, uz), yaw in (("first_person_code", (0.17, -0.225, 0.385), 0.0), ("first_person", FP_GRIP, FP_YAW)):
        if want(key):
            frame.location = eye + Vector((ux, uz, uy))          # Unity (x, y, z) camera-local -> Blender (x, z, y)
            frame.rotation_euler = (0, 0, math.radians(-yaw))    # Unity yaw +y (to the right) = Blender -z
            hp.render(fp, os.path.join(OUT, key + ".png"))
    frame.rotation_euler = (0, 0, 0)

    # Scale: lying on a batch 1 supply crate, a red drum beside it.
    if want("scale") and not HORROR:
        hand.hide_render = True
        crate, drum = props[1], props[0]
        crate.location = (0, 0, 0)
        crate.rotation_euler = (0, 0, 0)
        bpy.context.view_layer.update()
        pts = [crate.matrix_world @ v.co for v in crate.data.vertices]
        top = max(p.z for p in pts)
        cx = (min(p.x for p in pts) + max(p.x for p in pts)) / 2
        half_x = (max(p.x for p in pts) - min(p.x for p in pts)) / 2
        drum.location = (cx + half_x + 0.42, 0.2, 0)
        frame.location = (cx - 0.05, -0.04, top + 0.0195)
        frame.rotation_euler = (0, math.radians(90), math.radians(-25))
        sun(35, 300)
        show(objs, gun + [ground, crate, drum])
        cam = orbit("Cam_scale", (cx + 0.25, 0.05, top * 0.6), 3.4, -28, 20, 45)
        hp.render(cam, os.path.join(OUT, "scale.png"))
        frame.location = (0, 0, 0)
        frame.rotation_euler = (0, 0, 0)

    if SHOTS is None and HORROR:
        head = f"Service Pistol  |  {STATS.get('tris', '?')} tris, {STATS.get('unresolved', '?')} overlaps  |  "
        tiles = [("first_person", head + "first person: suggested hold (FOV 80)"),
                 ("three_quarter", "three quarter"),
                 ("left", "left: SMILE!, Mr. Wick sticker, tallow"), ("right", "right side: port, packed serrations"),
                 ("action", "full travel: slide back, hammer back, magazine out"),
                 ("closeup_grip", "Mr. Wick sticker over the T&S medallion"), ("closeup_flank", "left flank: T&S stencil, SMILE! sticker"),
                 ("closeup_tag", "a previous owner's tag: CREW 6"), ("closeup_drips", "tallow in the serrations, at the hammer")]
        overview(tiles)
        pairs = [(os.path.join(OLD_OUT, "left.png"), "before: left side"), (os.path.join(OUT, "left.png"), "after: left side"),
                 (os.path.join(OLD_OUT, "first_person.png"), "before: first person"),
                 (os.path.join(OUT, "first_person.png"), "after: first person")]
        overview(pairs, rows=[(pairs[:2], 2), (pairs[2:], 2)], name="before_after.png", base_z=-900.0)
    elif SHOTS is None:
        overview([("first_person", "first person: suggested hold (FOV 80)"), ("three_quarter", "three quarter"),
                  ("left", "left side"), ("right", "right side: port + serial"), ("top", "top"),
                  ("closeup_slide_hammer", "slide + hammer"), ("action", "slide back, magazine half out"),
                  ("scale", "scale: supply crate + drum"), ("first_person_code", "first person: current code hold")])
    scene.render.use_freestyle = True


def overview(tiles, rows=None, name="_overview.png", base_z=-500.0):
    """A labelled contact sheet built in the same scene: image planes and text far below the world, an ortho camera."""
    scene = bpy.context.scene
    for o in scene.objects:
        o.hide_render = True
    W = 19.2
    rows = rows or [(tiles[:2], 2), (tiles[2:5], 3), (tiles[5:], 4)]
    heights = [W / n * 9 / 16 for _, n in rows]
    H = sum(heights)
    base = Vector((0, 0, base_z))
    font = bpy.data.fonts.load(os.path.join(FONTS, "ChakraPetch-Bold.ttf"))

    def emit(name, colour=None, image=None):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        em = nt.nodes.new("ShaderNodeEmission")
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(em.outputs[0], out.inputs["Surface"])
        if image is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = image
            nt.links.new(tex.outputs["Color"], em.inputs["Color"])
        else:
            em.inputs["Color"].default_value = (*colour, 1.0)
        return m

    def quad(name, x0, y0, x1, y1, z, mat):
        bm = bmesh.new()
        vs = [bm.verts.new(base + Vector(p)) for p in ((x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z))]
        f = bm.faces.new(vs)
        uv = bm.loops.layers.uv.new("UV")
        for loop, t in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            loop[uv].uv = t
        ob = hp.mesh_object(name, bm)
        ob.data.materials.append(mat)
        return ob

    bar = emit("_bar", (0.012, 0.008, 0.006))
    white = emit("_label", (0.9, 0.86, 0.8))
    edge = emit("_bg", (0.006, 0.005, 0.004))
    quad("_sheet_bg", -0.05, -0.05, W + 0.05, H + 0.05, -0.01, edge)
    y = H
    for (row, n), h in zip(rows, heights):
        w = W / n
        for i, (key, label) in enumerate(row):
            path = key if os.path.isabs(key) else os.path.join(OUT, key + ".png")
            if not os.path.exists(path):
                continue
            img = bpy.data.images.load(path, check_existing=False)
            x0 = i * w
            key = os.path.basename(key)[:-4] if os.path.isabs(key) else key
            quad("_tile_" + key + name, x0 + 0.02, y - h + 0.02, x0 + w - 0.02, y - 0.02, 0.0, emit("_img_" + key, image=img))
            quad("_bar_" + key, x0 + 0.02, y - h + 0.02, x0 + w - 0.02, y - h + 0.36, 0.01, bar)
            cu = bpy.data.curves.new("_lbl", 'FONT')
            cu.body = label
            cu.font = font
            cu.size = 0.2
            t = hp.link(bpy.data.objects.new("_lbl_" + key, cu))
            t.location = base + Vector((x0 + 0.14, y - h + 0.13, 0.02))
            t.data.materials.append(white)
        y -= h
    d = bpy.data.cameras.new("Cam_sheet")
    d.type = 'ORTHO'
    d.ortho_scale = W
    d.sensor_fit = 'HORIZONTAL'
    cam = hp.link(bpy.data.objects.new("Cam_sheet", d))
    cam.location = base + Vector((W / 2, H / 2, 5))
    scene.render.resolution_x = 1920
    scene.render.resolution_y = int(round(1920 * H / W))
    scene.render.use_freestyle = False
    hp.render(cam, os.path.join(OUT, name))
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900


# ---------------------------------------------------------------------------------------------------------------
# Export
# ---------------------------------------------------------------------------------------------------------------

def export_fbx(root, path):
    """The hierarchy as one FBX (pivots as object origins), the same options as hp.export_fbx."""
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
                             use_mesh_modifiers=True, bake_space_transform=True, object_types={'EMPTY', 'MESH'},
                             add_leaf_bones=False)
    for o, t in mods:
        o.modifiers.remove(t)
    print("exported", path)


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    objs = build_notary()
    total = 0
    for k in ("Frame", "Slide", "Hammer", "Magazine"):
        t = triangles(objs[k])
        total += t
        print(f"[tris] {k}: {t}")
    print(f"[tris] notary total: {total}")
    STATS["tris"], STATS["unresolved"] = total, Asset.issues
    print(f"[pivot] Frame origin (grip centre) in gun space: {tuple(round(c, 4) for c in CENTRE)}")
    for k in ("Slide", "Hammer", "Magazine", "Muzzle", "EjectPort"):
        loc = objs[k].location
        print(f"[pivot] {k}: Blender local {tuple(round(c, 4) for c in loc)} -> Unity local "
              f"{(round(loc.x, 4), round(loc.z, 4), round(loc.y, 4))}")
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")

    exp = next((a for a in ARGS if a == "export" or a.startswith("export=")), None)
    if exp:
        export_fbx(objs["Frame"], FBX if exp == "export" else exp[7:])
    if "norender" not in ARGS:
        render_all(objs)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "weapon_notary.blend"))


main()
