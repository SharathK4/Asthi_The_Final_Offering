"""ASTHI v0.5b — the opening scored with the creator's chosen Suno cue "The Last Offering (Prologue)".
Its great low hit (47.07 s in the cue) is placed exactly on "...is you." (47.3 s); the cold wind bed stays under it; the score
ducks ~5 dB under the trailer voice. Same line timings as before, so the visuals stay in sync.
python -I audio_master7.py  ->  Resources/Audio/opening_score_<voice>.wav (+ listening copies in Audio_Exports/v05)
"""
import os, json, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from scipy.signal import fftconvolve, butter, sosfilt
from scipy.ndimage import uniform_filter1d
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowShelfFilter, HighShelfFilter, PeakFilter, Distortion, LowpassFilter

SR = 48000
RAW6 = r"C:/Dev/work/audio/raw6"; RAW3 = r"C:/Dev/work/audio/raw3"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
EXP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/v05"
CUE = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/suno/prologue.mp3"
CUE_HIT = 47.07
os.makedirs(EXP, exist_ok=True)
meter = pyln.Meter(SR); rng = np.random.default_rng(7)

def load(p, mono=False):
    y, _ = librosa.load(p, sr=SR, mono=mono)
    if mono: return y.astype(np.float32)
    return (y.T if y.ndim == 2 else np.repeat(y[:, None], 2, 1)).astype(np.float32)
def norm(y, t, peak=-1.0):
    yy = y if y.ndim == 2 else y[:, None]
    l = meter.integrated_loudness(yy if len(yy) > SR // 2 else np.concatenate([yy, np.zeros((SR // 2, yy.shape[1]), np.float32)]))
    if np.isfinite(l): y = y * 10 ** ((t - l) / 20)
    yy = y if y.ndim == 2 else y[:, None]
    yy = Pedalboard([Limiter(threshold_db=peak, release_ms=90)])(yy.T.astype(np.float32).copy(), SR).T
    return (yy if y.ndim == 2 else yy[:, 0]).astype(np.float32)
def ir(length, rts, pre=0.03):
    n = int(length * SR); t = np.arange(n) / SR; chans = []
    for c in range(2):
        out = np.zeros(n, np.float32)
        for (lo, hi), rt in zip([(None, 350), (350, 2800), (2800, None)], rts):
            s = butter(4, hi, "low", fs=SR, output="sos") if lo is None else (butter(4, lo, "high", fs=SR, output="sos") if hi is None else butter(4, [lo, hi], "band", fs=SR, output="sos"))
            out += sosfilt(s, rng.standard_normal(n)) * np.exp(-6.9 * t / rt)
        out *= np.clip(t / 0.06, 0, 1); out = np.concatenate([np.zeros(int(pre * SR)), out]).astype(np.float32)
        chans.append(out / np.sqrt((out ** 2).sum()))
    return np.stack(chans, 1)
HALL = ir(5.5, (6.0, 4.2, 1.8), 0.04); ROOM = ir(0.9, (0.7, 0.55, 0.3), 0.012)[:, 0]
def voice_chain(m, wet):
    m, _ = librosa.effects.trim(m, top_db=45); m = np.concatenate([np.zeros(int(0.02 * SR)), m]).astype(np.float32)
    dry = Pedalboard([HighpassFilter(62), LowShelfFilter(115, 3.0), PeakFilter(240, -1.5, 1.0), PeakFilter(3100, 2.4, 0.9),
                      HighShelfFilter(10500, -1.0), Compressor(threshold_db=-21, ratio=3.5, attack_ms=6, release_ms=140)])(m[None, :].copy(), SR)[0]
    grit = Pedalboard([Distortion(drive_db=7), LowpassFilter(7000)])(dry[None, :].copy(), SR)[0]
    dry = dry * 0.85 + grit * 0.15 * (np.abs(dry).max() / (np.abs(grit).max() + 1e-6))
    out = np.stack([dry, dry], 1) + (fftconvolve(dry, ROOM)[:len(dry)] * 0.08)[:, None]
    tail = sosfilt(butter(2, 180, "high", fs=SR, output="sos"), np.stack([fftconvolve(dry, HALL[:, c]) for c in range(2)], 1), axis=0)
    return (np.concatenate([out, np.zeros((len(tail) - len(out), 2), np.float32)]) + tail * wet).astype(np.float32)
def put(buf, y, t, g=1.0):
    i = int(round(t * SR))
    if i < 0: y = y[-i:]; i = 0
    n = min(len(y), len(buf) - i)
    if n > 0: buf[i:i + n] += y[:n] * g

LEN = 61.5
meta = json.load(open(f"{DATA}/opening_audio.json"))
cue = norm(load(CUE), -16.0, -1.0)
cue = Pedalboard([HighpassFilter(24)])(cue.T.copy(), SR).T
breath = load(f"{RAW6}/open_breath.mp3", mono=True)
breath = norm(np.tile(breath, int(LEN * SR / len(breath)) + 2)[:int(LEN * SR)], -31.0)
tt = np.arange(int(LEN * SR)) / SR
for voice, mx in meta["mixes"].items():
    starts = mx["starts"]; DROP = starts[6]
    out = np.zeros((int(LEN * SR), 2), np.float32)
    put(out, cue, DROP - CUE_HIT, 1.0)                                       # the cue's great hit lands on "...is you."
    wenv = np.interp(tt, [0, 2.0, LEN - 3, LEN], [0, 1, 1, 0.6])
    out += np.stack([breath, np.roll(breath, int(0.37 * SR))], 1) * wenv[:, None] * 0.8
    vox = np.zeros_like(out)
    for i, s in enumerate(starts):
        p = f"{RAW3}/vo_{voice}_m{i + 1}.wav" if os.path.exists(f"{RAW3}/vo_{voice}_m{i + 1}.wav") else f"{RAW3}/vo_{voice}_m{i + 1}.mp3"
        put(vox, norm(voice_chain(load(p, mono=True), 0.2 if i < 6 else 0.32), -18.5), s, 1.0)
    env = uniform_filter1d(np.abs(vox.mean(1)), int(0.15 * SR)); env = np.clip(env / (np.percentile(env[env > 1e-4], 90) + 1e-9), 0, 1)
    env = np.convolve(env, np.hanning(int(0.6 * SR)) / np.hanning(int(0.6 * SR)).sum(), mode="same")
    protect = ((tt > DROP - 0.15) & (tt < DROP + 2.5)).astype(np.float32)      # never duck the hit itself
    duck = 10 ** (-5.0 * np.clip(env * 1.3, 0, 1) * (1 - protect) / 20)
    mix = out * duck[:, None] + vox
    mix = norm(mix, -17.0, -1.0)
    fo = int(2.5 * SR); mix[-fo:] *= (np.linspace(1, 0, fo) ** 1.5)[:, None]
    sf.write(f"{OUT}/opening_score_{voice}.wav", mix, SR, subtype="PCM_16")
    sf.write(f"{EXP}/opening_score_{voice}_suno.wav", mix, SR, subtype="PCM_16")
    print("opening", voice, "cue offset", round(DROP - CUE_HIT, 2))
print("opening rescored with the Suno prologue")
