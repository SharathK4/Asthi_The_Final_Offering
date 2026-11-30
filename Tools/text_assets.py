"""ASTHI typography -> "text pack" textures for the AsthiText shader.

Pack layout (RGBA8):  R = glyph coverage   G = soft glow (blurred coverage)   B = per-glyph order 0..1 (left->right)   A = max(R, G)
Shaping: HarfBuzz (correct Devanagari conjuncts/matras) + FreeType rasterisation.
"""
import json, os, numpy as np, cv2
import uharfbuzz as hb, freetype
from PIL import Image
from scipy import ndimage

F = r"C:/Dev/work/fonts"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Text"
STORY = r"C:/Dev/work/story"
os.makedirs(OUT, exist_ok=True)
CINZEL = f"{F}/Cinzel[wght].ttf"
CORM_I = f"{F}/CormorantGaramond-Italic[wght].ttf"
TIRO = f"{F}/TiroDevanagariSanskrit-Regular.ttf"

def shape(fontfile, text, px, wght=None, tracking_em=0.0):
    blob = hb.Blob.from_file_path(fontfile); face = hb.Face(blob); font = hb.Font(face)
    upem = face.upem; font.scale = (upem, upem)
    if wght is not None:
        try: font.set_variations({"wght": wght})
        except Exception: pass
    buf = hb.Buffer(); buf.add_str(text); buf.guess_segment_properties()
    hb.shape(font, buf, {"kern": True, "liga": True})
    ft = freetype.Face(fontfile); ft.set_pixel_sizes(0, px)
    if wght is not None:
        try:
            axes = ft.get_variation_info().axes
            ft.set_var_design_coords([wght if a.tag == "wght" else a.default for a in axes])
        except Exception: pass
    s = px / upem
    glyphs = []; pen = 0.0; cluster_idx = {}
    for info, pos in zip(buf.glyph_infos, buf.glyph_positions):
        ci = cluster_idx.setdefault(info.cluster, len(cluster_idx))
        glyphs.append((info.codepoint, pen + pos.x_offset * s, pos.y_offset * s, ci))
        pen += pos.x_advance * s
        if tracking_em and text[info.cluster:info.cluster + 1] != " ":
            pen += tracking_em * px
    asc = ft.size.ascender / 64.0; desc = -ft.size.descender / 64.0
    return ft, glyphs, pen, asc, desc, len(cluster_idx)

def render_line(fontfile, text, px, wght=None, tracking_em=0.0):
    ft, glyphs, width, asc, desc, n = shape(fontfile, text, px, wght, tracking_em)
    pad = int(px * 0.6)
    W = int(width + 2 * pad); H = int(asc + desc + 2 * pad)
    cov = np.zeros((H, W), np.float32); lab = np.zeros((H, W), np.int32)
    base = pad + asc
    for gid, x, yoff, ci in glyphs:
        ft.load_glyph(gid, freetype.FT_LOAD_RENDER | freetype.FT_LOAD_TARGET_NORMAL)
        g = ft.glyph; bm = g.bitmap
        if bm.width == 0 or bm.rows == 0: continue
        arr = np.array(bm.buffer, np.float32).reshape(bm.rows, bm.pitch)[:, :bm.width] / 255.0
        x0 = int(round(pad + x + g.bitmap_left)); y0 = int(round(base - yoff - g.bitmap_top))
        x1, y1 = x0 + bm.width, y0 + bm.rows
        cx0, cy0 = max(x0, 0), max(y0, 0); cx1, cy1 = min(x1, W), min(y1, H)
        sub = arr[cy0 - y0:cy1 - y0, cx0 - x0:cx1 - x0]
        cov[cy0:cy1, cx0:cx1] = np.maximum(cov[cy0:cy1, cx0:cx1], sub)
        lab[cy0:cy1, cx0:cx1][sub > 0.3] = ci + 1
    if text.strip() and n > 1:
        nonsp = [i for i, ch in enumerate(text) if ch != " "]
    return cov, lab, n

def pack(cov, lab, n, glow_sigma, name, trim=True):
    glow = cv2.GaussianBlur(cov, (0, 0), glow_sigma)
    glow = np.clip(glow / max(glow.max(), 1e-4) * 1.15, 0, 1)
    if lab.max() > 0:
        _, (iy, ix) = ndimage.distance_transform_edt(lab == 0, return_indices=True)
        near = lab[iy, ix]
        order = (near - 1) / max(lab.max() - 1, 1)
    else:
        order = np.zeros_like(cov)
    A = np.maximum(cov, glow)
    if trim:
        ys, xs = np.nonzero(A > 0.004)
        y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
        cov, glow, order, A = [c[y0:y1, x0:x1] for c in (cov, glow, order, A)]
    img = np.dstack([cov, glow, order, A])
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/{name}.png")
    h, w = cov.shape
    return {"name": name, "w": int(w), "h": int(h)}

