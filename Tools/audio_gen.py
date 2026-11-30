"""ASTHI audio generation via ElevenLabs (music + SFX). Cached: re-running skips files that already exist.
Usage:  python audio_gen.py [title|sfx|all]
Key read from .secrets/api_keys.env (never printed).
"""
import os, sys, json, time, concurrent.futures as cf, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw"
os.makedirs(RAW, exist_ok=True)

def key(name):
    for line in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8"):
        if line.startswith(name + "="):
            return line.split("=", 1)[1].strip()
    raise KeyError(name)
XI = key("ELEVENLABS_API_KEY")
H = {"xi-api-key": XI, "Content-Type": "application/json"}

def credits():
    r = requests.get("https://api.elevenlabs.io/v1/user/subscription", headers=H, timeout=30).json()
    return r.get("character_count"), r.get("character_limit")

def post_audio(url, body, out, fmts):
    if os.path.exists(out + ".wav") or os.path.exists(out + ".mp3"):
        return "cached"
    last = None
    for fmt in fmts:
        r = requests.post(url, params={"output_format": fmt}, headers=H, json=body, timeout=600)
        if r.status_code == 200:
            ext = ".mp3" if fmt.startswith("mp3") else (".wav" if fmt.startswith("wav") else ".pcm")
            open(out + ext, "wb").write(r.content)
            if ext == ".pcm":
                sr = int(fmt.split("_")[1])
                os.system(f'ffmpeg -v error -y -f s16le -ar {sr} -ac 2 -i "{out}.pcm" "{out}.wav"')
                os.remove(out + ".pcm")
            meta = {k: v for k, v in r.headers.items() if "song" in k.lower() or "request" in k.lower()}
            json.dump({"fmt": fmt, "body": body, "headers": meta}, open(out + ".json", "w"), indent=1)
            return fmt
        last = f"{r.status_code} {r.text[:300]}"
        if r.status_code not in (400, 403, 422):
            time.sleep(3)
    return "FAILED " + str(last)

def sfx(name, text, dur=None, loop=False, influence=0.45):
    body = {"text": text, "prompt_influence": influence, "loop": loop, "model_id": "eleven_text_to_sound_v2"}
    if dur: body["duration_seconds"] = dur
    return name, post_audio("https://api.elevenlabs.io/v1/sound-generation", body, f"{RAW}/{name}",
                            ["wav_48000", "mp3_44100_128"])

def music(name, chunks, seed=None, model="music_v2_5"):
    body = {"composition_plan": {"chunks": chunks}, "model_id": model}
    if seed is not None: body["seed"] = seed
    return name, post_audio("https://api.elevenlabs.io/v1/music", body, f"{RAW}/{name}",
                            ["pcm_48000", "mp3_48000_192", "mp3_44100_128"])

NEG_COMMON = ["vocals with lyrics", "pop", "edm", "trap beat", "guitar", "piano ballad", "lo-fi", "comedy"]
TITLE_CHUNKS = [
    {"text": "[Void] {instrumental, emerging slowly out of total silence, a single deep breath of the cosmos}",
     "duration_ms": 6400,
     "positive_styles": ["cinematic dark ambient", "Indian epic film score", "deep sub-bass drone", "tanpura drone on D",
                         "distant bronze temple bell resonance", "vast, sacred, mysterious", "extremely sparse and quiet"],
     "negative_styles": NEG_COMMON + ["drums", "loud"]},
    {"text": "[Awakening] {instrumental, a slow orchestral crescendo that builds tension toward a massive hit}",
     "duration_ms": 7800,
     "positive_styles": ["low strings crescendo", "deep male choir humming", "rising taiko rumble", "D harmonic minor",
                         "swelling brass undertow", "ancient, ominous, awe-inspiring"],
     "negative_styles": NEG_COMMON},
    {"text": "[Title] {instrumental, one colossal orchestral impact exactly on the first beat, then majestic sustain}",
     "duration_ms": 6000,
     "positive_styles": ["massive cinematic orchestral impact", "taiko and brass hit", "majestic sustained strings and choir",
                         "conch shell call", "heroic, sacred, monumental", "Indian mythological epic"],
     "negative_styles": NEG_COMMON},
    {"text": "[Offering] {instrumental, serene and reverent, slowly fading into the night}",
     "duration_ms": 12000,
     "positive_styles": ["solo bansuri flute melody", "warm low string pad", "tanpura drone on D", "soft distant choir",
                         "serene, hopeful, reverent", "slow fade out"],
     "negative_styles": NEG_COMMON + ["drums"]},
]

