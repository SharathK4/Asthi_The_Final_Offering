"""ASTHI — boss cinematic v2: cut the Seedance clips into one film, design the sound, mix the score and the narrator, grade, letterbox, title.
python -I boss2_edit.py [--music suno]   -> Previews/12_ASTHI_Vritra_Cinematic.mp4 (+ _share)
Score: the creator's Suno cues when present in Audio_Exports/suno (sand_and_fire.mp3, rivers_return.mp3), otherwise the ElevenLabs boss cues.
"""
import os, sys, json, subprocess, numpy as np, soundfile as sf, librosa, pyloudnorm as pyln
from pedalboard import Pedalboard, Limiter, Compressor, HighpassFilter, LowpassFilter, LowShelfFilter, Reverb
from PIL import Image, ImageDraw, ImageFont, ImageFilter

SR = 48000
CL = r"C:/Dev/work/boss2/" + os.environ.get("BOSS2_CLIPS", "clips"); W = r"C:/Dev/work/boss2/edit_" + os.environ.get("BOSS2_CLIPS", "clips"); os.makedirs(W, exist_ok=True)
R10 = r"C:/Dev/work/audio/raw10"; R8 = r"C:/Dev/work/audio/raw8"
AUD = r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Resources/Audio"
SUNO = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Audio_Exports/suno"
OUTP = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Previews"
FONT = r"C:/Dev/work/fonts/Cinzel[wght].ttf"
meter = pyln.Meter(SR)

SHOTS = ["k01_entry_wide", "k02_entry_close", "k03_entry_stop", "k04_dragon_entry", "k05_dragon_roar", "k06_fire_deflect", "k07_wing_dodge",
         "k08_head_standoff", "k09_bow_draw", "k10_eye_strike", "k11_peak", "k12_leap", "k13_strike", "k14_green_world", "k15_river"]

def dur(p):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p], capture_output=True, text=True).stdout.strip())

# ---------------------------------------------------------------- picture
starts, t = {}, 0.0
for s in SHOTS:
    starts[s] = t; t += dur(f"{CL}/{s}_0.mp4")
TITLE = 6.0
FILM = t + TITLE
print("film length", round(FILM, 2))

def title_card():
    im = Image.new("RGB", (1920, 1080), (0, 0, 0)); d = ImageDraw.Draw(im)
    f1 = ImageFont.truetype(FONT, 150); f2 = ImageFont.truetype(FONT, 46)
    try: f1.set_variation_by_axes([620]); f2.set_variation_by_axes([480])
    except Exception: pass
    for txt, f, y, sp in (("ASTHI", f1, 430, 38), ("THE LAST OFFERING", f2, 610, 14)):
        w = sum(d.textlength(c, font=f) + sp for c in txt) - sp; x = (1920 - w) / 2
        for c in txt: d.text((x, y), c, font=f, fill=(226, 190, 128)); x += d.textlength(c, font=f) + sp
    glow = im.filter(ImageFilter.GaussianBlur(14)); im = Image.blend(im, glow, 0.35)
    im.save(f"{W}/title.png")
title_card()

# per-clip normalise to 1920x1080 / 24 fps, the 720p ones upscaled with care
parts = []
for s in SHOTS:
    o = f"{W}/{s}.mp4"
    if not os.path.exists(o):
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", f"{CL}/{s}_0.mp4", "-vf",
                        "scale=1920:1080:flags=lanczos:force_original_aspect_ratio=increase,crop=1920:1080,unsharp=5:5:0.45:5:5:0.0,fps=24,format=yuv420p",
                        "-an", "-c:v", "libx264", "-preset", "slow", "-crf", "14", o], check=True)
    parts.append(o)
subprocess.run(["ffmpeg", "-v", "error", "-y", "-loop", "1", "-t", str(TITLE), "-i", f"{W}/title.png", "-vf",
                f"fps=24,format=yuv420p,fade=t=in:st=0.3:d=1.6,fade=t=out:st={TITLE - 1.6}:d=1.4", "-c:v", "libx264", "-preset", "slow", "-crf", "14", f"{W}/title.mp4"], check=True)
parts.append(f"{W}/title.mp4")
# assemble: hard cuts, a white flash from the death blow into the reborn world, a dip at the dragon's entrance
inputs = sum([["-i", p] for p in parts], [])
fc, last = [], "[0:v]"
off = 0.0
for i in range(1, len(parts)):
    prev = SHOTS[i - 1] if i - 1 < len(SHOTS) else None
    d_prev = dur(parts[i - 1])
    off += d_prev
    if prev == "k13_strike":
        fc.append(f"{last}[{i}:v]xfade=transition=fadewhite:duration=0.6:offset={off - 0.6:.3f}[v{i}]"); off -= 0.6
    elif prev == "k15_river":
        fc.append(f"{last}[{i}:v]xfade=transition=fadeblack:duration=1.2:offset={off - 1.2:.3f}[v{i}]"); off -= 1.2
    else:
        fc.append(f"{last}[{i}:v]xfade=transition=fade:duration=0.08:offset={off - 0.08:.3f}[v{i}]"); off -= 0.08
    last = f"[v{i}]"
