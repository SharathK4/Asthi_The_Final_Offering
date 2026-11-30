"""Spruce billboard sheet matched to the spruces of image 18 (Higgsfield Qwen-Image-3 edit, ~$0.06). Keyed by tree_cards.py.
python -I tree_concept.py  ->  C:/Dev/work/trees_ai/sheet_spruce_0.png
"""
import sys
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

W = r"C:/Dev/work/trees_ai"
PROMPT = ("Photographic sprite sheet of trees for a game: six separate spruce trees exactly like the dense, dark, conical spruces standing in "
          "the misty meadow of image 1, arranged side by side in one row with wide empty space between them, each tree complete from the ground "
          "to its pointed tip, seen from the side at eye level: two tall mature spruces, two medium spruces, one young slender spruce and one "
          "slightly asymmetric old spruce with a few gaps in its branches. Dense drooping dark blue-green needles, layered branches, thin dark "
          "trunks visible only at the base. Muted desaturated colours, photoreal, sharp focus everywhere, no fog. "
          "Background: perfectly flat pure chroma-key green (#00FF00). Even soft frontal light, no shadows, no ground, no grass.")
NEG = ("ground, grass, soil, fog, mist, cast shadows, overlapping trees, touching trees, text, labels, watermark, frame, "
       "deciduous trees, leaves, bright green, yellow, snow, blur, painting, illustration, cartoon")

if __name__ == "__main__":
    ref = upload(f"{W}/ref_spruces.jpg")
    files, _ = run("alibaba/qwen-image-3/edit",
                   {"image_urls": [ref], "prompt": PROMPT, "resolution": "2k", "aspect_ratio": "16:9", "seed": 4101,
                    "negative_prompt": NEG, "prompt_extend": False, "enable_thinking": False},
                   0.06, "spruce billboard sheet", W, "sheet_spruce")
    print(files, f"ledger total ~${spent():.2f}")
