"""ASTHI world v0.5 — one continuous walkable world, in the SAME frame as the opening photo dome:
origin = ground point under the photo's eye (eye at y = 1.6 m), +Z = the photo's centre (az 0), +X = right.

  start (image 18, photo-reconstructed ground)  ->  open moor to explore (a faint broken trail, cairns, spruce groves)
  ->  the shrine (image 20): a colonnade at the foot of a steep shrub hill, a small sunken court behind it
  ->  a slot gorge through the hill  ->  a ledge over the basin  ->  stone stairs down  ->  the maze (image 21) entered at the red pillar
  ->  the maze exit  ->  the dark sand plain  ->  the door (image 29)

python -I meadow_terrain.py  ->  Resources/Data/meadow_height.bytes  (int n, float cell, float x0, float z0, n*n float32, row = z)
                                  Resources/Data/meadow_layout.json   (everything the builders and the director place)
                                  Art/Meadow/meadow_masks.png          (R trail, G heath density, B photo weight, A dry tint)
"""
import json, struct, numpy as np
from collections import deque
from PIL import Image
from scipy.interpolate import griddata
from scipy.ndimage import gaussian_filter

U = r"C:/Dev/ASTHI_Unity/Assets/ASTHI"
N, CELL, X0, Z0 = 481, 0.75, -180.0, -50.0           # 360 m square
xs = X0 + np.arange(N) * CELL; zs = Z0 + np.arange(N) * CELL
GX, GZ = np.meshgrid(xs, zs)
def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- the photo's ground from depth (unchanged: image 18 must line up)
raw = open(f"{U}/Resources/Data/opening_depth.bytes", "rb").read(); dw, dh = struct.unpack("<ii", raw[:8])
D = np.frombuffer(raw[8:], "<f4").reshape(dh, dw)
AZ, EL = 174.0, 98.0
az = np.radians((np.arange(dw) + 0.5) / dw * AZ - AZ / 2)[None, :] * np.ones((dh, 1))
el = np.radians(EL / 2 - (np.arange(dh) + 0.5) / dh * EL)[:, None] * np.ones((1, dw))
px = D * np.cos(el) * np.sin(az); pz = D * np.cos(el) * np.cos(az); py = 1.6 + D * np.sin(el) - 0.22
ground = (el < np.radians(1.5)) & (D < 36) & (pz > 0.5)
photo = griddata(np.c_[px[ground], pz[ground]], py[ground], (GX, GZ), method="linear")
valid = ~np.isnan(photo); photo = np.where(valid, photo, 0.0)
w = gaussian_filter(valid.astype(np.float32), 4)
photo_s = gaussian_filter(photo * valid, 2.5) / np.maximum(gaussian_filter(valid.astype(np.float32), 2.5), 1e-3)

# ---------------------------------------------------------------- layout
start_pilgrim = (6.5 * np.sin(np.radians(2.4)), 6.5 * np.cos(np.radians(2.4)))
SX, SZ = -48.0, 150.0                     # colonnade front line (faces -Z, toward the moor)
trail = np.array([start_pilgrim, (2.0, 14.0), (-1.5, 27.0), (-8.0, 44.0), (-17.0, 61.0), (-20.0, 79.0), (-27.0, 97.0),
                  (-36.0, 115.0), (-43.0, 131.0), (-47.0, 142.0), (SX, 147.5)])
COURT = (SX - 7.7, SX + 7.7, SZ + 0.35, SZ + 6.0)             # the portico hall under the hill          # sunken court behind the pillars (x0, x1, z0, z1)
PLANT = (SX, SZ + 1.05)                                    # where the staff is planted (image 20: the golden cross beyond the central bay)
TUN0, TUN1, TUNW, TUNH = SZ + 6.0, None, 2.8, 3.3
TUNBEND = 3.4                                                    # an S-bend: no line of sight from the hall to the far mouth                 # the stone tunnel through the hill (court -> ledge)
LEDGE_Z = SZ + 37.5                                       # ledge over the basin
TUN1 = LEDGE_Z - 1.2
GORGE = np.array([(SX, SZ + 4.2)] + [(SX + TUNBEND * np.sin(np.pi * t), TUN0 + (TUN1 - TUN0) * t) for t in np.linspace(0.0, 1.0, 9)] + [(SX, LEDGE_Z + 0.4)])
STAIR = (SX, LEDGE_Z + 3.0, LEDGE_Z + 15.5, 3.2)          # x, z_top, z_bottom, width
DROP = 8.0
# maze: perfect maze on 15 x 15 cells, thick hedges (2.0 m) and narrow corridors (1.6 m), 2.1 m tall
MN, MC, MT, MH = 15, 1.7, 1.6, 2.6                     # tall wild-grass hedges, narrow corridors
PITCH = MC + MT
MSIZE = MN * PITCH + MT
MX0, MZ0 = SX - MSIZE / 2, STAIR[2] + 0.6
ENT = 7
DOOR_Z = MZ0 + MSIZE + 40.0

