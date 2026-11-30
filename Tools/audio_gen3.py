"""ASTHI — Opening scene audio: trailer voice (3 candidate voices), orchestral opening (candidates), immersive ambience.
python audio_gen3.py voices | vo | music | sfx | all        (cached per file; raw files in C:/Dev/work/audio/raw3)
"""
import os, sys, json, time, subprocess, concurrent.futures as cf, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw3"
os.makedirs(RAW, exist_ok=True)
def key(n): return [l.split("=", 1)[1].strip() for l in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8") if l.startswith(n + "=")][0]
XI = key("ELEVENLABS_API_KEY"); H = {"xi-api-key": XI, "Content-Type": "application/json"}

VOICES = {"david": "laTmoAT4stwoPzthxjZT", "cinematic": "ZGgk7KqsgEdrlwJ93DA8", "flint": "qAZH0aMXY8tw1QufPN0D"}

# Nolan-sparse. Monologue over black + the reveal; then the intimate in-world lines.
MONO = {
    "m1": "[low, gravelly] Before time began to fade... the rivers ran free.",
    "m2": "Then the serpent came. [pause] And the world... went dry.",
    "m3": "The gods had nothing left to give.",
    "m4": "So one man... [pause] gave everything.",
    "m5": "His bones became the weapon. [pause] His silence... became a prayer.",
    "m6": "And now... [pause] the last offering...",
    "m7": "[whispers] ...is you.",
}
GAME = {
    "g1": "[quietly] Your lantern sleeps.",
    "g2": "Bring your hands together. [pause] Strike the stones.",
    "g3": "Again.",
    "g4": "Harder... let it catch.",
    "g5": "[exhales] There.",
    "g6": "Hold it in your left hand... and never let it die.",
    "g7": "Now look up. [pause] Find the moon.",
    "g8": "The moon is your only clock. [pause] When it touches the earth... the night is lost.",
    "g9": "[softly] Rise.",
}

def credits():
    r = requests.get("https://api.elevenlabs.io/v1/user/subscription", headers=H, timeout=30).json()
    return r.get("character_count"), r.get("character_limit")

def save_resp(r, out, fmt, channels):
    if fmt.startswith("pcm"):
        open(out + ".pcm", "wb").write(r.content)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", fmt.split("_")[1], "-ac", str(channels), "-i", out + ".pcm", out + ".wav"], check=True)
        os.remove(out + ".pcm")
    else:
        open(out + (".wav" if fmt.startswith("wav") else ".mp3"), "wb").write(r.content)

def post(url, body, out, fmts, channels=1):
    if any(os.path.exists(out + e) for e in (".wav", ".mp3")): return "cached"
    last = None
    for fmt in fmts:
        for _ in range(3):
            try: r = requests.post(url, params={"output_format": fmt}, headers=H, json=body, timeout=900)
            except Exception as e: last = repr(e); time.sleep(4); continue
            if r.status_code == 200:
                save_resp(r, out, fmt, channels); json.dump({"fmt": fmt, "body": body}, open(out + ".json", "w"), indent=1); return fmt
            last = f"{r.status_code} {r.text[:240]}"
            if r.status_code in (400, 401, 403, 422): break
            time.sleep(5)
    return "FAILED " + str(last)

def add_voices():
    pick = json.load(open(r"C:/Dev/work/voice_pick.json"))
    mine = requests.get("https://api.elevenlabs.io/v2/voices?page_size=100", headers=H, timeout=30).json().get("voices", [])
    have = {v["voice_id"] for v in mine}
    for vid, info in pick.items():
        if vid in have: print("have", vid); continue
        r = requests.post(f"https://api.elevenlabs.io/v1/voices/add/{info['owner']}/{vid}", headers=H, json={"new_name": "ASTHI " + info["name"].strip()[:30]}, timeout=60)
        print("add", vid, r.status_code, r.text[:160])

def tts(voice, name, text, model="eleven_v3"):
    body = {"text": text, "model_id": model, "voice_settings": {"stability": 0.5, "similarity_boost": 0.85, "style": 0.35, "use_speaker_boost": True}}
    return name, post(f"https://api.elevenlabs.io/v1/text-to-speech/{VOICES[voice]}", body, f"{RAW}/{name}", ["mp3_44100_128"])

NEG = ["vocals", "lyrics", "singing words", "pop", "edm", "drum kit", "electric guitar", "upbeat", "happy", "comedy", "lo-fi", "trap"]
def music_el(name, seed):
    chunks = [
        {"text": "[Void] {instrumental, almost silence, one held breath in total darkness}", "duration_ms": 7000,
         "positive_styles": ["cinematic film score", "sub-bass drone", "very quiet", "vast cathedral reverb", "ominous, sacred, still", "pianissimo"],
         "negative_styles": NEG + ["drums", "melody"]},
        {"text": "[Prophecy] {instrumental, a slow relentless build under a narrator, leave space for a voice}", "duration_ms": 31000,
         "positive_styles": ["sustained cathedral pipe organ pedal note on D", "solo cello long notes", "slow ticking clock pulse", "low string ostinato slowly rising",
                             "minimalist, hypnotic, building tension", "D minor", "epic science-fiction film score style", "huge reverb"],
         "negative_styles": NEG},
        {"text": "[Revelation] {instrumental, the full pipe organ and orchestra erupt in one overwhelming chord}", "duration_ms": 9000,
         "positive_styles": ["massive pipe organ full chord", "full orchestra and choir swell", "low brass", "timpani roll", "overwhelming awe, transcendent", "fortissimo climax"],
         "negative_styles": NEG},
        {"text": "[Silence] {instrumental, the chord dissolves into the night and fades to nothing}", "duration_ms": 13000,
         "positive_styles": ["high strings sustaining and fading", "distant organ echo", "decaying to silence", "peaceful, solemn", "pianissimo"],
         "negative_styles": NEG + ["drums"]},
    ]
    body = {"composition_plan": {"chunks": chunks}, "model_id": "music_v2_5", "seed": seed}
    return name, post("https://api.elevenlabs.io/v1/music", body, f"{RAW}/{name}", ["pcm_48000", "mp3_48000_192"], 2)

def music_stability(name):
    out = f"{RAW}/{name}"
    if os.path.exists(out + ".wav") or os.path.exists(out + ".mp3"): return name, "cached"
    sk = key("STABILITY_API_KEY")
    prompt = ("Cinematic orchestral film score opening, 60 seconds. Begins in near silence with a deep sub-bass drone, then a sustained cathedral pipe organ "
              "pedal note and a lonely solo cello, a slow ticking clock pulse, low strings slowly rising for half a minute, building hypnotic tension, "
              "then at 40 seconds a massive transcendent pipe organ and full orchestra chord with choir and timpani, then it dissolves into high fading "
              "strings and silence. D minor, epic, sacred, minimalist, huge reverb, no drums kit, no vocals.")
    r = requests.post("https://api.stability.ai/v2beta/audio/stable-audio-2/text-to-audio", headers={"Authorization": f"Bearer {sk}", "Accept": "audio/*"},
                      files={"none": ""}, data={"prompt": prompt, "duration": 60, "output_format": "wav", "model": "stable-audio-2.5", "steps": 8, "cfg_scale": 1.0}, timeout=600)
    if r.status_code == 200:
        open(out + ".wav", "wb").write(r.content); return name, "wav"
    return name, f"FAILED {r.status_code} {r.text[:300]}"

def sfx(name, text, dur=None, loop=False, infl=0.55):
    body = {"text": text, "prompt_influence": infl, "loop": loop, "model_id": "eleven_text_to_sound_v2"}
    if dur: body["duration_seconds"] = dur
    return name, post("https://api.elevenlabs.io/v1/sound-generation", body, f"{RAW}/{name}", ["wav_48000", "mp3_44100_128"], 2)

SFX = [
    ("amb_grass_close", "close binaural field recording of cold night wind moving through tall dry meadow grass, soft continuous rustling all around, no birds, no insects, no music", 22, True),
    ("amb_spruce_far", "distant wind sighing through tall spruce trees on a foggy night, deep soft whoosh, far away, no birds, no music", 22, True),
    ("amb_fog_air", "very quiet damp foggy night air tone in an open valley, faint distant low rumble, almost silent, no music", 22, True),
    ("grass_gust_a", "a single slow gust of wind sweeping across a wide field of tall grass, rising, rustling, and falling away", 7, False),
    ("grass_gust_b", "a soft wind gust passing through tall dry grass and fading into the distance", 6, False),
    ("fence_creak_a", "an old weathered wooden fence creaking softly in the wind, far away in fog", 3, False),
    ("fence_creak_b", "a loose wooden fence rail knocking gently twice in the wind, distant", 3, False),
    ("stone_a", "two rough river stones struck together once, a single dry hard clack, very close, no sparks, no crackle, no reverb", 0.7, False),
    ("stone_b", "one firm knock of stone against stone, dry and solid, close to the ear, no sparks, no reverb", 0.7, False),
    ("stone_c", "a sharp clack of two flint stones hitting once, dry, close, no sparks, no echo", 0.7, False),
    ("stone_d", "a heavier dull strike of two rocks together once, close, dry, no sparks", 0.8, False),
    ("ember_breath", "a tiny ember catching on dry tinder, a faint soft breath of air and quiet hiss, very close, delicate", 2.5, False),
    ("lantern_bloom", "a deep warm soft whoomp as a flame blooms to life inside an old lantern, followed by a gentle steady warm roar", 4.5, False),
    ("flame_steady", "a small flame burning steadily inside an old metal lantern, gentle low warm roar and very quiet occasional crackle, intimate", 12, True),
    ("cloak_shift", "heavy wool cloak rustling softly as a kneeling person slowly shifts their weight in grass", 2.5, False),
    ("owl_far_b", "a single distant tawny owl calling once in thick night fog, far away, echoing softly", 3.5, False),
    ("deep_pulse", "one very deep cinematic low sub-bass pulse, like a slow heartbeat felt in the chest, no music", 2.0, False),
]

if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    print("credits before", credits(), flush=True)
    if what in ("voices", "all"): add_voices()
    jobs = []
    with cf.ThreadPoolExecutor(max_workers=3) as ex:
        if what in ("vo", "all"):
            for v in VOICES:
                for n, t in MONO.items(): jobs.append(ex.submit(tts, v, f"vo_{v}_{n}", t))
            for n, t in GAME.items(): jobs.append(ex.submit(tts, "david", f"vo_david_{n}", t))
        if what in ("music", "all"):
            jobs.append(ex.submit(music_el, "mus_opening_a", 3301))
            jobs.append(ex.submit(music_el, "mus_opening_b", 4402))
            jobs.append(ex.submit(music_stability, "mus_opening_sa"))
        if what in ("sfx", "all"):
            for n, t, d, lp in SFX: jobs.append(ex.submit(sfx, n, t, d, lp))
        for j in cf.as_completed(jobs):
            r = j.result()
            if r[1] != "cached": print(*r, flush=True)
    print("credits after", credits(), flush=True)
