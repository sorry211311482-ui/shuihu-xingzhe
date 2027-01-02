import bpy as b,os
for n in ['Raider','Toll','Ledger','Forest','Post','Cart','Crate','Jar','Fence','Sabre','Cudgel']:
 b.ops.wm.read_factory_settings(use_empty=True)
 b.ops.import_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Guandao/'+n+'.fbx'))
 obs=b.context.scene.objects
 ms=[o for o in obs if o.type=='MESH']
 assert ms
 if n=='Raider':
  assert len(next(o for o in obs if o.type=='ARMATURE').data.bones)==64
  assert not any(not any(g.weight>0 for g in v.groups) for o in ms for v in o.data.vertices)
  assert all(any(o.name.startswith(k) for o in ms) for k in ['Hat','Mask','Mantle'])
 if n=='Forest':
  for o in ms:
   if o.name.startswith(('Pine','Rock')):assert min(abs((o.matrix_world@v.co).x) for v in o.data.vertices)>5.9,o.name
 print('CHECK',n,len(ms),sum(len(p.vertices)-2 for o in ms for p in o.data.polygons))
