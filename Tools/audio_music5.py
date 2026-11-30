"""Two cinematic cues for the journey's key moments (no gameplay music): ElevenLabs Music composition plans.
  garden  : the staff planted at the shrine -> the walk round the hill -> the maze revealed below (~60 s)
  gate    : the door of light at the maze's end (~50 s)
python -I audio_music5.py  -> C:/Dev/work/audio/raw5/music_<name>_<seed>.(wav|mp3)
"""
import os, json, time, subprocess, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
RAW = r"C:/Dev/work/audio/raw5"
def key(n): return [l.split("=", 1)[1].strip() for l in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8") if l.startswith(n + "=")][0]
H = {"xi-api-key": key("ELEVENLABS_API_KEY"), "Content-Type": "application/json"}
NEG = ["vocals with lyrics", "pop", "electronic beats", "drum kit", "rock", "upbeat", "cheesy", "synth lead", "edm", "hip hop"]

CUES = {
    "garden": [
        {"text": "[Shrine] {instrumental, a sacred stillness as the staff is planted}", "duration_ms": 16000,
         "positive_styles": ["tanpura drone", "solo cello long low notes", "one distant temple bell", "solemn, reverent, ancient", "pianissimo", "vast reverb"], "negative_styles": NEG + ["drums"]},
        {"text": "[Path] {instrumental, a slow walk in the dark, leave space for a narrator}", "duration_ms": 14000,
         "positive_styles": ["low string ostinato slowly rising", "distant wordless male choir hum", "minimal, patient, mysterious", "D minor", "mythic Indian epic film score"], "negative_styles": NEG + ["drums"]},
        {"text": "[Reveal] {instrumental, the maze opens below: a vast dark swell of awe}", "duration_ms": 17000,
         "positive_styles": ["full strings and choir swell", "low brass", "deep taiko boom, sparse", "overwhelming awe", "fortissimo", "epic cinematic"], "negative_styles": NEG},
        {"text": "[Descent] {instrumental, the swell dissolves into a held drone and wind}", "duration_ms": 13000,
         "positive_styles": ["sustained low drone", "high strings fading", "decaying to near silence", "ominous calm"], "negative_styles": NEG + ["drums"]},
    ],
    "gate": [
        {"text": "[Approach] {instrumental, a luminous door glows in the darkness}", "duration_ms": 16000,
         "positive_styles": ["high string harmonics", "soft warm organ pad", "quiet awe", "pianissimo", "ethereal, sacred"], "negative_styles": NEG + ["drums"]},
        {"text": "[Light] {instrumental, walking into the light: choir and strings swell into a warm major chord}", "duration_ms": 20000,
         "positive_styles": ["soaring choir swell", "warm strings crescendo", "D major", "transcendent, peaceful, overwhelming light", "fortissimo"], "negative_styles": NEG + ["drums"]},
        {"text": "[Release] {instrumental, the chord dissolves into silence}", "duration_ms": 14000,
         "positive_styles": ["sustained chord fading", "single high violin", "decaying to silence", "peace"], "negative_styles": NEG + ["drums"]},
    ],
}

def gen(name, seed):
    out = f"{RAW}/music_{name}_{seed}"
    if os.path.exists(out + ".wav") or os.path.exists(out + ".mp3"): return "cached"
    body = {"composition_plan": {"chunks": CUES[name]}, "model_id": "music_v2_5", "seed": seed}
    for fmt in ("pcm_48000", "mp3_44100_128"):
        r = requests.post("https://api.elevenlabs.io/v1/music", params={"output_format": fmt}, headers=H, json=body, timeout=900)
        if r.status_code == 200:
            if fmt.startswith("pcm"):
                open(out + ".pcm", "wb").write(r.content)
                subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", "48000", "-ac", "2", "-i", out + ".pcm", out + ".wav"], check=True)
                os.remove(out + ".pcm")
            else:
                open(out + ".mp3", "wb").write(r.content)
            return fmt
        print(name, fmt, r.status_code, r.text[:160])
    return "FAILED"

if __name__ == "__main__":
    for name, seed in (("garden", 6101), ("garden", 6102), ("gate", 6201), ("gate", 6202)):
        print(name, seed, gen(name, seed), flush=True)
