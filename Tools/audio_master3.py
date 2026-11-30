"""ASTHI — Opening scene mastering.
  opening_score_<voice>.wav : the pre-mixed cinematic opening (score + trailer monologue), 2D stereo, ~60 s
  ov_g*.wav                 : in-world narrator lines (2D, intimate)
  os_*.wav                  : ambience loops (mono emitters, seamless) + one-shots (mono, for HRTF placement)
Exports a listening copy of each mix to Asthi_VR/Audio_Exports/opening/.
"""
import os, json, glob, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from scipy.signal import fftconvolve, butter, sosfilt
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowShelfFilter, HighShelfFilter, PeakFilter, Distortion, LowpassFilter

SR = 48000
RAW = r"C:/Dev/work/audio/raw3"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
EXP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/opening"
os.makedirs(EXP, exist_ok=True)
meter = pyln.Meter(SR)
rng = np.random.default_rng(3)

def load(n):
    p = f"{RAW}/{n}.wav" if os.path.exists(f"{RAW}/{n}.wav") else f"{RAW}/{n}.mp3"
    y, _ = librosa.load(p, sr=SR, mono=False)
    return (y.T if y.ndim == 2 else y[:, None]).astype(np.float32)

def lufs(y):
    yy = y if y.ndim == 2 else y[:, None]
    if len(yy) < SR // 2: yy = np.concatenate([yy, np.zeros((SR // 2, yy.shape[1]), np.float32)])
    return meter.integrated_loudness(yy)

def norm(y, t, peak=-1.0):
    l = lufs(y)
    if np.isfinite(l): y = y * 10 ** ((t - l) / 20)
    yy = y if y.ndim == 2 else y[:, None]
    yy = Pedalboard([Limiter(threshold_db=peak, release_ms=90)])(yy.T.astype(np.float32).copy(), SR).T
    return (yy if y.ndim == 2 else yy[:, 0]).astype(np.float32)

def ir(length, rts, pre=0.03, stereo=False):
    n = int(length * SR); t = np.arange(n) / SR
    chans = []
    for c in range(2 if stereo else 1):
        out = np.zeros(n, np.float32)
        for (lo, hi), rt in zip([(None, 350), (350, 2800), (2800, None)], rts):
            s = butter(4, hi, "low", fs=SR, output="sos") if lo is None else (butter(4, lo, "high", fs=SR, output="sos") if hi is None else butter(4, [lo, hi], "band", fs=SR, output="sos"))
            out += sosfilt(s, rng.standard_normal(n)) * np.exp(-6.9 * t / rt)
        out *= np.clip(t / 0.06, 0, 1)
        out = np.concatenate([np.zeros(int(pre * SR)), out]).astype(np.float32)
        chans.append(out / np.sqrt((out ** 2).sum()))
    return np.stack(chans, 1) if stereo else chans[0]
HALL_ST = ir(4.5, (5.0, 3.6, 1.6), 0.035, True)
ROOM = ir(0.9, (0.7, 0.55, 0.3), 0.012)

def voice_chain(y, wet, stereo_tail=True):
    m = y.mean(1)
    m, _ = librosa.effects.trim(m, top_db=45)
    m = np.concatenate([np.zeros(int(0.02 * SR)), m]).astype(np.float32)
    dry = Pedalboard([HighpassFilter(62), LowShelfFilter(115, 3.0), PeakFilter(240, -1.5, 1.0), PeakFilter(3100, 2.2, 0.9),
                      HighShelfFilter(10500, -1.0), Compressor(threshold_db=-21, ratio=3.5, attack_ms=6, release_ms=140)])(m[None, :].copy(), SR)[0]
    grit = Pedalboard([Distortion(drive_db=7), LowpassFilter(7000)])(dry[None, :].copy(), SR)[0]
    dry = dry * 0.85 + grit * 0.15 * (np.abs(dry).max() / (np.abs(grit).max() + 1e-6))
    room = fftconvolve(dry, ROOM)[:len(dry)] * 0.08
    out = np.stack([dry + room, dry + room], 1)
    if stereo_tail:
        tail = np.stack([fftconvolve(dry, HALL_ST[:, c]) for c in range(2)], 1)
        tail = sosfilt(butter(2, 180, "high", fs=SR, output="sos"), tail, axis=0)
        out = np.concatenate([out, np.zeros((len(tail) - len(out), 2), np.float32)])
        out = out + tail * wet
    return out.astype(np.float32)

# ---------------- score (candidate A) mastered
score = load("mus_opening_a")
if score.shape[1] == 1: score = np.repeat(score, 2, 1)
score = Pedalboard([LowShelfFilter(55, 2.5), HighShelfFilter(9000, 1.2)])(score.T.copy(), SR).T
mid, side = (score[:, 0] + score[:, 1]) / 2, (score[:, 0] - score[:, 1]) / 2
score = np.stack([mid + side * 1.3, mid - side * 1.3], 1).astype(np.float32)
alt = load("mus_opening_b")

# ---------------- opening mixes (one per voice)
VOICES = ["david", "cinematic", "flint"]
CLIMAX, DROP = 38.0, 47.3
def place_lines(voice):
    ls = [voice_chain(load(f"vo_{voice}_m{i}"), 0.16) for i in range(1, 8)]
    lens = [len(l) / SR for l in ls]
    # speech length without the reverb tail (for timing)
    core = [len(librosa.effects.trim(load(f"vo_{voice}_m{i}").mean(1), top_db=45)[0]) / SR for i in range(1, 8)]
    start = 2.5; end6 = CLIMAX + 0.6
    gap = max(0.45, (end6 - start - sum(core[:6])) / 5)
    t = start; starts = []
    for i in range(6):
        starts.append(t); t += core[i] + gap
    shift = end6 - (starts[5] + core[5])
    if shift < 0: starts = [s + shift * (k / 5) for k, s in enumerate(starts)]   # squeeze gently if long
    starts = [max(1.5, s) for s in starts]
    starts.append(DROP)
    return ls, starts, core

