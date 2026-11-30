"""Opening scene — step 1: outpaint canvas around the reference (angular 174 x 98 deg, 16:9) and extend it with Qwen-Image-3 Edit.
python opening_plate.py canvas   -> builds canvas_prefill.png (free)
python opening_plate.py extend   -> one paid edit call (~$0.05)
"""
import sys, os, numpy as np, cv2
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
Image.MAX_IMAGE_PIXELS = None
W = r"C:/Dev/work/opening"
CW, CH = 2560, 1440
AZ, EL = 174.0, 98.0                # canvas angular size
REF_H_DEG, REF_CEL = 58.0, -2.0      # reference vertical fov and centre elevation
ref = Image.open(f"{W}/ref_1760.png").convert("RGB")
rw, rh = ref.size
ref_w_deg = REF_H_DEG * rw / rh
ppd = CW / AZ
bw, bh = int(round(ref_w_deg * ppd)), int(round(REF_H_DEG * ppd))
bx = int(round(CW / 2 - bw / 2)); by = int(round((EL / 2 - REF_CEL) * ppd - bh / 2))

def canvas():
    c = np.zeros((CH, CW, 3), np.float32)
    small = np.asarray(ref.resize((bw, bh), Image.LANCZOS)).astype(np.float32) / 255
    c[by:by + bh, bx:bx + bw] = small
    mask = np.ones((CH, CW), np.uint8) * 255; mask[by:by + bh, bx:bx + bw] = 0
    # cheap structural pre-fill so the editor sees the composition continue: inpaint at 1/8 res, upsample, blur, grain
    s = 8
    cs = cv2.resize(c, (CW // s, CH // s), interpolation=cv2.INTER_AREA); ms = cv2.resize(mask, (CW // s, CH // s), interpolation=cv2.INTER_NEAREST)
    fill = cv2.inpaint((cs * 255).astype(np.uint8), ms, 25, cv2.INPAINT_TELEA).astype(np.float32) / 255
    fill = cv2.GaussianBlur(cv2.resize(fill, (CW, CH), interpolation=cv2.INTER_CUBIC), (0, 0), 18)
    fill += np.random.default_rng(1).normal(0, 0.025, fill.shape).astype(np.float32)
    soft = cv2.GaussianBlur((mask > 0).astype(np.float32), (0, 0), 6)[..., None]
    out = c * (1 - soft) + fill * soft
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(f"{W}/canvas_prefill.png")
    print("canvas", (CW, CH), "ref box", (bx, by, bw, bh), "ppd", round(ppd, 2))

PROMPT = ("Seamlessly extend this night photograph outward to fill the entire frame as one continuous wide landscape. "
          "Continue the dense grey fog, the rolling misty meadow of tall frost-silvered wild grass, a few dark spruce trees "
          "fading into the fog at different distances, and the old weathered wooden fence on the right. Above: a heavy foggy night sky. "
          "Below and in the foreground: dark tall grass close to the camera. The red light from the centre spreads over the grass and "
          "falls off naturally into darkness toward the sides. Same camera, same lens, same photographic film grain, same muted grey colour "
          "grade, same lighting. Keep the centre exactly unchanged: the kneeling cloaked figure, the tall staff with its crossbar, the glowing "
          "red light. Do not add any new people, animals, buildings, objects, text or light sources.")

def extend():
    from hf import run, upload, spent
    url = upload(f"{W}/canvas_prefill.png")
    files, res = run("alibaba/qwen-image-3/edit",
                     {"image_urls": [url], "prompt": PROMPT, "resolution": "2k", "aspect_ratio": "16:9", "seed": 1808,
                      "negative_prompt": "people, animals, houses, text, watermark, sun, bright sky, colorful, cartoon, painting, blur, frame, border",
                      "prompt_extend": False, "enable_thinking": False},
                     0.06, "opening plate outpaint", W, "extend")
    print(files, "ledger total est $", round(spent(), 2))

if __name__ == "__main__":
    {"canvas": canvas, "extend": extend}[sys.argv[1]]()
