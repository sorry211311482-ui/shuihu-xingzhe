import bpy as b,os,math
from mathutils import Vector
for name in ['Carry','Bowl0','Bowl1','Bowl2','Yanggu']:
 b.ops.wm.read_factory_settings(use_empty=True)
 b.ops.import_scene.fbx(filepath=os.path.abspath(name+'.fbx'))
 objs=list(b.context.scene.objects)
 print(name,[o.name for o in objs],list(objs[0].dimensions))
 if name!='Yanggu':
  assert len(objs)==1 and (2.04<max(objs[0].dimensions)<2.08 if name=='Carry' else abs(max(objs[0].dimensions)-.226)<.001)
  continue
 assert len(objs)==11
 for o in objs:
  if o.name=='Ground':continue
  for f in o.data.polygons:
   ps=[o.matrix_world@o.data.vertices[i].co for i in f.vertices]
   def gap(a):
    return max(0,min(a),-max(a))
   x,y,z=zip(*ps)
   if min(z)>3:continue
   assert math.hypot(gap(x),gap(y))>8.4,(o.name,ps[:2])
 print('Clear radius 8.4 up to height 3m')
 for x,y in [(0,-j/10) for j in range(80,293)]+[(-j/10,-29.2) for j in range(1,59)]+[(-j/10,-28.1) for j in range(58,99)]:
  for dx in [-.32,0,.32]:
   for dy in [-.32,0,.32]:
    hit,pt,no,index,obj,matrix=b.context.scene.ray_cast(b.context.evaluated_depsgraph_get(),Vector((x+dx,y+dy,1.88)),Vector((0,0,-1)),distance=1.82)
    assert not hit,(obj.name,pt)
 print('Road and house path vertical probes passed')
