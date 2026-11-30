"""Re-encode 16-bit reveal maps as RG8 (R = high byte, G = low byte) + export the title depth field as raw float32."""
import glob, numpy as np, struct
from PIL import Image
for p in glob.glob(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/*/*_reveal.png"):
    im = Image.open(p)
    a = np.asarray(im)
    if a.dtype != np.uint16 and im.mode not in ("I;16", "I"):
        print("skip (already encoded)", p); continue
    a = a.astype(np.uint32)
    rgba = np.dstack([(a >> 8).astype(np.uint8), (a & 255).astype(np.uint8), np.zeros_like(a, np.uint8), np.full_like(a, 255, np.uint8)])
    Image.fromarray(rgba, "RGBA").save(p); print("encoded", p, a.shape)
d = np.asarray(Image.open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Title/title_depth.png")).astype(np.float32) / 65535.0
with open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data/title_depth.bytes", "wb") as f:
    f.write(struct.pack("<ii", d.shape[1], d.shape[0])); f.write(d.astype("<f4").tobytes())
print("depth", d.shape, float(d.min()), float(d.max()))
