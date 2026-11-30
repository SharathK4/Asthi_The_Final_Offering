"""Bake scanned CC0 grass clumps (Poly Haven) into an alpha-card atlas for Quest grass.
blender -b --factory-startup -P grass_atlas.py -- <out_dir>
Output: grass_atlas_albedo.png (RGBA, luminance-neutral-ish scan colour, alpha = coverage), grass_atlas_normal.png (card-space normal),
        grass_atlas.json (cell rects + world size of each card). 4 x 2 cells of 512 x 1024 in a 2048 x 2048 texture.
Colour grading (dry, frosted, red-lit) happens in the Unity shader, so one atlas serves the meadow, the shrine and the maze.
"""
import bpy, sys, os, json, glob, math
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else r"C:/Dev/work/grass"
PH = r"C:/Dev/assets/polyhaven"
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "OPTIX"; prefs.get_devices()
for d in prefs.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 32; sc.cycles.use_denoising = False
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
CW, CH = 512, 512
GRID = 4

clumps = []
for aid in ("grass_medium_01", "grass_medium_02", "grass_bermuda_01"):
    g = glob.glob(f"{PH}/{aid}/*.gltf")
    if not g: continue
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=g[0])
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    new.sort(key=lambda o: -max(o.dimensions))
    clumps += [(aid, o) for o in new]
# pick 8 varied clumps: tallest of medium_02, medium_01, plus bermuda tufts
lod0 = [c for c in clumps if "LOD" not in c[1].name or "LOD0" in c[1].name]
pick = [c for c in lod0 if c[0] == "grass_medium_01"][:9] + [c for c in lod0 if c[0] == "grass_medium_02"][:4] + [c for c in lod0 if c[0] == "grass_bermuda_01"][:3]
print("picked", [p[1].name for p in pick], flush=True)
for _, o in clumps:
    o.hide_render = True
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"
sc.render.resolution_x, sc.render.resolution_y = CW, CH

def emission_override(normal=False):
    m = bpy.data.materials.new("ovr_n" if normal else "ovr_c")
    try: m.use_nodes = True
    except Exception: pass
    return m

def set_mode(o, normal):
    """Swap every material on o to emission (albedo or camera-space normal), keeping alpha from the original texture."""
    for slot in o.material_slots:
        m = slot.material
        nt = m.node_tree; N = nt.nodes; L = nt.links
        out = [n for n in N if n.type == "OUTPUT_MATERIAL"][0]
        b = [n for n in N if n.type == "BSDF_PRINCIPLED"][0]
        for n in [n for n in N if n.name.startswith("TMP_")]: N.remove(n)
        if normal is None:
            L.new(b.outputs[0], out.inputs[0]); continue
        em = N.new("ShaderNodeEmission"); em.name = "TMP_em"
        if normal:
            geo = N.new("ShaderNodeNewGeometry"); geo.name = "TMP_geo"
            vt = N.new("ShaderNodeVectorTransform"); vt.name = "TMP_vt"; vt.vector_type = "NORMAL"; vt.convert_from = "WORLD"; vt.convert_to = "CAMERA"
            L.new(geo.outputs["Normal"], vt.inputs[0])
            # flip Z toward camera, map -1..1 -> 0..1
            mp = N.new("ShaderNodeVectorMath"); mp.name = "TMP_mp"; mp.operation = "MULTIPLY_ADD"
            mp.inputs[1].default_value = (0.5, 0.5, -0.5); mp.inputs[2].default_value = (0.5, 0.5, 0.5)
            L.new(vt.outputs[0], mp.inputs[0]); L.new(mp.outputs[0], em.inputs["Color"])
        else:
            src = b.inputs["Base Color"].links[0].from_socket if b.inputs["Base Color"].links else None
            if src: L.new(src, em.inputs["Color"])
        mix = N.new("ShaderNodeMixShader"); mix.name = "TMP_mix"
        tr = N.new("ShaderNodeBsdfTransparent"); tr.name = "TMP_tr"
        a = b.inputs["Alpha"].links[0].from_socket if b.inputs["Alpha"].links else None
        if a is None:
            texs = [n for n in N if n.type == "TEX_IMAGE" and n.image and n.image.depth in (32, 64, 128)]
            if b.inputs["Base Color"].links and b.inputs["Base Color"].links[0].from_node.type == "TEX_IMAGE":
                a = b.inputs["Base Color"].links[0].from_node.outputs["Alpha"]
            elif texs: a = texs[0].outputs["Alpha"]
        if a: L.new(a, mix.inputs[0])
        else: mix.inputs[0].default_value = 1.0
        L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2]); L.new(mix.outputs[0], out.inputs[0])

meta = {"cells": [], "atlas": [2048, 2048], "cell": [CW, CH], "grid": GRID}
import numpy as np
atlasC = np.zeros((2048, 2048, 4), np.float32); atlasN = np.zeros((2048, 2048, 4), np.float32)
for i, (aid, o) in enumerate(pick[:GRID * GRID]):
    o.hide_render = False
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    w = max(hi.x - lo.x, hi.y - lo.y); h = hi.z - lo.z
    scale = max(w, h) * 1.04
    cam.data.ortho_scale = scale
    ctr = (lo + hi) / 2
    cam.location = (ctr.x, lo.y - 2.0, lo.z + scale / 2 - 0.01 * scale)
    cam.rotation_euler = (math.pi / 2, 0, 0)
    for mode, arr in ((False, atlasC), (True, atlasN)):
        set_mode(o, mode)
        sc.render.filepath = f"{OUT}/_cell{i}_{'n' if mode else 'c'}.png"
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(sc.render.filepath)
        px = np.array(im.pixels[:]).reshape(CH, CW, 4)      # bottom-up
        cx, cy = (i % GRID) * CW, (i // GRID) * CH
        arr[cy:cy + CH, cx:cx + CW] = px
    set_mode(o, None)
    o.hide_render = True
    meta["cells"].append({"src": aid, "obj": o.name, "rect": [(i % GRID) * CW / 2048, (i // GRID) * CH / 2048, CW / 2048, CH / 2048],
                          "world_w": scale, "world_h": scale, "height": h})
    print("cell", i, aid, o.name, "h=%.2f" % h, flush=True)

def save(arr, path, nc):
    im = bpy.data.images.new(os.path.basename(path), 2048, 2048, alpha=True, float_buffer=False)
    if nc: im.colorspace_settings.name = "Non-Color"
    im.pixels = arr.ravel().tolist(); im.filepath_raw = path; im.file_format = "PNG"; im.save()
save(atlasC, f"{OUT}/grass_atlas_albedo.png", False)
atlasN[..., 3] = atlasC[..., 3]
save(atlasN, f"{OUT}/grass_atlas_normal.png", True)
json.dump(meta, open(f"{OUT}/grass_atlas.json", "w"), indent=1)
print("GRASS_DONE")
