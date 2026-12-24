import bpy, sys
from mathutils import Vector, Matrix
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='tools/scale-assets/_src/MuscularSystem100.fbx')
sc=bpy.context.scene
objs=[o for o in sc.objects if o.type=='MESH']
print('mods sample', [(o.name,[m.type for m in o.modifiers]) for o in objs[:5]])
print('shape_keys', sum(1 for o in objs if o.data.shape_keys), 'of', len(objs))
print('parents sample', [(o.name, o.parent.name if o.parent else None) for o in objs[:5]])
print('roots', [(o.name,o.type) for o in sc.objects if o.parent is None][:20])
# raw vs evaluated bbox for two
deps=bpy.context.evaluated_depsgraph_get()
for n in ['Diaphragm','Frontalis muscle.l','Iliotibial tract.l']:
    o=bpy.data.objects[n]
    me=o.data
    ws=[o.matrix_world @ v.co for v in me.vertices]
    print(n,'raw', [round(min(w[i] for w in ws),3) for i in range(3)], [round(max(w[i] for w in ws),3) for i in range(3)], 'loc', tuple(round(x,3) for x in o.location), 'scale', tuple(round(x,3) for x in o.scale), 'rot', tuple(round(x,3) for x in o.rotation_euler), 'parent', o.parent.name if o.parent else None)
    ev=o.evaluated_get(deps); em=ev.to_mesh()
    ws=[ev.matrix_world @ v.co for v in em.vertices]
    print('  eval', [round(min(w[i] for w in ws),3) for i in range(3)], [round(max(w[i] for w in ws),3) for i in range(3)])
    ev.to_mesh_clear()
