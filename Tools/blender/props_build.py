"""Pilgrim props: cross-staff + hand lantern, built from the concept sheet proportions (Tools/pilgrim_concept.py 'props').
Headless:  blender.exe -b --factory-startup -P props_build.py -- <out_dir>
Per prop: game mesh (FBX + GLB, metres, Z-up in Blender -> Y-up in Unity) and a baked 2k texture set
  <name>_albedo.png (sRGB, AO + edge wear multiplied in), <name>_normal.png (tangent, OpenGL), <name>_mask.png (R metallic, G AO, B emission, A smoothness)
Materials come from CC0 Poly Haven scans in C:/Dev/assets/polyhaven (box-projected, then baked into unique UVs).
"""
import bpy, bmesh, math, os, sys, glob, random
from mathutils import Vector, Matrix, noise

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else r"C:/Dev/work/props"
PH = r"C:/Dev/assets/polyhaven"
os.makedirs(OUT, exist_ok=True)
random.seed(7)

# ------------------------------------------------------------------ scene setup
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences
prefs.compute_device_type = "OPTIX"; prefs.get_devices()
for d in prefs.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 64
sc.render.bake.margin = 12

def tex_path(aid, kind):
    hits = glob.glob(f"{PH}/{aid}/{aid}_{kind}_*.*")
    return hits[0] if hits else None

# ------------------------------------------------------------------ geometry helpers
def new_obj(name, bm):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    return ob

