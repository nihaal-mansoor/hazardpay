"""
The Ribcage (round 2): the giant skeleton at RibcageCentre (WORLD-BIBLE 4.7 "proof she can die"), replacing the code-built white
ribs, white concrete spine slab and white skull box in Core/WorldBuilder.Sites.cs BuildRibcage.

  blender -b -P tools/blender/round2_ribcage.py -- [noao] [norender] [export]

The first Burrow Mother, rendered on the spot ~38 years ago: old yellowed bone, tallow-stained where it was rendered (crusted at
the rib roots, runs down the vertebrae), the spine half-sunk in the ground, a long fanged skull lying on its side of the plain.
Model 'ribcage_skeleton'. Origin = the skeleton's centre on the ground; the spine runs along Blender Y (Unity +Z), ribs rise on
both sides (x), the skull is at +Y (y = 12.8 .. 17.3), the tail at -Y. In game: skeleton yaw 15 about the centre (as before).
Footprint the prop_ribcage_crane straddles (legs at x +-4.2, y = -6 and +7 relative to this centre, rails at 9 m, operator cab at
x 2.65..3.95, y -3.85..-2.35, z 6.8..8.2): ribs are at y = -10, -7, ..., 11 (every 3 m), never within 0.45 m of a leg, never above
6.2 m at x > 2.6, and reach 6.1 m out.
Collision (no-stuck rules): the spine as one 1.9 m wide, 1.4 m tall box, the skull as two boxes (cranium 2.4 m, snout 1.4 m). The
ribs are all above 2.3 m wherever they are outside the spine box (walk under and beside them, nothing to wedge into): no collider.
"""
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import hp  # noqa: E402
from hp import Asset  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(ROOT, "HazardPay", "My project", "Assets", "_Project", "Art", "Models", "Dross")
OUT = os.path.join(ROOT, "docs", "art", "renders", "round2")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
AO = "noao" not in ARGS


def _lib(name):
    path = os.path.join(HERE, name)
    with open(path, encoding="utf-8") as fh:
        src = fh.read()
    src = re.sub(r"(?m)^main\(\)\s*$", "", src)
    ns = {"__file__": path, "__name__": name[:-3] + "_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


B2 = _lib("dross_batch2.py")
tube, loft, ball, drips = B2["tube"], B2["loft"], B2["ball"], B2["drips"]

hp.PALETTE.update({
    "BoneOld": "#CDBE98", "BoneLight": "#DDD0AC", "BoneStain": "#A88A56", "BoneDark": "#6E5A3C",
    "TallowAged": "#D6C48A", "Socket": "#17110E",
})

SPINE_H = 0.6   # vertebra centre height: half-sunk (the bottom is under the ground)
RIB_PTS = [(0.60, 0.95), (1.05, 2.30), (2.00, 3.90), (3.20, 5.10), (4.40, 5.80), (5.40, 5.75), (6.10, 5.00)]
RIB_Y = [-10 + 3 * i for i in range(8)]
RIB_SCALE = [0.58, 0.76, 0.92, 1.0, 1.0, 0.94, 0.8, 0.6]
BROKEN = {(1, -1): 0.62, (5, 1): 0.7}   # (rib index, side): fraction of the rib that is left


def catmull(pts, n=5):
    out = []
    P = [pts[0]] + list(pts) + [pts[-1]]
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t +
                                    (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(2)))
    out.append(pts[-1])
    return out


def vscale(y):
    """Vertebra scale along the spine: fat in the middle, narrower at the tail and the neck."""
    if y < -4:
        return 1.0 - 0.12 * min(1.0, (-4 - y) / 9.0)
    if y > 8:
        return 1.0 - 0.06 * min(1.0, (y - 8) / 5.0)
    return 1.0


