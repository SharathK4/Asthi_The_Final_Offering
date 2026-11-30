"""ASTHI audio mastering + spatial timeline builder.

raw ElevenLabs renders + synthesis  ->  Assets/ASTHI/Resources/Audio/*.wav  (48 kHz, 16-bit)
                                      ->  Assets/ASTHI/Resources/Data/{title,story}_timeline.json
                                      ->  Assets/ASTHI/Resources/Haptics/{title,story}_haptics.txt  (100 Hz, L R 0..255)
                                      ->  Asthi_VR/Audio_Exports/*_preview.wav  (binaural-ish stereo previews to listen on the laptop)
"""
import os, json, glob, math, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from scipy.signal import fftconvolve, butter, sosfilt
from pedalboard import Pedalboard, Limiter, HighpassFilter, LowpassFilter, Compressor

SR = 48000
RAW = r"C:/Dev/work/audio/raw"
UNITY = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources"
EXPORT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports"
REF_SONG = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/References/Songs_Inspiration"
for d in (f"{UNITY}/Audio", f"{UNITY}/Data", f"{UNITY}/Haptics", EXPORT):
    os.makedirs(d, exist_ok=True)
meter = pyln.Meter(SR)
rng = np.random.default_rng(42)

# ------------------------------------------------------------------ helpers
def load(name):
    y, sr = sf.read(f"{RAW}/{name}.wav", dtype="float32", always_2d=True)
    if sr != SR: y = librosa.resample(y.T, orig_sr=sr, target_sr=SR).T
    return y

def to_mono(y):
    return y.mean(1) if y.ndim == 2 else y

def trim_lead(y, thr_db=-45, keep=0.01):
    m = np.abs(to_mono(y)); thr = 10 ** (thr_db / 20) * max(m.max(), 1e-9)
    idx = np.argmax(m > thr); s = max(0, idx - int(keep * SR))
    return y[s:]

