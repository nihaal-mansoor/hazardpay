"""Shared helpers for the art-reference frames (docs/art/references).
Stage A: build a scene with primitives + exported FBX (read-only) and render data passes (albedo, lit, normal, depth, mask, glow) to .npy.
Stage B (refstyles.py): turn the passes into six art directions with numpy.
Run through refs_run.py. Nothing here touches HazardPay/."""
import bpy, math, os, random
import numpy as np
from mathutils import Vector, Matrix, noise

W, H = 1600, 900
MODELS = "E:/Code/Game/HazardPay/My project/Assets/_Project/Art/Models/"
CACHE = os.environ.get("REF_CACHE", "C:/Users/Nihaal/AppData/Local/Temp/claude/392c7985d55cbb67/0449b8d0-e529-4488-9051-b74965ef792c/scratchpad/refcache")


def lin(h, a=1.0):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    c = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
    return (c[0], c[1], c[2], a)


def srgb_np(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)


def rgb(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], dtype=np.float32)  # display-space


# ------------------------------------------------------------------ scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.resolution_percentage = 100
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Standard'
    sc.display_settings.display_device = 'sRGB'
    try:
        sc.eevee.taa_render_samples = 24
    except Exception:
        pass
    for a, v in (('use_raytracing', True), ('use_shadows', True)):
        try:
            setattr(sc.eevee, a, v)
        except Exception:
            pass
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    sc.world = w
    return sc


def world_color(c, strength=1.0):
    nt = bpy.context.scene.world.node_tree
    bg = nt.nodes.get('Background')
    bg.inputs[0].default_value = c
    bg.inputs[1].default_value = strength


def _col_attr(me, colour, alpha=1.0):
    ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
    n = len(me.loops)
    arr = np.tile(np.array([colour[0], colour[1], colour[2], alpha], dtype=np.float32), n)
    ca.data.foreach_set("color", arr)


