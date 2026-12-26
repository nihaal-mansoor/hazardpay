"""Six art directions as numpy post-processes over the data passes made by reflib.render_passes."""
import os, json, math
import numpy as np
from reflib import W, H, CACHE, rgb, srgb_np, save_png, render_text

FOLDERS = dict(arrival="1-arrival", hunt="2-hunt", deep="3-deep", lastcall="4-last-call", company="5-company")
NAMES = dict(a="a-safety-print", b="b-tallow-chiaroscuro", c="c-linocut", d="d-mignola", e="e-diorama", f="f-survey-scanner")
rng = np.random.RandomState(7)
YY, XX = np.mgrid[0:H, 0:W].astype(np.float32)


# ------------------------------------------------------------------ tools
def box(img, r):
    r = int(r)
    if r < 1:
        return img
    out = img
    for ax in (0, 1):
        n = out.shape[ax]
        pad = [(0, 0)] * out.ndim
        pad[ax] = (r + 1, r)
        p = np.pad(out, pad, mode='edge')
        c = np.cumsum(p, axis=ax, dtype=np.float64)
        sl_hi = [slice(None)] * out.ndim
        sl_lo = [slice(None)] * out.ndim
        sl_hi[ax] = slice(2 * r + 1, 2 * r + 1 + n)
        sl_lo[ax] = slice(0, n)
        out = ((c[tuple(sl_hi)] - c[tuple(sl_lo)]) / (2 * r + 1)).astype(np.float32)
    return out


def blur(img, r, it=2):
    for _ in range(it):
        img = box(img, max(1, int(r / 1.7)))
    return img


def hblur(img, r):
    n = img.shape[1]
    p = np.pad(img, ((0, 0), (r + 1, r)) + ((0, 0),) * (img.ndim - 2), mode='edge')
    c = np.cumsum(p, axis=1, dtype=np.float64)
    return ((c[:, 2 * r + 1:2 * r + 1 + n] - c[:, :n]) / (2 * r + 1)).astype(np.float32)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def lumi(c):
    return c[..., 0] * 0.2126 + c[..., 1] * 0.7152 + c[..., 2] * 0.0722


