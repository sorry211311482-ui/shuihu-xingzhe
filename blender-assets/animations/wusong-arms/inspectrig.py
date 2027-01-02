import bpy as B
from mathutils import Vector
B.ops.wm.read_factory_settings(use_empty=True)
for item in ['Yanggu/WuSong','Guandao/Cudgel','Guandao/Sabre','Yanggu/ShortDao']:
 B.ops.import_scene.fbx(filepath='unity-prototype/Assets/_Project/Models/'+item+'.fbx',use_anim=False)
 if item.endswith('WuSong'):
  a=next(o for o in B.context.scene.objects if o.type=='ARMATURE')
  print(a.matrix_world)
  for b in a.pose.bones:
   if b.name.split(':')[-1] in ['Head','Hips','RightFoot','RightArm','RightForeArm','RightHand','RightHandMiddle1','RightHandIndex1','RightHandPinky1','RightUpLeg','RightLeg','Spine','Neck']:print(b.name,a.matrix_world@b.head)
 else:
  v=[o.matrix_world@Vector(p) for o in B.context.selected_objects if o.type=='MESH' for p in o.bound_box]
  print(item,[(min(c),max(c)) for c in zip(*v)])
