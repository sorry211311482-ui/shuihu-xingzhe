import bpy as b,os
from mathutils import Vector
for name in ['Tiger','Scale','Pass']:
 b.ops.wm.read_factory_settings(use_empty=True)
 b.ops.import_scene.fbx(filepath=os.path.abspath(name+'.fbx'))
 obj=list(b.context.scene.objects)
 pts=[o.matrix_world@Vector(v) for o in obj for v in o.bound_box]
 dims=[round(max(a)-min(a),3) for a in zip(*pts)]
 print(name,len(obj),dims)
 if name=='Pass':
  assert len([o for o in obj if o.name.startswith('Walkable')])==3
  assert dims[1]>=66
 elif name=='Scale':assert abs(dims[2]-1.915)<.03
 else:assert 2.7<dims[1]<3.2