def seg_dist(qx, qz, pts):
    d = np.full(np.shape(qx), 1e9)
    for (ax, az_), (bx, bz) in zip(pts[:-1], pts[1:]):
        vx, vz = bx - ax, bz - az_; L2 = vx * vx + vz * vz
        t = np.clip(((qx - ax) * vx + (qz - az_) * vz) / L2, 0, 1)
        d = np.minimum(d, np.hypot(qx - (ax + t * vx), qz - (az_ + t * vz)))
    return d

# ---------------------------------------------------------------- the moor
rng = np.random.default_rng(18)
def fbm(scale, amp, octaves=4):
    out = np.zeros_like(GX)
    for o in range(octaves):
        n = rng.normal(0, 1, (N, N)).astype(np.float32)
        out += gaussian_filter(n, max(scale / (2 ** o), 7.0) / CELL) * amp / (2 ** o)
    return out / max(1e-6, np.abs(out).max()) * amp
base = fbm(34, 1.8, 3) + fbm(80, 5.0, 2)
r = np.hypot(GX, GZ)
upland = smooth(8, 34, GZ) * 3.4 + smooth(40, 110, GZ) * 1.5
proc = base * np.clip((r - 10) / 40, 0, 1) + upland
wp = np.clip(w * 1.4, 0, 1) * np.clip((40 - GZ) / 12, 0, 1) * np.clip((GZ + 2) / 3, 0, 1)
H = photo_s * wp + proc * (1 - wp)
dtrail = seg_dist(GX, GZ, trail)
# the moor rises into wooded ridges away from the trail (a natural bound: ~45 m either side)
H += smooth(38, 70, dtrail) * 6.0 * (1 - wp)
def at(x, z): return float(H[np.argmin(np.abs(zs - z)), np.argmin(np.abs(xs - x))])

