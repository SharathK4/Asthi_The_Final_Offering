"""ASTHI boss fight — Vritra: SFX, intro/ending cues, after-story narration (ElevenLabs).
python -I audio_gen8.py   -> C:/Dev/work/audio/raw8
"""
import os, sys, concurrent.futures as cf, subprocess, requests
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_gen5 as g5
import audio_music5 as m5
RAW = r"C:/Dev/work/audio/raw8"
os.makedirs(RAW, exist_ok=True)
g5.RAW = RAW; m5.RAW = RAW
NO = " No music, no voices."
SFX = [
    ("roar_rise", "A colossal ancient serpent-dragon rising out of a frozen lake: a slow, enormous, guttural roar that builds from a deep sub-bass rumble into a terrifying bellow, with icy water pouring off its body, huge and distant, cinematic." + NO, 9, False),
    ("roar_pain", "A gigantic serpent-dragon shrieking in agony after being struck in the eye: a piercing high scream over a deep guttural roar, echoing across mountains." + NO, 5, False),
    ("roar_final", "The final enraged roar of a colossal dragon-serpent before it lunges, a massive deep bellow with a tearing scream on top, cinematic, earth-shaking." + NO, 6, False),
    ("death_groan", "A colossal serpent's dying groan fading into a long, deep, sorrowful exhale that dissolves into silence, enormous and mournful." + NO, 7, False),
    ("hiss", "A huge serpent's sharp cold hiss, close and threatening, like steam and ice crackling from a giant mouth." + NO, 2.5, False),
    ("coil_rush", "The enormous scaled body of a giant serpent rushing past through shallow icy water, a deep heavy whoosh with water spray and scales grinding." + NO, 4, False),
    ("water_surge", "A colossal creature erupting from a lake: a massive surge and explosion of water, a towering splash crashing down, deep and huge." + NO, 5, False),
    ("splash_fall", "A gigantic body collapsing into a frozen lake: a thunderous impact, ice shattering, a huge wave of water rolling away." + NO, 6, False),
    ("frost_charge", "A rising crystalline charge of freezing energy gathering in a dragon's throat, icy tinkling and a deep rising hum." + NO, 2, False),
    ("frost_lance", "A spear of ice hurtling past at high speed, a sharp crystalline whoosh with a cold shimmer." + NO, 1.5, False),
    ("ice_shatter", "A spear of ice shattering against a steel sword blade: bright crystalline burst and tinkling shards." + NO, 1.5, False),
    ("parry_perfect", "A perfect sword parry: a ringing high metallic clang that sings and resonates, with a deep impact thump underneath, satisfying and powerful." + NO, 2.5, False),
    ("block_heavy", "A heavy blow absorbed by a sword held in defense, a dull grinding metallic impact and the wielder's grunt of effort." + NO, 1.5, False),
    ("hurt", "A powerful icy blow striking a warrior: a heavy cold impact with ice crunching and a sharp breath knocked out." + NO, 1.5, False),
    ("bow_raise", "A longbow being raised quickly, leather creak and a soft wooden knock." + NO, 1, False),
    ("bow_draw", "A heavy yew longbow being slowly drawn to full: deep creaking wood, a tightening bowstring, leather straining." + NO, 2.5, False),
    ("bow_release", "A longbow string released at full draw: a powerful deep twang and the snap of the arrow leaving." + NO, 1.2, False),
    ("arrow_fly", "An arrow flying fast past the ear and away into the distance, a sharp fluttering whoosh." + NO, 1.5, False),
    ("arrow_hit_scale", "An arrow glancing off thick armored dragon scales, a hard knock and a skid." + NO, 1, False),
    ("arrow_hit_eye", "An arrow striking deep into a giant creature's eye: a wet thunk with a crunching impact, heavy and visceral." + NO, 1.5, False),
    ("sword_draw", "A steel sword drawn from its scabbard, a long clean metallic ring." + NO, 1.5, False),
    ("sword_ember", "A sword blade igniting with a glowing ember charge, a low fiery hum swelling with a metallic shimmer." + NO, 2.5, False),
    ("finisher_slash", "A single devastating slow-motion sword slash cutting through a giant creature: a deep whoosh, a massive tearing impact, and a resonant ringing blade." + NO, 3, False),
    ("slowmo_in", "Time slowing down: a deep descending whoosh that stretches into a muffled heartbeat." + NO, 2, False),
    ("blizzard", "A cold blizzard over a frozen lake at night, howling wind gusts with fine snow hissing, vast and lonely." + NO, 20, True),
    ("ice_thaw", "A frozen lake thawing: ice cracking and groaning across a huge area, then water rushing and flowing freely like rivers returning." + NO, 10, False),
    ("heartbeat_slow", "A single slow deep heartbeat, muffled and close." + NO, 1.5, False),
]
LINES = {
    "b1": "[low, hoarse] Vritra. The serpent who swallowed the rivers.",
    "b2": "[whispers, intense] Wait for it to strike.",
    "b3": "[low] Its eye. Now.",
    "b4": "[low, hoarse, slow] He fell... and the waters he had swallowed remembered their way home.",
    "b5": "[quietly] The rivers ran again. And somewhere beyond the mountains... the next offering was already waiting.",
}
NEG = m5.NEG
m5.CUES["boss_intro"] = [
    {"text": "[Rising] {instrumental, something colossal rises from a frozen lake in the fog: tense, ominous, building}", "duration_ms": 14000,
     "positive_styles": ["deep sub-bass drone", "low taiko hits, sparse", "dissonant low strings rising", "tense, ominous, colossal", "cinematic trailer"], "negative_styles": NEG},
    {"text": "[Reveal] {instrumental, the serpent towers over the warrior: a massive braam and hold}", "duration_ms": 8000,
     "positive_styles": ["enormous low brass braam", "huge taiko impact", "choir hum, no words", "fortissimo then hold", "epic"], "negative_styles": NEG},
]
m5.CUES["boss_end"] = [
    {"text": "[Fall] {instrumental, the great serpent falls into the lake: sorrowful awe}", "duration_ms": 14000,
     "positive_styles": ["solo cello lament", "low strings swell", "distant wordless choir", "sorrowful awe", "slow"], "negative_styles": NEG + ["drums"]},
    {"text": "[Rivers] {instrumental, the ice thaws and the rivers return: hope rising to a warm triumphant chord}", "duration_ms": 22000,
     "positive_styles": ["bansuri flute melody", "warm strings crescendo", "choir swell, no words", "hopeful, triumphant, Indian epic film score", "D major"], "negative_styles": NEG},
    {"text": "[Ending] {instrumental, the chord settles into peace for the after-story}", "duration_ms": 16000,
     "positive_styles": ["sustained warm chord", "tanpura drone", "single high violin", "peaceful, fading slowly"], "negative_styles": NEG + ["drums"]},
]

if __name__ == "__main__":
    with cf.ThreadPoolExecutor(6) as ex:
        jobs = [ex.submit(g5.sfx, s) for s in SFX] + [ex.submit(g5.tts, kv) for kv in LINES.items()]
        jobs += [ex.submit(m5.gen, "boss_intro", 401), ex.submit(m5.gen, "boss_end", 402)]
        for f in cf.as_completed(jobs):
            try: print(f.result(), flush=True)
            except Exception as e: print("ERR", repr(e)[:200], flush=True)
