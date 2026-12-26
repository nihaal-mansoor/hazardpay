"""
Hazard Pay asset toolkit for Blender (docs/art/DROSS-THEME.md).

Assets are built from simple parts (boxes, cylinders, extruded profiles, lathed shapes, rocks). Every part gets
bevelled edges, a palette colour, worn edges and optional rust patches. The finished asset is one mesh whose
colours (gradient + baked ambient occlusion) live in a colour attribute called "Col", which the game's toon
shader reads. Preview renders use a toon material, distance fog and ink outlines, close to the in-game look.

Run scripts with:  blender -b -P tools/blender/<script>.py
"""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector, noise

# ---------------------------------------------------------------------------------------------------------------
# Palette (docs/art/DROSS-THEME.md, section 2)
# ---------------------------------------------------------------------------------------------------------------

PALETTE = {
    "Haze": "#D98A4E", "HazeDeep": "#8C4A2F",
    "Rust": "#8E4A2A", "RustLight": "#B8693A", "OxideDark": "#4A2B20", "Gunmetal": "#3E4347", "OilBlack": "#1E1C1B",
    "YardYellow": "#C9A23A", "YardTeal": "#4F7A78", "YardRed": "#8F3B33",
    "Dust": "#A8764F", "DustShadow": "#6B4A36", "Slag": "#2E2624",
    "Sodium": "#FFB347", "SmeltGlow": "#FF6A1A",
    "TallowOrange": "#E8742A", "CompanyWhite": "#EDE6DA",
    "Glass": "#22292C", "Concrete": "#7A6F63", "Steel": "#6A6560",
    # The dread layer (DROSS-THEME section 9): dried rust that reads like old blood, and grime.
    "Dried": "#4A1812", "DriedLight": "#6B2416", "Grime": "#2A2220",
}


def col(c):
    """A palette name, a hex string or an (r, g, b) tuple (sRGB 0-1) -> (r, g, b)."""
    if isinstance(c, tuple):
        return c
    h = PALETTE.get(c, c)
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5))


def shade(c, k):
    r, g, b = col(c)
    return (min(1, r * k), min(1, g * k), min(1, b * k))


def mix(a, b, t):
    a, b = col(a), col(b)
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


# ---------------------------------------------------------------------------------------------------------------
# Scene helpers
# ---------------------------------------------------------------------------------------------------------------

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    return scene