def ring_mesh(rings, segs, closed_bottom=False, closed_top=False, name="lathe", jitter=0.0, seed=0.0):
    """rings: list of (z, rx, ry, cx, cy). Builds a tube through the rings."""
    bm = bmesh.new()
    vs = []
    for (z, rx, ry, cx, cy) in rings:
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            j = 1.0 + jitter * noise.noise(Vector((math.cos(a) * 2.1 + seed, math.sin(a) * 2.1, z * 9.0)))
            row.append(bm.verts.new((cx + math.cos(a) * rx * j, cy + math.sin(a) * ry * j, z)))
        vs.append(row)
    for r in range(len(vs) - 1):
        for i in range(segs):
            bm.faces.new((vs[r][i], vs[r][(i + 1) % segs], vs[r + 1][(i + 1) % segs], vs[r + 1][i]))
    if closed_bottom: bm.faces.new(list(reversed(vs[0])))
    if closed_top: bm.faces.new(vs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_obj(name, bm)

def torus(name, R, r, segs=24, rsegs=6, loc=(0, 0, 0), rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cone  # noqa (keeps bmesh import obviously used)
    rows = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        c = Vector((math.cos(a) * R, math.sin(a) * R, 0))
        row = []
        for k in range(rsegs):
            b = 2 * math.pi * k / rsegs
            n = Vector((math.cos(a), math.sin(a), 0)) * math.cos(b) + Vector((0, 0, 1)) * math.sin(b)
            row.append(bm.verts.new(c + n * r))
        rows.append(row)
    for i in range(segs):
        for k in range(rsegs):
            bm.faces.new((rows[i][k], rows[(i + 1) % segs][k], rows[(i + 1) % segs][(k + 1) % rsegs], rows[i][(k + 1) % rsegs]))
    ob = new_obj(name, bm)
    ob.location = loc; ob.rotation_euler = rot
    return ob

def box(name, size, loc, bevel=0.0015, segs=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(loc), verts=bm.verts)
    ob = new_obj(name, bm)
    if bevel > 0:
        m = ob.modifiers.new("bev", "BEVEL"); m.width = bevel; m.segments = segs; m.limit_method = "ANGLE"
    return ob

def frustum(name, w0, w1, h, z0, segs_holes=False):
    bm = bmesh.new()
    b = [bm.verts.new((sx * w0 / 2, sy * w0 / 2, z0)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    t = [bm.verts.new((sx * w1 / 2, sy * w1 / 2, z0 + h)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for i in range(4): bm.faces.new((b[i], b[(i + 1) % 4], t[(i + 1) % 4], t[i]))
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=3, use_grid_fill=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_obj(name, bm)
    m = ob.modifiers.new("sol", "SOLIDIFY"); m.thickness = 0.0025; m.offset = -1
    return ob

def apply_all(ob):
    bpy.context.view_layer.objects.active = ob
    for m in list(ob.modifiers):
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.object.modifier_apply(modifier=m.name)

def join(objs, name):
    for o in objs: apply_all(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = name; ob.data.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return ob

# ------------------------------------------------------------------ materials (box-projected scans)
def scan_mat(name, aid, tint=(1, 1, 1), darken=1.0, rough_mul=1.0, metallic=0.0, scale=1.0, edge=(0, 0, 0), edge_amt=0.0, emis_mask=None,
             contrast=1.0, overlay=None, overlay_scale=3.0, overlay_amt=0.0, nrm=1.0):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; N = nt.nodes; L = nt.links
    for n in list(N):
        if n.type != "OUTPUT_MATERIAL": N.remove(n)
    out = [n for n in N if n.type == "OUTPUT_MATERIAL"][0]
    bsdf = N.new("ShaderNodeBsdfPrincipled"); L.new(bsdf.outputs[0], out.inputs[0])
    tc = N.new("ShaderNodeTexCoord"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = scale if isinstance(scale, tuple) else (scale, scale, scale)
    L.new(tc.outputs["Object"], mp.inputs["Vector"])
    def img(kind, non_color):
        p = tex_path(aid, kind)
        if not p: return None
        n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(p, check_existing=True)
        if non_color: n.image.colorspace_settings.name = "Non-Color"
        n.projection = "BOX"; n.projection_blend = 0.25
        L.new(mp.outputs["Vector"], n.inputs["Vector"])
        return n
    d = img("diff", False); r = img("rough", True); nm = img("nor_gl", True)
    # edge wear: bevel normal vs geometric normal -> convex edges get lighter, worn
    bev = N.new("ShaderNodeBevel"); bev.inputs["Radius"].default_value = 0.004
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"
    L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
    em = N.new("ShaderNodeMapRange"); em.inputs["From Min"].default_value = 0.985; em.inputs["From Max"].default_value = 0.90
    L.new(dot.outputs["Value"], em.inputs["Value"])
    ao = N.new("ShaderNodeAmbientOcclusion"); ao.inputs["Distance"].default_value = 0.03
    tintn = N.new("ShaderNodeMix"); tintn.data_type = "RGBA"; tintn.blend_type = "MULTIPLY"; tintn.inputs["Factor"].default_value = 1.0
    tintn.inputs["B"].default_value = (tint[0] * darken, tint[1] * darken, tint[2] * darken, 1)
    if d:
        src = d.outputs["Color"]
        if contrast != 1.0:
            bc = N.new("ShaderNodeBrightContrast"); bc.inputs["Contrast"].default_value = (contrast - 1.0) * 1.0
            L.new(src, bc.inputs["Color"]); src = bc.outputs["Color"]
        if overlay and tex_path(overlay, "diff"):
            on = N.new("ShaderNodeTexImage"); on.image = bpy.data.images.load(tex_path(overlay, "diff"), check_existing=True)
            on.projection = "BOX"; on.projection_blend = 0.3
            om = N.new("ShaderNodeMapping"); om.inputs["Scale"].default_value = (overlay_scale,) * 3
            L.new(tc.outputs["Object"], om.inputs["Vector"]); L.new(om.outputs["Vector"], on.inputs["Vector"])
            ov = N.new("ShaderNodeMix"); ov.data_type = "RGBA"; ov.blend_type = "MULTIPLY"; ov.inputs["Factor"].default_value = overlay_amt
            L.new(src, ov.inputs["A"]); L.new(on.outputs["Color"], ov.inputs["B"]); src = ov.outputs["Result"]
        L.new(src, tintn.inputs["A"])
    else: tintn.inputs["A"].default_value = (0.5, 0.5, 0.5, 1)
    wear = N.new("ShaderNodeMix"); wear.data_type = "RGBA"; wear.blend_type = "MIX"
    wear.inputs["B"].default_value = (*edge, 1)
    mul = N.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = edge_amt
    L.new(em.outputs["Result"], mul.inputs[0]); L.new(mul.outputs[0], wear.inputs["Factor"])
    L.new(tintn.outputs["Result"], wear.inputs["A"])
    aom = N.new("ShaderNodeMix"); aom.data_type = "RGBA"; aom.blend_type = "MULTIPLY"; aom.inputs["Factor"].default_value = 0.65
    L.new(wear.outputs["Result"], aom.inputs["A"]); L.new(ao.outputs["Color"], aom.inputs["B"])
    L.new(aom.outputs["Result"], bsdf.inputs["Base Color"])
    if r:
        rm = N.new("ShaderNodeMath"); rm.operation = "MULTIPLY"; rm.inputs[1].default_value = rough_mul; rm.use_clamp = True
        L.new(r.outputs["Color"], rm.inputs[0]); L.new(rm.outputs[0], bsdf.inputs["Roughness"])
    if nm:
        nmap = N.new("ShaderNodeNormalMap"); nmap.inputs["Strength"].default_value = nrm
        L.new(nm.outputs["Color"], nmap.inputs["Color"]); L.new(nmap.outputs[0], bsdf.inputs["Normal"])
    bsdf.inputs["Metallic"].default_value = metallic
    m["metallic"] = metallic
    m["emis_mask"] = emis_mask or ""
    return m

def assign(ob, mat):
    ob.data.materials.clear(); ob.data.materials.append(mat)

# ------------------------------------------------------------------ baking
def bake_set(ob, name, res=2048):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, scale_to_bounds=False)
        bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
        bpy.ops.object.mode_set(mode="OBJECT")
    imgs = {}
    def target(key, non_color):
        im = bpy.data.images.new(f"{name}_{key}", res, res, alpha=False, float_buffer=False)
        if non_color: im.colorspace_settings.name = "Non-Color"
        imgs[key] = im
        for slot in ob.material_slots:
            nt = slot.material.node_tree
            n = nt.nodes.get("BAKE") or nt.nodes.new("ShaderNodeTexImage")
            n.name = "BAKE"; n.image = im
            for o in nt.nodes: o.select = False
            n.select = True; nt.nodes.active = n
        return im
    def save(key):
        im = imgs[key]; im.filepath_raw = f"{OUT}/{name}_{key}.png"; im.file_format = "PNG"; im.save()
    target("albedo", False); bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_clear=True, margin=12); save("albedo")
    target("normal", True); bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", use_clear=True, margin=12); save("normal")
    target("rough", True); bpy.ops.object.bake(type="ROUGHNESS", use_clear=True, margin=12); save("rough")
    target("ao", True); sc.cycles.samples = 128; bpy.ops.object.bake(type="AO", use_clear=True, margin=12); save("ao"); sc.cycles.samples = 64
    # metallic + emission masks: temporarily route constants into emission and bake EMIT
    def emit_bake(key, value_fn):
        saved = []
        for slot in ob.material_slots:
            nt = slot.material.node_tree; out = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
            prev = out.inputs[0].links[0].from_socket if out.inputs[0].links else None
            e = nt.nodes.new("ShaderNodeEmission"); e.name = "TMP_EMIT"
            v = value_fn(slot.material, nt)
            if isinstance(v, float): e.inputs["Color"].default_value = (v, v, v, 1)
            else: nt.links.new(v, e.inputs["Color"])
            nt.links.new(e.outputs[0], out.inputs[0]); saved.append((nt, out, prev, e))
        target(key, True); bpy.ops.object.bake(type="EMIT", use_clear=True, margin=12); save(key)
        for nt, out, prev, e in saved:
            if prev: nt.links.new(prev, out.inputs[0])
            nt.nodes.remove(e)
    emit_bake("metal", lambda m, nt: float(m["metallic"]))
    def emis(m, nt):
        if not m["emis_mask"]: return 0.0
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(m["emis_mask"], check_existing=True)
        n.image.colorspace_settings.name = "Non-Color"
        uv = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(uv.outputs["Object"], n.inputs["Vector"]); n.projection = "BOX"
        mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (9, 9, 9)
        nt.links.new(uv.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], n.inputs["Vector"])
        return n.outputs["Color"]
    emit_bake("emis", emis)
    import numpy as np
    alb = bpy.data.images.load(f"{OUT}/{name}_albedo.png"); em_ = bpy.data.images.load(f"{OUT}/{name}_emis.png")
    A = np.array(alb.pixels[:]).reshape(-1, 4); E = np.array(em_.pixels[:]).reshape(-1, 4)
    if E[:, 0].max() > 0.05:
        A[:, 3] = 1.0 - np.clip((E[:, 0] - 0.35) / 0.3, 0, 1)
        out = bpy.data.images.new(f"{name}_albedoA", res, res, alpha=True); out.pixels = A.ravel().tolist()
        out.filepath_raw = f"{OUT}/{name}_albedo.png"; out.file_format = "PNG"; out.save()
    print("baked", name, flush=True)

def export(ob, name):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False,
                             path_mode="STRIP", bake_space_transform=True)
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/{name}.glb", use_selection=True, export_format="GLB", export_materials="NONE")
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print("exported", name, len(ob.data.vertices), "verts", tris, "tris", flush=True)

# ------------------------------------------------------------------ emission mask for the pierced lantern roof (dots)
def dots_mask(path, res=512, n=26):
    im = bpy.data.images.new("dots", res, res, alpha=False)
    px = [0.0] * (res * res * 4)
    rng = random.Random(3)
    for _ in range(n):
        cx, cy, r = rng.uniform(0, res), rng.uniform(0, res), rng.uniform(res * 0.018, res * 0.04)
        for y in range(int(cy - r - 2), int(cy + r + 3)):
            for x in range(int(cx - r - 2), int(cx + r + 3)):
                dd = math.hypot(x - cx, y - cy)
                if dd < r + 1.5:
                    v = min(1.0, max(0.0, (r + 1.5 - dd) / 1.5))
                    i = ((y % res) * res + (x % res)) * 4
                    px[i] = px[i + 1] = px[i + 2] = max(px[i], v); px[i + 3] = 1
    for i in range(3, len(px), 4): px[i] = 1
    im.pixels = px; im.filepath_raw = path; im.file_format = "PNG"; im.save()
    return path

# ================================================================== STAFF (2.40 m)
def build_staff():
    wood = scan_mat("staff_wood", "rough_wood", tint=(0.50, 0.40, 0.31), darken=0.50, rough_mul=1.1, scale=(7.0, 7.0, 1.6), edge=(0.40, 0.33, 0.26), edge_amt=0.3,
                    contrast=0.55, overlay="pine_bark", overlay_scale=5.0, overlay_amt=0.25, nrm=1.4)
    woodx = scan_mat("staff_wood_x", "rough_wood", tint=(0.50, 0.40, 0.31), darken=0.50, rough_mul=1.1, scale=(1.6, 7.0, 7.0), edge=(0.40, 0.33, 0.26), edge_amt=0.3,
                     contrast=0.55, overlay="pine_bark", overlay_scale=5.0, overlay_amt=0.25, nrm=1.4)
    iron = scan_mat("staff_iron", "rusty_metal_02", tint=(0.42, 0.40, 0.38), darken=0.5, rough_mul=0.95, metallic=0.85, scale=6.0, edge=(0.55, 0.53, 0.50), edge_amt=0.6,
                    overlay="rust_coarse_01", overlay_scale=9.0, overlay_amt=0.5, nrm=1.5)
    cord = scan_mat("staff_cord", "hessian_230", tint=(0.62, 0.50, 0.36), darken=0.75, rough_mul=1.0, scale=14.0)
    parts = []
    # pole: slight bow + taper + bark-like irregularity
    rings = []
    for i in range(48):
        z = 0.16 + (2.02 - 0.16) * i / 47
        t = (z - 0.16) / 1.86
        r = 0.0190 - 0.0028 * t
        bow = 0.018 * math.sin(math.pi * t)
        rings.append((z, r, r * 0.96, bow, 0.0))
    pole = ring_mesh(rings, 16, name="pole", jitter=0.06, seed=1.3); assign(pole, wood); parts.append(pole)
    # ferrule + lip
    fer = ring_mesh([(0.0, 0.0175, 0.0175, 0, 0), (0.006, 0.0205, 0.0205, 0, 0), (0.15, 0.0212, 0.0212, 0, 0), (0.158, 0.0226, 0.0226, 0, 0),
                     (0.170, 0.0226, 0.0226, 0, 0), (0.176, 0.0200, 0.0200, 0, 0)], 16, closed_bottom=True, name="ferrule", jitter=0.01)
    assign(fer, iron); parts.append(fer)
    # crossbar along X at z=1.83
    cb_r = []
    for i in range(22):
        x = -0.26 + 0.52 * i / 21
        rr = 0.0215 * (1 - 0.25 * (abs(x) / 0.26) ** 6)
        cb_r.append((x, rr, rr * 0.93, 0.0, 0.0))
    cb = ring_mesh(cb_r, 14, closed_bottom=True, closed_top=True, name="crossbar", jitter=0.07, seed=4.2)
    cb.rotation_euler = (0, math.pi / 2, 0); cb.location = (0.016, 0.0, 1.83)
    assign(cb, woodx); parts.append(cb)
    # socket + slim diamond blade
    sock = ring_mesh([(2.00, 0.0175, 0.0175, 0, 0), (2.03, 0.0168, 0.0168, 0, 0), (2.10, 0.0128, 0.0128, 0, 0), (2.125, 0.0105, 0.0105, 0, 0)], 16, name="socket", jitter=0.01)
    assign(sock, iron); parts.append(sock)
    bm = bmesh.new(); prof = []
    for i in range(25):
        t = i / 24; z = 2.12 + 0.30 * t
        w = 0.0185 * math.sin(math.pi * min(1.0, t * 1.35) ** 0.75) * (1 - t) ** 0.35 + 0.0006
        th = 0.0055 * (1 - t) + 0.0004
        prof.append([bm.verts.new(v) for v in ((w, 0, z), (w * 0.35, th, z), (-w * 0.35, th, z), (-w, 0, z), (-w * 0.35, -th, z), (w * 0.35, -th, z))])
    for r in range(len(prof) - 1):
        for k in range(6): bm.faces.new((prof[r][k], prof[r][(k + 1) % 6], prof[r + 1][(k + 1) % 6], prof[r + 1][k]))
    tip = bm.verts.new((0, 0, 2.43)); [bm.faces.new((prof[-1][k], prof[-1][(k + 1) % 6], tip)) for k in range(6)]
    bm.faces.new(list(reversed(prof[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    blade = new_obj("blade", bm); assign(blade, iron); parts.append(blade)
    # cord lashings: stacked rings on the pole (band below + junction) and on the crossbar
    def lash(z0, n, r, axis="z", off=(0, 0, 0)):
        out = []
        for i in range(n):
            t = torus(f"lash{z0}_{i}", r + 0.0024, 0.0024, segs=16, rsegs=5)
            if axis == "z": t.location = (off[0], off[1], z0 + i * 0.0047)
            else:
                t.rotation_euler = (0, math.pi / 2, 0); t.location = (z0 + i * 0.0047, off[1], off[2])
            t.rotation_euler[0] += random.uniform(-0.05, 0.05)
            assign(t, cord); out.append(t)
        return out
    bow_at = lambda z: 0.018 * math.sin(math.pi * (z - 0.16) / 1.86)
    parts += lash(1.64, 14, 0.0168, off=(bow_at(1.67), 0, 0))
    parts += lash(1.79, 7, 0.0165, off=(bow_at(1.80), 0, 0))
    parts += lash(1.855, 6, 0.0163, off=(bow_at(1.86), 0, 0))
    parts += lash(0.035, 5, 0.0205, axis="x", off=(0, 0, 1.83))
    parts += lash(-0.055 + 0.016, 5, 0.0205, axis="x", off=(0, 0, 1.83))
    staff = join(parts, "pilgrim_staff")
    bake_set(staff, "pilgrim_staff")
    export(staff, "pilgrim_staff")
    return staff

# ================================================================== LANTERN (0.42 m with ring)
def build_lantern():
    iron = scan_mat("lan_iron", "rust_coarse_01", tint=(0.36, 0.34, 0.33), darken=0.55, rough_mul=0.95, metallic=0.8, scale=14.0, edge=(0.50, 0.47, 0.44), edge_amt=0.7,
                    overlay="rusty_metal_02", overlay_scale=6.0, overlay_amt=0.6, nrm=2.0)
    roof = scan_mat("lan_roof", "rust_coarse_01", tint=(0.33, 0.31, 0.30), darken=0.5, rough_mul=0.95, metallic=0.8, scale=14.0, edge=(0.48, 0.45, 0.42), edge_amt=0.6,
                    overlay="rusty_metal_02", overlay_scale=6.0, overlay_amt=0.6, nrm=2.0,
                    emis_mask=dots_mask(f"{OUT}/lantern_dots.png"))
    parts = []
    W = 0.166; H0 = 0.030; H1 = 0.232      # glass box from z=H0 to z=H1
    parts.append(box("plinth", (0.184, 0.184, 0.024), (0, 0, 0.012), bevel=0.002))
    parts.append(box("plinth2", (0.172, 0.172, 0.008), (0, 0, 0.027), bevel=0.0015))
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(box(f"post{sx}{sy}", (0.008, 0.008, H1 - H0), (sx * (W / 2 - 0.004), sy * (W / 2 - 0.004), (H0 + H1) / 2), bevel=0.0012))
    for z in (H0 + 0.004, (H0 + H1) / 2, H1 - 0.004):
        th = 0.007 if z != (H0 + H1) / 2 else 0.005
        for a in range(4):
            if a % 2 == 0: parts.append(box(f"bar{z}{a}", (W, th, th), (0, (W / 2 - th / 2) * (1 if a == 0 else -1), z), bevel=0.001))
            else: parts.append(box(f"bar{z}{a}", (th, W, th), ((W / 2 - th / 2) * (1 if a == 1 else -1), 0, z), bevel=0.001))
    # door latch + hinges on +X face
    parts.append(box("latch", (0.006, 0.004, 0.07), (W / 2 + 0.003, 0.03, (H0 + H1) / 2), bevel=0.001))
    parts.append(box("latch_tab", (0.008, 0.004, 0.012), (W / 2 + 0.006, 0.03, (H0 + H1) / 2 + 0.02), bevel=0.001))
    for z in (H0 + 0.03, H1 - 0.03): parts.append(box(f"hinge{z}", (0.006, 0.012, 0.018), (W / 2 + 0.002, -W / 2 + 0.012, z), bevel=0.001))
    # inner oil cup
    cup = ring_mesh([(H0 + 0.002, 0.012, 0.012, 0, 0), (H0 + 0.004, 0.022, 0.022, 0, 0), (H0 + 0.022, 0.026, 0.026, 0, 0), (H0 + 0.024, 0.023, 0.023, 0, 0)],
                    16, closed_bottom=True, name="cup")
    parts.append(cup)
    for p in parts: assign(p, iron)
    # eave plate + pierced roof + chimney + cap + ring
    eave = box("eave", (0.180, 0.180, 0.006), (0, 0, H1 + 0.003), bevel=0.0012); assign(eave, iron); parts.append(eave)
    rf = frustum("roof", 0.176, 0.056, 0.074, H1 + 0.006); assign(rf, roof); parts.append(rf)
    ch = box("chimney", (0.058, 0.058, 0.036), (0, 0, H1 + 0.080 + 0.018), bevel=0.0012); assign(ch, roof); parts.append(ch)
    cap = box("cap", (0.080, 0.080, 0.006), (0, 0, H1 + 0.080 + 0.039), bevel=0.0012); assign(cap, iron); parts.append(cap)
    loop = torus("loop", 0.008, 0.0028, segs=12, rsegs=5, loc=(0, 0, H1 + 0.130), rot=(math.pi / 2, 0, 0)); assign(loop, iron); parts.append(loop)
    ring = torus("ring", 0.031, 0.0048, segs=28, rsegs=6, loc=(0, 0, H1 + 0.164), rot=(math.pi / 2, 0, 0)); assign(ring, iron); parts.append(ring)
    lantern = join(parts, "pilgrim_lantern")
    bake_set(lantern, "pilgrim_lantern")
    export(lantern, "pilgrim_lantern")
    # glass panes as their own mesh (transparent material in Unity), slightly inset
    bm = bmesh.new()
    g = W / 2 - 0.006
    for (ax, s) in (("x", 1), ("x", -1), ("y", 1), ("y", -1)):
        z0, z1 = H0 + 0.006, H1 - 0.006
        if ax == "x": q = [(s * g, -g, z0), (s * g, g, z0), (s * g, g, z1), (s * g, -g, z1)]
        else: q = [(-g, s * g, z0), (g, s * g, z0), (g, s * g, z1), (-g, s * g, z1)]
        f = bm.faces.new([bm.verts.new(v) for v in q])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    glass = new_obj("pilgrim_lantern_glass", bm)
    with bpy.context.temp_override(object=glass, active_object=glass, selected_objects=[glass]):
        bpy.context.view_layer.objects.active = glass
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.cube_project(cube_size=0.17); bpy.ops.object.mode_set(mode="OBJECT")
    export(glass, "pilgrim_lantern_glass")
    return lantern

if __name__ == "__main__":
    build_staff()
    build_lantern()
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/pilgrim_props.blend")
    print("PROPS_DONE")
