"""ASTHI Story Line asset generator — panels + light-reveal choreography maps.

For every panel:
  story_<name>.png          2560x1600 albedo (label band cropped away, 1.6:1)
  story_<name>_reveal.png   1280x800 16-bit, value = panel-local seconds / REVEAL_T (when light reaches each pixel)
  story_meta.json           key points (uv, v down) for dynamic lights, particles and 3D sound
Reveal times are authored against the reference song's bar grid (see Docs/PROJECT_BIBLE.md, Story timeline).
"""
import numpy as np, cv2, json, os
from PIL import Image
from skimage.graph import MCP_Geometric
Image.MAX_IMAGE_PIXELS = None

WORK = r"C:/Dev/work/story"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Story"
os.makedirs(OUT, exist_ok=True)
REVEAL_T = 16.0
MW, MH = 1280, 800
ASP = MW / MH
uu, vv = np.meshgrid((np.arange(MW) + 0.5) / MW, (np.arange(MH) + 0.5) / MH)
rng = np.random.default_rng(11)

def fbm(scale, octaves=4):
    acc = np.zeros((MH, MW), np.float32); amp = 1; tot = 0
    for o in range(octaves):
        n = rng.random((max(2, int(MH / scale * 2 ** o)), max(2, int(MW / scale * 2 ** o)))).astype(np.float32)
        acc += amp * cv2.resize(n, (MW, MH), interpolation=cv2.INTER_CUBIC); tot += amp; amp *= 0.5
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min())

def dist(p):  # aspect-correct distance in u units
    return np.hypot(uu - p[0], (vv - p[1]) / ASP)

def geodesic(cost, seeds):
    m = MCP_Geometric(cost.astype(np.float64))
    starts = [(int(np.clip(s[1] * MH, 0, MH - 1)), int(np.clip(s[0] * MW, 0, MW - 1))) for s in seeds]
    cum, _ = m.find_costs(starts)
    return cum.astype(np.float32)

def norm_on(x, mask, pct=97):
    ref = np.percentile(x[mask], pct) if mask.sum() > 50 else x.max()
    return np.clip(x / ref, 0, 1.6)

