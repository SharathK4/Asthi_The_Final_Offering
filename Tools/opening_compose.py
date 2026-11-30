"""Opening scene — step 2: upscale the extension 4x (Real-ESRGAN), find where the editor put the centre, paste the original
reference back pixel-faithfully with a feathered seam and tone matching.  -> C:/Dev/work/opening/plate_8k.png (8192x4608)
"""
import sys, numpy as np, cv2, torch, spandrel
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
W = r"C:/Dev/work/opening"
src = sys.argv[1] if len(sys.argv) > 1 else "extend_0.png"
ext = np.asarray(Image.open(f"{W}/{src}").convert("RGB")).astype(np.float32) / 255
EH, EW = ext.shape[:2]
ref_full = Image.open(f"{W}/ref_full.png").convert("RGB")

# ---- 1. locate the reference inside the extension (multi-scale template match on grey)
g_ext = cv2.cvtColor((ext * 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
nominal_h = 853 * EW / 2560
best = None
for s in np.linspace(0.86, 1.14, 29):
    h = int(round(nominal_h * s)); w = int(round(h * 0.8))
    t = cv2.cvtColor(np.asarray(ref_full.resize((w, h), Image.BILINEAR)), cv2.COLOR_RGB2GRAY)
    r = cv2.matchTemplate(g_ext, t, cv2.TM_CCOEFF_NORMED)
    _, v, _, loc = cv2.minMaxLoc(r)
    if best is None or v > best[0]: best = (v, loc, w, h)
score, (bx, by), bw, bh = best
print(f"match score {score:.3f} box {bx},{by} {bw}x{bh} in {EW}x{EH}")

# ---- 2. upscale the extension 4x in tiles
dev = "cuda"
model = spandrel.ModelLoader().load_from_file(r"C:/Dev/models/RealESRGAN_x4plus.pth").to(dev).eval().half()
S = 4; tile = 384; pad = 24
up = np.zeros((EH * S, EW * S, 3), np.float32)
with torch.no_grad():
    for y in range(0, EH, tile):
        for x in range(0, EW, tile):
            x0, y0 = max(0, x - pad), max(0, y - pad); x1, y1 = min(EW, x + tile + pad), min(EH, y + tile + pad)
            t = torch.from_numpy(ext[y0:y1, x0:x1].copy()).permute(2, 0, 1)[None].to(dev).half()
            o = model(t).float().clamp(0, 1)[0].permute(1, 2, 0).cpu().numpy()
            ox, oy = (x - x0) * S, (y - y0) * S
            up[y * S:min(EH, y + tile) * S, x * S:min(EW, x + tile) * S] = o[oy:oy + (min(EH, y + tile) - y) * S, ox:ox + (min(EW, x + tile) - x) * S]
# upscalers over-sharpen fog; restore a little softness + matching film grain
up = cv2.GaussianBlur(up, (0, 0), 0.7)
UH, UW = up.shape[:2]

# ---- 3. paste the untouched reference
BX, BY, BW, BH = bx * S, by * S, bw * S, bh * S
refp = np.asarray(ref_full.resize((BW, BH), Image.LANCZOS)).astype(np.float32) / 255
# low-frequency seam correction: make the extension agree with the photo's tones (sky brightness, red glow) at the box,
# then let that correction fade smoothly outward — the light and fog continue past the photo's edges.
LW = 512; LH = int(round(LW * UH / UW)); k = LW / UW
lb = (int(BX * k), int(BY * k), int(round(BW * k)), int(round(BH * k)))
ext_s = cv2.resize(up, (LW, LH), interpolation=cv2.INTER_AREA)
ref_s = np.zeros_like(ext_s); m = np.zeros((LH, LW), np.float32)
ref_s[lb[1]:lb[1] + lb[3], lb[0]:lb[0] + lb[2]] = cv2.resize(refp, (lb[2], lb[3]), interpolation=cv2.INTER_AREA)
m[lb[1] + 2:lb[1] + lb[3] - 2, lb[0] + 2:lb[0] + lb[2] - 2] = 1
sig = 6
def lp(img, msk):
    num = cv2.GaussianBlur(img * msk[..., None], (0, 0), sig); den = cv2.GaussianBlur(msk, (0, 0), sig)[..., None]
    return num / np.maximum(den, 1e-4)
diff = (lp(ref_s, m) - cv2.GaussianBlur(ext_s, (0, 0), sig)) * m[..., None]
# push-pull extrapolation of the correction outside the box
known = m.copy(); field = diff.copy()
for _ in range(60):
    nb = cv2.GaussianBlur(field, (0, 0), 3); nk = cv2.GaussianBlur(known, (0, 0), 3)
    grow = (nk > 0.02) & (known < 0.5)
    field[grow] = (nb[grow] / nk[grow][..., None]); known[grow] = 1
dist = cv2.distanceTransform((1 - m).astype(np.uint8), cv2.DIST_L2, 5)
decay = np.exp(-(dist / (0.11 * LW)) ** 2)
corr = field * np.where(m > 0, 1.0, decay)[..., None]
up = np.clip(up + cv2.resize(corr, (UW, UH), interpolation=cv2.INTER_CUBIC), 0, 1)
feather = 160
alpha = np.ones((BH, BW), np.float32)
ramp = np.clip(np.minimum.reduce([np.arange(BW)[None, :].repeat(BH, 0), (BW - 1 - np.arange(BW))[None, :].repeat(BH, 0),
                                  np.arange(BH)[:, None].repeat(BW, 1), (BH - 1 - np.arange(BH))[:, None].repeat(BW, 1)]) / feather, 0, 1)
alpha = ramp * ramp * (3 - 2 * ramp)
up[BY:BY + BH, BX:BX + BW] = up[BY:BY + BH, BX:BX + BW] * (1 - alpha[..., None]) + refp * alpha[..., None]
# unify grain across the whole plate (the photo has fine luminance grain)
grain = np.random.default_rng(5).normal(0, 0.012, (UH, UW)).astype(np.float32)[..., None]
outside = 1 - np.pad(alpha, ((BY, UH - BY - BH), (BX, UW - BX - BW)))[..., None]
up = np.clip(up + grain * outside, 0, 1)
Image.fromarray((up * 255).astype(np.uint8)).save(f"{W}/plate_8k.png")
Image.fromarray((up * 255).astype(np.uint8)).resize((2048, 1152), Image.LANCZOS).save(f"{W}/plate_preview.jpg", quality=90)
open(f"{W}/plate_box.txt", "w").write(f"{BX} {BY} {BW} {BH} {UW} {UH}")
print("plate", UW, UH, "ref box", BX, BY, BW, BH)
