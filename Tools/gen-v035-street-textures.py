"""v0.3.5 street textures: road decals derived from CC0 ambientCG/Poly Haven maps, glow/halo sprites,
storefront interior backdrops and facade detail normals. Output: Assets/ViceCity/Textures/V035/."""
import os, math, random
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets", "ViceCity", "Textures", "V035", "CC0")
OUT = os.path.join(ROOT, "Assets", "ViceCity", "Textures", "V035")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(35035)

def load(name, size=None, gray=False):
    im = Image.open(os.path.join(SRC, name)).convert("L" if gray else "RGB")
    if size: im = im.resize((size, size), Image.LANCZOS)
    return np.asarray(im).astype(np.float32) / 255.0

def save(name, arr):
    a = np.clip(arr, 0, 1)
    if a.ndim == 2: a = np.stack([a, a, a], -1)
    im = Image.fromarray((a * 255 + 0.5).astype(np.uint8))
    im.save(os.path.join(OUT, name))
    print("wrote", name, im.size, im.mode)

def blur(arr, r):
    if arr.ndim == 2:
        return np.asarray(Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255.0
    return np.stack([blur(arr[..., c], r) for c in range(arr.shape[-1])], -1)

def edge_fade(w, h, frac=0.16):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    fx = np.minimum(x / (w * frac), (w - 1 - x) / (w * frac))
    fy = np.minimum(y / (h * frac), (h - 1 - y) / (h * frac))
    return np.clip(np.minimum(fx, fy), 0, 1) ** 0.8

# ---------------------------------------------------------------- tar cracks (from ambientCG Asphalt033 BC, CC0)
g = load("Asphalt033_Color.jpg", 512, gray=True)
cracks = blur(g, 7) - g                                  # dark lines = positive
cracks = np.clip((cracks - 0.028) * 11.0, 0, 1)
patchy = np.clip((blur(rng.random((512, 512)).astype(np.float32), 40) - 0.42) * 6, 0, 1)
a = np.clip(cracks * (0.35 + 0.65 * patchy), 0, 1) * edge_fade(512, 512, 0.12)
col = np.zeros((512, 512, 3), np.float32); col[..., 0] = 0.045; col[..., 1] = 0.045; col[..., 2] = 0.05
save("T_Decal_TarCrack.png", np.dstack([col, a]))

# ---------------------------------------------------------------- repair patch (Asphalt033 albedo, ragged alpha)
c = load("Asphalt033_Color.jpg", 512, gray=False)
n1 = blur(rng.random((512, 512)).astype(np.float32), 14)
n2 = blur(rng.random((512, 512)).astype(np.float32), 3)
a = np.clip((n1 * 0.65 + n2 * 0.35 - 0.42) * 9, 0, 1) * edge_fade(512, 512, 0.14)
save("T_Decal_RepairPatch.png", np.dstack([c * 0.82, a]))

# ---------------------------------------------------------------- faded crosswalk (worn white bars, alpha eroded)
W, H = 1024, 256
img = np.zeros((H, W, 4), np.float32)
bars = 8
for i in range(bars):
    x0 = int(i * (W / bars) + W / bars * 0.18); x1 = int((i + 1) * (W / bars) - W / bars * 0.18)
    img[:, x0:x1, :3] = np.array([0.86, 0.83, 0.75], np.float32)
    img[:, x0:x1, 3] = 1.0
wear = blur(rng.random((H, W)).astype(np.float32), 9)
fine = blur(rng.random((H, W)).astype(np.float32), 1.2)
alpha = np.clip((wear * 0.6 + fine * 0.4 - 0.30) * 4.2, 0, 1) * img[..., 3]
alpha *= edge_fade(W, H, 0.04)
# longitudinal scuffs
scuff = np.clip(blur(rng.random((H, W)).astype(np.float32), 1.0) * 0.5 + 0.5, 0, 1)
img[..., 3] = np.clip(alpha * (0.72 + 0.28 * scuff), 0, 1)
save("T_Decal_Crosswalk.png", img)

# ---------------------------------------------------------------- sand drift (ambientCG Ground054, CC0) with soft feathered edge
Ws, Hs = 512, 256
s = load("Ground054_Color.jpg", 512, gray=False)[:Hs, :Ws]
# brighten / warm to beach sand
s = np.clip(s * np.array([1.22, 1.12, 0.92], np.float32) + np.array([0.10, 0.07, 0.02], np.float32), 0, 1)
y, x = np.mgrid[0:Hs, 0:Ws].astype(np.float32)
t = x / (Ws - 1)
wave = (blur(rng.random((Hs, Ws)).astype(np.float32), 12) - 0.5) * 0.22
alpha = np.clip((0.86 - t + wave) * 2.6, 0, 1)                     # opaque at left, fades to right
alpha *= np.clip(np.minimum(y / 28.0, (Hs - 1 - y) / 28.0), 0, 1)    # soft top/bottom
grain = 0.82 + 0.18 * blur(rng.random((Hs, Ws)).astype(np.float32), 0.8)
img = np.dstack([s, np.clip(alpha * grain, 0, 1)])
save("T_Decal_SandDrift.png", img)

# ---------------------------------------------------------------- parked-car oil stain
yy, xx = np.mgrid[0:256, 0:256].astype(np.float32)
r = np.sqrt((xx - 128) ** 2 + ((yy - 128) * 1.15) ** 2) / 128.0
noise = blur(rng.random((256, 256)).astype(np.float32), 10)
rr = r + (noise - 0.5) * 0.45
alpha = np.clip((0.78 - rr) * 3.0, 0, 1) * (0.6 + 0.4 * blur(rng.random((256, 256)).astype(np.float32), 2))
col = np.zeros((256, 256, 3), np.float32); col[..., :] = np.array([0.032, 0.03, 0.03], np.float32)
save("T_Decal_OilParked.png", np.dstack([col, np.clip(alpha, 0, 1)]))

# ---------------------------------------------------------------- puddle mask (alpha only)
noise = blur(rng.random((256, 256)).astype(np.float32), 9)
r2 = np.sqrt(((xx - 128) / 128.0) ** 2 + ((yy - 128) / 128.0) ** 2) + (noise - 0.5) * 0.55
a = np.clip((0.72 - r2) * 3.2, 0, 1)
col = np.ones((256, 256, 3), np.float32) * np.array([0.14, 0.17, 0.2], np.float32)
save("T_Decal_PuddleMirror.png", np.dstack([col, a]))

# ---------------------------------------------------------------- radial soft glow + elongated neon halo
r = np.sqrt((xx - 128) ** 2 + (yy - 128) ** 2) / 128.0
glow = np.clip(1 - r, 0, 1) ** 2.2
save("T_Glow_Soft.png", np.dstack([np.ones((256, 256, 3), np.float32), glow]))

W2, H2 = 512, 256
y2, x2 = np.mgrid[0:H2, 0:W2].astype(np.float32)
dx = np.abs(x2 - (W2 - 1) / 2) / (W2 / 2); dy = np.abs(y2 - (H2 - 1) / 2) / (H2 / 2)
halo = np.clip(1 - dx, 0, 1) ** 1.6 * np.clip(1 - dy, 0, 1) ** 2.4
save("T_Neon_Halo.png", np.dstack([np.ones((H2, W2, 3), np.float32), halo]))

# ---------------------------------------------------------------- storefront interior backdrops (emissive)
def interior(name, wall, floor_col, accent, kind):
    W3, H3 = 512, 256
    im = Image.new("RGB", (W3, H3), wall)
    d = ImageDraw.Draw(im)
    # ceiling band + floor
    d.rectangle([0, 0, W3, 26], fill=tuple(int(v * 0.55) for v in wall))
    d.rectangle([0, 210, W3, H3], fill=floor_col)
    # back wall panel gradient
    for y in range(28, 210, 4):
        k = 0.78 + 0.3 * (y / 210.0)
        d.rectangle([0, y, W3, y + 4], fill=tuple(min(255, int(v * k)) for v in wall))
    if kind == "bar":
        d.rectangle([40, 92, 472, 112], fill=accent)
        d.rectangle([60, 112, 452, 196], fill=tuple(int(v * 0.45) for v in accent))
        for row, y in enumerate((138, 162, 186)):
            d.rectangle([35, y, 477, y + 4], fill=tuple(int(v * 0.35) for v in wall))
            x = 48
            while x < 462:
                bw = int(rng.integers(5, 11)); bh = int(rng.integers(14, 25))
                col = [(214, 120, 60), (120, 190, 150), (230, 210, 130), (190, 80, 110), (90, 150, 220), (235, 235, 225)][int(rng.integers(0, 6))]
                col = tuple(int(v * (0.55 + 0.45 * rng.random())) for v in col)
                d.rectangle([x, y - bh, x + bw, y], fill=col)
                x += bw + int(rng.integers(3, 9))
        for x in (110, 256, 400):
            d.ellipse([x - 14, 26, x + 14, 50], fill=(255, 220, 160)); d.rectangle([x - 3, 0, x + 3, 26], fill=(40, 30, 25))
    elif kind == "cafe":
        for x in (90, 256, 420):
            d.ellipse([x - 16, 36, x + 16, 62], fill=(255, 226, 170)); d.rectangle([x - 2, 0, x + 2, 36], fill=(50, 38, 30))
            d.polygon([(x - 38, 58), (x + 38, 58), (x + 22, 80), (x - 22, 80)], fill=(255, 205, 140))
        d.rectangle([0, 168, W3, 178], fill=tuple(int(v * 0.7) for v in accent))
        for x, w in ((50, 90), (200, 110), (370, 96)):
            d.rectangle([x, 150, x + w, 174], fill=accent)
            d.rectangle([x + 10, 174, x + 18, 212], fill=tuple(int(v * 0.5) for v in accent))
            d.rectangle([x + w - 18, 174, x + w - 10, 212], fill=tuple(int(v * 0.5) for v in accent))
        # chalk menu board
        d.rectangle([230, 86, 300, 150], fill=(38, 40, 36)); d.rectangle([236, 92, 294, 144], outline=(210, 200, 180))
    else:  # shop
        d.rectangle([30, 60, 482, 70], fill=(210, 210, 205))
        x = 46
        while x < 460:
            col = [(230, 90, 110), (90, 190, 200), (245, 215, 110), (240, 240, 235), (160, 110, 210), (250, 150, 80)][int(rng.integers(0, 6))]
            d.rectangle([x, 74, x + 20, 150], fill=col); d.rectangle([x - 4, 70, x + 24, 76], fill=(60, 60, 64))
            x += int(rng.integers(30, 46))
        d.rectangle([0, 176, W3, 190], fill=tuple(int(v * 0.7) for v in accent))
        d.rectangle([320, 190, 400, 222], fill=accent); d.rectangle([330, 168, 390, 190], fill=(30, 30, 34))
        for x in (100, 256, 410):
            d.ellipse([x - 10, 30, x + 10, 46], fill=(255, 236, 200))
    im = im.filter(ImageFilter.GaussianBlur(1.4))
    arr = np.asarray(im).astype(np.float32) / 255.0
    # darken the outside edges so the backdrop sits behind the frame
    arr *= edge_fade(W3, H3, 0.06)[..., None] * 0.35 + 0.65
    save(name, arr)

interior("T_Interior_Bar.png", (86, 52, 44), (60, 38, 30), (190, 130, 70), "bar")
interior("T_Interior_Cafe.png", (128, 104, 78), (88, 70, 52), (205, 150, 90), "cafe")
interior("T_Interior_Shop.png", (150, 140, 128), (92, 86, 80), (120, 110, 100), "shop")

# ---------------------------------------------------------------- facade + storefront detail normals from BC luminance (recessed windows/joints)
def detail_normal(src_path, dst_path, strength=0.9, blur_r=0.6):
    im = Image.open(src_path).convert("L")
    if im.width > 1024: im = im.resize((1024, 1024), Image.LANCZOS)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(blur_r))).astype(np.float32) / 255.0
    gx = np.zeros_like(a); gy = np.zeros_like(a)
    gx[:, 1:-1] = a[:, 2:] - a[:, :-2]
    gy[1:-1, :] = a[2:, :] - a[:-2, :]
    nx = -gx * 6.0 * strength; ny = gy * 6.0 * strength; nz = np.ones_like(a)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.dstack([(nx / l) * 0.5 + 0.5, (ny / l) * 0.5 + 0.5, (nz / l) * 0.5 + 0.5])
    Image.fromarray((np.clip(n, 0, 1) * 255).astype(np.uint8)).save(dst_path)

nd = os.path.join(OUT, "FacadeN"); os.makedirs(nd, exist_ok=True)
cnt = 0
for sub in ("Facades", "Storefronts"):
    d = os.path.join(ROOT, "Assets", "ViceCity", "Textures", sub)
    for f in sorted(os.listdir(d)):
        if f.endswith("_BC.png"):
            detail_normal(os.path.join(d, f), os.path.join(nd, f[:-7] + "_DetailN.png"))
            cnt += 1
print("facade detail normals:", cnt)
