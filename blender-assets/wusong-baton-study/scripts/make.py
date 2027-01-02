import bpy,math
from mathutils import Vector
from pathlib import Path
D=Path(__file__).resolve().parents[1]
Q=D/'renders'; quick=True
src=(D/'scripts/original_qa.py').read_text()
exec(src[src.index('def studio'):src.index('names =')])
r=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
import sys,json
from mathutils import Quaternion
from math import pi,cos,sin
phase=sys.argv[-1]
O=bpy.data.objects
sc=bpy.context.scene
sc.render.fps=30
def bone(k):return r.pose.bones['mixamorig:'+k]
def update():bpy.context.view_layer.update()
def attach(o,k,point):
    o.parent=r;o.parent_type='BONE';o.parent_bone=bone(k).name
    update()
    m=o.matrix_world.copy();m.identity();m.translation=point;o.matrix_world=m
    update()
for v in O['wusong_Body'].data.vertices:
    x,y,z=O['wusong_Body'].matrix_world@v.co
    if y>.105 and 1.31<z<1.54 and abs(x)<.212:
        w=min(1,(y-.105)/.036,(1.54-z)/.045,(z-1.31)/.04,abs(x)/.062)
        v.co.z-=.054*w
        v.co.y-=.029*w
r['Flutter']=0.
moving=[]
for o in list(sc.objects):
    if o.name.startswith(('Temple lock','Sash end','Band tails','Cross collar','Hem piping')):
        o.shape_key_add(name='Basis')
        key=o.shape_key_add(name='Follow')
        key.slider_min=-1
        zs=[v.co.z for v in key.data]
        for v in key.data:
            t=(max(zs)-v.co.z)/(max(zs)-min(zs))
            if o.name.startswith(('Cross collar','Hem piping')):
                z=(o.matrix_world@v.co).z
                v.co+=Vector((.012,-.007,.001))*min(1,max(0,(.90-z)/.14))**2
                continue
            v.co+=Vector((.002,.005,0) if 'Temple' in o.name else (-.024,-.018,.004) if 'Sash' in o.name else (.017,.024,.002))*t**2
        d=key.driver_add('value').driver
        d.type='AVERAGE';var=d.variables.new();var.targets[0].id=r;var.targets[0].data_path='["Flutter"]'
        moving.append(o)
