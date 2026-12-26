"""The five key moments. Each build_* sets up the scene and returns meta used by the style stage."""
import math
from reflib import *

V = Vector


def sky_meta(**kw):
    return dict(kw)


def room(w, d, h, floor, wall, ceil, y0=0, tag=0, door_gap=None):
    """Box room centred on x=0 spanning y0..y0+d, as separate slabs (so lighting + passes work)."""
    t = 0.3
    prim('cube', (0, y0 + d / 2, -t / 2), (w + 2 * t, d + 2 * t, t), colour=floor, tag=tag)
    prim('cube', (0, y0 + d / 2, h + t / 2), (w + 2 * t, d + 2 * t, t), colour=ceil, tag=tag)
    prim('cube', (-w / 2 - t / 2, y0 + d / 2, h / 2), (t, d, h), colour=wall, tag=tag)
    prim('cube', (w / 2 + t / 2, y0 + d / 2, h / 2), (t, d, h), colour=wall, tag=tag)
    prim('cube', (0, y0 + d + t / 2, h / 2), (w, t, h), colour=wall, tag=tag)
    prim('cube', (0, y0 - t / 2, h / 2), (w, t, h), colour=wall, tag=tag)


# ---------------------------------------------------------------- 1. THE ARRIVAL
def build_arrival():
    sc = reset()
    world_color(lin("#6A3A2A"), 0.9)
    sun_el, sun_az = 7, 180
    sun(sun_el, sun_az, 4.5, lin("#FF9A4A")[:3], 0.04)
    bumps = [(60, 260, 70, 14), (-90, 220, 60, 10), (-200, 300, 90, 22), (220, 330, 90, 18)]
    flat = lambda x, y: max(0.0, min(1.0, 1.3 - math.hypot(x, y - 40) / 55))
    terrain(900, 90, 2.2, seed=4, flat=flat, bumps=bumps, centre=(0, 250))
    # ship door frame (camera is inside the hull); deck at z=1.5, opening 5.4 wide
    hull = "#3E4347"
    prim('cube', (-5.6, 0.4, 3.0), (5.6, 1.0, 9.0), colour=hull)
    prim('cube', (5.6, 0.4, 3.0), (5.6, 1.0, 9.0), colour=hull)
    prim('cube', (0, 0.4, 6.5), (5.4, 1.0, 3.0), colour=hull)
    prim('cube', (0, 0.4, 1.3), (5.4, 1.0, 0.3), colour="#8E4A2A")  # sill
    for s in (-1, 1):
        prim('cube', (2.8 * s, 0.5, 3.8), (0.25, 1.1, 4.6), colour="#C9A23A")  # hazard jamb
    prim('cube', (0, 0.5, 5.0), (5.4, 1.1, 0.25), colour="#E8742A")
    # interior behind camera
    prim('cube', (0, -6, 1.35), (9, 14, 0.3), colour="#B8693A")
    prim('cube', (0, -6, 7.2), (9, 14, 0.3), colour="#4A2B20")
    for s in (-1, 1):
        prim('cube', (4.6 * s, -6, 4), (0.3, 14, 6), colour=hull)
    # ramp (deck z=1.5 down to ground over 9 m)
    prim('cube', (0, 4.5, 0.75), (4.6, 9.2, 0.14), (-9.5, 0, 0), colour="#4A4F52")
    for s in (-1, 1):
        prim('cube', (2.35 * s, 4.5, 1.05), (0.12, 9.2, 0.55), (-9.5, 0, 0), colour="#C9A23A")
    # contractor on the ramp
    person((0.05, 6.2, 0.45), yaw=8, colour="#E8742A", pose="stand", tag=3)
    # landscape
    plant = fbx("rendering_plant", (-30, 135, 0), (0, 0, 180 + 18), 1.0)
    fbx("smelter", (95, 285, 3), (0, 0, 180), 1.0)
    fbx("gantry_crane", (45, 110, 0), (0, 0, 200), 1.0)
    for i, (x, y, r, n) in enumerate([(-14, 28, 20, "container_teal"), (16, 45, -30, "container_red_open"), (-22, 70, 70, "container_teal")]):
        fbx(n, (x, y, 0), (0, 0, r), 1.0)
    for x, y, r in [(9, 13, 20), (-10, 18, 90), (-7, 40, 30)]:
        fbx("scrap_heap", (x, y, 0), (0, 0, r), 1.0)
    for x, y in [(6, 9), (-5, 5), (3, 25), (-8, 10)]:
        fbx("rocks", (x, y, 0), (0, 0, x * 17), 0.9)
    for i in range(7):
        fbx("fence", (-30 + i * 3.1, 56, 0), (0, 0, 0), 1.0)
    # sodium lamps along the road
    for (x, y, yaw) in [(-4.6, 8, 0), (5.0, 16, 180), (-5.0, 30, 0), (5.2, 46, 180), (-5, 66, 0), (5, 90, 180), (-5, 120, 0)]:
        fbx("lamp_post", (x, y, 0), (0, 0, yaw + (0 if x < 0 else 0)), 1.0)
        hx = x + (1.9 if x < 0 else -1.9)
        point((hx, y, 5.0), 3200 + y * 30, "#FFB347", 0.3)
    point((0, -2, 3.2), 250, "#FFD9A0", 0.5)
    camera((0, -2.5, 3.15), (0.0, 80, 3.0), 20)
    sd = V((0, 1, 0.12)).normalized()
    return dict(name="arrival", time="dusk", sun_dir=sd, fog=("#C26A3C", 0.0055), fog_hi=("#8C4A2F"), cam_pitch=2.0,
                label="THE ARRIVAL", creature=None, hud="ARRIVAL: DROSS / SITE 03")


