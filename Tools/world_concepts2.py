"""v0.5 world textures & cards (Higgsfield Qwen-Image-3 edit, ~$0.06 each), guided by the references themselves.
python -I world_concepts2.py [hedge_top] [hedge_side] [shrubs] [sand]  ->  C:/Dev/work/v5/<name>_0.png
"""
import sys, os
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

OUT = r"C:/Dev/work/v5"
REF = r"C:/Dev/work/refs"
NEG_TEX = ("perspective, horizon, sky, path, corridor, maze layout, walls, edges, border, frame, vignette, people, text, watermark, logo, "
           "red light, glow, lens flare, blur, depth of field, cartoon, painting, illustration, low detail, repeating pattern seams")
JOBS = {
    "hedge_top": dict(ref="maze_2k.png", seed=7101, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat top-down orthographic photograph looking straight down onto the clipped top "
        "of a dense hedge exactly like the frosted maze hedges of image 1. A thick, uniform carpet of countless fine short grass blades, "
        "tiny heather sprigs and moss, every tip coated in white hoarfrost and rime: pale silver-white frost over very dark grey-green "
        "foliage, small black pores and gaps between the frosted tufts, a few longer dry grass stems lying flat. Uniform density from edge "
        "to edge, no hedge edges, no paths, flat even overcast light, no shadows, photoreal macro detail, sharp everywhere."), neg=NEG_TEX),
    "hedge_side": dict(ref="maze_2k.png", seed=7102, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat, straight-on photograph of the vertical side of a dense clipped hedge exactly "
        "like the frosted maze hedges of image 1. Countless tiny dark leaves, short grass blades and fine twigs, every outer tip rimed with "
        "white hoarfrost, deep black gaps between clusters, the frost lighter and thicker than the foliage underneath, uniform density across "
        "the whole frame. No top edge, no ground, no sky, flat even light, no shadows, photoreal macro detail, sharp everywhere."), neg=NEG_TEX),
    "shrubs": dict(ref="shrine_2k.png", seed=7103, ar="16:9", prompt=(
        "Photographic sprite sheet for a game: eight separate wild bushes exactly like the low shrubs, heather mounds and dark leafy bushes "
        "covering the grassy hill and the shrine of image 1, arranged in two rows of four with wide empty space between them, each bush "
        "complete with its whole rounded silhouette from the ground up, seen from the side at eye level: three low rounded heather mounds "
        "with pale silver-green frosted tips, two dense dark leafy bushes like the one in the lower left of image 1, one sprawling juniper "
        "shrub, two tall clumps of wild grass with feathery seed heads. Very dark green-grey foliage, pale silvery highlights on the tips, "
        "photoreal, sharp focus everywhere. Background: perfectly flat pure magenta (#FF00FF). Even soft frontal light, no shadows, no ground."),
        neg="ground, soil, grass carpet, sky, fog, cast shadows, overlapping bushes, touching bushes, pots, text, labels, watermark, frame, flowers, "
            "bright green, yellow, autumn colours, red, magenta foliage, blur, painting, illustration, cartoon"),
    "sand": dict(ref="door_2k.png", seed=7104, ar="1:1", prompt=(
        "A seamless tileable square texture: a perfectly flat top-down orthographic photograph of fine dry desert sand exactly like the ground "
        "lit by the glowing doorway in image 1: dense fine grains with tiny pits, faint wind ripples, a few small pebbles, warm pale ochre-grey. "
        "Uniform across the whole frame, flat even light, no shadows, no footprints, photoreal macro detail, sharp everywhere."), neg=NEG_TEX),
}

def job(name):
    j = JOBS[name]
    url = upload(f"{REF}/{j['ref']}")
    files, _ = run("alibaba/qwen-image-3/edit",
                   {"image_urls": [url], "prompt": j["prompt"], "resolution": "2k", "aspect_ratio": j["ar"], "seed": j["seed"],
                    "negative_prompt": j["neg"], "prompt_extend": False, "enable_thinking": False},
                   0.06, f"v5 {name}", OUT, name)
    return name, files

if __name__ == "__main__":
    want = sys.argv[1:] or list(JOBS)
    os.makedirs(OUT, exist_ok=True)
    with ThreadPoolExecutor(4) as ex:
        for name, files in ex.map(job, want): print(name, files, flush=True)
    print(f"ledger total ~${spent():.2f}")
