"""Quick look-dev render of baked game assets (Cycles, dark studio + warm key + red rim), for internal checking.
blender -b --factory-startup -P asset_preview.py -- <out.png> "<glb>|<texprefix>" ["<glb>|<texprefix>" ...]
texprefix -> <prefix>_albedo.png, _normal.png, _rough.png, _metal.png, _ao.png  (missing maps are skipped)
"""
import bpy, sys, os, math
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out, items = args[0], args[1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "OPTIX"; prefs.get_devices()
for d in prefs.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 96; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
w = bpy.data.worlds.new("w"); sc.world = w
try: w.use_nodes = True
except Exception: pass
w.node_tree.nodes["Background"].inputs[0].default_value = (0.035, 0.036, 0.04, 1)

def mat_from(prefix):
    m = bpy.data.materials.new(os.path.basename(prefix))
    try: m.use_nodes = True
    except Exception: pass
    N = m.node_tree.nodes; L = m.node_tree.links; b = N["Principled BSDF"]
    def img(k, nc):
        p = f"{prefix}_{k}.png"
        if not os.path.exists(p): return None
        n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(p)
        if nc: n.image.colorspace_settings.name = "Non-Color"
        return n
    a = img("albedo", False); r = img("rough", True); mt = img("metal", True); nm = img("normal", True)
    if a: L.new(a.outputs[0], b.inputs["Base Color"])
    if a: L.new(a.outputs["Alpha"], b.inputs["Alpha"])
    if r: L.new(r.outputs[0], b.inputs["Roughness"])
    if mt: L.new(mt.outputs[0], b.inputs["Metallic"])
    if nm:
        nn = N.new("ShaderNodeNormalMap"); L.new(nm.outputs[0], nn.inputs["Color"]); L.new(nn.outputs[0], b.inputs["Normal"])
    return m

objs = []
x = 0.0
for it in items:
    glb, prefix = it.split("|", 1) if "|" in it else (it, "")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb)
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in new:
        if prefix: o.data.materials.clear(); o.data.materials.append(mat_from(prefix))
        o.location.x += x
    if new:
        bb = [o.matrix_world @ Vector(c) for o in new for c in o.bound_box]
        x = max(v.x for v in bb) + 0.25
    objs += new

bb = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
ctr = (lo + hi) / 2; size = max(hi - lo)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 70
d = size * 3.7
cam.location = ctr + Vector((d * 0.35, -d, size * 0.15))
cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
def light(name, kind, loc, energy, color, size_=1.0):
    l = bpy.data.objects.new(name, bpy.data.lights.new(name, kind)); sc.collection.objects.link(l)
    l.location = loc; l.data.energy = energy; l.data.color = color
    if kind == "AREA": l.data.size = size_
    l.rotation_euler = (ctr - l.location).to_track_quat("-Z", "Y").to_euler()
light("key", "AREA", ctr + Vector((-size, -size * 1.2, size)), 60 * size * size, (1.0, 0.92, 0.85), size)
light("rim", "AREA", ctr + Vector((size * 1.3, size * 1.1, size * 0.4)), 90 * size * size, (1.0, 0.25, 0.12), size * 0.6)
light("fill", "AREA", ctr + Vector((size * 1.2, -size * 1.4, -size * 0.2)), 8 * size * size, (0.7, 0.75, 0.9), size * 2)
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("rendered", out)
