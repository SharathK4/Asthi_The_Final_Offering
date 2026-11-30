"""ASTHI v0.5 — the moon clock, the gorge, the lost night: voice lines + SFX (ElevenLabs), then the opening's new minimal sound design.
python -I audio_gen6.py   -> C:/Dev/work/audio/raw6
"""
import os, sys, concurrent.futures as cf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_gen5 as g5
RAW = r"C:/Dev/work/audio/raw6"
os.makedirs(RAW, exist_ok=True)
g5.RAW = RAW
LINES = {
    "m1": "[whispers] The moon... is sinking.",
    "m2": "[urgent whisper] Hurry.",
    "l1": "[low, hoarse, exhausted] The night... is lost.",
}
NO = " No music, no voices."
SFX = [
    ("night_drone", "A deep, slow, ominous sub-bass drone, dark and enormous, barely moving, a faint dissonant low string swell inside it, cinematic suspense bed." + NO, 20, True),
    ("heartbeat", "One deep slow cinematic heartbeat, a heavy muffled double thump felt in the chest, very low and close." + NO, 1.4, False),
    ("gorge_wind", "Cold wind moaning through a narrow rocky ravine at night, a hollow whistling howl rising and falling, enclosed stone." + NO, 15, True),
    ("lantern_gutter", "A small oil lantern flame guttering and dying out: a few weak flickers, a soft sputter, then a tiny puff and silence." + NO, 4, False),
    ("frost_steps", "Slow footsteps of one person walking on frozen frosted grass, crisp crunching steps, close and intimate, about one step per second." + NO, 10, True),
    ("open_sub", "A single enormous slow cinematic sub-bass boom with a long dark rumbling tail, like a distant cathedral door closing, deep and minimal." + NO, 7, False),
    ("open_breath", "Very quiet low wind breathing over an empty moor at night, distant, sparse, cold, almost silent." + NO, 22, True),
    ("open_pulse", "A slow muffled low pulse like a distant war drum heard through fog, one soft deep hit every two seconds, ominous and minimal." + NO, 12, True),
    ("open_riser", "A slow dark reversed swell rising from silence into a breath-catching peak, like a held inhale, cinematic, minimal." + NO, 5, False),
    ("open_braam", "One huge low brass braam, dark and distorted, a single cinematic hit with a long ominous decay, like a Hans Zimmer trailer impact." + NO, 8, False),
]
if __name__ == "__main__":
    with cf.ThreadPoolExecutor(6) as ex:
        for k, r in ex.map(g5.tts, LINES.items()): print("vo", k, r, flush=True)
        for k, r in ex.map(g5.sfx, SFX): print("sfx", k, r, flush=True)