# Extra tapered strands on the outer ridges, master only
hair=bpy.data.curves.new('Silk strands','CURVE');hair.dimensions='3D';hair.bevel_depth=.00062;hair.bevel_resolution=1
h=O.new('Groom • fine strands',hair);sc.collection.objects.link(h)
mat=bpy.data.materials.new('Chestnut');mat.use_nodes=True
bs=next(x for x in mat.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
bs.inputs['Base Color'].default_value=(.036,.019,.012,1);bs.inputs['Roughness'].default_value=.54
hair.materials.append(mat)
for o in list(sc.objects):
    if not o.name.startswith('Swept hair'):continue
    for idx in (0,2,4):
        spl=hair.splines.new('NURBS');spl.points.add(9)
        for i,v in enumerate(spl.points):
            ring=[o.matrix_world@x.co for x in o.data.vertices[i*5:i*5+5]]
            ctr=sum(ring,Vector())/5
            v.co=(*(ctr+(ring[idx]-ctr)*1.13),1)
            v.radius=.18+.82*sin(pi*i/9)
        spl.use_endpoint_u=True
attach(h,'Head',Vector())
if phase=='hair':
    r['Flutter']=.65;update()
    render(studio(),'02_groom',(0,.11,1.59),.55,2.48)
    sys.exit(0)
def aim(k,v):
    b=bone(k);q=(b.tail-b.head).rotation_difference(Vector(v))
    m=q.to_matrix().to_4x4()@b.matrix;m.translation=b.head;b.matrix=m;update()
def rotate(k,x,y=0,z=0):
    b=bone(k);a=b.bone.matrix_local.to_quaternion()
    b.rotation_mode='QUATERNION'
    b.rotation_quaternion=a.inverted()@Quaternion((1,0,0),x)@Quaternion((0,1,0),y)@Quaternion((0,0,1),z)@a
    update()
for b in r.pose.bones:b.rotation_mode='QUATERNION'
hand='RightHand'
axis=(bone(hand+'Index1').head-bone(hand+'Pinky1').head).normalized()
direction=(bone(hand+'Middle1').head-bone(hand).head).normalized()
inward=axis.cross(direction).normalized()
center=bone(hand+'Middle1').head+inward*.029-direction*.002
for f in ('Index','Middle','Ring','Pinky'):
    for j,deg in enumerate((34,102,172) if f=='Pinky' else (48,121,186) if f=='Index' else (57,132,198)):
        a=math.radians(deg)
        aim(hand+f+str(j+1),direction*cos(a)+inward*sin(a))
for j,pt in enumerate([center+axis*.055+inward*.014-direction*.018,center+axis*.036+inward*.026,center+axis*.008+inward*.024]):
    k=hand+'Thumb'+str(j+1);aim(k,pt-bone(k).head)
grip=O.new('Socket_RightGrip',None);sc.collection.objects.link(grip);grip.empty_display_size=.035
attach(grip,hand,r.matrix_world@center)
m=axis.to_track_quat('Z','Y').to_matrix().to_4x4();m.translation=r.matrix_world@center;grip.matrix_world=m
def material(name,c,metal):
    a=bpy.data.materials.new(name);a.use_nodes=True
    p=next(x for x in a.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*c,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=.46
    return a
wood=material('Oiled ash',(.123,.042,.012),0);brass=material('Patinated bronze',(.38,.19,.056),.84)
for i,(z,l,rad) in enumerate([(.112,.447,.014),(-.105,.021,.018),(.327,.02,.018),(.068,.009,.017),(-.066,.009,.017)]):
    bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=rad,depth=l)
    obj=bpy.context.object;obj.name='Baton' if not i else 'Bronze ferrule'
    obj.parent=grip;obj.location=(0,0,z);obj.data.materials.append(brass if i else wood)
    mod=obj.modifiers.new('Soft rim','BEVEL');mod.width=.0015;mod.segments=2
    bpy.ops.object.modifier_apply(modifier=mod.name)
update()
if phase=='hand':
    print('DATA',grip.matrix_world.translation,axis,inward,flush=True)
    scene=studio();scene.camera.data.clip_start=4.84;render(scene,'03_palm',grip.matrix_world.translation,.31,2.04)
    sys.exit(0)
r.animation_data_create()
actions={}
for name,duration in [('Breathe',120),('Idle',180),('Walk',32)]:
    ac=bpy.data.actions.new(name);ac.use_fake_user=True;r.animation_data.action=ac
    actions[name]=ac
    walk=name=='Walk'
    for i in range(0,duration+1,1 if walk else 6):
        t=i*2*pi/duration
        breath=sin(t) if name=='Breathe' else sin(t*2)
        sway=0 if name=='Breathe' else sin(t)
        r['Flutter']=.42*sin(t-.8)+.19*sin(2*t-.5) if walk else .14*sin(2*t-.8)
        r.keyframe_insert(data_path='["Flutter"]',frame=i+1)
        b=bone('Hips');b.location=b.bone.matrix_local.to_quaternion().inverted()@Vector((-.024*sway if walk else .013*sway,0,-.026-.014*cos(2*t) if walk else .003*breath))
        b.keyframe_insert(data_path='location',frame=i+1)
        rotate('Hips',0,.015*sway,-.06*cos(t) if walk else .021*sway)
        rotate('Spine',.026 if walk else .003,0,.055*cos(t) if walk else 0)
        rotate('Spine2',-.024*breath,.016*sway,.076*cos(t) if walk else .028*sway)
        rotate('Head',.017*breath,0,-.069*cos(t) if walk else .16*sway)
        for s,p in ((1,'Left'),(-1,'Right')):
            u=t if s==1 else t+pi
            lift=max(0,-sin(u))**1.5 if walk else 0
            swing=cos(u) if walk else 0
            a=-.29*swing-.115-.38*lift if walk else 0
            bend=.23+.54*lift if walk else 0
            rotate(p+'UpLeg',a,s*.035 if walk else 0)
            rotate(p+'Leg',bend)
            if walk:
                # Two-link sagittal solver, linear stance travel and smooth toe clearance.
                hip=bone(p+'UpLeg')
                knee=bone(p+'Leg')
                L,M=hip.length,knee.length
                f=(u%(2*pi))/pi
                travel=(2*f-1) if f<=1 else cos((f-1)*pi)
                ankle=Vector((s*.145,-.004+.215*travel,-.73092+.074*lift))
                ray=ankle-hip.head
                alpha=math.acos(min(1,(L*L+ray.length_squared-M*M)/(2*L*ray.length)))
                forward=ray.normalized()
                perp=Vector((0,-1,0));perp=(perp-forward*forward.dot(perp)).normalized()
                aim(p+'UpLeg',forward*cos(alpha)+perp*sin(alpha))
                aim(p+'Leg',ankle-knee.head)
            foot=bone(p+'Foot');m=foot.bone.matrix_local.copy();m.translation=foot.head;foot.matrix=m;update()
            rotate(p+'Arm',.31*swing+.04,s*(.35+.022*breath),0)
            rotate(p+'ForeArm',-.29-.13*lift if walk else -.28+.04*sway,0,0)
        for b in r.pose.bones:
            b.keyframe_insert(data_path='rotation_quaternion',frame=i+1)
    print('DATA',name,ac.frame_range[:],flush=True)
def play(k,i):
    r.animation_data.action=actions[k];sc.frame_end=int(actions[k].frame_range[1]);sc.frame_set(i);update()
play('Idle',1)
if phase=='test':
    studio()
    render(sc,'02_check',(0,.11,1.59),.55,2.48)
    render(sc,'04_idle',(0,.08,.90),2.05,.13)
    for i in (1,9,17,25):
        play('Walk',i)
        render(sc,'04_walk'+str(i),(0,.08,.90),2.05,-1.12)
    sys.exit(0)
# Controls live in source only. Activate per chain via Influence.
controls=[]
for p in ['Left','Right']:
    for k in ['ForeArm','Leg']:
        b=bone(p+k)
        target=O.new('IK_'+p+k,None);sc.collection.objects.link(target)
        target.location=r.matrix_world@b.tail;target.empty_display_type='CUBE';target.empty_display_size=.048
        c=b.constraints.new('IK');c.chain_count=2;c.use_stretch=False;c.influence=0;c.target=target
        controls.append(target)
        update()
        old=b.tail.copy();target.location.y-=.035;c.influence=1;update()
        print('DATA',target.name,(b.tail-old).length,flush=True)
        assert (b.tail-old).length>.005
        c.influence=0;target.location.y+=.035;update()
bpy.ops.object.select_all(action='DESELECT');r.select_set(True);bpy.context.view_layer.objects.active=r
sc.render.fps=30;sc.frame_start=1
bpy.context.preferences.filepaths.save_version=0
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(D/'blend/WuSong.blend'),compress=True)
for o in controls+[h]:O.remove(o,do_unlink=True)
for b in r.pose.bones:
    for c in list(b.constraints):b.constraints.remove(c)
for o in moving:o.data.shape_keys.animation_data_clear();o.data.shape_keys.key_blocks[1].value=0
bpy.ops.export_scene.gltf(filepath=str(D/'qa/raw.glb'),export_format='GLB',export_animations=True,export_animation_mode='ACTIONS',export_force_sampling=True,export_frame_range=False,export_morph=True,export_morph_normal=False,export_extras=True)
