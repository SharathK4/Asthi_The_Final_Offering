"""ASTHI — new footsteps (the creator found the grass squish annoying): soft leather boots on frozen hard earth with a thin frost
crust. Sequences are generated, then sliced into single steps by audio_master9.  python -I audio_gen9.py -> C:/Dev/work/audio/raw9"""
import os, sys, concurrent.futures as cf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_gen5 as g5
RAW = r"C:/Dev/work/audio/raw9"; os.makedirs(RAW, exist_ok=True); g5.RAW = RAW
NO = " No music, no voices, no grass, no squelch, no wet sounds."
SFX = [(f"steps_{i}", t + NO, 7, False) for i, t in enumerate([
    "Slow, calm footsteps of one person walking on frozen hard earth with a thin crust of frost, soft leather boots, each step a gentle dry crunch, close and quiet, natural spacing.",
    "A lone traveller walking slowly over cold compacted soil and fine frost, soft muffled leather-boot footsteps, delicate crisp texture, very quiet, intimate.",
    "Soft footsteps on frost-covered stone and frozen dirt at night, light dry crunch, gentle heel-toe, unhurried walk, close microphone, subtle.",
    "Gentle walking footsteps on hard frozen ground dusted with powder snow, soft and dry, muted, calm pace, quiet and cinematic.",
])]
if __name__ == "__main__":
    with cf.ThreadPoolExecutor(4) as ex:
        for k, r in ex.map(g5.sfx, SFX): print("sfx", k, r, flush=True)
