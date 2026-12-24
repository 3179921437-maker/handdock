"""Re-import an exported FBX and report what Unity will actually see.

Run: Blender -b --factory-startup --python verify_fbx.py -- <in.fbx> <out.json>
"""
import bpy, sys, json
from mathutils import Vector

argv = sys.argv
argv = argv[argv.index("--") + 1:] if "--" in argv else []
src, out = argv[0], argv[1]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
objs = list(bpy.context.scene.objects)
meshes = [o for o in objs if o.type == "MESH"]

def r(v, n=5):
    return [round(x, n) for x in v]

items = []
allmin = Vector((1e30, 1e30, 1e30)); allmax = Vector((-1e30, -1e30, -1e30))
for o in meshes:
    me = o.data
    me.calc_loop_triangles()
    ws = [o.matrix_world @ v.co for v in me.vertices]
    mn = Vector((min(v.x for v in ws), min(v.y for v in ws), min(v.z for v in ws)))
    mx = Vector((max(v.x for v in ws), max(v.y for v in ws), max(v.z for v in ws)))
    for i in range(3):
        allmin[i] = min(allmin[i], mn[i]); allmax[i] = max(allmax[i], mx[i])
    items.append({
        "name": o.name, "parent": o.parent.name if o.parent else None,
        "verts": len(me.vertices), "tris": len(me.loop_triangles),
        "min": r(mn), "max": r(mx), "size": r(mx - mn),
        "location": r(o.location), "rotation_euler": r(o.rotation_euler),
        "scale": r(o.scale),
        "materials": [s.material.name if s.material else None for s in o.material_slots],
        "faces_by_material": {str(i): sum(1 for p in me.polygons if p.material_index == i)
                             for i in range(len(o.material_slots))},
    })

summary = {
    "file": src,
    "objects_total": len(objs),
    "object_types": sorted(set(o.type for o in objs)),
    "mesh_count": len(meshes),
    "total_verts": sum(i["verts"] for i in items),
    "total_tris": sum(i["tris"] for i in items),
    "bbox_min": r(allmin), "bbox_max": r(allmax), "size": r(allmax - allmin),
    "items": items,
}
with open(out, "w", encoding="utf-8") as f:
    json.dump(summary, f, ensure_ascii=False, indent=1)
print("VERIFY_DONE", json.dumps({k: summary[k] for k in
      ("objects_total", "object_types", "mesh_count", "total_verts", "total_tris", "size")}))
for i in items:
    print("OBJ", i["name"], "verts", i["verts"], "tris", i["tris"], "loc", i["location"],
          "rot", i["rotation_euler"], "scale", i["scale"], "mats", i["materials"],
          "faces_by_mat", i["faces_by_material"])
