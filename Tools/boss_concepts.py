"""Boss fight art (Higgsfield Qwen-Image-3 edit, ~$0.06 each), guided by the creator's references.
python -I boss_concepts.py [names...]  ->  C:/Dev/work/boss/<name>_0.png
"""
import sys, os
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

OUT = r"C:/Dev/work/boss"
IMG = r"C:/Users/Sharath/AppData/Local/Temp/claude/7f4d9888a5e6ec4c/0cae4909-edaf-4b5f-b48d-3fbe5764c32a/images"
NEG_TEX = ("perspective, horizon, sky, people, text, watermark, logo, frame, border, vignette, blur, depth of field, cartoon, painting, "
           "illustration, low detail, seams")
JOBS = {
    "head": dict(ref="23.png", seed=9101, ar="16:9", prompt=(
        "Creature turnaround sheet for a 3D game model: the HEAD of a colossal ancient serpent-dragon in the spirit of image 1 (Vritra, "
        "the serpent who swallowed the rivers). Show the same head three times side by side at identical scale on a plain flat mid-grey "
        "background: FRONT view, RIGHT SIDE view, BACK view. Orthographic, the whole head from the snout tip back to a clean neck cut, "
        "with empty space around. A long wolf-like dragon snout with a heavy jaw and fangs, deep-set eye sockets with pale glowing eyes, "
        "two long backswept horns like weathered dead branches rising from the skull, a short thick frost-white mane at the back of the "
        "skull, dark slate-grey armored scales rimed with white frost, ancient, majestic, terrifying. No whiskers, no body. Soft even "
        "studio light, no cast shadows, photoreal, AAA game creature concept, very high detail."),
        neg="body, legs, wings, whiskers, people, rider, text, labels, watermark, background scenery, fog, cartoon, toy, plastic"),
    "scales": dict(ref="23.png", seed=9102, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat, straight-on photograph of the armored hide of an ancient serpent-dragon "
        "like the creature in image 1: rows of large overlapping rounded scales, dark slate-grey to black-blue, worn chipped edges, fine "
        "pitting, white frost and rime crystals settled in every gap between scales, a faint cold iridescence. Uniform pattern from edge "
        "to edge, flat even light, no shadows, photoreal macro detail, sharp everywhere."), neg=NEG_TEX),
    "mane": dict(ref="23.png", seed=9103, ar="16:9", prompt=(
        "Photographic sprite sheet for a game: eight separate long tufts of a dragon's mane like the frosty mane of the serpent in image 1, "
        "arranged side by side with wide empty space between them, each tuft hanging vertically, long fine wispy strands of white-grey "
        "fur and frost, darker at the root, translucent wispy tips, complete from root to tip. Background: perfectly flat pure magenta "
        "(#FF00FF). Even soft light, no shadows, photoreal, sharp."),
        neg="dragon, head, body, ground, overlapping, text, watermark, cartoon, painting, colored hair, magenta hair"),
    "props": dict(ref="27.png", seed=9104, ar="1:1", prompt=(
        "A material sample board for a 3D game weapon set inspired by the hooded archer in image 1, split into four equal square "
        "quadrants, each a perfectly flat straight-on seamless surface filling its whole quadrant: TOP LEFT dark aged yew wood with fine "
        "straight grain and a worn oiled finish; TOP RIGHT tightly wrapped black leather cord binding; BOTTOM LEFT blackened folded "
        "steel with a subtle damascus wave pattern and fine scratches; BOTTOM RIGHT pale weathered bone and horn. Flat even light, no "
        "shadows, no objects, photoreal macro detail."), neg="objects, weapons, people, text, labels, borders, perspective, shadows, cartoon"),
    "mountains": dict(ref="23.png", seed=9105, ar="21:9", prompt=(
        "Ultra-wide panoramic backdrop photograph for a game: layered ranges of jagged snow mountains and a few dark spruce ridges fading "
        "into thick cold fog, each layer paler and bluer with distance, near-monochrome blue-grey-green like image 1, the whole upper half "
        "of the frame empty pale foggy sky, the lowest ridges at the bottom edge dark. Atmospheric, minimal, cinematic, photoreal."),
        neg="people, dragon, sun, moon, buildings, text, watermark, frame, vivid colours, cartoon"),
    "ice": dict(ref="23.png", seed=9106, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat top-down photograph of thin black lake ice over dark water, fine crack "
        "networks and trapped bubbles, patches of powder snow dusting, faint frost feathers, dark and cold, uniform across the frame, "
        "flat even light, no shadows, photoreal macro detail."), neg=NEG_TEX),
    "stone": dict(ref="23.png", seed=9107, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat straight-on photograph of an ancient temple floor of large fitted dark "
        "granite slabs, worn smooth by centuries, faint carved lotus and wave reliefs almost erased, hairline cracks, white frost and "
        "rime in every joint and crack, a thin dusting of snow, cold blue-grey like image 1. Uniform pattern from edge to edge, flat even "
        "light, no shadows, photoreal macro detail, sharp everywhere."), neg=NEG_TEX),
}

def job(name):
    j = JOBS[name]
    url = upload(f"{IMG}/{j['ref']}")
    files, _ = run("alibaba/qwen-image-3/edit",
                   {"image_urls": [url], "prompt": j["prompt"], "resolution": "2k", "aspect_ratio": j["ar"], "seed": j["seed"],
                    "negative_prompt": j["neg"], "prompt_extend": False, "enable_thinking": False},
                   0.06, f"boss {name}", OUT, name)
    return name, files

if __name__ == "__main__":
    want = sys.argv[1:] or list(JOBS)
    os.makedirs(OUT, exist_ok=True)
    with ThreadPoolExecutor(6) as ex:
        for name, files in ex.map(job, want): print(name, files, flush=True)
    print(f"ledger total ~${spent():.2f}")
