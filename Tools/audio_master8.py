"""ASTHI — the boss fight's sound: ElevenLabs SFX (raw8) -> Resources/Audio/bx_*.wav, trailer-voice lines -> jv_b*.wav,
score cues -> jm_boss_intro / jm_boss_end, and the creator's Suno boss track -> jm_boss (full) + jm_boss_lo (low-passed layer
for the adaptive bed: calm circling = low layer, attacks / staggers = full).
python -I audio_master8.py
"""
import os, shutil, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from scipy.signal import fftconvolve, butter, sosfilt
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowShelfFilter, PeakFilter, HighShelfFilter, Distortion, LowpassFilter, Reverb

SR = 48000
RAW = r"C:/Dev/work/audio/raw8"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
EXP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/boss"
SUNO_SRC = r"C:/Users/Sharath/Downloads/The Last Offering (Boss Fight) - usesuno.com.mp3"
SUNO = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/suno/boss.mp3"
os.makedirs(EXP, exist_ok=True); os.makedirs(os.path.dirname(SUNO), exist_ok=True)
meter = pyln.Meter(SR); rng = np.random.default_rng(11)

def load(p, mono=False):
    y, _ = librosa.load(p, sr=SR, mono=mono)
    if mono: return y.astype(np.float32)
    return (y.T if y.ndim == 2 else np.repeat(y[:, None], 2, 1)).astype(np.float32)

def norm(y, t, peak=-1.0):
    yy = y if y.ndim == 2 else y[:, None]
    pad = yy if len(yy) > SR // 2 else np.concatenate([yy, np.zeros((SR // 2, yy.shape[1]), np.float32)])
    l = meter.integrated_loudness(pad)
    if np.isfinite(l): y = y * 10 ** ((t - l) / 20)
    yy = y if y.ndim == 2 else y[:, None]
    yy = Pedalboard([Limiter(threshold_db=peak, release_ms=90)])(yy.T.astype(np.float32).copy(), SR).T
    return (yy if y.ndim == 2 else yy[:, 0]).astype(np.float32)