def prim(kind, loc=(0, 0, 0), scale=(1, 1, 1), rot=(0, 0, 0), colour="#8E4A2A", glow=False, tag=0, smooth=False, seg=12, parent=None, name=None):
    """kind: cube cyl cone sphere. cube = 1 m, cyl/cone = radius 1 x height 1, sphere = radius 1 (so scale = size)."""
    if kind == 'cube':
        bpy.ops.mesh.primitive_cube_add(size=1)
    elif kind == 'cyl':
        bpy.ops.mesh.primitive_cylinder_add(vertices=seg, radius=1, depth=1)
    elif kind == 'cone':
        bpy.ops.mesh.primitive_cone_add(vertices=seg, radius1=1, radius2=0, depth=1)
    elif kind == 'cone_t':
        bpy.ops.mesh.primitive_cone_add(vertices=seg, radius1=1, radius2=0.55, depth=1)
    elif kind == 'sphere':
        bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(4, seg // 2), radius=1)
    ob = bpy.context.active_object
    if name:
        ob.name = name
    ob.location, ob.scale = loc, scale
    ob.rotation_euler = [math.radians(a) for a in rot]
    me = ob.data
    c = colour if isinstance(colour, tuple) else lin(colour)
    _col_attr(me, c, 0.0 if glow else 1.0)
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    ob.pass_index = tag
    if parent:
        ob.parent = parent
    return ob


def empty(loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    e = bpy.data.objects.new("grp", None)
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    e.rotation_euler = [math.radians(a) for a in rot]
    e.scale = (scale, scale, scale) if not isinstance(scale, tuple) else scale
    return e


def fbx(path, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0, tag=0, folder="Dross", tint=None):
    """Imports an exported FBX (read only). Returns the root empty; meshes are children."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MODELS + folder + "/" + path + ".fbx")
    new = [o for o in bpy.data.objects if o not in before]
    root = empty(loc, rot, scale)
    for o in new:
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
            continue
        o.pass_index = tag
        o.data.materials.clear()
        if o.parent is None:
            mw = o.matrix_world.copy()
            o.parent = root
            o.matrix_parent_inverse = Matrix.Identity(4)
            o.matrix_basis = mw
        if "Col" not in o.data.color_attributes:
            _col_attr(o.data, lin("#8E4A2A"))
        if tint is not None:
            ca = o.data.color_attributes["Col"]
            n = len(ca.data)
            buf = np.empty(n * 4, dtype=np.float32)
            ca.data.foreach_get("color", buf)
            b = buf.reshape(n, 4)
            b[:, :3] *= np.array(tint, dtype=np.float32)
            ca.data.foreach_set("color", b.ravel())
    return root


def person(loc, yaw=0, colour="#E8742A", pose="stand", carry=False, tag=0, scale=1.0, helmet_lamp=False):
    """Contractor built from primitives. yaw degrees about Z (0 faces +Y). Returns root."""
    r = empty(loc, (0, 0, yaw), scale)
    suit, dark, glove = colour, "#2E2624", "#1E1C1B"
    run = pose == "run"
    lean = 12 if run else 0
    # legs
    for s in (-1, 1):
        a = (35 * s) if run else 0
        prim('cyl', (0.12 * s, 0.35 * math.sin(math.radians(a)) * 0.0, 0.45), (0.1, 0.1, 0.9), (a, 0, 0), dark, tag=tag, parent=r, seg=8)
    prim('cube', (0, 0, 1.0), (0.46, 0.3, 0.5), (lean, 0, 0), suit, tag=tag, parent=r)
    prim('cube', (0, 0.02, 1.38), (0.54, 0.34, 0.3), (lean, 0, 0), suit, tag=tag, parent=r)
    prim('sphere', (0, 0.06 if run else 0, 1.68), (0.17, 0.19, 0.19), (0, 0, 0), "#EDE6DA", tag=tag, parent=r, seg=10)
    if helmet_lamp:
        prim('sphere', (0, 0.2, 1.72), (0.07, 0.05, 0.07), (0, 0, 0), "#FFB347", glow=True, tag=tag, parent=r, seg=6)
    prim('cyl', (0, -0.22, 1.2), (0.17, 0.12, 0.5), (0, 0, 0), "#C9A23A", tag=tag, parent=r, seg=8)  # tank pack
    for s in (-1, 1):
        if carry:
            prim('cyl', (0.3 * s, 0.32, 1.28), (0.07, 0.07, 0.55), (-80, 0, 0), suit, tag=tag, parent=r, seg=8)
        else:
            ang = (50 * s) if run else 0
            prim('cyl', (0.34 * s, 0, 1.12), (0.07, 0.07, 0.7), (ang, 0, 0), suit, tag=tag, parent=r, seg=8)
    return r


def terrain(size=500, res=70, amp=3.0, seed=3, flat=None, bumps=(), colour="#A8764F", dark="#6B4A36", z0=0.0, scale_n=0.02, centre=(0, 0)):
    """Faceted low-poly ground. flat(x,y)->0..1 keeps an area level. bumps = (x,y,radius,height)."""
    import bmesh
    bm = bmesh.new()
    n = res
    step = size / n
    verts = {}
    for i in range(n + 1):
        for j in range(n + 1):
            x = centre[0] - size / 2 + i * step
            y = centre[1] - size / 2 + j * step
            h = noise.fractal(Vector((x * scale_n + seed * 10, y * scale_n, 0)), 1.0, 2.0, 4) * amp
            for bx, by, br, bh in bumps:
                d = math.hypot(x - bx, y - by) / br
                if d < 1.6:
                    h += bh * math.exp(-d * d * 1.6)
            if flat:
                h *= (1 - flat(x, y))
            verts[(i, j)] = bm.verts.new((x, y, z0 + h))
    for i in range(n):
        for j in range(n):
            f = bm.faces.new((verts[(i, j)], verts[(i + 1, j)], verts[(i + 1, j + 1)], verts[(i, j + 1)]))
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("terrain")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("terrain", me)
    bpy.context.scene.collection.objects.link(ob)
    c1, c2 = np.array(lin(colour)), np.array(lin(dark))
    ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
    buf = np.empty(len(me.loops) * 4, dtype=np.float32)
    zs = np.array([v.co.z for v in me.vertices])
    loops_v = np.empty(len(me.loops), dtype=np.int32)
    me.loops.foreach_get("vertex_index", loops_v)
    px = np.array([me.vertices[i].co.x for i in range(len(me.vertices))])
    rng = np.random.RandomState(seed)
    # per-polygon tone
    tone = np.empty(len(me.loops), dtype=np.float32)
    for p in me.polygons:
        t = rng.rand() * 0.35 + 0.1 * math.sin(p.center.x * 0.05 + p.center.y * 0.03)
        for li in p.loop_indices:
            tone[li] = t
    cols = c1[None, :] * (1 - tone[:, None]) + c2[None, :] * tone[:, None]
    out = np.concatenate([cols[:, :3], np.ones((len(cols), 1))], axis=1).astype(np.float32)
    ca.data.foreach_set("color", out.ravel())
    return ob


def sun(elev, azim, energy=3.0, colour=(1, 0.85, 0.7), soft=0.03):
    d = bpy.data.lights.new("sun", 'SUN')
    d.energy, d.color, d.angle = energy, colour[:3], soft
    o = bpy.data.objects.new("sun", d)
    bpy.context.scene.collection.objects.link(o)
    o.rotation_euler = (math.radians(90 - elev), 0, math.radians(azim))
    return o


def point(loc, energy=500, colour="#FFB347", radius=0.2, spot=None, aim=None, spot_size=40, blend=0.5):
    d = bpy.data.lights.new("pt", 'SPOT' if spot else 'POINT')
    d.energy, d.shadow_soft_size = energy, radius
    d.color = lin(colour)[:3] if isinstance(colour, str) else colour
    if spot:
        d.spot_size, d.spot_blend = math.radians(spot_size), blend
    o = bpy.data.objects.new("pt", d)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    if spot and aim:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o


def camera(loc, target, lens=28, roll=0):
    cd = bpy.data.cameras.new("cam")
    cd.lens = lens
    cd.clip_end = 3000
    o = bpy.data.objects.new("cam", cd)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    q = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y')
    o.rotation_euler = q.to_euler()
    if roll:
        o.rotation_euler.rotate_axis('Z', math.radians(roll)) if False else None
        o.rotation_mode = 'QUATERNION'
        o.rotation_quaternion = q @ __import__('mathutils').Quaternion((0, 0, 1), math.radians(roll))
    bpy.context.scene.camera = o
    return o


# ------------------------------------------------------------------ pass materials
def _mat(kind):
    m = bpy.data.materials.new(kind)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes, nt.links
    out = N.new('ShaderNodeOutputMaterial')
    vc = N.new('ShaderNodeVertexColor')
    vc.layer_name = "Col"

    def emit(sock):
        e = N.new('ShaderNodeEmission')
        L.new(sock, e.inputs['Color'])
        L.new(e.outputs[0], out.inputs['Surface'])

    def math_(op, a=None, b=None):
        n = N.new('ShaderNodeMath')
        n.operation = op
        if a is not None:
            if isinstance(a, (int, float)):
                n.inputs[0].default_value = a
            else:
                L.new(a, n.inputs[0])
        if b is not None:
            if isinstance(b, (int, float)):
                n.inputs[1].default_value = b
            else:
                L.new(b, n.inputs[1])
        return n.outputs[0]

    if kind == 'albedo':
        emit(vc.outputs['Color'])
    elif kind == 'glow':
        inv = math_('SUBTRACT', 1.0, vc.outputs['Alpha'])
        mx = N.new('ShaderNodeMix')
        mx.data_type = 'RGBA'
        mx.blend_type = 'MULTIPLY'
        mx.inputs[0].default_value = 1.0
        L.new(vc.outputs['Color'], mx.inputs[6])
        L.new(inv, mx.inputs[7])
        emit(mx.outputs[2])
    elif kind == 'normal':
        g = N.new('ShaderNodeNewGeometry')
        emit(g.outputs['Normal'])
    elif kind == 'depth':
        c = N.new('ShaderNodeCameraData')
        comb = N.new('ShaderNodeCombineColor')
        for i in range(3):
            L.new(c.outputs['View Distance'], comb.inputs[i])
        emit(comb.outputs[0])
    elif kind == 'mask':
        oi = N.new('ShaderNodeObjectInfo')
        comb = N.new('ShaderNodeCombineColor')
        for i in range(3):
            cmp = N.new('ShaderNodeMath')
            cmp.operation = 'COMPARE'
            L.new(oi.outputs['Object Index'], cmp.inputs[0])
            cmp.inputs[1].default_value = i + 1
            cmp.inputs[2].default_value = 0.1
            L.new(cmp.outputs[0], comb.inputs[i])
        emit(comb.outputs[0])
    elif kind == 'lit':
        b = N.new('ShaderNodeBsdfPrincipled')
        L.new(vc.outputs['Color'], b.inputs['Base Color'])
        b.inputs['Roughness'].default_value = 0.85
        try:
            b.inputs['Specular IOR Level'].default_value = 0.15
        except Exception:
            pass
        inv = math_('SUBTRACT', 1.0, vc.outputs['Alpha'])
        L.new(vc.outputs['Color'], b.inputs['Emission Color'])
        s = math_('MULTIPLY', inv, 4.0)
        L.new(s, b.inputs['Emission Strength'])
        L.new(b.outputs[0], out.inputs['Surface'])
    return m


def render_passes(name, passes=('lit', 'albedo', 'normal', 'depth', 'mask', 'glow'), samples=24):
    sc = bpy.context.scene
    os.makedirs(CACHE, exist_ok=True)
    sc.render.image_settings.file_format = 'OPEN_EXR'
    sc.render.image_settings.color_depth = '32'
    sc.render.image_settings.color_mode = 'RGBA'
    vl = bpy.context.view_layer
    try:
        sc.eevee.taa_render_samples = samples
    except Exception:
        pass
    saved_world = sc.world.node_tree.nodes['Background'].inputs[1].default_value
    for p in passes:
        vl.material_override = _mat(p)
        if p not in ('lit',):
            sc.eevee.taa_render_samples = 16 if p != 'depth' else 8
            sc.world.node_tree.nodes['Background'].inputs[1].default_value = 0.0
        else:
            sc.eevee.taa_render_samples = samples
            sc.world.node_tree.nodes['Background'].inputs[1].default_value = saved_world
        path = os.path.join(CACHE, f"{name}_{p}.exr")
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        buf = np.empty(W * H * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        bpy.data.images.remove(img)
        arr = buf.reshape(H, W, 4)[::-1]
        np.save(os.path.join(CACHE, f"{name}_{p}.npy"), arr.astype(np.float16))
        os.remove(path)
    vl.material_override = None


def project(co):
    from bpy_extras.object_utils import world_to_camera_view
    sc = bpy.context.scene
    v = world_to_camera_view(sc, sc.camera, Vector(co))
    return v.x * W, (1 - v.y) * H, v.z


def save_png(arr, path):
    """arr: HxWx3 display-space floats (0..1), top row first."""
    a = np.clip(arr, 0, 1).astype(np.float32)
    rgba = np.concatenate([a, np.ones((H, W, 1), dtype=np.float32)], axis=2)[::-1]
    img = bpy.data.images.new("out", W, H, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


# ------------------------------------------------------------------ HUD text (rendered by Blender's own font)
def render_text(items, path):
    """items: list of (text, x, y, size_px, (r,g,b)) in pixel coords from the top left. Returns HxWx4 array (rgb premult by alpha)."""
    sc = bpy.data.scenes.new("hud")
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Standard'
    cd = bpy.data.cameras.new("hc")
    cd.type = 'ORTHO'
    cd.ortho_scale = W / 100.0
    co = bpy.data.objects.new("hc", cd)
    sc.collection.objects.link(co)
    co.location = (0, 0, 10)
    sc.camera = co
    for (t, x, y, size, c) in items:
        tc = bpy.data.curves.new("t", 'FONT')
        tc.body = t
        tc.size = size / 100.0
        to = bpy.data.objects.new("t", tc)
        sc.collection.objects.link(to)
        to.location = (-W / 200 + x / 100.0, H / 200 - y / 100.0 - size / 100.0 * 0.8, 0)
        m = bpy.data.materials.new("m")
        m.use_nodes = True
        m.node_tree.nodes.clear()
        e = m.node_tree.nodes.new('ShaderNodeEmission')
        e.inputs[0].default_value = lin('#%02x%02x%02x' % tuple(int(v * 255) for v in c))
        o = m.node_tree.nodes.new('ShaderNodeOutputMaterial')
        m.node_tree.links.new(e.outputs[0], o.inputs[0])
        tc.materials.append(m)
    sc.render.image_settings.file_format = 'OPEN_EXR'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True, scene=sc.name)
    img = bpy.data.images.load(path)
    buf = np.empty(W * H * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    os.remove(path)
    bpy.data.scenes.remove(sc)
    return buf.reshape(H, W, 4)[::-1]