def build(seed=401):
    a = Asset("ribcage_skeleton", seed)
    rng = a.rng
    spool = [(0.0, -0.66), (0.46, -0.66), (0.66, -0.5), (0.62, -0.3), (0.55, -0.1), (0.55, 0.1), (0.62, 0.3), (0.66, 0.5),
             (0.46, 0.66), (0.0, 0.66)]
    # ---- the spine: 18 vertebrae every 1.5 m (a rib sits on every 2nd one) ----
    for i in range(18):
        y = -13.0 + 1.5 * i
        k = vscale(y)
        prof = [(r * k, z * k) for r, z in spool]
        a.lathe(prof, (0, y, SPINE_H), (90, 0, 0), colour=hp.mix("BoneOld", "BoneStain", 0.15 + 0.1 * (i % 3)), sides=10, rust=0.18)
        # neural spine: a tapering blade on top, leaning back towards the tail
        a.prism([(0.0, -0.42 * k), (0.0, 0.42 * k), (-0.8 * k, 0.12 * k), (-0.9 * k, -0.14 * k)], 0.2 * k, (0, y, SPINE_H + 0.5 * k), (0, 90, 0), colour="BoneLight", bevel=0.03, rust=0.12)
    # ---- ribs ----
    for ri, ry in enumerate(RIB_Y):
        s = RIB_SCALE[ri]
        for side in (-1, 1):
            x1, h1 = RIB_PTS[1]
            pts = [RIB_PTS[0], RIB_PTS[1]] + [(x1 + (x - x1) * s, h1 + (h - h1) * s) for x, h in RIB_PTS[2:]]
            path2 = catmull(pts, 4)
            keep = BROKEN.get((ri, side))
            if keep is not None:
                path2 = path2[: max(4, int(len(path2) * keep))]
            n = len(path2)
            path = [(side * x, ry, h) for x, h in path2]
            radii = []
            for i in range(n):
                t = i / (n - 1)
                r = 0.44 * (1.0 - 0.42 * t)
                if keep is None and t > 0.82:
                    r *= max(0.12, 1.0 - (t - 0.82) / 0.18 * 0.88)   # a pointed tip
                radii.append(r)
            # a ribs' cross-section: broad (along the spine) and flat (in the plane of the arch)
            loft_rings = []
            p3 = [Vector(p) for p in path]
            for i, p in enumerate(p3):
                tgt = (p3[min(i + 1, n - 1)] - p3[max(i - 1, 0)]).normalized()
                across = Vector((0, 1, 0))
                inplane = across.cross(tgt).normalized()
                ring = []
                for q in range(8):
                    ang = 2 * math.pi * q / 8
                    ring.append(p + across * math.cos(ang) * radii[i] + inplane * math.sin(ang) * radii[i] * 0.72)
                loft_rings.append(ring)
            loft(a, loft_rings, hp.mix("BoneOld", "BoneLight", rng.uniform(0.0, 0.5)), smooth=True, rust=0.14)
            if keep is not None:   # a snapped end: a broken stump, bone-pale inside
                ex, eh = path2[-1]
                a.box((0.3, 0.28, 0.12), (side * ex, ry, eh), (0, side * 20, 0), colour="BoneLight", bevel=0.03)
            # a crust of rendered tallow where the rib joins the spine, and runs down the vertebra flank
            ball(a, (side * 0.86, ry + 0.1, 1.3), 0.24 + 0.05 * rng.random(), "TallowAged", sides=7)
            drips(a, (side * 0.66, ry - 0.2, 0.95), (0, 1, 0), (0, 0, -1), (side, 0, 0), 0.5, 3, length=(0.3, 0.8), wid=(0.09, 0.18),
                  colour="TallowAged", thick=0.03)
            # the stub of the vertebra's transverse process the rib grows from
            ball(a, (side * 0.62, ry, 0.98), 0.4, "BoneStain", sides=8)
    # ---- the skull (+Y): a long Burrow Mother skull, mouth gaping on the ground ----
    def ring(y, rx, rz, zc, n=10):
        return [(math.cos(2 * math.pi * k / n) * rx, y, zc + math.sin(2 * math.pi * k / n) * rz) for k in range(n)]
    cran = [ring(12.85, 0.95, 0.75, 1.75), ring(13.3, 1.5, 1.2, 1.95), ring(14.2, 1.65, 1.38, 2.05), ring(15.1, 1.3, 1.1, 1.9),
            ring(16.0, 0.8, 0.7, 1.7), ring(17.0, 0.5, 0.45, 1.55), ring(17.3, 0.34, 0.32, 1.47)]
    loft(a, cran, "BoneOld", smooth=False, rust=0.2)
    jaw = [ring(13.4, 0.9, 0.28, 0.3), ring(14.8, 0.95, 0.3, 0.34), ring(16.0, 0.6, 0.26, 0.32), ring(17.0, 0.4, 0.22, 0.34),
           ring(17.35, 0.28, 0.18, 0.35)]
    loft(a, jaw, "BoneStain", smooth=False, rust=0.15)
    for side in (-1, 1):
        # eye sockets: round dark hollows under a heavy brow ridge
        a.cyl(0.36, 0.3, (side * 1.28, 14.9, 2.0), (0, 90, 0), colour="Socket", sides=9, bevel=0.0, origin='center', smooth=False)
        a.box((0.55, 1.0, 0.2), (side * 1.18, 14.9, 2.5), (0, 0, side * 24), colour="BoneLight", bevel=0.05, rust=0.1)
        a.box((0.16, 0.3, 0.2), (side * 0.2, 17.2, 1.75), colour="Socket", bevel=0.02)
        tube(a, [(side * 1.0, 13.7, 2.8), (side * 1.7, 13.2, 3.3), (side * 2.2, 12.6, 4.1), (side * 2.3, 12.0, 5.1)],
             [0.3, 0.24, 0.15, 0.03], "BoneLight", sides=7, rust=0.1)
        # fangs: the upper row hangs from the snout, the lower row stands in the jaw
        for t in range(7):
            ty = 15.4 + t * 0.3
            ax = (0.6 - 0.04 * t) * side
            a.cyl(0.1, 0.5, (ax, ty, 1.05 + 0.0 * t), colour="BoneLight", sides=5, radius2=0.015, rot=(180, 0, 0), bevel=0.0, origin='bottom', smooth=False)
        for t in range(5):
            ty = 15.55 + t * 0.34
            ax = (0.7 - 0.07 * t) * side
            a.cyl(0.08, 0.34, (ax, ty, 0.56), colour="BoneStain", sides=5, radius2=0.015, bevel=0.0, origin='bottom', smooth=False)
    for t in range(4):   # a crest ridge down the skull
        a.box((0.2, 0.75, 0.34), (0, 13.3 + t * 0.6, 2.95 + 0.25 * (1 - abs(t - 1.5) / 1.5) - 0.0), (-6, 0, 0), colour="BoneLight", bevel=0.05, rust=0.1)
    ball(a, (0.3, 16.2, 2.3), 0.3, "TallowAged", sides=7)
    ball(a, (-0.6, 14.3, 3.3), 0.32, "TallowAged", sides=7)

    # ---- collision ----
    a.collider((0, -0.15, 0.7), (1.9, 26.3, 1.4))
    a.collider((0, 14.1, 1.2), (3.0, 2.8, 2.4))
    a.collider((0, 16.4, 0.95), (1.3, 1.8, 1.9))
    return a.build(ao=AO, ao_distance=1.0)


