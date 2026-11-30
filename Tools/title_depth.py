"""Title art: make working copies + Depth Anything V2 depth map."""
import sys, numpy as np, torch
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
SRC = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/References/Title_Screen/image 19.png"
OUT = r"C:/Dev/work/title"
im = Image.open(SRC).convert("RGB")
print("src", im.size, flush=True)
for w in (8192, 4096, 2048):
    h = round(im.size[1] * w / im.size[0])
    im.resize((w, h), Image.LANCZOS).save(f"{OUT}/title_{w}.png")
    print("saved", w, h, flush=True)
from transformers import pipeline
pipe = pipeline("depth-estimation", model="depth-anything/Depth-Anything-V2-Large-hf", device=0, torch_dtype=torch.float16)
src = Image.open(f"{OUT}/title_2048.png")
# run at higher internal resolution for detail
pipe.image_processor.size = {"height": 868, "width": 1540}
pipe.image_processor.keep_aspect_ratio = True
res = pipe(src)
d = np.array(res["predicted_depth"].squeeze().float().cpu().numpy(), dtype=np.float32)
print("depth raw", d.shape, d.min(), d.max(), flush=True)
d = (d - d.min()) / (d.max() - d.min())
dimg = Image.fromarray((d * 65535).astype(np.uint16))
dimg = dimg.resize((2048, src.size[1]), Image.BICUBIC)
dimg.save(f"{OUT}/title_depth16.png")
Image.fromarray((np.array(dimg) / 257).astype(np.uint8)).save(f"{OUT}/title_depth_preview.png")
print("done", flush=True)
