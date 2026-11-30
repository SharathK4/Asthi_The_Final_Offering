"""Faithful 2D preview of the Opening scene — no Unity rendering. Reproduces OpeningPlate.shader in numpy from the full-resolution
layers, driven by the timeline Unity's director logged (light, strike flashes, fade, gusts, subtitles), with the moon and subtitles.
python opening_preview.py  ->  C:/Dev/work/preview/Opening_frames/*.jpg  (+ mp4 assembled by the caller)
"""
import csv, os, math, numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
A = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art"
ONLY = {int(x) for x in os.environ["ASTHI_PREVIEW_ONLY"].split(",")} if os.environ.get("ASTHI_PREVIEW_ONLY") else None   # spot-check frames
OUT = r"C:/Dev/work/preview/Opening_frames" if ONLY is None else r"C:/Dev/work/preview/Opening_spot"
os.makedirs(OUT, exist_ok=True)
for f in os.listdir(OUT): os.remove(os.path.join(OUT, f))
AZ, EL = 174.0, 98.0
FW, FH = 1920, 1080
VIEW_W = 96.0                                     # horizontal field of the preview window (degrees)

def L(p, mode="RGB"): return np.asarray(Image.open(p).convert(mode)).astype(np.float32) / 255
plate = L(f"{A}/Opening/opening_plate.png"); unlit = L(f"{A}/Opening/opening_unlit.png")
PH, PW = plate.shape[:2]; ppd = PW / AZ
masks = cv2.resize(L(f"{A}/Opening/opening_masks.png", "RGBA"), (PW, PH), interpolation=cv2.INTER_LINEAR)
noise = L(f"{A}/World/noise_rgba.png", "RGBA")
disc = L(f"{A}/World/moon_disc.png", "RGBA"); glow = L(f"{A}/World/moon_glow.png")
subs = {os.path.basename(p)[4:-4]: L(p, "RGBA") for p in [os.path.join(f"{A}/Text", f) for f in os.listdir(f"{A}/Text") if f.startswith("sub_o") and f.endswith(".png")]}
rows = list(csv.DictReader(open(r"C:/Dev/work/preview/Opening_timeline.csv")))
MOON_AZ, MOON_EL = (0.37 - 0.5) * AZ, EL / 2 - 0.245 * EL

def sample_tile(ch, u, v):
    h, w = noise.shape[:2]
    return cv2.remap(noise[..., ch], ((u % 1.0) * w).astype(np.float32), ((v % 1.0) * h).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)