def features(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    mx = a.max(2); mn = a.min(2); sat = (mx - mn) / (mx + 1e-4)
    red = np.clip((r - 1.7 * np.maximum(g, b)) / 0.15, 0, 1) * np.clip((r - 0.22) / 0.15, 0, 1)
    white = np.clip((lum - 0.30) / 0.25, 0, 1) * np.clip((0.40 - sat) / 0.2, 0, 1)
    return lum, red, white

META = {}

def panel(name, build):
    full = Image.open(f"{WORK}/{name}_clean_full.png").convert("RGB")
    w, h = full.size
    full = full.crop((0, 0, w, int(round(w / 1.6))))
    full.resize((2560, 1600), Image.LANCZOS).save(f"{OUT}/story_{name}.png", optimize=True)
    a = np.asarray(full.resize((MW, MH), Image.LANCZOS)).astype(np.float32) / 255
    lum, red, white = features(a)
    t, meta = build(a, lum, red, white)
    t = cv2.GaussianBlur(t.astype(np.float32), (0, 0), 1.2)
    t = np.clip(t, 0, REVEAL_T)
    Image.fromarray((t / REVEAL_T * 65535).astype(np.uint16)).save(f"{OUT}/story_{name}_reveal.png")
    Image.fromarray((t / REVEAL_T * 255).astype(np.uint8)).resize((640, 400)).save(f"{WORK}/dbg_reveal_{name}.png")
    META[name] = meta
    print(name, "reveal range", float(t.min()), float(t.max()))

# 1. THE DROUGHT — the red sun ignites, then its light rakes across ruins and the procession (right -> left)
def drought(a, lum, red, white):
    sun = (0.765, 0.40); R = 0.21
    nz = fbm(90)
    t = np.full((MH, MW), 7.0, np.float32)
    ds = dist(sun)
    t = np.minimum(t, np.where(ds < R * 1.05, 0.15 + 1.1 * (ds / R) ** 1.3, 99))
    d = np.array([-0.93, 0.36]); d /= np.linalg.norm(d)
    proj = (uu - sun[0]) * d[0] + (vv - sun[1]) / ASP * d[1]
    wedge = 1.0 + 3.6 * np.clip(proj / 0.80, 0, 1.2) + 0.45 * (nz - 0.5)
    t = np.minimum(t, wedge)
    t = np.where(red > 0.4, np.minimum(t, 2.4 + 0.8 * nz), t)       # cracked red earth glows
    return t, {"sun": sun, "light_dir": d.tolist(), "focus": [0.35, 0.62]}

# 2. DADHICHI — the tilak wakes first, a pool of light opens over his face, the shaft finds beard and hair, the robe burns red
def dadhichi(a, lum, red, white):
    tilak = (0.545, 0.17); eye = (0.55, 0.33)
    nz = fbm(70)
    t = np.full((MH, MW), 6.5, np.float32)
    t = np.minimum(t, np.where(dist(tilak) < 0.03, 0.05 + 6 * dist(tilak), 99))
    t = np.minimum(t, 0.35 + 2.6 * np.clip(dist(eye) / 0.42, 0, 1.4) ** 1.15 + 0.5 * (nz - 0.5))
    cost = 1.0 - 0.9 * white
    g = geodesic(cost, [eye, (0.62, 0.55)])
    t = np.where(white > 0.3, np.minimum(t, 1.2 + 3.0 * norm_on(g, white > 0.3)), t)
    t = np.where(red > 0.3, np.minimum(t, 3.4 + 1.2 * nz), t)
    return t, {"tilak": tilak, "eye": eye, "focus": eye}

# 3. THE GIVING — the ribbon of blood flows left -> right; the living hand warms, then the bone hand answers
def giving(a, lum, red, white):
    hand = (0.30, 0.40); bone = (0.68, 0.42)
    nz = fbm(70)
    t = np.full((MH, MW), 6.0, np.float32)
    g = geodesic(1.0 - 0.94 * red, [(0.0, 0.66), (0.0, 0.80)])
    t = np.where(red > 0.25, np.minimum(t, 0.1 + 3.6 * norm_on(g, red > 0.25)), t)
    t = np.minimum(t, 0.7 + 1.7 * np.clip(dist(hand) / 0.26, 0, 1.6) + 0.4 * (nz - 0.5))
    t = np.minimum(t, 2.3 + 1.6 * np.clip(dist(bone) / 0.26, 0, 1.6) + 0.4 * (nz - 0.5))
    return t, {"hand": hand, "bone": bone, "focus": [0.5, 0.45]}

# 4. THE FORGE — mostly lit by strobe flashes (shader); sparks persist; after the 3rd strike the anvil glow holds the image
def forge(a, lum, red, white):
    anvil = (0.62, 0.80); face = (0.52, 0.30)
    nz = fbm(60)
    t = np.full((MH, MW), 7.5, np.float32)
    sparks = (red > 0.35) | ((white > 0.6) & (dist(anvil) < 0.12))
    t = np.where(sparks, np.minimum(t, 0.05 + 0.5 * dist(anvil) / 0.4), t)
    t = np.minimum(t, 4.15 + 2.3 * np.clip(dist(anvil) / 0.55, 0, 1.5) ** 1.2 + 0.5 * (nz - 0.5))
    return t, {"anvil": anvil, "face": face, "focus": [0.56, 0.55], "flashes": [0.0, 1.37, 2.74], "glow_at": 4.09}

# 5. VRITRA — light slithers along the coils from the tail to the jaws; lightning reveals the warrior
def vritra(a, lum, red, white):
    tail = (0.0, 0.34); vajra = (0.405, 0.48); warrior = (0.24, 0.72)
    nz = fbm(70)
    t = np.full((MH, MW), 6.4, np.float32)
    body = red > 0.25
    g = geodesic(1.0 - 0.95 * red, [tail])
    t = np.where(body, np.minimum(t, 0.1 + 3.6 * norm_on(g, body)), t)
    t = np.minimum(t, 4.09 + 1.6 * np.clip(dist(vajra) / 0.5, 0, 1.4) + 0.4 * (nz - 0.5))
    t = np.where(dist(vajra) < 0.02, 4.0, t)
    return t, {"tail": tail, "vajra": vajra, "warrior": warrior, "head": [0.48, 0.22], "focus": [0.5, 0.4], "lightning": 4.09}

# 6. THE FIRST RIVER — dawn on the ridges, then water runs from the far source to your feet
def river(a, lum, red, white):
    src = (0.52, 0.47)
    nz = fbm(80)
    t = np.full((MH, MW), 8.5, np.float32)
    t = np.minimum(t, 0.1 + 2.4 * np.clip(vv / 0.5, 0, 1) + 0.6 * (nz - 0.5) + 6 * (vv > 0.55))
    t = np.where(red > 0.25, np.minimum(t, 0.3 + 2.0 * vv / 0.5 + 0.4 * nz), t)
    water = (white > 0.25) & (vv > 0.42)
    ys, xs = np.nonzero(water & (vv < 0.52))
    seeds = [src] + ([(xs[i] / MW, ys[i] / MH) for i in np.argsort(ys)[:3]] if len(ys) else [])
    g = geodesic(1.0 - 0.95 * white * (vv > 0.40), seeds)
    t = np.where(white > 0.15, np.minimum(t, 1.4 + 4.4 * norm_on(g, water)), t)
    t = np.minimum(t, 4.2 + 2.6 * np.clip((vv - 0.5) / 0.5, 0, 1) + 0.6 * (nz - 0.5) + 6 * (vv < 0.45))
    return t, {"source": src, "mouth": [0.8, 0.95], "focus": [0.5, 0.65]}

for n, f in [("drought", drought), ("dadhichi", dadhichi), ("giving", giving), ("forge", forge), ("vritra", vritra), ("river", river)]:
    panel(n, f)
json.dump({"revealT": REVEAL_T, "panels": META}, open(f"{OUT}/story_meta.json", "w"), indent=1)
print("done")
