"""ASTHI v0.5 mastering:
  jm_garden.wav / jm_gate.wav   <- the creator's Suno cues ("The Garden Below", "The First Gate"), loudness-matched, gentle edges
  jv_m1 / jv_m2 / jv_l1         <- the moon clock and the lost night (trailer voice chain)
  jx_night_drone, jx_heartbeat, jx_gorge_wind, jx_lantern_gutter, jf_frost_01..   <- SFX (frost steps sliced into single steps)
  opening_score_<voice>.wav     <- the NEW minimal opening: wind, a sub drone, a distant drum creeping in, a held breath of silence,
                                   one braam + sub boom on "...is you." (same line timings as before, so the visuals stay in sync)
"""
import os, json, glob, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from scipy.signal import fftconvolve, butter, sosfilt
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowShelfFilter, HighShelfFilter, PeakFilter, Distortion, LowpassFilter

SR = 48000
RAW6 = r"C:/Dev/work/audio/raw6"; RAW3 = r"C:/Dev/work/audio/raw3"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
EXP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/v05"
SUNO = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/suno"
os.makedirs(EXP, exist_ok=True)
meter = pyln.Meter(SR); rng = np.random.default_rng(6)

def load(p, mono=False):
    y, _ = librosa.load(p, sr=SR, mono=mono)
    if mono: return y.astype(np.float32)
    return (y.T if y.ndim == 2 else np.repeat(y[:, None], 2, 1)).astype(np.float32)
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
def seamless(y, xf=1.5):
    n = int(xf * SR); w = np.linspace(0, 1, n); y = y.copy()
    w2 = w[:, None] if y.ndim == 2 else w
    y[:n] = y[:n] * np.sqrt(w2) + y[-n:] * np.sqrt(1 - w2); return y[:-n]
def edges(y, fi, fo):
    y = y.copy(); a, b = int(fi * SR), int(fo * SR)
    if a: y[:a] *= np.linspace(0, 1, a)[:, None] if y.ndim == 2 else np.linspace(0, 1, a)
    if b: y[-b:] *= (np.linspace(1, 0, b) ** 1.5)[:, None] if y.ndim == 2 else np.linspace(1, 0, b) ** 1.5
    return y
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
HALL = ir(5.5, (6.0, 4.2, 1.8), 0.04)
ROOM = ir(0.9, (0.7, 0.55, 0.3), 0.012)[:, 0]
def voice_chain(m, wet):
    m, _ = librosa.effects.trim(m, top_db=45); m = np.concatenate([np.zeros(int(0.02 * SR)), m]).astype(np.float32)
    dry = Pedalboard([HighpassFilter(62), LowShelfFilter(115, 3.0), PeakFilter(240, -1.5, 1.0), PeakFilter(3100, 2.2, 0.9),
                      HighShelfFilter(10500, -1.0), Compressor(threshold_db=-21, ratio=3.5, attack_ms=6, release_ms=140)])(m[None, :].copy(), SR)[0]
    grit = Pedalboard([Distortion(drive_db=7), LowpassFilter(7000)])(dry[None, :].copy(), SR)[0]
    dry = dry * 0.85 + grit * 0.15 * (np.abs(dry).max() / (np.abs(grit).max() + 1e-6))
    room = fftconvolve(dry, ROOM)[:len(dry)] * 0.08
    out = np.stack([dry + room, dry + room], 1)
    tail = np.stack([fftconvolve(dry, HALL[:, c]) for c in range(2)], 1)
    tail = sosfilt(butter(2, 180, "high", fs=SR, output="sos"), tail, axis=0)
    out = np.concatenate([out, np.zeros((len(tail) - len(out), 2), np.float32)]) + tail * wet
    return out.astype(np.float32)
def put(buf, y, t, g=1.0):
    i = int(t * SR); n = min(len(y), len(buf) - i)
    if n > 0: buf[i:i + n] += y[:n] * g

# ---------------------------------------------------------------- the creator's Suno cues
for src, dst in (("garden_below", "jm_garden"), ("first_gate", "jm_gate")):
    y = load(f"{SUNO}/{src}.mp3")
    y = edges(norm(y, -15.0, -1.0), 0.15, 2.5)
    sf.write(f"{OUT}/{dst}.wav", y, SR, subtype="PCM_16"); print(dst, round(len(y) / SR, 1), "s")

# ---------------------------------------------------------------- voice lines
dur = {}
for k in ("m1", "m2", "l1"):
    p = f"{RAW6}/vo_{k}.wav" if os.path.exists(f"{RAW6}/vo_{k}.wav") else f"{RAW6}/vo_{k}.mp3"
    m = load(p, mono=True)
    y = norm(voice_chain(m, 0.14 if k != "m2" else 0.08), -17.0)
    sf.write(f"{OUT}/jv_{k}.wav", y, SR, subtype="PCM_16")
    dur[k] = round(len(librosa.effects.trim(m, top_db=45)[0]) / SR, 2)

# ---------------------------------------------------------------- SFX
def sfx(name): return load(f"{RAW6}/{name}.mp3", mono=True)
sf.write(f"{OUT}/jx_night_drone.wav", norm(seamless(sfx("night_drone"), 2.5), -24.0), SR, subtype="PCM_16")
sf.write(f"{OUT}/jx_gorge_wind.wav", norm(seamless(sfx("gorge_wind"), 2.0), -24.0), SR, subtype="PCM_16")
for n, t in (("heartbeat", -17.0), ("lantern_gutter", -20.0)):
    y, _ = librosa.effects.trim(sfx(n), top_db=50); sf.write(f"{OUT}/jx_{n}.wav", norm(edges(y, 0.0, 0.08), t), SR, subtype="PCM_16")