def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def mesh_object(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return link(bpy.data.objects.new(name, me))


def xform(loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """Location, rotation in degrees (XYZ), scale -> Matrix."""
    r = Euler(tuple(math.radians(a) for a in rot), 'XYZ').to_matrix().to_4x4()
    s = Matrix.Diagonal((*scale, 1.0))
    return Matrix.Translation(Vector(loc)) @ r @ s


def apply_modifiers(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)


# ---------------------------------------------------------------------------------------------------------------
# Asset builder
# ---------------------------------------------------------------------------------------------------------------

COLLIDERS = {}   # asset name -> its collision boxes (written next to the FBX files)


class Asset:
    issues = 0   # z-fighting pairs found across every build (see audit)
    """Collects parts, then joins them into one coloured mesh."""

    def __init__(self, name, seed=1):
        self.name = name
        self.parts = []
        self.rng = random.Random(seed)
        self.colliders = []   # upright boxes for the game (no-stuck rules: under 0.35 m or at least 1.1 m tall)

    # ---- parts -------------------------------------------------------------------------------------------------

    def _finish(self, bm, matrix, colour, edge, bevel, segments, rust, smooth, glow, angle, dent):
        bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
        ob = mesh_object(f"{self.name}_part{len(self.parts)}", bm)
        me = ob.data
        me.materials.append(None)
        me.materials.append(None)
        if bevel > 0:
            m = ob.modifiers.new("Bevel", 'BEVEL')
            m.width = bevel
            m.segments = segments
            m.limit_method = 'ANGLE'
            m.angle_limit = math.radians(angle)
            m.material = 1          # bevel faces get index 1, so they can be painted as worn edges
            m.use_clamp_overlap = True
            apply_modifiers(ob)
            me = ob.data
        if dent > 0:
            self._dent(me, dent)
        self._paint(me, colour, edge, rust, glow, smooth)
        self.parts.append(ob)
        return ob

    def _dent(self, me, amount):
        """Pushes vertices in a little with noise: battered, not perfect."""
        off = Vector((self.rng.random() * 50, self.rng.random() * 50, self.rng.random() * 50))
        for v in me.vertices:
            n = noise.noise(v.co * 1.7 + off)
            v.co -= v.normal * max(0.0, n) * amount

    def _paint(self, me, colour, edge, rust, glow, smooth):
        base = col(colour)
        worn = col(edge) if edge is not None else mix(base, "RustLight", 0.55)
        attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        off = Vector((self.rng.random() * 100, self.rng.random() * 100, 0))
        for p in me.polygons:
            c = worn if p.material_index == 1 else base
            if rust > 0 and p.material_index != 1:
                n = noise.noise(p.center * 0.9 + off)
                low = 1.25 - min(1.0, max(0.0, p.center.z) / 3.0) * 0.6   # rust gathers low down
                r = rust * low
                if n > 1.0 - r * 2.0:
                    c = mix(c, "Rust", 0.7)
                elif n > 0.75 - r * 2.0:
                    c = mix(c, "Rust", 0.3)
            for li in p.loop_indices:
                attr.data[li].color_srgb = (*c, 0.0 if glow else 1.0)   # alpha 0 marks glowing faces (the game makes them emissive)
            p.material_index = 1 if glow else 0
            p.use_smooth = smooth and abs(p.normal.z) < 0.7

    def box(self, size, loc=(0, 0, 0), rot=(0, 0, 0), colour="Rust", edge=None, bevel=0.03, segments=1, rust=0.0,
            glow=False, dent=0.0, origin='center'):
        """A bevelled box. origin='bottom' puts loc at the base centre."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        sx, sy, sz = size
        bmesh.ops.scale(bm, vec=Vector((sx, sy, sz)), verts=bm.verts)
        if origin == 'bottom':
            bmesh.ops.translate(bm, vec=Vector((0, 0, sz / 2)), verts=bm.verts)
        if dent > 0:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
        return self._finish(bm, xform(loc, rot), colour, edge, bevel, segments, rust, False, glow, 40, dent)

    def cyl(self, radius, height, loc=(0, 0, 0), rot=(0, 0, 0), colour="Rust", edge=None, sides=12, radius2=None,
            bevel=0.02, rust=0.0, glow=False, smooth=True, origin='bottom'):
        """A cylinder along Z (or a cone with radius2). origin='bottom' or 'center'."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=radius,
                              radius2=radius if radius2 is None else radius2, depth=height)
        if origin == 'bottom':
            bmesh.ops.translate(bm, vec=Vector((0, 0, height / 2)), verts=bm.verts)
        return self._finish(bm, xform(loc, rot), colour, edge, bevel, 1, rust, smooth, glow, 50, 0)

    def prism(self, profile, length, loc=(0, 0, 0), rot=(0, 0, 0), colour="Rust", edge=None, bevel=0.02, rust=0.0,
              glow=False, centered=True):
        """A 2D outline (list of (x, y), counter-clockwise) extruded along Z by length."""
        bm = bmesh.new()
        z0 = -length / 2 if centered else 0.0
        bottom = [bm.verts.new((x, y, z0)) for x, y in profile]
        top = [bm.verts.new((x, y, z0 + length)) for x, y in profile]
        bm.faces.new(list(reversed(bottom)))
        bm.faces.new(top)
        n = len(profile)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return self._finish(bm, xform(loc, rot), colour, edge, bevel, 1, rust, False, glow, 40, 0)

    def lathe(self, profile, loc=(0, 0, 0), rot=(0, 0, 0), colour="Rust", edge=None, sides=14, rust=0.0, glow=False,
              smooth=True, squash=None):
        """Spins a (radius, z) profile (bottom to top) around Z. Closed at both ends."""
        bm = bmesh.new()
        rings = []
        for r, z in profile:
            ring = []
            for s in range(sides):
                a = 2 * math.pi * s / sides
                ring.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
            rings.append(ring)
        for k in range(len(rings) - 1):
            for s in range(sides):
                t = (s + 1) % sides
                bm.faces.new((rings[k][s], rings[k][t], rings[k + 1][t], rings[k + 1][s]))
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if squash:
            squash(bm, self.rng)
        return self._finish(bm, xform(loc, rot), colour, edge, 0, 1, rust, smooth, glow, 40, 0)

    def rock(self, size, loc=(0, 0, 0), rot=(0, 0, 0), colour="Dust", top=None, rough=0.28, detail=1, sink=0.25):
        """A faceted boulder; top faces get the 'top' colour (rust stains, dust)."""
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=0.5)
        off = Vector((self.rng.random() * 40, self.rng.random() * 40, self.rng.random() * 40))
        for v in bm.verts:
            v.co *= 1.0 + noise.noise(v.co * 2.2 + off) * rough
        # Chisel: a few flat cuts give the big clean facets of stylised rock.
        for _ in range(7):
            n = Vector((self.rng.uniform(-1, 1), self.rng.uniform(-1, 1), self.rng.uniform(-0.3, 1.0))).normalized()
            d = self.rng.uniform(0.3, 0.42)
            for v in bm.verts:
                over = v.co.dot(n) - d
                if over > 0:
                    v.co -= n * over
        bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((0, 0, size[2] * (0.5 - sink))), verts=bm.verts)
        ob = self._finish(bm, xform(loc, rot), colour, colour, 0, 1, 0.0, False, False, 40, 0)
        if top is not None:
            attr = ob.data.color_attributes["Col"]
            for p in ob.data.polygons:
                if p.normal.z > 0.8:
                    for li in p.loop_indices:
                        attr.data[li].color_srgb = (*col(top), 1.0)
        return ob

    def beam(self, a, b, thickness, colour="Rust", edge=None, kind='box', bevel=0.015, rust=0.0, sides=8):
        """A strut from point a to point b: a box beam, an I-beam ('i') or a round pipe ('pipe')."""
        a, b = Vector(a), Vector(b)
        d = b - a
        length = d.length
        mid = (a + b) / 2
        rot_q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        m = Matrix.Translation(mid) @ rot_q.to_matrix().to_4x4()
        t = thickness
        if kind == 'pipe':
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=t / 2, radius2=t / 2, depth=length)
            return self._finish(bm, m, colour, edge, 0, 1, rust, True, False, 40, 0)
        if kind == 'i':
            h, w, f = t, t * 0.8, t * 0.16
            prof = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, -h / 2 + f), (f / 2, -h / 2 + f), (f / 2, h / 2 - f),
                    (w / 2, h / 2 - f), (w / 2, h / 2), (-w / 2, h / 2), (-w / 2, h / 2 - f), (-f / 2, h / 2 - f),
                    (-f / 2, -h / 2 + f), (-w / 2, -h / 2 + f)]
            bm = bmesh.new()
            bottom = [bm.verts.new((x, y, -length / 2)) for x, y in prof]
            top = [bm.verts.new((x, y, length / 2)) for x, y in prof]
            bm.faces.new(list(reversed(bottom)))
            bm.faces.new(top)
            for i in range(len(prof)):
                j = (i + 1) % len(prof)
                bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return self._finish(bm, m, colour, edge, bevel, 1, rust, False, False, 40, 0)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector((t, t, length)), verts=bm.verts)
        return self._finish(bm, m, colour, edge, bevel, 1, rust, False, False, 40, 0)

    # ---- dread layer and real-world fittings -------------------------------------------------------------------

    def streaks(self, origin, right, down, normal, width, count, length=(0.3, 1.2), colour="Dried", thick=0.008):
        """Rust running down a surface like old blood: tapered strips on the plane at origin.
        right/down/normal are unit vectors of the surface; width is how far along 'right' they spread."""
        o, r, d, n = Vector(origin), Vector(right), Vector(down), Vector(normal)
        for k in range(count):
            u = self.rng.uniform(0.0, width)
            w = self.rng.uniform(0.04, 0.16)
            L = self.rng.uniform(*length)
            base = o + r * u + n * (0.012 + 0.004 * k)   # each streak on its own layer: they never share a plane
            pts = [base, base + r * w, base + r * (w * 0.62) + d * (L * 0.55), base + r * (w * 0.45) + d * L,
                   base + r * (w * 0.3) + d * (L * 0.6)]
            bm = bmesh.new()
            front = [bm.verts.new(p + n * thick) for p in pts]
            back = [bm.verts.new(p) for p in pts]
            bm.faces.new(front)
            bm.faces.new(list(reversed(back)))
            for i in range(len(pts)):
                j = (i + 1) % len(pts)
                bm.faces.new((back[i], back[j], front[j], front[i]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            c = mix(colour, "DriedLight", self.rng.uniform(0.0, 0.5))
            self._finish(bm, Matrix.Identity(4), c, c, 0, 1, 0.0, False, False, 40, 0)

    def chain(self, top, length, link=0.11, thick=0.022, colour="Gunmetal", sway=(0.0, 0.0)):
        """A hanging chain of alternating links from 'top' straight down (sway tilts it, degrees x/y)."""
        t = Vector(top)
        tilt = Euler((math.radians(sway[0]), math.radians(sway[1]), 0)).to_matrix()
        down = tilt @ Vector((0, 0, -1))
        n = max(1, int(length / (link * 0.8)))
        for i in range(n):
            c = t + down * (i * link * 0.8 + link / 2)
            yaw = 90 if i % 2 else 0
            m = Matrix.Translation(c) @ tilt.to_4x4() @ Matrix.Rotation(math.radians(yaw), 4, 'Z')
            for sx in (-1, 1):   # the two long sides
                bm = bmesh.new()
                bmesh.ops.create_cube(bm, size=1.0)
                bmesh.ops.scale(bm, vec=Vector((thick, thick, link)), verts=bm.verts)
                bmesh.ops.translate(bm, vec=Vector((sx * link * 0.28, 0, 0)), verts=bm.verts)
                self._finish(bm, m, colour, None, 0, 1, 0.3, False, False, 40, 0)
            for sz in (-1, 1):   # the two ends
                bm = bmesh.new()
                bmesh.ops.create_cube(bm, size=1.0)
                bmesh.ops.scale(bm, vec=Vector((link * 0.6, thick, thick)), verts=bm.verts)
                bmesh.ops.translate(bm, vec=Vector((0, 0, sz * link * 0.5)), verts=bm.verts)
                self._finish(bm, m, colour, None, 0, 1, 0.3, False, False, 40, 0)
        return t + down * (n * link * 0.8 + link * 0.4)

    def hook(self, top, size=0.45, colour="Steel", yaw=0.0):
        """A meat hook hanging from 'top' (an eye, a shank, a curve and a point)."""
        t = Vector(top)
        r = Matrix.Rotation(math.radians(yaw), 3, 'Z')
        pts = [(0, 0), (0, -0.35), (0.02, -0.55), (0.12, -0.7), (0.26, -0.68), (0.32, -0.55), (0.3, -0.42)]
        pts = [t + r @ Vector((x * size / 0.45, 0, z * size / 0.45)) for x, z in pts]
        for i in range(len(pts) - 1):
            self.beam(pts[i], pts[i + 1], 0.035 * size / 0.45, colour=colour, kind='pipe', sides=6, rust=0.4)
        self.box((0.07, 0.03, 0.09), t + Vector((0, 0, 0.03)), colour=colour, bevel=0.0)

    def rail(self, a, b, height=1.1, colour="YardYellow", post_every=1.8, toe=True):
        """A guardrail from a to b: posts, a top rail, a mid rail and a toe board (OSHA-style)."""
        a, b = Vector(a), Vector(b)
        d = b - a
        n = max(1, int(d.length / post_every))
        for i in range(n + 1):
            p = a + d * (i / n)
            self.beam(p, p + Vector((0, 0, height)), 0.045, colour=colour, kind='pipe', sides=6, rust=0.3)
        up = Vector((0, 0, height))
        self.beam(a + up, b + up, 0.045, colour=colour, kind='pipe', sides=6, rust=0.3)
        self.beam(a + up * 0.5, b + up * 0.5, 0.035, colour=colour, kind='pipe', sides=6, rust=0.3)
        if toe:
            self.beam(a + Vector((0, 0, 0.06)), b + Vector((0, 0, 0.06)), 0.1, colour=colour, rust=0.3, bevel=0.0)

    def grating(self, a, b, width, colour="Gunmetal", pitch=0.08):
        """Open steel bar grating from a to b (centre line), 'width' wide: you can see through it."""
        a, b = Vector(a), Vector(b)
        d = (b - a)
        side = Vector((-d.y, d.x, 0)).normalized()
        n = max(2, int(width / pitch))
        for i in range(n + 1):
            o = side * (-width / 2 + width * i / n)
            self.beam(a + o, b + o, 0.03, colour=colour, rust=0.25, bevel=0.0)
        k = max(1, int(d.length / 0.6))
        for i in range(k + 1):
            p = a + d * (i / k) - Vector((0, 0, 0.015))
            self.beam(p - side * width / 2, p + side * width / 2, 0.025, colour=colour, bevel=0.0)

    def caged_ladder(self, base, height, out, colour="YardYellow", cage_from=2.3, landing_every=0.0):
        """A fixed vertical ladder with a safety cage (stiles, rungs every 0.3 m, hoops every 0.9 m)."""
        b = Vector(base)
        o = Vector(out).normalized()
        s = Vector((-o.y, o.x, 0))
        up = Vector((0, 0, 1))
        for k in (-1, 1):
            self.beam(b + s * 0.22 * k, b + s * 0.22 * k + up * height, 0.05, colour=colour, kind='pipe', sides=6, rust=0.35)
        for i in range(int(height / 0.3)):
            z = 0.3 * (i + 1)
            self.beam(b + s * -0.22 + up * z, b + s * 0.22 + up * z, 0.03, colour="Steel", kind='pipe', sides=5)
        # Cage: hoops behind the climber, and vertical straps joining them.
        hoop = []
        for j in range(7):
            ang = math.pi * j / 6
            hoop.append(s * (-math.cos(ang) * 0.38) + o * (math.sin(ang) * 0.62 + 0.05))
        z = cage_from
        while z < height + 0.9:
            for j in range(len(hoop) - 1):
                self.beam(b + hoop[j] + up * z, b + hoop[j + 1] + up * z, 0.035, colour=colour, rust=0.3, bevel=0.0)
            z += 0.9
        for j in (1, 3, 5):
            self.beam(b + hoop[j] + up * cage_from, b + hoop[j] + up * (height + 0.9), 0.03, colour=colour, rust=0.3, bevel=0.0)
        if landing_every > 0:
            z = landing_every
            while z < height - 1.5:
                c = b + o * 0.45 + s * 0.95 + up * z
                self.grating(c - s * 0.6, c + s * 0.6, 1.0)
                self.rail(c - s * 0.6 + o * 0.5, c + s * 0.6 + o * 0.5, 1.1, colour)
                self.rail(c + s * 0.6 - o * 0.5, c + s * 0.6 + o * 0.5, 1.1, colour)
                z += landing_every


    def collider(self, centre, size, yaw=0.0):
        """An upright collision box for the game: centre and size in metres (Blender axes), yaw in degrees."""
        h = size[2]
        if 0.35 <= h < 1.1:
            print(f"[collider] {self.name}: height {h:.2f} breaks the no-stuck rule (use < 0.35 or >= 1.1)")
        self.colliders.append({"c": [round(v, 3) for v in centre], "s": [round(v, 3) for v in size], "yaw": round(yaw, 2)})

    def resolve(self):
        """Pushes one face of every z-fighting pair 2.5 mm forward (the later part), so one surface is always
        clearly in front. Repeats until the audit is clean (or gives up after a few rounds)."""
        for _ in range(5):
            if self.audit(False) == 0:
                return 0
            for part, n, d in self.conflicts:
                me = self.parts[part].data
                for v in me.vertices:
                    if abs(n.dot(v.co) - d) < 0.0025:
                        v.co += n * 0.0025
        return self.audit()

    # ---- finishing ---------------------------------------------------------------------------------------------

    def audit(self, verbose=True):
        """Finds z-fighting: faces of two different parts lying in the same plane, facing the same way, and
        overlapping by more than a few millimetres (separating-axis test in the plane). Prints and counts them."""
        buckets = {}
        faces = []
        face_index = []
        for pi, p in enumerate(self.parts):
            for f in p.data.polygons:
                if f.area < 1e-6:
                    continue
                face_index.append(f.index)
                n = f.normal.copy()
                d = n.dot(f.center)
                u = n.orthogonal().normalized()
                v = n.cross(u)
                poly = [(p.data.vertices[i].co.dot(u), p.data.vertices[i].co.dot(v)) for i in f.vertices]
                key = (round(n.x, 2), round(n.y, 2), round(n.z, 2))
                faces.append((pi, n, d, poly, f.center.copy(), u, v))
                buckets.setdefault((key, int(math.floor(d / 0.002))), []).append(len(faces) - 1)

        def separated(pa, pb, tol=0.004):
            for poly in (pa, pb):
                for i in range(len(poly)):
                    x0, y0 = poly[i]
                    x1, y1 = poly[(i + 1) % len(poly)]
                    ax, ay = y0 - y1, x1 - x0
                    ln = math.hypot(ax, ay)
                    if ln < 1e-9:
                        continue
                    ax, ay = ax / ln, ay / ln
                    a_ = [x * ax + y * ay for x, y in pa]
                    b_ = [x * ax + y * ay for x, y in pb]
                    if min(max(a_), max(b_)) - max(min(a_), min(b_)) < tol:
                        return True
            return False

        # Speed-up only: a 2D box per face in its bucket's plane, so faces far apart in the plane are never
        # compared (thousands of decal faces share a plane). The margin covers the small normal differences
        # within a bucket, so every pair the full test could flag is still tested.
        boxes = {}

        def box_of(fi, key):
            b = boxes.get((fi, key))
            if b is None:
                nk = Vector(key).normalized() if Vector(key).length > 1e-9 else faces[fi][1]
                bu = nk.orthogonal().normalized()
                bv = nk.cross(bu)
                me = self.parts[faces[fi][0]].data
                xs = [me.vertices[i].co.dot(bu) for i in me.polygons[face_index[fi]].vertices]
                ys = [me.vertices[i].co.dot(bv) for i in me.polygons[face_index[fi]].vertices]
                ext = max(max(xs) - min(xs), max(ys) - min(ys))
                m = 0.01 + 0.02 * ext
                b = (min(xs) - m, min(ys) - m, max(xs) + m, max(ys) + m)
                boxes[(fi, key)] = b
            return b

        found = 0
        self.conflicts = []
        for (key, k), items in buckets.items():
            others = items + buckets.get((key, k + 1), [])
            if len(others) > 64:
                order = sorted(others, key=lambda fi: box_of(fi, key)[0])
                pairs = []
                active = []
                for fi in order:
                    bx = box_of(fi, key)
                    active = [g for g in active if box_of(g, key)[2] >= bx[0]]
                    for g in active:
                        bg = box_of(g, key)
                        if bg[1] <= bx[3] and bx[1] <= bg[3]:
                            pairs.append((min(fi, g), max(fi, g)))
                    active.append(fi)
                # Same pairs, same order as the plain double loop below (i from items, j after it in others).
                pos_i = {f: n for n, f in enumerate(items)}
                pos_j = {f: n for n, f in enumerate(others)}
                cand = sorted((p for p in set(pairs) if p[0] in pos_i), key=lambda p: (pos_i[p[0]], pos_j[p[1]]))
            else:
                cand = [(i, j) for i in items for j in others if j > i]
            for i, j in cand:
                a, b = faces[i], faces[j]
                if a[0] == b[0] or abs(a[2] - b[2]) > 0.002:
                    continue
                # Re-project b into a's plane basis (normals match, so the bases may differ by rotation).
                pb = [(x * b[5].dot(a[5]) + y * b[6].dot(a[5]), x * b[5].dot(a[6]) + y * b[6].dot(a[6])) for x, y in b[3]]
                if not separated(a[3], pb):
                    found += 1
                    self.conflicts.append((max(a[0], b[0]), a[1], a[2]))
                    if verbose and found <= 15:
                        print(f"[z-fight] {self.name}: parts {a[0]} and {b[0]} share a plane near {tuple(round(c, 2) for c in a[4])}")
        if found and verbose:
            print(f"[z-fight] {self.name}: {found} overlapping coplanar face pairs")
        return found

    def build(self, ao=True, ao_distance=1.2, ao_strength=0.75, gradient=0.22):
        """Joins the parts, adds the light gradient and baked ambient occlusion. Returns the object."""
        Asset.issues += self.resolve()
        colliders = self.colliders
        if getattr(self, "auto_collider", False):
            xs, ys, zs = [], [], []
            for p in self.parts:
                for v in p.data.vertices:
                    xs.append(v.co.x)
                    ys.append(v.co.y)
                    zs.append(v.co.z)
            top = max(1.1, max(zs))
            colliders = [{"c": [round((min(xs) + max(xs)) / 2, 3), round((min(ys) + max(ys)) / 2, 3), round(top / 2, 3)],
                          "s": [round(max(xs) - min(xs), 3), round(max(ys) - min(ys), 3), round(top, 3)], "yaw": 0.0}]
        bm = bmesh.new()
        for p in self.parts:
            bm.from_mesh(p.data)
        for p in self.parts:
            me = p.data
            bpy.data.objects.remove(p)
            bpy.data.meshes.remove(me)
        self.parts = []
        ob = mesh_object(self.name, bm)
        me = ob.data
        me.materials.clear()
        me.materials.append(toon_material())
        me.materials.append(glow_material())

        # The glow flag: joining the parts loses their material indices, so read it back from the vertex alpha
        # (_paint writes alpha 0 on glowing faces): those faces get the glow slot and keep alpha 0 below.
        attr = me.color_attributes["Col"]
        for p in me.polygons:
            p.material_index = 1 if attr.data[p.loop_indices[0]].color[3] < 0.5 else 0

        # Light from above: tops a touch lighter, undersides and the base darker.
        zs = [v.co.z for v in me.vertices]
        z0, z1 = min(zs), max(zs)
        span = max(0.5, z1 - z0)
        for p in me.polygons:
            if p.material_index == 1:
                continue
            up = 1.0 + gradient * p.normal.z * 0.5
            for li in p.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                h = (v.z - z0) / span
                k = up * (1.0 - gradient * 0.6 * (1.0 - min(1.0, h * 2.5)))
                c = attr.data[li].color_srgb
                attr.data[li].color_srgb = (min(1, c[0] * k), min(1, c[1] * k), min(1, c[2] * k), 1.0)

        if ao:
            bake_ao(ob, ao_distance, ao_strength)
        me.color_attributes.active_color = me.color_attributes["Col"]
        COLLIDERS[ob.name] = colliders
        return ob


# ---------------------------------------------------------------------------------------------------------------
# Ambient occlusion bake (Cycles, into the vertex colours)
# ---------------------------------------------------------------------------------------------------------------

def bake_ao(ob, distance, strength):
    scene = bpy.context.scene
    engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 48
    scene.cycles.device = 'CPU'
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = distance

    hidden = []
    for o in scene.objects:
        if o is not ob and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    # A floor, so the base gets contact shadow.
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=200)
    floor = mesh_object("_bake_floor", bm)
    z0 = min((ob.matrix_world @ v.co).z for v in ob.data.vertices)
    floor.location.z = z0 - 0.002

    me = ob.data
    ao_attr = me.color_attributes.new("AO", 'BYTE_COLOR', 'CORNER')
    for o in list(bpy.context.scene.objects):
        if o is not None:
            o.select_set(False)
    me.color_attributes.active_color = ao_attr
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')

    c_attr = me.color_attributes["Col"]
    ao_attr = me.color_attributes["AO"]
    for i in range(len(me.loops)):
        a = max(ao_attr.data[i].color[0], 0.35)  # buried vertices (inside another part) only darken a little
        k = 1.0 - strength * (1.0 - a)
        c = c_attr.data[i].color_srgb
        if c[3] < 0.5:
            continue   # glowing faces stay at full brightness
        c_attr.data[i].color_srgb = (c[0] * k, c[1] * k, c[2] * k, c[3])
    me.color_attributes.remove(me.color_attributes["AO"])

    fm = floor.data
    bpy.data.objects.remove(floor)
    bpy.data.meshes.remove(fm)
    for o in hidden:
        o.hide_render = False
    scene.render.engine = engine


# ---------------------------------------------------------------------------------------------------------------
# Preview look: toon bands, haze fog, ink outlines (close to the game's Toon.shader + InkOutline)
# ---------------------------------------------------------------------------------------------------------------

LOOK = {
    "light": (1.0, 0.86, 0.7),     # sunlit band tint (warm haze sun)
    "shadow": (0.5, 0.46, 0.56),   # shadow band tint (cool, so shade reads as shade, not black)
    "haze": col("Haze"),
    "fog_start": 25.0,
    "fog_end": 140.0,
    "fog_max": 0.85,
}


def _mix_node(nodes, blend='MIX'):
    n = nodes.new("ShaderNodeMix")
    n.data_type = 'RGBA'
    n.blend_type = blend
    fac = next(s for s in n.inputs if s.name == "Factor" and s.type == 'VALUE')
    a = next(s for s in n.inputs if s.name == "A" and s.type == 'RGBA')
    b = next(s for s in n.inputs if s.name == "B" and s.type == 'RGBA')
    out = next(s for s in n.outputs if s.type == 'RGBA')
    return n, fac, a, b, out


def _fog(nodes, links, colour_socket):
    cam = nodes.new("ShaderNodeCameraData")
    depth = cam.outputs.get("View Z Depth") or cam.outputs[1]
    rng = nodes.new("ShaderNodeMapRange")
    rng.inputs["From Min"].default_value = LOOK["fog_start"]
    rng.inputs["From Max"].default_value = LOOK["fog_end"]
    rng.inputs["To Max"].default_value = LOOK["fog_max"]
    links.new(depth, rng.inputs["Value"])
    fog_mix, fac, a, b, out = _mix_node(nodes)
    fog_mix.name = "FogMix"
    links.new(rng.outputs["Result"], fac)
    links.new(colour_socket, a)
    b.default_value = (*_lin(LOOK["haze"]), 1.0)
    return out


def _lin(c):
    """sRGB -> linear (node colour sockets are linear)."""
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def _material(name):
    m = bpy.data.materials.get(name)
    if m is not None:
        return m, None, None
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nodes, links = m.node_tree.nodes, m.node_tree.links
    nodes.clear()
    return m, nodes, links


def toon_material():
    m, nodes, links = _material("HP_Toon")
    if nodes is None:
        return m
    attr = nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Col"
    diffuse = nodes.new("ShaderNodeBsdfDiffuse")
    to_rgb = nodes.new("ShaderNodeShaderToRGB")
    links.new(diffuse.outputs[0], to_rgb.inputs[0])
    bw = nodes.new("ShaderNodeRGBToBW")
    links.new(to_rgb.outputs["Color"], bw.inputs[0])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'CONSTANT'
    els = ramp.color_ramp.elements
    els[0].position = 0.0
    els[0].color = (0, 0, 0, 1)
    els[1].position = 0.12
    els[1].color = (0.74, 0.74, 0.74, 1)
    e = els.new(0.42)
    e.color = (1, 1, 1, 1)
    links.new(bw.outputs[0], ramp.inputs["Fac"])
    tint_mix, fac, a, b, tint = _mix_node(nodes)
    tint_mix.name = "TintMix"
    links.new(ramp.outputs["Color"], fac)
    a.default_value = (*LOOK["shadow"], 1.0)
    b.default_value = (*LOOK["light"], 1.0)
    _, fac2, a2, b2, lit = _mix_node(nodes, 'MULTIPLY')
    fac2.default_value = 1.0
    links.new(attr.outputs["Color"], a2)
    links.new(tint, b2)
    fogged = _fog(nodes, links, lit)
    em = nodes.new("ShaderNodeEmission")
    links.new(fogged, em.inputs["Color"])
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(em.outputs[0], out.inputs["Surface"])
    return m


def glow_material():
    m, nodes, links = _material("HP_Glow")
    if nodes is None:
        return m
    attr = nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Col"
    em = nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 2.2
    links.new(attr.outputs["Color"], em.inputs["Color"])
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(em.outputs[0], out.inputs["Surface"])
    return m


def setup_look(sun_elevation=28.0, sun_azimuth=325.0, haze=None, fog=None, lines=True, line_px=1.6):
    """World, sun, colour management, ink outlines and render settings for preview renders."""
    scene = bpy.context.scene
    if haze is not None:
        LOOK["haze"] = col(haze)
    if fog is not None:
        LOOK["fog_start"], LOOK["fog_end"], LOOK["fog_max"] = fog

    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    try:
        world.use_nodes = True
    except Exception:
        pass
    bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
    if bg is None:
        world.node_tree.nodes.clear()
        bg = world.node_tree.nodes.new("ShaderNodeBackground")
        out = world.node_tree.nodes.new("ShaderNodeOutputWorld")
        world.node_tree.links.new(bg.outputs[0], out.inputs[0])
    bg.inputs["Color"].default_value = (*_lin(LOOK["haze"]), 1.0)
    bg.inputs["Strength"].default_value = 1.0
    # Sky: the haze colour at the horizon (so the fogged ground melts into it), a deeper rust overhead.
    try:
        nt = world.node_tree
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(tc.outputs["Generated"], sep.inputs[0])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.name = "SkyRamp"
        ramp.color_ramp.elements[0].position = 0.0
        ramp.color_ramp.elements[0].color = (*_lin(LOOK["haze"]), 1.0)
        ramp.color_ramp.elements[1].position = 0.8
        ramp.color_ramp.elements[1].color = (*_lin(shade("Haze", 0.72)), 1.0)
        nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
        # The camera always sees the sky at full strength; set_mood only dims the light it casts.
        bg.name = "Ambient"
        cam_bg = nt.nodes.new("ShaderNodeBackground")
        cam_bg.name = "SkyCam"
        nt.links.new(ramp.outputs["Color"], cam_bg.inputs["Color"])
        path = nt.nodes.new("ShaderNodeLightPath")
        mixer = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(path.outputs["Is Camera Ray"], mixer.inputs[0])
        nt.links.new(bg.outputs[0], mixer.inputs[1])
        nt.links.new(cam_bg.outputs[0], mixer.inputs[2])
        out_node = next(n for n in nt.nodes if n.type == 'OUTPUT_WORLD')
        nt.links.new(mixer.outputs[0], out_node.inputs["Surface"])
    except Exception as e:
        print("sky gradient skipped:", e)

    sun_data = bpy.data.lights.new("Sun", 'SUN')
    sun_data.energy = 3.5
    sun_data.angle = math.radians(1.5)
    sun = link(bpy.data.objects.new("Sun", sun_data))
    sun.rotation_euler = Euler((math.radians(90 - sun_elevation), 0, math.radians(sun_azimuth)), 'XYZ')

    for engine in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    try:
        scene.eevee.taa_render_samples = 32
        scene.eevee.use_shadows = True
    except AttributeError:
        pass
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.render.image_settings.file_format = 'PNG'

    if lines:
        scene.render.use_freestyle = True
        scene.render.line_thickness_mode = 'ABSOLUTE'
        scene.render.line_thickness = line_px
        vl = scene.view_layers[0]
        fs = vl.freestyle_settings
        fs.crease_angle = math.radians(140)
        ls = fs.linesets[0] if len(fs.linesets) else fs.linesets.new("Ink")
        ls.select_by_visibility = True
        ls.select_silhouette = True
        ls.select_border = True
        ls.select_crease = True
        if ls.linestyle is None:
            ls.linestyle = bpy.data.linestyles.new("Ink")
        style = ls.linestyle
        style.color = (0.07, 0.04, 0.03)
        style.thickness = line_px
        try:
            fade = style.alpha_modifiers.new("Fade", 'DISTANCE_FROM_CAMERA')
            fade.range_min = LOOK["fog_start"]
            fade.range_max = LOOK["fog_end"]
            fade.mapping = 'LINEAR'
            fade.invert = True
        except Exception:
            pass
    return scene


def ground(size=60.0, colour="Dust", patch="DustShadow", seed=3, lumps=0.25):
    """A gently lumpy dust ground with soft darker patches (colour blended per vertex, no hard squares)."""
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=120, y_segments=120, size=size / 2)
    off = Vector((seed * 7.1, seed * 3.3, 0))
    for v in bm.verts:
        v.co.z = noise.noise(v.co * 0.08 + off) * lumps
    ob = mesh_object("Ground", bm)
    me = ob.data
    attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for loop in me.loops:
        v = me.vertices[loop.vertex_index].co
        n = noise.noise(v * 0.05 + off * 2) * 0.7 + noise.noise(v * 0.23 + off) * 0.3
        t = min(1.0, max(0.0, (n + 0.15) * 1.6))
        attr.data[loop.index].color_srgb = (*mix(colour, patch, t * 0.45), 1.0)
    me.materials.append(toon_material())
    return ob