# ---------------------------------------------------------------- the shrine hill, court, gorge, ledge, stairs, basin
fy = at(SX, SZ - 8.0)                                   # forecourt level
dx = GX - SX
# forecourt: level ground in front of the colonnade
fc = smooth(13, 9, np.abs(dx)) * smooth(SZ - 16, SZ - 9, GZ) * smooth(SZ + 1.2, SZ + 0.4, GZ)
H = H * (1 - fc) + fy * fc
# the hill: a steep face right behind the lintel (image 20), a shrub dome rising to the right, falling to the ledge on the far side
ridge = (19.0 + 4.0 * np.tanh(dx / 18.0)) * (1.0 - 0.5 * np.clip(np.abs(dx + 2) / 40.0, 0, 1) ** 2) + fbm(9, 1.6, 2) + fbm(18, 2.2, 2)   # a rounded dome, not a mesa
side = smooth(42, 22, np.abs(dx + 2)) * smooth(LEDGE_Z - 0.5, LEDGE_Z - 8.0, GZ)
# a bank that sits on the lintel (4.6 m) right behind the colonnade, then the shrub dome climbing to the ridge (image 20)
bank = 4.6 + (ridge - 4.6) * smooth(SZ + 0.6, SZ + 13.5, GZ)
front = smooth(SZ - 7.0, SZ + 0.45, GZ) ** 1.4
hill = gaussian_filter(bank * front * side, 0.8)
# the colonnade: forecourt in front, the bank sitting on the lintel right behind it (the hall below is cut in Unity)
inside = smooth(9.8, 8.6, np.abs(dx))
colo = np.where(GZ < SZ + 0.3, 0.0, np.maximum(bank * side, 4.6))
hill = np.where((np.abs(dx) > 8.0) & (GZ > SZ + 0.3), np.maximum(hill, colo * inside), hill * (1 - inside) + colo * inside)   # no notch at the colonnade's ends
H = np.where(hill > 0.05, np.maximum(H, fy + hill), np.where(inside > 0.5, np.minimum(H, fy) * 0 + fy, H))
# sunken court (open sky) behind the pillars
court = smooth(0.8, 0.0, np.maximum(np.maximum(COURT[0] - GX, GX - COURT[1]), np.maximum(COURT[2] - GZ, GZ - COURT[3])))
H = H * (1 - court) + fy * court
# ledge (a rock shelf at forecourt level), then the cliff down into the basin
ledge = smooth(10, 7, np.abs(dx)) * smooth(LEDGE_Z - 2.0, LEDGE_Z - 0.5, GZ) * smooth(LEDGE_Z + 3.5, LEDGE_Z + 2.8, GZ)
H = H * (1 - ledge) + fy * ledge
floor_y = fy - DROP
BX0, BX1, BZ0, BZ1 = MX0 - 75.0, MX0 + MSIZE + 75.0, LEDGE_Z + 3.2, Z0 + N * CELL + 40.0      # the plain runs out past the world's edge (no ridge behind the maze)
inb = smooth(1.5, 0.0, np.maximum(np.maximum(BX0 - GX, GX - BX1), np.maximum(BZ0 - GZ, GZ - BZ1)))
H = H * (1 - inb) + floor_y * inb
# the basin walls rise steeply around the plain (it reads as a sunken garden from the ledge)
wall = smooth(0.0, 6.0, np.maximum(np.maximum(BX0 - GX, GX - BX1), np.maximum(BZ0 - GZ, GZ - BZ1))) * (GZ > LEDGE_Z + 3.0)
H = np.maximum(H, floor_y + wall * 1.2 + fbm(6, 0.6, 2) * wall) * (GZ > LEDGE_Z + 3.0) + H * (GZ <= LEDGE_Z + 3.0)
# stairs: a straight cut down the cliff face (the step meshes sit on this ramp)
sw = smooth(STAIR[3] / 2 + 0.6, STAIR[3] / 2 - 0.1, np.abs(GX - STAIR[0])) * smooth(LEDGE_Z + 1.5, LEDGE_Z + 2.8, GZ) * smooth(STAIR[2] + 1.0, STAIR[2] - 0.2, GZ)
ts = np.clip((GZ - STAIR[1]) / (STAIR[2] - STAIR[1]), 0, 1)
H = H * (1 - sw) + (fy - DROP * ts) * sw
# worn trail: flatten across its width, sink 6 cm (only where it is visible; it breaks up in places)
gap = 0.5 + 0.5 * np.sin(seg_dist(GX, GZ, trail[:1]) * 0.0 + GZ * 0.11 + np.sin(GZ * 0.043) * 2.0)
trailw = np.clip(1 - (dtrail - 0.6) / 1.4, 0, 1) * (1 - fc) * smooth(0.25, 0.55, gap)
Hs = gaussian_filter(H, 3)
H = H * (1 - trailw * 0.8) + (Hs - 0.06) * trailw * 0.8
H = H.astype(np.float32)
open(f"{U}/Resources/Data/meadow_height.bytes", "wb").write(struct.pack("<ifff", N, CELL, X0, Z0) + H.tobytes())

def h_at(x, z):
    i = np.clip(int(round((z - Z0) / CELL)), 0, N - 1); j = np.clip(int(round((x - X0) / CELL)), 0, N - 1)
    return float(H[i, j])

# ---------------------------------------------------------------- masks (north-up image: row 0 = max z)
heath = np.clip(0.55 + fbm(9, 0.45), 0, 1) * (1 - trailw)
dry = np.clip(0.5 + fbm(14, 0.5), 0, 1)
masks = np.dstack([trailw, heath, wp, dry])
Image.fromarray((np.flipud(masks) * 255).astype(np.uint8), "RGBA").save(f"{U}/Art/Meadow/meadow_masks.png")

# ---------------------------------------------------------------- the maze (block maze: posts + thick hedges, corridors between)
def gen_maze(seed, exit_col):
    mr = np.random.default_rng(seed)
    wh = np.ones((MN + 1, MN), bool); wv = np.ones((MN, MN + 1), bool)
    seen = np.zeros((MN, MN), bool); st = [(0, ENT)]; seen[0, ENT] = True
    while st:
        rr, cc = st[-1]
        nb = [(rr + a, cc + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)) if 0 <= rr + a < MN and 0 <= cc + b < MN and not seen[rr + a, cc + b]]
        if not nb: st.pop(); continue
        nr, nc = nb[mr.integers(len(nb))]
        if nr != rr: wh[max(nr, rr), cc] = False
        else: wv[rr, max(nc, cc)] = False
        seen[nr, nc] = True; st.append((nr, nc))
    # a few loops (braids) so the maze rewards memory, not wall-following
    for _ in range(6):
        rr, cc = mr.integers(1, MN - 1), mr.integers(1, MN - 1)
        if mr.random() < 0.5: wh[rr, cc] = False
        else: wv[rr, cc] = False
    wh[0, ENT] = False; wh[MN, exit_col] = False
    prev = {(0, ENT): None}; q = deque([(0, ENT)])
    while q:
        rr, cc = q.popleft()
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nr, nc = rr + a, cc + b
            if not (0 <= nr < MN and 0 <= nc < MN) or (nr, nc) in prev: continue
            if a and wh[max(nr, rr), cc]: continue
            if b and wv[rr, max(nc, cc)]: continue
            prev[(nr, nc)] = (rr, cc); q.append((nr, nc))
    sol = []; cur = (MN - 1, exit_col)
    while cur is not None: sol.append(cur); cur = prev[cur]
    return wh, wv, sol[::-1]
