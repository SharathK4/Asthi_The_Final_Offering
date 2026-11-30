"""ASTHI — boss cinematic v2 (the desert dragon): keyframes for every shot, built from the creator's four references.
 ref A (img 30): the dragon rearing and roaring over the warrior in a golden sandstorm, fire on the dunes
 ref B (img 31): the dragon's head lowered over the warrior, molten throat, golden dust
 ref C (img 32): the colossal dragon face above the clouds, the hero on a rock peak (the finale) — the green world after
 ref D (img 33): the lone hooded warrior walking through pale golden dunes, cloak in the wind (the entry)
python -I boss2_keys.py [shot ...]   -> C:/Dev/work/boss2/keys/<shot>_0.png   (qwen-image-3 edit, $0.06 each, ledger-logged)
"""
import sys, os, json
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hf import run, upload, spent

IMG = r"C:/Users/Sharath/AppData/Local/Temp/claude/7f4d9888a5e6ec4c/0cae4909-edaf-4b5f-b48d-3fbe5764c32a/images"
OUT = r"C:/Dev/work/boss2/keys"
REFS = {k: f"C:/Dev/work/boss2/refs/{n}.png" for k, n in (("A", 30), ("B", 31), ("C", 32), ("D", 33))}

HERO = ("the same lone warrior as the hooded figure in the reference: a long tattered dark-brown hooded cloak streaming in the wind, worn leather "
        "armour and wrapped boots, a long straight steel sword in his right hand, a dark recurve longbow and a quiver of arrows slung across his back, "
        "his face lost in the hood's shadow")
DRAGON = ("the same colossal ancient dragon as in the reference: charcoal-black armoured scales, a ridge of jagged spines down its neck and back, a long "
          "spiked tail curling high, vast tattered bat-like wings, long ivory fangs, a molten orange glow deep in its jaws and throat, burning amber eyes")
DESERT = "endless golden sand dunes, a howling sandstorm, thick warm amber-orange haze, low sun burning through the dust, sand streaming off the dune crests"
FILM = (" Photorealistic cinematic film still, ARRI Alexa 65, anamorphic lens, volumetric god rays through the dust, deep shadows, epic scale, "
        "rich detail, the exact colour palette and mood of the references. No text, no watermark.")
NEG = ("cartoon, anime, painting, illustration, plastic CGI, video game screenshot, text, letters, watermark, logo, frame, border, blurry, low detail, "
       "deformed hands, extra limbs, two swords, modern objects, bright blue sky")

