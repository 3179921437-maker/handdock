"""Build Unity-ready lung.fbx from Z-Anatomy Visceral100.fbx (five lung lobes).

Run:
  Blender -b --factory-startup --python tools/scale-assets/build_lung.py -- \
      <Visceral100.fbx> <out lung.fbx> <report.json> <preview.png>

What it does:
  * isolate the 5 named lung-lobe meshes from the 301-mesh visceral set
  * join them into one mesh object named "lung" (5 disconnected islands)
  * decimate to < 30k tris
  * two material slots: LungLeft (+X, anatomical left) / LungRight (-X)
  * recenter so origin = mid-sagittal point at bbox centre
  * export FBX (metres, Z-up/Blender axes) and render an 800x800 workbench PNG
"""
import bpy, sys, json, math
from mathutils import Vector, Matrix

argv = sys.argv
argv = argv[argv.index("--") + 1:] if "--" in argv else []
src, out_fbx, out_json, out_png = argv[:4]

LOBES = [
    "Superior lobe of left lung",
    "Inferior lobe of left lung",
    "Superior lobe of right lung",
    "Middle lobe of right lung",
    "Inferior lobe of right lung",
]
LEFT = {"Superior lobe of left lung", "Inferior lobe of left lung"}
TARGET_TRIS = 27500  # < 30k with headroom

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
sc = bpy.context.scene

missing = [n for n in LOBES if n not in bpy.data.objects]
if missing:
    raise SystemExit("missing lobes: %r" % missing)

keep = [bpy.data.objects[n] for n in LOBES]
# record per-lobe stats before touching anything
lobe_stats = {}
for o in keep:
    me = o.data
    me.calc_loop_triangles()
    ws = [o.matrix_world @ v.co for v in me.vertices]
    mn = [min(v[i] for v in ws) for i in range(3)]
    mx = [max(v[i] for v in ws) for i in range(3)]
    lobe_stats[o.name] = {
        "verts": len(me.vertices),
        "tris": len(me.loop_triangles),
        "min": [round(x, 5) for x in mn],
        "max": [round(x, 5) for x in mx],
        "size": [round(mx[i] - mn[i], 5) for i in range(3)],
    }

# delete all other objects (keep the 5 lobes)
for o in list(bpy.data.objects):
    if o not in keep:
        bpy.data.objects.remove(o, do_unlink=True)

# deselect, select lobes, bake world transforms into mesh data
for o in bpy.data.objects:
    o.select_set(False)
for o in keep:
    o.select_set(True)
    mw = o.matrix_world.copy()
    o.data.transform(mw)
    o.matrix_world = Matrix.Identity(4)
bpy.context.view_layer.objects.active = keep[0]

# join -> one object
bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
obj.name = "lung"
obj.data.name = "lung"
me = obj.data
me.calc_loop_triangles()
pre_tris = len(me.loop_triangles)
pre_verts = len(me.vertices)

# world bbox before recenter
xs = [v.co.x for v in me.vertices]
ys = [v.co.y for v in me.vertices]
zs = [v.co.z for v in me.vertices]
bbox_before = {
    "min": [round(min(xs), 5), round(min(ys), 5), round(min(zs), 5)],
    "max": [round(max(xs), 5), round(max(ys), 5), round(max(zs), 5)],
    "size": [round(max(xs) - min(xs), 5), round(max(ys) - min(ys), 5),
             round(max(zs) - min(zs), 5)],
}
# origin: mid-sagittal plane (x=0), geometric centre in Y and Z
origin = Vector((0.0, (min(ys) + max(ys)) / 2.0, (min(zs) + max(zs)) / 2.0))
me.transform(Matrix.Translation(-origin))
me.update()
obj.location = (0, 0, 0)
bpy.context.view_layer.update()

# decimate: join first so the 5 lobes are decimated jointly
ratio = TARGET_TRIS / pre_tris
mod = obj.modifiers.new("Decimate", "DECIMATE")
mod.decimate_type = "COLLAPSE"
mod.ratio = ratio
mod.use_collapse_triangulate = True
bpy.context.view_layer.objects.active = obj
bpy.ops.object.select_all(action="DESELECT")
obj.select_set(True)
bpy.ops.object.modifier_apply(modifier=mod.name)
me = obj.data
me.calc_loop_triangles()
post_tris = len(me.loop_triangles)
post_verts = len(me.vertices)

# materials (exactly two slots)
def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def rgba(hexstr):
    h = hexstr.lstrip("#")
    return tuple(srgb_to_lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4)) + (1.0,)

