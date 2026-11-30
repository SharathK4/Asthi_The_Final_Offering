"""Boss fight weapons, modelled procedurally (real scale, UVs in metres for the generated material sheets).
blender -b --factory-startup -P boss_props.py -- <out_dir>
 Bow:   recurve yew longbow 1.62 m (limbs: wood, grip: leather, tips: bone). Origin = arrow rest on the grip, +Y up, +Z = shooting direction.
 Arrow: 0.80 m (shaft wood, broadhead steel, fletching feather, nock bone). Origin = nock, +Z = tip.
 Sword: single-edged long blade 0.95 m + guard + wrapped grip + pommel (vertex colour R = edge glow mask). Origin = grip centre, +Y = blade.
Each part is its own object named <Weapon>_<Material> so Unity can give it its own material.
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

def finish(ob, cube=0.25):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=cube, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.shade_smooth()
    return ob

def loft(name, rings, segs=12, cap=True):
    """rings: list of (center Vector, radius_x, radius_y, frame_x Vector, frame_y Vector)."""
    bm = bmesh.new(); prev = None; first = None
    for (c, rx, ry, fx, fy) in rings:
        ring = []
        for k in range(segs):
            a = k / segs * math.tau
            ring.append(bm.verts.new(c + fx * (math.cos(a) * rx) + fy * (math.sin(a) * ry)))
        if prev:
            for k in range(segs):
                bm.faces.new((prev[k], prev[(k + 1) % segs], ring[(k + 1) % segs], ring[k]))
        else: first = ring
        prev = ring
    if cap:
        bm.faces.new(first[::-1]); bm.faces.new(prev)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob

# ---------------------------------------------------------------- bow: limbs follow a recurve profile in the YZ plane (back = -Z)
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
def bow_center(t):          # t in [-1, 1], 0 = grip
    y = t * 0.81
    a = abs(t)
    z = -0.10 * a ** 1.6 + 0.07 * max(0.0, (a - 0.82) / 0.18) ** 2      # bends back, the tips recurve forward
    return Vector((0.0, y, z))
rings_l, rings_g, rings_t = [], [], []
N = 60
for i in range(N + 1):
    t = -1 + 2 * i / N
    c = bow_center(t)
    d = (bow_center(min(1, t + 0.01)) - bow_center(max(-1, t - 0.01))).normalized()
    fy = d.cross(X).normalized()
    a = abs(t)
    w = 0.019 * (1 - 0.55 * a ** 1.3) + 0.004                               # limb width (x)
    th = 0.012 * (1 - 0.5 * a) + 0.003                                      # limb thickness (z)
    if a < 0.11: w, th = 0.016, 0.024                                       # the grip swells
    ring = (c, w, th, X, fy)
    if a <= 0.12: rings_g.append(ring)
    if a >= 0.10 and a <= 0.95: rings_l.append(ring)
    if a >= 0.93: rings_t.append(ring)
# limbs as two lofts (upper/lower) so the grip can be its own leather piece
upper = [r for r in rings_l if r[0].y > 0]; lower = [r for r in rings_l if r[0].y < 0]
finish(loft("Bow_Wood_U", upper)); finish(loft("Bow_Wood_L", lower))
g = [(c, w * 1.06, th * 1.06, fx, fy) for (c, w, th, fx, fy) in rings_g]
finish(loft("Bow_Leather", g, 14), 0.08)
tu = [r for r in rings_t if r[0].y > 0]; tl = [r for r in rings_t if r[0].y < 0]
finish(loft("Bow_Bone_U", [(c, w * 1.2, th * 1.3, fx, fy) for (c, w, th, fx, fy) in tu], 10), 0.05)
finish(loft("Bow_Bone_L", [(c, w * 1.2, th * 1.3, fx, fy) for (c, w, th, fx, fy) in tl], 10), 0.05)
tip_u = bow_center(0.985); tip_l = bow_center(-0.985)
print("BOW_TIPS", tuple(round(v, 4) for v in tip_u), tuple(round(v, 4) for v in tip_l))

# ---------------------------------------------------------------- arrow (+Z), nock at 0
def axial(name, prof, segs=10):
    return loft(name, [(Vector((0, 0, z)), r, r, X, Y) for z, r in prof], segs)
finish(axial("Arrow_Wood", [(0.012, 0.0042), (0.74, 0.0042)]), 0.2)
finish(axial("Arrow_Bone", [(0.0, 0.0035), (0.006, 0.0048), (0.014, 0.0046)]), 0.04)
# broadhead: a flat diamond blade + ferrule
bm = bmesh.new()
pts = [Vector((0, 0, 0.74)), Vector((0.016, 0, 0.765)), Vector((0, 0, 0.80)), Vector((-0.016, 0, 0.765))]
for s in (1, -1):
    top = [bm.verts.new(p + Vector((0, 0.0016 * s, 0))) for p in pts]
    bm.faces.new(top if s > 0 else top[::-1])
bmesh.ops.convex_hull(bm, input=bm.verts)
me = bpy.data.meshes.new("Arrow_Steel"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("Arrow_Steel", me); bpy.context.scene.collection.objects.link(ob); finish(ob, 0.05)
# fletching: three thin swept vanes
bm = bmesh.new()
for k in range(3):
    a = k / 3 * math.tau; d = Vector((math.cos(a), math.sin(a), 0))
    v = [bm.verts.new(d * 0.004 + Vector((0, 0, 0.03))), bm.verts.new(d * 0.004 + Vector((0, 0, 0.15))),
         bm.verts.new(d * 0.019 + Vector((0, 0, 0.13))), bm.verts.new(d * 0.017 + Vector((0, 0, 0.045)))]
    bm.faces.new(v)
me = bpy.data.meshes.new("Arrow_Feather"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("Arrow_Feather", me); bpy.context.scene.collection.objects.link(ob); finish(ob, 0.15)

# ---------------------------------------------------------------- sword (+Y blade), grip centre at 0
L, Wd = 0.95, 0.036
bm = bmesh.new(); col = bm.verts.layers.float_color.new("Col")
rings = []; NS = 40
for i in range(NS + 1):
    t = i / NS; y = 0.16 + t * L
    w = Wd * (1 - 0.15 * t)
    if t > 0.86: w *= max(0.02, 1 - (t - 0.86) / 0.14) ** 0.8       # the point
    curve = 0.025 * t * t                                             # a faint curve to the back (sori)
    # cross-section: spine (back, x<0) thick, edge (x>0) thin; a fuller groove along the flat
    sec = [(-w * 0.5, 0.0, 0.0), (-w * 0.45, 0.0032, 0.0), (-w * 0.1, 0.0034, 0.0), (w * 0.05, 0.0024, 0.0), (w * 0.38, 0.0011, 0.3), (w * 0.5, 0.0, 1.0),
           (w * 0.38, -0.0011, 0.3), (w * 0.05, -0.0024, 0.0), (-w * 0.1, -0.0034, 0.0), (-w * 0.45, -0.0032, 0.0)]
    ring = []
    for (x, z, e) in sec:
        v = bm.verts.new(Vector((x - curve, y, z))); ring.append((v, e))
    rings.append(ring)
for a, b in zip(rings[:-1], rings[1:]):
    n = len(a)
    for k in range(n):
        f = bm.faces.new((a[k][0], a[(k + 1) % n][0], b[(k + 1) % n][0], b[k][0]))
bm.faces.new([v for v, e in rings[0]][::-1])
for ring in rings:
    for (vv, ee) in ring: vv[col] = (ee, 0, 0, 1)
me = bpy.data.meshes.new("Sword_Steel"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("Sword_Steel", me); bpy.context.scene.collection.objects.link(ob); finish(ob, 0.3)
# guard: an oval iron plate, grip wrapped, pommel cap
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.045, radius2=0.045, depth=0.012)
for v in bm.verts: v.co = Vector((v.co.x * 1.0, v.co.z + 0.155, v.co.y * 0.7))
me = bpy.data.meshes.new("Sword_Iron"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("Sword_Iron", me); bpy.context.scene.collection.objects.link(ob); finish(ob, 0.08)
grip = loft("Sword_Leather", [(Vector((0, y, 0)), 0.015 + 0.002 * math.sin(y * 60), 0.012, X, Z) for y in [-0.13 + 0.01 * i for i in range(29)]], 12)
finish(grip, 0.06)
pom = axial("Sword_Bone", [(0.0, 0.016), (0.02, 0.018), (0.035, 0.008)], 12)
pom.rotation_euler = (math.radians(90), 0, 0); pom.location = (0, -0.13, 0)
bpy.ops.object.select_all(action="DESELECT"); pom.select_set(True); bpy.context.view_layer.objects.active = pom
bpy.ops.object.transform_apply(location=True, rotation=True)

for w in ("Bow", "Arrow", "Sword"):
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        if o.name.startswith(w + "_"): o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/Boss_{w}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False)
print("PROPS_DONE")