SHOTS = {
    # 1. the entry
    "k01_entry_wide": (["D"], f"Wide cinematic 16:9 frame of the reference scene: {HERO}, walking toward the camera alone across {DESERT}. The wind tears his cloak "
                       "sideways, sand rivers flow past his boots, a vast empty sky of glowing dust. Tiny figure, enormous emptiness, centre composition." + FILM),
    "k02_entry_close": (["D"], f"Low, close tracking shot at boot height: {HERO} striding through deep sand toward the camera, the sword held low in his right hand "
                        "with its tip trailing a line through the sand, his cloak whipping in the gale, grains of sand streaming past the lens, backlit by the "
                        "low sun in the amber haze. Heroic, grounded, intense." + FILM),
    "k03_entry_stop": (["D", "A"], f"Medium shot from behind: {HERO} has stopped on a dune crest and looks up; a colossal winged shadow sweeps across the dunes "
                       f"and over him; far ahead in the storm the vague silhouette of {DRAGON} descends through the haze, wings spread. Dread and awe." + FILM),
    # 2. the dragon arrives
    "k04_dragon_entry": (["A"], f"Wide cinematic 16:9 version of the reference: {DRAGON} rearing up over the dunes, wings spread wide and beating, jaws open in a "
                         f"thunderous roar toward the tiny {HERO} standing on the dune below; a churning wall of sand and smoke behind it; fire burning on the sand "
                         "to the right. Identical composition, palette and atmosphere to the reference, widened left and right." + FILM),
    "k05_dragon_roar": (["A", "B"], f"Tight close-up of {DRAGON}'s head roaring straight at the camera: jaws wide open, rows of long ivory fangs, the molten orange "
                        "glow pouring from its throat, saliva and embers in the air, the scaled snout and brow ridges in brutal detail, sand blasting around it." + FILM),
    # 3. the fight
    "k06_fire_deflect": (["A", "D"], f"{DRAGON} unleashes a torrent of roaring fire at {HERO}; he plants his feet and raises the sword before him, and the flames split "
                         "around the blade into two rivers of fire that blast past him on both sides, his cloak blown back, the sand glowing; the dragon's "
                         "head and neck fill the top of the frame. Heroic action shot." + FILM),
    "k07_wing_dodge": (["A", "D"], f"Dynamic low-angle action shot: one vast tattered bat-like wing of {DRAGON} slices horizontally across the whole frame just above the sand "
                       f"like a giant scythe, its leading edge a blur, an explosion of sand beneath it; in the foreground {HERO} dives forward and rolls under the wing's edge, "
                       "cloak flying, sword in hand, inches from death; the dragon's body is far behind in the dust. Motion blur, power, sand spray." + FILM),
    "k08_head_standoff": (["B"], f"Wide cinematic 16:9 version of the reference, with exactly ONE person in the whole frame: {DRAGON}'s colossal head lowered to the sand right before {HERO}, the molten glow "
                          "in its open jaws lighting the dust, long fangs, the immense neck arching into the haze behind; the warrior stands his ground, tiny "
                          "before it. Identical composition, palette and atmosphere to the reference, widened." + FILM),
    "k09_bow_draw": (["B", "D"], f"Over-the-shoulder shot from just behind {HERO}: he has drawn the longbow to full, the arrow aimed straight at the burning amber "
                     f"eye of {DRAGON} whose enormous head looms in the dust ahead, the bowstring at his cheek, his cloak streaming, the sword planted in "
                     "the sand beside him. Tension, focus, shallow depth of field on the arrow tip." + FILM),
    "k10_eye_strike": (["B"], f"Close-up of {DRAGON}'s burning amber eye as an arrow strikes deep into it, a burst of embers and molten light from the wound, "
                       "the great head recoiling, scales and brow in extreme detail, dust exploding." + FILM),
    # 4. the end
    "k11_peak": (["C", "D"], f"The composition of the reference: {HERO} stands on the very top of a jagged rock peak rising out of a sea of golden dust clouds; "
                 f"above him, filling the sky, the colossal head of {DRAGON} looms down at him through the clouds, both eyes put out by arrows, molten light "
                 "dripping from its jaws. Vertical scale, awe, final confrontation. Warm amber light." + FILM),
    "k12_leap": (["C", "D"], f"{HERO} leaps impossibly high from the rock peak, soaring up through the dust clouds toward the colossal head of {DRAGON}, the sword "
                 "raised in both hands above his head for a final downward strike, cloak spread like wings behind him, the low sun blazing behind the "
                 "dragon. A breathtaking heroic moment, frozen in mid-air." + FILM),
    "k13_strike": (["k12_leap", "C"], f"The very next instant after the first image, same place high in the sky among the golden clouds: {HERO} lands on top of the "
                   f"colossal head of {DRAGON} and drives the sword two-handed down into its skull between the horns; a blinding burst of golden light erupts "
                   "from the wound, a shockwave ring blows the clouds outward, the dragon's jaws gape in a last roar, its blinded eyes dark. Slow-motion epic "
                   "climax, wide shot, both figures fully in frame." + FILM),
    "k14_green_world": (["C"], f"After the dragon's death the world is reborn, in the aesthetic of the reference: lush emerald mountains, pine forests and soft white "
                        f"clouds, rivers and waterfalls rushing through green valleys where the desert was; {HERO} stands small on the rock peak in the "
                        "foreground, cloak stirring, sword lowered, looking out over it. Golden sunlight, mist, peace, wonder. Photorealistic." + FILM.replace(
                            "the exact colour palette and mood of the references", "the soft natural greens, gold light and clouds of the reference")),
    "k15_river": (["C"], "Wide aerial cinematic shot: a great river returning, rushing in white rapids across what was golden desert, emerald grass spreading "
                  "from its banks over the dunes, waterfalls tumbling from green mountains wrapped in clouds, birds wheeling in golden morning light. Rebirth." +
                  FILM.replace("the exact colour palette and mood of the references", "the soft natural greens, gold light and clouds of the reference")),
}

_ref_urls = {}
def ref(k):
    if k not in _ref_urls: _ref_urls[k] = upload(REFS[k] if k in REFS else f"{OUT}/{k}_0.png")    # a reference letter, or an earlier keyframe
    return _ref_urls[k]

def job(name):
    try: return _job(name)
    except Exception as e:
        print("FAILED", name, repr(e)[:200], flush=True); return name, [], None

def _job(name):
    refs, prompt = SHOTS[name]
    urls = [ref(k) for k in refs]
    files, res = run("alibaba/qwen-image-3/edit",
                     {"image_urls": urls, "prompt": prompt, "resolution": "2k", "aspect_ratio": "16:9", "seed": 3100 + list(SHOTS).index(name) + int(os.environ.get("SEEDOFF", "0")),
                      "negative_prompt": NEG, "prompt_extend": False, "enable_thinking": False},
                     0.06, f"boss2 {name}", OUT, name)
    url = None
    for kk in ("images",):
        for it in (res.get(kk) or []): url = it["url"] if isinstance(it, dict) else it
    return name, files, url

if __name__ == "__main__":
    want = sys.argv[1:] or list(SHOTS)
    os.makedirs(OUT, exist_ok=True)
    for k in sorted({r for n in want for r in SHOTS[n][0]}):       # upload the references once, sequentially (the upload host is flaky)
        for attempt in range(4):
            try: ref(k); break
            except Exception as e: print("upload retry", k, repr(e)[:80], flush=True)
    urls = json.load(open(f"{OUT}/urls.json")) if os.path.exists(f"{OUT}/urls.json") else {}
    with ThreadPoolExecutor(4) as ex:
        for name, files, url in ex.map(job, want):
            if url: urls[name] = url
            print(name, files, flush=True)
            json.dump(urls, open(f"{OUT}/urls.json", "w"), indent=1)
    print(f"ledger total ~${spent():.2f}")
