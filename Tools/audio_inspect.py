import sys, glob, os, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
np.set_printoptions(precision=1, suppress=True, linewidth=200)
RAW = r"C:/Dev/work/audio/raw"
files = sorted(glob.glob(f"{RAW}/*.wav"))
for f in files:
    y, sr = sf.read(f, always_2d=True)
    n = os.path.basename(f)[:-4]
    mono = y.mean(1)
    lufs = pyln.Meter(sr).integrated_loudness(y) if len(mono) > sr * 0.5 else float('nan')
    peak = 20 * np.log10(np.abs(y).max() + 1e-9)
    hop = int(sr * 0.25)
    rms = librosa.feature.rms(y=mono, frame_length=hop * 2, hop_length=hop)[0]
    env = 20 * np.log10(rms + 1e-6)
    on = librosa.onset.onset_strength(y=mono, sr=sr, hop_length=512)
    top = np.argsort(-on)[:3]
    tt = sorted([round(float(librosa.frames_to_time(i, sr=sr, hop_length=512)), 2) for i in top])
    cen = librosa.feature.spectral_centroid(y=mono, sr=sr).mean()
    line = f"{n:24s} {len(mono)/sr:5.1f}s ch{y.shape[1]} LUFS {lufs:6.1f} pk {peak:5.1f} cent {cen:6.0f}Hz onsets {tt}"
    print(line)
    if n.startswith("mus_"):
        print("   env(0.25s):", env.round(0))
    if n == "sfx_temple_bell":
        f0 = librosa.yin(mono[int(0.1*sr):int(1.5*sr)], fmin=80, fmax=1200, sr=sr)
        S = np.abs(np.fft.rfft(mono[:sr*2] * np.hanning(sr*2))); fr = np.fft.rfftfreq(sr*2, 1/sr)
        pk = fr[np.argsort(-S)[:8]]
        print("   yin median f0", np.median(f0), "spectral peaks", np.sort(pk).round(0))
