"""Shrine pillar sheet (for Hunyuan3D) and the frosted hedge texture for the maze (Higgsfield Qwen-Image-3 edit, ~$0.06 each).
python -I shrine_maze_concepts.py [pillar] [hedge]
"""
import sys
sys.path.insert(0, r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Tools")
from hf import run, upload, spent

JOBS = {
    "pillar": dict(out=r"C:/Dev/work/shrine", ref=r"C:/Dev/work/shrine/ref_pillars.jpg", ar="16:9", seed=5101, prompt=(
        "Asset turnaround sheet for a 3D game: the same single ancient stone pillar from image 1, shown three times side by side at identical scale "
        "on a plain flat mid-grey background: FRONT view, RIGHT SIDE view, BACK view. Orthographic, the whole pillar from its base to its top with empty "
        "space around. A square shaft of pale weathered grey limestone about four metres tall, a carved stepped capital and a stepped base, chipped and "
        "crumbling corners, deep cracks, patches of dark moss and lichen low down, faint worn carvings. Soft even studio light, no cast shadows, "
        "photoreal stone detail, AAA game asset concept."),
        neg="arch, lintel, wall, people, plants, grass, ground, sky, dramatic lighting, shadows on background, text, labels, watermark, cartoon"),
    "hedge": dict(out=r"C:/Dev/work/maze", ref=r"C:/Dev/work/maze/ref_hedges.jpg", ar="1:1", seed=5102, prompt=(
        "A seamless tileable texture: a perfectly flat, straight-on photograph of the side of a dense, tightly clipped hedge exactly like the frosted "
        "maze hedges of image 1. Countless tiny dark grey-green boxwood leaves and fine twigs covered in white hoarfrost, deep dark gaps between leaf "
        "clusters, uniform density across the whole frame, no edges, no top, no ground, no sky. Even soft frontal light, no shadows, no perspective, "
        "photoreal macro detail, sharp everywhere."),
        neg="perspective, horizon, sky, ground, path, red light, glow, people, flowers, text, watermark, frame, vignette, blur, cartoon"),
}

if __name__ == "__main__":
    for name in (sys.argv[1:] or list(JOBS)):
        j = JOBS[name]
        files, _ = run("alibaba/qwen-image-3/edit",
                       {"image_urls": [upload(j["ref"])], "prompt": j["prompt"], "resolution": "2k", "aspect_ratio": j["ar"], "seed": j["seed"],
                        "negative_prompt": j["neg"], "prompt_extend": False, "enable_thinking": False},
                       0.06, f"{name} concept", j["out"], f"sheet_{name}")
        print(name, files)
    print(f"ledger total ~${spent():.2f}")
