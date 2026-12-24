"""Build Unity-ready body.fbx from Z-Anatomy MuscularSystem100.fbx (whole-body muscles).

Run:
  Blender -b --factory-startup --python tools/scale-assets/build_body.py -- \
      <MuscularSystem100.fbx> <out body.fbx> <report.json> <preview.png> [mode]

mode: "decimate" (default) or "remesh" (voxel-union then decimate)
"""
import bpy, sys, json, time
from mathutils import Vector, Matrix

argv = sys.argv
argv = argv[argv.index("--") + 1:] if "--" in argv else []
src, out_fbx, out_json, out_png = argv[:4]
mode = argv[4] if len(argv) > 4 else "decimate"
TARGET_TRIS = 28000

t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
sc = bpy.context.scene
print("IMPORT_SECONDS", round(time.time() - t0, 1))

meshes = [o for o in sc.objects if o.type == "MESH"]
dropped_zero = []
keep = []
for o in meshes:
    o.data.calc_loop_triangles()
    if len(o.data.loop_triangles) == 0:
        dropped_zero.append(o.name)
    else:
        keep.append(o)
print("MESHES", len(meshes), "with tris", len(keep), "zero-tri dropped", dropped_zero)

pre_verts = sum(len(o.data.vertices) for o in keep)
pre_tris = sum(len(o.data.loop_triangles) for o in keep)

# capture the imported world transforms BEFORE deleting the parent rig/empties:
# deleting a parent would change a child's matrix_world (muscle meshes are parented
# to helper empties in this FBX; the visceral lobes are not).
world_before = {o.name: o.matrix_world.copy() for o in keep}

# delete zero-triangle helper planes and every non-mesh object
for o in list(bpy.data.objects):
    if o not in keep:
        bpy.data.objects.remove(o, do_unlink=True)

# restore the captured world transforms, then bake them into mesh data before joining
shared = [o.name for o in keep if o.data.users > 1]
print("SHARED_MESH_OBJECTS", len(shared), shared[:8])
for o in keep:
    o.parent = None
    o.matrix_world = world_before[o.name]
    # left/right mirrored muscles SHARE one mesh datablock (different negative scales
    # and rotations). Transform a private copy or the same vertices get baked twice.
    if o.data.users > 1:
        o.data = o.data.copy()
    o.data.transform(o.matrix_world.copy())
    o.matrix_world = Matrix.Identity(4)

bpy.ops.object.select_all(action="DESELECT")
for o in keep:
    o.select_set(True)
bpy.context.view_layer.objects.active = keep[0]
t_join = time.time()
bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
print("JOIN_SECONDS", round(time.time() - t_join, 1))
obj.name = "body"
obj.data.name = "body"
me = obj.data
me.calc_loop_triangles()
joined_tris = len(me.loop_triangles)
joined_verts = len(me.vertices)

xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
bbox0 = {
    "min": [round(min(xs), 5), round(min(ys), 5), round(min(zs), 5)],
    "max": [round(max(xs), 5), round(max(ys), 5), round(max(zs), 5)],
    "size": [round(max(xs) - min(xs), 5), round(max(ys) - min(ys), 5), round(max(zs) - min(zs), 5)],
}

# origin: on the ground between the feet: x=0 (mid-sagittal), y=bbox centre, z=bbox min
origin = Vector((0.0, (min(ys) + max(ys)) / 2.0, min(zs)))
me.transform(Matrix.Translation(-origin))
me.update()
obj.location = (0, 0, 0)
bpy.context.view_layer.update()

if mode == "remesh":
    # unify 686 disjoint muscle shells into one watertight surface, then simplify
    sc.render.engine = "BLENDER_WORKBENCH"
    obj.data.remesh_voxel_size = 0.004  # 4 mm
    obj.data.remesh_voxel_adaptivity = 0.0
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    t_rem = time.time()
    bpy.ops.object.voxel_remesh()
    print("VOXEL_REMESH_SECONDS", round(time.time() - t_rem, 1))
    me = obj.data
    me.calc_loop_triangles()
    print("AFTER_REMESH_TRIS", len(me.loop_triangles))

me.calc_loop_triangles()
pre_dec_tris = len(me.loop_triangles)
ratio = TARGET_TRIS / pre_dec_tris
mod = obj.modifiers.new("Decimate", "DECIMATE")
mod.decimate_type = "COLLAPSE"
mod.ratio = ratio
mod.use_collapse_triangulate = True
bpy.ops.object.select_all(action="DESELECT")
obj.select_set(True)
bpy.context.view_layer.objects.active = obj
t_dec = time.time()
bpy.ops.object.modifier_apply(modifier=mod.name)
print("DECIMATE_SECONDS", round(time.time() - t_dec, 1))
me = obj.data
me.calc_loop_triangles()
post_tris = len(me.loop_triangles)
post_verts = len(me.vertices)

# single neutral material
m = bpy.data.materials.new("BodyMuscle")
m.use_nodes = True
def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
def rgba(h):
    h = h.lstrip("#")
    return tuple(srgb_to_lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4)) + (1.0,)
BODY_HEX = "#D8C7B5"
m.diffuse_color = rgba(BODY_HEX)
bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Base Color"].default_value = rgba(BODY_HEX)
bsdf.inputs["Roughness"].default_value = 0.6
me.materials.clear()
me.materials.append(m)
for p in me.polygons:
    p.material_index = 0
    p.use_smooth = True

# final bbox
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
bbox1 = {
    "min": [round(min(xs), 5), round(min(ys), 5), round(min(zs), 5)],
    "max": [round(max(xs), 5), round(max(ys), 5), round(max(zs), 5)],
    "size": [round(max(xs) - min(xs), 5), round(max(ys) - min(ys), 5), round(max(zs) - min(zs), 5)],
}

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

# ---- preview ----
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
cam_data.ortho_scale = 1.95
cam = bpy.data.objects.new("PreviewCam", cam_data)
sc.collection.objects.link(cam)
target = Vector((0.0, 0.0, bbox1["size"][2] * 0.5))
d = Vector((-0.30, -1.0, 0.05)).normalized()
cam.location = target + d * 4.0
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
sc.camera = cam

bpy.ops.wm.save_as_mainfile(filepath=out_json.replace(".json", ".blend"))
bpy.ops.render.render(write_still=True)

report = {
    "source": src,
    "mode": mode,
    "blender": bpy.app.version_string,
    "source_meshes_with_tris": len(keep),
    "source_meshes_total": len(meshes),
    "dropped_zero_tri_meshes": dropped_zero,
    "source_verts": pre_verts,
    "source_tris": pre_tris,
    "joined_tris": joined_tris,
    "joined_verts": joined_verts,
    "pre_decimate_tris": pre_dec_tris,
    "decimate_ratio": round(ratio, 6),
    "final_tris": post_tris,
    "final_verts": post_verts,
    "bbox_before_recenter": bbox0,
    "bbox_after": bbox1,
    "origin": "ground plane between the feet: x=0 mid-sagittal, y=bbox depth centre, z=bbox min (translated to 0)",
    "orientation_blender": "+X = anatomical LEFT, -Y = ANTERIOR (front), +Z = SUPERIOR (up)",
    "material": {"name": "BodyMuscle", "hex": BODY_HEX},
    "object_name": obj.name,
    "mesh_name": me.name,
    "seconds": round(time.time() - t0, 1),
}
with open(out_json, "w", encoding="utf-8") as f:
    json.dump(report, f, ensure_ascii=False, indent=1)
print("BODY_BUILD_DONE", json.dumps({k: report[k] for k in
      ("final_tris", "final_verts", "bbox_after", "mode", "seconds")}))