# frost steps: slice single crunches
fs = sfx("frost_steps")
on = librosa.onset.onset_detect(y=fs, sr=SR, units="samples", backtrack=True, delta=0.12)
steps = []
for a, b in zip(on, list(on[1:]) + [len(fs)]):
    seg = fs[max(0, a - int(0.01 * SR)):min(b, a + int(0.55 * SR))]
    if len(seg) < 0.12 * SR or np.abs(seg).max() < 0.05: continue
    steps.append(edges(seg, 0.003, 0.08))
for i, s in enumerate(steps[:10]): sf.write(f"{OUT}/jf_frost_{i + 1:02d}.wav", norm(s, -21.0), SR, subtype="PCM_16")
print("frost steps", min(10, len(steps)))

ja = json.load(open(f"{DATA}/journey_audio.json"))
ja["lines"].update(dur); ja["jm_garden"] = 70.0; ja["jm_gate"] = 55.5; ja["frost_steps"] = min(10, len(steps))
json.dump(ja, open(f"{DATA}/journey_audio.json", "w"), indent=1)

# ---------------------------------------------------------------- the new opening: minimal, suspense
meta = json.load(open(f"{DATA}/opening_audio.json"))
LEN = 61.5
breath = norm(seamless(sfx("open_breath"), 2.0), -30.0)
drone = norm(seamless(sfx("night_drone"), 2.5), -27.0)
pulse = norm(seamless(sfx("open_pulse"), 1.5), -26.0)
riser = norm(librosa.effects.trim(sfx("open_riser"), top_db=50)[0], -18.0)
braam = norm(librosa.effects.trim(sfx("open_braam"), top_db=50)[0], -14.0)
boom = norm(librosa.effects.trim(sfx("open_sub"), top_db=50)[0], -15.0)
def bed(y, total):
    reps = int(total * SR / len(y)) + 2
    return np.tile(y, reps)[:int(total * SR)]
tt = np.arange(int(LEN * SR)) / SR
for voice, mx in meta["mixes"].items():
    starts = mx["starts"]; DROP = starts[6]; HOLD = starts[5] + mx["core"][5] + 0.8
    ls = []
    for i in range(1, 8):
        p = f"{RAW3}/vo_{voice}_m{i}.wav" if os.path.exists(f"{RAW3}/vo_{voice}_m{i}.wav") else f"{RAW3}/vo_{voice}_m{i}.mp3"
        ls.append(norm(voice_chain(load(p, mono=True), 0.2 if i < 7 else 0.32), -19.0))
    out = np.zeros((int(LEN * SR), 2), np.float32)
    # wind: always there, ducked to a whisper in the held breath before the drop
    wenv = np.interp(tt, [0, 2.5, HOLD, HOLD + 1.0, DROP - 0.3, DROP + 2, LEN], [0, 1, 1, 0.25, 0.25, 0.8, 0.5])
    out += np.stack([bed(breath, LEN), np.roll(bed(breath, LEN), int(0.37 * SR))], 1) * wenv[:, None]
    # sub drone: creeps up under the story, vanishes for the held breath, returns under "...is you."
    denv = np.interp(tt, [0, 5, 20, HOLD, HOLD + 0.6, DROP, DROP + 1.5, LEN - 4, LEN], [0, 0, 0.55, 0.9, 0, 0, 0.7, 0.45, 0])
    out += np.stack([bed(drone, LEN)] * 2, 1) * denv[:, None]
    # distant drum: enters at "So one man... gave everything", grows, stops dead before the drop
    penv = np.interp(tt, [0, starts[3] - 0.5, starts[3] + 2, HOLD - 0.2, HOLD + 0.2, LEN], [0, 0, 0.35, 0.95, 0, 0])
    pb = bed(pulse, LEN); out += np.stack([pb, pb], 1) * penv[:, None]
    # the held breath -> riser -> braam + sub boom on "...is you."
    put(out, np.stack([riser, riser], 1), DROP - len(riser) / SR + 0.05, 0.85)
    put(out, np.stack([braam, braam], 1), DROP - 0.02, 1.0)
    put(out, np.stack([boom, boom], 1), DROP - 0.02, 0.9)
    # voice
    vox = np.zeros_like(out)
    for l, s in zip(ls, starts): put(vox, l, s, 1.0)
    from scipy.ndimage import uniform_filter1d
    env = uniform_filter1d(np.abs(vox.mean(1)), int(0.15 * SR)); env = np.clip(env / (np.percentile(env[env > 1e-4], 90) + 1e-9), 0, 1)
    duck = 10 ** (-4.5 * np.clip(env * 1.3, 0, 1) / 20)
    mix = out * duck[:, None] + vox
    mix = norm(mix, -18.0, -1.0)
    mix = edges(mix, 0.0, 2.5)
    sf.write(f"{OUT}/opening_score_{voice}.wav", mix, SR, subtype="PCM_16")
    sf.write(f"{EXP}/opening_score_{voice}.wav", mix, SR, subtype="PCM_16")
    print("opening", voice, "drop at", DROP)
print("mastered v0.5")
