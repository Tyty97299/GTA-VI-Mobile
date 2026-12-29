#!/usr/bin/env python3
"""v0.3.3 extra PBR sets (free tools only: numpy + Pillow).

Writes into Assets/ViceCity/Textures/Photo:
  T_Stucco_*    neutral light stucco albedo + normal + gloss (tinted by _BaseColor)
  T_CarPaint_*  near-white car paint albedo + orange-peel normal + gloss (metallic 0.38, smooth 0.88)
  T_Rubber_*    dark tire rubber albedo + normal + gloss (smooth 0.30)
  T_Trim_*      dark plastic trim albedo + normal + gloss (smooth 0.42)
  *_BC sRGB albedo, *_N normal (OpenGL / Unity green up), *_G R=metallic, A=smoothness (linear).
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "ViceCity", "Textures", "Photo")
os.makedirs(OUT, exist_ok=True)


def fbm(n, seed, base=4, octaves=5, persistence=0.5):
    r = np.random.default_rng(seed)
    out = np.zeros((n, n), np.float32)
    amp, tot = 1.0, 0.0
    f = max(2, int(base))
    for _ in range(octaves):
        g = r.random((f, f)).astype(np.float32)
        t = np.arange(n, dtype=np.float32) * f / n
        i0 = np.floor(t).astype(int) % f
        i1 = (i0 + 1) % f
        fr = (t - np.floor(t))[:, None]
        fr = fr * fr * fr * (fr * (fr * 6 - 15) + 10)
        a = g[i0][:, i0] * (1 - fr) + g[i0][:, i1] * fr
        b = g[i1][:, i0] * (1 - fr) + g[i1][:, i1] * fr
        v = a * (1 - fr.T) + b * fr.T
        out += v * amp
        tot += amp
        amp *= persistence
        f *= 2
    return out / tot


def save(arr, name):
    a = np.clip(arr, 0.0, 1.0)
    if a.ndim == 2:
        a = np.stack([a, a, a], -1)
    Image.fromarray((a * 255.0 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name), optimize=True)


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5


def gloss(metal, smooth):
    g = np.zeros(metal.shape + (4,), np.float32)
    g[..., 0] = np.clip(metal, 0, 1)
    g[..., 1] = np.clip(smooth, 0, 1)
    g[..., 3] = np.clip(smooth, 0, 1)
    return g


def stucco(n=1024):
    fine = fbm(n, 301, base=200, octaves=2, persistence=0.6)
    mid = fbm(n, 302, base=16, octaves=4)
    low = fbm(n, 303, base=5, octaves=4)
    # trowel swirls
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    swirl = 0.5 + 0.5 * np.sin((xx + yy * 0.6) * 0.045 + fbm(n, 304, base=6, octaves=3) * 6.0)
    v = 0.92 + 0.10 * (mid - 0.5) + 0.10 * (fine - 0.5) + 0.08 * (low - 0.5) + 0.035 * (swirl - 0.5)
    col = np.stack([v * 0.995, v * 0.985, v * 0.965], -1)
    # faint rain streaks
    streak = fbm(n, 305, base=36, octaves=2) - 0.5
    col *= (1.0 - 0.06 * np.clip(streak, 0, 1) * 2.0)[..., None]
    h = 0.45 * (fine - 0.5) + 0.35 * (mid - 0.5) + 0.25 * (swirl - 0.5)
    smooth = np.clip(0.17 + 0.08 * (mid - 0.5) + 0.04 * (low - 0.5), 0.05, 0.6)
    save(col, "T_Stucco_BC.png")
    save(normal_from_height(h, 3.2), "T_Stucco_N.png")
    save(gloss(np.zeros((n, n), np.float32), smooth), "T_Stucco_G.png")


def car_paint(n=512):
    r = np.random.default_rng(401)
    flake = r.random((n, n)).astype(np.float32)
    flake = (flake > 0.86).astype(np.float32)
    mid = fbm(n, 402, base=8, octaves=4)
    low = fbm(n, 403, base=4, octaves=3)
    v = 0.955 + 0.03 * (mid - 0.5) + 0.02 * (low - 0.5) + 0.035 * (flake - 0.14)
    col = np.stack([v, v, v * 1.004], -1)
    # orange peel: very low strength
    h = 0.6 * (mid - 0.5) + 0.25 * (low - 0.5)
    smooth = np.clip(0.88 + 0.04 * (mid - 0.5), 0.7, 0.96)
    metal = np.clip(0.38 + 0.06 * (flake - 0.14), 0, 1)
    save(col, "T_CarPaint_BC.png")
    save(normal_from_height(h, 1.1), "T_CarPaint_N.png")
    save(gloss(metal, smooth), "T_CarPaint_G.png")


def rubber(n=512):
    grain = fbm(n, 501, base=180, octaves=2, persistence=0.6)
    mid = fbm(n, 502, base=12, octaves=4)
    low = fbm(n, 503, base=5, octaves=3)
    v = 0.165 + 0.05 * (grain - 0.5) + 0.035 * (mid - 0.5) + 0.025 * (low - 0.5)
    col = np.stack([v, v, v * 1.03], -1)
    h = 0.6 * (grain - 0.5) + 0.4 * (mid - 0.5)
    smooth = np.clip(0.30 + 0.12 * (mid - 0.5) + 0.08 * (low - 0.5), 0.08, 0.6)
    save(col, "T_Rubber_BC.png")
    save(normal_from_height(h, 3.5), "T_Rubber_N.png")
    save(gloss(np.zeros((n, n), np.float32), smooth), "T_Rubber_G.png")


def trim(n=512):
    fine = fbm(n, 601, base=160, octaves=2, persistence=0.6)
    mid = fbm(n, 602, base=10, octaves=4)
    v = 0.095 + 0.024 * (mid - 0.5) + 0.014 * (fine - 0.5)
    col = np.stack([v, v, v * 1.02], -1)
    h = 0.6 * (mid - 0.5) + 0.25 * (fine - 0.5)
    smooth = np.clip(0.42 + 0.10 * (mid - 0.5), 0.15, 0.7)
    metal = np.full((n, n), 0.10, np.float32)
    save(col, "T_Trim_BC.png")
    save(normal_from_height(h, 1.4), "T_Trim_N.png")
    save(gloss(metal, smooth), "T_Trim_G.png")


if __name__ == "__main__":
    stucco()
    car_paint()
    rubber()
    trim()
    print("extra textures written to", OUT)
