"""Grass/heath card sheets matched to the meadow of References/Game_Starting_Scene/image 18.png (Higgsfield Qwen-Image-3 edit, ~$0.06 each).
Each sheet: separate plants on a flat chroma-green background -> keyed into alpha cards by grass_cards.py.
python -I grass_concept.py [heath] [tall]   ->  C:/Dev/work/grass_ai/sheet_<name>_0.png
"""
import sys
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

W = r"C:/Dev/work/grass_ai"
NEG = ("ground, soil, dirt, rocks, cast shadows, overlapping plants, touching plants, text, labels, numbers, watermark, frame, border, "
       "fresh green grass, lush green leaves, blur, depth of field, bokeh, painting, illustration, cartoon, red light, glow")
SHEETS = {
    "heath": dict(seed=3101, prompt=(
        "Photographic sprite sheet of meadow plants for a game, matching exactly the dry, frosted night meadow vegetation of image 1 and image 2. "
        "Twelve separate plants arranged in a 4 by 3 grid with wide empty space around each one, every plant complete from its base to its tips, "
        "seen from the side at eye level: "
        "six dense low bushy heath tufts of dry wiry grass and heather-like twigs covered in countless tiny frosted white specks and seed heads, "
        "each about as wide as it is tall; "
        "three fluffy pale silver-grey dry grass tufts with soft feathery tips; "
        "three medium dry grass clumps with thin straight grey-brown blades and pale frosted tips. "
        "Muted desaturated colours: charcoal, grey-brown, ash and frost white. Photoreal macro detail, sharp focus everywhere. "
        "Background: perfectly flat pure chroma-key green (#00FF00). Even soft frontal studio light, no shadows, no ground.")),
    "tall": dict(seed=3102, prompt=(
        "Photographic sprite sheet of meadow plants for a game, matching exactly the dry, frosted night meadow of image 1 and image 2. "
        "Twelve separate tall plants arranged in a 6 by 2 grid with wide empty space around each one, every plant complete from its base to its tips, "
        "seen from the side at eye level: "
        "five tall wispy dry grass stems in sparse clumps, long thin blades bending gently, pale frosted tips and fine feathery seed plumes; "
        "three tall dry oat-like grass stalks with drooping spikelets; "
        "four tall thin wildflower stalks with small clusters of yellow-orange ragwort or tansy flowers at the top, exactly like the small flowers "
        "growing beside the kneeling figure in image 2, with dry grey-brown stems and a few narrow dry leaves. "
        "Muted desaturated colours except the small yellow-orange flower heads. Photoreal macro detail, sharp focus everywhere. "
        "Background: perfectly flat pure chroma-key green (#00FF00). Even soft frontal studio light, no shadows, no ground.")),
}

if __name__ == "__main__":
    want = sys.argv[1:] or list(SHEETS)
    refs = [upload(f"{W}/ref_frost.jpg"), upload(f"{W}/ref_redlit.jpg")]
    for name in want:
        s = SHEETS[name]
        files, _ = run("alibaba/qwen-image-3/edit",
                       {"image_urls": refs, "prompt": s["prompt"], "resolution": "2k", "aspect_ratio": "16:9", "seed": s["seed"],
                        "negative_prompt": NEG, "prompt_extend": False, "enable_thinking": False},
                       0.06, f"grass card sheet: {name}", W, f"sheet_{name}")
        print(name, files)
    print(f"ledger total ~${spent():.2f}")
