"""Opening scene — motion/light masks for the plate shader (1536x864 RGBA):
  R = lantern light mask (where the photo's light lives)   G = fog (drifting veils)   B = grass (sways)   A = sky
The kneeling figure, the staff and the fence are excluded from any motion — they must stay perfectly still.
"""
import struct, numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
A = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Opening"
D = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
MW, MH = 1536, 864
p = np.asarray(Image.open(f"{A}/opening_plate.png").convert("RGB").resize((MW, MH), Image.LANCZOS)).astype(np.float32) / 255
lm = np.asarray(Image.open(f"{A}/opening_lightmask.png").convert("L").resize((MW, MH), Image.BILINEAR)).astype(np.float32) / 255
raw = open(f"{D}/opening_depth.bytes", "rb").read(); dw, dh = struct.unpack("<ii", raw[:8])
depth = cv2.resize(np.frombuffer(raw[8:], "<f4").reshape(dh, dw), (MW, MH), interpolation=cv2.INTER_LINEAR)
r, g, b = p[..., 0], p[..., 1], p[..., 2]
lum = 0.3 * r + 0.59 * g + 0.11 * b
sat = (p.max(2) - p.min(2)) / (p.max(2) + 1e-4)
vv = (np.arange(MH)[:, None] + 0.5) / MH * np.ones((1, MW)); uu = (np.arange(MW)[None, :] + 0.5) / MW * np.ones((MH, 1))
el = 49 - vv * 98

def box(u0, v0, u1, v1, soft=6):
    m = np.zeros((MH, MW), np.float32); m[int(v0 * MH):int(v1 * MH), int(u0 * MW):int(u1 * MW)] = 1
    return cv2.GaussianBlur(m, (0, 0), soft)
still = np.clip(box(0.490, 0.640, 0.530, 0.735) + box(0.509, 0.415, 0.519, 0.66, 3) + box(0.497, 0.455, 0.531, 0.495, 3) + box(0.695, 0.505, 1.0, 0.70, 10), 0, 1)

fog = np.clip((depth - 9) / 20, 0, 1) * np.clip((lum - 0.08) / 0.12, 0, 1) * np.clip((0.35 - sat) / 0.2, 0, 1) * np.clip((el + 6) / 6, 0, 1)
fog = cv2.GaussianBlur(fog, (0, 0), 6) * (1 - still)
grass = np.clip((26 - depth) / 8, 0, 1) * np.clip((-el + 1) / 4, 0, 1) * (1 - still)
grass = cv2.GaussianBlur(grass, (0, 0), 4)
skym = np.clip((el - 8) / 12, 0, 1) * np.clip((depth - 40) / 20, 0, 1)
out = np.dstack([lm, fog, grass, skym])
Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{A}/opening_masks.png")
viz = np.concatenate([np.concatenate([lm, fog], 1), np.concatenate([grass, skym], 1)], 0)
Image.fromarray((viz * 255).astype(np.uint8)).resize((1536, 864)).save(r"C:/Dev/work/opening/dbg_masks.jpg", quality=88)
print("masks saved")
