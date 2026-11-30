"""Split a 3-view concept sheet (front | right side | back on flat grey) into square, centred, same-scale crops for Hunyuan3D-2mv.
python -I pilgrim_views.py <sheet.png> <out_prefix>   ->  <out_prefix>_front.png, _right.png, _back.png (RGBA, background keyed out)
"""
import sys, numpy as np, cv2
from PIL import Image
from scipy import ndimage

src, pre = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
H, W = im.shape[:2]
bg = np.median(np.concatenate([im[:40, :40].reshape(-1, 3), im[:40, -40:].reshape(-1, 3), im[-40:, :40].reshape(-1, 3), im[-40:, -40:].reshape(-1, 3)]), 0)
d = np.linalg.norm(im - bg, axis=2)
fg = d > 22
fg = ndimage.binary_opening(fg, iterations=2)
lab, n = ndimage.label(fg)
sizes = ndimage.sum(fg, lab, range(1, n + 1))
keep = np.isin(lab, 1 + np.where(sizes > 0.002 * H * W)[0])
keep = ndimage.binary_closing(keep, iterations=3)
# fill only small holes (specks inside fabric) — never the enclosed gap between the legs or under the arms
holes, nh = ndimage.label(ndimage.binary_fill_holes(keep) & ~keep)
if nh:
    hs = ndimage.sum(np.ones_like(holes), holes, range(1, nh + 1))
    keep |= np.isin(holes, 1 + np.where(hs < 0.0004 * H * W)[0])
cols = keep.any(0)
# three column groups
runs, x = [], 0
while x < W:
    if cols[x]:
        x0 = x
        while x < W and cols[x]: x += 1
        runs.append([x0, x])
    x += 1
# merge runs separated by small gaps (hands/arms detached from body)
merged = []
for r in runs:
    if merged and r[0] - merged[-1][1] < 60: merged[-1][1] = r[1]
    else: merged.append(r)
merged = sorted(merged, key=lambda r: -(r[1] - r[0]))[:3]
merged.sort()
assert len(merged) == 3, merged
rows = keep.any(1); y0, y1 = np.where(rows)[0][[0, -1]]
fig_h = y1 - y0
side = int(fig_h * 1.12)
alpha = cv2.GaussianBlur(keep.astype(np.float32), (0, 0), 1.0)
for name, (x0, x1) in zip(["front", "right", "back"], merged):
    cx = (x0 + x1) // 2; cy = (y0 + y1) // 2
    out = np.zeros((side, side, 4), np.float32)
    sx0, sy0 = cx - side // 2, cy - side // 2
    for yy in range(side):
        pass
    xs0, ys0 = max(0, sx0), max(0, sy0); xs1, ys1 = min(W, sx0 + side), min(H, sy0 + side)
    # mask only this figure's columns so neighbours never leak in
    m = np.zeros_like(alpha); m[:, max(0, x0 - 8):min(W, x1 + 8)] = alpha[:, max(0, x0 - 8):min(W, x1 + 8)]
    out[ys0 - sy0:ys1 - sy0, xs0 - sx0:xs1 - sx0, :3] = im[ys0:ys1, xs0:xs1]
    out[ys0 - sy0:ys1 - sy0, xs0 - sx0:xs1 - sx0, 3] = m[ys0:ys1, xs0:xs1] * 255
    Image.fromarray(out.clip(0, 255).astype(np.uint8), "RGBA").resize((1024, 1024), Image.LANCZOS).save(f"{pre}_{name}.png")
    print(name, "cols", x0, x1, "-> square", side)
