import bpy as B, math, json, csv, os
from mathutils import Vector as V,Quaternion as Q,Matrix
from math import sin,cos,radians,sqrt
B.ops.wm.read_factory_settings(use_empty=True)
sc=B.context.scene;sc.render.fps=60
base='unity-prototype/Assets/_Project/'
B.ops.import_scene.fbx(filepath=base+'Models/Yanggu/WuSong.fbx',use_anim=False)
a=next(o for o in sc.objects if o.type=='ARMATURE')
rig={b.name.split(':')[-1]:b for b in a.pose.bones}
names=['Hips','Spine','Head']+[s+k for s in ['Right','Left'] for k in ['UpLeg','Leg','Foot','Arm','ForeArm','Hand']+['Hand'+f+str(i) for f in ['Index','Middle','Ring','Pinky'] for i in (1,2,3)]]
rest={k:a.matrix_world@b.bone.matrix_local for k,b in rig.items()}
pos={k:m.translation for k,m in rest.items()}
def U(x,y,z):return V((-x,-z,y))
def back(v):return [-v.x,v.z,-v.y]
def angle(yaw,pitch=0,lean=0):return Q((0,0,1),radians(-yaw))@Q((1,0,0),radians(pitch))@Q((0,1,0),radians(lean))
def basis(f,u):
 f=f.normalized();v=f.cross(u).normalized();return Matrix((f,v,f.cross(v))).transposed().to_quaternion()
def solve(s,leg,start,goal,pole):
 l,m,n=[s+i for i in (['UpLeg','Leg','Foot'] if leg else ['Arm','ForeArm','Hand'])]
 ab=pos[m]-pos[l];bc=pos[n]-pos[m];x=ab.length;y=bc.length
 v=goal-start;d=max(abs(x-y)+.001,min(x+y-.001,v.length));v.normalize()
 t=(d*d+x*x-y*y)/(2*d)
 mid=v*t+(pole-v*v.dot(pole)).normalized()*sqrt(max(0,x*x-t*t))
 rot[l]=ab.rotation_difference(mid);rot[m]=bc.rotation_difference(v*d-mid)
 return start+v*d
# Grip centre, weapon yaw and elevation, trunk turn, forward push
knife=(.29,1.09,.23,15,48,8,0)
staff=(.07,1.10,.22,-44,32,9,0)
kg=(.22,1.22,.34,-60,48,5,0)
sg=(.16,1.19,.34,-80,21,10,0)
moves=[
 ('Dao_Diagonal',9,12,18,26,knife,(.48,1.63,.02,84,69,46,-.05),(.04,1.36,.56,-3,1,-27,.14),(-.25,.90,.25,-79,-29,-54,.12)),
 ('Dao_Return',11,14,20,29,knife,(-.24,1.04,.24,-84,-15,-49,-.03),(.09,1.19,.56,4,9,-20,.12),(.56,1.42,.07,95,21,47,.08)),
 ('Dao_Cleave',17,20,28,39,knife,(.18,1.86,-.03,5,121,34,-.055),(.04,1.43,.58,-3,-9,-28,.16),(.02,.86,.4,-12,-54,-37,.13)),
 ('Dao_Parry',7,10,16,23,kg,(.28,1.25,.19,-55,62,26,-.05),(.1,1.32,.51,-12,4,-25,.1),(-.14,1.14,.36,-59,-8,-46,.1)),
 ('Staff_Sweep',14,19,24,35,staff,(.18,1.03,.28,53,19,48,-.055),(.04,1.17,.34,-3,0,-20,.13),(.08,1.08,.36,-95,-6,-51,.1)),
 ('Staff_Return',16,20,27,38,staff,(.22,1.34,.24,-101,8,-43,-.03),(.03,1.18,.34,2,-4,-12,.12),(.03,1.02,.34,50,8,54,.1)),
 ('Staff_Thrust',12,16,23,33,staff,(.16,1.04,-.07,-14,11,43,-.06),(.035,1.19,.52,-4,5,-31,.18),(.03,1.21,.49,-6,4,-30,.17)),
 ('Staff_Parry',9,12,20,29,sg,(.16,1.18,.19,-86,21,34,-.06),(.02,1.31,.44,-8,3,-28,.14),(.01,1.28,.39,-20,0,-38,.13))]
data={'bones':names,'clips':[]}
out=open('timing.csv','w');writer=csv.writer(out);writer.writerow(['clip','startupStart','hitFirst','hitLast','recoveryStart','cancel','last','fps'])
def smooth(x):
 x=min(1,max(0,x));return x*x*(3-2*x)
cursor=1
props=[]
for item in ['Sabre','Cudgel']:
 B.ops.import_scene.fbx(filepath=base+'Models/Guandao/'+item+'.fbx',use_anim=False)
 holder=B.data.objects.new(item+' Grip',None);sc.collection.objects.link(holder)
 for obj in B.context.selected_objects:
  if not obj.parent:obj.parent=holder
 holder.rotation_mode='QUATERNION';props.append(holder)
