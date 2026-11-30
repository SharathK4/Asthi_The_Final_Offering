"""ASTHI — journey foley (ElevenLabs sound generation): footsteps on frosted heath, the wool cloak, the iron lantern, grass parting.
python -I audio_gen4.py   -> raw files in C:/Dev/work/audio/raw4 ; then audio_master4.py slices steps and masters everything
"""
import os, json, time, subprocess, concurrent.futures as cf, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw4"
os.makedirs(RAW, exist_ok=True)
def key(n): return [l.split("=", 1)[1].strip() for l in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8") if l.startswith(n + "=")][0]
H = {"xi-api-key": key("ELEVENLABS_API_KEY"), "Content-Type": "application/json"}

def post(body, out):
    if any(os.path.exists(out + e) for e in (".wav", ".mp3")): return "cached"
    last = None
    for fmt in ("wav_48000", "mp3_44100_192"):
        for _ in range(3):
            try: r = requests.post("https://api.elevenlabs.io/v1/sound-generation", params={"output_format": fmt}, headers=H, json=body, timeout=600)
            except Exception as e: last = repr(e); time.sleep(4); continue
            if r.status_code == 200:
                open(out + (".wav" if fmt.startswith("wav") else ".mp3"), "wb").write(r.content)
                json.dump({"fmt": fmt, "body": body}, open(out + ".json", "w"), indent=1); return fmt
            last = f"{r.status_code} {r.text[:200]}"
            if r.status_code in (400, 401, 403, 422): break
            time.sleep(5)
    return "FAILED " + str(last)

NO = " No music, no voices, no birds, no insects."
SFX = [
    ("steps_walk_a", "Slow, heavy footsteps of one tired person walking through dry frosted heather and brittle tall grass at night, feet bound in soft leather wraps, crisp crunch of frost on every step, close microphone, steady slow pace." + NO, 12, False),
    ("steps_walk_b", "Footsteps walking slowly over frozen dry moorland heath, each step a soft crunch of frosted twigs and dry grass under wrapped leather feet, close and intimate, very clean recording." + NO, 12, False),
    ("steps_run", "One person running through dry frosted heather and tall dry grass at night, fast crunching footsteps, grass whipping against the legs, close microphone." + NO, 9, False),
    ("cloak_walk", "A long heavy wool cloak swishing and brushing against tall dry grass with each slow step, soft fabric movement only, close microphone, no footsteps." + NO, 10, True),
    ("cloak_run", "A heavy wool cloak flapping and snapping in cold wind while someone runs, thick fabric whooshes, close microphone, no footsteps." + NO, 8, False),
    ("lantern_swing", "An old hand-forged iron lantern swinging gently from its ring handle as someone walks, tiny rhythmic metal creaks and soft clinks of the iron ring, glass rattles very faintly, close microphone." + NO, 10, True),
    ("grass_part", "Dry heather and tall frosted grass being pushed aside by legs and a long cloak, soft brushing and crackling, close microphone, slow." + NO, 8, False),
    ("wind_gust_c", "A single strong cold gust of wind sweeping across an open moor at night, rising and falling, rushing through dry grass and heather from left to right." + NO, 7, False),
    ("wind_gust_d", "A long low gust of night wind rolling over a misty meadow, dry grass hissing in waves, then settling." + NO, 8, False),
]

if __name__ == "__main__":
    def job(s):
        name, text, dur, loop = s
        return name, post({"text": text, "duration_seconds": dur, "prompt_influence": 0.6, "loop": loop, "model_id": "eleven_text_to_sound_v2"}, f"{RAW}/{name}")
    with cf.ThreadPoolExecutor(3) as ex:
        for name, res in ex.map(job, SFX): print(name, res, flush=True)
