import bpy as b,os
b.ops.wm.read_factory_settings(use_empty=True)
b.ops.import_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Yanggu/WuDa.fbx'))
objs=b.context.scene.objects
arm=next(o for o in objs if o.type=='ARMATURE')
meshes=[o for o in objs if o.type=='MESH']
keys=[k.name for o in meshes if o.data.shape_keys for k in o.data.shape_keys.key_blocks]
print(len(arm.data.bones),keys, 'unweighted',sum(not any(g.weight>0 for g in v.groups) for o in meshes for v in o.data.vertices))
assert len(arm.data.bones)==64 and any('Speak' in k for k in keys)
