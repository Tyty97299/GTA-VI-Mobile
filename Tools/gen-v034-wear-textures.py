#!/usr/bin/env python3
"""v0.3.4 wear / grime / vehicle-FX texture generator (procedural, free tools only: numpy + Pillow).

Writes tileable PBR sets and RGBA decals into Assets/ViceCity/Textures/V034:
  T_RoadWear_BC/N/G.png      4 m x 4 m road patch (aggregate, tar cracks, patch seams, oil, wheel tracks)
  T_PavingWear_BC/N/G.png    2 m x 2 m sidewalk pavers with stains, gum, chipped edges, gutter dirt
  T_Decal_*.png              RGBA decals (puddle, oil, wall base AO, grime streak, gutter dirt)
  T_HeadlightCookie.png      spot-light cookie (grey scale)
  T_HeadlightCone.png        additive fake volumetric beam (RGBA)
  T_SkidMark.png             tileable tyre skid mark ribbon (RGBA)
  T_SmokePuff.png            soft round particle (RGBA)

Map convention (same as Tools/gen-photoreal-textures.py):
  *_BC  albedo (sRGB)
  *_N   tangent-space normal (OpenGL / Unity green up)
  *_G   linear RGBA data: R = metallic, G = ambient occlusion, B = 0, A = smoothness
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "ViceCity", "Textures", "V034")
os.makedirs(OUT, exist_ok=True)


# ----------------------------------------------------------------------------- helpers
def save(arr, name):
    a = np.clip(arr, 0.0, 1.0)
    if a.ndim == 2:
        a = np.stack([a, a, a], -1)
    im = Image.fromarray((a * 255.0 + 0.5).astype(np.uint8))
    p = os.path.join(OUT, name)
    im.save(p, optimize=True)
    return p


def wsave(arr, name):
    """Square wrap-around save (kept generic)."""
    return save(arr, name)


def fbm(n, seed, base=4, octaves=5, persistence=0.5, aspect=None):
    """Tileable fractal value noise in 0..1. aspect=(h, w) allows non-square."""
    r = np.random.default_rng(seed)
    if aspect is None:
        h = w = n
    else:
        h, w = aspect
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    fx = max(2, int(base))
    fy = max(2, int(round(fx * h / float(w))))
    for _ in range(octaves):
        g = r.random((fy, fx)).astype(np.float32)
        tx = np.arange(w, dtype=np.float32) * fx / w
        ty = np.arange(h, dtype=np.float32) * fy / h
        ix0 = np.floor(tx).astype(int) % fx
        iy0 = np.floor(ty).astype(int) % fy
        ix1 = (ix0 + 1) % fx
        iy1 = (iy0 + 1) % fy
        fxr = tx - np.floor(tx)
        fyr = ty - np.floor(ty)
        fxr = (fxr * fxr * fxr * (fxr * (fxr * 6 - 15) + 10))[None, :]
        fyr = (fyr * fyr * fyr * (fyr * (fyr * 6 - 15) + 10))[:, None]
        a = g[iy0][:, ix0] * (1 - fxr) + g[iy0][:, ix1] * fxr
        b = g[iy1][:, ix0] * (1 - fxr) + g[iy1][:, ix1] * fxr
        out += (a * (1 - fyr) + b * fyr) * amp
        tot += amp
        amp *= persistence
        fx *= 2
        fy *= 2
    return out / tot


def box_blur(a, radius):
    """Wrap-around box blur on a 2D array (2 passes)."""
    if radius <= 0:
        return a
    n0, n1 = a.shape
    k = int(max(1, round(radius)))
    out = a.astype(np.float32)
    for _ in range(2):
        for ax, n in ((0, n0), (1, n1)):
            kk = min(k, n - 1)
            pad = np.concatenate([out.take(range(n - kk, n), axis=ax), out, out.take(range(0, kk), axis=ax)], axis=ax)
            c = np.cumsum(pad, axis=ax, dtype=np.float64)
            z = np.zeros_like(c.take(range(1), axis=ax))
            c = np.concatenate([z, c], axis=ax)
            out = ((c.take(range(2 * kk + 1, 2 * kk + 1 + n), axis=ax) - c.take(range(0, n), axis=ax)) / (2 * kk + 1)).astype(np.float32)
    return out


def gblur(a, radius):
    """Wrap-around separable gaussian blur (2D or per channel of 3D)."""
    if radius <= 0:
        return a
    if a.ndim == 3:
        return np.stack([gblur(a[..., c], radius) for c in range(a.shape[2])], -1)
    k = int(max(1, round(radius)))
    xs = np.arange(-k, k + 1, dtype=np.float32)
    w = np.exp(-(xs * xs) / (2 * (k * 0.45 + 0.6) ** 2))
    w /= w.sum()
    out = a.astype(np.float32)
    for ax in (0, 1):
        acc = np.zeros_like(out)
        for i, wi in zip(range(-k, k + 1), w):
            acc += np.roll(out, i, axis=ax) * wi
        out = acc
    return out


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5
    nx = -dx * strength
    ny = dy * strength  # PNG row 0 is +v (top) in Unity
    nz = np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / l, ny / l, nz / l], -1)
    return n * 0.5 + 0.5


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def grid(n):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    return x / n, y / n


def torus_dist(x0, y0, x, y):
    """Wrapped distance on the unit torus."""
    dx = np.abs(x - x0)
    dx = np.minimum(dx, 1 - dx)
    dy = np.abs(y - y0)
    dy = np.minimum(dy, 1 - dy)
    return dx, dy


def draw_polyline(mask, pts, width=1.2, n=1024):
    """Draw an anti-aliased-ish wrapped polyline (list of (u, v) in 0..1) into mask (float array)."""
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float32)
    ys = ys / n
    xs = xs / n
    for (u0, v0), (u1, v1) in zip(pts[:-1], pts[1:]):
        du = u1 - u0
        dv = v1 - v0
        if abs(du) > 0.5:
            du -= np.sign(du)
        if abs(dv) > 0.5:
            dv -= np.sign(dv)
        seg = np.sqrt(du * du + dv * dv) + 1e-9
        px = xs - u0
        py = ys - v0
        px = px - np.round(px)
        # shift the wrapped offset to the shortest path to the segment
        px = np.where(px > 0.5, px - 1.0, px)
        px = np.where(px < -0.5, px + 1.0, px)
        py = py - np.round(py)
        py = np.where(py > 0.5, py - 1.0, py)
        py = np.where(py < -0.5, py + 1.0, py)
        t = np.clip((px * du + py * dv) / (seg * seg), 0, 1)
        cx = px - du * t
        cy = py - dv * t
        d = np.sqrt(cx * cx + cy * cy) * n
        mask = np.maximum(mask, np.clip(1 - (d - width) / 1.6, 0, 1))
    return mask


def random_walk(rng, start, steps, step_len, wander):
    pts = [start]
    ang = rng.uniform(0, 2 * np.pi)
    u, v = start
    for _ in range(steps):
        ang += rng.normal(0, wander)
        step = step_len * rng.uniform(0.6, 1.4)
        u = (u + np.cos(ang) * step) % 1.0
        v = (v + np.sin(ang) * step) % 1.0
        pts.append((u, v))
    return pts


# ----------------------------------------------------------------------------- road wear
def build_road():
    n = 1024
    rng = np.random.default_rng(3401)
    x, y = grid(n)

    # base grain and aggregate
    grain = rng.random((n, n)).astype(np.float32)
    grain_soft = gblur(grain, 1.0)
    macro = fbm(n, 11, base=4, octaves=4)
    mid = fbm(n, 12, base=16, octaves=3)
    stones = fbm(n, 13, base=96, octaves=2)
    stone_mask = smoothstep(0.58, 0.70, stones) * (0.6 + 0.4 * fbm(n, 14, base=48, octaves=1))
    stone_tone = fbm(n, 15, base=64, octaves=1)

    # tar patch seams (rectangles, wrapped in tone but keep x/y inside so no wrap artefacts)
    patch = np.zeros((n, n), np.float32)
    patch_edge = np.zeros((n, n), np.float32)
    patch_defs = [  # x0, y0, x1, y1 (pixels from top-left)
        (80, 120, 520, 470),
        (560, 420, 980, 900),
        (140, 700, 470, 1010),
    ]
    for (x0, y0, x1, y1) in patch_defs:
        cx0, cx1 = x0, x1
        cy0, cy1 = y0, y1
        inner = (np.arange(n)[None, :] >= cx0) & (np.arange(n)[None, :] < cx1) & (np.arange(n)[:, None] >= cy0) & (np.arange(n)[:, None] < cy1)
        # ragged edges by noise
        inner = inner & (gblur(fbm(n, 16, base=64, octaves=2), 2) > 0.30)
        patch = np.maximum(patch, inner.astype(np.float32))
    patch_soft = gblur(patch, 3.0)
    patch_edge = np.clip(gblur(patch, 6.0) - gblur(patch, 1.2), 0, 1) * 2.2
    patch_edge = np.clip(patch_edge, 0, 1)

    # cracks + tar seals
    crack = np.zeros((n, n), np.float32)
    seal = np.zeros((n, n), np.float32)
    crack_defs = [(rng.uniform(0, 1), rng.uniform(0, 1), int(rng.integers(8, 16)), 0.030, 0.45) for _ in range(8)]
    for (su, sv, steps, sl, wander) in crack_defs:
        pts = random_walk(rng, (su, sv), steps, sl, wander)
        crack = draw_polyline(crack, pts, width=0.9, n=n)
        seal = draw_polyline(seal, pts, width=2.6, n=n)
        # a branch
        if rng.random() < 0.6:
            k = int(rng.integers(1, len(pts) - 2))
            bp = random_walk(rng, pts[k], max(3, steps // 3), sl * 0.9, wander * 1.3)
            crack = draw_polyline(crack, bp, width=0.8, n=n)
            seal = draw_polyline(seal, bp, width=2.0, n=n)
    # tar seal soft halo
    seal_h = np.clip(seal * 0.95 + gblur(seal, 3.0) * 0.55, 0, 1)
    crack_h = np.clip(crack + gblur(crack, 1.2) * 0.5, 0, 1)

    # oil stains: a few soft dark blobs with irregular outline
    oil = np.zeros((n, n), np.float32)
    for _ in range(5):
        ou, ov = rng.uniform(0.08, 0.92), rng.uniform(0.08, 0.92)
        r = rng.uniform(0.04, 0.10)
        dx, dy = torus_dist(ou, ov, x, y)
        d = np.sqrt((dx * 1.0) ** 2 + (dy * 1.3) ** 2)
        nz = fbm(n, int(rng.integers(20, 400)), base=12, octaves=3) - 0.5
        blob = np.clip(1 - (d + nz * r * 0.9) / r, 0, 1)
        oil = np.maximum(oil, smoothstep(0.0, 0.55, blob))
    oil = np.clip(gblur(oil, 2.0), 0, 1)

    # wheel tracks: two vertical bands
    track = np.exp(-((x - 0.26) / 0.085) ** 2) + np.exp(-((x - 0.74) / 0.085) ** 2)
    track = np.clip(track * (0.55 + 0.45 * fbm(n, 33, base=6, octaves=2)), 0, 1)

    # bleach / wear variation
    wear = smoothstep(0.45, 0.75, fbm(n, 44, base=3, octaves=3))

    # ---- albedo (sRGB values)
    base = 0.40 + 0.045 * (macro - 0.5) + 0.03 * (mid - 0.5)
    # aggregate speckle
    speck = 0.10 * (grain_soft - 0.5) + 0.16 * (stones - 0.5)
    col = base + speck
    # stones lighter with tone variance
    stone_col = 0.50 + 0.22 * (stone_tone - 0.5)
    col = col * (1 - stone_mask * 0.55) + stone_col * stone_mask * 0.55
    # patch: darker, fresher binder
    col = col * (1 - patch_soft * 0.16)
    # tar seal lines darker and glossy
    col = col * (1 - seal_h * 0.42)
    # cracks very dark
    col = col * (1 - crack_h * 0.75)
    # oil stains dark
    col = col * (1 - oil * 0.34)
    # wheel tracks: darker with polished stones
    col = col * (1 - track * 0.14)
    # wear/bleach: slight warm lightening
    col = col + wear * 0.035
    bc = np.stack([col * 0.99, col * 0.985, col * 0.96], -1)

    # ---- height
    height = (0.45
              + 0.10 * (grain_soft - 0.5)
              + 0.22 * stone_mask
              + 0.10 * (mid - 0.5)
              + patch_soft * 0.06
              - seal_h * 0.35
              - crack_h * 0.55
              - oil * 0.04
              + wear * 0.03)
    height = gblur(height, 0.7)
    nmap = normal_from_height(height, 3.2)

    # ---- G map: R metallic=0, G AO, B detail=0, A smoothness
    ao = np.clip(1.0 - 0.55 * crack_h - 0.28 * seal_h - 0.08 * patch_edge - 0.04 * (1 - stones), 0, 1)
    smooth = 0.17 + 0.08 * (fbm(n, 55, base=5, octaves=3) - 0.5)
    smooth = smooth + 0.38 * oil + 0.24 * track * (0.5 + 0.5 * smoothstep(0.4, 0.7, stones)) + 0.22 * seal_h + 0.05 * patch_soft - 0.06 * wear
    smooth = smooth - 0.06 * stone_mask
    smooth = np.clip(smooth, 0.05, 0.72)
    g = np.stack([np.zeros((n, n), np.float32), np.clip(ao, 0, 1), np.zeros((n, n), np.float32), smooth], -1)

    save(bc, "T_RoadWear_BC.png")
    save(nmap, "T_RoadWear_N.png")
    save(g, "T_RoadWear_G.png")


# ----------------------------------------------------------------------------- paving wear
def build_paving():
    n = 1024
    rng = np.random.default_rng(3402)
    x, y = grid(n)
    macro = fbm(n, 61, base=4, octaves=4)
    grain = gblur(rng.random((n, n)).astype(np.float32), 0.8)
    fine = fbm(n, 62, base=64, octaves=2)

    # 4 x 4 pavers with a running-bond offset on odd rows (tileable: 4 divisions)
    rows, cols = 4, 4
    row_f = y * rows
    row_i = np.floor(row_f).astype(int) % rows
    offs = np.where(row_i % 2 == 1, 0.5, 0.0)
    col_f = x * cols + offs
    col_i = np.floor(col_f).astype(int) % cols
    fu = (col_f - np.floor(col_f))
    fv = (row_f - np.floor(row_f))

    joint_u = np.minimum(fu, 1 - fu)
    joint_v = np.minimum(fv, 1 - fv)
    joint = np.clip(1 - np.minimum(joint_u, joint_v * (rows / cols)) * 22.0, 0, 1)
    joint = np.clip(joint + 0.35 * np.clip(1 - np.minimum(joint_u, joint_v) * 60.0, 0, 1) * (fine > 0.45), 0, 1)
    joint = gblur(joint.astype(np.float32), 1.2)

    # per-paver tone
    paver_tone_lut = rng.uniform(-1, 1, (rows, cols)).astype(np.float32)
    tone = paver_tone_lut[row_i, col_i]

    # chipped edges near joints
    chip_n = fbm(n, 63, base=32, octaves=3)
    chip = smoothstep(0.30, 0.0, np.minimum(joint_u, joint_v)) * smoothstep(0.52, 0.70, chip_n)

    # gum spots
    gum = np.zeros((n, n), np.float32)
    for _ in range(26):
        gu, gv = rng.uniform(0, 1), rng.uniform(0, 1)
        r = rng.uniform(0.004, 0.010)
        dx, dy = torus_dist(gu, gv, x, y)
        d = np.sqrt(dx * dx + dy * dy)
        gum = np.maximum(gum, np.clip(1 - d / r, 0, 1) ** 0.7)
    gum = gblur(gum, 1.5)

    # stains
    stain = np.zeros((n, n), np.float32)
    for _ in range(4):
        su, sv = rng.uniform(0.1, 0.9), rng.uniform(0.1, 0.9)
        r = rng.uniform(0.08, 0.18)
        dx, dy = torus_dist(su, sv, x, y)
        d = np.sqrt(dx * dx + dy * dy)
        nz = fbm(n, int(rng.integers(70, 500)), base=10, octaves=3) - 0.5
        stain = np.maximum(stain, smoothstep(0.0, 0.6, np.clip(1 - (d + nz * r) / r, 0, 1)))
    stain = gblur(stain, 3.0)

    # gutter dirt near one corner (top-left of the image, wrapped soft)
    cx, cy = 0.0, 0.0
    dx = np.minimum(x, 1 - x)
    dy = np.minimum(y, 1 - y)
    gutter = np.clip(1 - np.sqrt((dx / 0.45) ** 2 + (dy / 0.45) ** 2), 0, 1) ** 1.4
    gutter = np.clip(gutter * (0.65 + 0.5 * fbm(n, 66, base=12, octaves=3)), 0, 1)

    # ---- albedo
    base = 0.60 + 0.05 * tone + 0.04 * (macro - 0.5) + 0.035 * (grain - 0.5) + 0.03 * (fine - 0.5)
    col = base[..., None] * np.array([1.0, 0.985, 0.95], np.float32)
    col = col * (1 - joint * 0.62)[..., None]
    col = col * (1 - chip * 0.18)[..., None]
    col = col * (1 - gum * 0.55)[..., None]
    col = col * (1 - stain * 0.22)[..., None]
    col = col * (1 - gutter * 0.38)[..., None] + gutter[..., None] * np.array([0.10, 0.085, 0.06], np.float32) * 0.22
    bc = np.clip(col, 0, 1)

    # ---- height
    height = np.ones((n, n), np.float32) * 0.55
    height += 0.03 * (grain - 0.5) + 0.02 * tone
    height -= joint * 0.42
    height -= chip * 0.12
    height -= gum * 0.03
    height = gblur(height, 0.7)
    nmap = normal_from_height(height, 3.0)

    # ---- G
    ao = np.clip(1.0 - 0.55 * joint - 0.15 * chip - 0.06 * gutter, 0, 1)
    smooth = 0.13 + 0.06 * (fbm(n, 67, base=6, octaves=3) - 0.5)
    smooth = smooth + 0.22 * stain + 0.28 * gutter + 0.18 * gblur(gum, 1.0) - 0.30 * joint * 0.5
    smooth = np.clip(smooth, 0.04, 0.6)
    g = np.stack([np.zeros((n, n), np.float32), ao, np.zeros((n, n), np.float32), smooth], -1)

    save(bc, "T_PavingWear_BC.png")
    save(nmap, "T_PavingWear_N.png")
    save(g, "T_PavingWear_G.png")


# ----------------------------------------------------------------------------- decals
def build_puddle():
    n = 512
    x, y = grid(n)
    rng = np.random.default_rng(3410)
    field = np.zeros((n, n), np.float32)
    for _ in range(5):
        su, sv = rng.uniform(0.28, 0.72), rng.uniform(0.28, 0.72)
        r = rng.uniform(0.16, 0.26)
        dx = (x - su)
        dy = (y - sv)
        d = np.sqrt(dx * dx + dy * dy)
        field = np.maximum(field, 1 - d / r)
    nz = fbm(n, 3411, base=8, octaves=4) - 0.5
    m = smoothstep(0.02, 0.30, field + nz * 0.55)
    # keep fully clear of the border so the quad edge is invisible
    edge = smoothstep(0.0, 0.07, np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)))
    m = m * edge
    alpha = np.clip(m ** 1.25 * 0.78, 0, 1)
    # colour: dark bluish water with lighter sky highlight blobs
    hl = smoothstep(0.55, 0.85, fbm(n, 3412, base=10, octaves=3)) * m
    rgb = np.stack([0.26 + 0.28 * hl, 0.32 + 0.30 * hl, 0.38 + 0.30 * hl], -1)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_Decal_Puddle.png")


def build_oil():
    n = 512
    x, y = grid(n)
    rng = np.random.default_rng(3420)
    field = np.zeros((n, n), np.float32)
    for _ in range(9):
        su, sv = rng.uniform(0.22, 0.78), rng.uniform(0.22, 0.78)
        r = rng.uniform(0.06, 0.20)
        dx = x - su
        dy = y - sv
        d = np.sqrt(dx * dx + dy * dy)
        field = np.maximum(field, 1 - d / r)
    nz = fbm(n, 3421, base=10, octaves=4) - 0.5
    m = smoothstep(0.02, 0.42, field + nz * 0.6)
    edge = smoothstep(0.0, 0.06, np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)))
    m = m * edge
    alpha = np.clip(m * (0.42 + 0.16 * (fbm(n, 3422, base=20, octaves=2) - 0.5)) * 1.15, 0, 0.55)
    tone = 0.045 + 0.03 * fbm(n, 3423, base=8, octaves=2)
    rgb = np.stack([tone * 1.08, tone, tone * 0.9], -1)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_Decal_Oil.png")


def build_wall_ao():
    h, w = 512, 512
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    v = 1.0 - (y + 0.5) / h   # 0 at bottom row, 1 at top row (Unity v)
    u = (x + 0.5) / w
    nz_x = fbm(w, 3430, base=8, octaves=4)[0][None, :]          # tileable in x
    nz_col = fbm(w, 3431, base=24, octaves=3)[0][None, :]
    nz_2d = fbm(max(h, w), 3432, base=10, octaves=4)[:h, :w]
    # base gradient: dark at the bottom, gone by v ~ 0.5
    base = np.clip(1 - v / 0.50, 0, 1) ** 1.6
    # streaks: columns of grime reaching higher where the column noise is strong
    reach = 0.30 + 0.45 * nz_col + 0.20 * (nz_x - 0.5)
    streak = np.clip(1 - v / np.maximum(reach, 0.05), 0, 1) ** 1.5 * (0.35 + 0.65 * nz_col)
    # rough contact edge
    edge_n = 0.06 * (nz_2d - 0.5)
    base = np.clip(smoothstep(0.0, 0.08, base + edge_n), 0, 1)
    alpha = np.clip(np.maximum(base, streak * 0.7) * (0.72 + 0.28 * nz_2d), 0, 1)
    alpha = np.clip(gblur(alpha, 1.0), 0, 1)
    # colour: soot / dirt brown-grey, darker at bottom
    shade = 0.085 + 0.05 * (1 - base) + 0.03 * (nz_2d - 0.5)
    rgb = np.stack([shade * 1.12, shade * 1.0, shade * 0.84], -1)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_Decal_WallAO.png")


def build_grime_streak():
    h, w = 512, 256
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    t = (y + 0.5) / h   # 0 at top row, 1 at bottom row
    rng = np.random.default_rng(3440)
    cols = np.zeros(w, np.float32)
    lengths = np.zeros(w, np.float32)
    for i in range(w):
        cols[i] = rng.uniform(0, 1)
    # smooth columns a little in a wrapped way
    k = np.array([0.25, 0.5, 0.25], np.float32)
    cols_s = np.convolve(np.concatenate([cols[-1:], cols, cols[:1]]), k, mode="valid")
    lengths = 0.25 + 0.75 * (cols_s ** 1.8)
    col_strength = smoothstep(0.42, 0.80, cols_s)
    streak = np.clip(1 - t / lengths[None, :], 0, 1) ** 1.4 * col_strength[None, :]
    # broken drops along the streak
    drops = 0.65 + 0.35 * fbm(w * 4, 3441, base=64, octaves=2)
    drops = np.array(Image.fromarray((np.clip(drops, 0, 1) * 255).astype(np.uint8)).resize((w, h))).astype(np.float32) / 255.0
    # top edge slightly soft
    top = np.clip(t / 0.03, 0, 1)
    alpha = np.clip(streak * drops * top * 0.85, 0, 1)
    low = fbm(256, 3442, base=12, octaves=3)
    n2 = np.array(Image.fromarray((low * 255).astype(np.uint8)).resize((w, h))).astype(np.float32) / 255.0
    shade = 0.09 + 0.05 * (n2 - 0.5)
    rgb = np.stack([shade * 1.15, shade * 1.0, shade * 0.8], -1)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_Decal_GrimeStreak.png")


def build_gutter():
    h, w = 128, 512
    v = (1.0 - (np.arange(h, dtype=np.float32) + 0.5) / h)[:, None]   # 0 bottom row, 1 top row, shape (h,1)
    nx = fbm(w, 3450, base=6, octaves=4)[0]
    nx2 = fbm(w, 3451, base=24, octaves=3)[0]
    # strength strongest near bottom, fading up, varying along the strip
    band = np.exp(-((v - 0.22) / 0.26) ** 2)                         # (h,1)
    top_fade = np.clip(v / 0.06, 0, 1) * np.clip((1 - v) / 0.04, 0, 1)  # (h,1)
    along = (0.55 + 0.45 * nx)[None, :]                              # (1,w)
    alpha = np.clip(band * along * top_fade * (0.8 + 0.2 * nx2[None, :]), 0, 1) * 0.72
    # wrapped blur in x and y
    alpha = box_blur(alpha, 2)
    alpha = np.clip(alpha * (0.85 + 0.3 * (nx2[None, :] - 0.5)), 0, 0.85)
    # specks (damp grit)
    rng = np.random.default_rng(3452)
    specks = (rng.random((h, w)) > 0.988).astype(np.float32)
    specks = box_blur(specks, 1) * 3.0
    alpha = np.clip(alpha + np.clip(specks, 0, 1) * band * 0.5, 0, 0.9)
    shade = 0.07 + 0.04 * nx[None, :]
    rgb = np.stack([shade * 1.1, shade, shade * 0.85], -1) * np.ones((h, 1, 1), np.float32)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_Decal_Gutter.png")


# ----------------------------------------------------------------------------- headlight / FX
def build_headlight_cookie():
    n = 256
    x, y = grid(n)
    u = x
    v = 1.0 - y  # 0 bottom, 1 top (Unity v)

    def lobe(uc, uc2, width, v0, v1):
        du = (u - uc)
        g = np.exp(-(du / width) ** 2)
        # low beam shape: bright in the lower-middle, sharp-ish cut at the top, soft bottom
        lo = smoothstep(v0 - 0.22, v0 + 0.06, v)
        hi = 1 - smoothstep(v1 - 0.10, v1 + 0.02, v)
        return g * lo * hi

    # left lobe dips slightly lower than the right (asymmetric low beam), like real ECE beams
    a = lobe(0.30, 0.70, 0.105, 0.30, 0.60)
    b = lobe(0.70, 0.30, 0.105, 0.30, 0.66)
    # horizontal cut line band
    cut = np.exp(-((v - (0.56 + 0.06 * smoothstep(0.5, 0.75, u) - 0.04 * smoothstep(0.5, 0.25, u))) / 0.035) ** 2)
    cut = cut * (np.exp(-((u - 0.30) / 0.14) ** 2) + np.exp(-((u - 0.70) / 0.14) ** 2))
    # warm hot spots near the lamp side
    hot = (np.exp(-((u - 0.30) / 0.045) ** 2) + np.exp(-((u - 0.70) / 0.045) ** 2)) * np.exp(-((v - 0.36) / 0.10) ** 2)
    val = np.clip(a + b + 0.35 * cut + 0.55 * hot, 0, 1)
    val = gblur(val, 1.2 - 1.0)  # radius 0 -> keep as is (gblur needs >=1)
    val = val / val.max()
    val = smoothstep(0.02, 1.0, val)
    rgb = np.stack([val, val, val], -1)
    save(rgb, "T_HeadlightCookie.png")


def build_headlight_cone():
    h, w = 256, 128
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    u = (x + 0.5) / w
    t = (y + 0.5) / h      # 0 at lamp end (top row), 1 at far end (bottom row)
    # NOTE: the quad UV is flipped in the material so v=1 is the lamp; here t=0 (top row) = lamp end.
    width = 0.10 + 0.34 * t
    core = np.exp(-((u - 0.5) / width) ** 2)
    falloff = np.clip(1 - t, 0, 1) ** 1.8
    fade_in = np.clip(t / 0.03, 0, 1)
    alpha = np.clip(core * falloff * fade_in, 0, 1)
    # hot core streak
    alpha = np.clip(alpha + np.exp(-((u - 0.5) / (width * 0.35)) ** 2) * falloff ** 2.5 * 0.5, 0, 1)
    alpha = gblur(alpha, 2.0)
    rgb = np.ones((h, w, 3), np.float32)
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_HeadlightCone.png")


def build_skid():
    w, h = 64, 256
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    u = (x + 0.5) / w
    v = (y + 0.5) / h
    # two grooves across u, with tread dashes along v (tileable: integer periods in v)
    def groove(uc, sigma):
        return np.exp(-((u - uc) / sigma) ** 2)
    g = 0.62 * groove(0.27, 0.085) + 0.62 * groove(0.73, 0.085) + 0.16 * groove(0.50, 0.16)
    # ragged edge noise (tileable along v via integer-frequency sines with random phases)
    rng = np.random.default_rng(3460)
    rag = np.zeros((h, w), np.float32)
    for k in (1, 2, 3, 5, 7):
        rag += np.sin(2 * np.pi * (k * v + rng.uniform(0, 1)) + u * rng.uniform(-1, 1)) / k
    tread = 0.80 + 0.20 * np.sign(np.sin(2 * np.pi * v * 16 + 0.9 * np.sin(2 * np.pi * v * 8)))
    tread = 0.88 + 0.12 * tread
    alpha = g * tread * (0.86 + 0.14 * np.clip(rag * 0.3 + 0.5, 0, 1))
    # smooth edges in u, soft fade at the very left/right borders
    side = np.clip(np.minimum(u, 1 - u) / 0.04, 0, 1)
    alpha = np.clip(alpha * side, 0, 1) * 0.82
    rgb = np.zeros((h, w, 3), np.float32) + 0.025
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_SkidMark.png")


def build_smoke():
    n = 64
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    dx = (x + 0.5) / n - 0.5
    dy = (y + 0.5) / n - 0.5
    d = np.sqrt(dx * dx + dy * dy) * 2.0
    nz = fbm(n, 3470, base=6, octaves=3)
    alpha = np.clip(1 - d * (0.92 + 0.28 * (nz - 0.5)), 0, 1) ** 1.6
    alpha = np.clip(alpha * (0.75 + 0.35 * nz), 0, 1) * 0.62
    rgb = np.ones((n, n, 3), np.float32) * 0.92
    save(np.concatenate([rgb, alpha[..., None]], -1), "T_SmokePuff.png")


def main():
    build_road()
    build_paving()
    build_puddle()
    build_oil()
    build_wall_ao()
    build_grime_streak()
    build_gutter()
    build_headlight_cookie()
    build_headlight_cone()
    build_skid()
    build_smoke()
    total = 0
    for f in sorted(os.listdir(OUT)):
        if not f.lower().endswith(".png"):
            continue
        p = os.path.join(OUT, f)
        with Image.open(p) as im:
            im.verify()
        with Image.open(p) as im:
            size = os.path.getsize(p)
            total += size
            print(f"{f:28s} {im.size[0]}x{im.size[1]} {im.mode} {size} bytes")
    print(f"TOTAL {total} bytes in {OUT}")


if __name__ == "__main__":
    main()
