"""Rig the Hunyuan3D robe (generated from the cloak concept sheet) onto the Mixamo skeleton.
blender -b --factory-startup -P pilgrim_robe_rig.py -- <out_dir> [check_png]
 1. Mixamo rig (A-pose) + robe (arms hanging, hands at the sleeve openings)
 2. pose the arms down with IK so the hands sit inside the robe's hands
 3. weights: nearest-surface transfer from the posed body, skirt -> hips, hood -> head/neck, Laplacian-smoothed, 4 influences
 4. inverse linear-blend skinning: robe vertices moved into the rig's rest (A-pose) space, so the posed robe == the sculpt
 5. vertex colour R = cloth freedom (0 shoulders/hood/sleeves .. 1 hem); the body is cut to shins + feet (seen under the hem)
 6. export Pilgrim_Robe.fbx (armature + robe + feet)
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index("--") + 1:]
OUT = a[0]; CHECK = a[1] if len(a) > 1 else ""
os.makedirs(OUT, exist_ok=True)
MX = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR/Mixamo/2_put_downloads_here"
ROBE = r"C:/Dev/work/pilgrim/robe/pilgrimrobe.glb"
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

def sel(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]

bpy.ops.import_scene.fbx(filepath=f"{MX}/Pilgrim_Rigged.fbx")
arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
body = [o for o in bpy.data.objects if o.type == "MESH"][0]
arm.name = "PilgrimRig"; body.name = "PilgrimFeet"
for ac in list(bpy.data.actions): bpy.data.actions.remove(ac)
if arm.animation_data: arm.animation_data_clear()
PB = arm.pose.bones
def bone(n): return PB.get("mixamorig:" + n) or PB.get(n)
def head_w(n): return arm.matrix_world @ bone(n).head
toe, foot = head_w("LeftToeBase"), head_w("LeftFoot")
facing_neg_y = toe.y < foot.y
print("body faces", "-Y" if facing_neg_y else "+Y", flush=True)

before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=ROBE)
robe = [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]
for o in [o for o in bpy.data.objects if o not in before and o.type != "MESH"]: bpy.data.objects.remove(o)
robe.parent = None; robe.name = "PilgrimRobe"
sel(robe); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# glTF import splits vertices at UV seams: weld them (UVs live on face corners, seams survive) so weights and skinning are continuous
bmw = bmesh.new(); bmw.from_mesh(robe.data); bmesh.ops.remove_doubles(bmw, verts=bmw.verts, dist=0.0002); bmw.to_mesh(robe.data); bmw.free()
print("robe welded to", len(robe.data.vertices), "verts", flush=True)
if not facing_neg_y:
    robe.rotation_euler = (0, 0, math.pi); bpy.ops.object.transform_apply(rotation=True)

# ---- align: torso centre, hem on the soles
dg = bpy.context.evaluated_depsgraph_get()
def eval_verts(ob):
    e = ob.evaluated_get(dg); m = e.to_mesh()
    V = np.array([ob.matrix_world @ v.co for v in m.vertices]); e.to_mesh_clear(); return V
BVr = eval_verts(body)
zmin_b = BVr[:, 2].min(); Hb = BVr[:, 2].max() - zmin_b
tor = BVr[(BVr[:, 2] > zmin_b + 0.5 * Hb) & (BVr[:, 2] < zmin_b + 0.7 * Hb)]
RV = np.array([v.co[:] for v in robe.data.vertices])
rt = RV[(RV[:, 2] > RV[:, 2].min() + 0.55 * 1.88) & (RV[:, 2] < RV[:, 2].min() + 0.72 * 1.88)]
off = Vector((float(np.median(tor[:, 0]) - np.median(rt[:, 0])), float(np.median(tor[:, 1]) - np.median(rt[:, 1])) + 0.01, float(zmin_b - RV[:, 2].min())))
for v in robe.data.vertices: v.co += off
robe.data.update()
RV = np.array([v.co[:] for v in robe.data.vertices])
print("body height", round(Hb, 3), "robe z", RV[:, 2].min().round(3), RV[:, 2].max().round(3), flush=True)

# ---- the robe's hands: outermost points of the sleeve band on each side
band = RV[(RV[:, 2] > zmin_b + 0.40 * 1.88) & (RV[:, 2] < zmin_b + 0.56 * 1.88)]
cx = float(np.median(tor[:, 0]))
def hand_target(sign):
    side = band[(band[:, 0] - cx) * sign > 0]
    far = side[np.argsort(-(side[:, 0] - cx) * sign)][:60]
    p = far.mean(0); p[0] -= sign * 0.055          # a hand's width inside the sleeve surface
    return Vector(p)
tL, tR = hand_target(+1), hand_target(-1)
# Mixamo "Left" is the character's left; with the character facing -Y its left is +X
if not facing_neg_y: tL, tR = tR, tL
print("hand targets L", tuple(round(x, 3) for x in tL), "R", tuple(round(x, 3) for x in tR), flush=True)

# ---- pose the arms down (IK on the forearm, elbows slightly back)
sel(arm); bpy.ops.object.mode_set(mode="POSE")
cons = []
for side, tgt in (("Left", tL), ("Right", tR)):
    e = bpy.data.objects.new(f"T_{side}", None); sc.collection.objects.link(e); e.location = tgt
    pole = bpy.data.objects.new(f"P_{side}", None); sc.collection.objects.link(pole)
    sh = head_w(f"{side}Arm"); pole.location = Vector((sh.x * 1.1, sh.y + (0.5 if facing_neg_y else -0.5), sh.z - 0.25))
    c = bone(f"{side}ForeArm").constraints.new("IK"); c.target = e; c.pole_target = pole; c.chain_count = 2; c.pole_angle = math.radians(-90)
    cons.append((bone(f"{side}ForeArm"), c, e, pole))
bpy.context.view_layer.update()
for pb in [bone(f"{s}{p}") for s in ("Left", "Right") for p in ("Arm", "ForeArm")]:
    pb.matrix = pb.matrix.copy()
bpy.ops.pose.select_all(action="SELECT"); bpy.ops.pose.visual_transform_apply()
for pb, c, e, pole in cons:
    pb.constraints.remove(c); bpy.data.objects.remove(e); bpy.data.objects.remove(pole)
bpy.ops.object.mode_set(mode="OBJECT")
bpy.context.view_layer.update()
print("hand L now", tuple(round(x, 3) for x in head_w("LeftHand")), flush=True)

# ---- weights: nearest point on the posed body surface, barycentric blend of its vertex weights
dg = bpy.context.evaluated_depsgraph_get()
be = body.evaluated_get(dg); bm_ = be.to_mesh()
BP = np.array([body.matrix_world @ v.co for v in bm_.vertices])
tris = []
for p in bm_.polygons:
    vs = list(p.vertices)
    for k in range(1, len(vs) - 1): tris.append((vs[0], vs[k], vs[k + 1]))
tris = np.array(tris); be.to_mesh_clear()
bvh = BVHTree.FromPolygons([Vector(x) for x in BP], tris.tolist())
groups = [g.name for g in body.vertex_groups]
gi = {n: i for i, n in enumerate(groups)}
Wb = np.zeros((len(body.data.vertices), len(groups)), np.float32)
for v in body.data.vertices:
    for g in v.groups: Wb[v.index, g.group] = g.weight
nR = len(robe.data.vertices)
W = np.zeros((nR, len(groups)), np.float32)
for i, v in enumerate(robe.data.vertices):
    loc, nrm, fi, d = bvh.find_nearest(v.co)
    t = tris[fi]; A, B, C = (Vector(BP[j]) for j in t)
    # barycentric
    v0, v1, v2 = B - A, C - A, loc - A
    d00, d01, d11, d20, d21 = v0.dot(v0), v0.dot(v1), v1.dot(v1), v2.dot(v0), v2.dot(v1)
    den = d00 * d11 - d01 * d01 or 1e-9
    bv = (d11 * d20 - d01 * d21) / den; bw = (d00 * d21 - d01 * d20) / den; bu = 1 - bv - bw
    W[i] = Wb[t[0]] * bu + Wb[t[1]] * bv + Wb[t[2]] * bw
def G(n): return gi.get("mixamorig:" + n, gi.get(n))
arm_ids = [G(n) for n in groups and [s + p for s in ("Left", "Right") for p in ("Arm", "ForeArm", "Hand")]] + \
          [i for n, i in gi.items() if "Hand" in n and ("Thumb" in n or "Index" in n or "Middle" in n or "Ring" in n or "Pinky" in n)]
arm_ids = [i for i in arm_ids if i is not None]
leg_ids = [i for n, i in gi.items() if any(k in n for k in ("UpLeg", "Leg", "Foot", "Toe"))]
hips = G("Hips"); spine = G("Spine"); spine1 = G("Spine1"); spine2 = G("Spine2"); neck = G("Neck"); head = G("Head")
hz = head_w("Hips").z
Z = np.array([v.co.z for v in robe.data.vertices])
armw = W[:, arm_ids].sum(1)
def seg_d(p, a, b):
    ab = b - a; t = np.clip(((p - a) @ ab) / max(ab @ ab, 1e-9), 0, 1); return np.linalg.norm(p - (a + np.outer(t, ab)), axis=1)
RVp = np.array([v.co[:] for v in robe.data.vertices])
near = np.zeros(len(RVp))
for side in ("Left", "Right"):
    fa, hd = np.array(head_w(f"{side}ForeArm")), np.array(head_w(f"{side}Hand"))
    tip = hd + (hd - fa) * 0.45
    near = np.maximum(near, np.clip((0.20 - seg_d(RVp, fa + (hd - fa) * 0.35, tip)) / 0.10, 0, 1))
keep = near ** 1.5
moved = W[:, arm_ids] * (1 - keep[:, None])
W[:, arm_ids] *= keep[:, None]
up = np.clip((RVp[:, 2] - (hz + 0.05)) / 0.3, 0, 1)
W[:, spine2] += moved.sum(1) * up; W[:, hips] += moved.sum(1) * (1 - up)
armw = W[:, arm_ids].sum(1)
# skirt: below the hips the robe hangs from the pelvis (legs push it through the cloth sim, not the skin)
s = np.clip((hz - 0.02 - Z) / 0.30, 0, 1); s = s * s * (3 - 2 * s)
s *= np.clip(1.0 - armw * 1.6, 0, 1)
skirt = np.zeros_like(W); skirt[:, hips] = 0.80; skirt[:, spine] = 0.20
W = W * (1 - s[:, None]) + skirt * s[:, None]
W[:, leg_ids] *= (1 - s[:, None])
# hood: the head turns the hood, softened by the neck
hzz = head_w("Head").z
hd = np.clip((Z - (hzz - 0.08)) / 0.12, 0, 1)
hood = np.zeros_like(W); hood[:, head] = 0.75; hood[:, neck] = 0.25
W = W * (1 - hd[:, None]) + hood * hd[:, None]
# smooth over the robe's own topology
adj = [[] for _ in range(nR)]
for e in robe.data.edges: i, j = e.vertices; adj[i].append(j); adj[j].append(i)
for it in range(6):
    Wn = W.copy()
    for i in range(nR):
        if adj[i]: Wn[i] = 0.5 * W[i] + 0.5 * W[adj[i]].mean(0)
    W = Wn
# prune to 4, normalise
idx = np.argsort(-W, 1)[:, :4]
W4 = np.take_along_axis(W, idx, 1); W4 /= np.maximum(W4.sum(1, keepdims=True), 1e-6)

# ---- inverse skinning into the rest pose
Pm = {}; Rm = {}
for n in groups:
    pb = PB.get(n)
    if pb is None: continue
    Pm[n] = arm.matrix_world @ pb.matrix
    Rm[n] = arm.matrix_world @ pb.bone.matrix_local
newco = np.zeros((nR, 3))
for i, v in enumerate(robe.data.vertices):
    M = Matrix(((0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0)))
    for k in range(4):
        w = float(W4[i, k]); n = groups[idx[i, k]]
        if w <= 0 or n not in Pm: continue
        M = M + (Pm[n] @ Rm[n].inverted()) * w
    try: newco[i] = (M.inverted() @ v.co)[:]
    except ValueError: newco[i] = v.co[:]
for i, v in enumerate(robe.data.vertices): v.co = Vector(newco[i])
robe.data.update()
for i in range(nR):
    for k in range(4):
        w = float(W4[i, k])
        if w <= 1e-4: continue
        n = groups[idx[i, k]]
        vg = robe.vertex_groups.get(n) or robe.vertex_groups.new(name=n)
        vg.add([i], w, "REPLACE")

# ---- cloth freedom (vertex colour R), measured in the posed shape
f = np.clip((1.12 - Z) / 0.62, 0, 1) ** 1.15
f *= np.clip(1.0 - armw * 2.2, 0, 1)
f = np.maximum(f, 0.0)
col = robe.data.color_attributes.get("Col") or robe.data.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
for i in range(nR): col.data[i].color = (float(f[i]), 0.0, 0.0, 1.0)
print("free verts", int((f > 0.02).sum()), "/", nR, flush=True)

# ---- body -> shins + feet only (seen under the lifting hem)
bpy.ops.object.mode_set(mode="OBJECT")
bmb = bmesh.new(); bmb.from_mesh(body.data)
cut = [v for v in bmb.verts if (body.matrix_world @ v.co).z > zmin_b + 0.25 * Hb]
bmesh.ops.delete(bmb, geom=cut, context="VERTS"); bmb.to_mesh(body.data); bmb.free()

# ---- bind robe to the rig, back to rest, check
robe.parent = arm; robe.matrix_parent_inverse = arm.matrix_world.inverted()
md = robe.modifiers.new("Armature", "ARMATURE"); md.object = arm
if CHECK:
    # posed (arms down) check render: should reproduce the sculpt
    sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "VERTEX"
    sc.render.resolution_x = 1600; sc.render.resolution_y = 900; sc.render.film_transparent = False
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 2.3
    cam.location = (0, -6 if facing_neg_y else 6, 0.95); cam.rotation_euler = (math.pi / 2, 0, 0 if facing_neg_y else math.pi)
    sc.render.filepath = CHECK; bpy.ops.render.render(write_still=True)
# rest pose for export
for pb in PB: pb.matrix_basis = Matrix.Identity(4)
bpy.context.view_layer.update()
sel(arm, robe, body)
bpy.ops.export_scene.fbx(filepath=f"{OUT}/Pilgrim_Robe.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP", use_armature_deform_only=False,
                         colors_type="LINEAR")
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/pilgrim_robe_rig.blend")
print("ROBE_RIG_DONE", flush=True)
