"""ASTHI — journey to the maze: trailer-voice lines (David, eleven_v3) + SFX for the shrine, the overlook, the maze and the door.
python -I audio_gen5.py   -> C:/Dev/work/audio/raw5
"""
import os, json, time, concurrent.futures as cf, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw5"
os.makedirs(RAW, exist_ok=True)
def key(n): return [l.split("=", 1)[1].strip() for l in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8") if l.startswith(n + "=")][0]
H = {"xi-api-key": key("ELEVENLABS_API_KEY"), "Content-Type": "application/json"}
DAVID = "laTmoAT4stwoPzthxjZT"

LINES = {
    "j1": "[low, gravelly] The shrine of the first offering.",
    "j2": "[quietly] Leave your staff here. [pause] It will keep this place... until you return.",
    "j3": "[low] Below... a garden that has swallowed every pilgrim before you.",
    "j4": "When you are lost... [pause] follow the golden ones. [pause] They will not wait for you.",
    "j5": "[whispers] Do not trust your eyes.",
    "j6": "[low, gravelly] The first gate opens... [pause] for those who do not look back.",
}
NO = " No music, no voices."
SFX = [
    ("bees_pass_a", "A small swarm of glowing bees darting fast past the listener from left to right, intense close buzzing that whips by and fades." + NO, 4, False),
    ("bees_pass_b", "Three or four bees zipping quickly away down a narrow hedge corridor, high fast buzz receding into the distance." + NO, 4, False),
    ("bees_hover", "A few bees hovering close in the dark, soft warm buzzing that circles slowly." + NO, 6, True),
    ("staff_plant", "A heavy wooden staff driven firmly into cold earth, one deep solid thud with a soft crunch of frozen soil." + NO, 3, False),
    ("shrine_glow", "A slow warm swell of resonant golden tone blooming out of silence, like a struck singing bowl and a distant choir breath, gentle and sacred, no sparkles." + NO, 7, False),
    ("shrine_bell", "One deep ancient temple bell struck once far away, long resonant decay in a misty valley." + NO, 9, False),
    ("beam_hum", "A low ominous red energy drone, a deep steady hum with slow beating overtones, distant and huge." + NO, 10, True),
    ("hedge_wind", "Cold night wind moving through tall dense clipped hedges, leaves rustling softly and continuously all around, enclosed and intimate." + NO, 12, True),
    ("door_light", "A vast warm luminous drone of light, soft rising harmonic shimmer like an organ of pure light, peaceful and immense." + NO, 12, True),
    ("door_enter", "Stepping into blinding warm light, a great slow whoosh of air and a rising angelic chord that swells and then dissolves into silence." + NO, 8, False),
    ("checkpoint_breath", "A deep calm breath of wind over stones, settling, like the world exhaling." + NO, 5, False),
]

def post(url, body, out, fmt):
    if os.path.exists(out): return "cached"
    for _ in range(3):
        try: r = requests.post(url, params={"output_format": fmt}, headers=H, json=body, timeout=600)
        except Exception as e: last = repr(e); time.sleep(4); continue
        if r.status_code == 200: open(out, "wb").write(r.content); return "ok"
        last = f"{r.status_code} {r.text[:200]}"
        if r.status_code in (400, 401, 403, 422): break
        time.sleep(5)
    return "FAILED " + last

def tts(item):
    k, text = item
    body = {"text": text, "model_id": "eleven_v3", "voice_settings": {"stability": 0.5, "similarity_boost": 0.8, "style": 0.35}}
    r = post(f"https://api.elevenlabs.io/v1/text-to-speech/{DAVID}", body, f"{RAW}/vo_{k}.pcm", "pcm_44100")
    if r in ("ok", "cached") and not os.path.exists(f"{RAW}/vo_{k}.wav"):
        import subprocess
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", "44100", "-ac", "1", "-i", f"{RAW}/vo_{k}.pcm", f"{RAW}/vo_{k}.wav"], check=True)
    if not r.startswith("FAILED"): return k, r
    return k, post(f"https://api.elevenlabs.io/v1/text-to-speech/{DAVID}", body, f"{RAW}/vo_{k}.mp3", "mp3_44100_128")

def sfx(item):
    name, text, dur, loop = item
    body = {"text": text, "duration_seconds": dur, "prompt_influence": 0.6, "loop": loop, "model_id": "eleven_text_to_sound_v2"}
    return name, post("https://api.elevenlabs.io/v1/sound-generation", body, f"{RAW}/{name}.mp3", "mp3_44100_192")

if __name__ == "__main__":
    with cf.ThreadPoolExecutor(3) as ex:
        for k, r in ex.map(tts, LINES.items()): print("vo", k, r, flush=True)
        for k, r in ex.map(sfx, SFX): print("sfx", k, r, flush=True)
    json.dump(LINES, open(f"{RAW}/lines.json", "w"), indent=1)
