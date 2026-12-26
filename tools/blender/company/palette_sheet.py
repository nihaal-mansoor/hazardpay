"""
The company palette and material sheet (docs/art/COMPANY-STYLE.md): every core swatch with its hex and role, the four crew
colours, and the Dross (world) colours they must stand out against.

  blender -b -P tools/blender/company/palette_sheet.py
Renders docs/art/renders/company/palette/palette_sheet.png (1600 x 900).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import company as co  # noqa: E402
import bpy  # noqa: E402

hp, Asset = co.hp, co.Asset
O, R, U = (0, 0, 0), (1, 0, 0), (0, 0, 1)     # the sheet lies on the x-z plane, facing -y


def wrap(text, n):
    words, lines, cur = text.split(), [], ""
    for w in words:
        if len(cur) + len(w) + 1 > n and cur:
            lines.append(cur)
            cur = w
        else:
            cur = (cur + " " + w).strip()
    if cur:
        lines.append(cur)
    return lines


def chip(a, x, z, w, h, colour):
    co.flat(a, [[(x, z), (x + w, z), (x + w, z + h), (x, z + h)]], O, R, U, 2 * co.mw.LAYER, colour)


def main():
    hp.reset_scene()
    a = Asset("palette_sheet", 5)
    W, H = 16.0, 9.0
    co.flat(a, [[(0, 0), (W, 0), (W, H), (0, H)]], O, R, U, 0.0, "CreamLight")
    co.flat(a, [[(0, H - 1.05), (W, H - 1.05), (W, H), (0, H)]], O, R, U, co.mw.LAYER, "Walnut")
    for k, c in enumerate(("Mustard", "BurntOrange", "RustRed")):   # the three company bands under the title bar
        z = H - 1.05 - 0.12 * (k + 1)
        co.flat(a, [[(0, z), (W, z), (W, z + 0.1), (0, z + 0.1)]], O, R, U, co.mw.LAYER, c)
    co.letters(a, ["TALLOW & SONS  -  COMPANY STYLE"], (0.4, H - 0.85, 10.0, H - 0.25), O, R, U, "CreamLight", lift=2 * co.mw.LAYER,
               align='LEFT', label="title")
    co.letters(a, ["Ship, crew, stations, Mr. Wick. Mid-century modern + civic Brutalism + analog tech."], (10.2, H - 0.75, 15.7, H - 0.4),
               O, R, U, "Cream", font=co.PAPER, lift=2 * co.mw.LAYER, align='RIGHT', label="sub")
    # Ten core swatches, two rows of five.
    sw, sh, gx = 2.7, 1.0, 0.32
    for i, (name, hexc, role) in enumerate(co.CORE):
        col, row = i % 5, i // 5
        x = 0.45 + col * (sw + gx)
        z = 6.3 - row * 2.65
        chip(a, x, z, sw, sh, hexc)
        import re as _re
        nice = _re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', name).replace('C R T', 'CRT').replace('CRTAmber', 'CRT Amber')
        nice = 'CRT AMBER' if name == 'CRTAmber' else nice
        co.letters(a, [nice.upper()], (x, z - 0.36, x + sw * 0.6, z - 0.1), O, R, U, "WalnutDark", lift=2 * co.mw.LAYER, align='LEFT', label=name)
        co.letters(a, [hexc], (x + sw * 0.64, z - 0.34, x + sw, z - 0.14), O, R, U, "RustRed", font=co.PAPER, lift=2 * co.mw.LAYER,
                   align='RIGHT', label=name + "h")
        co.letters(a, wrap(role, 34), (x, z - 1.05, x + sw, z - 0.46), O, R, U, "Walnut", font=co.PAPER, lift=2 * co.mw.LAYER,
                   align='LEFT', lead=0.35, cap=0.13, label=name + "r")
    # Crew colours and the world.
    zb = 0.35
    co.letters(a, ["CREW (CO-OP) COVERALLS"], (0.45, zb + 1.1, 6.6, zb + 1.35), O, R, U, "WalnutDark", lift=2 * co.mw.LAYER, align='LEFT',
               label="crew")
    for k, (name, hexc) in enumerate(co.CREW):
        x = 0.45 + k * 1.55
        chip(a, x, zb + 0.3, 1.4, 0.7, hexc)
        co.letters(a, [name.upper() + "  " + hexc], (x, zb, x + 1.4, zb + 0.22), O, R, U, "Walnut", font=co.PAPER, lift=2 * co.mw.LAYER,
                   align='LEFT', label="c" + name)
    co.letters(a, ["THE WORLD (DROSS, TALLOW NOIR): NOT COMPANY"], (6.9, zb + 1.1, 15.6, zb + 1.35), O, R, U, "WalnutDark",
               lift=2 * co.mw.LAYER, align='LEFT', label="world")
    for k, name in enumerate(("DrossGround", "DrossDust", "DrossRock", "DrossInk", "DrossSky")):
        x = 6.9 + k * 1.75
        hexc = hp.PALETTE[name]
        chip(a, x, zb + 0.3, 1.6, 0.7, hexc)
        co.letters(a, [name[5:].upper() + "  " + hexc], (x, zb, x + 1.6, zb + 0.22), O, R, U, "Walnut", font=co.PAPER,
                   lift=2 * co.mw.LAYER, align='LEFT', label="w" + name)
    ob = a.build(ao=False, gradient=0.0)
    co.setup(dict(co.STUDIO, light=(1.0, 1.0, 1.0), shadow=(1.0, 1.0, 1.0), fog=(500.0, 900.0, 0.0)), lines=False)
    sun = bpy.data.objects["Sun"]
    sun.rotation_euler = (math.radians(90), 0, 0)     # straight onto the sheet: every chip shows its true colour
    cd = bpy.data.cameras.new("SheetCam")
    cd.type = 'ORTHO'
    cd.ortho_scale = W
    cam = hp.link(bpy.data.objects.new("SheetCam", cd))
    cam.location = (W / 2, -10, H / 2)
    cam.rotation_euler = (math.radians(90), 0, 0)
    co.render(cam, "palette", "palette_sheet")


if __name__ == "__main__":
    main()
