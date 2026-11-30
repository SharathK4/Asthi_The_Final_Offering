"""ASTHI world assets (Start Menu / Journey / Maze) — all generated locally.

Outputs -> C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/World
  menu_portrait.png (+ Resources/Data/menu_depth.bytes)   guru portrait from the Start_Menu reference, with depth for parallax
  moon_disc.png / moon_glow.png                            ember-ringed moon lifted from the Moon reference
  tree_atlas.png                                           3 spruce silhouettes (alpha)
  hedge_albedo.png / hedge_normal.png                      tileable frosted hedge leaves
  stone_albedo.png / stone_normal.png                      tileable weathered temple stone
  noise_rgba.png                                           4 tileable fBm octaves
  fog_puff.png                                             soft mist sprite
"""
import os, struct, sys, numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
REF = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/References"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/World"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(2026)
what = sys.argv[1] if len(sys.argv) > 1 else "all"

def save(a, name, mode=None):
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8), mode).save(f"{OUT}/{name}.png"); print(name, a.shape)

def fbm_tile(n, beta=2.0, seed=0, lo=1):
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
    f[0, 0] = 1
    amp = 1.0 / np.power(f, beta / 2.0)
    amp[0, 0] = 0
    amp[np.sqrt(f) * n < lo] = 0
    spec = amp * np.exp(1j * r.uniform(0, 2 * np.pi, (n, n)))
    x = np.real(np.fft.ifft2(spec))
    return ((x - x.min()) / (x.max() - x.min())).astype(np.float32)

def normal_from_height(h, strength):
    hp = np.pad(h, 1, mode="wrap")
    dx = (hp[1:-1, 2:] - hp[1:-1, :-2]) * strength
    dy = (hp[2:, 1:-1] - hp[:-2, 1:-1]) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5

