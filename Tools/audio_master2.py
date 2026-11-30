"""ASTHI audio mastering for Start Menu / Journey / Maze.
raw2/*  ->  Assets/ASTHI/Resources/Audio/{sfx,loop,vo,mus}_*.wav  (48 kHz 16-bit)
VO: warm narrator, gentle compression + air, 2D.  SFX: mono for HRTF, synthetic hall tail.  Loops: seamless.
Also writes Resources/Data/vo_lines.json (line -> duration) for subtitles timing.
"""
import os, json, glob, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln, subprocess
from scipy.signal import fftconvolve, butter, sosfilt
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowShelfFilter, HighShelfFilter, PeakFilter

SR = 48000
RAW = r"C:/Dev/work/audio/raw2"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
EXPORT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/journey"
os.makedirs(EXPORT, exist_ok=True)
meter = pyln.Meter(SR)
rng = np.random.default_rng(7)

def load(name):
    p = f"{RAW}/{name}.wav" if os.path.exists(f"{RAW}/{name}.wav") else f"{RAW}/{name}.mp3"
    y, sr = librosa.load(p, sr=SR, mono=False)
    y = y.T if y.ndim == 2 else y[:, None]
    return y.astype(np.float32)

def mono(y): return y.mean(1)

def trim(y, db=-48, keep=0.008):
    m = np.abs(y if y.ndim == 1 else y.mean(1)); thr = 10 ** (db / 20) * max(m.max(), 1e-9)
    i = int(np.argmax(m > thr)); j = len(m) - int(np.argmax(m[::-1] > thr * 0.5))
    return y[max(0, i - int(keep * SR)):min(len(y), j + int(0.05 * SR))]