worst=0
for idx,(name,hit,end,cancel,last,idle,wind,impact,follow) in enumerate(moves):
 clip=dict(name=name,hit=hit,end=end,cancel=cancel,frames=[]);data['clips'].append(clip)
 writer.writerow([name,0,hit,end,end+1,cancel,last,60])
 for label,n in [('start',0),('hit',hit),('recover',end+1),('cancel',cancel)]:sc.timeline_markers.new(name+' '+label,frame=cursor+n)
 for f in range(last+1):
  keys=[(0,idle),(hit*.49,wind),(hit,impact),(end+3,follow),(last,idle if idx%4!=3 else (staff if idx>=4 else knife))]
  for (i,p),(j,q) in zip(keys,keys[1:]):
   if f<=j:break
  z=smooth((f-i)/(j-i))
  x,y,w,yaw,el,turn,push=[u+(v-u)*z for u,v in zip(p,q)]
  ext=smooth(f/hit)-smooth((f-end)/(last-end))
  hip=pos['Hips']+U(-.045*ext,-.075-.035*ext,push)
  rot={'Hips':angle(turn*.48),'Spine':angle(turn,7+push*41,turn*.07),'Head':angle(turn*.14,1)}
  spine=hip+rot['Hips']@(pos['Spine']-pos['Hips'])
  axis=angle(yaw,-el)@U(0,0,1)
  grip=U(x,y,w)
  span=.38-.12*ext if idx==6 else .34
  for _ in range(8):
   for s in (['Right','Left'] if idx>=4 else ['Right']):
    sh=spine+rot['Spine']@(pos[s+'Arm']-pos['Spine'])
    v=grip+(axis*span if s=='Left' else V())-sh
    maximum=(pos[s+'Arm']-pos[s+'ForeArm']).length+(pos[s+'Hand']-pos[s+'ForeArm']).length+.082
    grip-=v.normalized()*max(0,v.length-maximum)
  for ii,holder in enumerate(props):
   holder.location=grip if ii==int(idx>=4) else V((0,0,-20))
   holder.rotation_quaternion=axis.to_track_quat('Z','Y')
   holder.keyframe_insert('location',frame=cursor+f);holder.keyframe_insert('rotation_quaternion',frame=cursor+f)
  for s,h in [('Right',1),('Left',-1)]:
   foot=pos[s+'Foot']+U(h*.046,0,-h*.16+(.108*ext if h<0 else 0))
   if h<0:foot+=U(0,.046*sin(math.pi*ext),0)
   solve(s,True,hip+rot['Hips']@(pos[s+'UpLeg']-pos['Hips']),foot,U(.37*h,0,1))
   rot[s+'Foot']=angle(12*h)
   shoulder=spine+rot['Spine']@(pos[s+'Arm']-pos['Spine'])
   g=grip if h>0 else (grip+axis*(.38-.12*ext if idx==6 else .34) if idx>=4 else U(-.29-.12*ext,1.29-.17*ext,.26-.23*ext))
   wrist=solve(s,False,shoulder,g-(g-shoulder).normalized()*.088,U(.66*h,-1,-.35))
   if h>0 or idx>=4:worst=max(worst,abs((g-wrist).length-.088))
   mid=pos[s+'HandMiddle1']-pos[s+'Hand'];across=pos[s+'HandIndex1']-pos[s+'HandPinky1']
   along=(g-wrist).normalized()
   up=axis if h==1 else (-axis if idx>=4 else U(0,1,0))
   hand=basis(along,up)@basis(mid,across).inverted()
   rot[s+'Hand']=hand
   bend=hand@across.normalized()
   for finger in ['Index','Middle','Ring','Pinky']:
    for r,deg in enumerate((50,121,171),1):rot[s+'Hand'+finger+str(r)]=Q(bend,radians(deg*h))@hand
  if f==0 or f==hit:print(name,f,'grip',back(grip))
  values=[]
  for k in names:
   b=rig[k];parent=b.parent;pr=Q()
   while parent:
    key=parent.name.split(':')[-1]
    if key in rot:pr=rot[key];break
    parent=parent.parent
   q=rest[k].to_quaternion()
   local=q.inverted()@pr.inverted()@rot[k]@q
   if local.dot(b.rotation_quaternion)<0:local.negate()
   b.rotation_mode='QUATERNION';b.rotation_quaternion=local;b.keyframe_insert('rotation_quaternion',frame=cursor+f)
   if k=='Hips':
    b.location=q.inverted()@(hip-pos[k]);b.keyframe_insert('location',frame=cursor+f)
   dq=rot[k];values.extend([dq.x,-dq.z,dq.y,dq.w])
  clip['frames'].append(dict(p=back(hip-pos['Hips']),r=values,g=back(grip),d=back(axis)))
 cursor+=last+1
out.close();print('max reach residual m',worst)
sc.frame_end=cursor-1;sc.frame_set(1)
a.animation_data.action.name='WuSong_Arms_60fps'
B.ops.file.pack_all()
B.ops.wm.save_as_mainfile(filepath=os.path.abspath('WuSong-Arms.blend'))
json.dump(data,open(base+'Resources/Arms.json','w'),separators=(',',':'))