SFX = [
    # title
    ("sfx_temple_bell", "a single large bronze Indian temple bell (ghanta) struck once, long pure shimmering decay, close and clean, no reverb tail cut", 6.0),
    ("sfx_reverse_swell", "deep cinematic reverse swell rising and sucking in, then a soft deep whoom impact, dark and airy", 3.5),
    ("sfx_gold_shimmer", "magical golden shimmer of tiny glittering crystalline sparkles tracing a line of light, airy and delicate", 4.0),
    ("sfx_sub_boom", "massive cinematic sub bass boom impact with a long dark tail, deep trailer hit, no music", 6.0),
    ("sfx_sun_ignite", "a giant ember sun igniting, deep warm whoosh of fire swelling and rumbling, slow bloom", 3.5),
    ("sfx_vajra_ignite", "a divine lightning spear igniting, crackling electricity with a bright metallic ring and sizzle", 3.0),
    ("sfx_conch", "an Indian conch shell (shankh) blown once, long sacred resonant tone, outdoors", 5.0),
    ("sfx_serpent_far", "a colossal serpent dragon far away in the sky, a long low hiss and a distant rumbling growl, huge and echoing", 4.5),
    ("sfx_choir_breath", "ethereal soft choir breath swell, angelic, short, sacred, no words", 4.0),
    ("sfx_transition_out", "wind and air rushing backwards into silence, a deep reversed inhale whoosh that ends abruptly", 3.0),
    ("sfx_letter_ignite", "a tiny golden ember igniting with a soft bright metallic tick, very short", 1.0),
    ("sfx_chime_soft", "a soft high Tibetan singing bowl ping, gentle and warm, long decay", 4.0),
    # story
    ("sfx_drought_wind", "a dry hot desert wind gust with hissing sand over cracked earth, desolate", 6.0),
    ("sfx_procession", "a slow distant procession walking on dry cracked earth, heavy footsteps, faint metal chains and staffs, mournful", 6.0),
    ("sfx_singing_bowl_deep", "a deep large Tibetan singing bowl struck once, long warm resonance, meditative", 6.0),
    ("sfx_ethereal_swell", "ethereal bittersweet choir and air swell, sacred and sorrowful, no words", 5.0),
    ("sfx_bone_creak", "old bones creaking and cracking softly, dry, intimate, eerie", 2.5),
    ("sfx_anvil_strike", "a heavy blacksmith hammer striking a glowing anvil once, loud metallic clang with sparks and a long ringing tail", 3.0),
    ("sfx_forge_fire", "a roaring forge fire with a bellows whoosh, crackling coals, intense heat", 6.0),
    ("sfx_serpent_slither", "a colossal serpent dragon slithering, huge scales scraping over stone, deep threatening hiss and growl", 6.0),
    ("sfx_thunder_strike", "a violent close lightning strike crack followed by heavy rolling thunder", 6.0),
    ("sfx_river_flow", "a river suddenly flowing, fresh water rushing over stones, growing and alive", 10.0),
    ("sfx_embers_rise", "glowing embers rising and crackling softly into the air, magical dissolving whisper", 4.0),
]
LOOPS = [
    ("amb_wind_night", "desolate night wind over high rocks with faint crackling embers and a very distant low rumble", 20.0),
    ("amb_waves_far", "distant heavy ocean waves rolling slowly in the dark, deep and calm", 20.0),
    ("amb_void", "a vast dark empty cavern, very low rumbling air tone, faint drifting wind, almost silent", 20.0),
]

if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    print("credits before", credits(), flush=True)
    jobs = []
    with cf.ThreadPoolExecutor(max_workers=3) as ex:
        if what in ("title", "all"):
            jobs.append(ex.submit(music, "mus_title_a", TITLE_CHUNKS, 1108))
            jobs.append(ex.submit(music, "mus_title_b", TITLE_CHUNKS, 2209))
        if what in ("sfx", "all"):
            for n, t, d in SFX: jobs.append(ex.submit(sfx, n, t, d))
            for n, t, d in LOOPS: jobs.append(ex.submit(sfx, n, t, d, True, 0.35))
        for j in cf.as_completed(jobs):
            print(*j.result(), flush=True)
    print("credits after", credits(), flush=True)
