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
for name,i,label,angle in [('Idle',1,'front',0),('Idle',1,'back',math.pi),('Idle',1,'side',-math.pi/2),('Idle',1,'threequarter',-.61),('Breathe',31,'face',.12),('Walk',9,'step',.78),('Walk',17,'stride',-1.2),('Idle',1,'grip',-1.1)]:
    play(name,i)
    center=(0,.08,.90);size=2.04
    if label=='face':
        eye=r.matrix_world@r.pose.bones['mixamorig:LeftEye'].head;center=(eye.x-.03,.068,eye.z-.012);size=.413
    if label=='grip':center=bpy.data.objects['Socket_RightGrip'].matrix_world.translation;size=.28
    print('DATA',label,bpy.data.objects['Socket_RightGrip'].matrix_world.translation,bpy.data.shape_keys[0].key_blocks[1].value,flush=True)
    render(sc,'game_'+label,center,size,angle)
import json
g=bpy.data.objects['Socket_RightGrip']
body=bpy.data.objects['wusong_Body']
bad=sum(abs(sum(w.weight for w in v.groups)-1)>.001 for v in body.data.vertices)
print('DATA','bad body weights',bad,flush=True)
measures={}
for name,duration in [('Walk',32),('Idle',180),('Breathe',120)]:
    errors=[];heights=[];morph=[]
    for i in range(duration+1):
        play(name,i)
        dg=bpy.context.evaluated_depsgraph_get()
        m=(r.matrix_world@r.pose.bones[g.parent_bone].matrix).inverted()@g.matrix_world
        if not i:m0=m.copy()
        errors.append((m.translation-m0.translation).length)
        morph.append(bpy.data.shape_keys[0].key_blocks[1].value)
        if name=='Walk':
            heights.append(min((o.matrix_world@v.co).z for o in sc.objects if o.name.startswith('Stacked sole') for v in o.evaluated_get(dg).data.vertices))
    measures[name]=dict(frames=duration+1,grip_mm=max(errors)*1000,flutter=[min(morph),max(morph)],ground_mm=[round(x*1000,2) for x in heights])
    assert max(errors)<.0001 and max(morph)-min(morph)>.1
print('DATA',measures,flush=True)
(D/'qa/metrics.json').write_text(json.dumps(measures,indent=2))
