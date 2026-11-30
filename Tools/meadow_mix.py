"""Soundtrack for the meadow preview from the events Unity logged (gust fronts, footsteps). No music: only the land.
python -I meadow_mix.py <length_s>  ->  C:/Dev/work/preview/Meadow_mix.wav
"""
import sys, glob, json, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from pedalboard import Pedalboard, Limiter, LowpassFilter, Reverb

SR = 48000
L = float(sys.argv[1]) if len(sys.argv) > 1 else 60.0
AUD = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
N = int(L * SR)
out = np.zeros((2, N), np.float32)
cache = {}
def clip(name):
    if name not in cache:
        y, _ = librosa.load(f"{AUD}/{name}.wav", sr=SR, mono=False)
        if y.ndim == 1: y = np.stack([y, y])
        cache[name] = y.astype(np.float32)
    return cache[name]
def db(x): return 10 ** (x / 20)
def place(y, t, gain_db=0.0, pan=0.0):
    s = int(t * SR)
    if s >= N: return
    seg = y[:, :N - s] * db(gain_db)
    lg, rg = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    out[0, s:s + seg.shape[1]] += seg[0] * lg * 1.414; out[1, s:s + seg.shape[1]] += seg[1] * rg * 1.414
def bed(name, gain_db, fade_in=2.0):
    y = clip(name); reps = int(np.ceil(N / y.shape[1])) + 1
    yy = np.concatenate([y] * reps, 1)[:, :N] * db(gain_db)
    f = np.clip(np.arange(N) / (fade_in * SR), 0, 1)
    out[:] += yy * f

bed("os_amb_grass_close", -3.0)
bed("os_amb_spruce_far", -8.0)
bed("os_amb_fog_air", -10.0)
bed("os_flame_steady", -21.0)
ev = [l.strip().split("|") for l in open(r"C:/Dev/work/preview/Meadow_events.log") if l.strip()]
rng = np.random.default_rng(3)
gusts = ["os_grass_gust_a", "jf_wind_gust_c", "os_grass_gust_b", "jf_wind_gust_d"]
steps = json.load(open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data/jf_steps.json"))["walk"]
gi = 0; si = 0; last_step = None
for e in ev:
    kind, t = e[0], float(e[1])
    if kind == "gust":
        g = float(e[2]); y = clip(gusts[gi % len(gusts)]); gi += 1
        # sweep the gust left -> right across the stereo field
        n = y.shape[1]; pan = np.linspace(-0.7, 0.7, n)
        lg, rg = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        yy = np.stack([y[0] * lg, y[1] * rg]) * 1.414 * db(-4 + 6 * (g - 0.75))
        s = int(t * SR); m = min(n, N - s)
        if m > 0: out[:, s:s + m] += yy[:, :m]
    elif kind == "step":
        nm = steps[(si * 5 + rng.integers(0, 3)) % len(steps)]; si += 1
        pan = 0.08 * (1 if si % 2 else -1)
        place(clip(nm), t, -7.0 + rng.uniform(-1.5, 1.0), pan)
        if si % 2 == 0: place(clip("jf_grass_part")[:, : int(0.9 * SR)], t + 0.02, -17.0, -pan)
        last_step = t
# cloak + lantern ring while walking (from the first step to the last)
first = next((float(e[1]) for e in ev if e[0] == "step"), None)
if first is not None:
    for name, g in (("jf_cloak_walk", -9.0), ("jf_lantern_swing", -13.0)):
        y = clip(name); reps = int(np.ceil(N / y.shape[1])) + 1
        yy = np.concatenate([y] * reps, 1)[:, :N] * db(g)
        env = np.clip((np.arange(N) / SR - first) / 1.5, 0, 1) * np.clip(((last_step or L) + 0.8 - np.arange(N) / SR) / 1.0, 0, 1)
        out[:] += yy * env
y = Pedalboard([Reverb(room_size=0.55, damping=0.6, wet_level=0.12, dry_level=0.92, width=1.0), Limiter(-1.0)])(out, SR)
meter = pyln.Meter(SR); l = meter.integrated_loudness(y.T); y = y * db(-19.0 - l)
y = np.clip(y, -0.97, 0.97)
sf.write(r"C:/Dev/work/preview/Meadow_mix.wav", y.T, SR, subtype="PCM_16")
print("mixed", len(ev), "events; loudness -> -19 LUFS")