def set_fog(start, end, strength):
    """Moves the haze (all materials and the ink-line fade) for the next render."""
    for m in bpy.data.materials:
        if m.node_tree is None:
            continue
        for n in m.node_tree.nodes:
            if n.type == 'MAP_RANGE':
                n.inputs["From Min"].default_value = start
                n.inputs["From Max"].default_value = end
                n.inputs["To Max"].default_value = strength
    for style in bpy.data.linestyles:
        for mod in style.alpha_modifiers:
            if mod.type == 'DISTANCE_FROM_CAMERA':
                mod.range_min, mod.range_max = start, end


def camera(name, target, distance, yaw=35.0, pitch=18.0, lens=45.0):
    """A camera looking at target from yaw/pitch degrees and distance."""
    cam_data = bpy.data.cameras.new(name)
    cam_data.lens = lens
    cam_data.clip_end = 2000
    cam = link(bpy.data.objects.new(name, cam_data))
    t = Vector(target)
    y, p = math.radians(yaw), math.radians(pitch)
    cam.location = t + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * distance
    cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler()
    return cam


def frame(ob, yaw=35.0, pitch=16.0, lens=45.0, margin=1.25):
    """A camera framing an object."""
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre = (lo + hi) / 2
    size = hi - lo
    fov_v = 2 * math.atan(10.125 / lens)   # 36 mm sensor, 16:9
    fov_h = 2 * math.atan(18.0 / lens)
    across = math.hypot(size.x, size.y)    # the widest the footprint can look from any side
    tall = size.z * math.cos(math.radians(pitch)) + across * math.sin(math.radians(pitch))
    dist = max(tall / 2 / math.tan(fov_v / 2), across / 2 / math.tan(fov_h / 2)) * margin + across / 2
    return camera("Cam_" + ob.name, centre, dist, yaw, pitch, lens)


