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


SUBS = {
 "om1": "Before time began to fade... the rivers ran free.",
 "om2": "Then the serpent came. And the world... went dry.",
 "om3": "The gods had nothing left to give.",
 "om4": "So one man... gave everything.",
 "om5": "His bones became the weapon. His silence... became a prayer.",
 "om6": "And now... the last offering...",
 "om7": "...is you.",
 "og1": "Your lantern sleeps.",
 "og2": "Bring your hands together. Strike the stones.",
 "og3": "Again.",
 "og4": "Harder... let it catch.",
 "og5": "There.",
 "og6": "Hold it in your left hand... and never let it die.",
 "og7": "Now look up. Find the moon.",
 "og8": "The moon is your only clock. When it touches the earth... the night is lost.",
 "og9": "Rise.",
 "oj1": "The shrine of the first offering.",
 "oj2": "Leave your staff here. It will keep this place... until you return.",
 "oj3": "Below... a garden that has swallowed every pilgrim before you.",
 "oj4": "When you are lost... follow the golden ones. They will not wait for you.",
 "oj5": "Do not trust your eyes.",
 "oj6": "The first gate opens... for those who do not look back.",
 "ch2": "II  ·  Escape the River",
 "on1": "The moon... is sinking.",
 "on2": "Hurry.",
 "ol1": "The night... is lost.",
}
def wrap(text, n=44):
    words, lines, cur = text.split(), [], ""
    for w in words:
        if len(cur) + len(w) + 1 > n and cur: lines.append(cur); cur = w
        else: cur = (cur + " " + w).strip()
    lines.append(cur); return lines
for k, t in SUBS.items():
    add("sub_" + k, multiline(CORM_I, wrap(t), 84, 520, 0.02, 1.3), 5)
json.dump(INDEX, open(f"{OUT}/text_index3.json", "w"), indent=1)
print("subs done", len(INDEX))