# ---------------------------------------------------------------- 2. THE HUNT
def build_hunt():
    sc = reset()
    world_color(lin("#8A5236"), 2.2)
    sun(9, 140, 7.0, lin("#FF9A4A")[:3], 0.05)
    terrain(500, 80, 0.9, seed=7, flat=lambda x, y: 0.85, centre=(0, 20))
    # quarry walls
    for i in range(14):
        a = i / 14
        prim("cube", (-60 + i * 9, 50 + (i % 3) * 4, 4 + (i % 4) * 2), (11, 10, 9 + (i % 5) * 3), (0, 0, i * 11), "#6B3A26" if i % 2 else "#8E4A2A")
    prim('cube', (-34, 15, 9), (14, 70, 18), (0, 0, 4), "#5A3022")
    prim('cube', (38, 10, 11), (16, 70, 22), (0, 0, -3), "#4A2B20")
    fbx("vignette_quarry_barricade", (0, 0, 0), (0, 0, 0), 1.0, tag=0)
    fbx("concrete_barrier", (-7, -4, 0), (0, 0, 40), 1.0)
    fbx("drum_lying", (4.5, -7.5, 0), (0, 0, 70), 1.0)
    fbx("drum_red", (-3.8, -8.4, 0), (0, 0, 0), 1.0)
    fbx("rocks", (-9, 4, 0), (0, 0, 0), 1.3)
    fbx("helmet_marker", (7.5, -2, 0), (0, 0, 200), 1.4)
    # --- Rustback, blocked in from simple shapes; charges toward -Y
    cr = empty((0.0, -2.4, 0), (0, 0, 0), 1.05)
    sh = "#8E4A2A"
    prim('sphere', (0, 0, 1.15), (1.05, 1.9, 0.85), colour="#4A2B20", tag=3, parent=cr, seg=10)  # soft body
    for i in range(6):  # rust shell plates
        y = 1.2 - i * 0.55
        prim('cube', (0, y, 1.85 - abs(i - 2) * 0.1), (1.7 - i * 0.05, 0.62, 0.22), (-14 + i * 4, 0, 0), colour=sh if i % 2 else "#B8693A", tag=3, parent=cr)
        for s in (-1, 1):
            prim('cube', (0.78 * s, y, 1.55 - abs(i - 2) * 0.08), (0.5, 0.58, 0.2), (-10, 0, 40 * s), colour="#6B3A26", tag=3, parent=cr)
    for k in range(5):  # spikes along spine
        prim('cone', (0, 1.0 - k * 0.55, 2.2), (0.13, 0.13, 0.55), (0, 0, 0), "#C9A23A" if k % 2 == 0 else "#B8693A", tag=3, parent=cr, seg=5)
    prim('cone_t', (0, -1.95, 0.85), (0.62, 1.0, 0.62), (90, 0, 0), "#3A2018", tag=3, parent=cr, seg=7)  # head wedge points -Y
    prim('cube', (0, -2.2, 0.55), (0.72, 0.7, 0.25), (8, 0, 0), "#1E1C1B", tag=3, parent=cr)  # jaw
    for s in (-1, 1):
        prim('sphere', (0.32 * s, -2.38, 0.98), (0.1, 0.07, 0.07), colour="#FFB347", glow=True, tag=3, parent=cr, seg=6)
        prim('cone', (0.38 * s, -2.55, 0.5), (0.05, 0.05, 0.4), (-100, 0, 0), "#E7E0CB", tag=3, parent=cr, seg=5)  # tusks
    legs = [(-0.75, -1.0, 25), (0.75, -1.0, -35), (-0.8, 1.0, -30), (0.8, 1.0, 30)]
    for (lx, ly, a) in legs:
        prim('cyl', (lx * 1.05, ly + a * 0.012, 0.6), (0.16, 0.16, 1.2), (a, 0, 0), "#3A2018", tag=3, parent=cr, seg=7)
        prim('cube', (lx * 1.05, ly + a * 0.025 - 0.2, 0.1), (0.34, 0.5, 0.18), (0, 0, 0), "#1E1C1B", tag=3, parent=cr)
    cr.rotation_euler = (math.radians(-4), 0, math.radians(8))
    # dust thrown up
    rng = random.Random(5)
    for i in range(26):
        x, y = rng.uniform(-3.2, 3.2), rng.uniform(-3.6, 1.8)
        s = rng.uniform(0.25, 0.7)
        prim('sphere', (x, y, 0.15 + s * 0.6), (s, s, s * 0.7), colour="#A8764F", seg=6)
    # flung drums
    fbx("drum_yellow", (-1.6, -3.9, 1.2), (30, 70, 0), 1.0)
    fbx("drum_crushed", (2.2, -3.1, 0.9), (0, 0, 40), 1.0)
    # the contractor, stumbling back in the foreground
    person((-2.4, -7.2, 0), yaw=205, colour="#E8742A", pose="run", tag=3 if False else 0, helmet_lamp=True)
    point((-0.9, -5.4, 1.9), 220, "#FFD9A0", 0.2, spot=True, aim=(0.3, -1.5, 0.9), spot_size=45)
    point((6, 11, 7.5), 30000, "#FFB347", 0.5, spot=True, aim=(0, -1, 1.2), spot_size=60)  # floodlight behind the barricade
    point((-6, -11, 3.5), 5000, "#FFC890", 1.5)
    camera((4.2, -12.0, 1.9), (-0.2, -2.4, 1.1), 24)
    return dict(name="hunt", time="dusk", sun_dir=V((0.9, 0.3, 0.16)).normalized(), fog=("#B8693A", 0.012), cam_pitch=1.0,
                label="THE HUNT", creature=True, hud="CONTACT: RUSTBACK / HOSTILE")