def render(cam, path):
    scene = bpy.context.scene
    scene.camera = cam
    scene.render.filepath = path
    try:
        bpy.ops.render.render(write_still=True)
    except RuntimeError:
        # The file is open somewhere (an image viewer): save next to it instead of stopping the batch.
        alt = path[:-4] + "_new.png"
        bpy.data.images["Render Result"].save_render(alt)
        print("render target locked, saved", alt)
        return
    print("rendered", path)


def merge_colliders(path, names):
    """Writes the collision boxes of 'names' into a colliders json (same format as colliders.json), keeping the
    entries already there for other models (so a partial export never drops the rest)."""
    import json
    import os
    models = {}
    if os.path.exists(path):
        with open(path) as fh:
            for m in json.load(fh).get("models", []):
                models[m["name"]] = m
    for n in names:
        models[n] = {"name": n, "boxes": COLLIDERS.get(n, [])}
    with open(path, "w") as fh:
        json.dump({"models": list(models.values())}, fh, indent=1)


def export_fbx(ob, path):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    loc = ob.location.copy()
    ob.location = (0, 0, 0)
    tri = ob.modifiers.new("Triangulate", 'TRIANGULATE')   # Blender triangulates concave faces correctly; Unity would drop them
    tri.quad_method = 'BEAUTY'
    tri.ngon_method = 'BEAUTY'
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', colors_type='SRGB', mesh_smooth_type='FACE',
                             use_mesh_modifiers=True, bake_space_transform=True)
    ob.modifiers.remove(tri)
    ob.location = loc


