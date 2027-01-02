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
font=b.data.fonts.load('/System/Library/Fonts/STHeiti Medium.ttc')
b.context.preferences.filepaths.save_version=0
roof='34424B';tile='52616B';brick='8D8173';plaster='EACB9B';beam='784131';post='A33721';teal='24615E';light='F7C36C';cream='FFF1C4';black='32282B'
def box(p,d,c,n='Frame',a=0):
 o=shape(n,p,d,c);o.rotation_euler.z=a;return o
def sign(word,x,y,z,size,c=light,vertical=False):
 t=b.data.curves.new('Letter','FONT');t.body='\n'.join(word) if vertical else word;t.font=font;t.size=size;t.align_x='CENTER';t.align_y='CENTER';t.resolution_u=3
 o=b.data.objects.new('Script',t);g.objects.link(o);o.location=(x,y,z);o.rotation_euler.x=pi/2;t.materials.append(mat(c))
 b.context.view_layer.update()
 me=b.data.meshes.new_from_object(o.evaluated_get(b.context.evaluated_depsgraph_get()));b.data.objects.remove(o,do_unlink=True)
 o=b.data.objects.new('Glyph',me);o.location=(x,y,z);o.rotation_euler.x=pi/2;g.objects.link(o)
def lamp(x,y,z,r=.38):
 shape('Silk',(x,y,z),(r,r,r*1.28),red,1)
 for j in [-1,1]:shape('Rim',(x,y,z+j*r*.57),(r*.55,r*.55,.07),light,3)
 line('Tassel',(x,y,z-r*.6),(x,y,z-r*1.17),.048,red)
def cap(x,y,z,w,d,H):
 for j in [-1,1]:
  for i in range(4):
   u=i/4;v=u+.25;h=H*(1-u)**1.6;k=H*(1-v)**1.6
   Y=y+j*d*(u+v)/4;Z=z+(h+k)/2
   o=box((x,Y,Z),(w,hypot(d/8,h-k)+.06,.15),roof,'Tile')
   o.rotation_euler.x=j*atan2(k-h,d/8)
   box((x,y+j*d*v/2,z+k),(w+.04,.105,.14),tile)
  for m in [-1,1]:
   line('Eave',(x+m*(w/2-1),y+j*d/2,z),(x+m*(w/2+.19),y+j*d/2,z+.34),.17,tile)
 box((x,y,z+H+.11),(w+.2,.25,.24),tile)
 for m in [-1,1]:line('Ridge',(x+m*(w/2-.4),y,z+H+.12),(x+m*(w/2+.2),y,z+H+.43),.18,roof)
def house(x,y,w,d,floors=1,title='',court=False):
 h=3.25 if not court else 4.2;C=post if court else wood;front=y-d/2
 box((x,y+.35,(h*floors)/2),(w,d-.7,h*floors),plaster,'Wall')
 box((x,y,.16),(w+.38,d+.4,.32),brick)
 for level in range(floors):
  z=h*level
  N=round(w/2.3)
  for i in range(N+1):
   X=x-w/2+i*w/N
   box((X,front,z+h/2),(.19,.22,h),C)
   box((X,front,z+.29),(.32,.34,.53),brick)
   for j in range(3):box((X,front-.13*j,z+h-.62+j*.18),(.38+.22*j,.44,.17),[beam,teal,C][j])
   if i==N:continue
   X+=w/N/2;W=w/N-.22
   box((X,front+.59,z+1.54),(W,.12,2.52),black)
   for k in range(7):box((X+(k-3)*W/7,front+.5,z+1.63),(.069,.09,2.3),C)
   for k in [.57,1,2.45,2.69]:box((X,front+.44,z+k),(W,.09,.09),beam)
   if i in (0,N-1):lamp(X,front-.45,z+h-.9,.5)
  box((x,front,z+h-.2),(w+.4,.38,.32),C)
  if level:
   box((x,front-.32,z),(w+.4,1.32,.23),wood)
   box((x,front-.92,z+.85),(w+.35,.14,.13),beam)
   for i in range(int(w*3)):box((x-w/2+i/3,front-.92,z+.44),(.062,.09,.84),wood)
 cap(x,y,h*floors+.06,w+1.7,d+2.2,1.8 if court else 1.25)
 if title:
  W=len(title)*.69+.7
  box((x,front-.62,h-.58),(W,.19,.98),light)
  box((x,front-.73,h-.58),(W-.09,.05,.88),teal)
  sign(title,x,front-.77,h-.58,.67)
