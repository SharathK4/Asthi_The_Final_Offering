"""Story grid -> 6 clean panels (labels removed) + extracted label alpha textures."""
import numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
SRC = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/References/Story_Line_Animation/image 17.png"
OUT = r"C:/Dev/work/story"
NAMES = ["drought", "dadhichi", "giving", "forge", "vritra", "river"]
im = Image.open(SRC).convert("RGB"); W, H = im.size
xs = [0, 4869, 9729, W]; ys = [0, H // 2, H]
for i, n in enumerate(NAMES):
    r, c = divmod(i, 3)
    p = np.asarray(im.crop((xs[c], ys[r], xs[c + 1], ys[r + 1]))).copy()
    h, w = p.shape[:2]
    cx = w // 2
    # label text band and underline band (panel-local, measured from the grid)
    ty0, ty1 = 3040, 3290
    uy0, uy1 = 3360, 3460
    tx0, tx1 = cx - 1450, cx + 1450
    f = p.astype(np.float32) / 255
    mx = f.max(2); mn = f.min(2)
    textmask = np.zeros((h, w), np.uint8)
    sub = (mx[ty0:ty1, tx0:tx1] > 0.33) & ((mx - mn)[ty0:ty1, tx0:tx1] < 0.25)
    textmask[ty0:ty1, tx0:tx1] = sub * 255
    redm = (f[..., 0] > 0.30) & (f[..., 0] > 2.2 * f[..., 1])
    ul = np.zeros((h, w), np.uint8); ul[uy0:uy1, cx - 400:cx + 400] = redm[uy0:uy1, cx - 400:cx + 400] * 255
    # label alpha texture (text only), tight crop
    lab = f[ty0:ty1, tx0:tx1].max(2)
    cols = np.nonzero((sub).sum(0) > 2)[0]; rows = np.nonzero((sub).sum(1) > 2)[0]
    if len(cols) and len(rows):
        x0, x1 = max(cols.min() - 30, 0), min(cols.max() + 30, tx1 - tx0); y0, y1 = max(rows.min() - 30, 0), min(rows.max() + 30, ty1 - ty0)
        a = np.clip((lab[y0:y1, x0:x1] - 0.10) / 0.75, 0, 1) ** 0.9
        rgba = np.dstack([np.full_like(a, 0.93), np.full_like(a, 0.89), np.full_like(a, 0.82), a])
        Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").save(f"{OUT}/label_{n}.png")
        uyr = np.nonzero(ul.sum(1) > 0)[0]; uxr = np.nonzero(ul.sum(0) > 0)[0]
        print(n, "label box", (tx0 + x0, ty0 + y0, tx0 + x1, ty0 + y1), "size", (x1 - x0, y1 - y0),
              "underline", (uxr.min(), uyr.min(), uxr.max(), uyr.max()) if len(uyr) else None)
    m = cv2.dilate(np.maximum(textmask, ul), np.ones((9, 9), np.uint8), iterations=2)
    clean = cv2.inpaint(cv2.cvtColor(p, cv2.COLOR_RGB2BGR), m, 12, cv2.INPAINT_TELEA)
    clean = cv2.cvtColor(clean, cv2.COLOR_BGR2RGB)
    Image.fromarray(clean).save(f"{OUT}/{n}_clean_full.png")
    Image.fromarray(clean).resize((w // 6, h // 6), Image.LANCZOS).save(f"{OUT}/{n}_clean_small.jpg", quality=85)
    print(n, "panel", (w, h))