# ------------------------------------------------------------------ noise + fog
if what in ("all", "tex"):
    N = 512
    save(np.dstack([fbm_tile(N, 2.2, 1, 1), fbm_tile(N, 1.8, 2, 3), fbm_tile(N, 1.4, 3, 8), fbm_tile(N, 1.0, 4, 20)]), "noise_rgba", "RGBA")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / (N - 1) * 2 - 1
    rad = np.sqrt(xx ** 2 + yy ** 2)
    puff = np.clip(1 - rad, 0, 1) ** 1.6 * (0.45 + 0.9 * fbm_tile(N, 2.4, 9, 2)) * np.clip((1 - rad) * 4, 0, 1)
    puff = np.clip(puff / puff.max(), 0, 1)
    save(np.dstack([puff, puff, puff, puff]), "fog_puff", "RGBA")

    # ---------------------------------------------------------------- hedge leaves (painter's algorithm on a torus)
    N = 1024
    hgt = np.zeros((N, N), np.float32); alb = np.zeros((N, N, 3), np.float32) + np.array([0.035, 0.045, 0.03], np.float32)
    count = 15000
    for i in range(count):
        z = (i + 1) / count
        cx, cy = rng.uniform(0, N, 2); L = rng.uniform(9, 17); Wd = L * rng.uniform(0.38, 0.55); ang = rng.uniform(0, 180)
        frost = rng.uniform(0, 1) ** 2.2
        base = np.array([0.16, 0.20, 0.13]) * rng.uniform(0.55, 1.15) * (0.35 + 0.65 * z)
        col = base * (1 - 0.75 * frost) + np.array([0.62, 0.62, 0.60]) * frost * (0.35 + 0.65 * z)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                x, y = cx + ox, cy + oy
                if x < -20 or x > N + 20 or y < -20 or y > N + 20: continue
                c = (int(x), int(y)); ax = (int(L), int(Wd))
                cv2.ellipse(alb, c, ax, ang, 0, 360, tuple(float(v) for v in col * 0.72), -1, cv2.LINE_AA)
                cv2.ellipse(alb, c, (int(L * 0.8), max(1, int(Wd * 0.55))), ang, 0, 360, tuple(float(v) for v in col), -1, cv2.LINE_AA)
                cv2.ellipse(hgt, c, ax, ang, 0, 360, float(z), -1, cv2.LINE_AA)
    hs = cv2.GaussianBlur(np.pad(hgt, 8, mode="wrap"), (0, 0), 1.2)[8:-8, 8:-8]
    ao = np.clip(0.35 + 0.65 * (hs - cv2.GaussianBlur(np.pad(hs, 32, mode="wrap"), (0, 0), 9)[32:-32, 32:-32] + 0.5), 0, 1)
    save(np.dstack([alb * ao[..., None] * 1.6, hs]), "hedge_albedo", "RGBA")
    save(normal_from_height(hs, 14.0), "hedge_normal", "RGB")

    # ---------------------------------------------------------------- temple stone (courses + erosion)
    base = fbm_tile(N, 2.0, 21, 1); fine = fbm_tile(N, 1.2, 22, 12); pits = fbm_tile(N, 0.8, 23, 40)
    h = 0.55 * base + 0.3 * fine
    course = 128
    mortar = np.zeros((N, N), np.float32)
    for r in range(N // course):
        y = r * course; mortar[max(0, y - 3):y + 3, :] = 1
        off = (r % 2) * 96 + int(rng.uniform(0, 40))
        for x in range(off, N + off, 256 if r % 3 else 192):
            mortar[y:y + course, (x % N) - 2:(x % N) + 3] = 1
    mortar = cv2.GaussianBlur(np.pad(mortar, 8, mode="wrap"), (0, 0), 2.2)[8:-8, 8:-8]
    crack = (np.abs(fbm_tile(N, 1.7, 24, 2) - 0.5) < 0.006).astype(np.float32)
    crack = cv2.GaussianBlur(crack, (0, 0), 1.0)
    h = h - 0.32 * mortar - 0.5 * crack - 0.18 * np.clip((pits - 0.62) * 6, 0, 1)
    h = (h - h.min()) / (h.max() - h.min())
    tone = 0.5 + 0.5 * fbm_tile(N, 2.4, 25, 1)
    alb = np.dstack([0.34 * tone + 0.10, 0.31 * tone + 0.09, 0.27 * tone + 0.08]) * (0.55 + 0.6 * h[..., None])
    lichen = np.clip((fbm_tile(N, 1.9, 26, 3) - 0.6) * 5, 0, 1)[..., None]
    alb = alb * (1 - 0.5 * lichen) + np.array([0.10, 0.13, 0.08]) * lichen * 0.9
    save(np.dstack([alb, h]), "stone_albedo", "RGBA")
    save(normal_from_height(h, 9.0), "stone_normal", "RGB")

# ------------------------------------------------------------------ spruce silhouettes
if what in ("all", "trees"):
    TW, TH = 512, 1024
    atlas = np.zeros((TH, TW * 3), np.float32)
    for k in range(3):
        r = np.random.default_rng(100 + k)
        a = np.zeros((TH, TW), np.float32)
        cx = TW // 2; top = int(TH * (0.03 + 0.03 * k)); bot = TH - 6
        lean = r.uniform(-0.03, 0.03)
        def trunk_x(y): return cx + lean * (bot - y) + 5 * np.sin(y * 0.012 + k)
        for y in range(top, bot):
            t = (y - top) / (bot - top)
            cv2.circle(a, (int(trunk_x(y)), y), max(1, int(1 + 5 * t)), 1.0, -1)
        y = top + 14
        while y < bot - 70:
            t = (y - top) / (bot - top)
            reach = (18 + (TW * 0.44 - 18) * t ** 0.85) * r.uniform(0.72, 1.08)
            if r.uniform() < 0.08: reach *= 0.55            # gaps make it look real
            for side in (-1, 1):
                for b in range(int(r.integers(2, 4))):
                    L = reach * r.uniform(0.6, 1.0); droop = r.uniform(0.25, 0.55) * (0.5 + t)
                    pts = []
                    for s in np.linspace(0, 1, 14):
                        x = trunk_x(y) + side * L * s
                        yy = y + r.uniform(-6, 6) * 0 + L * droop * (s ** 1.6) - L * 0.10 * np.clip((s - 0.75) * 4, 0, 1)
                        pts.append((x, yy))
                    y0 = r.uniform(-8, 8)
                    pts = [(px, py + y0) for px, py in pts]
                    cv2.polylines(a, [np.array(pts, np.int32)], False, 1.0, max(1, int(3 * (1 - t) + 2)), cv2.LINE_AA)
                    for (px, py), s in zip(pts, np.linspace(0, 1, 14)):
                        for _ in range(int(7 + 10 * t)):
                            nl = r.uniform(5, 15) * (0.6 + t) * (1.15 - 0.5 * s)
                            ang = r.uniform(55, 125) if r.uniform() < 0.8 else r.uniform(0, 180)
                            ex = px + r.uniform(-7, 7) + np.cos(np.radians(ang)) * nl * side
                            ey = py + abs(np.sin(np.radians(ang))) * nl
                            cv2.line(a, (int(px + r.uniform(-6, 6)), int(py)), (int(ex), int(ey)), 1.0, int(r.integers(1, 4)), cv2.LINE_AA)
            y += int(r.uniform(11, 20) * (0.6 + 0.9 * t))
        a = cv2.GaussianBlur(a, (0, 0), 0.9)
        atlas[:, k * TW:(k + 1) * TW] = np.clip(a * 1.25, 0, 1)
    shade = 0.75 + 0.25 * cv2.resize(fbm_tile(256, 1.8, 31, 3), (TW * 3, TH))
    save(np.dstack([shade, shade, shade, atlas]), "tree_atlas", "RGBA")

# ------------------------------------------------------------------ moon (lifted from the reference)
if what in ("all", "moon"):
    im = np.asarray(Image.open(f"{REF}/Moon/image 22.png").convert("RGB")).astype(np.float32) / 255
    H, W = im.shape[:2]
    s = W / 1442.0
    cx, cy, R = 716 * s, 612 * s, 316 * s
    half = int(560 * s)
    x0, y0 = int(cx + 40 * s - half), int(cy - 70 * s - half)
    crop = im[max(y0, 0):y0 + 2 * half, max(x0, 0):x0 + 2 * half]
    if y0 < 0: crop = np.pad(crop, ((-y0, 0), (0, 0), (0, 0)), mode="edge")
    crop = cv2.resize(crop, (1024, 1024), interpolation=cv2.INTER_AREA)
    k = 1024 / (2 * half)
    mcx, mcy, mR = (cx - x0) * k, (cy - y0) * k, R * k
    yy, xx = np.mgrid[0:1024, 0:1024].astype(np.float32)
    d = np.hypot(xx - mcx, yy - mcy)
    lum = crop.max(2)
    # background = smooth red haze: fit from pixels far from ring/flames (low local contrast), then blur wide
    bg = cv2.GaussianBlur(crop, (0, 0), 60)
    ring_or_flame = np.clip((lum - cv2.GaussianBlur(lum, (0, 0), 40)) * 6, 0, 1)
    glow = np.clip(crop - bg * 0.92, 0, 1) * np.clip(ring_or_flame * 1.6 + 0.15, 0, 1)[..., None]
    glow *= np.clip((d - mR * 0.80) / (mR * 0.14), 0, 1)[..., None]                 # nothing additive deep inside the disc
    edge = np.clip(1 - np.hypot(xx - 512, yy - 512) / 512, 0, 1)
    glow *= np.clip(edge * 5, 0, 1)[..., None]
    glow = np.clip(glow * 1.5, 0, 1)
    disc_a = np.clip((mR * 1.004 - d) / 3.0, 0, 1)
    inner = crop / (crop.max(2, keepdims=True) + 1e-4) * np.clip(lum * 0.9, 0, 1)[..., None]
    inner = inner * 0.55                                                            # dark, faintly textured body
    save(np.dstack([inner * disc_a[..., None], disc_a]), "moon_disc", "RGBA")
    save(glow, "moon_glow", "RGB")
    open(f"{OUT}/moon_meta.txt", "w").write(f"{mcx / 1024:.4f} {1 - mcy / 1024:.4f} {mR / 1024:.4f}")

# ------------------------------------------------------------------ start-menu portrait + depth
if what in ("all", "menu"):
    import torch
    from transformers import pipeline
    src = Image.open(f"{REF}/Start_Menu/image 13.png").convert("RGB")
    src.resize((2048, int(2048 * src.size[1] / src.size[0])), Image.LANCZOS).save(f"{OUT}/menu_portrait.png")
    small = src.resize((1008, int(1008 * src.size[1] / src.size[0])), Image.LANCZOS)
    pipe = pipeline("depth-estimation", model="depth-anything/Depth-Anything-V2-Large-hf", device=0, torch_dtype=torch.float16)
    d = pipe(small)["predicted_depth"].squeeze().float().cpu().numpy()
    lo, hi = np.percentile(d, 2), np.percentile(d, 99.5)
    d = np.clip((d - lo) / (hi - lo), 0, 1)
    d = cv2.resize(cv2.bilateralFilter((d * 255).astype(np.uint8), 9, 30, 9).astype(np.float32) / 255, (128, 228), interpolation=cv2.INTER_AREA)
    with open(f"{DATA}/menu_depth.bytes", "wb") as f:
        f.write(struct.pack("<ii", d.shape[1], d.shape[0])); f.write(d.astype("<f4").tobytes())
    Image.fromarray((d * 255).astype(np.uint8)).save(r"C:/Dev/work/world/dbg_menu_depth.png")
    print("menu depth", d.shape)
print("done")

# ------------------------------------------------------------------ meadow mat + earth (v2 ground)
if what in ("all", "ground"):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32) + np.array([0.035, 0.035, 0.032], np.float32)
    hgt = np.zeros((N, N), np.float32)
    r2 = np.random.default_rng(77)
    for i in range(26000):
        z = (i + 1) / 26000
        x0, y0 = r2.uniform(0, N, 2); L = r2.uniform(14, 40); ang = r2.uniform(0, np.pi) if r2.uniform() < 0.3 else r2.normal(np.pi * 0.42, 0.35)
        x1, y1 = x0 + np.cos(ang) * L, y0 + np.sin(ang) * L
        frost = r2.uniform(0, 1) ** 1.6
        g = (0.10 + 0.55 * frost) * (0.4 + 0.6 * z)
        col = (g * 0.97, g * 0.97, g * 0.93)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                p0 = (int(x0 + ox), int(y0 + oy)); p1 = (int(x1 + ox), int(y1 + oy))
                if max(p0[0], p1[0]) < -5 or min(p0[0], p1[0]) > N + 5 or max(p0[1], p1[1]) < -5 or min(p0[1], p1[1]) > N + 5: continue
                cv2.line(alb, p0, p1, col, 1 + int(r2.uniform() < 0.25), cv2.LINE_AA)
                cv2.line(hgt, p0, p1, float(z), 1, cv2.LINE_AA)
    hs = cv2.GaussianBlur(np.pad(hgt, 8, mode="wrap"), (0, 0), 1.0)[8:-8, 8:-8]
    save(np.dstack([alb * 1.15, hs]), "meadow_albedo", "RGBA")
    save(normal_from_height(hs, 10.0), "meadow_normal", "RGB")
    e = 0.6 * fbm_tile(N, 2.1, 51, 1) + 0.4 * fbm_tile(N, 1.3, 52, 10)
    pebbles = np.clip((fbm_tile(N, 0.6, 53, 60) - 0.72) * 8, 0, 1)
    eh = np.clip(e * 0.8 + pebbles * 0.5, 0, 1)
    ealb = np.dstack([0.20 + 0.18 * eh, 0.17 + 0.15 * eh, 0.14 + 0.12 * eh]) * (0.6 + 0.5 * pebbles[..., None])
    save(np.dstack([ealb, eh]), "earth_albedo", "RGBA")
    save(normal_from_height(eh, 7.0), "earth_normal", "RGB")
print("ground done")
