import bpy,math,sys
from mathutils import Vector
from pathlib import Path
D=Path(__file__).resolve().parents[1];Q=D/'renders';quick=sys.argv[-1]!='high'
src=(D/'scripts/original_qa.py').read_text()
exec(src[src.index('def studio'):src.index('names =')])
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;sc.render.fps=30
bpy.ops.import_scene.gltf(filepath=str(D/'WuSong.glb'))
r=next(o for o in sc.objects if o.type=='ARMATURE')
print('DATA',[(a.name,a.frame_range[:]) for a in bpy.data.actions][:9],list(r.animation_data.nla_tracks.keys()),flush=True)
print('DATA',len(r.data.bones),sum(len(o.data.loop_triangles) for o in sc.objects if o.type=='MESH'),flush=True)
assert all(i.size[0] for i in bpy.data.images if i.source=='FILE')
print('DATA',bpy.data.objects['Socket_RightGrip'].parent_bone,flush=True)
def play(name,i):
    for ob in [r,*bpy.data.shape_keys]:
        ad=ob.animation_data
        if not ad:continue
        ad.action=None
        for t in ad.nla_tracks:t.mute=t.name!=name
    sc.frame_set(i);bpy.context.view_layer.update()
studio()
Q=D/'qa/frames'
sc.cycles.samples=4
for i in range(32):
    play('Walk',i)
    render(sc,'%03d'%i,(0,.08,.9),2.08,-.91)
