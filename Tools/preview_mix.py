"""Render a stereo soundtrack for an interactive-chapter preview from the event log the Unity preview wrote.
Log lines:  one|t|clip|vol|az|dist|pitch   loop|t|id|clip|vol|az|dist|offset   vol|t|id|vol|az|dist   stop|t|id
Usage: python preview_mix.py <Scene> <length_seconds>
"""
import sys, math, numpy as np, soundfile as sf, pyloudnorm as pyln
from pedalboard import Pedalboard, Limiter
SR = 48000
AUD = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
scene, length = sys.argv[1], float(sys.argv[2])
log = [l.strip().split("|") for l in open(fr"C:/Dev/work/preview/{scene}_audio.log", encoding="utf-8") if l.strip()]
out = np.zeros((int(length * SR) + SR, 2), np.float32)
cache = {}

def clip(name):
    if name not in cache:
        y, sr = sf.read(f"{AUD}/{name}.wav", dtype="float32", always_2d=True)
        cache[name] = y
    return cache[name]

def gains(az, dist, spatial=True):
    if not spatial or (abs(az) < 1e-3 and abs(dist - 1.0) < 1e-3):
        return np.array([0.7071, 0.7071]), 1.0
    p = max(-1.0, min(1.0, az / 90.0))
    g = np.array([math.cos((p + 1) * math.pi / 4), math.sin((p + 1) * math.pi / 4)])
    behind = 0.75 if abs(az) > 100 else 1.0
    att = 1.0 / (1.0 + 0.09 * max(0.0, dist - 2.0))
    return g * behind, att

def place(y, t, vol, az, dist, pitch=1.0):
    if pitch != 1.0:
        n = int(len(y) / pitch); idx = np.arange(n) * pitch
        y = np.stack([np.interp(idx, np.arange(len(y)), y[:, c]) for c in range(y.shape[1])], 1).astype(np.float32)
    g, att = gains(az, dist)
    if y.shape[1] == 1: y = y[:, 0:1] * g[None, :] * math.sqrt(2) * att
    s = int(max(0, t) * SR); e = min(len(out), s + len(y))
    if s < len(out): out[s:e] += y[:e - s] * vol

loops = {}
for ev in log:
    k = ev[0]
    if k == "one":
        _, t, c, vol, az, dist, pitch = ev
        place(clip(c), float(t), float(vol), float(az), float(dist), float(pitch))
    elif k == "loop":
        _, t, i, c, vol, az, dist, off = ev
        loops[i] = {"clip": c, "start": float(t), "off": float(off), "keys": [(float(t), float(vol), float(az), float(dist))], "stop": length}
    elif k == "music":                      # a score cue: plays once (2D), faded by later vol keys
        _, t, i, c, vol = ev
        loops[i] = {"clip": c, "start": float(t), "off": 0.0, "keys": [(float(t), float(vol), 0.0, 1.0)], "stop": length, "once": True}
    elif k == "vol":
        _, t, i, vol, az, dist = ev
        if i in loops: loops[i]["keys"].append((float(t), float(vol), float(az), float(dist)))
    elif k == "stop":
        _, t, i = ev
        if i in loops: loops[i]["stop"] = float(t)

for L in loops.values():
    y = clip(L["clip"])
    s, e = int(L["start"] * SR), int(min(L["stop"], length) * SR)
    if e <= s: continue
    n = e - s
    start = int(L["off"] * SR) % len(y)
    if L.get("once"):
        n = min(n, len(y)); e = s + n
        seg = y[:n]
    else:
        reps = (start + n) // len(y) + 2
        seg = np.tile(y, (reps, 1))[start:start + n]
    keys = L["keys"]
    # thin the key list to ~20 Hz for speed
    kt = np.array([k[0] for k in keys]); kv = np.array([k[1] for k in keys]); ka = np.array([k[2] for k in keys]); kd = np.array([k[3] for k in keys])
    tt = (s + np.arange(n)) / SR
    vol = np.interp(tt, kt, kv)
    az = np.interp(tt, kt, ka); dist = np.interp(tt, kt, kd)
    spatial = not (np.allclose(ka, 0) and np.allclose(kd, 1))
    if spatial:
        p = np.clip(az / 90.0, -1, 1)
        gl, gr = np.cos((p + 1) * np.pi / 4), np.sin((p + 1) * np.pi / 4)
        att = 1.0 / (1.0 + 0.09 * np.maximum(0, dist - 2.0)) * np.where(np.abs(az) > 100, 0.75, 1.0)
        m = seg.mean(1) if seg.shape[1] > 1 else seg[:, 0]
        out[s:e, 0] += m * gl * att * vol * math.sqrt(2)
        out[s:e, 1] += m * gr * att * vol * math.sqrt(2)
    else:
        if seg.shape[1] == 1: seg = np.repeat(seg, 2, 1)
        out[s:e] += seg * vol[:, None]

out = out[:int(length * SR)]
l = pyln.Meter(SR).integrated_loudness(out)
if np.isfinite(l): out *= 10 ** ((-16.0 - l) / 20)
out = Pedalboard([Limiter(threshold_db=-1.0, release_ms=120)])(out.T.copy(), SR).T
sf.write(fr"C:/Dev/work/preview/{scene}_mix.wav", out, SR, subtype="PCM_16")
print(scene, "mixed", len(log), "events,", len(loops), "loops")
