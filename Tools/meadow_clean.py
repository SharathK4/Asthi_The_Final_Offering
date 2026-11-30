"""Clean meadow plate: the reference photo without the kneeling figure, the staff and its crossbar (LaMa inpaint, local),
so the real-time 3D pilgrim can stand where the photo's figure knelt. Works on the de-lit plate (red lantern light removed).
python -I meadow_clean.py  ->  Assets/ASTHI/Art/Opening/meadow_clean_unlit.png (6144x3456) + C:/Dev/work/opening/clean_check.jpg
"""
import numpy as np, cv2, torch
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
A = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Opening"
src = np.asarray(Image.open(f"{A}/opening_unlit.png").convert("RGB")).astype(np.float32) / 255
H, W = src.shape[:2]

def box(m, u0, v0, u1, v1):
    m[int(v0 * H):int(v1 * H), int(u0 * W):int(u1 * W)] = 255
mask = np.zeros((H, W), np.uint8)
box(mask, 0.483, 0.624, 0.534, 0.735)      # kneeling figure (with the hand on the staff)
box(mask, 0.5075, 0.408, 0.5205, 0.665)    # staff
box(mask, 0.495, 0.452, 0.533, 0.498)      # crossbar
# plus every dark silhouette pixel around the figure (the cloak is near-black; the ground below is dark but lighter)
lum = src @ np.array([0.3, 0.59, 0.11], np.float32)
reg = np.zeros((H, W), bool); reg[int(0.60 * H):int(0.75 * H), int(0.475 * W):int(0.545 * W)] = True
dark = (lum < 0.075) & reg
lab, n = __import__('scipy.ndimage', fromlist=['label']).label(dark)
if n:
    sizes = np.bincount(lab.ravel())[1:]; big = 1 + int(np.argmax(sizes))
    mask[lab == big] = 255
mask = cv2.dilate(mask, np.ones((17, 17), np.uint8))

# crop around the hole, inpaint at full resolution
ys, xs = np.where(mask > 0)
y0, y1 = max(0, ys.min() - 260), min(H, ys.max() + 260); x0, x1 = max(0, xs.min() - 260), min(W, xs.max() + 260)
crop = src[y0:y1, x0:x1]; mc = mask[y0:y1, x0:x1]
lama = torch.jit.load(r"C:/Dev/models/big-lama.pt", map_location="cuda").eval()
h, w = crop.shape[:2]
ph, pw = (8 - h % 8) % 8, (8 - w % 8) % 8
def run_lama(img, m):
    hh, ww = img.shape[:2]; a, b = (8 - hh % 8) % 8, (8 - ww % 8) % 8
    im = np.pad(img, ((0, a), (0, b), (0, 0)), mode='reflect'); mm = np.pad(m, ((0, a), (0, b)), mode='reflect')
    with torch.no_grad():
        o = lama(torch.from_numpy(im).permute(2, 0, 1)[None].cuda(), torch.from_numpy((mm > 127).astype(np.float32))[None, None].cuda())
    return np.clip(o[0].permute(1, 2, 0).cpu().numpy()[:hh, :ww], 0, 1)
# large hole: inpaint at half resolution (LaMa sees more context), then refine the result at full res
half = cv2.resize(crop, (w // 2, h // 2), interpolation=cv2.INTER_AREA); mh = cv2.resize(mc, (w // 2, h // 2), interpolation=cv2.INTER_NEAREST)
up = cv2.resize(run_lama(half, mh), (w, h), interpolation=cv2.INTER_CUBIC)
pre = crop * (1 - (mc[..., None] > 127)) + up * (mc[..., None] > 127)
inp = run_lama(pre.astype(np.float32), cv2.erode(mc, np.ones((5, 5), np.uint8)))
# match the photo's film grain inside the hole
grain_src = crop - cv2.GaussianBlur(crop, (0, 0), 1.6)
sd = float(np.std(grain_src[mc < 10]))
noise = np.random.default_rng(11).normal(0, 1, crop.shape[:2]).astype(np.float32)[..., None] * sd * 0.85
soft = cv2.GaussianBlur(mc.astype(np.float32) / 255, (0, 0), 4)[..., None]
out_crop = crop * (1 - soft) + np.clip(inp + noise, 0, 1) * soft
# The figure hole is too big for LaMa (it paints a dark smudge). The meadow lies in horizontal bands of near-constant depth,
# so clone real heath from the same rows just right of the figure, and Poisson-blend it (seamless clone) into place.
fig = np.zeros((H, W), np.uint8); box(fig, 0.483, 0.624, 0.534, 0.735)
if n: fig[lab == big] = 255
fig = cv2.dilate(fig, np.ones((21, 21), np.uint8))[y0:y1, x0:x1]
fy, fx = np.where(fig > 0)
dx = int(fx.max() - fx.min() + 50)
src8 = (np.clip(out_crop, 0, 1) * 255).astype(np.uint8)
donor = np.roll(src8, -dx, axis=1)                      # content from the right moved onto the hole
ctr = (int((fx.min() + fx.max()) / 2), int((fy.min() + fy.max()) / 2))
cloned = cv2.seamlessClone(np.ascontiguousarray(donor[..., ::-1]), np.ascontiguousarray(src8[..., ::-1]), fig, ctr, cv2.NORMAL_CLONE)[..., ::-1]
fsoft = cv2.GaussianBlur(fig.astype(np.float32) / 255, (0, 0), 6)[..., None]
out_crop = out_crop * (1 - fsoft) + cloned.astype(np.float32) / 255 * fsoft
out = src.copy(); out[y0:y1, x0:x1] = out_crop
Image.fromarray((out * 255 + 0.5).astype(np.uint8)).save(f"{A}/meadow_clean_unlit.png")
cmp = np.concatenate([crop, out_crop], 1)
Image.fromarray((np.clip(cmp * 1.8, 0, 1) * 255).astype(np.uint8)).save(r"C:/Dev/work/opening/clean_check.jpg")
print("clean plate", W, H, "hole crop", x0, y0, x1, y1)
