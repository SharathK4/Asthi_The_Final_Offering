"""Pilgrim concept sheets for 3D modelling (Higgsfield Qwen-Image-3 edit, ~$0.06 each).
Inputs: crops of the pilgrim from References/Game_Starting_Scene image 20 (standing) and image 18 (kneeling).
python -I pilgrim_concept.py [body] [cloak] [props]   ->  C:/Dev/work/pilgrim/sheet_<name>_0.png
"""
import sys
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

W = r"C:/Dev/work/pilgrim"
COMMON_NEG = ("text, labels, captions, watermark, logo, extra limbs, extra fingers, cropped feet, cut off head, perspective distortion, "
              "dramatic lighting, rim light, cast shadows on the background, vignette, gradient background, multiple different characters, "
              "cartoon, anime, illustration, painting, low detail")

SHEETS = {
    "body": dict(seed=2101, prompt=(
        "Character turnaround sheet for a 3D game model, based on the hooded pilgrim in image 1 and image 2. "
        "Show the same character three times side by side at identical scale on a plain flat mid-grey background: FRONT view, RIGHT SIDE view, BACK view. "
        "Orthographic, full body from head to toe with empty space around, standing straight in a neutral A-pose: arms straight and angled about 35 degrees away "
        "from the body, palms facing down, fingers together, feet slightly apart. "
        "This is the body under the cloak: a lean, tall man in a close-fitting knee-length tunic of dark charcoal undyed wool with a thin rope belt, "
        "dark narrow trousers, forearms and hands tightly bound in pale weathered linen strips with the fingers free, feet in wrapped leather foot-bindings. "
        "The head is completely wrapped in dark cloth bands like a shroud: no visible face, eyes, hair or skin. "
        "No cloak, no hood, no cape, no weapon, no accessories. Soft even studio light, photoreal fabric detail, AAA game character concept, high detail."),
        neg="cloak, cape, hood, sword, staff, lantern, face, eyes, mouth, hair, beard, skin, " + COMMON_NEG),
    "cloak": dict(seed=2102, prompt=(
        "Character turnaround sheet for a 3D game model: the hooded pilgrim of image 1 and image 2 wearing his heavy floor-length cloak exactly like image 1. "
        "Show the same character three times side by side at identical scale on a plain flat mid-grey background: FRONT view, RIGHT SIDE view, BACK view. "
        "Orthographic, full body from head to toe with empty space around, standing straight. "
        "One closed, minimal silhouette of thick charcoal-black wool falling from a deep rounded hood to the ground; the hood is up and the face is lost in "
        "complete darkness; heavy natural vertical folds; a slightly frayed, dirt-darkened hem brushing the ground; the arms hang hidden under the cloak, "
        "only the pale linen-wrapped fingers of the left hand show at the cloak's edge. "
        "Soft even studio light, photoreal heavy wool texture, AAA game character concept, high detail."),
        neg="face, eyes, skin, staff, sword, lantern, belt buckle, ornaments, embroidery, " + COMMON_NEG),
    "props": dict(seed=2103, prompt=(
        "Prop sheet for a 3D game on a plain flat mid-grey background, soft even studio light, orthographic views, no shadows. "
        "LEFT HALF: the pilgrim's cross-staff from image 1, shown upright at full length twice, front view and side view: a tall straight weathered "
        "dark wooden pole about 2.4 meters, a short crossbar fixed near the top with tight cord lashing, the top above the crossbar tapering into a slim "
        "plain iron spear point, the foot shod with a worn iron ferrule. "
        "RIGHT HALF: the pilgrim's hand lantern, shown twice, front view and side view: an old hand-forged dark iron lantern, square body with four "
        "smoky glass panes, a pierced conical roof, a ring handle on top, minimal and austere, soot-stained, unlit. "
        "Photoreal materials, AAA game prop concept, high detail."),
        neg="person, hands, flame, glow, light rays, ornaments, gems, gold, " + COMMON_NEG),
}

if __name__ == "__main__":
    want = sys.argv[1:] or list(SHEETS)
    refs = [upload(f"{W}/ref_standing.jpg"), upload(f"{W}/ref_kneeling.jpg")]
    for name in want:
        s = SHEETS[name]
        imgs = refs[:1] if name == "props" else refs
        files, _ = run("alibaba/qwen-image-3/edit",
                       {"image_urls": imgs, "prompt": s["prompt"], "resolution": "2k", "aspect_ratio": "16:9", "seed": s["seed"],
                        "negative_prompt": s["neg"], "prompt_extend": False, "enable_thinking": False},
                       0.06, f"pilgrim concept sheet: {name}", W, f"sheet_{name}")
        print(name, files)
    print(f"ledger total ~${spent():.2f}")
