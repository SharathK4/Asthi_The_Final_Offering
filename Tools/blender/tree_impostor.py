"""8-angle impostor atlases for scanned CC0 trees (Poly Haven) — the full trees are millions of triangles, far beyond Quest.
blender -b --factory-startup -P tree_impostor.py -- <out_dir> <asset_id> [<asset_id> ...]
Per tree: <id>_imp_albedo.png (RGBA), <id>_imp_normal.png (camera-space normal, A = coverage), <id>_imp.json (height, width, pivot)
Atlas = 4 x 2 cells (azimuth 0,45,...,315 deg), each 512 x 1024, in a 2048 x 2048 texture.
"""
import bpy, sys, os, json, glob, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUT, IDS = args[0], args[1:]
PH = r"C:/Dev/assets/polyhaven"
os.makedirs(OUT, exist_ok=True)
CW, CH = 512, 1024

def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "OPTIX"; prefs.get_devices()
    for d in prefs.devices: d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU"; sc.cycles.samples = 24; sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 64
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    sc.render.resolution_x, sc.render.resolution_y = CW, CH
    return sc

def set_mode(objs, normal):
    done = set()
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if m is None or m.name in done: continue
            done.add(m.name)
            nt = m.node_tree; N = nt.nodes; L = nt.links
            out = [n for n in N if n.type == "OUTPUT_MATERIAL"][0]
            bs = [n for n in N if n.type == "BSDF_PRINCIPLED"]
            if not bs: continue
            b = bs[0]
            for n in [n for n in N if n.name.startswith("TMP_")]: N.remove(n)
            em = N.new("ShaderNodeEmission"); em.name = "TMP_em"
            if normal:
                geo = N.new("ShaderNodeNewGeometry"); geo.name = "TMP_geo"
                vt = N.new("ShaderNodeVectorTransform"); vt.name = "TMP_vt"; vt.vector_type = "NORMAL"; vt.convert_from = "WORLD"; vt.convert_to = "CAMERA"
                L.new(geo.outputs["Normal"], vt.inputs[0])
                mp = N.new("ShaderNodeVectorMath"); mp.name = "TMP_mp"; mp.operation = "MULTIPLY_ADD"
                mp.inputs[1].default_value = (0.5, 0.5, -0.5); mp.inputs[2].default_value = (0.5, 0.5, 0.5)
                L.new(vt.outputs[0], mp.inputs[0]); L.new(mp.outputs[0], em.inputs["Color"])
            else:
                src = b.inputs["Base Color"].links[0].from_socket if b.inputs["Base Color"].links else None
                if src: L.new(src, em.inputs["Color"])
                else: em.inputs["Color"].default_value = b.inputs["Base Color"].default_value
            a = b.inputs["Alpha"].links[0].from_socket if b.inputs["Alpha"].links else None
            if a is None and b.inputs["Base Color"].links and b.inputs["Base Color"].links[0].from_node.type == "TEX_IMAGE":
                a = b.inputs["Base Color"].links[0].from_node.outputs["Alpha"]
            mix = N.new("ShaderNodeMixShader"); mix.name = "TMP_mix"
            tr = N.new("ShaderNodeBsdfTransparent"); tr.name = "TMP_tr"
            if a: L.new(a, mix.inputs[0])
            else: mix.inputs[0].default_value = 1.0
            L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2]); L.new(mix.outputs[0], out.inputs[0])

def save(arr, path, nc):
    im = bpy.data.images.new(os.path.basename(path), arr.shape[1], arr.shape[0], alpha=True)
    if nc: im.colorspace_settings.name = "Non-Color"
    im.pixels = arr.ravel().tolist(); im.filepath_raw = path; im.file_format = "PNG"; im.save()

for aid in IDS:
    sc = setup()
    g = glob.glob(f"{PH}/{aid}/*.gltf")
    if not g: print("missing", aid); continue
    bpy.ops.import_scene.gltf(filepath=g[0])
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    # keep only LOD0 if LODs exist
    if any("LOD" in o.name for o in objs):
        for o in objs:
            if "LOD" in o.name and "LOD0" not in o.name: o.hide_render = True
    vis = [o for o in objs if not o.hide_render]
    bb = [o.matrix_world @ Vector(c) for o in vis for c in o.bound_box]
    lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    pivot = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    rad = max(hi.x - lo.x, hi.y - lo.y) / 2; h = hi.z - lo.z
    scale = max(rad * 2 * 2.0, h) * 1.03             # cell is 1:2 -> ortho scale = cell height in metres
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = scale; cam.data.clip_end = 200
    atlasC = np.zeros((2048, 2048, 4), np.float32); atlasN = np.zeros((2048, 2048, 4), np.float32)
    for k in range(8):
        az = math.radians(k * 45)
        d = Vector((math.sin(az), -math.cos(az), 0))          # k=0: camera at -Y looking +Y (tree front)
        cam.location = pivot + Vector((0, 0, scale / 2)) + d * (rad + 20)
        cam.rotation_euler = (-d).to_track_quat("-Z", "Z").to_euler()
        for normal, arr in ((False, atlasC), (True, atlasN)):
            set_mode(vis, normal)
            sc.render.filepath = f"{OUT}/_{aid}_{k}_{'n' if normal else 'c'}.png"
            bpy.ops.render.render(write_still=True)
            im = bpy.data.images.load(sc.render.filepath)
            px = np.array(im.pixels[:]).reshape(CH, CW, 4)
            cx, cy = (k % 4) * CW, (k // 4) * CH
            arr[cy:cy + CH, cx:cx + CW] = px
            os.remove(sc.render.filepath)
        print(aid, "angle", k, flush=True)
    atlasN[..., 3] = atlasC[..., 3]
    save(atlasC, f"{OUT}/{aid}_imp_albedo.png", False)
    save(atlasN, f"{OUT}/{aid}_imp_normal.png", True)
    json.dump({"height": h, "cell_world_h": scale, "cell_world_w": scale / 2, "radius": rad, "angles": 8, "grid": [4, 2]},
              open(f"{OUT}/{aid}_imp.json", "w"), indent=1)
    print("IMPOSTOR_DONE", aid, "h=%.2f" % h, flush=True)
