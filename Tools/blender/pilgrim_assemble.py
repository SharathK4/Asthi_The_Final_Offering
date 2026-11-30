"""Assemble the playable pilgrim from the Mixamo rig + the cloak.
blender -b --factory-startup -P pilgrim_assemble.py -- <out_dir>
 - cape + hood grids (pilgrim_cloak.py) are wrapped radially onto the Hunyuan3D cloak generated from the concept sheet,
   so the silhouette and folds match the concept while the topology stays a clean cloth grid
 - fold detail baked from the generated cloak into tangent normal maps (cape, hood) + AO
 - hood skinned to Head / Neck / Spine2 / shoulders (data transfer from the body's Mixamo weights)
 - exports: Pilgrim_Full.fbx (armature + body + hood), pilgrim_cape_sim.fbx (static grid in bind space, vertex colour R = freedom)
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
MX = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Mixamo/2_put_downloads_here"
CL = r"C:/Dev/work/pilgrim/cloak"
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "OPTIX"; prefs.get_devices()
for d in prefs.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 16

def sel(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]

bpy.ops.import_scene.fbx(filepath=f"{MX}/Pilgrim_Rigged.fbx")
arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
body = [o for o in bpy.data.objects if o.type == "MESH"][0]
body.name = "PilgrimBody"; arm.name = "PilgrimRig"
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
if arm.animation_data: arm.animation_data_clear()

def imp(path):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path)
    o = [x for x in bpy.data.objects if x not in before and x.type == "MESH"][0]
    o.parent = None; sel(o); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o
cape = imp(f"{CL}/pilgrim_cape.glb"); cape.name = "PilgrimCape"
hood = imp(f"{CL}/pilgrim_hood.glb"); hood.name = "PilgrimHood"
gen = imp(r"C:/Dev/work/pilgrim/cloak_mv_hi.glb"); gen.name = "CloakGen"

# ---- normalise the generated cloak: upright, front -Y, hood top at 1.86 m, hem on the ground, centred on the torso
V = np.array([v.co[:] for v in gen.data.vertices]); ext = V.max(0) - V.min(0)
up = int(np.argmax(ext))
if up != 2:
    gen.rotation_euler = {0: (0, -math.pi / 2, 0), 1: (math.pi / 2, 0, 0)}[up]; sel(gen); bpy.ops.object.transform_apply(rotation=True)
V = np.array([v.co[:] for v in gen.data.vertices])
s = 1.86 / (V[:, 2].max() - V[:, 2].min())
gen.scale = (s, s, s); sel(gen); bpy.ops.object.transform_apply(scale=True)
V = np.array([v.co[:] for v in gen.data.vertices])
mid = V[(V[:, 2] > V[:, 2].min() + 0.9) & (V[:, 2] < V[:, 2].min() + 1.3)]
off = Vector((-float(np.median(mid[:, 0])), 0.01 - float(np.median(mid[:, 1])), -float(V[:, 2].min())))
for v in gen.data.vertices: v.co += off
gen.data.update()
bm = bmesh.new(); bm.from_mesh(gen.data); bvh = BVHTree.FromBMesh(bm)
BV = np.array([v.co[:] for v in body.data.vertices])
print("gen cloak normalised; bbox", np.array([v.co[:] for v in gen.data.vertices]).min(0).round(3), np.array([v.co[:] for v in gen.data.vertices]).max(0).round(3), flush=True)

def wrap(ob, centre_fn, min_r_fn, blend):
    moved = 0
    for v in ob.data.vertices:
        p = v.co.copy(); c = centre_fn(p)
        d = p - c
        if d.length < 1e-4: continue
        dn = d.normalized()
        hit, n, idx, dist = bvh.ray_cast(c, dn, 2.0)
        if hit is None: continue
        r = (hit - c).length + 0.006
        if r < min_r_fn(p): continue          # never inside the body
        target = c + dn * r
        v.co = p.lerp(target, blend(p)); moved += 1
    ob.data.update()
    return moved

def torso_min_r(p):
    # minimum radius at this height: body silhouette (torso + legs, arms ignored) + cloth thickness
    sl = BV[(np.abs(BV[:, 2] - p.z) < 0.03) & (np.abs(BV[:, 0]) < 0.24)]
    if len(sl) == 0: return 0.05
    return float(np.percentile(np.hypot(sl[:, 0], sl[:, 1] - 0.01), 98)) + 0.03
WRAP = False      # the radial wrap onto the generated cloak gave boxy panels; the simulated drape does better
mc = mh = 0
if WRAP: mc = wrap(cape, lambda p: Vector((0.0, 0.01, p.z)), torso_min_r, lambda p: 1.0 if p.z < 1.30 else max(0.0, (1.42 - p.z) / 0.12))
hc = Vector((0.0, 0.02, 1.63))
if WRAP: mh = wrap(hood, lambda p: hc if p.z > 1.40 else Vector((0.0, 0.01, p.z)), lambda p: 0.12 if p.z > 1.45 else torso_min_r(p), lambda p: 0.85)
print("wrapped cape", mc, "hood", mh, flush=True)
for ob, it in (((cape, 2), (hood, 1)) if WRAP else ()):
    sel(ob); m = ob.modifiers.new("smooth", "SMOOTH"); m.factor = 0.4; m.iterations = it
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.shade_smooth()

# ---- bake folds (normal) + AO from the generated cloak onto the cloth grids
def bake(ob, key, kind, nc, res=2048, **kw):
    mat = ob.data.materials[0] if ob.data.materials else bpy.data.materials.new(ob.name + "_m")
    if not ob.data.materials: ob.data.materials.append(mat)
    try: mat.use_nodes = True
    except Exception: pass
    nt = mat.node_tree
    im = bpy.data.images.new(f"{ob.name}_{key}", res, res, alpha=False)
    if nc: im.colorspace_settings.name = "Non-Color"
    t = nt.nodes.get("BAKE") or nt.nodes.new("ShaderNodeTexImage"); t.name = "BAKE"; t.image = im; nt.nodes.active = t
    sc.render.bake.use_selected_to_active = True; sc.render.bake.cage_extrusion = 0.03; sc.render.bake.max_ray_distance = 0.06; sc.render.bake.margin = 16
    sel(ob); gen.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type=kind, use_clear=True, **kw)
    im.filepath_raw = f"{OUT}/{ob.name.lower()}_{key}.png"; im.file_format = "PNG"; im.save()
    print("baked", ob.name, key, flush=True)
gen.data.materials.clear()
for ob in ((cape, hood) if WRAP else ()):
    # bakes need non-overlapping 0..1 UVs: keep the world-scaled UVs in a second layer for the tiling wool
    uvw = ob.data.uv_layers[0]; uvw.name = "UVWorld"
    sel(ob); ob.data.uv_layers.new(name="UVBake"); ob.data.uv_layers.active = ob.data.uv_layers["UVBake"]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004); bpy.ops.object.mode_set(mode="OBJECT")
    bake(ob, "normal", "NORMAL", True, normal_space="TANGENT")
    sc.cycles.samples = 64; bake(ob, "ao", "AO", True); sc.cycles.samples = 16
    ob.data.uv_layers.active = ob.data.uv_layers["UVWorld"]

# ---- hood skinning: Mixamo weights transferred from the body, limited to head / neck / upper spine / shoulders
KEEP = {"mixamorig:Head", "mixamorig:Neck", "mixamorig:Spine2", "mixamorig:Spine1", "mixamorig:LeftShoulder", "mixamorig:RightShoulder"}
for g in body.vertex_groups:
    if g.name in KEEP and g.name not in hood.vertex_groups: hood.vertex_groups.new(name=g.name)
sel(hood)
m = hood.modifiers.new("dt", "DATA_TRANSFER"); m.object = body; m.use_vert_data = True; m.data_types_verts = {"VGROUP_WEIGHTS"}
m.vert_mapping = "POLYINTERP_NEAREST"; m.layers_vgroup_select_src = "ALL"; m.layers_vgroup_select_dst = "NAME"
bpy.ops.object.modifier_apply(modifier=m.name)
for g in list(hood.vertex_groups):
    if g.name not in KEEP: hood.vertex_groups.remove(g)
# vertices that got no weight (hood crown far from the head mesh) -> Head
head_g = hood.vertex_groups["mixamorig:Head"]
for v in hood.data.vertices:
    tot = sum(g.weight for g in v.groups)
    if tot < 1e-3: head_g.add([v.index], 1.0, "REPLACE")
sel(hood); bpy.ops.object.vertex_group_normalize_all(lock_active=False)
mw = hood.matrix_world.copy(); hood.parent = arm; hood.matrix_world = mw
am = hood.modifiers.new("Armature", "ARMATURE"); am.object = arm

# ---- exports
sel(arm, body, hood)
bpy.ops.export_scene.fbx(filepath=f"{OUT}/Pilgrim_Full.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP", use_armature_deform_only=False)
sel(cape)
bpy.ops.export_scene.fbx(filepath=f"{OUT}/pilgrim_cape_sim.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", colors_type="LINEAR", bake_space_transform=True)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/pilgrim_assembled.blend")
print("ASSEMBLED", len(cape.data.vertices), "cape verts;", len(hood.data.vertices), "hood verts")
