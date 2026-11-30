"""Opening scene — living plate: image-to-video of the final plate, first frame == last frame for a seamless loop.
python opening_video.py test   -> kling 3.0 std, 5 s   (~$0.36)
python opening_video.py final  -> kling 3.0 4K, 10 s   (~$3.15)
"""
import sys, os
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from hf import run, upload, spent
Image.MAX_IMAGE_PIXELS = None
W = r"C:/Dev/work/opening"
PROMPT = ("Locked-off static camera on a tripod, absolutely no camera movement, no zoom, no pan. A silent foggy night meadow exactly as in the image. "
          "Only subtle natural motion: the tall frosted grass sways gently in a cold breeze, thin veils of fog drift slowly from left to right across the "
          "meadow and between the dark spruce trees, the red light beside the kneeling figure flickers softly and breathes like a living flame. "
          "The kneeling cloaked figure, the staff and the fence stay perfectly still. Nobody appears, nothing new appears, nothing changes. "
          "Photorealistic, the same film grain and muted grey colour grade.")

def main(mode):
    src = f"{W}/plate_for_video.jpg"
    if not os.path.exists(src):
        Image.open(r"C:/Dev/ASTHI_Unity/Assets/ASTHI/Art/Opening/opening_plate.png").convert("RGB").resize((3840, 2160), Image.LANCZOS).save(src, quality=93)
    url = upload(src)
    if mode == "test":
        model, dur, est = "kling-video/v3.0/std/image-to-video", 5, 0.36
    else:
        model, dur, est = "kling-video/v3.0/4k/image-to-video", 10, 3.15
    files, res = run(model, {"image_url": url, "last_image_url": url, "prompt": PROMPT, "duration": dur, "cfg_scale": 0.6, "sound": "off"},
                     est, f"opening living plate ({mode})", W, f"living_{mode}")
    print(files, "ledger est total $", round(spent(), 2))

if __name__ == "__main__":
    main(sys.argv[1])
