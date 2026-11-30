"""Journey foley mastering: slice single footsteps (onset detection) into a variation library, seamless loops for cloak/lantern,
normalised gusts.  python -I audio_master4.py  ->  Assets/ASTHI/Resources/Audio/jf_*.wav  (+ jf_steps.json listing step clips)
"""
import os, glob, json, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from pedalboard import Pedalboard, HighpassFilter, LowShelfFilter, PeakFilter, Compressor, Limiter

RAW = r"C:/Dev/work/audio/raw4"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
SR = 48000
meter = pyln.Meter(SR)

def load(name):
    p = [f for f in glob.glob(f"{RAW}/{name}.*") if not f.endswith(".json")][0]
    y, sr = librosa.load(p, sr=SR, mono=False)
    if y.ndim == 1: y = np.stack([y, y])
    return y.astype(np.float32)

def lufs(y, target):
    l = meter.integrated_loudness(y.T)
    if not np.isfinite(l): return y
    return y * 10 ** ((target - l) / 20)

def save(name, y):
    y = np.clip(y, -0.98, 0.98)
    sf.write(f"{OUT}/{name}.wav", y.T, SR, subtype="PCM_16")

chain_steps = Pedalboard([HighpassFilter(70), LowShelfFilter(180, 2.0), PeakFilter(3200, 2.5, 1.0), Compressor(-20, 3, 2, 80), Limiter(-1.0)])
steps = []
for take in ("steps_walk_a", "steps_walk_b"):
    y = load(take)
    mono = y.mean(0)
    on = librosa.onset.onset_detect(y=mono, sr=SR, units="samples", backtrack=True, pre_max=8, post_max=8, delta=0.12, wait=int(0.3 * SR / 512))
    for k, s0 in enumerate(on):
        s1 = on[k + 1] if k + 1 < len(on) else len(mono)
        seg = y[:, s0:min(s1, s0 + int(0.62 * SR))]
        if seg.shape[1] < int(0.18 * SR): continue
        pk = np.abs(seg).max()
        if pk < 0.05: continue
        n = seg.shape[1]; fade = np.ones(n, np.float32)
        fi, fo = int(0.004 * SR), int(0.12 * SR)
        fade[:fi] = np.linspace(0, 1, fi); fade[-fo:] = np.linspace(1, 0, fo) ** 2
        seg = seg * fade
        seg = chain_steps(seg, SR)
        rms = float(np.sqrt(np.mean(seg ** 2))) + 1e-6; seg = seg * (10 ** (-23 / 20) / rms)   # RMS (steps are shorter than an LUFS block)
        steps.append(seg)
print("steps sliced:", len(steps))
names = []
for i, s in enumerate(steps[:14]):
    nm = f"jf_step_{i + 1:02d}"; save(nm, s); names.append(nm)
json.dump({"walk": names}, open(f"{OUT}/../Data/jf_steps.json", "w"), indent=1)

def loopify(y, xf=1.0):
    n = int(xf * SR); a, b = y[:, :n], y[:, -n:]
    t = np.linspace(0, 1, n, dtype=np.float32)
    body = y[:, n:-n] if y.shape[1] > 3 * n else y[:, n:]
    head = b * np.cos(t * np.pi / 2) + a * np.sin(t * np.pi / 2)
    return np.concatenate([head, body], 1)

for name, target, loop in (("cloak_walk", -28, True), ("lantern_swing", -30, True), ("cloak_run", -24, False), ("steps_run", -21, False),
                           ("grass_part", -27, False), ("wind_gust_c", -22, False), ("wind_gust_d", -22, False)):
    y = load(name)
    y = Pedalboard([HighpassFilter(45), Limiter(-1.0)])(y, SR)
    if loop: y = loopify(y)
    save("jf_" + name, lufs(y, target))
    print("mastered", name)
print("FOLEY_DONE")
