"""ASTHI — audio generation for Start Menu / Journey / Maze (ElevenLabs SFX, music, narrator voice). Cached per file.
Usage: python audio_gen2.py [sfx|music|voice|all]
"""
import os, sys, json, time, subprocess, concurrent.futures as cf, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw2"
os.makedirs(RAW, exist_ok=True)
XI = [l.split("=", 1)[1].strip() for l in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8") if l.startswith("ELEVENLABS_API_KEY=")][0]
H = {"xi-api-key": XI, "Content-Type": "application/json"}
VOICE = "JBFqnCBsd6RMkjVDRZzb"   # George — warm, mature storyteller

def credits():
    r = requests.get("https://api.elevenlabs.io/v1/user/subscription", headers=H, timeout=30).json()
    return r.get("character_count"), r.get("character_limit")

def post_audio(url, body, out, fmts, channels=2):
    if os.path.exists(out + ".wav") or os.path.exists(out + ".mp3"):
        return "cached"
    last = None
    for fmt in fmts:
        for attempt in range(3):
            try:
                r = requests.post(url, params={"output_format": fmt}, headers=H, json=body, timeout=900)
            except Exception as e:
                last = repr(e); time.sleep(4); continue
            if r.status_code == 200:
                if fmt.startswith("pcm"):
                    sr = fmt.split("_")[1]
                    open(out + ".pcm", "wb").write(r.content)
                    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", sr, "-ac", str(channels), "-i", out + ".pcm", out + ".wav"], check=True)
                    os.remove(out + ".pcm")
                else:
                    open(out + (".wav" if fmt.startswith("wav") else ".mp3"), "wb").write(r.content)
                json.dump({"fmt": fmt, "body": body}, open(out + ".json", "w"), indent=1)
                return fmt
            last = f"{r.status_code} {r.text[:200]}"
            if r.status_code in (400, 403, 422): break
            time.sleep(5)
    return "FAILED " + str(last)

def sfx(name, text, dur=None, loop=False, influence=0.5):
    body = {"text": text, "prompt_influence": influence, "loop": loop, "model_id": "eleven_text_to_sound_v2"}
    if dur: body["duration_seconds"] = dur
    return name, post_audio("https://api.elevenlabs.io/v1/sound-generation", body, f"{RAW}/{name}", ["wav_48000", "mp3_44100_128"])

def music(name, chunks, seed):
    body = {"composition_plan": {"chunks": chunks}, "model_id": "music_v2_5", "seed": seed}
    return name, post_audio("https://api.elevenlabs.io/v1/music", body, f"{RAW}/{name}", ["pcm_48000", "mp3_48000_192", "mp3_44100_128"], 2)

def voice(name, text):
    body = {"text": text, "model_id": "eleven_multilingual_v2",
            "voice_settings": {"stability": 0.68, "similarity_boost": 0.8, "style": 0.12, "use_speaker_boost": True, "speed": 0.88}}
    return name, post_audio(f"https://api.elevenlabs.io/v1/text-to-speech/{VOICE}", body, f"{RAW}/{name}", ["mp3_44100_128"], 1)

LOOPS = [
    ("amb_meadow", "gentle cold night wind moving through a field of tall dry meadow grass, soft continuous rustling, calm and lonely, no birds, no insects", 22),
    ("fire_small", "a small pile of embers and kindling crackling softly, close and intimate, gentle pops and hiss", 15),
    ("lantern_hum", "a warm magical glowing light humming softly, steady low resonant tone with a faint living flicker, soothing", 12),
    ("shrine_wind", "wind moaning softly through ancient stone pillars, hollow and resonant, lonely night", 20),
    ("maze_amb", "eerie night ambience inside a vast hedge maze, leaves rustling faintly, low ominous air, distant creaking branches", 22),
    ("hedge_tremble", "dense hedge leaves shaking and trembling violently, branches creaking, tension building", 8),
    ("door_hum", "radiant holy light humming, a warm angelic choir-like drone, bright peaceful and vast", 15),
    ("bees_loop", "a small swarm of bees buzzing close by with a bright magical shimmer", 6),
]
SFX = [
    ("flint_1", "two flint stones struck together sharply once, a single hard dry click with a tiny spark crackle, very close", 1.0),
    ("flint_2", "one hard strike of stone against stone, sharp rocky clack with a brief sparkle of sparks, close and dry", 1.0),
    ("flint_3", "flint striking steel once, a bright sharp scrape-click and a small fizz of sparks", 1.0),
    ("flint_4", "two rough stones scraped and struck together once, gritty crack, sparks spitting", 1.2),
    ("spark_catch", "sparks catching on dry tinder, quick sizzle then soft crackle of a new flame", 2.5),
    ("lantern_ignite", "a magical lantern bursting into flame, deep warm whoomp followed by a shimmering rising glow", 4.0),
    ("cloak_rise", "a heavy wool cloak rustling as a person slowly stands up from kneeling in tall grass", 3.0),
    ("step_1", "a single soft footstep in tall dry grass", 0.7),
    ("step_2", "one slow footstep pressing into dry meadow grass", 0.7),
    ("step_3", "a single quiet footstep on grass and soft earth", 0.7),
    ("step_4", "one footstep swishing through long grass", 0.7),
    ("staff_tap", "a wooden walking staff planted once into soft earth, dull woody thud", 0.7),
    ("bell_checkpoint", "a single ancient bronze temple bell struck once, deep and warm, long peaceful resonance among stone pillars", 8.0),
    ("maze_reveal", "a deep ominous cinematic low brass swell with a rush of wind, vast and foreboding reveal", 7.0),
    ("hedge_shift", "massive hedges and roots tearing through the earth and sliding into place, heavy rustling leaves and a deep ground rumble", 4.5),
    ("bees_pass", "a swarm of bees flying past very fast from near to far, bright buzzing whoosh", 2.5),
    ("bump_hedge", "a body brushing into a dense leafy hedge, soft rustling thud", 0.8),
    ("moon_toll", "an enormous distant bell tolling once in thick fog, very deep, long dark decay", 9.0),
    ("fail_dark", "all light being extinguished, a deep reversed suction into silence ending with a low boom", 4.5),
    ("exit_light", "stepping into blinding divine light, a rising angelic choir swell with a warm shimmering whoosh, triumphant and peaceful", 8.0),
    ("owl_far", "a single distant owl hooting twice in a foggy night, far away and echoing", 3.5),
    ("gust_grass", "a single slow gust of wind sweeping across a grass field, rising and falling", 6.0),
    ("ember_whoosh", "a small ember flying through the air with a soft fiery whoosh and crackle", 1.5),
]
NEG = ["vocals with lyrics", "pop", "edm", "trap beat", "electric guitar", "lo-fi", "comedy", "upbeat"]
MUSIC = [
    ("mus_awaken", 4101, [
        {"text": "[Stillness] {instrumental, almost nothing, a held breath in the dark}", "duration_ms": 22000,
         "positive_styles": ["cinematic dark ambient film score", "very low bowed double bass drone on D", "soft felt textures", "distant airy bansuri breath",
                             "vast reverberant hall", "intimate, sacred, lonely", "extremely sparse and quiet"], "negative_styles": NEG + ["drums", "loud"]},
        {"text": "[Kindling] {instrumental, a fragile warmth appears}", "duration_ms": 24000,
         "positive_styles": ["slow warm string swells", "solo bansuri flute phrase far away", "soft low piano notes", "D minor", "tender, hopeful, patient"],
         "negative_styles": NEG + ["drums"]}]),
    ("mus_pilgrim", 5202, [
        {"text": "[Pilgrimage] {instrumental, a slow noble walk through fog}", "duration_ms": 36000,
         "positive_styles": ["epic cinematic film score", "slow noble theme on low strings and french horns", "deep sub bass", "soft frame drum heartbeat pulse",
                             "D minor", "solemn, determined, majestic", "huge concert hall reverb"], "negative_styles": NEG},
        {"text": "[Onward] {instrumental, the theme widens with quiet grandeur}", "duration_ms": 36000,
         "positive_styles": ["full string orchestra swelling", "distant choir", "solo cello melody", "tanpura drone", "awe, reverence, quiet grandeur"],
         "negative_styles": NEG}]),
    ("mus_maze", 6303, [
        {"text": "[Labyrinth] {instrumental, restrained relentless tension, a clock that never stops}", "duration_ms": 40000,
         "positive_styles": ["dark cinematic tension score", "pulsing low string ostinato in D minor", "ticking clock percussion", "deep sub bass hits",
                             "eerie high string harmonics", "ominous male choir pad", "steady 96 bpm", "suspenseful, claustrophobic"], "negative_styles": NEG},
        {"text": "[Deeper] {instrumental, the same pulse, tighter and darker}", "duration_ms": 40000,
         "positive_styles": ["pulsing low strings", "taiko heartbeat", "rising dissonant brass swells", "ticking percussion", "relentless, anxious, building"],
         "negative_styles": NEG}]),
    ("mus_maze_high", 7404, [
        {"text": "[Moonfall] {instrumental, urgent, time is running out}", "duration_ms": 50000,
         "positive_styles": ["intense cinematic action tension score", "driving staccato strings in D minor", "thunderous taiko drums", "braam low brass hits",
                             "frantic ticking percussion", "choir stabs", "urgent, desperate, epic"], "negative_styles": NEG}]),
    ("mus_complete", 8505, [
        {"text": "[Dawn] {instrumental, release, a door of light opens}", "duration_ms": 16000,
         "positive_styles": ["triumphant sacred orchestral swell", "full choir and strings resolving to D major", "temple bells", "conch shell", "cathartic, radiant, majestic"],
         "negative_styles": NEG}]),
]
VO = {
    "vo_j1": "The night is deep... and your lantern sleeps.",
    "vo_j2": "Bring your hands together. Strike stone against stone... and wake the flame.",
    "vo_j3": "Yes. Again. Let it catch.",
    "vo_j4": "The flame remembers you.",
    "vo_j5": "Hold the left trigger to raise your lantern. It is the only light you will have.",
    "vo_j6": "Now... look up. Find the moon.",
    "vo_j7": "The moon is your only clock. When it touches the horizon... the night is lost.",
    "vo_j8": "Walk the path. Push the stick forward.",
    "vo_j9": "Do not let it go dark.",
    "vo_j10": "A shrine of the old ones. This place will remember you.",
    "vo_j11": "Beyond these pillars waits the first trial. Step through.",
    "vo_m1": "The labyrinth of Vritra. It does not sleep.",
    "vo_m2": "Stand still too long... and its walls will turn against you.",
    "vo_m3": "Follow the golden bees. They know the way... but they will not wait.",
    "vo_m4": "Find the door of light, before the moon falls.",
    "vo_m5": "The maze has turned. Keep moving.",
    "vo_m6": "The moon is falling. Hurry.",
    "vo_m7": "The first trial is behind you. The river waits.",
    "vo_m8": "The night is lost. Rise again, from the shrine.",
}

if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    print("credits before", credits(), flush=True)
    json.dump(VO, open(f"{RAW}/vo_lines.json", "w"), indent=1)
    jobs = []
    with cf.ThreadPoolExecutor(max_workers=3) as ex:
        if what in ("music", "all"):
            for n, seed, chunks in MUSIC: jobs.append(ex.submit(music, n, chunks, seed))
        if what in ("voice", "all"):
            for n, t in VO.items(): jobs.append(ex.submit(voice, n, t))
        if what in ("sfx", "all"):
            for n, t, d in SFX: jobs.append(ex.submit(sfx, n, t, d))
            for n, t, d in LOOPS: jobs.append(ex.submit(sfx, n, t, d, True, 0.4))
        for j in cf.as_completed(jobs):
            r = j.result()
            if r[1] != "cached": print(*r, flush=True)
    print("credits after", credits(), flush=True)
