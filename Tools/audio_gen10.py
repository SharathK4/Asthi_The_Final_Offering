"""ASTHI boss cinematic v2 (the desert dragon): a deep trailer narrator + the desert / dragon / fight / rebirth sound design (ElevenLabs).
python -I audio_gen10.py -> C:/Dev/work/audio/raw10     (credits are tight: a few short lines, ~12 effects; bow/arrow/sword reuse raw8)
"""
import os, sys, concurrent.futures as cf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_gen5 as g5
RAW = r"C:/Dev/work/audio/raw10"; os.makedirs(RAW, exist_ok=True); g5.RAW = RAW
VOICES = {"don": "JJCR1UICgHnHljtvu5uF", "trailer": "ZGgk7KqsgEdrlwJ93DA8"}     # deep epic trailer narrators (shared library)
LINES = {
    "n1": "The dragon drank the rivers... [pause] until the whole world turned to sand.",
    "n2": "Kings fell. [pause] Gods fell silent.",
    "n3": "Now... [pause] one man walks into the storm.",
    "n4": "And the waters... [pause] came home.",
}
NO = " No music, no voices."
SFX = [
    ("wind_storm", "A howling desert sandstorm: deep roaring wind gusts, sand hissing and streaming across dunes, vast and powerful." + NO, 22, True),
    ("sand_steps", "Slow, heavy, determined footsteps of a warrior striding through deep dry sand in a strong wind, a heavy cloak snapping, close and cinematic." + NO, 8, False),
    ("dragon_roar", "A colossal dragon's deafening roar: an earth-shaking bass bellow with a tearing scream on top, echoing across a desert, terrifying and huge." + NO, 6, False),
    ("dragon_wings", "Enormous leathery dragon wings beating slowly and powerfully, each flap a huge gust of wind blasting sand." + NO, 6, False),
    ("dragon_land", "A gigantic creature slamming down onto sand dunes: a ground-shaking thud, sand exploding outward, rumbling." + NO, 4, False),
    ("fire_breath", "A dragon breathing a massive roaring torrent of fire: an intense rushing blast of flame, crackling and hissing." + NO, 5, False),
    ("sword_fire", "A steel sword held against a stream of dragon fire: a bright metallic ring as the flames split and roar past on both sides." + NO, 4, False),
    ("wing_sweep", "A giant wing sweeping low overhead like a scythe: a colossal whoosh, an explosion of sand, a man diving and rolling." + NO, 3, False),
    ("dragon_pain", "A gigantic dragon shrieking in agony after an arrow pierces its eye: a piercing scream over a deep guttural roar." + NO, 4, False),
    ("leap_rise", "A warrior leaping impossibly high in slow motion: a deep rising whoosh building into a swelling roar of wind." + NO, 4, False),
    ("dragon_death", "A colossal dragon's dying roar fading into a long final exhale, then its enormous body crashing down into sand." + NO, 7, False),
    ("rebirth", "Water rushing back into a dry riverbed and flowing freely, a waterfall, birdsong, wind through green trees, peaceful and bright." + NO, 12, False),
    ("braam", "A massive cinematic trailer braam: a huge brass-like impact with deep sub-bass boom and long tail." + NO, 5, False),
]

def tts(item):
    (k, text), voice = item
    body = {"text": text, "model_id": "eleven_v3", "voice_settings": {"stability": 0.5, "similarity_boost": 0.85, "style": 0.45}}
    return f"{k}_{voice}", g5.post(f"https://api.elevenlabs.io/v1/text-to-speech/{VOICES[voice]}", body, f"{RAW}/vo_{k}_{voice}.mp3", "mp3_44100_128")

if __name__ == "__main__":
    with cf.ThreadPoolExecutor(3) as ex:
        for k, r in ex.map(tts, [(kv, v) for kv in LINES.items() for v in VOICES]): print("vo", k, r, flush=True)
        for k, r in ex.map(g5.sfx, SFX): print("sfx", k, r, flush=True)
