"""Opening scene — step 3: final plate -> VR layers.
  opening_unlit.png    6144x3456  the meadow before the lantern wakes (red light removed)
  opening_light.png    6144x3456  the lantern's light alone (plate - unlit), added back in-game by the flame energy
  Resources/Data/opening_depth.bytes   distance field (metres) for the displaced dome
Dome mapping: az -87..+87 deg, el -49..+49 deg (equal-angle), viewer eye height 1.6 m.
"""
import struct, numpy as np, cv2, torch
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
W = r"C:/Dev/work/opening"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Opening"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
import os; os.makedirs(OUT, exist_ok=True)
AZ, EL, EYE = 174.0, 98.0, 1.6

plate = np.asarray(Image.open(f"{W}/plate_8k.png").convert("RGB")).astype(np.float32) / 255
H8, W8 = plate.shape[:2]
BX, BY, BW, BH, _, _ = [int(v) for v in open(f"{W}/plate_box.txt").read().split()]

# ---- 1. smooth the extension's sky brightness step (outside the photo only)
inbox = np.zeros((H8, W8), np.float32); inbox[BY:BY + BH, BX:BX + BW] = 1
inbox = cv2.GaussianBlur(inbox, (0, 0), 120)
sky = np.clip(1.0 - (np.arange(H8) / H8 - 0.30) / 0.15, 0, 1)[:, None]
s = 8
small = cv2.resize(plate, (W8 // s, H8 // s), interpolation=cv2.INTER_AREA)
lf1 = cv2.resize(cv2.GaussianBlur(small, (0, 0), 14), (W8, H8), interpolation=cv2.INTER_CUBIC)
lf2 = cv2.resize(cv2.GaussianBlur(small, (0, 0), 70), (W8, H8), interpolation=cv2.INTER_CUBIC)
wsky = (sky * (1 - inbox))[..., None] * 0.85
plate = np.clip(plate + (lf2 - lf1) * wsky, 0, 1)

# ---- 2. working resolution for the headset (35 px/deg; Quest 3S shows ~20)
TW, TH = 6144, 3456
p = cv2.resize(plate, (TW, TH), interpolation=cv2.INTER_AREA)
Image.fromarray((p * 255).astype(np.uint8)).save(f"{OUT}/opening_plate.png")

# ---- 3. light separation. Outside the lantern the scene is near-neutral grey, so blue tracks the base illumination;
#         the lantern adds mostly red (and some green in its hot core).
r, g, b = p[..., 0], p[..., 1], p[..., 2]
neutral = np.array([1.035, 1.0, 0.985], np.float32)     # the photo's own grey cast
lum = 0.3 * r + 0.59 * g + 0.11 * b
redness = np.clip((r - np.maximum(g, b)) / 0.06, 0, 1)
M = cv2.GaussianBlur(cv2.dilate(redness, np.ones((9, 9), np.uint8)), (0, 0), 30)
M = np.clip(M * 1.6, 0, 1)                                  # where the lantern's light lives
# ambient (fog-lit) brightness at grass scale, filled into the glow from the surrounding unlit meadow
sc = 6
ls = cv2.resize(lum, (TW // sc, TH // sc), interpolation=cv2.INTER_AREA)
ms = cv2.resize((M < 0.15).astype(np.float32), (TW // sc, TH // sc), interpolation=cv2.INTER_AREA)
amb = cv2.GaussianBlur(ls * ms, (0, 0), 3) / np.maximum(cv2.GaussianBlur(ms, (0, 0), 3), 1e-4)
known = (cv2.GaussianBlur(ms, (0, 0), 3) > 0.3).astype(np.float32); field = amb * known
for _ in range(120):
    nb = cv2.GaussianBlur(field, (0, 0), 4); nk = cv2.GaussianBlur(known, (0, 0), 4)
    grow = (nk > 0.02) & (known < 0.5); field[grow] = nb[grow] / nk[grow]; known[grow] = 1
amb_full = cv2.resize(cv2.GaussianBlur(field, (0, 0), 2), (TW, TH), interpolation=cv2.INTER_CUBIC)
# keep every pixel's own structure: neutral grey of the photo, dimmed by a smooth gain so the local brightness
# matches the fog-lit meadow around the glow (the black silhouette stays black, the grass keeps its texture)
lumLF = cv2.resize(cv2.GaussianBlur(ls, (0, 0), 10), (TW, TH), interpolation=cv2.INTER_CUBIC)
ambLF = cv2.resize(cv2.GaussianBlur(field, (0, 0), 10), (TW, TH), interpolation=cv2.INTER_CUBIC)
gain = np.clip(ambLF / np.maximum(lumLF, 1e-3), 0.18, 1.0)
grey = (0.2 * r + 0.45 * g + 0.35 * b)
unlit_glow = (grey * gain * 1.05)[..., None] * neutral[None, None, :]
unlit = np.clip(p * (1 - M[..., None]) + unlit_glow * M[..., None], 0, 1)
Image.fromarray((unlit * 255).astype(np.uint8)).save(f"{OUT}/opening_unlit.png")
Image.fromarray((M * 255).astype(np.uint8)).save(f"{OUT}/opening_lightmask.png")
light = np.clip(p - unlit, 0, 1)
print("glow area", float(M.mean()))

# ---- 4. depth: Depth Anything V2 calibrated to the real ground plane
from transformers import pipeline
import sys
if len(sys.argv) > 1 and sys.argv[1] == "nodepth":
    Image.fromarray((unlit * 255).astype(np.uint8)).resize((2048, 1152), Image.LANCZOS).save(f"{W}/dbg_unlit.jpg", quality=90); raise SystemExit
pipe = pipeline("depth-estimation", model="depth-anything/Depth-Anything-V2-Large-hf", device=0, dtype=torch.float16)
pipe.image_processor.size = {"height": 868, "width": 1540}
img = Image.fromarray((p * 255).astype(np.uint8)).resize((1540, 866), Image.LANCZOS)
d = pipe(img)["predicted_depth"].squeeze().float().cpu().numpy()
DW, DH = 256, 144
d = cv2.resize(d, (DW, DH), interpolation=cv2.INTER_AREA)
d = (d - np.percentile(d, 1)) / (np.percentile(d, 99.5) - np.percentile(d, 1)); d = np.clip(d, 0, 1)
el = (EL / 2 - (np.arange(DH) + 0.5) / DH * EL)[:, None].repeat(DW, 1)
ground = np.where(el < -1.5, EYE / np.sin(np.radians(np.clip(-el, 1.5, 89))), np.nan)
# fit 1/r = a + b*d on clear ground (lower part, away from the figure)
uu = ((np.arange(DW) + 0.5) / DW)[None, :].repeat(DH, 0)
fig = (np.abs(uu - 0.505) < 0.07) & (el > -25) & (el < -5)
fitm = (el < -8) & ~fig & np.isfinite(ground)
A = np.stack([np.ones(fitm.sum()), d[fitm]], 1); y = 1.0 / ground[fitm]
a, bb = np.linalg.lstsq(A, y, rcond=None)[0]
r = 1.0 / np.clip(a + bb * d, 1 / 90.0, 1 / 1.4)
r = np.where(np.isfinite(ground), np.minimum(r, ground * 1.15), r)     # never below the ground plane
r = np.clip(cv2.bilateralFilter(r.astype(np.float32), 7, 3.0, 5), 1.4, 90)
print("depth fit a,b", round(float(a), 4), round(float(bb), 4), "figure dist", float(np.median(r[fig])), "sky dist", float(np.median(r[el > 20])))
with open(f"{DATA}/opening_depth.bytes", "wb") as f:
    f.write(struct.pack("<ii", DW, DH)); f.write(r.astype("<f4").tobytes())
Image.fromarray((np.clip(1 - r / 40, 0, 1) * 255).astype(np.uint8)).resize((1024, 576)).save(f"{W}/dbg_depth.png")
Image.fromarray((unlit * 255).astype(np.uint8)).resize((2048, 1152), Image.LANCZOS).save(f"{W}/dbg_unlit.jpg", quality=90)
Image.fromarray((np.clip(light * 2, 0, 1) * 255).astype(np.uint8)).resize((2048, 1152), Image.LANCZOS).save(f"{W}/dbg_light.jpg", quality=90)
Image.fromarray((p * 255).astype(np.uint8)).resize((2048, 1152), Image.LANCZOS).save(f"{W}/dbg_plate.jpg", quality=90)
print("done")
