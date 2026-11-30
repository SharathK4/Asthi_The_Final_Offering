"""Key the chroma-green grass sheets into alpha cards and pack one 4096 atlas for the meadow grass renderer.
python -I grass_cards.py  ->  C:/Dev/work/grass_ai/meadow_atlas.png (RGBA, premultiplied-safe dilated colour) + meadow_atlas.json
JSON per card: uv rect (x, y, w, h; y measured from the BOTTOM like Unity UVs), aspect (w/h), kind, height_m (world height range).
"""
import json, numpy as np
from PIL import Image
from scipy import ndimage

W = r"C:/Dev/work/grass_ai"
SHEETS = ["heath", "tall"]
ATLAS = 4096          # width
ATLAS_H = 1024        # height (strip atlas: full card resolution, quarter of the memory of 4096^2)

def key(rgb):
    h, w = rgb.shape[:2]
    border = np.concatenate([rgb[:12].reshape(-1, 3), rgb[-12:].reshape(-1, 3), rgb[:, :12].reshape(-1, 3), rgb[:, -12:].reshape(-1, 3)])
    bg = np.median(border, 0)
    # greenness: how much G exceeds the other channels, relative to the background's excess
    g_ex = rgb[..., 1] - np.maximum(rgb[..., 0], rgb[..., 2])
    bg_ex = bg[1] - max(bg[0], bg[2])
    a = 1.0 - np.clip((g_ex - 0.10 * bg_ex) / (0.75 * bg_ex), 0, 1)
    # colour distance guard (very dark or very bright pixels are plant even if slightly green)
    d = np.linalg.norm(rgb - bg, axis=2) / np.linalg.norm(bg)
    a = np.maximum(a, np.clip((d - 0.55) / 0.3, 0, 1))
    # despill: clamp green to the max of red/blue (plants here are grey/brown, never green)
    out = rgb.copy()
    out[..., 1] = np.minimum(out[..., 1], np.maximum(out[..., 0], out[..., 2]) * 1.02)
    return out, a

cards = []
for name in SHEETS:
    im = np.asarray(Image.open(f"{W}/sheet_{name}_0.png").convert("RGB")).astype(np.float32) / 255
    rgb, a = key(im)
    solid = ndimage.binary_closing(a > 0.25, iterations=4)
    lab, n = ndimage.label(ndimage.binary_dilation(solid, iterations=6))
    objs = ndimage.find_objects(lab)
    sizes = ndimage.sum(solid, lab, range(1, n + 1))
    for i, sl in enumerate(objs):
        if sizes[i] < 1500: continue
        ys, xs = sl
        y0, y1 = max(0, ys.start - 4), min(im.shape[0], ys.stop + 4); x0, x1 = max(0, xs.start - 4), min(im.shape[1], xs.stop + 4)
        m = (lab[y0:y1, x0:x1] == i + 1)
        ca = a[y0:y1, x0:x1] * ndimage.binary_dilation(m, iterations=3)
        cr = rgb[y0:y1, x0:x1]
        # trim rows/cols with no alpha
        rows = np.where(ca.max(1) > 0.05)[0]; cols = np.where(ca.max(0) > 0.05)[0]
        ca = ca[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]; cr = cr[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]
        hh, ww = ca.shape
        cx = (x0 + x1) / 2 / im.shape[1]
        if name == "heath":
            kind = "heath" if cx < 0.5 else ("silver" if ww / hh < 1.25 and cr.mean() > 0.42 else "clump")
        else:
            kind = "flower" if cx > 0.76 else ("oat" if 0.40 < cx < 0.62 and ww / hh < 0.45 else "wisp")
        hgt = {"heath": [0.30, 0.48], "silver": [0.45, 0.62], "clump": [0.38, 0.55], "wisp": [0.75, 1.05], "oat": [0.80, 1.05], "flower": [0.65, 0.90]}[kind]
        cards.append(dict(src=name, kind=kind, rgb=cr, a=ca, height_m=hgt))
print(len(cards), "cards:", {k: sum(c["kind"] == k for c in cards) for k in set(c["kind"] for c in cards)})

# shelf-pack by height (largest first); scale everything uniformly so it fits 4096
cards.sort(key=lambda c: -c["a"].shape[0])
def pack(scale):
    x = y = shelf = 0; pos = []
    for c in cards:
        h, w = int(c["a"].shape[0] * scale) + 6, int(c["a"].shape[1] * scale) + 6
        if x + w > ATLAS: x = 0; y += shelf; shelf = 0
        pos.append((x, y, w, h)); x += w; shelf = max(shelf, h)
    return pos, y + shelf
scale = 1.0
while True:
    pos, used = pack(scale)
    if used <= ATLAS_H: break
    scale *= 0.96
print("pack scale %.3f, used height %d" % (scale, used))
atlas_rgb = np.zeros((ATLAS_H, ATLAS, 3), np.float32); atlas_a = np.zeros((ATLAS_H, ATLAS), np.float32)
meta = []
for c, (x, y, w, h) in zip(cards, pos):
    tw, th = w - 6, h - 6
    r = np.asarray(Image.fromarray((c["rgb"] * 255).astype(np.uint8)).resize((tw, th), Image.LANCZOS)).astype(np.float32) / 255
    al = np.asarray(Image.fromarray((c["a"] * 255).astype(np.uint8)).resize((tw, th), Image.LANCZOS)).astype(np.float32) / 255
    atlas_rgb[y + 3:y + 3 + th, x + 3:x + 3 + tw] = r; atlas_a[y + 3:y + 3 + th, x + 3:x + 3 + tw] = al
    meta.append(dict(kind=c["kind"], src=c["src"], height_m=c["height_m"], aspect=tw / th,
                     uv=[(x + 3) / ATLAS, 1 - (y + 3 + th) / ATLAS_H, tw / ATLAS, th / ATLAS_H]))
# dilate colour into transparent texels (mip-safe)
core = atlas_a > 0.35
idx = ndimage.distance_transform_edt(~core, return_distances=False, return_indices=True)
atlas_rgb = atlas_rgb[idx[0], idx[1]]
Image.fromarray((np.dstack([atlas_rgb, atlas_a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(f"{W}/meadow_atlas.png")
json.dump({"atlas": [ATLAS, ATLAS_H], "cards": meta}, open(f"{W}/meadow_atlas.json", "w"), indent=1)
prev = Image.new("RGBA", (ATLAS, ATLAS_H), (60, 60, 66, 255)); prev.alpha_composite(Image.open(f"{W}/meadow_atlas.png"))
prev.convert("RGB").resize((2048, 512)).save(f"{W}/meadow_atlas_check.jpg")
print("atlas written", len(meta), "cards")
