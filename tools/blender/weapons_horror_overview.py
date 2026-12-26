"""
The combined horror-pass contact sheet for both weapons (docs/art/HORROR-LAYER.md):
  blender -b -P tools/blender/weapons_horror_overview.py
Reads the renders made by weapon_severance.py (Combat Knife) and weapon_notary.py (Service Pistol) from
docs/art/renders/horror/weapons/{knife,pistol}/ and writes docs/art/renders/horror/weapons/_overview.png.
Run both weapon scripts first. Tri counts are read from the weapon scripts' labels below; update them if a model
changes.
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
DIR = os.path.join(ROOT, "docs", "art", "renders", "horror", "weapons")

KNIFE = "Combat Knife  |  1724 tris, 0 overlaps"
PISTOL = "Service Pistol  |  3108 tris, 0 overlaps, 0 clearance hits"


def lib():
    """weapon_severance.py's helpers without running it (its contact sheet is reused)."""
    path = os.path.join(HERE, "weapon_severance.py")
    with open(path, encoding="utf-8") as fh:
        src = re.sub(r"(?m)^main\(\)\s*$", "", fh.read())
    sys.argv = [a for a in sys.argv if a != "--"] + ["--", "plain"]
    ns = {"__file__": path, "__name__": "severance_lib"}
    exec(compile(src, path, "exec"), ns)
    return ns


ns = lib()
k, p = os.path.join(DIR, "knife"), os.path.join(DIR, "pistol")
items = [(os.path.join(k, "side_left.png"), KNIFE + "  |  side"),
         (os.path.join(k, "closeup_guard.png"), "Combat Knife: hardened tallow packed at the heel"),
         (os.path.join(k, "closeup_blade.png"), "Combat Knife: RETURN ON DEATH under the T<>S mark"),
         (os.path.join(k, "closeup_pommel.png"), "Combat Knife: Mr. Wick sticker on the pommel, peeling"),
         (os.path.join(k, "closeup_grip.png"), "Combat Knife: fat-soaked cloth tape over the scales"),
         (os.path.join(k, "first_person.png"), "Combat Knife: first person"),
         (os.path.join(p, "left.png"), PISTOL + "  |  left"),
         (os.path.join(p, "closeup_grip.png"), "Service Pistol: Mr. Wick sticker on the grip"),
         (os.path.join(p, "closeup_flank.png"), "Service Pistol: T&S stencil, SMILE! sticker"),
         (os.path.join(p, "closeup_tag.png"), "Service Pistol: a previous owner's tag, CREW 6"),
         (os.path.join(p, "closeup_drips.png"), "Service Pistol: tallow in the serrations, at the hammer"),
         (os.path.join(p, "first_person.png"), "Service Pistol: first person")]
missing = [f for f, _ in items if not os.path.exists(f)]
if missing:
    raise SystemExit(f"render the weapons first, missing: {missing}")
ns["contact_sheet"](items, os.path.join(DIR, "_overview.png"), cols=3)