def set_mood(light, shadow, haze, sky_top, fog, sun_colour, sun_energy, sun_elevation, sun_azimuth=325.0, world=1.0):
    """Changes the time of day for the next renders: band tints, haze, sky, fog and the sun."""
    LOOK["haze"] = col(haze)
    for m in bpy.data.materials:
        if m.node_tree is None:
            continue
        nodes = m.node_tree.nodes
        tint = nodes.get("TintMix")
        if tint is not None:
            next(s for s in tint.inputs if s.name == "A" and s.type == 'RGBA').default_value = (*light_tuple(shadow), 1.0)
            next(s for s in tint.inputs if s.name == "B" and s.type == 'RGBA').default_value = (*light_tuple(light), 1.0)
        fog_mix = nodes.get("FogMix")
        if fog_mix is not None:
            next(s for s in fog_mix.inputs if s.name == "B" and s.type == 'RGBA').default_value = (*_lin(col(haze)), 1.0)
    set_fog(*fog)
    w = bpy.context.scene.world
    ramp = w.node_tree.nodes.get("SkyRamp")
    if ramp is not None:
        ramp.color_ramp.elements[0].color = (*_lin(col(haze)), 1.0)
        ramp.color_ramp.elements[1].color = (*_lin(col(sky_top)), 1.0)
    bg = w.node_tree.nodes.get("Ambient")
    if bg is not None:
        bg.inputs["Strength"].default_value = world
    sun = bpy.data.objects.get("Sun")
    if sun is not None:
        sun.data.color = light_tuple(sun_colour)
        sun.data.energy = sun_energy
        sun.rotation_euler = Euler((math.radians(90 - sun_elevation), 0, math.radians(sun_azimuth)), 'XYZ')


def light_tuple(c):
    return tuple(c) if isinstance(c, tuple) else col(c)


def lamp_light(location, colour="Sodium", energy=900.0, size=55.0, name="LampLight"):
    """A spot light pointing straight down (lamp heads)."""
    d = bpy.data.lights.new(name, 'SPOT')
    d.energy = energy
    d.color = col(colour)
    d.spot_size = math.radians(size * 2)
    d.spot_blend = 0.6
    d.shadow_soft_size = 0.2
    ob = link(bpy.data.objects.new(name, d))
    ob.location = location
    return ob
