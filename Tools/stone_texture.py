"""ASTHI — procedural seamless stone for the boss dais: fitted granite slabs, frost in the joints and cracks, a dusting of snow.
Everything periodic (FFT-filtered noise, toroidal Voronoi) so it tiles. -> Art/Boss/stone_albedo.png, stone_normal.png"""
import numpy as np
from PIL import Image
N = 1024; rng = np.random.default_rng(31)
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Boss"
fy = np.fft.fftfreq(N)[:, None]; fx = np.fft.fftfreq(N)[None, :]; fr = np.sqrt(fx * fx + fy * fy); fr[0, 0] = 1
def fbm(beta, lo=0.0, hi=1.0):
    w = np.fft.fft2(rng.standard_normal((N, N)))
    amp = fr ** (-beta / 2); amp[(fr < lo) | (fr > hi)] = 0; amp[0, 0] = 0
    x = np.real(np.fft.ifft2(w * amp)); return (x - x.mean()) / (x.std() + 1e-9)
# slabs: toroidal Voronoi on a jittered 5x5 grid (wrap distances)
G = 5; pts = [((i + 0.2 + 0.6 * rng.random()) / G, (j + 0.2 + 0.6 * rng.random()) / G) for i in range(G) for j in range(G)]
yy, xx = np.mgrid[0:N, 0:N] / N
warp = fbm(3.2, hi=0.02) * 0.012
d1 = np.full((N, N), 9.0); d2 = np.full((N, N), 9.0); cid = np.zeros((N, N), int)
for k, (px, py) in enumerate(pts):
    dx = np.abs(xx + warp - px); dx = np.minimum(dx, 1 - dx); dy = np.abs(yy - warp - py); dy = np.minimum(dy, 1 - dy)
    d = np.maximum(dx, dy) * 0.6 + np.sqrt(dx * dx + dy * dy) * 0.4          # squarish fitted slabs
    m = d < d1; d2 = np.where(m, d1, np.minimum(d2, d)); cid = np.where(m, k, cid); d1 = np.minimum(d1, d)
edge = d2 - d1
joint = np.clip(1 - edge / 0.006, 0, 1) ** 1.5
tone = np.array([rng.normal(0, 0.06) for _ in pts])[cid]
big = fbm(2.6, hi=0.05); mid = fbm(2.0, lo=0.01, hi=0.2); fine = fbm(1.0, lo=0.1)
cr = np.abs(fbm(2.4, lo=0.004, hi=0.06)); crack = np.clip(1 - cr / 0.05, 0, 1) ** 3 * (big > 0.2)
height = 0.55 - joint * 0.25 - crack * 0.08 + mid * 0.04 + fine * 0.012 + tone * 0.3 - np.clip(1 - edge / 0.02, 0, 1) * 0.06
speck = (fine > 2.1) * 0.08 - (fine < -2.2) * 0.06
base = 0.085 + 0.02 * big + 0.015 * mid + tone * 0.35 + speck * 0.3
alb = np.stack([base * 0.92, base * 0.97, base * 1.06], -1)
frost = np.clip(joint * 0.22 + crack * 0.15, 0, 1) * (0.6 + 0.4 * np.clip(fbm(2.2, hi=0.1) + 0.5, 0, 1))
snow = np.clip((fbm(2.8, hi=0.03) * 0.6 + mid * 0.25 - 0.55) * 2.5, 0, 1) * 0.3
white = np.array([0.78, 0.82, 0.86])
alb = alb * (1 - frost[..., None]) + white * frost[..., None]
alb = alb * (1 - snow[..., None]) + white * 0.95 * snow[..., None]
alb = np.clip(alb, 0, 1) ** (1 / 2.2)
Image.fromarray((alb * 255).astype(np.uint8)).save(f"{OUT}/stone_albedo.png")
h = height * 3.0
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * N / 64; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * N / 64
nrm = np.stack([-gx, gy, np.ones_like(h)], -1); nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
Image.fromarray(((nrm * 0.5 + 0.5) * 255).astype(np.uint8)).save(f"{OUT}/stone_normal.png")
print("stone done")