def upnoise(scale, seed=None):
    r = np.random.RandomState(seed) if seed is not None else rng
    sm = r.rand(H // scale + 3, W // scale + 3).astype(np.float32)
    big = np.kron(sm, np.ones((scale, scale), dtype=np.float32))
    big = box(big, max(1, scale // 2))
    big = box(big, max(1, scale // 2))
    return big[scale:scale + H, scale:scale + W]


def fnoise(seed=0, base=64):
    n = upnoise(base, seed) * 0.5 + upnoise(base // 2, seed + 1) * 0.3 + upnoise(max(2, base // 4), seed + 2) * 0.2
    return (n - n.mean()) / (n.std() + 1e-6)


def shift(img, dx, dy):
    return np.roll(np.roll(img, int(dy), axis=0), int(dx), axis=1)


def dilate(m, r):
    """soft dilation of a 0..1 mask"""
    return np.clip(blur(m, r * 1.6, 2) * 3.0, 0, 1)


def tone(x, ex=1.0):
    x = np.maximum(x * ex, 0)
    return srgb_np(x * (1 + x / 6.0) / (1 + x))


def hexc(h):
    return rgb(h)


def mix(a, b, t):
    t = t[..., None] if (hasattr(t, 'ndim') and t.ndim == 2 and np.ndim(a) == 3) else t
    return a * (1 - t) + b * t


def gradmap(v, stops):
    """stops: list of (pos, '#hex'); v: HxW 0..1"""
    pos = np.array([p for p, _ in stops], dtype=np.float32)
    cols = np.stack([rgb(c) for _, c in stops])
    out = np.zeros(v.shape + (3,), dtype=np.float32)
    for ch in range(3):
        out[..., ch] = np.interp(v, pos, cols[:, ch])
    return out


def halftone(val, cell=9.0, angle=45.0, aa=0.09):
    th = math.radians(angle)
    u = XX * math.cos(th) + YY * math.sin(th)
    v = -XX * math.sin(th) + YY * math.cos(th)
    fu = (u / cell) % 1.0 - 0.5
    fv = (v / cell) % 1.0 - 0.5
    d = np.sqrt(fu * fu + fv * fv)
    r = np.sqrt(np.clip(val, 0, 1) / math.pi) * 1.02
    return smooth(r + aa, r - aa, d) * (val > 0.01)


def sobel_mag(a):
    gx = np.roll(a, -1, 1) - np.roll(a, 1, 1)
    gy = np.roll(a, -1, 0) - np.roll(a, 1, 0)
    return np.sqrt(gx * gx + gy * gy)


# ------------------------------------------------------------------ data
class P:
    pass


def load(n):
    p = P()
    g = lambda k: np.load(os.path.join(CACHE, f"{n}_{k}.npy")).astype(np.float32)
    lit = g("lit")
    p.lit = lit[..., :3]
    p.a = np.clip(lit[..., 3], 0, 1)
    p.albedo = g("albedo")[..., :3]
    p.nrm = g("normal")[..., :3]
    p.depth = np.where(p.a > 0.02, g("depth")[..., 0], 4000.0)
    p.mask = g("mask")[..., :3]
    p.glow = g("glow")[..., :3]
    p.meta = json.load(open(os.path.join(CACHE, n + "_meta.json")))
    p.n = n
    p.geo = (p.a > 0.5).astype(np.float32)
    p.L = lumi(p.lit)
    return p


def line_art(p, dthr=0.045, nthr=0.55, w=2):
    ld = np.log(np.maximum(p.depth, 0.1))
    e = np.maximum(np.abs(np.roll(ld, -1, 0) - ld), np.abs(np.roll(ld, -1, 1) - ld))
    e = (e > dthr).astype(np.float32)
    nn = np.abs(np.roll(p.nrm, -1, 0) - p.nrm).sum(-1) + np.abs(np.roll(p.nrm, -1, 1) - p.nrm).sum(-1)
    e = np.maximum(e, ((nn > nthr) & (p.a > 0.5)).astype(np.float32))
    ed = np.abs(np.roll(p.a, -1, 0) - p.a) + np.abs(np.roll(p.a, -1, 1) - p.a)
    e = np.maximum(e, (ed > 0.3).astype(np.float32))
    if w > 1:
        e = np.clip(blur(e, w * 1.8, 2) * 3.5, 0, 1)
    return e


def sky_param(p):
    """elevation 0..1 (0 horizon, 1 high) per row, plus sun/moon screen distance."""
    fpx = p.meta["fpx"]
    pitch = p.meta.get("cam_pitch", 0.0)
    e = pitch + np.degrees(np.arctan((H / 2 - YY) / fpx))
    return np.clip(e / 55.0, 0, 1)


def sun_glow(p, r=160):
    if p.meta.get("sun_px") is None or p.meta["sun_px"][2] < 0:
        return np.zeros((H, W), dtype=np.float32)
    sx, sy, _ = p.meta["sun_px"]
    d = np.sqrt((XX - sx) ** 2 + (YY - sy) ** 2)
    return np.exp(-(d / r) ** 2)


def fog_amount(p):
    col, dens = p.meta["fog"]
    return 1 - np.exp(-dens * np.minimum(p.depth, 1500.0)), rgb(col)


def vignette(k=0.35, p=2.2):
    d = np.sqrt(((XX - W / 2) / (W / 2)) ** 2 + ((YY - H / 2) / (H / 2)) ** 2)
    return 1 - k * np.clip(d, 0, 1.4) ** p


def over(bg, fg, a):
    return bg * (1 - a[..., None]) + fg * a[..., None]


def paper(base, grain=0.05, seed=3):
    n = fnoise(seed, 6) * grain + fnoise(seed + 5, 2) * grain * 0.6
    return base[None, None, :] * (1 + n[..., None])


def dusk(p):
    return p.meta["time"] in ("dusk",)


def dark(p):
    return p.meta["time"] in ("dark", "night")


# ================================================================== A. Industrial Safety Print
def style_a(p):
    t = p.meta["time"]
    nightmode = t in ("dark", "night")
    fa, fcol = fog_amount(p)
    L = tone(p.lit, 1.55 if not nightmode else 1.7)
    Lm = lumi(L)
    Lm = Lm * (1 - fa * 0.7)
    e = sky_param(p)
    glow_l = lumi(p.glow)
    if nightmode:
        paper_c, ink_c, o_c, y_c = hexc("#16212F"), hexc("#EADFC2"), hexc("#E0541E"), hexc("#F6BE22")
    else:
        paper_c, ink_c, o_c, y_c = hexc("#EBDFC0"), hexc("#151C26"), hexc("#D8431B"), hexc("#F2B91F")
    base = paper(paper_c, 0.035)
    # sky tone: lighter near the horizon / sun
    sg = sun_glow(p, 220)
    sky_orange = np.clip((1 - e * 1.6) * 0.8 + sg * 0.5, 0, 1) if not nightmode else np.clip(0.5 - e, 0, 0.4)
    sky_orange = sky_orange * (1 - p.geo)
    # fields
    ad = srgb_np(np.clip(p.albedo, 0, 1))
    chroma = ad.max(-1) - ad.min(-1)
    warm = ((chroma > 0.2) & (p.geo > 0.5)).astype(np.float32)
    warm = (blur(warm, 3) > 0.5).astype(np.float32)
    brand_y = ((p.albedo[..., 0] > 0.45) & (p.albedo[..., 2] < 0.12) & (p.albedo[..., 1] > 0.3)).astype(np.float32) * p.geo
    yellow = np.maximum(dilate((glow_l > 0.25).astype(np.float32), 9), brand_y * 0.9)
    yellow = np.maximum(yellow, np.clip(sg * 1.3 - 0.35, 0, 1) * (1 - p.geo)) if (not nightmode and p.meta.get("sun_px")) else yellow
    # ink: black halftone of darkness
    if nightmode:
        light = np.clip((Lm - 0.03) * 2.4, 0, 1)
        k = halftone(light, 8, 45) * p.geo
        k = np.maximum(k, halftone(np.clip(0.08 + sky_orange * 0.5, 0, 1), 11, 15) * (1 - p.geo) * 0.0)
    else:
        darkv = np.clip((0.78 - Lm) * 1.35, 0, 1) * p.geo
        darkv = np.where(darkv > 0.9, 1.0, darkv)
        k = halftone(darkv, 8, 45)
        k = np.where(darkv > 0.62, np.maximum(k, smooth(0.6, 0.7, darkv)), k)
    lines = line_art(p, w=2) * p.geo * 1.0
    o_cov = np.maximum(warm * 0.95, halftone(sky_orange, 12, 75))
    o_cov = np.maximum(o_cov, 0)
    # misregistration
    o_cov = shift(o_cov, 6, 3)
    yellow = shift(yellow, -5, 4)
    kk = np.clip(np.maximum(k, lines), 0, 1)
    kk = shift(kk, -2, 1)
    # printing
    out = base.copy()
    if nightmode:
        out = over(out, np.broadcast_to(o_c, out.shape), o_cov * 0.9)
        out = over(out, np.broadcast_to(y_c, out.shape), yellow * 0.95)
        out = over(out, np.broadcast_to(ink_c, out.shape), np.clip(kk, 0, 1) * 0.9)
    else:
        out = over(out, np.broadcast_to(y_c, out.shape), yellow)
        out = out * (1 - o_cov[..., None] * (1 - o_c[None, None, :] * 1.0))  # multiply
        out = over(out, np.broadcast_to(ink_c, out.shape), kk)
        # white glow centres stay paper
        out = over(out, np.broadcast_to(paper_c, out.shape) * 1.04, np.clip((glow_l > 0.8).astype(np.float32), 0, 1))
    # ink speckle + grain
    speck = (fnoise(9, 3) > 1.7).astype(np.float32) * 0.5
    out = over(out, np.broadcast_to(ink_c, out.shape), speck * 0.4)
    # poster frame border
    m = 26
    frame = ((XX < m) | (XX > W - m) | (YY < m) | (YY > H - m)).astype(np.float32)
    inner = ((XX < m + 5) | (XX > W - m - 5) | (YY < m + 5) | (YY > H - m - 5)).astype(np.float32) - frame
    out = over(out, np.broadcast_to(paper_c, out.shape), frame)
    out = over(out, np.broadcast_to(ink_c, out.shape), inner)
    return out


# ================================================================== B. Tallow Chiaroscuro
def style_b(p):
    t = p.meta["time"]
    fa, fcol = fog_amount(p)
    ex = {"dusk": 1.0, "dark": 1.5, "night": 2.2, "interior": 0.42}[t]
    x = np.maximum(p.lit * ex, 0)
    y = np.power(x, 1.22)
    y = np.maximum(y - 0.012, 0) * 1.25
    y = srgb_np(y * (1 + y / 5) / (1 + y))
    Lm = lumi(y)
    stops = [(0.0, "#050304"), (0.08, "#150C0A"), (0.25, "#4A2412"), (0.5, "#A8561C"), (0.75, "#E8A650"), (1.0, "#FFF0C8")]
    gm = gradmap(np.clip(Lm * 1.25, 0, 1), stops)
    if t == "interior":
        gm = gradmap(np.clip(Lm * 0.9, 0, 1), [(0, "#0C0705"), (0.3, "#5A2E14"), (0.6, "#C98A3C"), (0.85, "#F3D699"), (1, "#FFF6DC")])
    col = 0.62 * gm + 0.38 * (y * np.array([1.05, 0.93, 0.78], dtype=np.float32))
    # wax subsurface glow: pale material transmits the nearest light
    wax = p.mask[..., 1]
    ls = blur(p.L * (p.geo), 14)
    sss = blur(wax, 10) * (0.35 + np.clip(ls * 3.0, 0, 1))
    col = col + sss[..., None] * np.array([0.55, 0.26, 0.07], dtype=np.float32) * (0.5 if t != "interior" else 0.1)
    # sky
    e = sky_param(p)
    sg = sun_glow(p, 260)
    if t == "dusk":
        sky = gradmap(np.clip(e * 1.3, 0, 1), [(0, "#7A3818"), (0.25, "#3A1A12"), (0.6, "#120A0C"), (1, "#050306")])
        sky = sky + sg[..., None] * np.array([0.5, 0.2, 0.04], dtype=np.float32)
    elif t == "night":
        sky = gradmap(np.clip(e * 1.4, 0, 1), [(0, "#1E1A22"), (0.4, "#0C0C14"), (1, "#030306")])
    else:
        sky = np.zeros((H, W, 3), dtype=np.float32) + hexc("#050405")
    fogc = sky[int(H * 0.5)].mean(0) if t != "interior" else hexc("#C98A3C")
    col = col * (1 - fa[..., None] * 0.6) + (fogc[None, None, :] if np.ndim(fogc) == 1 else fogc) * fa[..., None] * 0.6 * (0.5)
    img = over(sky, col, p.geo * 0 + np.where(p.a > 0.02, np.clip(p.a, 0, 1), 0))
    # lights: visible sources + bloom
    gl = p.glow
    img = img + gl * 0.7 * (p.geo[..., None])
    bl = blur(np.maximum(lumi(img) - (0.45 if t != "interior" else 0.8), 0) * 2.0, 28, 3)
    b2 = blur(np.maximum(lumi(img) - 0.7, 0) * 2.0, 8, 2)
    warm = np.array([1.0, 0.62, 0.25], dtype=np.float32)
    img = img + bl[..., None] * warm * 0.95 + b2[..., None] * np.array([1.0, 0.8, 0.5], dtype=np.float32) * 0.5
    # painterly: edge-aware smoothing + brush streaks + canvas
    sm = blur(img, 3, 2)
    gmag = blur(sobel_mag(lumi(img)), 4)
    wgt = np.clip(gmag * 7.0, 0, 1)[..., None]
    img = sm * (1 - wgt) + img * wgt
    st = hblur(rng.rand(H, W).astype(np.float32), 12)
    st = (st - 0.5) * 2
    img = img * (1 + 0.14 * st[..., None]) + 0.0
    weave = 0.025 * (np.sin(XX * 1.7) + np.sin(YY * 1.7))
    img = img * (1 + weave[..., None])
    # warp for hand-painted edges
    n1, n2 = fnoise(21, 32), fnoise(22, 32)
    ix = np.clip(XX + n1 * 2.2, 0, W - 1).astype(np.int32)
    iy = np.clip(YY + n2 * 2.2, 0, H - 1).astype(np.int32)
    img = img[iy, ix]
    img = img * vignette(0.62, 2.0)[..., None]
    # cool deep shadows (Hopper / Caravaggio)
    dk = np.clip(1 - lumi(img) * 6, 0, 1)
    img = img + dk[..., None] * np.array([0.0, 0.006, 0.012], dtype=np.float32)
    return srgb_np(img) if False else np.clip(img, 0, 1)


# ================================================================== C. Linocut / Woodcut
def style_c(p):
    t = p.meta["time"]
    nightmode = t in ("dark", "night")
    fa, fcol = fog_amount(p)
    ex = {"dusk": 1.5, "dark": 2.0, "night": 1.5, "interior": 0.9}[t]
    L = lumi(tone(p.lit, ex))
    L = L * (1 - fa * 0.65) + fa * 0.55 * 0.65
    L = np.where(p.geo > 0.5, L, 0.5)
    paper_c, ink_c, plate = hexc("#EADFC4"), hexc("#14100E"), hexc("#C8481E")
    if t == "interior":
        plate = hexc("#D8581F")
    Ls = blur(L, 2, 1)
    wob = fnoise(5, 40) * 0.5
    th1, th2 = math.radians(40), math.radians(-35)
    u1 = (XX * math.cos(th1) + YY * math.sin(th1)) / 7.5 + wob
    u2 = (XX * math.cos(th2) + YY * math.sin(th2)) / 7.5 + wob * 0.8
    f1 = u1 % 1.0
    f2 = u2 % 1.0
    if not nightmode:
        w1 = np.clip((0.66 - Ls) * 2.0, 0, 1)
        w2 = np.clip((0.30 - Ls) * 2.6, 0, 1)
        ink = np.maximum((f1 < w1).astype(np.float32), (f2 < w2).astype(np.float32))
        ink = np.where(Ls < 0.08, 1.0, ink)
        # smooth AA
        ink = blur(ink.astype(np.float32), 1.2, 1)
        ink = np.clip((ink - 0.4) * 2.4, 0, 1)
    else:
        # white-line cuts into a black block
        w1 = np.clip((Ls - 0.12) * 2.6, 0, 1)
        w2 = np.clip((Ls - 0.35) * 2.4, 0, 1)
        cut = np.maximum((f1 < w1).astype(np.float32), (f2 < w2).astype(np.float32))
        cut = np.where(Ls > 0.7, 1.0, cut)
        cut = np.clip((blur(cut.astype(np.float32), 1.2, 1) - 0.4) * 2.4, 0, 1)
        ink = 1 - cut
    # sky: wood-grain horizontal bands, wavy, denser toward the top
    e = sky_param(p)
    wave = np.sin(XX / 55.0 + e * 20) * 3 + fnoise(8, 60) * 3
    band = ((YY + wave) / (5 + 9 * (1 - e)) ) % 1.0
    sw = np.clip(0.15 + e * 0.8 + (0.25 if nightmode else 0), 0, 0.95)
    sky_ink = (band < sw).astype(np.float32)
    sg = sun_glow(p, 120)
    sky_ink = sky_ink * (1 - np.clip(sg * 2.0, 0, 1))
    if nightmode:
        sky_ink = np.maximum(sky_ink * 0.55, 0.0)
        sky_ink = 1 - np.clip(((band < 0.12) * (e > 0.3)).astype(np.float32), 0, 1)
    ink = np.where(p.geo > 0.5, ink, sky_ink)
    # carved outlines, thick, with jitter
    jit = fnoise(31, 10)
    edges = line_art(p, dthr=0.05, w=3) * (1 + jit * 0.2 > 0.82)
    ink = np.maximum(ink, np.clip(edges * 1.2, 0, 1))
    # second plate: warm areas, misregistered
    ad = srgb_np(np.clip(p.albedo, 0, 1))
    chroma = ad.max(-1) - ad.min(-1)
    warmm = ((chroma > 0.2) & (Ls > 0.15)).astype(np.float32) * p.geo
    warmm = np.maximum(warmm, dilate((lumi(p.glow) > 0.2).astype(np.float32), 8))
    sk = np.clip(sg * 1.4 - 0.2, 0, 1) + (np.clip(0.5 - e, 0, 1) * 0.6) * (1 - p.geo) * (0.0 if nightmode else 1.0)
    warmm = np.maximum(warmm, (sk > 0.3).astype(np.float32))
    chip = (fnoise(40, 3) > 1.1).astype(np.float32)
    warmm = shift(warmm * (1 - chip * 0.6), 7, -5)
    out = paper(paper_c, 0.04)
    if nightmode:
        out = paper(hexc("#101010"), 0.02) * 0 + ink_c[None, None, :]
        pc = paper(paper_c, 0.05)
        out = over(out, np.broadcast_to(plate, out.shape), warmm * 0.55 * (1 - ink * 0.0))
        out = over(out, pc, (1 - ink) * 0.95)
    else:
        out = over(out, np.broadcast_to(plate, out.shape), warmm * 0.85)
        out = over(out, np.broadcast_to(ink_c, out.shape), ink * 0.97)
    # rough ink texture
    tex = (fnoise(4, 2) > 1.35).astype(np.float32) * 0.25
    out = over(out, paper(paper_c, 0.02), tex * ink) if not nightmode else out
    # block edge
    m = 20
    fr = ((XX < m) | (XX > W - m) | (YY < m) | (YY > H - m)).astype(np.float32)
    jag = (fnoise(33, 5) > 0.0).astype(np.float32)
    out = over(out, paper(paper_c, 0.03), fr)
    return out


# ================================================================== D. Mignola Shadow Shapes
def style_d(p):
    t = p.meta["time"]
    accent = hexc("#F2C230") if t in ("dark", "interior") else hexc("#FF8A1F")
    black = hexc("#0C0A0B")
    fa, fcol = fog_amount(p)
    ex = {"dusk": 1.5, "dark": 3.0, "night": 4.0, "interior": 1.0}[t]
    L = lumi(tone(p.lit, ex))
    L = L * (1 - fa * 0.5) + 0.3 * fa * 0.5
    Ls = blur(L, 5, 2)
    thr_b = {"dusk": 0.26, "dark": 0.2, "night": 0.2, "interior": 0.34}[t]
    thr_m = {"dusk": 0.5, "dark": 0.6, "night": 0.6, "interior": 0.72}[t]
    shape_blk = (blur((Ls < thr_b).astype(np.float32), 5, 2) > 0.5).astype(np.float32)
    shape_mid = (blur((Ls < thr_m).astype(np.float32), 6, 2) > 0.5).astype(np.float32)
    # palette: desaturated rust
    if t == "interior":
        lightc, midc = hexc("#C9B898"), hexc("#7A6A58")
    else:
        lightc, midc = hexc("#8F7766"), hexc("#4B3A35")
    # light shapes keep a trace of the albedo hue so props stay readable
    hue = p.albedo / (np.maximum(p.albedo.max(-1, keepdims=True), 1e-3))
    desat = lumi(hue)[..., None] * 0.55 + hue * 0.45
    geo = np.broadcast_to(lightc, (H, W, 3)) * (0.75 + 0.35 * desat)
    geo = np.where(shape_mid[..., None] > 0.5, np.broadcast_to(midc, (H, W, 3)) * (0.8 + 0.3 * desat), geo)
    geo = np.where(shape_blk[..., None] > 0.5, black[None, None, :], geo)
    # accent: glows, lamp pools, wax (deep + company)
    glowm = (lumi(p.glow) > 0.2).astype(np.float32)
    pool = (blur(glowm, 60, 3) > 0.07).astype(np.float32) * p.geo * (1 - shape_blk)
    if t in ("dark",):
        waxm = (blur(p.mask[..., 1], 3) > 0.5).astype(np.float32) * (1 - shape_blk) * (Ls > 0.1)
        pool = np.maximum(pool * 0.0, waxm)
        geo = np.where(waxm[..., None] > 0.5, accent[None, None, :] * 0.85, geo)
    else:
        poolc = accent * 0.55 + midc * 0.35
        geo = np.where(pool[..., None] > 0.5, poolc[None, None, :] * (0.85 + 0.3 * desat), geo)
    gl = (blur(glowm, 3) > 0.4).astype(np.float32)
    geo = np.where(gl[..., None] > 0.5, accent[None, None, :], geo)
    # sky: flat bands
    e = sky_param(p)
    sg = sun_glow(p, 200)
    if t == "dusk":
        sky = np.where((e < 0.12)[..., None], hexc("#C0703C")[None, None, :], np.where((e < 0.3)[..., None], hexc("#7A4A3C")[None, None, :], hexc("#34262A")[None, None, :]))
        sky = np.where((sg > 0.55)[..., None], accent[None, None, :], sky)
    elif t == "night":
        sky = np.where((e < 0.2)[..., None], hexc("#2A2230")[None, None, :], hexc("#0C0A10")[None, None, :])
    else:
        sky = black[None, None, :] + np.zeros((H, W, 3), dtype=np.float32)
    out = over(np.broadcast_to(sky, (H, W, 3)).astype(np.float32), geo, p.geo)
    # distant silhouettes: fog pushes far geometry to a flat dark shape against the sky
    far = (fa > 0.55).astype(np.float32) * p.geo
    far = (blur(far, 3) > 0.5).astype(np.float32)
    if t in ("dusk", "night"):
        out = over(out, np.broadcast_to(black * 1.0 + 0.0, (H, W, 3)), far)
    # dry-brush edge: rough ink around black shapes
    edge = np.abs(blur(shape_blk, 2) - shape_blk) > 0.2
    rough = (fnoise(51, 4) > 0.3) & edge
    out = np.where(rough[..., None], black[None, None, :], out)
    # tiny cut highlight on the lit rim of black masses
    rim = (shift(shape_blk, 3, 3) < 0.5) & (shape_blk > 0.5) & (fnoise(52, 3) > 0.9)
    out = np.where(rim[..., None], midc[None, None, :] * 1.2, out)
    out = paper(np.array([1, 1, 1], dtype=np.float32), 0.03) * out
    return out * vignette(0.25, 2.5)[..., None]


# ================================================================== E. Company Diorama
def style_e(p):
    t = p.meta["time"]
    fa, fcol = fog_amount(p)
    ex = {"dusk": 1.9, "dark": 3.2, "night": 4.2, "interior": 0.8}[t]
    c = np.clip(tone(p.lit, ex), 0, 1.4)
    Lm = lumi(c)[..., None]
    hsv_s = (p.albedo.max(-1) - p.albedo.min(-1)) / (p.albedo.max(-1) + 1e-4)
    brand = (((hsv_s > 0.42) & (p.albedo.max(-1) > 0.45)) | (p.mask[..., 0] > 0.5)).astype(np.float32)
    brand = blur(brand, 2, 1)
    if t == "interior":
        brand = np.ones((H, W), dtype=np.float32)
    sat_hi = Lm + (c - Lm) * 1.9
    sat_hi = np.clip(sat_hi * 1.18 + 0.03, 0, 1.2)
    grey = Lm + (c - Lm) * 0.12
    if t in ("dusk",):
        grey = grey * np.array([0.88, 0.94, 1.05], dtype=np.float32) + 0.03
    elif t in ("night", "dark"):
        grey = grey * np.array([0.85, 0.95, 1.2], dtype=np.float32) + 0.04
    col = grey * (1 - brand[..., None]) + sat_hi * brand[..., None]
    # light sources & creature: a toy, not a threat
    col = col + p.glow * 0.8
    # pale miniature haze (not orange)
    hz = {"dusk": hexc("#BDB8C4"), "night": hexc("#3C5A8C"), "dark": hexc("#4A5A78"), "interior": hexc("#FFF5E0")}[t]
    col = col * (1 - fa[..., None] * 0.75) + hz[None, None, :] * fa[..., None] * 0.75
    # sky: photographic grey-lilac backdrop
    e = sky_param(p)
    if t == "dusk":
        sky = gradmap(np.clip(e * 1.5, 0, 1), [(0, "#E4D6D0"), (0.4, "#BDB8C8"), (1, "#8C93AE")])
    elif t == "night":
        sky = gradmap(np.clip(e * 1.4, 0, 1), [(0, "#4C6EA0"), (0.5, "#27406E"), (1, "#16264A")])
    else:
        sky = gradmap(np.clip(e, 0, 1), [(0, "#CFC8D8"), (1, "#CFC8D8")])
    img = over(sky, col, p.a)
    # soft plastic bevel highlight on edges
    ed = line_art(p, w=1) * p.geo
    img = img + ed[..., None] * 0.09
    # tilt-shift
    yf = {"arrival": 0.58, "hunt": 0.6, "deep": 0.62, "lastcall": 0.55, "company": 0.62}[p.n]
    d = np.abs(YY / H - yf)
    wgt = np.clip((d - 0.12) / 0.3, 0, 1)
    b1, b2, b3 = blur(img, 4, 2), blur(img, 10, 2), blur(img, 20, 3)
    w1 = np.clip(wgt * 3, 0, 1)[..., None]
    w2 = np.clip(wgt * 3 - 1, 0, 1)[..., None]
    w3 = np.clip(wgt * 3 - 2, 0, 1)[..., None]
    img = img * (1 - w1) + b1 * w1
    img = img * (1 - w2) + b2 * w2
    img = img * (1 - w3) + b3 * w3
    bloom = blur(np.maximum(lumi(img) - 0.8, 0), 18, 2)[..., None]
    img = img + bloom * 0.6
    # contrast / saturation lift, toy-photo look
    L2 = lumi(img)[..., None]
    img = L2 + (img - L2) * 1.12
    img = (img - 0.5) * 1.08 + 0.5
    img = img * vignette(0.28, 2.2)[..., None]
    return np.clip(img, 0, 1)


# ================================================================== F. Survey Scanner
BRACKET = {"arrival": ("CONTRACTOR 07", "VITALS NOMINAL"), "hunt": ("RUSTBACK 412 KG", "HOSTILE  CHARGING"), "lastcall": ("UNKNOWN BIOMASS", "RANGE 12 M  CLOSING")}


def draw_box(img, x0, y0, x1, y1, col, th=3, ln=26):
    x0, y0, x1, y1 = [int(max(0, min(v, lim))) for v, lim in ((x0, W - 1), (y0, H - 1), (x1, W - 1), (y1, H - 1))]
    for (ax, ay, dx, dy) in ((x0, y0, 1, 1), (x1, y0, -1, 1), (x0, y1, 1, -1), (x1, y1, -1, -1)):
        xs = slice(min(ax, ax + dx * ln), max(ax, ax + dx * ln) + 1)
        ys = slice(min(ay, ay + dy * th), max(ay, ay + dy * th) + 1)
        img[ys, xs] = col
        xs2 = slice(min(ax, ax + dx * th), max(ax, ax + dx * th) + 1)
        ys2 = slice(min(ay, ay + dy * ln), max(ay, ay + dy * ln) + 1)
        img[ys2, xs2] = col


def style_f(p):
    t = p.meta["time"]
    nightmode = t in ("dark", "night")
    fa, fcol = fog_amount(p)
    # data-derived textures
    ld = np.log(np.maximum(p.depth, 0.2))
    rings = np.abs(((np.minimum(p.depth, 400) / 5.0) % 1.0) - 0.5) < 0.035
    contour = rings.astype(np.float32) * p.geo
    ed = line_art(p, dthr=0.05, w=1) * p.geo
    scan = 1 - 0.28 * (np.sin(YY * math.pi / 1.5) * 0.5 + 0.5)
    scan = scan * (1 - 0.05 * np.sin(YY / 40.0 + 1.0))
    grid = (((XX % 100) < 1) | ((YY % 100) < 1)).astype(np.float32)
    texts = []
    if nightmode:
        ex = {"dark": 7.0, "night": 9.0}[t]
        L = lumi(tone(p.lit, ex))
        L = np.clip(L, 0, 1) ** 0.75
        L = L * (1 - fa * 0.5)
        base = gradmap(np.clip(L, 0, 1), [(0, "#020A06"), (0.25, "#0A4A26"), (0.6, "#2FD068"), (1, "#C9FFD8")])
        amber = hexc("#FFB000")
        cm = (p.mask[..., 2] > 0.5).astype(np.float32)
        cm = (blur(cm, 2) > 0.4).astype(np.float32)
        glowm = np.clip(lumi(p.glow) * 1.2, 0, 1)
        e = sky_param(p)
        skyc = gradmap(np.clip(e * 1.2, 0, 1), [(0, "#06301A"), (0.3, "#031A0E"), (1, "#010603")])
        img = over(skyc, base, p.a)
        img = img + contour[..., None] * np.array([0.0, 0.5, 0.2], dtype=np.float32) * (0.5 if t == "night" else 0.25)
        img = img + ed[..., None] * np.array([0.1, 0.45, 0.2], dtype=np.float32)
        img = over(img, np.broadcast_to(amber, img.shape) * (0.55 + 0.45 * np.clip(L, 0, 1)[..., None]), cm)
        img = img + glowm[..., None] * amber * 0.9
        bl = blur(np.maximum(lumi(img) - 0.4, 0), 14, 2)
        img = img + bl[..., None] * np.array([0.1, 0.9, 0.35], dtype=np.float32) * 0.8
        # contacts: bracket creature
        ys, xs = np.where(cm > 0.5)
        if len(xs) > 40 and p.n in BRACKET:
            x0, x1, y0, y1 = xs.min() - 20, xs.max() + 20, ys.min() - 20, ys.max() + 20
            draw_box(img, x0, y0, x1, y1, amber, 3, 34)
            texts.append((BRACKET[p.n][0], x0, max(10, y0 - 40), 28, amber))
            texts.append((BRACKET[p.n][1], x0, min(H - 40, y1 + 12), 24, amber))
        col_hud = (0.55, 1.0, 0.7)
        img = img * scan[..., None] + grid[..., None] * np.array([0.0, 0.10, 0.04], dtype=np.float32)
        img = img + (rng.rand(H, W, 1).astype(np.float32) - 0.5) * 0.05 * np.array([0.3, 1.0, 0.4], dtype=np.float32)
    else:
        ex = 1.5 if t == "dusk" else 0.9
        c = tone(p.lit, ex)
        L = lumi(c)
        gm = gradmap(np.clip(L * 1.1, 0, 1), [(0, "#24150E"), (0.3, "#6E3A1E"), (0.6, "#C27A3E"), (1, "#F3E2BC")])
        base = 0.65 * gm + 0.35 * np.clip(c, 0, 1) * np.array([1.0, 0.9, 0.7], dtype=np.float32)
        base = base * (1 - fa[..., None] * 0.5) + hexc("#D8A870")[None, None, :] * fa[..., None] * 0.5
        e = sky_param(p)
        skyc = gradmap(np.clip(e * 1.3, 0, 1), [(0, "#E6B27C"), (0.4, "#B9724A"), (1, "#5A3226")]) if t == "dusk" else np.zeros((H, W, 3), dtype=np.float32) + hexc("#F0E4C8")
        img = over(skyc, base, p.a)
        img = img + p.glow * 0.7 * p.geo[..., None]
        img = img * (1 - ed[..., None] * 0.65)
        img = img + contour[..., None] * hexc("#FFF3D0") * 0.18
        cm = (p.mask[..., 2] > 0.5).astype(np.float32)
        ys, xs = np.where(cm > 0.5)
        if len(xs) > 40 and p.n in BRACKET:
            x0, x1, y0, y1 = xs.min() - 20, xs.max() + 20, ys.min() - 20, ys.max() + 20
            draw_box(img, x0, y0, x1, y1, hexc("#7A1E10"), 3, 34)
            texts.append((BRACKET[p.n][0], x0, max(10, y0 - 34), 24, (0.48, 0.12, 0.06)))
            texts.append((BRACKET[p.n][1], x0, min(H - 30, y1 + 12), 20, (0.48, 0.12, 0.06)))
        col_hud = (0.2, 0.08, 0.04) if t != "interior" else (0.2, 0.08, 0.04)
        img = img * (0.9 + 0.1 * scan[..., None]) + grid[..., None] * hexc("#3A1A10") * 0.12
        img = img + (fnoise(61, 2)[..., None]) * 0.02
    # screen frame + overlays (shared)
    hud = [("SURVEY TABLET  ST-4   TALLOW & SONS", 40, 30, 28, col_hud),
           ("SITE DROSS  /  " + p.meta.get("hud", ""), 40, 66, 24, col_hud),
           ("BRG 214   ALT 03   TEMP -11 C", 40, H - 64, 24, col_hud),
           ("SCAN %s" % ("ACTIVE" if nightmode else "OK"), W - 300, 30, 28, col_hud),
           ("%s" % p.meta["label"], W - 420, H - 64, 24, col_hud)]
    layer = render_text(hud + texts, os.path.join(CACHE, "hud.exr"))
    a = np.clip(layer[..., 3], 0, 1)
    ink = np.clip(layer[..., :3] / np.maximum(layer[..., 3:4], 1e-4), 0, 1)
    ink = srgb_np(ink)
    # hud rendered linear emissive: use as display colour directly
    img = over(img, np.array(col_hud, dtype=np.float32)[None, None, :] * 1.0 + 0 * ink, a * 0.95) if False else img
    for (tx, x, y, s, c) in []:
        pass
    img = img * (1 - a[..., None]) + ink * a[..., None]
    # corner marks and border
    m, ln = 18, 60
    bc = np.array(col_hud, dtype=np.float32)
    for (x0, y0, dx, dy) in ((m, m, 1, 1), (W - m, m, -1, 1), (m, H - m, 1, -1), (W - m, H - m, -1, -1)):
        img[min(y0, y0 + dy * 3):max(y0, y0 + dy * 3) + 1, min(x0, x0 + dx * ln):max(x0, x0 + dx * ln) + 1] = bc
        img[min(y0, y0 + dy * ln):max(y0, y0 + dy * ln) + 1, min(x0, x0 + dx * 3):max(x0, x0 + dx * 3) + 1] = bc
    # centre reticle
    cx, cy = W // 2, H // 2
    img[cy - 1:cy + 2, cx - 24:cx - 8] = bc
    img[cy - 1:cy + 2, cx + 8:cx + 24] = bc
    img[cy - 24:cy - 8, cx - 1:cx + 2] = bc
    img[cy + 8:cy + 24, cx - 1:cx + 2] = bc
    img = img * vignette(0.4, 2.0)[..., None]
    return np.clip(img, 0, 1)


STYLES = dict(a=style_a, b=style_b, c=style_c, d=style_d, e=style_e, f=style_f)


def make(n, s, out_root):
    p = load(n)
    img = STYLES[s](p)
    folder = os.path.join(out_root, FOLDERS[n])
    os.makedirs(folder, exist_ok=True)
    save_png(np.clip(img, 0, 1), os.path.join(folder, NAMES[s] + ".png"))
