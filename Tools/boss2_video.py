"""ASTHI — boss cinematic v2: animate each keyframe with Seedance 2.5 (image-to-video, no native audio — the sound is designed separately).
python -I boss2_video.py [shot ...]  -> C:/Dev/work/boss2/clips/<shot>_0.mp4   (ledger-logged; submits are never auto-retried)
"""
import sys, os, json
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hf import run, spent

KEYS = r"C:/Dev/work/boss2/keys"
OUT = r"C:/Dev/work/boss2/clips"
STYLE = " Photorealistic live-action cinema, natural physics, heavy wind and drifting dust, consistent characters, no text."
# shot: (seconds, resolution, motion prompt)
CLIPS = {
    "k01_entry_wide": (7, "1080p", "The lone hooded warrior walks steadily toward the camera across the golden dunes, sword in hand, his tattered cloak and streams of sand "
                       "blowing sideways in the howling wind; slow cinematic push-in; dust drifting through the low sun's rays."),
    "k02_entry_close": (6, "720p", "Low tracking shot gliding backward in front of the warrior as he strides through deep sand toward the camera, the sword tip trailing "
                        "a groove in the sand, his cloak whipping in the gale, grains of sand streaming past the lens."),
    "k03_entry_stop": (6, "720p", "The warrior stops on the dune crest and looks up as the colossal dragon descends out of the sandstorm toward him, its vast wings "
                       "beating slowly; a giant shadow sweeps over the sand; the camera tilts up slowly."),
    "k04_dragon_entry": (7, "1080p", "The colossal dragon rears up and roars, its vast wings beating powerfully, its spiked tail lashing, a wall of sand and smoke blasting "
                         "outward, fire flickering on the dune; the warrior braces against the gust, cloak torn sideways; subtle camera shake."),
    "k05_dragon_roar": (5, "720p", "The dragon roars straight into the camera, jaws opening wider, the molten glow pulsing in its throat, hot embers and sand blasting "
                        "toward the lens; heavy camera shake."),
    "k06_fire_deflect": (6, "1080p", "The dragon breathes a roaring torrent of fire at the warrior; he holds his sword up before him and the flames split around the "
                         "blade into two rivers of fire that roar past him on both sides, his cloak blown back, the sand glowing orange."),
    "k07_wing_dodge": (5, "720p", "The giant wing sweeps across the frame low and fast like a scythe; the warrior dives forward and rolls beneath its edge as the sand "
                       "explodes; fast dynamic action easing into slow motion."),
    "k08_head_standoff": (6, "720p", "The dragon's enormous head hovers low before the lone warrior, breathing heavily, molten light pulsing in its jaws, dust swirling "
                          "around them; the warrior slowly raises his sword; tense slow push-in."),
    "k09_bow_draw": (5, "720p", "The warrior holds the bow at full draw, takes aim, and releases; the arrow streaks straight toward the dragon's glowing eye; the "
                     "bowstring shivers; his cloak streams in the wind; slight slow motion."),
    "k10_eye_strike": (5, "720p", "The arrow buries itself in the dragon's eye; molten light bursts from the wound; the dragon recoils and shrieks, thrashing its "
                       "head, dust exploding around it."),
    "k11_peak": (5, "720p", "The blinded dragon's colossal head lowers through the clouds toward the lone warrior on the rock peak; the clouds swirl around it; "
                 "slow dramatic tilt up."),
    "k12_leap": (6, "1080p", "The warrior leaps from the rock peak high into the sky toward the dragon's head, sword raised over his head, his cloak spreading "
                 "like wings; slow motion; the camera rises with him through the clouds."),
    "k13_strike": (5, "1080p", "In slow motion the warrior drives the sword down into the dragon's skull; a blinding burst of golden light erupts and a shockwave "
                   "ring blows the clouds outward; the dragon's last roar."),
    "k14_green_world": (7, "1080p", "The camera slowly pushes past the warrior standing on the rock peak to reveal lush green mountains, waterfalls and rivers rushing "
                        "through emerald valleys, clouds drifting, sunlight breaking through; peaceful wonder."),
    "k15_river": (6, "720p", "Aerial drone shot gliding over a great river rushing in white rapids through what was desert, green grass spreading across the dunes "
                  "from its banks, waterfalls in the distance, birds flying in golden light; rebirth."),
}

def job(name):
    try:
        secs, res_, prompt = CLIPS[name]
        url = json.load(open(f"{KEYS}/urls.json"))[name]
        est = round(secs * (0.18 if res_ == "1080p" else 0.075), 2)
        files, res = run("bytedance/seedance-2.5/image-to-video",
                         {"image_url": url, "prompt": prompt + STYLE, "duration": secs, "resolution": res_, "bitrate_mode": "high", "generate_audio": False},
                         est, f"boss2 clip {name}", OUT, name)
        return name, files
    except Exception as e:
        print("FAILED", name, repr(e)[:300], flush=True)
        return name, []

if __name__ == "__main__":
    want = sys.argv[1:] or list(CLIPS)
    os.makedirs(OUT, exist_ok=True)
    with ThreadPoolExecutor(4) as ex:
        for name, files in ex.map(job, want): print(name, files, flush=True)
    print(f"ledger total ~${spent():.2f}")