# grade: warm film curve, a soft bloom, vignette, grain, 2.39:1 letterbox
grade = (f"{last}split[a][b];[b]curves=all='0/0 0.6/0.48 1/1',gblur=sigma=26[g];[a][g]blend=all_mode=screen:all_opacity=0.18,"
         "curves=all='0/0 0.15/0.11 0.5/0.52 0.88/0.92 1/1',eq=saturation=1.05,vignette=angle=PI/5,noise=alls=3:allf=t,"
         "drawbox=x=0:y=0:w=iw:h=138:color=black:t=fill,drawbox=x=0:y=ih-138:w=iw:h=138:color=black:t=fill,format=yuv420p[vout]")
fc.append(grade)
real_len = off + dur(parts[-1])
json.dump({"starts": starts, "len": real_len}, open(f"{W}/timeline.json", "w"), indent=1)

# shot starts on the final timeline (the cross-fades eat a little time)
T, acc = {}, 0.0
for i, s in enumerate(SHOTS):
    T[s] = acc
    acc += dur(parts[i]) - (0.6 if s == "k13_strike" else 1.2 if s == "k15_river" else 0.08)

# ---------------------------------------------------------------- sound
N = int((real_len + 2) * SR); mix = np.zeros((N, 2), np.float32); music = np.zeros((N, 2), np.float32); vo = np.zeros((N, 2), np.float32)
def load(p, mono=False):
    y, _ = librosa.load(p, sr=SR, mono=mono)
    if mono: return np.stack([y, y], 1).astype(np.float32)
    return (y.T if y.ndim == 2 else np.stack([y, y], 1)).astype(np.float32)
def put(buf, y, t, g=1.0, fade_in=0.0, fade_out=0.0, length=None):
    if length: y = y[:int(length * SR)]
    y = y.copy()
    if fade_in > 0: n = min(len(y), int(fade_in * SR)); y[:n] *= np.linspace(0, 1, n)[:, None]
    if fade_out > 0: n = min(len(y), int(fade_out * SR)); y[-n:] *= np.linspace(1, 0, n)[:, None]
    i = int(t * SR)
    if i < 0: y = y[-i:]; i = 0
    n = min(len(y), len(buf) - i)
    if n > 0: buf[i:i + n] += y[:n] * g
def pan(y, p):    # -1 left .. 1 right
    return y * np.array([np.cos((p + 1) * np.pi / 4), np.sin((p + 1) * np.pi / 4)])[None, :] * np.sqrt(2)
S = lambda n: load(f"{R10}/{n}.mp3")
S8 = lambda n: load(f"{R8}/{n}.mp3")

# the storm runs under everything until the world turns green
wind = S("wind_storm")
wind_bed = np.tile(wind, (int(np.ceil(real_len / (len(wind) / SR))) + 1, 1))[:N]
env = np.ones(N, np.float32); g0 = int(T["k14_green_world"] * SR)
env[g0:] = np.clip(1 - (np.arange(len(env) - g0) / SR) / 1.5, 0, 1)           # the storm dies as the world turns green
env[:int(1.5 * SR)] *= np.linspace(0, 1, int(1.5 * SR))
mix += wind_bed * env[:, None] * 0.38
# the entry
put(mix, S("sand_steps"), T["k02_entry_close"] - 0.3, 0.75, 0.2, 0.4)
put(mix, S("sand_steps"), T["k01_entry_wide"] + 1.0, 0.35, 0.5, 0.5)
put(mix, pan(S("dragon_wings"), 0.3) * 0.5, T["k03_entry_stop"] + 1.0, 0.6, 0.8)
# the dragon arrives: LOUD
put(mix, S("braam"), T["k04_dragon_entry"] - 0.05, 1.0)
put(mix, S("dragon_roar"), T["k04_dragon_entry"] + 0.15, 1.35)
put(mix, S("dragon_wings"), T["k04_dragon_entry"] + 1.2, 0.9)
put(mix, S("dragon_land"), T["k04_dragon_entry"] + 0.3, 0.8)
put(mix, librosa.effects.pitch_shift(S("dragon_roar").T, sr=SR, n_steps=-2).T.astype(np.float32), T["k05_dragon_roar"] + 0.1, 1.3)
# the fight
put(mix, S("fire_breath"), T["k06_fire_deflect"] + 0.2, 1.0)
put(mix, S("sword_fire"), T["k06_fire_deflect"] + 0.8, 0.95)
put(mix, S("wing_sweep"), T["k07_wing_dodge"] + 0.3, 1.1)
put(mix, S("dragon_wings"), T["k08_head_standoff"] + 0.2, 0.35, 0.5)
put(mix, S8("hiss"), T["k08_head_standoff"] + 1.5, 0.5)
put(mix, S8("bow_draw"), T["k09_bow_draw"] + 0.1, 0.9)
put(mix, S8("bow_release"), T["k09_bow_draw"] + 2.4, 1.0)
put(mix, S8("arrow_fly"), T["k09_bow_draw"] + 2.5, 0.8)
put(mix, S8("arrow_hit_eye"), T["k10_eye_strike"] + 0.15, 1.1)
put(mix, S("dragon_pain"), T["k10_eye_strike"] + 0.35, 1.25)
# the end
put(mix, S("dragon_wings"), T["k11_peak"] + 0.4, 0.45, 0.6)
put(mix, S("leap_rise"), T["k12_leap"] + 0.2, 1.0)
put(mix, S8("slowmo_in"), T["k12_leap"] + 3.0, 0.7)
put(mix, S8("finisher_slash"), T["k13_strike"] + 0.5, 1.2)
put(mix, S("braam"), T["k13_strike"] + 0.5, 0.9)
put(mix, S("dragon_death"), T["k13_strike"] + 0.9, 1.1)
put(mix, S("rebirth"), T["k14_green_world"] - 0.2, 0.9, 1.0, 2.0)
put(mix, S("rebirth"), T["k15_river"] + 2.5, 0.6, 1.0, 2.5)

