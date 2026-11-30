"""v0.5 texture processing: seamless tiles + height/normal for the frost hedges and the door's sand, shrub atlas from the magenta sheet.
python -I v5_textures.py  ->  Assets/ASTHI/Art/World5/{hedge_top,hedge_side,sand}_{albedo,normal}.png, shrubs_atlas.png + shrubs_atlas.json
"""
import json, os, numpy as np, cv2
from PIL import Image
from scipy.ndimage import gaussian_filter, label, binary_opening, binary_dilation

SRC = r"C:/Dev/work/v5"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/World5"
os.makedirs(OUT, exist_ok=True)

def seamless(a):
    h, w = a.shape[:2]
    o = np.roll(np.roll(a, h // 2, 0), w // 2, 1)
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(xx, w - 1 - xx) / (w / 2), np.minimum(yy, h - 1 - yy) / (h / 2))
    m = np.clip((d - 0.10) / 0.45, 0, 1); m = m * m * (3 - 2 * m)
    m = m[..., None] if a.ndim == 3 else m
    return a * m + o * (1 - m)

def normal_from_height(hgt, strength):
    gx = (np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1)) * 2.0
    gy = (np.roll(hgt, -1, 0) - np.roll(hgt, 1, 0)) * 2.0
    n = np.dstack([-gx * strength, gy * strength, np.ones_like(hgt)])      # GL convention (green up)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def tile(name, size, strength, blur, h_gamma=1.0):
    a = np.asarray(Image.open(f"{SRC}/{name}_0.png").convert("RGB")).astype(np.float32) / 255
    a = seamless(a)
    a = cv2.resize(a, (size, size), interpolation=cv2.INTER_AREA)
    lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    # even out low-frequency lighting so the tile repeats without blotches
    low = gaussian_filter(lum, size / 10, mode='wrap')
    a = np.clip(a * (lum.mean() / np.maximum(low, 1e-3))[..., None], 0, 1)
    lum = a @ np.array([0.3, 0.59, 0.11], np.float32)
    hgt = gaussian_filter(lum, blur, mode='wrap') ** h_gamma
    Image.fromarray((a * 255).astype(np.uint8)).save(f"{OUT}/{name}_albedo.png")
    Image.fromarray(normal_from_height(hgt, strength)).save(f"{OUT}/{name}_normal.png")
    print(name, "mean albedo", a.mean(axis=(0, 1)).round(3))

tile("hedge_top", 1024, 9.0, 0.8)
tile("hedge_side", 1024, 9.0, 0.8)
tile("sand", 1024, 14.0, 1.2, 1.2)

# ---- shrubs: key the magenta sheet into separate cards, pack an atlas
sh = np.asarray(Image.open(f"{SRC}/shrubs_0.png").convert("RGB")).astype(np.float32) / 255
r, g, b = sh[..., 0], sh[..., 1], sh[..., 2]
mag = np.clip(((r + b) * 0.5 - g - 0.25) / 0.25, 0, 1)            # magenta-ness
alpha = 1 - mag
alpha = gaussian_filter(alpha, 0.6)
# despill: pull magenta fringes toward the foliage grey
spill = np.clip((r + b) * 0.5 - g, 0, 1)
rgb = sh.copy(); rgb[..., 0] -= spill * 0.8; rgb[..., 2] -= spill * 0.8; rgb = np.clip(rgb, 0, 1)
fg = binary_opening(alpha > 0.5, iterations=2)
lab, n = label(binary_dilation(fg, iterations=6))
boxes = []
for k in range(1, n + 1):
    ys, xs = np.where(lab == k)
    if len(ys) < 4000: continue
    boxes.append((ys.min(), ys.max(), xs.min(), xs.max()))
boxes.sort(key=lambda t: (t[0] // 300, t[2]))
print("shrub cards", len(boxes))
AW, AH = 2048, 1024
atlas = np.zeros((AH, AW, 4), np.float32)
cards = []
cols = 4; cw, chh = AW // cols, AH // 2
for i, (y0, y1, x0, x1) in enumerate(boxes[:8]):
    pad = 6
    y0, x0 = max(0, y0 - pad), max(0, x0 - pad); y1, x1 = min(sh.shape[0] - 1, y1 + pad), min(sh.shape[1] - 1, x1 + 2)
    crop = np.dstack([rgb[y0:y1 + 1, x0:x1 + 1], alpha[y0:y1 + 1, x0:x1 + 1]])
    hh, ww = crop.shape[:2]
    s = min((cw - 8) / ww, (chh - 8) / hh)
    nw, nh = int(ww * s), int(hh * s)
    crop = cv2.resize(crop, (nw, nh), interpolation=cv2.INTER_AREA)
    # bleed colour into transparent texels (no dark halos under mip-mapping)
    a = crop[..., 3]
    for _ in range(6):
        blur = cv2.blur(crop[..., :3] * a[..., None], (5, 5)); wa = cv2.blur(a, (5, 5))
        fill = blur / np.maximum(wa, 1e-4)[..., None]
        crop[..., :3] = np.where(a[..., None] > 0.05, crop[..., :3], fill)
        a = np.maximum(a, (wa > 0.01) * 0.06)
    cx, cy = (i % cols) * cw + (cw - nw) // 2, (i // cols) * chh + (chh - nh)      # bottom-aligned in its cell
    atlas[cy:cy + nh, cx:cx + nw] = crop
    kind = ["mound", "mound", "mound", "plume", "bush", "bush", "bush", "plume"][i] if i < 8 else "bush"
    hm = {"mound": [0.45, 0.8], "bush": [0.7, 1.3], "plume": [0.7, 1.1]}[kind]
    # uv in Unity convention: v from the bottom
    cards.append({"uv": [cx / AW, 1 - (cy + nh) / AH, nw / AW, nh / AH], "aspect": nw / nh, "height_m": hm, "kind": kind})
Image.fromarray((np.clip(atlas, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/shrubs_atlas.png")
json.dump({"cards": cards}, open(f"{OUT}/shrubs_atlas.json", "w"), indent=1)
prev = Image.open(f"{OUT}/shrubs_atlas.png"); bg = Image.new("RGBA", prev.size, (40, 40, 44, 255)); bg.alpha_composite(prev)
bg.convert("RGB").resize((1024, 512)).save(r"C:/Dev/work/v5/shrubs_check.jpg")
print("done")
