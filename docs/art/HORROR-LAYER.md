# Hazard Pay: the horror layer (Dross and everything after)

Chosen by the user on 2026-12-20, on top of the Rust Belt Dusk theme (`DROSS-THEME.md`). Feedback that led here: "the prop design needs more horror aspect to it. Right now it looks plain. I want something that makes it look and feel unique."

Three strands, used together. **Tallow Rot** is the signature (no other game looks like this); the other two give it a human story.

## 1. Tallow Rot (signature)
The company renders everything into tallow, and the planet is slowly being greased shut. Wherever Tallow & Sons has worked, pale animal fat seeps, drips and hardens like candle wax.

- **Wax drips and curtains:** pale fat runs from seams, rivets, hinges, pipe joints and the underside of anything horizontal, and hardens into drips, stalactites and thick lumpy curtains. Thickest at the bottom, thinning upwards. Low poly: tapered drip columns ending in a bead, layered lumps.
- **Pooled wax:** puddles hardened around the bases of vats, drums and machinery, like a candle that has melted onto a table. Pooled wax always sits on the ground with its own height (no coplanar faces with the ground).
- **Things set in the wax:** small teeth, finger bones, a ring, a screw. A few per prop, never a pile. They read as seeds in the wax from 5 m and as teeth from 1 m. That is the dread.
- **Greasy handprints and smears:** dark translucent-looking prints where someone grabbed a ladder, a door or a lever.
- **Tallow candles:** caged company candles (a fat candle in a little steel cage with a T&S plate) as secondary lights: on lamp posts, in the wreck, on the plant's walls. Some lit (glow via vertex alpha 0), most burnt down to stubs with wax spilling.
- **Colours (vertex colours, linear-ish display values):**
  - fresh tallow `#E9DFBE`, aged/yellowed tallow `#D6C48A`, dirty tallow `#A89468`
  - grease sheen (darker, on fresh drips) `#7A6A48`, soot around candle tops `#2A2420`
  - teeth/bone `#E7E0CB` with a slightly darker root `#B9AE92`
- **Amount:** every man-made prop gets some; vats, the plant, the smelter and the wreck get the most. Containers: a seam or two. Never so much that the object's silhouette is lost.

## 2. Corporate cheer, defaced
Tallow & Sons is relentlessly cheerful. The dead crews were not.

- **Tally, the company mascot:** a smiling tallow candle with a little flame for hair, big round friendly eyes, a T&S bow tie, waving. Company orange and cream. Appears on posters, stickers, signs, the side of the ship, the store.
- **Slogans** (short, cheerful, wrong): "SAFETY IS A FAMILY VALUE", "EVERY GRAM COUNTS", "SMILE! YOU'RE ON SHIFT", "TALLY SAYS: NO WASTE", "YOUR FAMILY IS PROUD OF YOU", "RETURN ALL COMPANY PROPERTY ON DEATH".
- **Defaced:** eyes scratched or burnt out of Tally, tally marks (days survived) scratched in groups of five, warnings scrawled over the slogans: "IT HEARS YOU", "DON'T RUN", "THEY DON'T WAIT", "WHERE IS CREW 6", "COUNT YOUR TEETH". Scrawls are rough strokes (geometry or vertex paint), not fonts.
- **Stickers:** small Tally smiley stickers on equipment (a helmet, a gun grip, a vat), some peeled, one with the face scratched off.

## 3. Traces of lost crews
People worked here and did not leave.

- **Grave markers:** contractor helmets hung on fence posts and rebar, each with a strip of tape with a name or number.
- **Left behind:** a single boot standing upright, a glove snagged on razor wire, a lunch tin, a photo pinned under a stone, a child's crayon drawing taped inside a locker.
- **Names:** tape name strips on lockers crossed out one by one; numbers stencilled on suits and gear (crew members are numbered, like property).
- **Drag marks** toward the plant and the vats (decals on the ground, with their own height layer).

## Rules (unchanged, still strict)
- Low poly, premium, readable. The horror is in the details at 1-5 m; the silhouette at 20 m stays clean.
- **No overlapping faces:** `hp.py` `Asset.audit/resolve` must report 0 unresolved coplanar pairs. Drips, wax and decals sit on their own surfaces with a gap or are cut into the mesh, never flush coplanar on top.
- Collision boxes (`colliders.json`, `colliders_batch2.json`) keep their footprints: added wax and drips stay inside the boxes or are thin enough not to matter (no new snags).
- Glow (lit candles, lamp lenses) via vertex alpha 0.
- Not gore: no blood pools, no bodies in pieces. Fat, teeth, bones, absence and wrong cheerfulness.
- Names in the game are plain and common (user rule 2026-12-20): Combat Knife, Service Pistol, credits. Proper names stay for the company (Tallow & Sons), the mascot (Tally), the ship and places.