# the narrator (deep trailer voice), with a little hall
def voice(n, v="trailer"):
    y = load(f"{R10}/vo_{n}_{v}.mp3")
    y = Pedalboard([HighpassFilter(55), LowShelfFilter(110, 2.5), Compressor(threshold_db=-20, ratio=3.0, attack_ms=5, release_ms=150)])(y.T.copy(), SR).T
    wet = Pedalboard([Reverb(room_size=0.7, damping=0.6, wet_level=0.18, dry_level=0.0, width=1.0)])(y.T.copy(), SR).T
    return (y + wet).astype(np.float32)
put(vo, voice("n1"), T["k01_entry_wide"] + 1.2, 1.0)
put(vo, voice("n2"), T["k02_entry_close"] + 2.6, 1.0)
put(vo, voice("n3"), T["k03_entry_stop"] + 1.2, 1.0)
put(vo, voice("n4", "don"), T["k14_green_world"] + 2.2, 1.0)

# the score
use_suno = os.path.exists(f"{SUNO}/sand_and_fire.mp3") and os.path.exists(f"{SUNO}/rivers_return.mp3")
if use_suno:
    a = load(f"{SUNO}/sand_and_fire.mp3"); b = load(f"{SUNO}/rivers_return.mp3")
    put(music, a, 0.0, 0.8, 2.0, 2.0, length=T["k13_strike"] + 1.5)
    put(music, b, T["k13_strike"] + 0.8, 0.85, 1.0, 3.0)
else:
    intro = load(f"{AUD}/jm_boss_intro.wav"); fight = load(f"{AUD}/jm_boss.wav"); end = load(f"{AUD}/jm_boss_end.wav")
    put(music, intro, T["k04_dragon_entry"] - 14.0, 0.9, 1.5, 3.0, length=14.0 + 6.0)       # its braam lands on the dragon
    put(music, fight[int(30 * SR):], T["k04_dragon_entry"] + 4.5, 1.0, 2.5, 2.0, length=T["k13_strike"] - T["k04_dragon_entry"] - 3.0)
    put(music, end, T["k13_strike"] + 0.6, 0.95, 0.5, 3.0)
# duck the score and the storm under the narrator
venv = np.abs(vo).max(1); k = int(0.25 * SR); venv = np.convolve(venv, np.ones(k) / k, mode="same"); duck = 1.0 - 0.45 * np.clip(venv * 6, 0, 1)
out = mix * duck[:, None] + music * duck[:, None] * 0.75 + vo * 1.15
out = out[:int(real_len * SR)]
l = meter.integrated_loudness(out)
out *= 10 ** ((-14.0 - l) / 20)
out = Pedalboard([Limiter(threshold_db=-1.0, release_ms=150)])(out.T.copy(), SR).T
sf.write(f"{W}/mix.wav", out, SR, subtype="PCM_24")

# ---------------------------------------------------------------- final
final = f"{OUTP}/12_ASTHI_Vritra_Cinematic" + ("_animatic" if os.environ.get("BOSS2_CLIPS") == "animatic" else "") + ".mp4"
subprocess.run(["ffmpeg", "-v", "error", "-y"] + inputs + ["-i", f"{W}/mix.wav", "-filter_complex", ";".join(fc), "-map", "[vout]", "-map", f"{len(parts)}:a",
                "-c:v", "libx264", "-preset", "slow", "-crf", "16", "-tune", "film", "-c:a", "aac", "-b:a", "320k", "-shortest", final], check=True)
subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", final, "-c:v", "libx264", "-preset", "slow", "-crf", "23", "-vf", "scale=1600:-2", "-c:a", "aac", "-b:a", "192k",
                final.replace(".mp4", "_share.mp4")], check=True)
print("score:", "suno" if use_suno else "elevenlabs cues", "| length", round(real_len, 1), "| EDIT_DONE")
