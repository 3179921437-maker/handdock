"""Probe a Z-Anatomy FBX in Blender (background).

Usage:
  Blender -b --factory-startup --python probe_fbx.py -- <input.fbx> <out.json> [name_filter]
Writes a JSON with per-mesh name / vertex count / triangle count / world bbox.
"""
import bpy, sys, json, math
from mathutils import Vector

argv = sys.argv
argv = argv[argv.index("--") + 1:] if "--" in argv else []
src, out = argv[0], argv[1]
filt = argv[2] if len(argv) > 2 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)

objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
deps = bpy.context.evaluated_depsgraph_get()
items = []
allmin = Vector((1e30, 1e30, 1e30))
allmax = Vector((-1e30, -1e30, -1e30))

for o in objs:
    ev = o.evaluated_get(deps)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    verts = len(me.vertices)
    ws = [o.matrix_world @ v.co for v in me.vertices]
    if ws:
        mn = Vector((min(v.x for v in ws), min(v.y for v in ws), min(v.z for v in ws)))
        mx = Vector((max(v.x for v in ws), max(v.y for v in ws), max(v.z for v in ws)))
    else:
        mn = mx = Vector((0, 0, 0))
    for i in range(3):
        allmin[i] = min(allmin[i], mn[i]); allmax[i] = max(allmax[i], mx[i])
    ev.to_mesh_clear()
    if filt and filt.lower() not in o.name.lower():
        continue
    items.append({
        "name": o.name,
        "verts": verts,
        "tris": tris,
        "min": [round(x, 5) for x in mn],
        "max": [round(x, 5) for x in mx],
        "size": [round(mx[i] - mn[i], 5) for i in range(3)],
        "loc": [round(x, 4) for x in o.matrix_world.translation],
    })

items.sort(key=lambda d: d["name"].lower())
summary = {
    "source": src,
    "blender": bpy.app.version_string,
    "total_meshes": len(objs),
    "total_verts": sum(i["verts"] for i in items),
    "total_tris": sum(i["tris"] for i in items),
    "bbox_min": [round(x, 5) for x in allmin],
    "bbox_max": [round(x, 5) for x in allmax],
    "size": [round(allmax[i] - allmin[i], 5) for i in range(3)],
    "items": items,
}
with open(out, "w", encoding="utf-8") as f:
    json.dump(summary, f, ensure_ascii=False, indent=1)
print("PROBE_DONE", out, "meshes", len(objs), "tris", summary["total_tris"], "size", summary["size"])