best = None
for seed in range(1, 400):
    for ec in (2, 12, 1, 13):
        wh, wv, sol = gen_maze(seed, ec)
        L = len(sol)
        score = -abs(L - 78)
        if best is None or score > best[0]: best = (score, seed, ec, wh, wv, sol)
    if best[0] > -2: break
_, MSEED, EXITC, wh, wv, sol = best
widths = [MT if k % 2 == 0 else MC for k in range(2 * MN + 1)]
edges = np.concatenate([[0], np.cumsum(widths)])
def blk_wall(i, j):                     # i = block row (z), j = block col (x)
    if i % 2 == 0 and j % 2 == 0: return True
    if i % 2 == 0: return bool(wh[i // 2, (j - 1) // 2])
    if j % 2 == 0: return bool(wv[(i - 1) // 2, j // 2])
    return False
B = 2 * MN + 1
runs = []                               # merge wall blocks: horizontal runs per block row, then stack identical runs
for i in range(B):
    j = 0
    while j < B:
        if blk_wall(i, j):
            k = j
            while k + 1 < B and blk_wall(i, k + 1): k += 1
            runs.append([i, i, j, k]); j = k + 1
        else: j += 1
merged = []
for rrun in runs:
    for m in merged:
        if m[2] == rrun[2] and m[3] == rrun[3] and m[1] == rrun[0] - 1: m[1] = rrun[0]; break
    else: merged.append(list(rrun))
blocks = [{"x0": float(MX0 + edges[j0]), "z0": float(MZ0 + edges[i0]), "x1": float(MX0 + edges[j1 + 1]), "z1": float(MZ0 + edges[i1 + 1])} for i0, i1, j0, j1 in merged]
def cellc(rr, cc): return (float(MX0 + edges[2 * cc + 1] + MC / 2), float(MZ0 + edges[2 * rr + 1] + MC / 2))
print(f"maze seed {MSEED} exit col {EXITC}: solution {len(sol)} cells ({len(sol) * PITCH:.0f} m), {len(blocks)} hedge blocks, size {MSIZE:.1f} m")

# ---------------------------------------------------------------- trees (spruce groves bound the moor; none in the shrine / basin)
trees = []
for k in range(260):
    for _ in range(30):
        x = rng.uniform(-150, 110); z = rng.uniform(22, 190)
        dt_ = seg_dist(np.array([x]), np.array([z]), trail)[0]
        if dt_ < 10: continue
        if np.hypot(x - SX, z - SZ) < 26: continue
        if BX0 - 10 < x < BX1 + 10 and z > LEDGE_Z - 6: continue
        if abs(x - SX) < 36 and SZ - 2 < z < LEDGE_Z + 4: continue             # the hill itself carries shrubs, not spruces
        grove = (0.35 + 0.65 * np.clip((dt_ - 18) / 25, 0, 1)) * (0.6 + 0.4 * np.sin(x * 0.07 + 1.3) * np.cos(z * 0.05))
        if rng.random() > grove: continue
        trees.append([round(x, 2), round(h_at(x, z), 2), round(z, 2), round(float(rng.uniform(0.75, 1.3)), 2), int(rng.random() < 0.7)])
        break
# a few dark trees inside the court (image 20: foliage behind the pillars)
court_trees = [[SX - 6.4, fy, SZ + 1.4, 0.32, 1], [SX + 6.1, fy, SZ + 1.9, 0.28, 1], [SX - 3.3, fy, SZ + 4.8, 0.26, 1]]
# cairns along the trail (some fallen: the way is findable, not given)
cairns = []
acc = 0.0
for (ax, az_), (bx, bz) in zip(trail[:-1], trail[1:]):
    L = np.hypot(bx - ax, bz - az_)
    for t in np.arange(0, L, 2.0):
        acc += 2.0
        if acc >= 13.0:
            acc = 0.0
            if rng.random() < 0.3: continue
            x = ax + (bx - ax) * t / L + rng.uniform(-2.2, 2.2); z = az_ + (bz - az_) * t / L + rng.uniform(-1.0, 1.0)
            if np.hypot(x, z) < 22: continue
            cairns.append([round(x, 2), round(h_at(x, z), 2), round(z, 2), round(float(rng.uniform(0.6, 1.1)), 2)])

P3 = lambda x, y, z: {"x": float(x), "y": float(y), "z": float(z)}
layout = {
    "grid": {"n": N, "cell": CELL, "x0": X0, "z0": Z0},
    "pilgrim_start": P3(start_pilgrim[0], h_at(*start_pilgrim), start_pilgrim[1]),
    "path": [P3(x, h_at(x, z), z) for x, z in trail], "path2": [], "path3": [],
    "bound": 44.0,
    "shrine": P3(SX, fy, SZ), "forecourt_y": fy,
    "pillars": [SX + d for d in (-7.0, -4.2, -1.4, 1.4, 4.2, 7.0)],
    "court": {"x0": COURT[0], "x1": COURT[1], "z0": COURT[2], "z1": COURT[3]},
    "plant": P3(PLANT[0], fy, PLANT[1]),
    "gorge": [P3(x, fy, z) for x, z in GORGE],
    "tunnel": {"x": SX, "z0": TUN0, "z1": TUN1, "w": TUNW, "h": TUNH, "y": fy, "bend": TUNBEND},
    "ledge": P3(SX, fy, LEDGE_Z + 1.0),
    "stairs": {"x": STAIR[0], "z0": STAIR[1], "z1": STAIR[2], "w": STAIR[3], "y0": fy, "y1": float(floor_y)},
    "overlook": P3(SX, fy, LEDGE_Z + 1.0),
    "trees": [{"x": t[0], "y": t[1], "z": t[2], "s": t[3], "fir": t[4]} for t in trees],
    "court_trees": [{"x": t[0], "y": t[1], "z": t[2], "s": t[3], "fir": t[4]} for t in court_trees],
    "cairns": [{"x": c[0], "y": c[1], "z": c[2], "s": c[3]} for c in cairns],
    "basin": {"x0": BX0, "x1": BX1, "z0": BZ0, "z1": BZ1, "floor": float(floor_y)},
    "maze": {"x0": float(MX0), "z0": float(MZ0), "cell": PITCH, "corridor": MC, "thick": MT, "height": MH, "n": MN, "size": float(MSIZE),
             "floor": float(floor_y), "seed": MSEED, "entrance": ENT, "exitCol": EXITC,
             "blocks": blocks, "walls": [],
             "wallsH": [int(v) for v in wh.flatten()], "wallsV": [int(v) for v in wv.flatten()],
             "solution": [P3(cellc(a, b)[0], floor_y, cellc(a, b)[1]) for a, b in sol],
             "gate": P3(cellc(0, ENT)[0], floor_y, MZ0 + 0.2),
             "exit": P3(cellc(MN - 1, EXITC)[0], floor_y, MZ0 + MSIZE + 0.6)},
    "beam": P3(cellc(MN - 1, EXITC)[0], floor_y, cellc(MN - 1, EXITC)[1]),            # the goal: seen far off over the hedges, hard to reach
    "door": P3(SX, floor_y, DOOR_Z),
    "tower": P3(SX - 26.0, h_at(SX - 26.0, SZ + 42.0), SZ + 42.0),
}
json.dump(layout, open(f"{U}/Resources/Data/meadow_layout.json", "w"), indent=1)
shade = np.clip(0.5 + (np.gradient(H, axis=1) - np.gradient(H, axis=0)) * 1.5, 0, 1)
dbg = np.dstack([shade, shade, shade]); dbg[trailw > 0.5] = [0.9, 0.5, 0.2]; dbg[wp > 0.5, 2] = 1.0
for bl in blocks:
    j0 = int((bl["x0"] - X0) / CELL); j1 = int((bl["x1"] - X0) / CELL); i0 = int((bl["z0"] - Z0) / CELL); i1 = int((bl["z1"] - Z0) / CELL)
    dbg[i0:i1, j0:j1] = [0.3, 0.6, 0.3]
for c in cairns:
    dbg[int((c[2] - Z0) / CELL), int((c[0] - X0) / CELL)] = [1, 1, 0]
Image.fromarray((np.flipud(dbg) * 255).astype(np.uint8)).resize((960, 960)).save(r"C:/Dev/work/meadow_relief.jpg")
print("terrain", N, "x", N, "h range %.1f..%.1f" % (H.min(), H.max()), "fy %.2f floor %.2f" % (fy, floor_y), "trees", len(trees), "cairns", len(cairns),
      "trail %.0f m" % sum(np.hypot(*(trail[i + 1] - trail[i])) for i in range(len(trail) - 1)))