def fade(y, fin=0.003, fout=0.25):
    y = y.copy(); n = len(y)
    a = min(int(fin * SR), n // 2); b = min(int(fout * SR), n // 2)
    if a: y[:a] *= np.linspace(0, 1, a)[:, None] if y.ndim == 2 else np.linspace(0, 1, a)
    if b: y[-b:] *= (np.linspace(1, 0, b) ** 2)[:, None] if y.ndim == 2 else np.linspace(1, 0, b) ** 2
    return y

def lufs(y):
    yy = y if y.ndim == 2 else y[:, None]
    if len(yy) < SR * 0.45: yy = np.concatenate([yy, np.zeros((int(SR * 0.5), yy.shape[1]), np.float32)])
    return meter.integrated_loudness(yy)

def norm_lufs(y, target, peak_db=-1.0):
    l = lufs(y)
    if np.isfinite(l): y = y * 10 ** ((target - l) / 20)
    pk = np.abs(y).max()
    lim = 10 ** (peak_db / 20)
    if pk > lim:
        board = Pedalboard([Limiter(threshold_db=peak_db, release_ms=120)])
        yy = y if y.ndim == 2 else y[:, None]
        y2 = board(yy.T.astype(np.float32), SR).T
        y = y2 if y.ndim == 2 else y2[:, 0]
    return y.astype(np.float32)

def make_ir(rt_low=4.8, rt_mid=3.6, rt_high=1.6, length=5.0, predelay=0.028):
    n = int(length * SR); t = np.arange(n) / SR
    out = np.zeros(n, np.float32)
    bands = [(None, 400, rt_low), (400, 3000, rt_mid), (3000, None, rt_high)]
    for lo, hi, rt in bands:
        noise = rng.standard_normal(n).astype(np.float32)
        if lo and hi: sos = butter(4, [lo, hi], btype="band", fs=SR, output="sos")
        elif lo: sos = butter(4, lo, btype="high", fs=SR, output="sos")
        else: sos = butter(4, hi, btype="low", fs=SR, output="sos")
        out += sosfilt(sos, noise) * np.exp(-6.9 * t / rt)
    out *= np.clip(t / 0.06, 0, 1)                          # soft onset of the diffuse field
    er = np.zeros_like(out)
    for d, g in [(0.011, .5), (0.019, .38), (0.027, .3), (0.041, .22), (0.057, .16)]:
        er[int(d * SR)] += g
    ir = np.concatenate([np.zeros(int(predelay * SR), np.float32), out * 0.6 + er])
    return (ir / np.sqrt((ir ** 2).sum())).astype(np.float32)
HALL = make_ir()

def reverb(y, wet=0.2, hp=180):
    m = to_mono(y)
    w = fftconvolve(m, HALL)[:len(m) + int(3.5 * SR)]
    w = sosfilt(butter(2, hp, btype="high", fs=SR, output="sos"), w)
    dry = np.concatenate([m, np.zeros(len(w) - len(m), np.float32)])
    return ((1 - wet * 0.5) * dry + wet * w).astype(np.float32)

def varispeed(y, ratio):
    n = int(len(y) / ratio)
    return np.interp(np.arange(n) * ratio, np.arange(len(y)), y).astype(np.float32)

def save(name, y):
    sf.write(f"{UNITY}/Audio/{name}.wav", y, SR, subtype="PCM_16")
    return name

def seamless_loop(y, xf=1.5):
    n = int(xf * SR); y = y.copy()
    head, tail = y[:n], y[-n:]
    w = np.linspace(0, 1, n) if y.ndim == 1 else np.linspace(0, 1, n)[:, None]
    y[:n] = head * np.sqrt(w) + tail * np.sqrt(1 - w)
    return y[:-n]

CLIPS = {}
def sfx(name, src, target=-20, wet=0.18, trim=True, mono=True, fout=0.35, hp=None, lp=None, gain_db=0.0):
    y = load(src)
    if trim: y = trim_lead(y)
    y = to_mono(y) if mono else y
    if hp or lp:
        fx = []
        if hp: fx.append(HighpassFilter(hp))
        if lp: fx.append(LowpassFilter(lp))
        yy = y[:, None] if y.ndim == 1 else y
        y = Pedalboard(fx)(yy.T.astype(np.float32), SR).T
        y = y[:, 0] if mono else y
    if wet > 0 and mono: y = reverb(y, wet)
    y = fade(y, 0.002, fout)
    y = norm_lufs(y, target) * 10 ** (gain_db / 20)
    CLIPS[name] = y
    return save(name, y)

# ------------------------------------------------------------------ 1. music
mus = load("mus_title_b")
mus = fade(mus, 0.01, 2.5)
# dynamic shaping for impact: hushed void (bells ring clean) -> swell -> a held breath -> the hit at full force
_t = np.arange(len(mus)) / SR
_db = np.interp(_t, [0.0, 5.6, 6.5, 14.8, 15.45, 15.95, 16.0, 40.0],
                    [-10.0, -9.0, -3.0, -2.0, -2.5, -8.0, 0.0, 0.0])
mus = (mus * (10 ** (_db / 20))[:, None]).astype(np.float32)
mus = norm_lufs(mus, -17.0, -1.0)
CLIPS["mus_title"] = mus; save("mus_title", mus)
alt = norm_lufs(fade(load("mus_title_a"), 0.01, 2.5), -17.0, -1.0); save("mus_title_alt", alt)

ref_path = [p for p in glob.glob(f"{REF_SONG}/*.mp3") if "opening for a show" in p][0]
os.system(f'ffmpeg -v error -y -i "{ref_path}" -ar {SR} -ac 2 "{RAW}/ref_story_song.wav"')
story_song = norm_lufs(load("ref_story_song"), -16.5, -1.0)
CLIPS["mus_story_ref"] = story_song; save("mus_story_ref", story_song)

# ------------------------------------------------------------------ 2. designed SFX (title)
bell = to_mono(trim_lead(load("sfx_temple_bell")))[: int(5.5 * SR)]
BELL_F0 = 620.0
NOTES = {"D5": 587.33, "E5": 659.26, "G5": 783.99, "A5": 880.0, "D6": 1174.66}
for nm, f in NOTES.items():
    y = varispeed(bell, f / BELL_F0)
    t = np.arange(len(y)) / SR                       # add a pure glassy partial an octave up for sparkle
    y = y + 0.18 * np.sin(2 * np.pi * 2 * f * t) * np.exp(-t * 1.6) * np.clip(t / 0.004, 0, 1)
    y = fade(reverb(y, 0.32), 0.001, 0.8)
    CLIPS[f"bell_{nm}"] = norm_lufs(y, -21); save(f"bell_{nm}", CLIPS[f"bell_{nm}"])

sfx("swell_eclipse", "sfx_reverse_swell", -16, 0.25, trim=False)
sfx("shimmer_gold", "sfx_gold_shimmer", -24, 0.3, hp=900)
sfx("boom_sub", "sfx_sub_boom", -12, 0.12, fout=1.5)
sfx("ignite_sun", "sfx_sun_ignite", -19, 0.25)
sfx("ignite_vajra", "sfx_vajra_ignite", -20, 0.2)
sfx("conch_call", "sfx_conch", -21, 0.4, trim=False, fout=1.0)
sfx("serpent_far", "sfx_serpent_far", -21, 0.35)
sfx("choir_breath", "sfx_choir_breath", -23, 0.35)
sfx("whoosh_out", "sfx_transition_out", -18, 0.0, trim=False, mono=False)
sfx("ember_tick", "sfx_letter_ignite", -24, 0.25)
sfx("chime_soft", "sfx_chime_soft", -23, 0.3)

# synthesized: sub swell (0-3 s, felt more than heard)
n = int(3.4 * SR); t = np.arange(n) / SR
env = np.clip(t / 2.6, 0, 1) ** 2.2 * np.clip((3.4 - t) / 0.8, 0, 1)
sub = (np.sin(2 * np.pi * 36.71 * t) * 0.7 + np.sin(2 * np.pi * 55.0 * t) * 0.35) * env
air = sosfilt(butter(2, [120, 900], btype="band", fs=SR, output="sos"), rng.standard_normal(n)) * env * 0.05
CLIPS["sub_swell"] = norm_lufs((sub + air).astype(np.float32), -24); save("sub_swell", CLIPS["sub_swell"])

# synthesized: tanpura drone loop on D (Pa Sa Sa Sa-low), jawari bloom
def tanpura_pluck(f, dur=7.0):
    nn = int(dur * SR); tt = np.arange(nn) / SR; y = np.zeros(nn)
    for h in range(1, 28):
        bloom = 1 - np.exp(-tt * (0.6 + h * 0.08))            # higher partials swell in (jawari)
        decay = np.exp(-tt * (0.35 + h * 0.035))
        amp = (1.0 / h ** 0.9) * (0.35 + 0.65 * bloom) * decay
        det = 1 + rng.normal(0, 0.0006)
        y += amp * np.sin(2 * np.pi * f * h * det * tt + rng.uniform(0, 6.28))
    y *= np.clip(tt / 0.01, 0, 1)
    return y
cycle = [(110.0, 0.0), (146.83, 1.2), (146.83, 2.4), (73.42, 3.6)]
L = 9.6; total = np.zeros(int((L * 3) * SR))
for rep in range(5):
    for f, off in cycle:
        st = int((rep * 4.8 + off) * SR)
        p = tanpura_pluck(f)
        e = min(len(total), st + len(p))
        if st < len(total): total[st:e] += p[: e - st]
loop = total[int(L * SR): int(2 * L * SR)]
loop = sosfilt(butter(2, 3800, btype="low", fs=SR, output="sos"), loop)
loop = reverb(loop.astype(np.float32), 0.25)[: len(loop)]
CLIPS["drone_tanpura"] = norm_lufs(loop, -27); save("drone_tanpura", CLIPS["drone_tanpura"])

# ambience beds (mono emitters, seamless)
for nm, src, tgt in [("amb_wind", "amb_wind_night", -30), ("amb_waves", "amb_waves_far", -29), ("amb_void", "amb_void", -33)]:
    y = to_mono(load(src)); y = seamless_loop(y, 1.5)
    CLIPS[nm] = norm_lufs(y, tgt); save(nm, CLIPS[nm])

# ------------------------------------------------------------------ 3. story SFX
sfx("st_wind", "sfx_drought_wind", -22, 0.2)
sfx("st_procession", "sfx_procession", -24, 0.3)
sfx("st_bowl", "sfx_singing_bowl_deep", -21, 0.3)
sfx("st_ethereal", "sfx_ethereal_swell", -23, 0.3)
sfx("st_bone", "sfx_bone_creak", -25, 0.25)
sfx("st_anvil", "sfx_anvil_strike", -17, 0.3)
sfx("st_forge_fire", "sfx_forge_fire", -24, 0.15)
sfx("st_serpent", "sfx_serpent_slither", -20, 0.3)
sfx("st_thunder", "sfx_thunder_strike", -15, 0.2, fout=1.0)
sfx("st_river", "sfx_river_flow", -23, 0.15, fout=2.0)
sfx("st_embers", "sfx_embers_rise", -24, 0.3)

# ------------------------------------------------------------------ 4. timelines
def title_dir(u, v):
    return (u - 0.5) * 150.0, 52.0 - v * 84.0
meta = json.load(open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Title/title_meta.json"))
# visual choreography map time is warped onto the music's real hits
WARP = [[0.0, 0.0], [6.6, 6.4], [16.0, 14.2], [120.0, 118.2]]
def inv_warp(mt):
    for (a0, b0), (a1, b1) in zip(WARP, WARP[1:]):
        if b0 <= mt <= b1: return a0 + (mt - b0) / (b1 - b0) * (a1 - a0)
    return mt
M = {"axis": inv_warp(2.0), "moons": [inv_warp(3.0 + 0.55 * i) for i in range(5)], "eclipse": 6.6,
     "dadhichi": inv_warp(8.4), "vritra": inv_warp(8.7), "waves": inv_warp(11.0), "sun": inv_warp(12.2),
     "vajra": inv_warp(13.6), "titleHit": 16.0, "deva": 17.4, "subtitle": 18.3, "sweep": 21.0, "prompt": 20.5,
     "musicEnd": 32.2}
moons = [meta["moons"][i:i + 2] for i in range(0, len(meta["moons"]), 2)]
cues = []
def cue(clip, t, az=0, el=0, dist=6, vol=1.0, spatial=True, pitch=1.0, onset=0.0, move=None):
    c = {"clip": clip, "t": round(t - onset, 3), "az": az, "el": el, "dist": dist, "vol": vol, "spatial": spatial, "pitch": pitch}
    if move: c["move"] = {"path": [{"az": q[0], "el": q[1], "dist": q[2]} for q in move["path"]], "dur": move["dur"]}
    cues.append(c)
cue("sub_swell", 0.0, spatial=False, vol=0.9)
cue("shimmer_gold", M["axis"], *title_dir(0.501, 0.05), 14, 0.55)
for i, nm in enumerate(["D5", "E5", "G5", "A5", "D6"]):
    az, el = title_dir(*moons[i]); cue(f"bell_{nm}", M["moons"][i], az, el, 14, 0.9)
cue("swell_eclipse", M["eclipse"], *title_dir(0.501, 0.16), 16, 0.85, onset=1.59)
cue("shimmer_gold", M["eclipse"] + 0.3, *title_dir(0.50, 0.20), 16, 0.5)
cue("shimmer_gold", M["eclipse"] + 2.0, *title_dir(0.42, 0.40), 16, 0.4, pitch=0.85)
cue("choir_breath", M["dadhichi"], *title_dir(0.42, 0.42), 14, 0.75)
cue("serpent_far", M["vritra"], *title_dir(0.66, 0.30), 16, 0.8, onset=0.97)
cue("ignite_sun", M["sun"], *title_dir(0.50, 0.66), 11, 0.85, onset=0.17)
cue("ignite_vajra", M["vajra"], *title_dir(0.53, 0.60), 10, 0.8, onset=0.03)
cue("boom_sub", M["titleHit"], spatial=False, vol=0.95, onset=0.11)
for i in range(5):
    cue("ember_tick", M["titleHit"] + 0.11 * i, -15 + 7.5 * i, -20, 4.5, 0.7, pitch=1.0 + 0.04 * i, onset=0.2)
cue("conch_call", M["titleHit"] + 0.6, 0, 22, 25, 0.75)
cue("chime_soft", M["deva"], 0, -26, 4.5, 0.7, onset=0.07)
cue("shimmer_gold", M["subtitle"], 0, -30, 4.5, 0.45, pitch=0.9)
loops = [
    {"clip": "amb_wind", "t": 0.3, "az": 45, "el": 5, "dist": 9, "vol": 0.38, "fadeIn": 6},
    {"clip": "amb_wind", "t": 0.8, "az": 135, "el": 0, "dist": 9, "vol": 0.34, "fadeIn": 6, "offset": 5.0},
    {"clip": "amb_wind", "t": 1.2, "az": -135, "el": 0, "dist": 9, "vol": 0.34, "fadeIn": 6, "offset": 10.0},
    {"clip": "amb_wind", "t": 0.5, "az": -45, "el": 5, "dist": 9, "vol": 0.38, "fadeIn": 6, "offset": 15.0},
    {"clip": "amb_waves", "t": M["waves"], "az": -57, "el": -8, "dist": 12, "vol": 0.75, "fadeIn": 4},
    {"clip": "amb_waves", "t": M["waves"] + 0.4, "az": 57, "el": -7, "dist": 12, "vol": 0.75, "fadeIn": 4, "offset": 9.0},
    {"clip": "drone_tanpura", "t": 23.0, "az": 0, "el": 0, "dist": 3, "vol": 0.7, "fadeIn": 7, "spatial": False},
]
title_tl = {"music": {"clip": "mus_title", "t": 0.0, "vol": 0.9}, "alt": "mus_title_alt", "warp": [{"a": a, "b": b} for a, b in WARP], "marks": M, "cues": cues, "loops": loops,
            "exit": {"clip": "whoosh_out", "vol": 0.9, "fade": 2.2}}

# story: song starts at story t = OFF (4 s epigraph pre-roll); panel layout shared with Unity
OFF = 4.0
PANELS = {
    "drought": {"az": -72, "el": 4, "dist": 8.5, "width": 44, "start": 2.25, "end": 8.6},
    "dadhichi": {"az": -31, "el": 5, "dist": 4.0, "width": 40, "start": 8.45, "end": 15.4},
    "giving": {"az": 31, "el": -3, "dist": 3.6, "width": 40, "start": 15.28, "end": 22.2},
    "forge": {"az": 72, "el": 3, "dist": 5.0, "width": 44, "start": 22.08, "end": 29.0},
    "vritra": {"az": 0, "el": 40, "dist": 10.0, "width": 70, "start": 28.91, "end": 35.8},
    "river": {"az": 0, "el": -40, "dist": 3.4, "width": 56, "start": 35.71, "end": 45.3},
}
smeta = json.load(open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Story/story_meta.json"))["panels"]
def panel_dir(p, uv):
    P = PANELS[p]; hw = P["width"] / 2; hh = hw / 1.6
    return P["az"] + (uv[0] - 0.5) * 2 * hw, P["el"] - (uv[1] - 0.5) * 2 * hh, P["dist"]
cues = []
S = lambda t: t + OFF
cue("amb_void", 0, spatial=False, vol=0.0)  # placeholder removed below
cues.pop()
cue("chime_soft", 0.4, 0, 2, 5, 0.5, onset=0.07)
cue("st_wind", S(1.5), *panel_dir("drought", (0.4, 0.5)), 0.8)
cue("ignite_sun", S(2.25), *panel_dir("drought", smeta["drought"]["sun"]), 0.8, onset=0.17)
cue("st_procession", S(4.0), *panel_dir("drought", (0.25, 0.65)), 0.75)
cue("st_bowl", S(8.45), *panel_dir("dadhichi", smeta["dadhichi"]["tilak"]), 0.85, onset=0.07)
cue("choir_breath", S(10.2), *panel_dir("dadhichi", smeta["dadhichi"]["eye"]), 0.5)
cue("st_ethereal", S(15.28), *panel_dir("giving", (0.5, 0.5)), 0.75)
cue("st_bone", S(15.28 + 2.3), *panel_dir("giving", smeta["giving"]["bone"]), 0.8, onset=0.31)
for i, dt in enumerate([0.0, 1.37, 2.74]):
    cue("st_anvil", S(22.08 + dt), *panel_dir("forge", smeta["forge"]["anvil"]), 0.9, pitch=[1.0, 0.94, 1.07][i], onset=0.03)
cue("st_forge_fire", S(22.08 + 3.9), *panel_dir("forge", smeta["forge"]["anvil"]), 0.7)
path = [panel_dir("vritra", p) for p in [(0.02, 0.34), (0.3, 0.05), (0.48, 0.22), (0.8, 0.45), (0.65, 0.85)]]
cue("st_serpent", S(28.91), *path[0], 0.9, move={"path": [list(p) for p in path], "dur": 3.8})
cue("st_thunder", S(28.91 + 4.09), *panel_dir("vritra", smeta["vritra"]["vajra"]), 1.0, onset=0.14)
rpath = [panel_dir("river", p) for p in [(0.52, 0.47), (0.25, 0.58), (0.45, 0.72), (0.8, 0.95)]]
cue("st_river", S(35.71 + 1.3), *rpath[0], 0.85, move={"path": [list(p) for p in rpath], "dur": 5.0})
cue("boom_sub", S(49.16), spatial=False, vol=0.55, onset=0.11)
cue("st_embers", S(49.6), 0, 6, 3.0, 0.7)
cue("chime_soft", S(51.0), 0, -4, 3.0, 0.55, onset=0.07)
loops = [{"clip": "amb_void", "t": 0.0, "az": a, "el": 0, "dist": 8, "vol": 0.6, "fadeIn": 3, "offset": i * 4.0} for i, a in enumerate([45, 135, -135, -45])]
SM = {"songOffset": OFF, "epigraph": [0.3, 3.9], "finale": S(45.28), "titleIn": S(46.63), "titleHit": S(49.16),
      "tagline": S(51.0), "fadeOut": S(55.5), "end": S(58.0)}
story_tl = {"music": {"clip": "mus_story_ref", "t": OFF, "vol": 0.9}, "marks": SM, "panels": [dict(v, name=k, start=S(v["start"]), end=S(v["end"])) for k, v in PANELS.items()],
            "cues": cues, "loops": loops}

# ------------------------------------------------------------------ 5. haptics (100 Hz, L/R 0..255)
def haptic_track(music, music_t0, length, events, base=0.32):
    n = int(length * 100); L = np.zeros(n); R = np.zeros(n)
    m = to_mono(music)
    sos = butter(4, [28, 140], btype="band", fs=SR, output="sos")
    low = np.abs(sosfilt(sos, m)); hop = SR // 100
    env = np.array([low[i * hop:(i + 1) * hop].mean() for i in range(len(m) // hop)])
    env = env / (np.percentile(env, 99.5) + 1e-9)
    env = np.clip((env - 0.18) / 0.82, 0, 1) ** 1.4 * base
    s = int(music_t0 * 100); e = min(n, s + len(env))
    L[s:e] += env[: e - s]; R[s:e] += env[: e - s]
    for ev in events:
        i0 = int(ev["t"] * 100); dur = int(ev["dur"] * 100); pan = ev.get("pan", 0.0)
        for k in range(dur):
            if i0 + k >= n: break
            v = ev["amp"] * (1 - k / dur) ** ev.get("shape", 1.5)
            L[i0 + k] = max(L[i0 + k], v * (1 - max(pan, 0)))
            R[i0 + k] = max(R[i0 + k], v * (1 + min(pan, 0)))
    return np.clip(np.stack([L, R], 1), 0, 1)

tev = [{"t": t, "amp": 0.28, "dur": 0.07} for t in M["moons"]]
tev += [{"t": M["eclipse"], "amp": 0.65, "dur": 0.9, "shape": 1.2}, {"t": M["sun"], "amp": 0.5, "dur": 0.6},
        {"t": M["vajra"], "amp": 0.6, "dur": 0.18}, {"t": M["titleHit"], "amp": 1.0, "dur": 0.55, "shape": 1.8}]
tev += [{"t": M["titleHit"] + 0.11 * i, "amp": 0.35, "dur": 0.05, "pan": -0.6 + 0.3 * i} for i in range(5)]
hap = haptic_track(mus, 0.0, 34.0, tev)
np.savetxt(f"{UNITY}/Haptics/title_haptics.txt", (hap * 255).astype(int), fmt="%d")
title_tl["haptics"] = "title_haptics"

sev = []
for P in story_tl["panels"]:
    pan = float(np.clip(P["az"] / 70.0, -1, 1))
    sev.append({"t": P["start"], "amp": 0.35, "dur": 0.25, "pan": pan})
for dt in [0.0, 1.37, 2.74]:
    sev.append({"t": S(22.08 + dt), "amp": 0.95, "dur": 0.22, "pan": 0.5, "shape": 2.2})
sev.append({"t": S(28.91 + 4.09), "amp": 1.0, "dur": 0.7, "shape": 1.6})
sev.append({"t": S(49.16), "amp": 0.9, "dur": 0.6, "shape": 1.8})
hap = haptic_track(story_song, OFF, OFF + 60.0, sev, base=0.22)
np.savetxt(f"{UNITY}/Haptics/story_haptics.txt", (hap * 255).astype(int), fmt="%d")
story_tl["haptics"] = "story_haptics"

json.dump(title_tl, open(f"{UNITY}/Data/title_timeline.json", "w"), indent=1)
json.dump(story_tl, open(f"{UNITY}/Data/story_timeline.json", "w"), indent=1)

# ------------------------------------------------------------------ 6. stereo previews for the laptop (simple equal-power pan by azimuth, distance-less)
def preview(tl, length, name):
    out = np.zeros((int(length * SR), 2), np.float32)
    def place(y, t, az, vol, spatial, pitch=1.0):
        if pitch != 1.0: y = varispeed(y, pitch)
        if y.ndim == 1:
            p = np.clip(az / 90.0, -1, 1) if spatial else 0.0
            g = np.array([math.cos((p + 1) * math.pi / 4), math.sin((p + 1) * math.pi / 4)]) * (1.0 if spatial else 0.7071)
            y = y[:, None] * g[None, :] * math.sqrt(2) * (0.8 if abs(az) > 100 else 1.0)
        s = int(max(t, 0) * SR); e = min(len(out), s + len(y))
        if s < len(out): out[s:e] += y[: e - s] * vol
    mu = tl["music"]; place(CLIPS[mu["clip"]], mu["t"], 0, mu["vol"], False)
    for c in tl["cues"]: place(CLIPS[c["clip"]], c["t"], c["az"], c["vol"], c["spatial"], c.get("pitch", 1.0))
    for l in tl["loops"]:
        y = CLIPS[l["clip"]]; reps = int(length * SR / len(y)) + 2
        y = np.tile(y, reps)[int(l.get("offset", 0) * SR):]
        fi = int(l.get("fadeIn", 1) * SR); y = y.copy(); y[:fi] *= np.linspace(0, 1, fi)
        place(y, l["t"], l["az"], l["vol"], l.get("spatial", True))
    out = norm_lufs(out, -16.0, -1.0)
    sf.write(f"{EXPORT}/{name}.wav", out, SR, subtype="PCM_16")
preview(title_tl, 40.0, "title_screen_preview")
preview(story_tl, 62.0, "storyline_preview")
print("mastered", len(os.listdir(f"{UNITY}/Audio")), "clips")