REST = np.array([0.0, -9.0])                      # resting gaze: kneeling figure slightly below centre, moon out of frame until looked for
def sub_el_for(g): return float(np.interp(g, [-60, -11, 8, 18, 90], [-76, -27, -27, 2, 74]))   # same map as OpeningDirector.SubElFor
center = REST.copy(); sub_alpha = {}; sub_el = sub_el_for(REST[1])
cur_sub = None; sa = 0.0
for i, r in enumerate(rows):
    t = float(r["t"]); light = float(r["light"]); flash = float(r["flash"]); fade = float(r["fade"]); gust = float(r["gust"]); st = int(r["state"])
    want = np.array([MOON_AZ, MOON_EL - 6]) if st == 3 else REST
    center += (want - center) * (1 - math.exp(-2.2 / 24))
    if ONLY is not None and i not in ONLY:        # advance the cheap state only
        s_ = r["sub"] or None
        sub_el += (sub_el_for(center[1]) - sub_el) * (1 - math.exp(-2.0 / 24))
        if s_ != cur_sub and s_ is not None: cur_sub = s_
        sa = min(1.0, sa + 2.5 / 24) if (s_ is not None) else max(0.0, sa - 2.5 / 24)
        continue
    vw = VIEW_W * ppd; vh = vw * FH / FW
    cx = (center[0] / AZ + 0.5) * PW; cy = (EL / 2 - center[1]) / EL * PH
    xs = np.linspace(cx - vw / 2, cx + vw / 2, FW, dtype=np.float32); ys = np.linspace(cy - vh / 2, cy + vh / 2, FH, dtype=np.float32)
    gx, gy = np.meshgrid(xs, ys)
    u = gx / PW; v = gy / PH                       # image-space uv (v down)
    m = cv2.remap(masks, gx, gy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    roll = 0.5 + 0.5 * np.sin(u * 7.0 - t * 0.55 + math.sin(t * 0.23) * 1.7)
    gg = np.clip(roll * roll * 0.6 + gust, 0, 1)
    nn = sample_tile(1, u * 9.0, (1 - v) * 2.0 + t * 0.03)
    sway = np.sin(u * 160.0 + t * (1.6 + 1.4 * gg) + nn * 6.2832) * 0.65 + np.sin(u * 37.0 + t * 0.9) * 0.35
    gx2 = gx + (sway * m[..., 2] * (0.00012 + 0.00055 * gg)) * PW
    lit = cv2.remap(plate, gx2, gy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    un = cv2.remap(unlit, gx2, gy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    extra = np.maximum(lit - un, 0); k = max(light, 0)
    col = un + (lit - un) * min(k, 1.0) + extra * (max(k - 1, 0) * 1.2 + flash)
    uu, vv = u, 1 - v
    f1 = sample_tile(0, uu * 1.8 + t * 0.006, vv * 1.2 + t * 0.0012); f2 = sample_tile(1, uu * 4.2 + t * 0.015, vv * 2.4 - t * 0.002)
    col += (m[..., 1] * ((f1 * 0.62 + f2 * 0.38) - 0.5))[..., None] * np.array([0.16, 0.16, 0.165])
    f3 = sample_tile(0, uu * 2.6 + t * 0.011, vv * 7.0)
    w3 = (m[..., 2] * np.clip((f3 - 0.48) * 2.0, 0, 1) * 0.16)[..., None]
    col = col * (1 - w3) + np.array([0.135, 0.135, 0.14]) * w3
    ex = np.minimum(u, 1 - u); ey = np.minimum(v, 1 - v)
    col *= (np.clip(ex / 0.07, 0, 1) ** 2 * (3 - 2 * np.clip(ex / 0.07, 0, 1)) * np.clip(ey / 0.06, 0, 1) ** 2 * (3 - 2 * np.clip(ey / 0.06, 0, 1)))[..., None]
    # moon (veiled), only once the world is visible
    if fade < 0.95:
        mx = (MOON_AZ - (center[0] - VIEW_W / 2)) / VIEW_W * FW; my = ((center[1] + VIEW_W * FH / FW / 2) - MOON_EL) / (VIEW_W * FH / FW) * FH
        size = int(5.4 / VIEW_W * FW * 1.0)
        if size > 8 and -size < mx < FW + size and -size < my < FH + size:
            d = cv2.resize(disc, (size, size)); g = cv2.resize(glow, (size, size)) * (0.35 * (1 + 1.2 * float(r["moonpulse"])))
            x0, y0 = int(mx - size / 2), int(my - size / 2)
            xa, ya, xb, yb = max(0, x0), max(0, y0), min(FW, x0 + size), min(FH, y0 + size)
            if xb > xa and yb > ya:
                dd = d[ya - y0:yb - y0, xa - x0:xb - x0]; gg2 = g[ya - y0:yb - y0, xa - x0:xb - x0]
                a = dd[..., 3:4] * 0.72
                region = col[ya:yb, xa:xb]
                col[ya:yb, xa:xb] = region * (1 - a) + dd[..., :3] * np.array([0.80, 0.82, 0.88]) * a + gg2 * np.array([0.85, 0.87, 0.92])
    col *= (1 - fade)
    # subtitles (lower centre, bone white, soft glow)
    s = r["sub"] or None
    sub_el += (sub_el_for(center[1]) - sub_el) * (1 - math.exp(-2.0 / 24))
    if s != cur_sub and s is not None: cur_sub = s
    sa = min(1.0, sa + 2.5 / 24) if (s is not None) else max(0.0, sa - 2.5 / 24)
    if cur_sub and sa > 0 and cur_sub in subs:
        tx = subs[cur_sub]; sc = 0.72
        tx = cv2.resize(tx, (int(tx.shape[1] * sc), int(tx.shape[0] * sc)), interpolation=cv2.INTER_AREA)
        th, tw = tx.shape[:2]; x0 = (FW - tw) // 2
        y0 = int(FH / 2 + (center[1] - sub_el) / (VIEW_W * FH / FW) * FH) - th // 2; y0 = min(max(y0, 10), FH - th - 10)
        cov = tx[..., 0:1] * sa * 0.9; gl = tx[..., 1:2] * sa * 0.18
        reg = col[y0:y0 + th, x0:x0 + tw]
        col[y0:y0 + th, x0:x0 + tw] = reg * (1 - cov) + np.array([0.93, 0.89, 0.82]) * cov + np.array([0.9, 0.3, 0.1]) * gl
    out = np.clip(col + (np.random.default_rng(i).random((FH, FW, 1)) - 0.5) / 255, 0, 1)
    Image.fromarray((out * 255).astype(np.uint8)).save(f"{OUT}/f_{i:05d}.jpg", quality=92)
    if i % 240 == 0: print("frame", i, "t", round(t, 1), "state", st, flush=True)
print("frames", len(rows))
