import bpy as b,bmesh,random,os
from mathutils import Vector as V
from math import *
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
R=random.Random(42).uniform
mats={}
def mat(col):
 if col not in mats:
  m=b.data.materials.new(col);m.diffuse_color=tuple((x/255)**2.2 for x in bytes.fromhex(col))+(1,);m.use_nodes=True;m.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value=m.diffuse_color;mats[col]=m
 return mats[col]
wood='603F31'; red='D44322'; ivory='FFE5AC'; ink='242934'; gold='EF923A'
def shape(n,p,d,c,k=0,q=None):
 a=bmesh.new()
 if k==0:bmesh.ops.create_cube(a,size=1)
 elif k==1:bmesh.ops.create_icosphere(a,subdivisions=2,radius=.5)
 else:bmesh.ops.create_cone(a,cap_ends=True,segments=10,radius1=.5,radius2=.04 if k==2 else .5,depth=1)
 me=b.data.meshes.new(n);a.to_mesh(me);a.free();o=b.data.objects.new(n,me);g.objects.link(o);o.location=p;o.scale=d;me.materials.append(mat(c))
 if q:o.rotation_euler=q.to_euler()
 return o
def line(n,p,t,w,c,k=3):
 v=V(t)-V(p);return shape(n,(V(t)+V(p))/2,(w,w,v.length),c,k,v.to_track_quat('Z','Y'))
def group(n):
 global g
 g=b.data.collections.new(n);s.collection.children.link(g)
