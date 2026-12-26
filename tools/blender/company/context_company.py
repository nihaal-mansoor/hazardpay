"""
Context shots for the company style: the Due Diligence (the hauler, ship_hauler.py) and its crew against the dark Dross
world (Tallow Noir) at dusk and night: "out of place in a strange world". RENDERS ONLY.

  blender -b -P tools/blender/company/context_company.py -- [noao] [only=shot,shot]

Shots: dusk wide at the ramp, night at the foot of the ramp, a 100 m silhouette check at dusk, the bridge looking out
through the canopy (glass hidden), a crew member out in the dark with the ship behind.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import company as co  # noqa: E402
import bpy  # noqa: E402

import ship_hauler as sh  # noqa: E402
import crew_company as cc  # noqa: E402

hp = co.hp
ONLY = co.ONLY


def helmet_lamp(root, energy=60.0):
    """A warm spot from the helmet lamp, parented to the Head joint, looking forward and a little down."""
    head = cc.joints(root)["Head"]
    d = bpy.data.lights.new("HelmetLamp", 'SPOT')
    d.energy = energy
    d.color = hp.col("LampWarm")
    d.spot_size = math.radians(48)
    d.spot_blend = 0.7
    d.shadow_soft_size = 0.05
    ob = hp.link(bpy.data.objects.new("HelmetLamp", d))
    ob.parent = head
    ob.location = (0, 0.22, 0.3)
    ob.rotation_euler = (math.radians(75), 0, 0)
    return ob


def crew_member(base, tag, suit, loc, yaw, kind="stand", lamp=True):
    r = cc.clone(base, tag, suit=suit)
    for o in [r] + list(r.children_recursive):   # the base body is hidden; its copies must not be
        o.hide_render = False
    cc.pose(r, kind)
    cc.place(r, loc, yaw)
    if lamp:
        helmet_lamp(r)
    return r


def ramp_z(y):
    """Height of the lowered ramp's walking face at y (hinge (y -9.15, z 1.2), 20 degrees down to the ground)."""
    hy, hz = sh.RAMP_HINGE[1], sh.RAMP_HINGE[2]
    return max(0.0, hz - (hy - y) * math.tan(math.radians(20)))


def ship_lights():
    out = sh.interior_lamps()
    out.append(co.point((0, -9.6, 2.8), "LampWarm", energy=160.0, radius=1.0, name="RampSpill"))
    out.append(co.spot((0, -9.4, 4.5), (0, -12.5, 0.0), "LampWarm", energy=420.0, angle=80, blend=0.6, name="RampFlood"))
    out.append(co.point((0, -8.6, 7.4), "AmberGlow", energy=140.0, radius=0.3, name="Beacon"))
    for sx in (-1, 1):
        out.append(co.point((sx * 8.75, -7.2, 2.95), "Exhaust", energy=40.0, radius=0.5, name="PodGlow"))
        out.append(co.point((sx * 4.05, -10.0, 3.25), "Exhaust", energy=30.0, radius=0.5, name="MainGlow"))
        for y in (-7.0, -3.0, 1.0, 5.0):
            out.append(co.point((sx * 6.7, y, 1.45), "AmberGlow", energy=6.0, radius=0.2, name="Running"))
        out.append(co.spot((sx * 2.4, 9.8, 1.6), (sx * 3.0, 22.0, 0.0), "LampWarm", energy=600.0, angle=40, blend=0.5, name="Landing"))
    return out


def main():
    hp.reset_scene()
    co.setup(co.DUSK, line_px=1.2)
    co.ink()
    co.dross_world(seed=11, view=(240.0, 48.0, 112.0))
    interior = sh.build_interior()
    h, pods, r = sh.build_exterior()
    sh.set_ramp(r, True)
    base = cc.build_crew(suit=None, ao=co.AO, name="Crew")
    for o in [base] + list(base.children_recursive):
        o.hide_render = True
    suits = [hp.col(hx) for _, hx in co.CREW]
    crew_member(base, "c0", suits[0], (0.7, -10.6, ramp_z(-10.6)), 180, "walk")
    crew_member(base, "c1", suits[2], (-1.6, -13.6, 0.0), 205, "walk")
    crew_member(base, "c2", suits[1], (0.2, -7.4, sh.FLOOR), 180, "carry")
    crew_member(base, "c3", suits[3], (4.2, -14.2, 0.0), 150, "stand")
    lone = crew_member(base, "lone", suits[1], (-5.5, -24.0, 0.0), 205, "walk")
    front = crew_member(base, "front", suits[2], (2.4, 17.5, 0.0), 160, "stand")
    lights = ship_lights()
    print(f"[z-fight] total unresolved pairs: {co.Asset.issues}")

    def shot(name, mood, loc, look, lens, fog):
        if ONLY and name not in ONLY:
            return
        hp.set_mood(**mood)
        hp.set_fog(*fog)
        cam = co.cam_at("Cam_" + name, loc, look, lens)
        co.render(cam, "context", name)

    shot("ctx_dusk_ramp", co.DUSK, (-13.0, -27.0, 2.4), (0.0, -5.5, 2.7), 30, (30.0, 130.0, 0.92))
    shot("ctx_night_ramp", co.NIGHT, (2.6, -17.6, 1.25), (0.0, -6.5, 2.3), 26, (26.0, 100.0, 0.95))
    shot("ctx_silhouette_100m", co.DUSK, (-72.0, -68.0, 1.7), (0.0, 0.0, 3.0), 50, (70.0, 320.0, 0.75))
    shot("ctx_night_out", co.NIGHT, (-8.3, -29.5, 1.5), (0.5, -4.0, 2.6), 30, (26.0, 100.0, 0.95))
    interior["glass"].hide_render = True
    shot("ctx_bridge_out", co.DUSK, (0.8, 5.2, sh.FLOOR + 1.68), (-0.3, 16.0, sh.FLOOR + 0.9), 20, (24.0, 120.0, 0.9))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(co.OUT, "context", "context_company.blend"))


if __name__ == "__main__":
    main()