def trim(y, db=48):
    m = y if y.ndim == 1 else y.mean(1)
    _, (a, b) = librosa.effects.trim(m, top_db=db)
    a = max(0, a - int(0.005 * SR)); b = min(len(m), b + int(0.08 * SR))
    y = y[a:b].copy()
    f = min(len(y) // 4, int(0.05 * SR))
    if f > 0:
        w = np.linspace(1, 0, f) ** 2
        if y.ndim == 1: y[-f:] *= w
        else: y[-f:] *= w[:, None]
    return y

def loopify(y, xf):
    n = int(xf * SR); head, tail = y[:n], y[-n:]
    w = np.linspace(0, 1, n)[:, None] if y.ndim == 2 else np.linspace(0, 1, n)
    body = y[n:-n].copy() if len(y) > 3 * n else y[n:].copy()
    mix = tail * np.cos(w * np.pi / 2) + head * np.sin(w * np.pi / 2)
    return np.concatenate([mix, body]).astype(np.float32)

def write(name, y):
    sf.write(f"{OUT}/{name}.wav", y, SR, subtype="PCM_16")
    sf.write(f"{EXP}/{name}.wav", y, SR, subtype="PCM_16")

# ---- SFX: (raw name, out name, LUFS, mono/spatial, loop)
SFX = [
    ("roar_rise", "bx_roar_rise", -12, True, False), ("roar_pain", "bx_roar_pain", -12, True, False),
    ("roar_final", "bx_roar_final", -11, True, False), ("death_groan", "bx_death_groan", -14, True, False),
    ("hiss", "bx_hiss", -17, True, False), ("coil_rush", "bx_coil_rush", -15, True, False),
    ("water_surge", "bx_water_surge", -14, True, False), ("splash_fall", "bx_splash_fall", -12, True, False),
    ("frost_charge", "bx_frost_charge", -16, True, False), ("frost_lance", "bx_frost_lance", -15, True, False),
    ("ice_shatter", "bx_ice_shatter", -14, True, False), ("parry_perfect", "bx_parry_perfect", -12, False, False),
    ("block_heavy", "bx_block_heavy", -14, True, False), ("hurt", "bx_hurt", -13, False, False),
    ("bow_raise", "bx_bow_raise", -19, True, False), ("bow_draw", "bx_bow_draw", -18, True, False),
    ("bow_release", "bx_bow_release", -15, True, False), ("arrow_fly", "bx_arrow_fly", -17, True, False),
    ("arrow_hit_scale", "bx_arrow_hit_scale", -14, True, False), ("arrow_hit_eye", "bx_arrow_hit_eye", -12, True, False),
    ("sword_draw", "bx_sword_draw", -18, True, False), ("sword_ember", "bx_sword_ember", -16, True, False),
    ("finisher_slash", "bx_finisher_slash", -11, False, False), ("slowmo_in", "bx_slowmo_in", -15, False, False),
    ("ice_thaw", "bx_ice_thaw", -18, False, False), ("heartbeat_slow", "bx_heartbeat", -17, False, True),
    ("blizzard", "bx_blizzard", -21, False, True),
]
for raw, name, lufs, mono, loop in SFX:
    y = load(f"{RAW}/{raw}.mp3", mono=mono)
    if not loop: y = trim(y)
    else: y = loopify(y, 2.0 if raw == "blizzard" else 0.25)
    # body: the serpent sounds get weight below 120 Hz; small props stay clean
    if raw.startswith(("roar", "death", "splash", "water", "coil")):
        y = (Pedalboard([LowShelfFilter(90, 3.5), HighpassFilter(28)])((y[None, :] if y.ndim == 1 else y.T).copy(), SR))
        y = y[0] if mono else y.T
    write(name, norm(y, lufs, -1.0))
    print(name, f"{len(y) / SR:.2f}s")

# ---- the swing whoosh for the sword (pitched variants of the arrow fly, short)
fly = trim(load(f"{RAW}/arrow_fly.mp3", mono=True))
for i, st in enumerate([3, 5, 7]):
    w = librosa.effects.pitch_shift(fly[: int(0.7 * SR)], sr=SR, n_steps=-st)
    w = Pedalboard([HighpassFilter(140), LowpassFilter(5200)])(w[None, :].copy(), SR)[0]
    f = np.linspace(0, 1, len(w)); w *= np.sin(f * np.pi) ** 0.7
    write(f"bx_swing_{i + 1}", norm(w.astype(np.float32), -17, -1.0))

# ---- voice: the hoarse trailer narrator (same chain family as the opening)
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
HALL = ir(4.5, (5.0, 3.6, 1.5), 0.04)
for i in range(1, 6):
    m = load(f"{RAW}/vo_b{i}.mp3", mono=True)
    m, _ = librosa.effects.trim(m, top_db=45); m = np.concatenate([np.zeros(int(0.02 * SR)), m]).astype(np.float32)
    dry = Pedalboard([HighpassFilter(62), LowShelfFilter(115, 3.0), PeakFilter(240, -1.5, 1.0), PeakFilter(3100, 2.4, 0.9),
                      HighShelfFilter(10500, -1.0), Compressor(threshold_db=-21, ratio=3.5, attack_ms=6, release_ms=140)])(m[None, :].copy(), SR)[0]
    grit = Pedalboard([Distortion(drive_db=7), LowpassFilter(7000)])(dry[None, :].copy(), SR)[0]
    dry = dry * 0.85 + grit * 0.15 * (np.abs(dry).max() / (np.abs(grit).max() + 1e-6))
    tail = sosfilt(butter(2, 180, "high", fs=SR, output="sos"), np.stack([fftconvolve(dry, HALL[:, c]) for c in range(2)], 1), axis=0)
    out = np.concatenate([np.stack([dry, dry], 1), np.zeros((len(tail) - len(dry), 2), np.float32)]) + tail * 0.22
    write(f"jv_b{i}", norm(trim(out.astype(np.float32), 60), -15.0, -1.0))
    print(f"jv_b{i}")

# ---- score cues
write("jm_boss_intro", norm(load(f"{RAW}/music_boss_intro_401.wav"), -14.0, -0.8))
write("jm_boss_end", norm(load(f"{RAW}/music_boss_end_402.wav"), -15.0, -0.8))

# ---- the creator's Suno boss track: an adaptive bed under the fight (kept low: the fight is the sound)
if not os.path.exists(SUNO): shutil.copyfile(SUNO_SRC, SUNO)
s = load(SUNO)
s = loopify(s, 3.0)
full = norm(s, -20.0, -2.0)
lo = Pedalboard([LowpassFilter(620), LowShelfFilter(120, 2.0)])(full.T.copy(), SR).T
lo = norm(lo.astype(np.float32), -23.0, -3.0)
write("jm_boss", full); write("jm_boss_lo", lo)
print("jm_boss", f"{len(full) / SR:.1f}s")
print("AUDIO8_DONE")
