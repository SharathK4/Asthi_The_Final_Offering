"""Boss art processing -> Assets/ASTHI/Art/Boss
  scales / ice : seamless tiles + normal (GL) maps
  props        : the 4 material quadrants (wood, leather, steel, bone), each seamless + normal
  mountains    : RGBA backdrop strip, sky keyed out (fades to transparent upward)
  mane         : magenta-keyed strands atlas (if the sheet exists)
"""
import os, json, numpy as np, cv2
from PIL import Image
from scipy.ndimage import gaussian_filter, label, binary_opening, binary_dilation

SRC = r"C:/Dev/work/boss"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Boss"
os.makedirs(OUT, exist_ok=True)

def seamless(a):
    h, w = a.shape[:2]
    o = np.roll(np.roll(a, h // 2, 0), w // 2, 1)
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(xx, w - 1 - xx) / (w / 2), np.minimum(yy, h - 1 - yy) / (h / 2))
    m = np.clip((d - 0.10) / 0.45, 0, 1); m = m * m * (3 - 2 * m)
    return a * m[..., None] + o * (1 - m[..., None])

def normal(hgt, s):
    gx = (np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1)) * 2.0; gy = (np.roll(hgt, -1, 0) - np.roll(hgt, 1, 0)) * 2.0
    n = np.dstack([-gx * s, gy * s, np.ones_like(hgt)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def tile(a, name, size, strength, blur, even=True):
    a = seamless(a.astype(np.float32))
    a = cv2.resize(a, (size, size), interpolation=cv2.INTER_AREA)
    lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    if even:
        low = gaussian_filter(lum, size / 10, mode="wrap")
        a = np.clip(a * (lum.mean() / np.maximum(low, 1e-3))[..., None], 0, 1)
        lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    Image.fromarray((a * 255).astype(np.uint8)).save(f"{OUT}/{name}_albedo.png")
    Image.fromarray(normal(gaussian_filter(lum, blur, mode="wrap"), strength)).save(f"{OUT}/{name}_normal.png")
    print(name, a.mean(axis=(0, 1)).round(3))

def load(n): return np.asarray(Image.open(f"{SRC}/{n}_0.png").convert("RGB")).astype(np.float32) / 255

tile(load("scales"), "scales", 1024, 10.0, 1.0)
tile(load("ice"), "ice", 1024, 6.0, 1.2)
p = load("props"); h, w = p.shape[:2]
q = {"wood": p[:h // 2, :w // 2], "leather": p[:h // 2, w // 2:], "steel": p[h // 2:, :w // 2], "bone": p[h // 2:, w // 2:]}
for k, v in q.items():
    m = int(v.shape[0] * 0.04); v = v[m:-m, m:-m]                      # trim the seams between quadrants
    tile(v, k, 512, 8.0 if k != "steel" else 3.0, 0.8)
# mountains: key out the pale sky; alpha fades in from the ridgelines down
mt = load("mountains")
lum = mt @ np.array([0.3, 0.59, 0.11])
sky = np.median(lum[:lum.shape[0] // 6], axis=0, keepdims=True)
diff = np.clip((sky - lum) / 0.05, 0, 1)                               # darker than the sky = land
col = np.maximum.accumulate(diff, axis=0)                              # once land, stays land downward
alpha = gaussian_filter(np.clip(col, 0, 1), 1.2)
rgba = np.dstack([mt, alpha])
rgba = cv2.resize(rgba, (4096, int(4096 * mt.shape[0] / mt.shape[1])), interpolation=cv2.INTER_AREA)
Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/mountains.png")
print("mountains", rgba.shape)
# mane strands (magenta-keyed)
if os.path.exists(f"{SRC}/mane_0.png"):
    try:
        sh = load("mane"); r, g, b = sh[..., 0], sh[..., 1], sh[..., 2]
        mag = np.clip(((r + b) * 0.5 - g - 0.18) / 0.2, 0, 1)
        al = gaussian_filter(1 - mag, 0.6)
        spill = np.clip((r + b) * 0.5 - g, 0, 1); rgb = sh.copy(); rgb[..., 0] -= spill * 0.8; rgb[..., 2] -= spill * 0.8
        lumm = rgb @ np.array([0.3, 0.59, 0.11]); rgb = np.repeat(lumm[..., None], 3, 2) * np.array([0.92, 0.95, 1.0])
        out = cv2.resize(np.dstack([np.clip(rgb, 0, 1), al]), (2048, 1152), interpolation=cv2.INTER_AREA)
        Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(f"{OUT}/mane.png"); print("mane ok")
    except Exception as e: print("mane skipped", e)
print("boss textures done")