# ---------------------------------------------------------------- 3. THE DEEP
def build_deep():
    sc = reset()
    world_color(lin("#101826"), 0.35)
    room(16, 26, 5.2, "#2A2F36", "#3A4048", "#1E2228", 0)
    # pipes + beams
    for i in range(7):
        prim('cube', (0, 1.5 + i * 3.6, 4.9), (16, 0.45, 0.5), colour="#1E1C1B")
    for s in (-1, 1):
        prim('cyl', (6.8 * s, 12, 4.2), (0.35, 0.35, 26), (90, 0, 0), colour="#4A4F52", seg=10)
    # niche / plinth
    prim('cube', (0, 20.5, 0.25), (5.2, 3.6, 0.5), colour="#4A4F52")
    prim('cube', (0, 22.4, 2.5), (7, 0.6, 5), colour="#2A2F36")
    st = fbx("wick_statue_snuffed", (0, 20.4, 0.5), (0, 0, 0), 2.3, tag=1)
    # wax nest
    rng = random.Random(11)
    for i in range(34):
        a = rng.uniform(0, 6.28)
        r = rng.uniform(1.8, 5.5)
        x, y = math.cos(a) * r, 19.5 + math.sin(a) * r * 0.6
        s = rng.uniform(0.35, 1.0)
        prim('sphere', (x, y, 0.05 + s * 0.35), (s * 1.3, s * 1.2, s * 0.6), colour=rng.choice(["#E9DFBE", "#D6C48A", "#A89468"]), tag=2, seg=7)
    for s in (-1, 1):  # melted curtain down the walls
        for j in range(5):
            hh = 2.2 + (j % 3) * 0.8
            prim("cube", (7.85 * s, 6 + j * 3.6, 4.6 - hh / 2), (0.35, 1.0 + (j % 2) * 0.6, hh), colour="#D6C48A", tag=2)
            prim("sphere", (7.8 * s, 6 + j * 3.6, 4.6 - hh), (0.38, 0.6, 0.4), colour="#E9DFBE", tag=2, seg=7)
    for j in range(9):
        x = rng.uniform(-7, 7)
        y = rng.uniform(6, 22)
        prim('cone', (x, y, 4.2), (0.18, 0.18, 0.6 + 0.6 * rng.random()), (180, 0, 0), colour="#E9DFBE", tag=2, seg=6)
    fbx("wax_pool_teeth", (-1.8, 15.5, 0.04), (0, 0, 20), 2.6, tag=2)
    fbx("wax_pool_teeth", (3.4, 11, 0.04), (0, 0, 110), 1.8, tag=2)
    # row of night-shift helmets, placed neatly in line
    for k, (x, y) in enumerate([(-3.5, 17.2), (3.5, 17.2)]):
        fbx("prop_helmet_row", (x, y, 0), (0, 0, 180), 1.9)
    for i in range(8):
        fbx("helmet_marker", (-6.5 + i * 1.8 * 0 , 0, 0), (0, 0, 0), 0.01) if False else None
    # candles: caged tallow candles still burning
    for (x, y) in [(-4.2, 19.8), (4.3, 19.4), (-2.2, 17.8), (2.1, 21.3), (-5.6, 13.4), (5.2, 14.4), (0, 15.2), (-1.0, 22.0)]:
        fbx("caged_candle", (x, y, 0.35), (0, 0, x * 11), 1.8, tag=2)
        point((x, y, 1.0), 110, "#FFB347", 0.08)
    point((0, 20.0, 3.6), 90, "#FF9A3A", 0.3)
    # the flashlight beam
    point((1.15, 0.4, 1.4), 9000, "#DCE8F5", 0.06, spot=True, aim=(-3.0, 17, 0.7), spot_size=30, blend=0.35)
    # a drip bridge of broken rack
    fbx("prop_vat_toppled", (-5.2, 8.5, 0), (0, 0, 90), 1.0)
    camera((0.6, 0.0, 1.6), (0.0, 20, 1.9), 26)
    return dict(name="deep", time="dark", sun_dir=None, fog=("#0B101A", 0.018), cam_pitch=0.3, label="THE DEEP", creature=None,
                hud="TIER 3 / DEPTH -42 M")