LEFT_HEX = "#E07A7A"   # anatomical left (+X): warm coral
RIGHT_HEX = "#6FA8DC"  # anatomical right (-X): soft blue

def make_mat(name, hexcol):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = rgba(hexcol)
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = rgba(hexcol)
    bsdf.inputs["Roughness"].default_value = 0.55
    m.use_backface_culling = False
    return m

mat_left = make_mat("LungLeft", LEFT_HEX)
mat_right = make_mat("LungRight", RIGHT_HEX)
me.materials.clear()
me.materials.append(mat_left)
me.materials.append(mat_right)
left_faces = right_faces = 0
for p in me.polygons:
    if p.center.x >= 0:
        p.material_index = 0
        left_faces += 1
    else:
        p.material_index = 1
        right_faces += 1
for p in me.polygons:
    p.use_smooth = True

# verify connected components (should still be 5 lobes)
import bmesh
bm = bmesh.new(); bm.from_mesh(me)
seen = set(); comps = []
for v in bm.verts:
    if v.index in seen:
        continue
    stack = [v]; seen.add(v.index); n = 0
    while stack:
        cur = stack.pop(); n += 1
        for e in cur.link_edges:
            w = e.other_vert(cur)
            if w.index not in seen:
                seen.add(w.index); stack.append(w)
    comps.append(n)
bm.free()
comps.sort(reverse=True)

# final bbox (local == world, origin at 0)
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
bbox_after = {
    "min": [round(min(xs), 5), round(min(ys), 5), round(min(zs), 5)],
    "max": [round(max(xs), 5), round(max(ys), 5), round(max(zs), 5)],
    "size": [round(max(xs) - min(xs), 5), round(max(ys) - min(ys), 5),
             round(max(zs) - min(zs), 5)],
}

# export only this object
bpy.ops.object.select_all(action="DESELECT")
obj.select_set(True)
bpy.context.view_layer.objects.active = obj
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={"MESH"},
    global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
    mesh_smooth_type="FACE", bake_anim=False, path_mode="AUTO",
    embed_textures=False,
)

# ---- render preview (workbench, 800x800, front slightly from viewer's left) ----
sc.render.engine = "BLENDER_WORKBENCH"
shading = sc.display.shading
shading.light = "STUDIO"
shading.color_type = "MATERIAL"
shading.show_shadows = True
shading.show_cavity = True
shading.cavity_type = "BOTH"
shading.show_specular_highlight = True
shading.background_type = "VIEWPORT"
shading.background_color = (0.93, 0.95, 0.97)
sc.display.render_aa = "8"
sc.render.resolution_x = 800
sc.render.resolution_y = 800
sc.render.resolution_percentage = 100
sc.render.film_transparent = False
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGB"
sc.render.filepath = out_png

cam_data = bpy.data.cameras.new("PreviewCam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 0.34
cam = bpy.data.objects.new("PreviewCam", cam_data)
sc.collection.objects.link(cam)
d = Vector((-0.32, -1.0, 0.16)).normalized()
cam.location = d * 1.2
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
sc.camera = cam

bpy.ops.wm.save_as_mainfile(filepath=out_json.replace(".json", ".blend"))
bpy.ops.render.render(write_still=True)

report = {
    "source": src,
    "out_fbx": out_fbx,
    "out_png": out_png,
    "blender": bpy.app.version_string,
    "unit": "metre (Blender scene unit = 1 m)",
    "orientation_blender": "+X = anatomical LEFT, -Y = ANTERIOR (front), +Z = SUPERIOR (up)",
    "origin": "mid-sagittal x=0, y/z = geometric centre of the five-lobe bbox; origin at (0,0,0) after recentering",
    "origin_world_before_recenter": [round(x, 5) for x in origin],
    "source_five_lobes": lobe_stats,
    "source_tris": pre_tris,
    "source_verts": pre_verts,
    "decimate_ratio": round(ratio, 5),
    "final_tris": post_tris,
    "final_verts": post_verts,
    "bbox_before": bbox_before,
    "bbox_after": bbox_after,
    "materials": [
        {"slot": 0, "name": "LungLeft", "hex": LEFT_HEX, "faces": left_faces},
        {"slot": 1, "name": "LungRight", "hex": RIGHT_HEX, "faces": right_faces},
    ],
    "islands": comps,
    "island_count": len(comps),
    "object_name": obj.name,
    "mesh_name": me.name,
}
with open(out_json, "w", encoding="utf-8") as f:
    json.dump(report, f, ensure_ascii=False, indent=1)
print("LUNG_BUILD_DONE", json.dumps({k: report[k] for k in
      ("final_tris", "final_verts", "bbox_after", "island_count", "decimate_ratio")}))