def fade(y, a=0.002, b=0.2):
    y = y.copy(); n = len(y); A = min(int(a * SR), n // 2); B = min(int(b * SR), n // 2)
    sh = (lambda w: w[:, None]) if y.ndim == 2 else (lambda w: w)
    if A: y[:A] *= sh(np.linspace(0, 1, A))
    if B: y[-B:] *= sh(np.linspace(1, 0, B) ** 2)
    return y

def lufs(y):
    yy = y if y.ndim == 2 else y[:, None]
    if len(yy) < SR // 2: yy = np.concatenate([yy, np.zeros((SR // 2, yy.shape[1]), np.float32)])
    return meter.integrated_loudness(yy)

def norm(y, target, peak=-1.0):
    l = lufs(y)
    if np.isfinite(l): y = y * 10 ** ((target - l) / 20)
    yy = y if y.ndim == 2 else y[:, None]
    yy = Pedalboard([Limiter(threshold_db=peak, release_ms=100)])(yy.T.astype(np.float32), SR).T
    return (yy if y.ndim == 2 else yy[:, 0]).astype(np.float32)

def ir(length=3.6, rt=(3.8, 2.8, 1.3)):
    n = int(length * SR); t = np.arange(n) / SR; out = np.zeros(n, np.float32)
    for (lo, hi), r in zip([(None, 400), (400, 3000), (3000, None)], rt):
        s = butter(4, hi, "low", fs=SR, output="sos") if lo is None else (butter(4, lo, "high", fs=SR, output="sos") if hi is None else butter(4, [lo, hi], "band", fs=SR, output="sos"))
        out += sosfilt(s, rng.standard_normal(n)) * np.exp(-6.9 * t / r)
    out *= np.clip(t / 0.05, 0, 1)
    out = np.concatenate([np.zeros(int(0.025 * SR)), out]).astype(np.float32)
    return out / np.sqrt((out ** 2).sum())
HALL = ir(); ROOM = ir(1.2, (0.9, 0.7, 0.4))

def verb(m, wet, kernel=HALL, hp=200):
    w = fftconvolve(m, kernel)[:len(m) + int(2.5 * SR)]
    w = sosfilt(butter(2, hp, "high", fs=SR, output="sos"), w)
    d = np.concatenate([m, np.zeros(len(w) - len(m))])
    return ((1 - wet * 0.4) * d + wet * w).astype(np.float32)

def seamless(y, xf=1.2):
    n = int(xf * SR); w = np.linspace(0, 1, n)
    w = w[:, None] if y.ndim == 2 else w
    y = y.copy(); y[:n] = y[:n] * np.sqrt(w) + y[-n:] * np.sqrt(1 - w)
    return y[:-n]

def save(name, y): sf.write(f"{OUT}/{name}.wav", y, SR, subtype="PCM_16")

# ---------------- SFX (mono, spatial)
SFX = {  # name: (target LUFS, reverb wet)
    "flint_1": (-17, .12), "flint_2": (-17, .12), "flint_3": (-17, .12), "flint_4": (-17, .12),
    "spark_catch": (-20, .15), "lantern_ignite": (-15, .22), "cloak_rise": (-24, .1),
    "step_1": (-27, .06), "step_2": (-27, .06), "step_3": (-27, .06), "step_4": (-27, .06), "staff_tap": (-26, .08),
    "bell_checkpoint": (-17, .35), "maze_reveal": (-15, .25), "hedge_shift": (-15, .2), "bees_pass": (-20, .12),
    "bump_hedge": (-24, .05), "moon_toll": (-16, .3), "fail_dark": (-15, .2), "exit_light": (-15, .3),
    "owl_far": (-28, .4), "gust_grass": (-25, .1), "ember_whoosh": (-24, .1),
}
for n, (tgt, wet) in SFX.items():
    y = mono(trim(load(n)))
    if wet: y = verb(y, wet)
    save("sfx_" + n, norm(fade(y, 0.001, 0.3), tgt))

# ---------------- loops (mono emitters unless noted)
LOOPS = {"amb_meadow": -30, "fire_small": -26, "lantern_hum": -30, "shrine_wind": -31, "maze_amb": -30, "hedge_tremble": -22, "door_hum": -26, "bees_loop": -24}
for n, tgt in LOOPS.items():
    y = mono(load(n)); y = seamless(y, 1.2)
    save("loop_" + n, norm(y, tgt))

# ---------------- narrator (2D, intimate): HPF, warmth, presence, gentle comp, tiny room
vo_meta = {}
for p in sorted(glob.glob(f"{RAW}/vo_*.mp3")):
    n = os.path.basename(p)[:-4]
    y = mono(trim(load(n), -50, 0.02))
    board = Pedalboard([HighpassFilter(75), LowShelfFilter(180, 1.5), PeakFilter(3200, 1.5, 0.9), HighShelfFilter(9000, 2.0),
                        Compressor(threshold_db=-20, ratio=2.5, attack_ms=8, release_ms=120)])
    y = board(y[None, :].astype(np.float32), SR)[0]
    y = verb(y, 0.10, ROOM, 150)
    y = norm(fade(y, 0.003, 0.25), -17)
    save(n, y)
    vo_meta[n] = round(len(y) / SR, 2)
lines = json.load(open(f"{RAW}/vo_lines.json", encoding="utf-8"))
json.dump({"lines": [{"id": k, "text": lines[k], "dur": vo_meta.get(k, 3.0)} for k in lines]}, open(f"{DATA}/vo_lines.json", "w", encoding="utf-8"), indent=1)

# ---------------- music (stereo 2D beds, sit under the voice)
for n, tgt in {"mus_awaken": -22, "mus_pilgrim": -21, "mus_maze": -21, "mus_maze_high": -19, "mus_complete": -17}.items():
    y = load(n)
    if y.shape[1] == 1: y = np.repeat(y, 2, 1)
    y = fade(y, 0.02, 3.0)
    y = norm(y, tgt)
    save(n, y)
    sf.write(f"{EXPORT}/{n}.wav", y, SR, subtype="PCM_16")
for n in ["vo_j2", "vo_j7", "vo_m3"]:
    sf.write(f"{EXPORT}/{n}.wav", sf.read(f"{OUT}/{n}.wav")[0], SR, subtype="PCM_16")
print("mastered", len(SFX), "sfx,", len(LOOPS), "loops,", len(vo_meta), "voice lines, 5 music beds")