# ---------------------------------------------------------------- 4. THE LAST CALL
def build_last_call():
    sc = reset()
    world_color(lin("#101A33"), 0.5)
    sun(24, 140, 0.55, lin("#7F9BDD")[:3], 0.3)  # moon
    terrain(900, 90, 1.6, seed=9, flat=lambda x, y: max(0, min(1, 1.2 - math.hypot(x, y - 40) / 80)), bumps=[(-180, 300, 90, 18), (200, 260, 90, 16)], centre=(0, 250),
            colour="#4A3A3A", dark="#1E1C1B")
    n0 = len(bpy.data.objects)
    hull = "#4A4F52"
    prim('cube', (0, 112, 7), (18, 34, 12), colour=hull)
    prim('cube', (0, 94.5, 8), (20, 4, 4), colour="#2E3236")
    prim('cone_t', (0, 135, 8), (8, 10, 8), (-90, 0, 0), hull, seg=10)
    for s in (-1, 1):
        prim('cube', (12.5 * s, 112, 4), (7, 20, 1.4), (0, 0, 0), "#3E4347")
        prim('cyl', (11 * s, 100, 6.5), (2.6, 2.6, 7), (0, 0, 0), "#2E3236", seg=10)  # engine pods
        prim('cyl', (11 * s, 100, 2.3), (2.0, 2.0, 0.6), (0, 0, 0), "#FF6A1A", glow=True, seg=10)
        point((11 * s, 98, 1.0), 2400, "#FF8A2A", 0.8)
    prim('cube', (0, 94.2, 5), (5.6, 0.4, 5.2), colour="#FFD9A0", glow=True)  # lit bay opening
    prim('cube', (0, 89.5, 1.0), (4.8, 9, 0.3), (-12, 0, 0), "#C9A23A")  # ramp
    prim('cube', (0, 94.0, 9.3), (12, 0.5, 0.6), colour="#E8742A")
    point((0, 91, 3.8), 2500, "#FFD9A0", 0.8)
    point((0, 78, 5), 3000, "#FFD9A0", 1.0)
    for ob in list(bpy.data.objects)[n0:]:
        if ob.parent is None:
            ob.location.y -= 30
    # path lamps, some dead
    for k, (x, y, on) in enumerate([(-5, 10, 0), (5, 24, 1), (-5, 40, 0), (5, 56, 1), (-5, 72, 1)]):
        fbx("lamp_post", (x, y, 0), (0, 0, 0 if x < 0 else 180), 1.0)
        if on:
            point((x + (1.9 if x < 0 else -1.9), y, 5.0), 3000, "#FFB347", 0.3)
    for x, y, r in [(-12, 18, 20), (11, 34, 90), (-10, 52, 30), (13, 64, 0)]:
        fbx("scrap_heap", (x, y, 0), (0, 0, r), 1.0)
    fbx("fence", (-9, 20, 0), (0, 0, 90), 1.0)
    fbx("plant_placeholder", (0, 0, 0), (0, 0, 0), 1) if False else None
    fbx("smelter", (140, 300, 3), (0, 0, 180), 1.0)
    # runner with a two-handed load
    run = person((0.4, 27, 0), yaw=2, colour="#E8742A", pose="run", carry=True, helmet_lamp=True)
    prim('cube', (0.4, 27.5, 1.25), (0.62, 0.62, 0.55), (0, 0, 5), "#C9A23A", parent=None)  # loot crate held in front
    prim('cube', (0.4, 27.5, 1.25), (0.64, 0.12, 0.57), (0, 0, 5), "#E8742A")
    point((0.4, 27, 2.1), 400, "#FFD9A0", 0.2, spot=True, aim=(0.4, 50, 0.2), spot_size=40)
    # something behind, with glowing eyes
    th = empty((-1.3, 15.5, 0), (0, 0, 175), 1.1)
    prim('sphere', (0, 0, 0.85), (0.8, 1.7, 0.7), colour="#14110F", tag=3, parent=th, seg=8)
    prim('sphere', (0, 1.55, 1.0), (0.45, 0.6, 0.4), colour="#14110F", tag=3, parent=th, seg=8)
    for s in (-1, 1):
        prim('sphere', (0.2 * s, 2.0, 1.12), (0.07, 0.05, 0.07), colour="#E4FF4A", glow=True, tag=3, parent=th, seg=6)
        prim('cyl', (0.7 * s, 0.9, 0.5), (0.1, 0.1, 1.0), (20 * s, 0, 0), "#14110F", tag=3, parent=th, seg=6)
        prim('cyl', (0.7 * s, -0.8, 0.5), (0.1, 0.1, 1.0), (-20 * s, 0, 0), "#14110F", tag=3, parent=th, seg=6)
    point((-1.0, 18, 2.0), 60, "#E4FF4A", 0.1)
    camera((1.6, 7.0, 1.3), (0.0, 62, 3.0), 26)
    return dict(name="lastcall", time="night", sun_dir=V((-0.5, 0.6, 0.5)).normalized(), fog=("#16203A", 0.0085), cam_pitch=3.0,
                label="THE LAST CALL", creature=True, hud="DEPARTURE 03:52 / 08 MIN")