def multiline(fontfile, lines, px, wght, tracking_em, leading=1.35):
    rendered = [render_line(fontfile, l, px, wght, tracking_em) for l in lines]
    W = max(r[0].shape[1] for r in rendered)
    step = int(px * leading)
    H = rendered[0][0].shape[0] + step * (len(lines) - 1)
    cov = np.zeros((H, W), np.float32); lab = np.zeros((H, W), np.int32); off = 0
    for i, (c, l, n) in enumerate(rendered):
        x = (W - c.shape[1]) // 2; y = i * step
        cov[y:y + c.shape[0], x:x + c.shape[1]] = np.maximum(cov[y:y + c.shape[0], x:x + c.shape[1]], c)
        l2 = np.where(l > 0, l + off, 0); off += l.max()
        region = lab[y:y + c.shape[0], x:x + c.shape[1]]
        lab[y:y + c.shape[0], x:x + c.shape[1]] = np.where(l2 > 0, l2, region)
    return cov, lab, off

INDEX = {}
def add(name, cov_lab_n, glow_sigma, aspect_from_capheight=None):
    cov, lab, n = cov_lab_n
    INDEX[name] = pack(cov, lab, n, glow_sigma, name)
    print(name, INDEX[name])

# ---------------- title group
add("txt_asthi", render_line(CINZEL, "ASTHI", 320, 520, 0.62), 16)
add("txt_deva", render_line(TIRO, "अस्थि", 210), 10)
add("txt_subtitle", render_line(CINZEL, "THE LAST OFFERING", 96, 450, 0.42), 6)
add("txt_prompt", render_line(CORM_I, "press any trigger to begin", 92, 500, 0.04), 6)

# ---------------- story
LINES = {
    "epigraph": ["Before time began to fade, the rivers flowed freely,", "and life thrived beneath the heavens."],
    "drought": ["From the depths of the unknown, Vritra rose to imprison the waters.", "Rivers vanished. The earth cracked. Darkness consumed the land."],
    "dadhichi": ["As hope began to vanish, the gods sought a weapon", "powerful enough to defeat him."],
    "giving": ["Their answer lay in the ultimate sacrifice", "of Sage Dadhichi."],
    "forge": ["His sacred bones became", "the foundation of a divine weapon."],
    "vritra": ["Yet the battle was far from over.", "Vritra remained, guarding the waters."],
    "river": ["Sealed for ages, an ancient temple holds the power", "to set the waters free."],
    "tagline": ["The world awaits its final awakening."],
}
for k, lines in LINES.items():
    add(f"txt_line_{k}", multiline(CORM_I, lines, 88, 500, 0.02, 1.32), 5)

# ---------------- reference labels (extracted from the story grid) -> pack with per-letter order
for n in ["drought", "dadhichi", "giving", "forge", "vritra", "river"]:
    im = np.asarray(Image.open(f"{STORY}/label_{n}.png")).astype(np.float32) / 255
    cov = im[..., 3]
    if n == "dadhichi":  # drop the beard strands that sit right of the word
        colsum = (cov > 0.4).sum(0); filled = np.nonzero(colsum > 0)[0]
        gaps = np.nonzero(np.diff(filled) > 120)[0]
        if len(gaps): cov[:, filled[gaps[0]] + 40:] = 0
    lbl, k = ndimage.label(cov > 0.35, structure=np.ones((3, 3)))
    # merge components into letters by x-centroid order
    cents = ndimage.center_of_mass(np.ones_like(cov), lbl, range(1, k + 1))
    sizes = ndimage.sum(np.ones_like(cov), lbl, range(1, k + 1))
    keep = [i + 1 for i in range(k) if sizes[i] > 60]
    order = sorted(keep, key=lambda i: cents[i - 1][1])
    lab = np.zeros(cov.shape, np.int32)
    for rank, i in enumerate(order): lab[lbl == i] = rank + 1
    pad = 40
    cov = np.pad(cov, pad); lab = np.pad(lab, pad)
    INDEX[f"txt_label_{n}"] = pack(cov, lab, len(order), 6, f"txt_label_{n}")
    print(n, INDEX[f"txt_label_{n}"])

json.dump(INDEX, open(f"{OUT}/text_index.json", "w"), indent=1)
print("done")
