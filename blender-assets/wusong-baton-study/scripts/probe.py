import bpy,math
from mathutils import Vector
from pathlib import Path
D=Path(__file__).resolve().parents[1]
Q=D/'renders'; quick=True
src=(D/'scripts/original_qa.py').read_text()
exec(src[src.index('def studio'):src.index('names =')])
r=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
print('DATA',r.location[:],[(b.name,tuple(round(i,3) for i in b.head_local)) for b in r.data.bones if 'Hand' not in b.name and 'Right' not in b.name],flush=True)
print('DATA',[(o.name,len(o.data.vertices)) for o in bpy.context.scene.objects if o.type=='MESH' and not '.' in o.name],flush=True)
print('DATA',[(i.name,i.filepath) for i in bpy.data.images if i.source=='FILE' and not i.size[0]],flush=True)
sc=studio()
render(sc,'01_base',(0,.08,.9),2,.69)
