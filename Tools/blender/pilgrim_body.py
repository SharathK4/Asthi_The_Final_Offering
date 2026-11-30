"""Pilgrim body: Hunyuan3D mesh -> game mesh for Mixamo.
blender -b --factory-startup -P pilgrim_body.py -- <hi.glb> <views_prefix> <out_dir> [flip_front 0/1] [target_quads]
 1. import the generated mesh, orient (faces -Y, A-pose arms along X), scale to 1.78 m, feet on z=0
 2. QuadriFlow remesh -> clean quad topology that deforms well when Mixamo skins it
 3. smart UVs; bake from the high-res mesh: tangent normal map + AO
 4. albedo: orthographic projection of the concept views (front / back / right, right mirrored for left), blended by surface normal
 5. export pilgrim_body.fbx (textures embedded, for Mixamo) + .glb + texture PNGs
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
HI, VIEWS, OUT = a[0], a[1], a[2]
FLIP = len(a) > 3 and a[3] == "1"
QUADS = int(a[4]) if len(a) > 4 else 16000
HEIGHT = float(a[5]) if len(a) > 5 else 1.78
NAME = a[6] if len(a) > 6 else "pilgrim_body"
OPEN = len(a) > 7 and a[7] == "open"      # garments: keep the hem open (no cap)
RES = 2048
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "OPTIX"; prefs.get_devices()
for d in prefs.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 16

def sel(ob):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob

# ------------------------------------------------------------------ 1. import + orient + scale
bpy.ops.import_scene.gltf(filepath=HI)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
sel(meshes[0])
for o in meshes: o.select_set(True)
if len(meshes) > 1: bpy.ops.object.join()
hi = bpy.context.active_object; hi.name = "pilgrim_hi"
for o in [o for o in bpy.data.objects if o.type != "MESH"]: bpy.data.objects.remove(o)
hi.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
V = np.array([v.co[:] for v in hi.data.vertices])
ext = V.max(0) - V.min(0)
# up axis = largest extent; A-pose arms make X wider than Y
up = int(np.argmax(ext))
if up != 2:
    rot = {0: (0, -math.pi / 2, 0), 1: (math.pi / 2, 0, 0)}[up]
    hi.rotation_euler = rot; bpy.ops.object.transform_apply(rotation=True)
V = np.array([v.co[:] for v in hi.data.vertices]); ext = V.max(0) - V.min(0)
if ext[1] > ext[0]:
    hi.rotation_euler = (0, 0, math.pi / 2); bpy.ops.object.transform_apply(rotation=True)
if FLIP:
    hi.rotation_euler = (0, 0, math.pi); bpy.ops.object.transform_apply(rotation=True)
V = np.array([v.co[:] for v in hi.data.vertices])
s = HEIGHT / (V[:, 2].max() - V[:, 2].min())
hi.scale = (s, s, s); bpy.ops.object.transform_apply(scale=True)
V = np.array([v.co[:] for v in hi.data.vertices])
zmin = V[:, 2].min(); H = V[:, 2].max() - zmin
torso = V[(V[:, 2] > zmin + 0.45 * H) & (V[:, 2] < zmin + 0.75 * H)]
c = np.array([np.median(torso[:, 0]), np.median(torso[:, 1]), zmin])
for v in hi.data.vertices: v.co = Vector(np.array(v.co[:]) - c)
hi.data.update()
bm = bmesh.new(); bm.from_mesh(hi.data)
# the concept's ground shadow became a ~1 cm slab fused under both feet: cut it off, cap the soles, drop to z=0
CUT = 0.0115 * HEIGHT / 1.78
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, CUT), plane_no=(0, 0, 1), clear_inner=True)
if not OPEN: bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
for v in bm.verts: v.co.z -= CUT
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
# drop tiny floating islands
islands, seen = [], set()
for v in bm.verts:
    if v.index in seen: continue
    stack, comp = [v], []
    while stack:
        x = stack.pop()
        if x.index in seen: continue
        seen.add(x.index); comp.append(x)
        stack.extend(e.other_vert(x) for e in x.link_edges if e.other_vert(x).index not in seen)
    islands.append(comp)
islands.sort(key=len, reverse=True)
for comp in islands[1:]:
    if len(comp) < 0.02 * len(islands[0]): bmesh.ops.delete(bm, geom=comp, context="VERTS")
bm.to_mesh(hi.data); bm.free()
V = np.array([v.co[:] for v in hi.data.vertices])
BB = (V.min(0), V.max(0))
print("hi", len(hi.data.polygons), "faces; bbox", BB[0].round(3), BB[1].round(3), flush=True)

# ------------------------------------------------------------------ 2. low: quadriflow
sel(hi); bpy.ops.object.duplicate(); low = bpy.context.active_object; low.name = NAME
ok = False
try:
    r = bpy.ops.object.quadriflow_remesh(mode="FACES", target_faces=QUADS, use_mesh_symmetry=True, use_preserve_sharp=False,
                                         use_preserve_boundary=False, smooth_normals=False, seed=3)
    ok = "FINISHED" in r and len(low.data.polygons) > QUADS * 0.5
except Exception as e:
    print("quadriflow failed", e)
if not ok:
    print("fallback: decimate", flush=True)
    m = low.modifiers.new("dec", "DECIMATE"); m.ratio = (QUADS * 2) / max(1, len(low.data.polygons))
    bpy.ops.object.modifier_apply(modifier=m.name)
# shrinkwrap back onto the hi surface so silhouettes match exactly
m = low.modifiers.new("sw", "SHRINKWRAP"); m.target = hi; m.wrap_method = "NEAREST_SURFACEPOINT"
bpy.ops.object.modifier_apply(modifier=m.name)
bpy.ops.object.shade_smooth()
print("low", len(low.data.polygons), "faces", len(low.data.vertices), "verts", flush=True)

# ------------------------------------------------------------------ 3. UVs
sel(low)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.003, scale_to_bounds=False)
bpy.ops.uv.pack_islands(margin=0.003, rotate=True)
bpy.ops.object.mode_set(mode="OBJECT")

# ------------------------------------------------------------------ 4. albedo: occlusion-aware projection of the concept views (numpy + BVH)
from mathutils.bvhtree import BVHTree
x0, y0, z0 = BB[0]; x1, y1, z1 = BB[1]
lo3 = np.array(BB[0]) - 0.01; hi3 = np.array(BB[1]) + 0.01

def emit_bake_low(build, key):
    m = bpy.data.materials.new("tmp_" + key)
    try: m.use_nodes = True
    except Exception: pass
    N = m.node_tree.nodes; L = m.node_tree.links
    for n in list(N):
        if n.type != "OUTPUT_MATERIAL": N.remove(n)
    out = [n for n in N if n.type == "OUTPUT_MATERIAL"][0]
    em = N.new("ShaderNodeEmission"); L.new(build(N, L), em.inputs["Color"]); L.new(em.outputs[0], out.inputs[0])
    img = bpy.data.images.new("tmp_" + key, RES, RES, alpha=False, float_buffer=True); img.colorspace_settings.name = "Non-Color"
    t = N.new("ShaderNodeTexImage"); t.image = img; N.active = t
    low.data.materials.clear(); low.data.materials.append(m)
    sc.render.bake.use_selected_to_active = False
    sel(low); bpy.ops.object.bake(type="EMIT", use_clear=True, margin=0)
    return np.array(img.pixels[:], dtype=np.float32).reshape(RES, RES, 4)[..., :3]

def b_pos(N, L):
    g = N.new("ShaderNodeNewGeometry")
    sub = N.new("ShaderNodeVectorMath"); sub.operation = "SUBTRACT"; sub.inputs[1].default_value = tuple(lo3)
    dv = N.new("ShaderNodeVectorMath"); dv.operation = "DIVIDE"; dv.inputs[1].default_value = tuple(hi3 - lo3)
    L.new(g.outputs["Position"], sub.inputs[0]); L.new(sub.outputs[0], dv.inputs[0]); return dv.outputs[0]

def b_nrm(N, L):
    g = N.new("ShaderNodeNewGeometry")
    ma = N.new("ShaderNodeVectorMath"); ma.operation = "MULTIPLY_ADD"; ma.inputs[1].default_value = (0.5, 0.5, 0.5); ma.inputs[2].default_value = (0.5, 0.5, 0.5)
    L.new(g.outputs["Normal"], ma.inputs[0]); return ma.outputs[0]

Pe = emit_bake_low(b_pos, "pos"); Ne = emit_bake_low(b_nrm, "nrm")
cov = np.linalg.norm(Ne, axis=2) > 0.2
P = lo3 + Pe * (hi3 - lo3); Nn = Ne * 2 - 1; Nn /= np.maximum(np.linalg.norm(Nn, axis=2, keepdims=True), 1e-6)
idx = np.nonzero(cov.ravel())[0]
Pc = P.reshape(-1, 3)[idx]; Nc = Nn.reshape(-1, 3)[idx]
print("texels", len(idx), flush=True)

bm2 = bmesh.new(); bm2.from_mesh(hi.data); bvh = BVHTree.FromBMesh(bm2)

def load_rgba(path):
    im = bpy.data.images.load(path); w, h = im.size
    return np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)   # bottom-up rows, values as stored (sRGB)

def alpha_bbox(a):
    al = a[..., 3] > 0.5; h, w = al.shape
    cols = np.where(al.any(0))[0]; rows = np.where(al.any(1))[0]
    return (cols[0] / w, (cols[-1] + 1) / w, rows[0] / h, (rows[-1] + 1) / h)

def sample(img, u, v):
    h, w = img.shape[:2]
    x = np.clip(u * w - 0.5, 0, w - 1.001); y = np.clip(v * h - 0.5, 0, h - 1.001)
    xi = x.astype(int); yi = y.astype(int); fx = (x - xi)[:, None]; fy = (y - yi)[:, None]
    c00 = img[yi, xi]; c10 = img[yi, xi + 1]; c01 = img[yi + 1, xi]; c11 = img[yi + 1, xi + 1]
    return (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy

DIL = VIEWS.rsplit("view_", 1)[0] + "view_" + VIEWS.rsplit("view_", 1)[1] + "_dil"
raw = {k: load_rgba(f"{VIEWS}_{k}.png") for k in ("front", "back", "right")}
dil = {k: load_rgba(f"{DIL}_{k}.png") for k in ("front", "back", "right")}
bbx = {k: alpha_bbox(raw[k]) for k in raw}
vz = lambda b: b[2] + (Pc[:, 2] - z0) / (z1 - z0) * (b[3] - b[2])
VIEWDEFS = [
    ("front", np.array([0, 1, 0.]), lambda b: b[0] + (Pc[:, 0] - x0) / (x1 - x0) * (b[1] - b[0])),
    ("back", np.array([0, -1, 0.]), lambda b: b[0] + (x1 - Pc[:, 0]) / (x1 - x0) * (b[1] - b[0])),
    ("right", np.array([1, 0, 0.]), lambda b: b[0] + (y1 - Pc[:, 1]) / (y1 - y0) * (b[1] - b[0])),
    ("right", np.array([-1, 0, 0.]), lambda b: b[0] + (y1 - Pc[:, 1]) / (y1 - y0) * (b[1] - b[0])),
]
acc = np.zeros((len(idx), 3), np.float32); wsum = np.zeros(len(idx), np.float32)
for name, d, hmap in VIEWDEFS:
    b = bbx[name]; u = hmap(b); v = vz(b)
    facing = np.maximum(Nc @ (-d), 0.0) ** 3
    al = sample(raw[name], u, v)[:, 3]
    col = sample(dil[name], u, v)[:, :3]
    vis = np.zeros(len(idx), bool)
    dv = Vector(d.tolist())
    cand = np.nonzero((facing > 1e-3) & (al > 0.05))[0]
    for i in cand:
        p = Pc[i]
        loc, _, _, _ = bvh.ray_cast(Vector((p[0] - d[0] * 2.0, p[1] - d[1] * 2.0, p[2] - d[2] * 2.0)), dv, 4.0)
        if loc is not None and (abs(loc[0] - p[0]) + abs(loc[1] - p[1]) + abs(loc[2] - p[2])) < 0.02:
            vis[i] = True
    w = facing * al * vis
    acc += col * w[:, None]; wsum += w
    print("view", name, d, "visible", int(vis.sum()), "of", len(cand), flush=True)
good = wsum > 0.3
fallback = np.median(acc[good] / wsum[good, None], axis=0) * 0.8
colc = np.where(wsum[:, None] > 1e-3, acc / np.maximum(wsum, 1e-6)[:, None], fallback)
conf = np.clip(wsum / 0.15, 0, 1)[:, None]
colc = colc * conf + fallback * (1 - conf)
A = np.zeros((RES * RES, 3), np.float32); A[idx] = colc; A = A.reshape(RES, RES, 3)
filled = cov.copy()
for _ in range(24):
    if filled.all(): break
    acc2 = np.zeros_like(A); cnt = np.zeros(filled.shape, np.float32)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
        sh = np.roll(np.roll(A, dy, 0), dx, 1); sf = np.roll(np.roll(filled, dy, 0), dx, 1)
        acc2 += sh * sf[..., None]; cnt += sf
    grow = (~filled) & (cnt > 0)
    A[grow] = acc2[grow] / cnt[grow][:, None]; filled |= grow
alb = bpy.data.images.new(f"{NAME}_albedo", RES, RES, alpha=False)
alb.pixels = np.dstack([A, np.ones((RES, RES), np.float32)]).ravel().tolist()
alb.filepath_raw = f"{OUT}/{NAME}_albedo.png"; alb.file_format = "PNG"; alb.save()
print("baked albedo (occlusion-aware)", flush=True)

# ------------------------------------------------------------------ 5. bake hi -> low (normal, AO)
lowmat = bpy.data.materials.new(NAME)
try: lowmat.use_nodes = True
except Exception: pass
low.data.materials.clear(); low.data.materials.append(lowmat)
bake_node = lowmat.node_tree.nodes.new("ShaderNodeTexImage"); bake_node.name = "BAKE"
lowmat.node_tree.nodes.active = bake_node
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.012
sc.render.bake.max_ray_distance = 0.03
sc.render.bake.margin = 16
hi.data.materials.clear()

def bake(kind, key, nc, **kw):
    im = bpy.data.images.new(f"{NAME}_{key}", RES, RES, alpha=False)
    if nc: im.colorspace_settings.name = "Non-Color"
    bake_node.image = im
    bpy.ops.object.select_all(action="DESELECT"); hi.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type=kind, use_clear=True, **kw)
    im.filepath_raw = f"{OUT}/{NAME}_{key}.png"; im.file_format = "PNG"; im.save()
    print("baked", key, flush=True)
    return im

nrm = bake("NORMAL", "normal", True, normal_space="TANGENT")
sc.cycles.samples = 64
ao = bake("AO", "ao", True)

# ------------------------------------------------------------------ 6. final material + export
N2 = lowmat.node_tree.nodes; L2 = lowmat.node_tree.links
b = N2.get("Principled BSDF") or N2.new("ShaderNodeBsdfPrincipled")
o2 = [n for n in N2 if n.type == "OUTPUT_MATERIAL"]
if o2: L2.new(b.outputs[0], o2[0].inputs[0])
ta = N2.new("ShaderNodeTexImage"); ta.image = alb; L2.new(ta.outputs[0], b.inputs["Base Color"])
tn = N2.new("ShaderNodeTexImage"); tn.image = nrm; nm = N2.new("ShaderNodeNormalMap"); L2.new(tn.outputs[0], nm.inputs["Color"]); L2.new(nm.outputs[0], b.inputs["Normal"])
b.inputs["Roughness"].default_value = 0.92
N2.remove(bake_node)
bpy.data.objects.remove(hi)
sel(low)
bpy.ops.export_scene.fbx(filepath=f"{OUT}/{NAME}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", add_leaf_bones=False,
                         path_mode="COPY", embed_textures=True)
bpy.ops.export_scene.gltf(filepath=f"{OUT}/{NAME}.glb", use_selection=True, export_format="GLB")
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{NAME}.blend")
print("BODY_DONE", len(low.data.polygons), "faces")
