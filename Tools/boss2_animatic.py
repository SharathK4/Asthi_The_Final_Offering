"""ASTHI — boss cinematic v2 animatic: each keyframe becomes a moving shot (eased push / pan / drift, a little shake on impacts) with drifting
sand (or mist, once the world is green) layered over it; real Seedance clips are used wherever they exist.
python -I boss2_animatic.py   -> C:/Dev/work/boss2/animatic/<shot>_0.mp4   (then: BOSS2_CLIPS=animatic python boss2_edit.py)
"""
import os, sys, subprocess, numpy as np, cv2, shutil
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from boss2_video import CLIPS

KEYS = r"C:/Dev/work/boss2/keys"; REAL = r"C:/Dev/work/boss2/clips"; OUT = r"C:/Dev/work/boss2/animatic"
os.makedirs(OUT, exist_ok=True)
W, H, FPS = 1920, 1080, 24
rng = np.random.default_rng(7)
# camera per shot: zoom start/end, pan (fraction of frame) x/y, shake on hit (s), particle kind
CAM = {
    "k01_entry_wide": (1.00, 1.10, 0.00, -0.01, None, "sand"), "k02_entry_close": (1.12, 1.02, 0.00, 0.01, None, "sand"),
    "k03_entry_stop": (1.04, 1.14, 0.00, -0.03, None, "sand"), "k06_fire_deflect": (1.02, 1.12, 0.00, 0.00, 0.3, "embers"),
    "k07_wing_dodge": (1.14, 1.03, 0.03, 0.00, 0.2, "sand"), "k08_head_standoff": (1.00, 1.12, 0.00, 0.01, None, "sand"),
    "k09_bow_draw": (1.06, 1.16, 0.01, 0.00, None, "sand"), "k10_eye_strike": (1.18, 1.05, 0.00, 0.00, 0.15, "embers"),
    "k11_peak": (1.02, 1.12, 0.00, -0.04, None, "sand"), "k12_leap": (1.15, 1.03, 0.00, 0.03, None, "sand"),
    "k13_strike": (1.03, 1.16, 0.00, 0.00, 0.4, "embers"), "k14_green_world": (1.12, 1.00, 0.00, 0.0, None, "mist"),
    "k15_river": (1.00, 1.09, 0.02, 0.0, None, "mist"), "k04_dragon_entry": (1.0, 1.1, 0, 0, 0.2, "sand"), "k05_dragon_roar": (1.0, 1.1, 0, 0, 0.2, "sand"),
}

def noise_tex(h, w, scale, octaves=4):
    t = np.zeros((h, w), np.float32); a = 1.0
    for o in range(octaves):
        s = scale * (2 ** o); g = rng.standard_normal((max(2, h // s), max(2, w // s))).astype(np.float32)
        t += cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC) * a; a *= 0.5
    t = (t - t.min()) / (t.max() - t.min() + 1e-6); return t

SAND = noise_tex(H, W * 2, 64)                          # broad drifting veils
STREAK = cv2.GaussianBlur(noise_tex(H, W * 2, 6, 2), (0, 0), sigmaX=24, sigmaY=1.2)   # wind-stretched grains

def shot(name):
    secs = CLIPS[name][0]
    real = f"{REAL}/{name}_0.mp4"
    if os.path.exists(real):
        # decode through OpenCV (the system ffmpeg mis-decodes Seedance's HEVC 10-bit) and re-encode as H.264
        cap = cv2.VideoCapture(real); fps = cap.get(cv2.CAP_PROP_FPS) or FPS
        proc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W}x{H}", "-r", str(fps), "-i", "-",
                                 "-c:v", "libx264", "-preset", "slow", "-crf", "13", "-pix_fmt", "yuv420p", f"{OUT}/{name}_0.mp4"], stdin=subprocess.PIPE)
        k = 0
        while True:
            ok, fr = cap.read()
            if not ok: break
            if fr.shape[1] != W: fr = cv2.resize(fr, (W, H), interpolation=cv2.INTER_LANCZOS4)
            proc.stdin.write(fr.tobytes()); k += 1
        proc.stdin.close(); proc.wait()
        return name, f"real clip {k} frames"
    z0, z1, px, py, hit, kind = CAM[name]
    img = cv2.imread(f"{KEYS}/{name}_0.png").astype(np.float32) / 255.0
    ih, iw = img.shape[:2]
    n = int(secs * FPS)
    proc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                             "-c:v", "libx264", "-preset", "slow", "-crf", "14", "-pix_fmt", "yuv420p", f"{OUT}/{name}_0.mp4"], stdin=subprocess.PIPE)
    for f in range(n):
        u = f / max(1, n - 1); e = u * u * (3 - 2 * u)
        z = z0 + (z1 - z0) * e
        cx = iw / 2 + px * iw * (e - 0.5); cy = ih / 2 + py * ih * (e - 0.5)
        if hit is not None:
            amp = 9.0 * np.exp(-max(0.0, (f / FPS) - hit) * 3.0) * (f / FPS > hit)
            cx += amp * np.sin(f * 2.1); cy += amp * np.cos(f * 2.7)
        s = z * max(W / iw, H / ih)
        M = np.array([[s, 0, W / 2 - s * cx], [0, s, H / 2 - s * cy]], np.float32)
        fr = cv2.warpAffine(img, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
        tt = f / FPS
        if kind in ("sand", "embers"):
            off = int((tt * 220) % W); off2 = int((tt * 900) % W)
            veil = SAND[:, off:off + W]; grain = STREAK[:, off2:off2 + W]
            haze = (np.clip(veil - 0.45, 0, 1) * 0.22 + np.clip(grain - 0.62, 0, 1) * 0.55)[..., None]
            fr = 1 - (1 - fr) * (1 - haze * np.array([0.42, 0.68, 0.95], np.float32))      # screen: warm sand
            if kind == "embers":
                glow = np.clip(grain - 0.8, 0, 1)[..., None] * np.array([0.1, 0.35, 1.0], np.float32) * 0.6
                fr = np.clip(fr + glow, 0, 1)
        else:
            off = int((tt * 40) % W); veil = SAND[:, off:off + W]
            fr = 1 - (1 - fr) * (1 - (np.clip(veil - 0.5, 0, 1) * 0.25)[..., None] * np.array([0.9, 0.92, 0.95], np.float32))
        proc.stdin.write((np.clip(fr, 0, 1) * 255).astype(np.uint8).tobytes())
    proc.stdin.close(); proc.wait()
    return name, f"{n} frames"

if __name__ == "__main__":
    for nm in (sys.argv[1:] or CLIPS): print(*shot(nm), flush=True)
    print("ANIMATIC_DONE")
