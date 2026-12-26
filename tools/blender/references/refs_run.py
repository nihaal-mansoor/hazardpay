"""blender -b -P refs_run.py -- passes arrival,hunt,...   |   preview arrival   |   styles arrival,... [a,b,c,d,e,f]"""
import sys, os, json
sys.path.insert(0, "E:/Code/Game/tools/blender/references")
import bpy
import numpy as np
from reflib import *
import refscenes
argv = sys.argv[sys.argv.index("--") + 1:]
mode = argv[0]
names = argv[1].split(",") if len(argv) > 1 and argv[1] != "all" else list(refscenes.SCENES)
OUT = "E:/Code/Game/docs/art/references/"
if mode == "passes":
    for n in names:
        meta = refscenes.SCENES[n]()
        cam = bpy.context.scene.camera
        meta = dict(meta)
        if meta.get("sun_dir") is not None:
            sx, sy, sz = project(cam.location + meta["sun_dir"] * 1000)
            meta["sun_px"] = [sx, sy, sz]
        meta["sun_dir"] = None if meta.get("sun_dir") is None else list(meta["sun_dir"])
        meta["fpx"] = cam.data.lens / 36.0 * W
        os.makedirs(CACHE, exist_ok=True)
        json.dump(meta, open(os.path.join(CACHE, n + "_meta.json"), "w"))
        render_passes(n)
        print("PASSES DONE", n)
elif mode == "preview":
    for n in names:
        lit = np.load(os.path.join(CACHE, n + "_lit.npy")).astype(np.float32)
        a = lit[..., 3:4]
        c = lit[..., :3]
        os.makedirs(OUT + "_preview", exist_ok=True)
        bg = np.array([0.15, 0.1, 0.1])
        img = srgb_np((c * 1.0 / (1 + c * 0.3)) * a + bg ** 2.2 * (1 - a))
        save_png(img, OUT + f"_preview/{n}.png")
elif mode == "styles":
    import refstyles
    which = argv[2].split(",") if len(argv) > 2 else list(refstyles.STYLES)
    for n in names:
        for s in which:
            refstyles.make(n, s, OUT)
            print("STYLE", n, s)
