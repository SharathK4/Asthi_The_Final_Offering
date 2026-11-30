"""Master the journey audio: trailer voice lines (same chain as the opening), SFX, the two cues.
python -I audio_master5.py -> Resources/Audio/jv_j*.wav, jx_*.wav, jm_garden.wav, jm_gate.wav ; Resources/Data/journey_audio.json
"""
import os, glob, json, shutil, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from pedalboard import Pedalboard, HighpassFilter, LowShelfFilter, PeakFilter, HighShelfFilter, Compressor, Reverb, Limiter

RAW = r"C:/Dev/work/audio/raw5"
OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
DATA = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Data"
EXP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/journey"
os.makedirs(EXP, exist_ok=True)
SR = 48000
meter = pyln.Meter(SR)

def load(p, mono=False):
    y, _ = librosa.load(p, sr=SR, mono=mono)
    if y.ndim == 1 and not mono: y = np.stack([y, y])
    return y.astype(np.float32)
def norm(y, target):
    l = meter.integrated_loudness(y.T if y.ndim > 1 else y)
    return y * 10 ** ((target - l) / 20) if np.isfinite(l) else y
def save(name, y):
    sf.write(f"{OUT}/{name}.wav", np.clip(y, -0.98, 0.98).T if y.ndim > 1 else np.clip(y, -0.98, 0.98), SR, subtype="PCM_16")

voice = Pedalboard([HighpassFilter(62), LowShelfFilter(115, 3.0), PeakFilter(240, -1.5, 1.0), PeakFilter(3100, 2.2, 0.9),
                    HighShelfFilter(10500, -1.0), Compressor(-22, 3.5, 4, 120), Reverb(room_size=0.32, damping=0.7, wet_level=0.08, dry_level=1.0), Limiter(-1.0)])
lines = json.load(open(f"{RAW}/lines.json"))
info = {"lines": {}}
for k in lines:
    src = [p for p in glob.glob(f"{RAW}/vo_{k}.*") if not p.endswith(".pcm")][0]
    y = load(src, mono=True)
    yt, _ = librosa.effects.trim(y, top_db=42)
    yt = np.concatenate([np.zeros(int(0.05 * SR), np.float32), yt, np.zeros(int(0.35 * SR), np.float32)])
    y2 = voice(np.stack([yt, yt]), SR)
    y2 = norm(y2, -19.0)
    save(f"jv_{k}", y2)
    info["lines"][k] = round(y2.shape[1] / SR, 3)
    print("voice", k, info["lines"][k], "s")

SFX = {"bees_pass_a": (-21, False), "bees_pass_b": (-22, False), "bees_hover": (-26, True), "staff_plant": (-17, False), "shrine_glow": (-20, False),
       "shrine_bell": (-18, False), "beam_hum": (-27, True), "hedge_wind": (-24, True), "door_light": (-23, True), "door_enter": (-18, False),
       "checkpoint_breath": (-25, False)}
def loopify(y, xf=1.0):
    n = int(xf * SR); a, b = y[:, :n], y[:, -n:]; t = np.linspace(0, 1, n, dtype=np.float32)
    return np.concatenate([b * np.cos(t * np.pi / 2) + a * np.sin(t * np.pi / 2), y[:, n:-n]], 1)
for name, (target, loop) in SFX.items():
    y = load(f"{RAW}/{name}.mp3")
    y = Pedalboard([HighpassFilter(35), Limiter(-1.0)])(y, SR)
    if loop: y = loopify(y)
    save(f"jx_{name}", norm(y, target)); print("sfx", name)

for name, take, alt in (("garden", 6101, 6102), ("gate", 6201, 6202)):
    for seed, label in ((take, f"jm_{name}"), (alt, f"jm_{name}_alt")):
        y = load(f"{RAW}/music_{name}_{seed}.wav")
        y = Pedalboard([LowShelfFilter(60, 1.5), Limiter(-0.8)])(y, SR)
        y = norm(y, -18.0)
        if label.endswith("_alt"): sf.write(f"{EXP}/{label}.wav", np.clip(y, -0.98, 0.98).T, SR, subtype="PCM_16")
        else:
            save(label, y); shutil.copy(f"{OUT}/{label}.wav", f"{EXP}/{label}.wav")
            info[label] = round(y.shape[1] / SR, 2)
        print("music", label)
json.dump(info, open(f"{DATA}/journey_audio.json", "w"), indent=1)
print("JOURNEY_AUDIO_DONE")