meta = {}
for voice in VOICES:
    ls, starts, core = place_lines(voice)
    total = max(len(score) / SR, starts[-1] + len(ls[-1]) / SR) + 1.0
    vox = np.zeros((int(total * SR), 2), np.float32)
    for l, s in zip(ls, starts):
        l = norm(l, -19.5)
        i = int(s * SR); vox[i:i + len(l)] += l[:len(vox) - i]
    mus = np.zeros_like(vox); mus[:len(score)] = score
    # side-chain duck: voice envelope pulls the score down ~6 dB (smooth), never during the climax
    from scipy.ndimage import uniform_filter1d
    env = uniform_filter1d(np.abs(vox.mean(1)), int(0.12 * SR))
    env = np.clip(env / (np.percentile(env[env > 1e-4], 90) + 1e-9), 0, 1)
    env = fftconvolve(env, np.hanning(int(0.8 * SR)) / np.hanning(int(0.8 * SR)).sum(), mode="same")
    tt = np.arange(len(env)) / SR
    protect = ((tt > CLIMAX - 0.2) & (tt < DROP - 0.3)).astype(np.float32)
    duck = 10 ** (-6.0 * np.clip(env * 1.4, 0, 1) * (1 - protect) / 20)
    build_db = np.interp(tt, [0, 8, CLIMAX - 0.4, CLIMAX, DROP, 70], [-7, -7, -3, 1.5, 0, 0])   # restrained build -> full eruption
    mix = mus * (duck * 10 ** (build_db / 20))[:, None] * 0.95 + vox
    mix = norm(mix, -17.0, -0.8)
    mix = mix[:int(min(total, 61.5) * SR)]
    fo = int(2.0 * SR); mix[-fo:] *= np.linspace(1, 0, fo)[:, None]
    sf.write(f"{OUT}/opening_score_{voice}.wav", mix, SR, subtype="PCM_16")
    sf.write(f"{EXP}/opening_score_{voice}.wav", mix, SR, subtype="PCM_16")
    meta[voice] = {"starts": [round(s, 2) for s in starts], "core": [round(c, 2) for c in core], "length": round(len(mix) / SR, 2)}
    print(voice, meta[voice]["starts"])
sf.write(f"{EXP}/score_only_A.wav", norm(score, -16), SR, subtype="PCM_16")
sf.write(f"{EXP}/score_only_B_alternate.wav", norm(alt if alt.shape[1] == 2 else np.repeat(alt, 2, 1), -16), SR, subtype="PCM_16")

# ---------------- in-world narrator lines (closer, less tail)
lines = {}
for p in sorted(glob.glob(f"{RAW}/vo_david_g*.mp3")):
    n = os.path.basename(p)[9:-4]
    y = norm(voice_chain(load(f"vo_david_{n}"), 0.07), -16.5)
    sf.write(f"{OUT}/ov_{n}.wav", y, SR, subtype="PCM_16")
    lines[n] = round(len(librosa.effects.trim(load(f"vo_david_{n}").mean(1), top_db=45)[0]) / SR, 2)
TEXT = {"g1": "Your lantern sleeps.", "g2": "Bring your hands together. Strike the stones.", "g3": "Again.", "g4": "Harder... let it catch.",
        "g5": "There.", "g6": "Hold it in your left hand... and never let it die.", "g7": "Now look up. Find the moon.",
        "g8": "The moon is your only clock. When it touches the earth... the night is lost.", "g9": "Rise."}

# ---------------- ambience + one-shots
def mono(n): return load(n).mean(1)
def seamless(y, xf=1.5):
    n = int(xf * SR); w = np.linspace(0, 1, n); y = y.copy()
    y[:n] = y[:n] * np.sqrt(w) + y[-n:] * np.sqrt(1 - w); return y[:-n]
for n, t in {"amb_grass_close": -27, "amb_spruce_far": -29, "amb_fog_air": -33, "flame_steady": -24}.items():
    sf.write(f"{OUT}/os_{n}.wav", norm(seamless(mono(n)), t), SR, subtype="PCM_16")
for n, t in {"grass_gust_a": -24, "grass_gust_b": -25, "fence_creak_a": -27, "fence_creak_b": -27, "stone_a": -17, "stone_b": -17,
             "stone_c": -17, "stone_d": -17, "ember_breath": -23, "lantern_bloom": -16, "cloak_shift": -28, "owl_far_b": -28, "deep_pulse": -13}.items():
    y = mono(n); y, _ = librosa.effects.trim(y, top_db=48)
    fo = min(int(0.15 * SR), len(y) // 3); y = y.copy(); y[-fo:] *= np.linspace(1, 0, fo) ** 2
    sf.write(f"{OUT}/os_{n}.wav", norm(y.astype(np.float32), t), SR, subtype="PCM_16")

json.dump({"mixes": meta, "lines": [{"id": k, "text": TEXT[k], "dur": v} for k, v in lines.items()]}, open(f"{DATA}/opening_audio.json", "w"), indent=1)
print("opening audio mastered")
