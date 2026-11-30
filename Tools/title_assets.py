"""ASTHI Title Screen asset generator.

Outputs (C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Title):
  title_albedo.png   6144x3456  painting with the baked lettering/ornaments removed (LaMa inpaint)
  title_masks.png    2048x1152  R=gold celestial lines (emissive)  G=crimson ribbons (flow)  B=clouds (drift)  A=waves (swell)
  title_reveal.png   2048x1152  16-bit reveal-time map, value = seconds / REVEAL_T  (choreography of the opening)
  title_depth.png    256x144    16-bit normalised disparity (1 = near) used to bake the diorama mesh
  title_lotus.png    lotus ornament extracted from the painting (RGBA)

Coordinates below are in the 1800x1013 preview space of the 13029x7333 original.
"""
import numpy as np, cv2, torch, json, os
from PIL import Image
Image.MAX_IMAGE_PIXELS = None

WORK = r"C:/Dev/work/title"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Title"
os.makedirs(OUT, exist_ok=True)
REVEAL_T = 20.0
PW, PH = 1800.0, 1013.0

def P(x, y):  # preview px -> normalised uv (v down)
    return np.array([x / PW, y / PH])

MOONS = [P(816.7, 102.7), P(851.7, 71.7), P(903.3, 60.0), P(952.3, 71.7), P(987.3, 102.7)]
MOON_R = 15 / PW
ECLIPSE = P(901.7, 160.0)
AXIS_U = 901.7 / PW
SUN = P(900.0, 668.0); SUN_R = 147 / PW
VAJRA = P(953.3, 611.7)
TEXT_BOX = (620, 700, 1180, 962)

def load(path):
    return np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0

# ---------------------------------------------------------------- 1. remove lettering
src8 = load(f"{WORK}/title_8192.png")
H8, W8 = src8.shape[:2]
s8 = W8 / PW
x0, y0, x1, y1 = [int(round(c * s8)) for c in TEXT_BOX]
crop = src8[y0:y1, x0:x1]
# rectangles (preview px) covering every baked letter / ornament, incl. their drop shadows
RECTS = [(708, 838, 1086, 906), (860, 912, 942, 949), (690, 922, 852, 940), (944, 922, 1110, 940),
         (755, 812, 1030, 824), (889, 805, 915, 831), (876, 760, 928, 799), (897, 733, 907, 812)]
mask = np.zeros(crop.shape[:2], np.uint8)
for (a0, b0, a1, b1) in RECTS:
    mask[int(round(b0 * s8)) - y0:int(round(b1 * s8)) - y0, int(round(a0 * s8)) - x0:int(round(a1 * s8)) - x0] = 255
mask = cv2.dilate(mask, np.ones((7, 7), np.uint8), iterations=2)
Image.fromarray(mask).save(f"{WORK}/dbg_text_mask.png")

