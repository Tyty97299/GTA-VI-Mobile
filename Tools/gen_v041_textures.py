"""Generates the v0.4.1 procedural textures (ridge rock / scrub / sand, cloth normal).
Run: python Tools/gen_v041_textures.py  (from the Unity project root)"""
import os
import numpy as np
from PIL import Image

# The game loads the ridge textures from Assets/ViceCity/Textures/V041 and the cloth normal from
# Assets/ViceCity/Resources/Characters (these were previously written to a folder nothing loaded).
ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "ViceCity")
OUT = os.path.join(ASSETS, "Textures", "V041")
CHAR_OUT = os.path.join(ASSETS, "Resources", "Characters")
os.makedirs(OUT, exist_ok=True)
os.makedirs(CHAR_OUT, exist_ok=True)


def tile_noise(size, cells, seed):
    """Periodic value noise in 0..1, size x size, cells x cells lattice."""
    rng = np.random.default_rng(seed)
    g = rng.random((cells, cells))
    ys = np.arange(size) * cells / size
    xs = np.arange(size) * cells / size
    x0 = np.floor(xs).astype(int) % cells
    y0 = np.floor(ys).astype(int) % cells
    x1 = (x0 + 1) % cells
    y1 = (y0 + 1) % cells
    fx = xs - np.floor(xs)
    fy = ys - np.floor(ys)
    fx = fx * fx * (3 - 2 * fx)
    fy = fy * fy * (3 - 2 * fy)
    a = g[np.ix_(y0, x0)]
    b = g[np.ix_(y0, x1)]
    c = g[np.ix_(y1, x0)]
    d = g[np.ix_(y1, x1)]
    top = a * (1 - fx) + b * fx
    bot = c * (1 - fx) + d * fx
    return top * (1 - fy[:, None]) + bot * fy[:, None]


def fbm(size, base_cells, octaves, seed, gain=0.5):
    out = np.zeros((size, size))
    amp, tot = 1.0, 0.0
    cells = base_cells
    for o in range(octaves):
        out += tile_noise(size, cells, seed + o * 17) * amp
        tot += amp
        amp *= gain
        cells *= 2
    return out / tot


def save(name, arr, folder=None):
    arr = np.clip(arr, 0.0, 1.0)
    img = Image.fromarray((arr * 255).astype(np.uint8), "RGB")
    img.save(os.path.join(folder or OUT, name))
    print("wrote", name, img.size)


def make_rock():
    n = 512
    y = np.arange(n)[:, None] / n
    strata = 0.5 + 0.5 * np.sin(y * np.pi * 2 * 9 + fbm(n, 4, 3, 11) * 6.0 + tile_noise(n, 8, 5) * 2.0)
    grain = fbm(n, 12, 5, 21)
    big = fbm(n, 3, 4, 31)
    crack = np.clip((tile_noise(n, 14, 41) - 0.55) * 5.0, 0, 1)
    h = 0.50 * strata + 0.35 * grain + 0.25 * big - 0.22 * crack
    base = np.stack([0.47 + 0.20 * h, 0.44 + 0.19 * h, 0.40 + 0.17 * h], -1)
    # sun-bleached tops and darker wet crevices
    dark = (h < 0.32).astype(float)[..., None] * 0.22
    warm = (big > 0.58).astype(float)[..., None]
    base = base - dark + warm * np.array([0.06, 0.03, -0.01])
    save("T_RidgeRock.png", base)


def make_scrub():
    n = 512
    clump = fbm(n, 16, 5, 51)
    big = fbm(n, 4, 4, 61)
    dry = fbm(n, 6, 4, 71)
    h = 0.55 * clump + 0.45 * big
    green = np.stack([0.16 + 0.13 * h, 0.27 + 0.21 * h, 0.10 + 0.07 * h], -1)
    dryc = np.stack([0.42 + 0.16 * clump, 0.39 + 0.15 * clump, 0.24 + 0.09 * clump], -1)
    w = np.clip((dry - 0.54) * 3.2, 0, 0.55)[..., None]
    col = green * (1 - w) + dryc * w
    speck = (tile_noise(n, 64, 81) > 0.72).astype(float)[..., None] * 0.06
    col = col + speck
    # dark chaparral clumps
    col *= (0.78 + 0.34 * clump[..., None])
    save("T_RidgeScrub.png", col)


def make_sand():
    n = 256
    grain = fbm(n, 10, 4, 91)
    streak = fbm(n, 5, 3, 101)
    v = 0.68 + 0.14 * (grain - 0.5) + 0.10 * (streak - 0.5)
    col = np.stack([v * 1.03, v * 0.95, v * 0.80], -1)
    save("T_RidgeSand.png", col)


def make_cloth_normal():
    n = 256
    yy, xx = np.mgrid[0:n, 0:n].astype(float)
    # fine, even weave only: low-frequency noise made blotchy dark patches on the garments
    weave = 0.55 * np.sin(xx * np.pi * 2 * 32 / n) * np.sin(yy * np.pi * 2 * 32 / n)
    weave += 0.25 * np.sin((xx + yy) * np.pi * 2 * 16 / n)
    noise = fbm(n, 64, 2, 111) - 0.5
    h = weave * 0.5 + noise * 0.12
    dx = np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)
    dy = np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)
    s = 0.9
    nx, ny, nz = -dx * s, -dy * s, np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], -1)
    save("T_Cloth_N.png", nrm, CHAR_OUT)


if __name__ == "__main__":
    make_rock()
    make_scrub()
    make_sand()
    make_cloth_normal()