def main():
    os.makedirs(OUT, exist_ok=True)
    hp.reset_scene()
    ob = build()
    d = ob.dimensions
    print(f"[size] ribcage_skeleton {d.x:.2f} x {d.y:.2f} x {d.z:.2f}; tris {sum(len(p.vertices) - 2 for p in ob.data.polygons)}")
    print(f"[z-fight] total unresolved pairs: {Asset.issues}")
    if "export" in ARGS:
        bpy.context.view_layer.update()
        hp.export_fbx(ob, os.path.join(FBX, "ribcage_skeleton.fbx"))
        hp.merge_colliders(os.path.join(FBX, "colliders_kit.json"), ["ribcage_skeleton"])
    if "norender" not in ARGS:
        hp.setup_look(sun_elevation=34, sun_azimuth=325)
        hp.ground(300.0, lumps=0.0)
        ob.location = (0, 0, 0)
        shots = [("ribcage_front", (0, 2, 3), 38, 180, 8, 45), ("ribcage_three_quarter", (0, 2, 3), 44, 35, 18, 40),
                 ("ribcage_side", (0, 2, 3), 50, 90, 10, 40), ("ribcage_skull", (0, 15.2, 1.6), 11, 55, 14, 45),
                 ("ribcage_top", (0, 2, 0), 48, 0, 85, 40), ("ribcage_roots", (1.5, -1.0, 1.8), 6, 60, 10, 45)]
        for name, tgt, dist, yaw, pitch, lens in shots:
            cam = hp.camera("Cam_" + name, tgt, dist, yaw=yaw, pitch=pitch, lens=lens)
            hp.set_fog(dist * 2.5, dist * 9, 0.55)
            hp.render(cam, os.path.join(OUT, name + ".png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "round2_ribcage.blend"))


main()
