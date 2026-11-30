"""Pilgrim cloak, built around the body mesh (A-pose, 1.78 m, faces -Y, feet at z=0).
blender -b --factory-startup -P pilgrim_cloak.py -- <body.glb> <out_dir>
Two meshes, both quad grids with world-scaled UVs (1 UV unit = 1 m, so the tiling wool reads at true scale):
  pilgrim_hood   deep rounded hood + shoulder mantle; follows head/neck/spine (skinned, not simulated), solidified for a thick rim
  pilgrim_cape   floor-length cape from the shoulders, open at the front; simulated in Unity (Cloth) with the top rows pinned
Vertex colour R on the cape = cloth freedom (0 at the shoulders -> 1 at the hem) -> Unity Cloth max-distance.
The cape is kept outside the body (BVH push-out) and wide enough to hide arms hanging at the sides.
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index("--") + 1:]
BODY, OUT = a[0], a[1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=BODY)
body = [o for o in bpy.data.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = body; body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
V = np.array([v.co[:] for v in body.data.vertices])
H = V[:, 2].max()

def section(z0, z1, xmax=0.3):
    s = V[(V[:, 2] > z0) & (V[:, 2] < z1) & (np.abs(V[:, 0]) < xmax)]
    return s

# ---- landmarks
head = V[V[:, 2] > 0.86 * H]
hc = Vector((float(np.median(head[:, 0])), float(np.median(head[:, 1])), 0.0))
head_r = float(np.percentile(np.hypot(head[:, 0] - hc.x, head[:, 1] - hc.y), 90))
best = (9, 0.84 * H)
for z in np.linspace(0.78 * H, 0.88 * H, 21):
    s = section(z - 0.01, z + 0.01, 0.15)
    if len(s) > 10:
        r = float(np.percentile(np.hypot(s[:, 0] - hc.x, s[:, 1] - hc.y), 85))
        if r < best[0]: best = (r, z)
neck_r, neck_z = best
sh = section(neck_z - 0.10, neck_z - 0.06, 0.32)
shoulder_w = float(np.percentile(np.abs(sh[:, 0]), 97)) if len(sh) else 0.21
chest = section(0.68 * H, 0.74 * H, 0.22)
chest_y = (float(chest[:, 1].min()), float(chest[:, 1].max())) if len(chest) else (-0.12, 0.12)
hips = section(0.48 * H, 0.56 * H, 0.25)
hip_w = float(np.percentile(np.abs(hips[:, 0]), 98)) if len(hips) else 0.18
head_c = Vector((hc.x, hc.y, 0.93 * H))
# collision proxy for draping: torso + legs + head only. The A-pose arms are not where the arms will be in-game
# (they hang inside the cape), and the feet would spike the hem.
bm_body = bmesh.new(); bm_body.from_mesh(body.data); bm_body.transform(body.matrix_world)
arm_x = shoulder_w - 0.035
kill = [f for f in bm_body.faces if any((abs(v.co.x - hc.x) > arm_x and 0.70 < v.co.z < neck_z - 0.05) or v.co.z < 0.16 for v in f.verts)]
bmesh.ops.delete(bm_body, geom=kill, context='FACES')
bvh = BVHTree.FromBMesh(bm_body)
print(f"landmarks H={H:.2f} neck z={neck_z:.2f} r={neck_r:.3f} shoulder_w={shoulder_w:.3f} chest_y={chest_y} hip_w={hip_w:.3f} head_r={head_r:.3f}", flush=True)

def push_out(co, gap):
    loc, nrm, idx, dist = bvh.find_nearest(co)
    if loc is None: return co
    d = co - loc
    if d.dot(nrm) < gap: return loc + nrm * gap
    return co

def grid_mesh(name, rows, closed=False):
    """rows: list of rows of (Vector, (u,v), freedom). Quads between consecutive rows (same length)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    col = bm.loops.layers.color.new("Col")
    vs = [[bm.verts.new(p) for (p, uv, f) in row] for row in rows]
    meta = [[(uv, f) for (p, uv, f) in row] for row in rows]
    n = len(rows[0])
    for r in range(len(rows) - 1):
        for i in range(n - (0 if closed else 1)):
            j = (i + 1) % n
            face = bm.faces.new((vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i]))
            for loop, (rr, ii) in zip(face.loops, ((r, i), (r, j), (r + 1, j), (r + 1, i))):
                uv, f = meta[rr][ii]
                loop[uvl].uv = uv; loop[col] = (f, f, f, 1.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    return ob

# ================================================================== CAPE
U, VR = 56, 40
z_top, z_hem = neck_z + 0.015, 0.07          # starts as a collar around the neck, then falls over the shoulders
S_SH = 0.10                                  # fraction of the length spent going from collar to shoulder edge
gap0 = math.radians(3.5)                     # front opening half-angle (a narrow slit, as in the concept)
def cape_radius(s):
    """s=0 at the collar, 1 at the hem -> (rx, ry)."""
    ry0 = max(abs(chest_y[0]), abs(chest_y[1])) + 0.07
    if s < S_SH:
        k = math.sin(0.5 * math.pi * s / S_SH)
        return (neck_r + 0.04) + (shoulder_w + 0.06 - neck_r - 0.04) * k, (neck_r + 0.04) + (ry0 - neck_r - 0.04) * k
    q = (s - S_SH) / (1 - S_SH)
    rx = shoulder_w + 0.06 + (0.55 - shoulder_w - 0.06) * (q ** 0.8)
    ry = ry0 + (0.50 - ry0) * (q ** 0.75)
    return rx, ry
rows = []
arc_u = None
for r in range(VR):
    s = r / (VR - 1)
    z = z_top + (z_hem - z_top) * s
    rx, ry = cape_radius(s)
    amp = 0.11 * s ** 1.15
    row = []
    pts = []
    for i in range(U):
        u = i / (U - 1)
        th = gap0 + (2 * math.pi - 2 * gap0) * u          # 0 = front (-Y)
        fold = (math.sin(13 * th + 0.8 * math.sin(3 * th)) * 0.75 + math.sin(7 * th + 1.3) * 0.25) * amp + noise.noise(Vector((th * 1.7, z * 3.0, 0.3))) * 0.03 * s
        x = math.sin(th) * rx * (1 + fold); y = -math.cos(th) * ry * (1 + fold)
        # the back hangs slightly further out than the front; the front edges fall straight
        y += 0.04 * s * max(0.0, -math.cos(th + math.pi))
        zz = z - 0.07 * abs(math.sin(th)) * min(1.0, s / S_SH)          # shoulders slope down toward the arms
        p = Vector((x + hc.x, y + hc.y, zz))
        pts.append(push_out(p, 0.03 + 0.02 * s))
    # arc length for world UVs
    acc = [0.0]
    for i in range(1, U): acc.append(acc[-1] + (pts[i] - pts[i - 1]).length)
    for i in range(U):
        free = min(1.0, max(0.0, (s - S_SH) / 0.45)) ** 1.2
        row.append((pts[i], (acc[i], (z_top - z)), free))
    rows.append(row)
cape = grid_mesh("pilgrim_cape", rows)

# ================================================================== HOOD + MANTLE
HU, HV = 40, 30
hood_rows = []
R0 = head_r + 0.065
for r in range(HV):
    t = r / (HV - 1)                                   # 0 = mantle hem, 1 = hood crown
    # elevation path: mantle (below neck) then around the head
    if t < 0.32:                                       # mantle: z from neck_z-0.27 up to neck_z
        k = t / 0.32
        z = (neck_z - 0.17) + 0.17 * k
        rx = shoulder_w + 0.10 - (shoulder_w + 0.10 - (neck_r + 0.06)) * (k ** 1.6)
        ry = max(abs(chest_y[0]), abs(chest_y[1])) + 0.10 - (max(abs(chest_y[0]), abs(chest_y[1])) + 0.10 - (neck_r + 0.06)) * (k ** 1.6)
        open_half = math.radians(10 + 10 * k)
        mode = "mantle"
    else:
        k = (t - 0.32) / 0.68                          # 0 = neck, 1 = crown
        e = math.radians(-50 + 140 * k)                # elevation around head centre (-50 deg .. 90 deg)
        mode = "hood"
        # face opening: wide at eye level, closing at chin and above the brow
        eo = math.degrees(e)
        if -35 < eo < 55:
            w = math.sin(math.pi * (eo + 35) / 90)
            open_half = math.radians(18 + 50 * w)
        else:
            open_half = math.radians(14 if eo <= -35 else 2)
    row = []; pts = []
    for i in range(HU):
        u = i / (HU - 1)
        th = open_half + (2 * math.pi - 2 * open_half) * u
        if mode == "mantle":
            x = math.sin(th) * rx; y = -math.cos(th) * ry
            fold = math.sin(9 * th) * 0.012 * (1 - k)
            p = Vector((hc.x + x * (1 + fold), hc.y + y * (1 + fold), z))
            p = push_out(p, 0.03)
        else:
            back = max(0.0, math.cos(th - math.pi))        # 1 at the back of the head
            R = R0 * (1.0 + 0.04 * back * max(0.0, math.sin(e)) + 0.07 * back)
            ce = head_c + Vector((0, 0.025, 0.02))
            dirv = Vector((math.sin(th) * math.cos(e), -math.cos(th) * math.cos(e), math.sin(e)))
            p = ce + dirv * R
            # rounded peak at the back-top
            p.z += 0.012 * back * max(0.0, math.sin(e)) ** 3
            # deep hood: the rim reaches forward past the face
            front = max(0.0, -dirv.y)
            p.y -= 0.07 * front ** 2 * (1 - abs(math.sin(e)))
            # below the head, flare down into the mantle neck
            if e < 0:
                p = p.lerp(Vector((hc.x + math.sin(th) * (neck_r + 0.06), hc.y - math.cos(th) * (neck_r + 0.06), neck_z)), min(1.0, (-e / math.radians(50)) ** 2))
            p = push_out(p, 0.025)
        pts.append(p)
    acc = [0.0]
    for i in range(1, HU): acc.append(acc[-1] + (pts[i] - pts[i - 1]).length)
    for i in range(HU): row.append((pts[i], (acc[i], t * 0.9), 0.0))
    hood_rows.append(row)
hood = grid_mesh("pilgrim_hood", hood_rows)
m = hood.modifiers.new("thick", "SOLIDIFY"); m.thickness = 0.012; m.offset = 1.0; m.use_rim = True
for ob in (cape, hood):
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    for mod in list(ob.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth()

def export(ob):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{ob.name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", add_leaf_bones=False, colors_type="LINEAR")
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/{ob.name}.glb", use_selection=True, export_format="GLB", export_vertex_color="ACTIVE")
    print("exported", ob.name, len(ob.data.vertices), "verts", sum(len(p.vertices) - 2 for p in ob.data.polygons), "tris", flush=True)
export(cape); export(hood)
bpy.data.objects.remove(body)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/pilgrim_cloak.blend")
print("CLOAK_DONE")
