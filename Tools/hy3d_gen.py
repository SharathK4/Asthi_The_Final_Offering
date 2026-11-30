"""Hunyuan3D-2mv multi-view shape generation (local, free). Run with the `hy3d` conda env:
  C:/Users/Sharath/miniconda3/envs/hy3d/python.exe -I hy3d_gen.py <view_prefix> <out.glb> [seed] [octree]
Expects <view_prefix>_front.png, _right.png, _back.png (RGBA, keyed) from pilgrim_views.py.
The model's side key is 'left'; our sheets show the RIGHT side, so the right view is mirrored into a left view
(the pilgrim is left/right symmetric at this level of detail).
"""
import sys, time, torch
from PIL import Image, ImageOps
sys.path.insert(0, r"C:/Dev/tools/Hunyuan3D-2")
from hy3dgen.shapegen import Hunyuan3DDiTFlowMatchingPipeline, FloaterRemover, DegenerateFaceRemover, FaceReducer

pre, out = sys.argv[1], sys.argv[2]
seed = int(sys.argv[3]) if len(sys.argv) > 3 else 1234
octree = int(sys.argv[4]) if len(sys.argv) > 4 else 384

def load(name):
    im = Image.open(f"{pre}_{name}.png").convert("RGBA")
    # white backdrop under alpha, as in the official multiview examples
    bg = Image.new("RGBA", im.size, (255, 255, 255, 255)); bg.alpha_composite(im)
    rgba = bg.convert("RGB"); rgba.putalpha(im.getchannel("A"))
    return rgba

views = {"front": load("front"), "back": load("back"), "left": ImageOps.mirror(load("right"))}
t0 = time.time()
pipe = Hunyuan3DDiTFlowMatchingPipeline.from_pretrained("tencent/Hunyuan3D-2mv", subfolder="hunyuan3d-dit-v2-mv", variant="fp16")
print("loaded", round(time.time() - t0, 1), "s;", round(torch.cuda.memory_allocated() / 2**30, 2), "GB", flush=True)
mesh = pipe(image=views, num_inference_steps=50, octree_resolution=octree, num_chunks=8000,
            generator=torch.manual_seed(seed), output_type="trimesh")[0]
print("raw", len(mesh.faces), "faces;", round(time.time() - t0, 1), "s; peak", round(torch.cuda.max_memory_allocated() / 2**30, 2), "GB", flush=True)
mesh = FloaterRemover()(mesh)
mesh = DegenerateFaceRemover()(mesh)
mesh.export(out.replace(".glb", "_hi.glb"))
mesh = FaceReducer()(mesh, max_facenum=120000)
mesh.export(out)
print("saved", out, len(mesh.faces), "faces")
