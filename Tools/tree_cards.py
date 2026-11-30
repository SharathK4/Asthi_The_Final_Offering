"""Key the spruce sheet into billboard cards and pack a 2048x1024 atlas.
python -I tree_cards.py  ->  Assets/ASTHI/Art/Meadow/spruce_atlas.png + spruce_atlas.json (uv rects from the bottom, aspect)
"""
import json, numpy as np
from PIL import Image
from scipy import ndimage

W = r"C:/Dev/work/trees_ai"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Meadow"
im = np.asarray(Image.open(f"{W}/sheet_spruce_0.png").convert("RGB")).astype(np.float32) / 255
H, Wd = im.shape[:2]
border = np.concatenate([im[:10].reshape(-1, 3), im[:, :10].reshape(-1, 3), im[:, -10:].reshape(-1, 3)])
bg = np.median(border, 0)
g_ex = im[..., 1] - np.maximum(im[..., 0], im[..., 2]); bg_ex = bg[1] - max(bg[0], bg[2])
a = 1 - np.clip((g_ex - 0.18 * bg_ex) / (0.6 * bg_ex), 0, 1)
a = ndimage.binary_opening(a > 0.5, iterations=1) * a
rgb = im.copy()
edge = a < 0.95
lim = np.maximum(rgb[..., 0], rgb[..., 2]) * 1.25
rgb[..., 1] = np.where(edge, np.minimum(rgb[..., 1], lim), rgb[..., 1])
# trunks: alpha in the bottom band
rows = np.where(a.max(1) > 0.5)[0]; ybot = rows[-1]
band = a[ybot - 12:ybot + 1].max(0) > 0.5
lab, n = ndimage.label(band)
trunks = [float(np.mean(np.where(lab == k + 1)[0])) for k in range(n)]
trunks = sorted(trunks)
merged = []
for t in trunks:
    if merged and t - merged[-1][-1] < 150: merged[-1].append(t)
    else: merged.append([t])
trunks = [m[-1] if len(m) > 1 else m[0] for m in merged]   # the right-most root of a cluster is the trunk; others are low branches
print("trunks", [int(t) for t in trunks])
cov = a.sum(0)
cuts = [0] + [int(t0 + np.argmin(cov[int(t0):int(t1)])) for t0, t1 in zip(trunks[:-1], trunks[1:])] + [Wd]
cards = []
for x0, x1 in zip(cuts[:-1], cuts[1:]):
    ca = a[:, x0:x1]; cr = rgb[:, x0:x1]
    rr = np.where(ca.max(1) > 0.05)[0]; cc = np.where(ca.max(0) > 0.05)[0]
    ca = ca[rr[0]:rr[-1] + 1, cc[0]:cc[-1] + 1]; cr = cr[rr[0]:rr[-1] + 1, cc[0]:cc[-1] + 1]
    cards.append((cr, ca))
AW, AH = 2048, 1024
scale = min(AH / max(c[1].shape[0] for c in cards), AW / (sum(c[1].shape[1] for c in cards) + 8 * len(cards)))
atlas = np.zeros((AH, AW, 4), np.float32); x = 4; meta = []
for cr, ca in cards:
    th, tw = int(ca.shape[0] * scale), int(ca.shape[1] * scale)
    r = np.asarray(Image.fromarray((cr * 255).astype(np.uint8)).resize((tw, th), Image.LANCZOS)) / 255.0
    al = np.asarray(Image.fromarray((ca * 255).astype(np.uint8)).resize((tw, th), Image.LANCZOS)) / 255.0
    y0 = AH - th
    atlas[y0:, x:x + tw, :3] = r; atlas[y0:, x:x + tw, 3] = al
    meta.append({"uv": [x / AW, 0.0, tw / AW, th / AH], "aspect": tw / th})
    x += tw + 8
core = atlas[..., 3] > 0.4
idx = ndimage.distance_transform_edt(~core, return_distances=False, return_indices=True)
atlas[..., :3] = atlas[..., :3][idx[0], idx[1]]
Image.fromarray((atlas * 255 + 0.5).astype(np.uint8), "RGBA").save(f"{OUT}/spruce_atlas.png")
json.dump({"cards": meta}, open(f"{OUT}/spruce_atlas.json", "w"), indent=1)
prev = Image.new("RGBA", (AW, AH), (140, 140, 145, 255)); prev.alpha_composite(Image.open(f"{OUT}/spruce_atlas.png"))
prev.convert("RGB").resize((1024, 512)).save(f"{W}/spruce_atlas_check.jpg")
print(len(meta), "spruces, scale %.2f" % scale)