# lotus ornament (keep a copy before removal)
lx0, ly0, lx1, ly1 = [int(round(c * s8)) for c in (878, 760, 926, 797)]
lot = src8[ly0:ly1, lx0:lx1]
lr, lg, lb = lot[..., 0], lot[..., 1], lot[..., 2]
llum = 0.3 * lr + 0.59 * lg + 0.11 * lb
la = np.clip((llum - 0.16) / 0.30, 0, 1) * np.clip((lg / (lr + 1e-4) - 0.42) / 0.15, 0, 1)
Image.fromarray((np.dstack([lot, la]) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/title_lotus.png")

# LaMa inpaint at 1/2 res of the 8192 crop, then paste back upscaled inside the mask only
lama = torch.jit.load(r"C:/Dev/models/big-lama.pt", map_location="cuda").eval()
def lama_inpaint(img, m):
    h, w = img.shape[:2]
    ph, pw = (8 - h % 8) % 8, (8 - w % 8) % 8
    im = np.pad(img, ((0, ph), (0, pw), (0, 0)), mode="reflect")
    mm = np.pad(m, ((0, ph), (0, pw)), mode="reflect")
    t = torch.from_numpy(im).permute(2, 0, 1)[None].cuda()
    tm = torch.from_numpy((mm > 127).astype(np.float32))[None, None].cuda()
    with torch.no_grad():
        o = lama(t, tm)
    return o[0].permute(1, 2, 0).cpu().numpy()[:h, :w]
half = cv2.resize(crop, (crop.shape[1] // 2, crop.shape[0] // 2), interpolation=cv2.INTER_AREA)
mhalf = cv2.resize(mask, (half.shape[1], half.shape[0]), interpolation=cv2.INTER_NEAREST)
inp = lama_inpaint(half, mhalf)
inp = np.clip(inp, 0, 1)
inp_up = cv2.resize(inp, (crop.shape[1], crop.shape[0]), interpolation=cv2.INTER_CUBIC)
# restore film grain inside the hole so it matches the painting
grain_src = crop - cv2.GaussianBlur(crop, (0, 0), 2.0)
rng = np.random.default_rng(7)
noise = rng.normal(0, 1, crop.shape[:2]).astype(np.float32)[..., None] * float(np.std(grain_src[mask < 10])) * 0.9
soft = cv2.GaussianBlur(mask.astype(np.float32) / 255, (0, 0), 3)[..., None]
crop_clean = crop * (1 - soft) + np.clip(inp_up + noise, 0, 1) * soft
clean8 = src8.copy(); clean8[y0:y1, x0:x1] = crop_clean
Image.fromarray((crop_clean * 255).astype(np.uint8)).save(f"{WORK}/dbg_text_clean.jpg", quality=90)

albedo = cv2.resize(clean8, (6144, 3456), interpolation=cv2.INTER_AREA)
Image.fromarray((np.clip(albedo, 0, 1) * 255).astype(np.uint8)).save(f"{OUT}/title_albedo.png", optimize=True)
print("albedo done")

# ---------------------------------------------------------------- 2. masks @2048x1152
MW, MH = 2048, 1152
a = cv2.resize(clean8, (MW, MH), interpolation=cv2.INTER_AREA)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
lum = 0.3 * r + 0.59 * g + 0.11 * b
mx = a.max(2); mn = a.min(2); sat = (mx - mn) / (mx + 1e-4)
uu, vv = np.meshgrid((np.arange(MW) + 0.5) / MW, (np.arange(MH) + 0.5) / MH)
asp = MW / MH

dep = np.asarray(Image.open(f"{WORK}/title_depth16.png")).astype(np.float32) / 65535
dep = cv2.resize(dep, (MW, MH), interpolation=cv2.INTER_CUBIC)
lo, hi = np.percentile(dep, 2), np.percentile(dep, 99.5)
dn = np.clip((dep - lo) / (hi - lo), 0, 1)

def poly_mask(pts):
    m = np.zeros((MH, MW), np.uint8)
    cv2.fillPoly(m, [np.array([[int(x / PW * MW), int(y / PH * MH)] for x, y in pts], np.int32)], 1)
    return m.astype(bool)
aque = poly_mask([(0, 370), (480, 595), (480, 712), (0, 712)]) | poly_mask([(1105, 645), (1105, 598), (1430, 445), (1800, 315), (1800, 725), (1105, 725)])
dadh_body = (((uu - 735 / PW) / (125 / PW)) ** 2 + ((vv - 455 / PH) / (150 / PH)) ** 2) < 1
def disc(c, rad, soft=0.4):
    d = np.hypot((uu - c[0]), (vv - c[1]) / asp)
    return np.clip(1 - (d - rad) / (rad * soft), 0, 1)
hp = lum - cv2.GaussianBlur(lum, (0, 0), 6)
bglum = cv2.GaussianBlur(lum, (0, 0), 12)
goldhue = (g > 0.42 * r) & (r > 0.25) & (b < 0.75 * g + 0.03)
sky = (vv < 0.62) & ~aque
# broad "sketch line" map (drives the early line-drawing reveal; includes Dadhichi's golden linework)
line = np.clip(hp / 0.06, 0, 1) * goldhue * sky * (dn < 0.42)
# narrow emissive map: only the saturated orange celestial diagram on dark sky + moons/eclipse/vajra
de0 = np.hypot(uu - ECLIPSE[0], (vv - ECLIPSE[1]) / asp)
dh = np.hypot(uu - 745 / PW, (vv - 418 / PH) / asp)
celestial = (de0 < 0.20) | ((dh > 140 / PW) & (dh < 190 / PW) & (vv < 0.55))
ratio = g / (r + 1e-4)
serp_head = (((uu - 1150 / PW) / (130 / PW)) ** 2 + ((vv - 300 / PH) / (95 / PH)) ** 2) < 1
diag = (sat > 0.42) & (ratio > 0.30) & (ratio < 0.85) & (bglum < 0.32) & celestial & ~dadh_body & ~serp_head
emis = np.clip(hp / 0.04, 0, 1) * diag
for m in MOONS:
    emis = np.maximum(emis, disc(m, MOON_R * 1.05) * np.clip((lum - 0.18) / 0.3, 0, 1))
emis = np.maximum(emis, disc(P(901.7, 150), 36 / PW) * np.clip((lum - 0.2) / 0.3, 0, 1))
emis = np.maximum(emis, disc(VAJRA, 14 / PW, 1.0) * np.clip((lum - 0.35) / 0.3, 0, 1))
emis = cv2.GaussianBlur(emis.astype(np.float32), (0, 0), 0.8)

keep_still = (aque | dadh_body).astype(np.float32)
keep_still = cv2.GaussianBlur(keep_still, (0, 0), 8)
red = np.clip((r - 1.6 * np.maximum(g, b)) / 0.18, 0, 1) * np.clip((r - 0.30) / 0.15, 0, 1)
red = red * (1 - disc(SUN, SUN_R * 1.04, 0.05))
red = cv2.GaussianBlur(red.astype(np.float32), (0, 0), 6) * (1 - keep_still)
cloud = np.clip((lum - 0.22) / 0.25, 0, 1) * np.clip((0.45 - sat) / 0.25, 0, 1) * ((vv > 0.25) & (vv < 0.78))
cloud = cv2.GaussianBlur(cloud.astype(np.float32), (0, 0), 10) * (1 - keep_still)
waves = (((uu < 0.40) | (uu > 0.62)) & (vv > 0.58) & (vv < 0.90)).astype(np.float32)
waves *= np.clip((dn - 0.30) / 0.15, 0, 1) * np.clip((0.85 - dn) / 0.15, 0, 1)
waves = cv2.GaussianBlur(waves, (0, 0), 14)
masks = np.dstack([emis, red, cloud, waves])
Image.fromarray((np.clip(masks, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/title_masks.png")
print("masks done")

# ---------------------------------------------------------------- 3. reveal-time choreography (seconds)
rng = np.random.default_rng(3)
def fbm(scale, octaves=4):
    acc = np.zeros((MH, MW), np.float32); amp = 1; tot = 0
    for o in range(octaves):
        n = rng.random((max(2, int(MH / scale * 2 ** o)), max(2, int(MW / scale * 2 ** o)))).astype(np.float32)
        acc += amp * cv2.resize(n, (MW, MH), interpolation=cv2.INTER_CUBIC); tot += amp; amp *= 0.5
    return acc / tot
nz = fbm(220)
nz = (nz - nz.min()) / (nz.max() - nz.min())

# body: the world condenses out of the dark, far -> near, with a smoky front
t = 9.0 + 4.4 * np.power(dn, 0.85) + 1.3 * (nz - 0.5)
# dadhichi + vritra breathe in a touch earlier than their depth implies (they are the "gods in the sky")
dadh = disc(P(760, 450), 150 / PW, 0.8); vrit = disc(P(1180, 300), 170 / PW, 0.8)
t = t - 0.8 * np.maximum(dadh, vrit)
# red sun ignites from its core outward, warrior silhouette appears against it
sund = np.hypot(uu - SUN[0], (vv - SUN[1]) / asp)
insun = sund < SUN_R
t = np.where(insun, np.minimum(t, 12.2 + 1.1 * (sund / SUN_R)), t)
# gold line work draws itself outward from the eclipse before the sky fills in
de = np.hypot(uu - ECLIPSE[0], (vv - ECLIPSE[1]) / asp)
tl = 6.4 + 3.2 * np.clip(de / 0.30, 0, 1) + 0.25 * (nz - 0.5)
isline = line > 0.25
t = np.where(isline, np.minimum(t, tl), t)
# eclipse corona
t = np.where(de < 60 / PW, np.minimum(t, 5.6 + 0.8 * de / (60 / PW)), t)
# celestial axis: draws top -> eclipse
axis = (np.abs(uu - AXIS_U) < 3.5 / PW) & (vv < ECLIPSE[1] + 0.02) & (lum > 0.12)
t = np.where(axis, np.minimum(t, 2.0 + 1.0 * vv / (ECLIPSE[1] + 0.02)), t)
# five moons, left -> right
for i, m in enumerate(MOONS):
    dm = np.hypot(uu - m[0], (vv - m[1]) / asp)
    t = np.where(dm < MOON_R * 1.35, np.minimum(t, 3.0 + 0.55 * i + 0.25 * dm / MOON_R), t)
# vajra ignites last
dv = np.hypot(uu - VAJRA[0], (vv - VAJRA[1]) / asp)
t = np.where(dv < 18 / PW, np.minimum(t, 13.6 + 0.3 * dv / (18 / PW)), t)
t = np.clip(t, 0, REVEAL_T)
Image.fromarray((t / REVEAL_T * 65535).astype(np.uint16)).save(f"{OUT}/title_reveal.png")
Image.fromarray((t / REVEAL_T * 255).astype(np.uint8)).save(f"{WORK}/dbg_reveal.png")
print("reveal done")

# ---------------------------------------------------------------- 4. depth for mesh (smoothed, edge preserving)
d8 = (dn * 255).astype(np.uint8)
d8 = cv2.bilateralFilter(d8, 9, 30, 9)
dsm = cv2.resize(d8.astype(np.float32) / 255, (256, 144), interpolation=cv2.INTER_AREA)
Image.fromarray((dsm * 65535).astype(np.uint16)).save(f"{OUT}/title_depth.png")

meta = {"revealT": REVEAL_T, "moons": [c for m in MOONS for c in m.tolist()], "eclipse": ECLIPSE.tolist(),
        "sun": SUN.tolist(), "sunR": SUN_R, "vajra": VAJRA.tolist(),
        "text": {"asthi": [716 / PW, 844 / PH, 1075 / PW, 898 / PH], "deva": [866 / PW, 919 / PH, 936 / PW, 943 / PH],
                 "lotus": [878 / PW, 760 / PH, 926 / PW, 797 / PH], "circle": [903 / PW, 818.5 / PH]}}
json.dump(meta, open(f"{OUT}/title_meta.json", "w"), indent=1)
print("all done")
