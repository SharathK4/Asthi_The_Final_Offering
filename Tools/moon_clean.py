"""Clean moon halo: the old moon_glow ring carried flame wisps (spark-like, against the no-sparks rule).
Rebuilds it as a smooth ring from the angular median of the original profile + a faint atmospheric halo.
python -I moon_clean.py   (backs up the original once to C:/Dev/work/backup/moon_glow_flame.png)
"""
import os, shutil, numpy as np, cv2
from PIL import Image
from scipy.ndimage import median_filter, gaussian_filter1d

A = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/World"
SRC = f"{A}/moon_glow.png"; BK = r"C:/Dev/work/backup/moon_glow_flame.png"
os.makedirs(os.path.dirname(BK), exist_ok=True)
if not os.path.exists(BK): shutil.copy(SRC, BK)
g = np.asarray(Image.open(BK).convert("RGB")).astype(np.float32) / 255
disc = np.asarray(Image.open(f"{A}/moon_disc.png")).astype(np.float32) / 255
N = g.shape[0]

# disc circle (fit on the clean lower-left boundary)
a = (disc[..., 3] > 0.5).astype(np.uint8)
cs, _ = cv2.findContours(a, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE); c = max(cs, key=len)[:, 0, :].astype(float)
sel = c[(c[:, 0] < c[:, 0].mean()) | (c[:, 1] > c[:, 1].mean())]
M = np.c_[2 * sel[:, 0], 2 * sel[:, 1], np.ones(len(sel))]; x = np.linalg.lstsq(M, (sel ** 2).sum(1), rcond=None)[0]
cx, cy = x[0], x[1]; R = float(np.sqrt(x[2] + cx * cx + cy * cy))

# polar resample: 720 angles x 512 radii
NA, NR = 720, 512
th = np.linspace(0, 2 * np.pi, NA, endpoint=False, dtype=np.float32); rr = np.arange(NR, dtype=np.float32)
mx = (cx + rr[None, :] * np.cos(th[:, None])).astype(np.float32); my = (cy + rr[None, :] * np.sin(th[:, None])).astype(np.float32)
pol = cv2.remap(g, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)          # (NA, NR, 3)
prof = np.median(pol, axis=0)                                                            # (NR, 3) flame-free radial profile
Ri = int(round(R))
ring = pol[:, Ri - 6:Ri + 7].mean(axis=(1, 2)); base = np.median(ring)
gain = median_filter(ring / max(base, 1e-4), size=91, mode="wrap")                       # reject wisps (narrow in angle)
gain = np.clip(gaussian_filter1d(gain, 18, mode="wrap"), 0.55, 1.5)

yy, xx = np.mgrid[:N, :N].astype(np.float32)
r = np.hypot(xx - cx, yy - cy); ang = (np.arctan2(yy - cy, xx - cx) % (2 * np.pi)) / (2 * np.pi) * NA
P = np.stack([np.interp(r.ravel(), rr, prof[:, k]).reshape(N, N) for k in range(3)], -1)
G = np.interp(ang.ravel(), np.arange(NA + 1), np.r_[gain, gain[0]]).reshape(N, N)
out = P * G[..., None]
halo = np.where(r > R, np.exp(-((r - R) / 70.0) ** 2), np.exp(-((r - R) / 18.0) ** 2)) * 0.07
out += halo[..., None] * np.array([0.62, 0.24, 0.12], np.float32)
edge = np.clip(np.minimum.reduce([xx, yy, N - 1 - xx, N - 1 - yy]) / 40.0, 0, 1)
out *= edge[..., None]
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(SRC)
print(f"circle c=({cx:.1f},{cy:.1f}) R={R:.1f}  ring base {base:.3f}  gain {gain.min():.2f}..{gain.max():.2f}  ->", SRC)