def tree(x,y,k):
 line('Elm',(x,y,0),(x+.32,y,3.9*k),.37,wood)
 for j in range(8):
  p=(x+R(-1.6,1.6)*k,y+R(-1.4,1.4)*k,R(3.6,5.7)*k)
  line('Bough',(x+.16,y,2.25*k),p,.14,wood)
  shape('Leaf',p,(R(2,3.8)*k,2.6*k,2*k),['BE6229','CD8526','E6A432','9E4822'][j%4],1)
def merge(name):
 b.ops.object.select_all(action='DESELECT')
 items=[o for o in g.objects if not o.get('ready')]
 for o in items:o.select_set(True)
 b.context.view_layer.update()
 b.context.view_layer.objects.active=items[0];b.ops.object.join();o=b.context.object;o.name=name
 b.ops.object.transform_apply(location=True,rotation=True,scale=True);b.ops.object.origin_set(type='ORIGIN_CURSOR')
 o['ready']=True
 return o
group('Town')
box((0,-11,-.19),(40,62,.38),'B79266','Ground')
for j in range(34):
 y=-41+j*.94
 for i in range(5):
  box(((i-2)*1.15+.3*(j%2),y,.003),(1.13,.924,.006),['A6937D','AF9F8A','B9A790'][(j+i*7)%3])
for j in range(80):
 a=j*pi/40;box((7*cos(a),7*sin(a),.003),(.116,.52,.006),'EAD599','Chalk',a)
for j in range(4):
 for i in range(-6,7):box((i*1.12,8.97+j*.93,.012),(1.1,.9,.022),'A69984')
merge('Ground')
house(0,15,14,6,1,'陽谷縣衙',True)
for i in range(2):box((0,11.35+i*.25,.08+i*.08),(5,.52,.16),brick)
for x in [-9.8,9.8]:
 for y in [-6,0,6]:
  box((x*1.15,y,1.37),(.28,6,2.74),plaster)
  box((x*1.15,y,2.79),(.66,6,.25),roof)
  box((x*1.15,y-3,1.4),(.37,.4,2.8),brick)
 for y in [-6,5.4]:
  line('Pole',(x,y,0),(x,y,5.4),.112,wood)
  box((x,y,4.99),(1.58,.1,.1),wood)
  box((x,y,3.72),(1.24,.084,2.46),post)
  sign('武',x,y-.052,4,.95,cream)
  for i in range(5):box((x-.49+i*.245,y,2.34),(.19,.07,.39),red)
 tree(x*1.34,7,1.42);tree(x*1.31,-5,1.18)
 house(x,13,4,5)
 for y in [1,2.5,4]:
  box((x,y,.58),(.57,.57,1.16),wood)
  line('Target',(x,y,1.52),(x,y-.2,1.52),1.05,'D09756')
  for j in range(3):line('Ring',(x,y-.2-j*.02,1.52),(x,y-.22-j*.02,1.52),.78-.28*j,[red,cream,red][j])
merge('Yamen')
box((0,9.87,.89),(3.28,1.14,.16),wood)
for x in [-1.39,1.39]:
 for y in [9.52,10.24]:box((x,y,.47),(.14,.14,.91),beam)
