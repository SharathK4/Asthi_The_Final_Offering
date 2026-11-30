"""Download CC0 assets from Poly Haven (textures as 2k PBR maps, models as glTF 2k) into C:/Dev/assets/polyhaven/<id>/.
python -I polyhaven_fetch.py            (uses the ASSETS lists below; already-downloaded files are skipped)
"""
import os, sys, json, requests, time

OUT = r"C:/Dev/assets/polyhaven"
UA = {"User-Agent": "asset-pipeline/1.0"}
TEXTURES = ["caban", "wool_boucle", "knitted_fleece", "rough_linen", "hessian_230", "brown_leather", "rough_wood", "pine_bark",
            "rusty_metal_02", "rust_coarse_01", "weathered_planks", "old_planks_02"]
MODELS = ["grass_medium_01", "grass_medium_02", "grass_bermuda_01", "fir_tree_01", "fir_sapling", "fir_sapling_medium", "pine_tree_01",
          "dead_tree_trunk", "rock_moss_set_01", "rock_moss_set_02", "boulder_01", "celandine_01", "dandelion_01", "fern_02", "shrub_02",
          "moss_01", "dry_branches_medium_01", "nettle_plant"]
MAPS = {"Diffuse": "diff", "nor_gl": "nor_gl", "Rough": "rough", "AO": "ao", "Displacement": "disp", "arm": "arm"}

def get(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0: return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for attempt in range(4):
        try:
            r = requests.get(url, headers=UA, timeout=300); r.raise_for_status()
            open(path, "wb").write(r.content); return
        except Exception as e:
            print("  retry", attempt, url, repr(e)[:80]); time.sleep(3)
    raise RuntimeError(url)

def files(aid):
    return requests.get(f"https://api.polyhaven.com/files/{aid}", headers=UA, timeout=60).json()

def texture(aid, res="2k"):
    f = files(aid)
    for key, short in MAPS.items():
        if key not in f: continue
        r = f[key].get(res) or f[key].get("1k")
        fmt = "png" if short in ("nor_gl", "disp") and "png" in r else ("jpg" if "jpg" in r else list(r)[0])
        get(r[fmt]["url"], f"{OUT}/{aid}/{aid}_{short}_{res}.{fmt}")
    print("texture", aid, "ok", flush=True)

def model(aid, res="2k"):
    f = files(aid)
    g = f["gltf"].get(res) or f["gltf"].get("1k")
    g = g["gltf"]
    get(g["url"], f"{OUT}/{aid}/{os.path.basename(g['url'])}")
    for rel, inc in g.get("include", {}).items():
        get(inc["url"], f"{OUT}/{aid}/{rel}")
    print("model", aid, "ok", flush=True)

if __name__ == "__main__":
    for a in TEXTURES:
        try: texture(a)
        except Exception as e: print("FAILED texture", a, repr(e)[:120])
    for a in MODELS:
        try: model(a)
        except Exception as e: print("FAILED model", a, repr(e)[:120])
    print("POLYHAVEN_DONE")