# ---------------------------------------------------------------- 5. THE COMPANY
def build_company():
    sc = reset()
    world_color(lin("#F2E6CC"), 0.45)
    room(10, 15, 3.3, "#D8CDB5", "#EDE6DA", "#F6F0E4", 0, tag=1)
    # wainscot + stripe
    for sgn in (-1, 1):
        prim('cube', (5.02 * sgn, 7.5, 0.55), (0.12, 15, 1.1), colour="#4F7A78", tag=1)
        prim('cube', (5.0 * sgn, 7.5, 1.14), (0.14, 15, 0.12), colour="#E8742A", tag=1)
    prim('cube', (0, 15.02, 0.55), (10, 0.12, 1.1), colour="#4F7A78", tag=1)
    prim('cube', (0, 7.5, 0.02), (1.0, 15, 0.03), colour="#E8742A", tag=1)  # floor stripe
    prim('cube', (0, 7.5, 0.025), (0.12, 15, 0.03), colour="#EDE6DA", tag=1)
    for i in range(4):
        prim('cube', (0, 2 + i * 3.8, 3.28), (3.4, 0.5, 0.06), colour="#FFF3D6", glow=True)
        point((0, 2 + i * 3.8, 3.0), 220, "#FFE9C4", 0.4)
    # alcove with Mr. Wick
    prim('cube', (0, 14.6, 1.6), (4.4, 0.4, 3.2), colour="#E8742A", tag=1)
    prim('cube', (0, 14.2, 0.2), (2.6, 1.6, 0.4), colour="#EDE6DA", tag=1)
    fbx("wick_statue", (0, 14.2, 0.4), (0, 0, 0), 2.3, tag=1)
    point((0, 12.0, 3.0), 1100, "#FFE0B0", 0.3, spot=True, aim=(0, 14.2, 1.3), spot_size=50)
    # posters on both walls
    for k, n in enumerate(["poster_welcome", "poster_safety", "poster_quota"]):
        fbx(n, (-4.93, 4.5 + k * 3.3, 1.35), (0, 0, 90), 2.6, folder="Dross", tag=1)
    for k, n in enumerate(["poster_launch", "poster_quiet", "poster_welcome"]):
        fbx(n, (4.93, 4.5 + k * 3.3, 1.35), (0, 0, -90), 2.6, folder="Dross", tag=1)
    fbx("ship_lockers", (-4.6, 10.5, 0), (0, 0, 0), 1.0, tag=1)
    # the chute
    prim('cube', (4.1, 12.6, 0.75), (1.6, 1.7, 1.5), colour="#E8742A", tag=1)
    prim('cube', (3.3, 12.6, 1.0), (0.1, 1.2, 0.34), colour="#1E1C1B")
    prim('cube', (3.28, 12.6, 1.55), (0.06, 1.3, 0.16), colour="#FFD36A", glow=True)
    prim('cube', (4.1, 12.6, 1.62), (1.6, 1.7, 0.14), colour="#EDE6DA", tag=1)
    # terminal + desk
    prim('cube', (-2.6, 5.3, 0.45), (2.2, 0.8, 0.9), colour="#4F7A78", tag=1)
    prim('cube', (-2.6, 5.45, 1.2), (1.0, 0.1, 0.6), (-12, 0, 0), "#FFD36A", glow=True)
    # jump seats
    for k in range(4):
        prim('cube', (3.3, 2.6 + k * 1.25, 0.5), (0.7, 0.7, 0.2), colour="#8F3B33", tag=1)
        prim('cube', (3.65, 2.6 + k * 1.25, 0.95), (0.12, 0.7, 0.9), colour="#8F3B33", tag=1)
    # cheerful sign plate
    prim('cube', (0, 14.9, 2.8), (3.2, 0.1, 0.4), colour="#FFD36A", tag=1)
    camera((0.0, 0.4, 1.55), (0.0, 12, 1.4), 22)
    return dict(name="company", time="interior", sun_dir=None, fog=("#F2E6CC", 0.004), cam_pitch=0.0, label="THE COMPANY", creature=None,
                hud="DUE DILIGENCE / CREW 07")


SCENES = dict(arrival=build_arrival, hunt=build_hunt, deep=build_deep, lastcall=build_last_call, company=build_company)
