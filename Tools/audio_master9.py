"""Slice the generated frost-earth footstep sequences into single steps -> Resources/Audio/jf_step_01..14 (old squishy ones backed up)."""
import os, shutil, glob, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from pedalboard import Pedalboard, HighpassFilter, LowShelfFilter, HighShelfFilter, Limiter
SR = 48000; RAW = r"C:/Dev/work/audio/raw9"; OUT = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
BK = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/old_steps"; os.makedirs(BK, exist_ok=True)
meter = pyln.Meter(SR, block_size=0.1)
old = []
for f in sorted(glob.glob(f"{OUT}/jf_step_*.wav")):
    if not os.path.exists(f"{BK}/{os.path.basename(f)}"): shutil.copyfile(f, f"{BK}/{os.path.basename(f)}")
    y, sr = sf.read(f"{BK}/{os.path.basename(f)}", dtype="float32")
    if y.ndim > 1: y = y.mean(1)
    old.append(np.sqrt(np.mean(y ** 2)) + 1e-9)
ref_rms = float(np.median(old)) * 0.6                       # quieter than the grass squish
cands = []
for f in sorted(glob.glob(f"{RAW}/steps_*.mp3")):
    y, _ = librosa.load(f, sr=SR, mono=True)
    on = librosa.onset.onset_detect(y=y, sr=SR, backtrack=True, units="samples", pre_max=8, post_max=8, delta=0.12, wait=int(0.3 * SR / 512))
    for o in on:
        seg = y[max(0, o - int(0.01 * SR)): o + int(0.42 * SR)].copy()
        if len(seg) < int(0.3 * SR): continue
        pk = np.abs(seg).max(); rms = np.sqrt(np.mean(seg ** 2))
        if pk < 0.02: continue
        cands.append((rms / pk, seg))
cands.sort(key=lambda c: -c[0])                            # fuller, less clicky steps first
picked = [c[1] for c in cands[:14]]
print("candidates", len(cands), "picked", len(picked))
fx = Pedalboard([HighpassFilter(70), LowShelfFilter(160, 2.0), HighShelfFilter(7000, -4.0)])
for i, seg in enumerate(picked):
    seg = fx(seg[None, :].astype(np.float32), SR)[0]
    n = len(seg); env = np.ones(n); f = int(0.12 * SR); env[-f:] = np.linspace(1, 0, f) ** 2; env[:int(0.004 * SR)] = np.linspace(0, 1, int(0.004 * SR))
    seg = seg * env
    seg *= ref_rms / (np.sqrt(np.mean(seg ** 2)) + 1e-9)
    seg = Pedalboard([Limiter(threshold_db=-3, release_ms=60)])(seg[None, :].astype(np.float32), SR)[0]
    sf.write(f"{OUT}/jf_step_{i + 1:02d}.wav", seg.astype(np.float32), SR, subtype="PCM_16")
print("STEPS_DONE")
