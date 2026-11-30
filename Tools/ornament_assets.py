"""Gold ornaments -> text-pack textures (B channel = distance from centre, so they draw outward)."""
import numpy as np, cv2
from PIL import Image, ImageDraw
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Text"
def pack(cov, name, sigma):
    h, w = cov.shape
    glow = cv2.GaussianBlur(cov, (0, 0), sigma); glow = np.clip(glow / max(glow.max(), 1e-4) * 1.2, 0, 1)
    xs = np.abs(np.linspace(-1, 1, w))[None, :].repeat(h, 0)
    img = np.dstack([cov, glow, xs, np.maximum(cov, glow)])
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/{name}.png"); print(name, w, h)
def canvas(w, h, ss=4):
    im = Image.new("L", (w * ss, h * ss), 0); return im, ImageDraw.Draw(im), ss
def done(im, w, h):
    return np.asarray(im.resize((w, h), Image.LANCZOS)).astype(np.float32) / 255
# lotus from the painting
lot = np.asarray(Image.open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Title/title_lotus.png")).astype(np.float32) / 255
a = lot[..., 3]; a = cv2.resize(a, (a.shape[1], a.shape[0])); a = np.pad(a, 24)
pack(np.clip(a * 1.3, 0, 1), "txt_lotus", 6)
# top ornament: line - circle(dot) - line
W, H = 2600, 160; im, d, s = canvas(W, H); cy = H // 2 * s; cx = W // 2 * s
def taper_line(x0, x1, y, th):
    n = 60
    for i in range(n):
        u0, u1 = i / n, (i + 1) / n
        tt = th * (0.25 + 0.75 * np.sin(np.pi * (u0 if x0 < x1 else 1 - u0)) ** 0.4) if False else th
        d.line([(x0 + (x1 - x0) * u0, y), (x0 + (x1 - x0) * u1, y)], fill=255, width=int(th))
taper_line(40 * s, cx - 70 * s, cy, 3 * s); taper_line(cx + 70 * s, (W - 40) * s, cy, 3 * s)
d.ellipse([cx - 48 * s, cy - 48 * s, cx + 48 * s, cy + 48 * s], outline=255, width=4 * s)
d.ellipse([cx - 12 * s, cy - 12 * s, cx + 12 * s, cy + 12 * s], fill=255)
for x in (40 * s, (W - 40) * s): d.ellipse([x - 7 * s, cy - 7 * s, x + 7 * s, cy + 7 * s], fill=255)
cov = done(im, W, H)
ramp = np.clip(1 - np.abs(np.linspace(-1, 1, W)) ** 6, 0, 1)[None, :]
pack(cov * (0.35 + 0.65 * ramp), "txt_orn_top", 5)
# bottom ornament: arrow-tipped lines flanking the Devanagari
W, H = 2600, 120; im, d, s = canvas(W, H); cy = H // 2 * s; cx = W // 2 * s
gap = 330 * s
d.line([(60 * s, cy), (cx - gap, cy)], fill=255, width=3 * s); d.line([(cx + gap, cy), ((W - 60) * s, cy)], fill=255, width=3 * s)
for x, sg in ((cx - gap, 1), (cx + gap, -1)):
    d.polygon([(x + sg * 2 * s, cy), (x - sg * 26 * s, cy - 11 * s), (x - sg * 18 * s, cy), (x - sg * 26 * s, cy + 11 * s)], fill=255)
for x in (60 * s, (W - 60) * s): d.ellipse([x - 6 * s, cy - 6 * s, x + 6 * s, cy + 6 * s], fill=255)
pack(done(im, W, H) * (0.35 + 0.65 * ramp[:, :W]), "txt_orn_bottom", 5)
# red underline bar (story labels)
W, H = 520, 64; im, d, s = canvas(W, H)
d.rounded_rectangle([20 * s, 26 * s, (W - 20) * s, 38 * s], radius=6 * s, fill=255)
pack(done(im, W, H), "txt_underline", 6)
