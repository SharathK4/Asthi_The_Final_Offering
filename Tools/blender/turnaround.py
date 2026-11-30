"""Flat-lit orthographic turnaround (front / right / back / left) of a textured GLB, for checking bakes.
blender -b --factory-startup -P turnaround.py -- <out.png> "<glb>|<texprefix>" [unlit 0/1]
"""
import bpy, sys, os, math
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
out, item = a[0], a[1]
unlit = len(a) > 2 and a[2] == "1"
glb, prefix = item.split("|", 1) if "|" in item else (item, "")
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "OPTIX"; p.get_devices()
for d in p.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 32
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w
try: w.use_nodes = True
except Exception: pass
w.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.35, 0.37, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
bpy.ops.import_scene.gltf(filepath=glb)
obs = [o for o in bpy.data.objects if o.type == "MESH"]
if prefix:
    m = bpy.data.materials.new("m")
    try: m.use_nodes = True
    except Exception: pass
    N = m.node_tree.nodes; L = m.node_tree.links; b = N["Principled BSDF"]
    t = N.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(prefix + "_albedo.png")
    if unlit:
        em = N.new("ShaderNodeEmission"); L.new(t.outputs[0], em.inputs[0])
        L.new(em.outputs[0], [n for n in N if n.type == "OUTPUT_MATERIAL"][0].inputs[0])
    else:
        L.new(t.outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = 0.95
        if os.path.exists(prefix + "_normal.png"):
            tn = N.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(prefix + "_normal.png"); tn.image.colorspace_settings.name = "Non-Color"
            nm = N.new("ShaderNodeNormalMap"); L.new(tn.outputs[0], nm.inputs["Color"]); L.new(nm.outputs[0], b.inputs["Normal"])
    for o in obs: o.data.materials.clear(); o.data.materials.append(m)
bb = [o.matrix_world @ Vector(c) for o in obs for c in o.bound_box]
lo = Vector([min(v[i] for v in bb) for i in range(3)]); hi = Vector([max(v[i] for v in bb) for i in range(3)])
c = (lo + hi) / 2; size = max(hi - lo)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.05
sc.render.resolution_x, sc.render.resolution_y = 700, 1000
import numpy as np
tiles = []
for i, d in enumerate([Vector((0, -1, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), Vector((1, 0, 0))]):
    cam.location = c + d * size * 3
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = f"{out}_{i}.png"; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(sc.render.filepath)
    tiles.append(np.array(im.pixels[:]).reshape(1000, 700, 4))
    os.remove(sc.render.filepath)
S = np.concatenate(tiles, axis=1)
img = bpy.data.images.new("sheet", S.shape[1], S.shape[0], alpha=True); img.pixels = S.ravel().tolist()
img.filepath_raw = out; img.file_format = "PNG"; img.save()
print("turnaround", out)