def export(n):
 for o in list(b.context.selected_objects):o.select_set(False)
 for o in g.objects:o.select_set(True)
 b.context.view_layer.update()
 assert b.ops.export_scene.fbx(filepath=os.path.abspath(n+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)=={'FINISHED'}
group('Pass')
def h(y):return min(4,max(0,(y-22)*.25))
for i,(y,l,z) in enumerate([(8,28,0),(30,16,2),(50,24,4)]):
 o=shape('Walkable'+str(i),(0,y,z-.5),(36,hypot(l,4) if i==1 else l,1),'979366' if i<2 else '738683')
 if i==1:o.rotation_euler.x=atan(.25);o.location.z-=.5/cos(o.rotation_euler.x)-.5
main=[(0,-4),(0,3),(2,9),(0,15),(0,18),(4,20),(6,22),(4,28),(-3,34),(0,38),(0,43)]
side=[(0,3),(-6,5),(-10,10),(-7,14),(0,15)]
def road(path,w,c):
 vertices=[];faces=[]
 for i,(x,y) in enumerate(path):
  d=(V(path[min(i+1,len(path)-1)])-V(path[max(i-1,0)])).normalized()
  if y in (22,38):d=V((0,1))
  for k in [-w/2,w/2]:
   a=y-k*d.x;vertices.append((x+k*d.y,a,h(a)+(.017 if path==main else .009)))
  if i:faces.append((2*i-2,2*i-1,2*i+1,2*i))
 me=b.data.meshes.new('Trail');me.from_pydata(vertices,[],faces);me.materials.append(mat(c));g.objects.link(b.data.objects.new('Trail',me))
road(main,3.6,'D3B384');road(side,2.4,'BCA476');road([(-12,-5),(-14,6),(-13,13),(-10,17),(-9,22)],3,'518E95')
line('Fallen',(-6,8,.5),(-2,6,.42),.86,wood)
shape('Pack',(-8.6,11,.28),(.82,.64,.52),red,1)
for x in [-9.2,-9.5]:line('Track',(x,10,.04),(x+.5,10.9,.04),.065,wood)
for x in [-6,-3,0,3]:
 for y in [17,21]:shape('Post',(x,y,1.65),(.24,.24,3.3),wood)
shape('Wall',(-1.5,21,1.6),(9,.2,3.2),ivory)
shape('Gable',(-6,19,1.6),(.2,4,3.2),wood)
for j in [-1,1]:
 for i in range(6):
  shape('Tile',(-1.5,19+j*(i+.5)*.54,4.6-i*.27),(10.6,.69,.22),'343D45').rotation_euler.x=-j*.44
 shape('Beam',(-1.5,19+2*j,3.05),(10,.36,.32),wood)
for x in [-4.5,1.5]:
 shape('Table',(x,19,.8),(1.55,1,.12),wood)
 shape('Base',(x,19,.4),(.6,.5,.8),wood)
 for i in range(3):shape('Bowl',(x+.35*i-.35,19,.93),(.25,.25,.17),ivory,1)
 shape('Lamp',(x,16.8,2.6),(.55,.55,.78),red,1)
line('Pole',(1,15,0),(1,15,6),.14,wood)
line('Rail',(.75,15,5.8),(2.95,15,5.8),.1,wood)
shape('Flag',(2,15,4.47),(1.56,.06,2.6),red)
for z in (3.35,5.55):shape('Trim',(2,14.96,z),(1.55,.03,.06),ivory)
for x in [5.8,7.2]:shape('Post',(x,29,h(29)+1),(.12,.14,2.5),wood)
shape('Notice',(6.5,29,3.28),(1.68,.16,1.15),wood)
shape('Edict',(6.5,28.9,3.28),(1.28,.05,.91),ivory)
for j in range(7):shape('Print',(6.15+j*.12,28.86,3.3),(.035,.02,R(.35,.72)),ink)
shape('Bluestone',(-4,42,4.31),(4,2.6,1.2),'49607A',1)
def dist(p,a,t):
 v=V(t)-V(a);r=V(p)-V(a);return (r-v*max(0,min(1,r.dot(v)/v.length_squared))).length
for i in range(410):
 x,y=R(-17,17),R(-5,61)
 if min(dist((x,y),a,t) for path in [main,side] for a,t in zip(path,path[1:]))<3.7 or hypot(x,y-50)<10.9 or (-11<x<9 and 12<y<23) or (4<x<9 and 26<y<31) or (abs(x)<3 and y<16) or (-15<x<-11 and y<18):continue
 z=h(y);r=R(.7,1.5)
 if i%3==0:
  shape('Crag',(x,y,z),(3*r,2.8*r,4*r),'596967',1);continue
 line('Pine',(x,y,z-.6),(x,y,z+4*r),.31*r,wood)
 for j in range(3):
  w=(3.15-j*.62)*r;shape('Crown',(x,y,z+(3+j)*r),(w,w,3.4*r),(['244346','31595A','45736A'] if y>25 else ['384F39','566C3E','82904A'])[j],2)
export('Pass')
group('Tiger')
def ball(n,p,d,c):shape(n,p,d,c,1)
ball('Ribs',(0,0,.78),(.63,1.48,.66),gold)
ball('Chest',(0,-.42,.78),(.7,.68,.76),gold)
ball('Head',(0,-.89,.83),(.65,.58,.59),gold)
for j in [-1,1]:
 ball('Ear',(.22*j,-.8,1.08),(.17,.12,.21),ink)
 ball('Jowl',(.1*j,-1.14,.76),(.26,.18,.22),ivory)
 ball('Eye',(.155*j,-1.133,.91),(.082,.055,.061),ink)
 line('Brow',(.09*j,-1.16,.95),(.22*j,-1.075,1.01),.055,ivory)
 for i in range(6):line('Stripe',(.1*j,-.56+i*.21,1.1),(.35*j,-.47+i*.2,.75),.107,ink,2)
 for y in [-.48,.48]:
  x=.21*j;f=y+j*.11;u=(x,f,.72);v=(x,f+(.14 if y<0 else -.17),.42);t=(x,f+(.02 if y<0 else .14),.17)
  ball('Haunch',u,(.33,.45,.62),gold);line('Upper',u,v,.25,gold);line('Shin',v,t,.16,gold);ball('Paw',(x,t[1]-.05,.1),(.21,.32,.21),ivory)
ball('Nose',(0,-1.22,.83),(.14,.075,.085),ink)
p=(0,.58,.86)
for i in range(1,13):
 t=(.005*i*i,.58+.085*i,.86-.54*sin(i*.213));line('Tail',p,t,.095,ink if i%3==0 else gold);p=t
export('Tiger')
for o in g.objects:o.location+=V((0,53,4))
group('Scale')
ball('Head',(0,0,1.68),(.28,.26,.32),ivory);ball('Coat',(0,0,1.15),(.56,.37,.8),ink)
for j in [-1,1]:
 line('Leg',(j*.13,0,.88),(j*.22,0,.01),.19,ink);line('Arm',(j*.22,0,1.4),(j*.38,.19,1),.145,wood)
line('Staff',(.38,.19,.075),(.38,.19,1.925),.045,wood)
export('Scale')
for o in g.objects:o.location+=V((0,46,4))
s.render.engine='CYCLES';s.cycles.samples=4;s.cycles.use_denoising=True
s.world=b.data.worlds.new('Mist');s.world.use_nodes=True;s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.58,.68,.78,1);b.context.preferences.filepaths.save_version=0
b.ops.object.light_add(type='SUN',rotation=(.55,-.48,-.6));sun=b.context.object;sun.data.energy=3;sun.data.angle=.14;sun.data.color=(1,.8,.59)
b.ops.object.camera_add();cam=s.camera=b.context.object
def shot(n,p,t,w,l,scale=0):
 cam.location=p;cam.rotation_euler=(V(t)-V(p)).to_track_quat('-Z','Y').to_euler()
 cam.data.type='ORTHO' if scale else 'PERSP';cam.data.ortho_scale=scale or 1;cam.data.lens=38
 s.render.resolution_x=w;s.render.resolution_y=l;s.render.filepath=os.path.abspath(n+'.png')
 b.ops.render.render(write_still=True)
shot('Approach',(0,0,1.7),(1,15,2.2),960,540)
shot('Fight',(.99,43.8,5.63),(0,52,4.9),960,540)
shot('Map',(18,-16,74),(0,28,2),900,1120,87)
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Pass.blend'))