box((0,9.87,.98),(2.2,.98,.024),post)
for i in range(3):box((.42+i*.026,9.8,1+i*.014),(.51,.69,.012),cream)
for i in range(8):box((.29+.044*i,9.82,1.04),(.011,.39,.005),wood)
line('Pen',(.69,9.49,1.06),(.97,10,1.06),.027,ink)
for i in range(6):shape('Silver',(-.79+i%3*.21,9.68+i//3*.23,1.06),(.19,.14,.125),'CFDADB',1)
merge('Ledger')
for x in [-10.5,-8.5]:box((x,-2,1.02),(.13,.21,2.04),wood)
for z in [.23,1.36]:box((-9.5,-2,z),(2.55,.18,.15),beam)
for i in range(7):line('Rod',(-10.34+i*.28,-2.27,.04),(-10.34+i*.28,-2.12,1.92),.054,'CCA36A')
merge('Rack')
for x in [-7.78,7.78]:
 box((x,-10,1.46),(10.5,.32,2.92),plaster)
 cap(x,-10,2.94,10.9,1.15,.48)
 for t in [-1,1]:box((x+4.91*t,-10,1.45),(.42,.53,2.9),post)
for x in [-2.41,2.41]:
 for y in [-10.65,-9.35]:box((x,y,2),(.35,.35,4),post)
 lamp(x*.81,-11.04,3.04,.54)
box((0,-10,3.8),(5.6,1.78,.48),beam)
cap(0,-10,4.04,6.5,3.35,1.13)
box((0,-11,3.76),(2.17,.14,.82),teal)
sign('校場',0,-11.08,3.76,.65)
merge('Gate')
for j in range(4):
 for k in [-1,1]:
  x=k*(8.4+.48*(j%2));y=-14.8-7.2*j
  if j==2 and k==-1:continue
  house(x,y,8,6.5,1+(j+(k==1))%2,['米行','鞋鋪','腳店','客店'][j] if k==1 else ['餅鋪','茶坊','武宅','酒肆'][j])
  X=x-k*4.02
  for t in range(-2,3):
   box((X,y+t,1.78),(.12,.89,1.79),wood)
   for i in range(4):box((X-k*.08,y+t,1.28+i*.28),(.1,.84,.048),light)
  box((X-k*.7,y,2.92),(1.88,5.9,.12),[teal,'B4522D','AA8142','4B6476'][j],a=0).rotation_euler.y=-k*.22
  for t in [-2.48,2.48]:
   box((X-k*1.48,y+t,1.34),(.086,.086,2.68),wood);lamp(X-k*1.48,y+t,2.43)
  if j!=1:
   box((X-k*.7,y,.47),(1,3.46,.94),beam)
   for i in range(12):shape('Goods',(X-k*.74+R(-.22,.22),y+R(-1.58,1.58),1.081),(.31,.31,.32),['F2C577','8C5032','C68448'][j%3],1)
  if j==2 and k==-1:
   box((X+.18,y,1.32),(.31,1.92,2.64),beam)
   box((X+.46,y,.1),(.77,2.16,.2),brick)
   lamp(X+.67,y,2.6,.61)
  box((X-k*1.64,y-2,3.47),(.72,.09,2.02),[post,teal,'B46131',teal][j])
  sign((['米','鞋','飯','宿'] if k==1 else ['餅','茶','武','酒'])[j],X-k*1.64,y-2.06,3.55,.61,cream)
  if j%2==0:tree(x+k*4.6,y+2,1.36)
house(0,-38.7,9,5,2,'獅子樓')
for y in [-18.23,-25.42]:
 line('Rope',(-4,y,4.7),(4,y,4.7),.033,wood)
 for i in range(-3,4):lamp(i*1.04,y,4.42,.37)
merge('Market')
# west side house. X -4.4 to -11.4, Y -29.2 +/-3.2
Y=-29.2
for y in (Y-3.1,Y+3.1):box((-7.9,y,1.6),(7,.17,3.2),plaster)
box((-11.4,Y,1.6),(.16,6.2,3.2),plaster)
for x in [-11.19,-4.55]:
 for y in [Y-2.94,Y+2.94]:box((x,y,1.55),(.23,.23,3.1),wood)
for i in range(12):box((-5.3-i*.438,Y+2.41,.13+.255*i),(.46,1,.22),wood)
line('Handrail',(-5.3,Y+1.92,1),(-10.1,Y+1.92,3.81),.085,beam)
for i in range(6):box((-5.3-i*.875,Y+1.92,.61+.51*i),(.067,.067,.99),wood)
box((-10.76,Y-.56,.46),(1.06,3.98,.92),brick)
box((-10.76,Y-.56,.94),(1.2,4,.09),ink)
shape('Pot',(-10.71,Y-1.7,1.04),(.84,.84,.34),black,1)
for i in range(4):box((-10.15,Y-2+i*.21,.35),(.26,.11,.14),wood)
box((-7.7,Y-.38,.795),(1.58,1.58,.096),beam)
for x in [-8.31,-7.09]:
 for y in [Y-1,Y+.24]:box((x,y,.4),(.12,.12,.8),wood)
seats=[(-8.73,Y-.38),(-7.7,Y-1.48),(-6.58,Y-.38)]
for i,(x,y) in enumerate(seats):
 box((x,y,.45),(.48,.48,.108),beam)
 for j in [-1,1]:box((x+.18*j,y,.21),(.08,.36,.42),wood)
 for j in [-1,1]:
  if i==1:box((-7.44+j*.024,Y-.92,.856),(.013,.33,.017),light)
  else:box((x+(.53 if not i else -.59),y+.22+j*.024,.856),(.33,.014,.017),wood)
shape('Dish',(-7.7,Y-.38,.888),(.51,.51,.08),teal,3)
for i in range(2):shape('Bread',(-7.8+i*.21,Y-.38,.974),(.223,.22,.109),light,1)
for x in [-8.8,-6.4]:lamp(x,Y-.25,2.46,.43)
merge('Room')
house(-7.9,Y,7,6.2,1,'')
o=merge('Upper');o.location.z=3.13
for j in [-1,1]:
 box((-4.4,Y+j*2,1.57),(.2,2.14,3.14),plaster)
 box((-4.27,Y+j*.94,1.57),(.25,.18,3.14),wood)
 lamp(-4.02,Y+j*1.8,2.23)
box((-4.4,Y,2.79),(.33,6.25,.76),beam)
for z in [1.43,1.82]:line('Nail',(-4.15,Y+.94,z),(-4.078,Y+.94,z),.058,ink)
for i in range(17):box((-4.22,Y,3.63+i*.11),(.1,2.54,.087),light)
line('Bamboo',(-4.24,Y+1,3.65),(-3.8,Y+1,5.49),.065,wood)
merge('Facade')
box((-.046,.888,1.18),(.09,1.78,2.36),wood)
for z in [.32,1.12,2.05]:box((-.11,.9,z),(.066,1.74,.115),beam)
box((-.2,1.24,1.14),(.135,.71,.076),ink)
door=merge('Door');door.location=(-4.4,Y-.86,0);door.rotation_euler.z=1.56
# adjacent tea, shoe stall
for x,y in [(-3.41,-22),(3.42,-22)]:
 box((x,y,.78),(1,1.45,.113),beam)
 for j in [-1,1]:box((x,y+j*.57,.39),(.75,.1,.78),wood)
for j in [-1,1]:
 shape('Cup',(-3.37,-22+j*.36,.928),(.155,.155,.18),ivory,3)
 shape('Sole',(3.41+j*.17,-22.23,.88),(.159,.362,.065),dark if False else wood,1)
shape('Thread',(3.41,-21.65,.99),(.47,.47,.28),'BC8148',3)
for i in range(6):shape('Roll',(3.29+i%3*.11,-21.69+i//3*.12,1.145),(.091,.091,.13),[post,cream,teal][i%3],3)
merge('Stalls')
export('Yanggu')
for i,(x,y) in enumerate([(-8.24,Y-.38),(-7.7,Y-.9),(-7.18,Y-.38)]):
 group('Bowl'+str(i))
 vs=[];fs=[]
 for j in range(32):
  a=j*pi/16
  for k,(r,z) in enumerate([(.054,0),(.113,.082),(.112,.094),(.102,.094),(.048,.015)]):
   if j==4 and i<2 and k in [1,2,3]:z-=.018
   vs.append((r*cos(a),r*sin(a),z))
  for k in range(4):
   u=j*5+k;v=(j+1)%32*5+k;fs.append((u,v,v+1,u+1))
 fs.extend([tuple(range(155,-1,-5)),tuple(range(4,160,5))])
 m=b.data.meshes.new('Clay');m.from_pydata(vs,[],fs);m.materials.append(mat(['AF9673','899271',ivory][i]));o=b.data.objects.new('Bowl'+str(i),m);g.objects.link(o);export('Bowl'+str(i));o.location=(x,y,.845)

group('Basket')
for x in [-.735,.735]:
 shape('Basket',(x,0,.25),(.58,.58,.48),'AC733C',3)
 for z in [.081,.21,.43]:shape('Braid',(x,0,z),(.606,.606,.034),wood,3)
 for j in [-1,1]:line('Twine',(x,j*.272,.38),(x,0,1.23),.022,wood)
 for i in range(7):shape('Cake',(x+.17*sin(i*pi/3),.17*cos(i*pi/3),.53+i*.006),(.202,.202,.125),'F7C880',1)
box((0,0,1.235),(1.94,.075,.069),wood)
o=merge('Carry');export('Carry');o.location=(.84,-20,0)
s.render.engine='CYCLES';s.cycles.samples=5;s.cycles.use_denoising=True
s.world=b.data.worlds.new('Mist');s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.68,.81,.94,1)
b.ops.object.light_add(type='SUN',rotation=(.53,-.55,-.28));sun=b.context.object;sun.data.energy=4;sun.data.angle=.15;sun.data.color=(1,.8,.57)
b.ops.object.camera_add();cam=s.camera=b.context.object
def shot(n,p,t,w,l,scale=0,lens=30):
 cam.location=p;cam.rotation_euler=(V(t)-V(p)).to_track_quat('-Z','Y').to_euler()
 cam.data.type='ORTHO' if scale else 'PERSP';cam.data.ortho_scale=scale or 1;cam.data.lens=lens
 s.render.resolution_x=w;s.render.resolution_y=l;s.render.filepath=os.path.abspath(n+'.png')
 b.ops.render.render(write_still=True)
b.ops.object.light_add(type='POINT',location=(-7.4,-29.6,2.75));b.context.object.data.energy=132;b.context.object.data.color=(1,.64,.34);b.context.object.data.shadow_soft_size=1.1
shot('Dinner',(-5.42,-28.42,1.84),(-8.4,-29.82,1),1100,610,0,25)
shot('Street',(-1,-28,1.68),(.15,-18,2.02),1160,650)
shot('Yard',(-3,-7,2.9),(0,10,2.55),1160,650)
shot('Plan',(5,-39,84),(0,-11,1),900,1100,79)
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Yanggu.blend'))
