import bpy as b,os,random
from math import *
from mathutils import Vector as V, Euler
b.ops.wm.read_factory_settings(use_empty=True)
b.context.preferences.filepaths.save_version=0
random.seed(137)
R=random.uniform;C=random.choice
s=b.context.scene
D='unity-prototype/Assets/_Project/Models/Guandao/'
wood='67452F';dark='412D25';light='A27648';iron='343639';gold='C5934D';red='A33722';ivory='EBD092'
data={};mats={}
def mesh(name,pts,faces,c):
 v,f,slots=data.setdefault(name,([],[],[]));k=len(v);v.extend(pts)
 f.extend([tuple(k+i for i in face) for face in faces]);slots.extend([c]*len(faces))
def box(p,d,c=wood,e=(0,0,0),n='Frame'):
 M=Euler(e).to_matrix()
 mesh(n,[V(p)+M@V((x*d[0]/2,y*d[1]/2,z*d[2]/2)) for z in [-1,1] for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(3,2,1,0),(4,5,6,7)]+[(i,(i+1)%4,4+(i+1)%4,i+4) for i in range(4)],c)
def rod(p,q,r,c=wood,t=None,n='Frame',N=8):
 w=V(q)-V(p);M=w.to_track_quat('Z','Y')
 mesh(n,[V(P)+M@V((a*cos(i*tau/N),a*sin(i*tau/N),0)) for P,a in [(p,r),(q,r if t==None else t)] for i in range(N)],[tuple(reversed(range(N))),tuple(range(N,2*N))]+[(i,(i+1)%N,N+(i+1)%N,i+N) for i in range(N)],c)
def save(name):
 b.ops.object.select_all(action='DESELECT')
 for n,(v,f,slots) in data.items():
  me=b.data.meshes.new(n);me.from_pydata(v,[],f);me.update()
  o=b.data.objects.new(n,me);s.collection.objects.link(o);o.select_set(True)
  keys=list(dict.fromkeys(slots))
  for c in keys:
   if c not in mats:
    m=b.data.materials.new('GD_'+c);m.diffuse_color=tuple((x/255)**2.2 for x in bytes.fromhex(c))+(1,);m.use_nodes=True;m.node_tree.nodes['Principled BSDF'].inputs[0].default_value=m.diffuse_color;mats[c]=m
   me.materials.append(mats[c])
  uv=me.uv_layers.new()
  for face,c in zip(me.polygons,slots):
   face.material_index=keys.index(c)
   a=max(range(3),key=lambda i:abs(face.normal[i]))
   for j in face.loop_indices:
    p=me.vertices[me.loops[j].vertex_index].co
    uv.data[j].uv=(p[(a+1)%3]*.45,p[(a+2)%3]*.45)
  if n=='Wheel':
   p=V((0,0,1.12));o.location=p
   for x in me.vertices:x.co-=p
 b.context.view_layer.update()
 b.ops.export_scene.fbx(filepath=os.path.abspath(D+name+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
 data.clear()
# overturned handcart, axle vertical
for i in range(7):box(((i-3)*.14,0,.54),(.135,2,.075),C([wood,light]))
for h in [.12,.94]:
 for i in range(3):box((-.45+i*.09,0,h),(.085,2,.12),wood)
 box((.04,-.87,h),(.108,4.12,.105),light)
 for j in [-.8,0,.8]:box((-.35,j,.53),(.11,.09,.96),dark)
rod((0,0,0),(0,0,1.24),.09,dark)
for h,n in [(.065,'Hub'),(1.12,'Wheel')]:
 rod((0,0,h-.064),(0,0,h+.064),.155,wood,None,n,16)
 for i in range(32):
  def rim(j,z):return (.73*cos(j*tau/32),.73*sin(j*tau/32),h+z)
  rod(rim(i,0),rim(i+1,0),.061,wood,None,n)
  rod(rim(i,.046),rim(i+1,.046),.019,iron,None,n)
  if i%2==0:rod((0,0,h),rim(i,0),.028,light,None,n)
for i in range(7):rod((.04,-2.56+i*.034,.94),(.04,-2.53+i*.034,.94),.091,gold)
for j in range(14):rod((.04+j*.35,-2.5,.94-.61*sin(j*pi/14)),(.04+(j+1)*.35,-2.5,.94-.61*sin((j+1)*pi/14)),.016,gold,None,'Cord')
save('Cart')
for i in range(5):
 x=(i-2)*.142
 box((x,0,.355),(.138,.7,.71),C([wood,light]),n='Board'+str(i))
for i in [-1,1]:
 for j in [-1,1]:box((0,i*.364,.36+j*.28),(.76,.045,.089),dark,n='Brace'+str(i))
 box((0,i*.375,.355),(.94,.048,.09),wood,(0,.72,0),'Brace'+str(i))
save('Crate')
for i,(z,r) in enumerate([(0,.145),(.06,.173),(.28,.25),(.43,.22),(.48,.119),(.54,.121),(.55,.149),(.59,.149)]):
 if i:rod((0,0,z0),(0,0,z),r0,'542F23' if i<5 else dark,r,'Pot',24)
 z0,r0=z,r
rod((0,0,.59),(0,0,.61),.145,red,None,'Cap',24)
save('Jar')
for x in [-1,1]:
 for sign in [-1,1]:rod((x,sign*.53,.035),(x,-sign*.53,1.32),.075,wood,.026,'Fork'+str(x))
for j in range(9):rod(((j-4)*.31,.58,.06),((j-4)*.31,-.56,1.16),.066,light,.008,'Pikes')
for z in [.49,.71]:rod((-1.56,0,z),(1.56,0,z),.075,dark)
save('Fence')
for weapon in ['Sabre','Cudgel']:
 rod((0,0,-.16 if weapon=='Sabre' else -.65),(0,0,.16 if weapon=='Sabre' else 1.27),.026,wood,.036)
 for j in range(13):rod((0,0,j*.018-.11),(0,0,j*.018-.095),.033,dark if j%2 else red)
 if weapon=='Sabre':
  rod((0,0,.12),(0,0,.15),.087,gold,None,'Guard',16)
  for i in range(15):
   def cross(k):
    u=k/15;d=.047*(1-.99*max(0,(u-.8)*5));x=.16*u**3
    return [(x+a,y,.15+.83*u) for a,y in [(-d,0),(d*.45,-.009),(d,.001),(d*.45,.009)]]
   for j in range(4):
    k=(j+1)%4;mesh('Steel',cross(i)+cross(i+1),[(j,k,k+4,j+4)],'C8C7BE' if j in [0,3] else '696961')
 else:
  for z in [-.65,-.59,1.16,1.23]:rod((0,0,z),(0,0,z+.038),.041,iron)
 save(weapon)
# courier post: front faces -Y
for x in [-3.6,-1.2,1.2,3.6]:
 for y in [-1.8,1.8]:
  rod((x,y,.18),(x,y,3.39),.153,dark,.126,N=12)
  rod((x,y,0),(x,y,.36),.245,'716857',.19)
  for z,w in [(2.9,.45),(3.14,.66),(3.34,.84)]:box((x,y,z),(w,.38,.17),wood)
 box((x,0,3.32),(.19,5,.21),wood)
 rod((x,-1.8,3.38),(x,0,4.64),.105)
 rod((x,1.8,3.38),(x,0,4.64),.105)
for i in range(35):
 x=(i-17)*.207
 box((x,1.79,1.52),(.2,.12,2.91),C([dark,wood,wood]))
for y in [-1.8,1.8]:
 box((0,y,2.89),(8,.21,.29),dark)
 box((0,y,3.46),(8.6,.27,.21),wood)
for sign in [-1,1]:
 for k in range(12):
  y=(k+.5)*.229;z=4.79-.70*y+.083*y*y
  for j in range(3):
   x=(j-1)*2.88
   box((x,y*sign,z),(2.9,.295,.11),C(['414344','494948','3F4241']),(-sign*atan(.7-.166*y),0,0))
 for i in range(57):
  x=(i-28)*.153
  for k in range(4):
   def roof(t):return (x,sign*t,4.875-.70*t+.083*t*t+.032*max(0,abs(x)-3.6))
   rod(roof(k*.69),roof((k+1)*.69),.055,'555451',N=6)
 for y in [-2,2]:
  rod((sign*3.23,y,2.03),(sign*3.23,y,2.84),.013,dark)
  for k in range(8):
   z=2.04+.085*k
   rod((sign*3.23,y,z),(sign*3.23,y,z+.084),.2+.064*sin(k*.45),red,.2+.064*sin((k+1)*.45),N=16)
  for z in [2,2.73]:rod((sign*3.23,y,z),(sign*3.23,y,z+.053),.175,gold)
rod((-4.51,0,4.88),(4.51,0,4.88),.15,iron)
for x in [-3.5,3.5]:
 for j in range(18):box((x,.19+j*.088,1.37),(.09,.047,2.63),dark)
box((0,-1.966,2.89),(2.1,.14,.57),dark)
for z in [2.642,3.135]:box((0,-2.044,z),(2.05,.04,.024),gold)
rod((-3.9,-2.59,0),(-3.9,-2.59,6.45),.079,dark,.043)
rod((-4.04,-2.59,6.04),(-2.51,-2.59,6.04),.041,wood)
for i in range(20):
 def pt(j,u):return (-3.77+u,-2.59+.113*sin(j*.52+u*2.4),6-j*.151+.15*sin(u*5)*(j/20)**4)
 for k in range(8):
  a=k*.135;d=a+.135
  pts=[pt(i,a),pt(i+1,a),pt(i+1,d),pt(i,d)]
  mesh('Banner',pts,[(0,1,2,3),(3,2,1,0)],gold if k in (0,7) else red)
save('Post')
box((0,0,.84),(1.38,.71,.095),wood)
for x in [-.53,.53]:
 for y in [-.24,.24]:box((x,y,.4),(.085,.085,.8),dark)
box((0,0,.91),(.48,.32,.048),ivory,n='Book')
for j in range(13):
 for k in range(5):box((-.194+.032*j,.109-.041*k,.935),(.009,.027,.002),dark,n='Book')
rod((.23,.19,.935),(.51,-.19,.935),.013,wood,n='Brush')
save('Ledger')
box((0,0,0),(.85,.089,1.59),light,n='Turn')
for i in [-1,1]:
 box((i*.404,0,0),(.047,.111,1.63),dark,n='Turn')
 box((0,0,i*.768),(.83,.11,.057),dark,n='Turn')
rod((0,0,-1.57),(0,0,-.79),.074,wood,n='Pivot')
rod((0,0,.79),(0,0,1.04),.074,wood,n='Pivot')
font=b.data.fonts.load('/System/Library/Fonts/STHeiti Medium.ttc')
def lettering(words,center,w,back=False):
 curve=b.data.curves.new('Letters','FONT');curve.body=words;curve.font=font;curve.align_x='CENTER';curve.align_y='CENTER';curve.resolution_u=3
 o=b.data.objects.new('Ink',curve);s.collection.objects.link(o);b.context.view_layer.update()
 me=o.to_mesh();scale=w/max(o.dimensions.x,.01)
 mesh('Fare',[(center[0]+p.co.x*scale*(1 if back else -1),center[1],center[2]+p.co.y*scale) for p in me.vertices],[tuple(f.vertices) for f in me.polygons],'291D17')
 o.to_mesh_clear();b.data.objects.remove(o,do_unlink=True)
lettering('過路錢',(0,.047,.21),.683)
lettering('三十文',(0,.047,-.21),.683)
lettering('官',(0,-.047,.29),.41,True)
lettering('驛',(0,-.047,-.29),.41,True)
save('Toll')
# Tree belts, asymmetric branching, two-tone needle clusters
def stone(n,p,w,d,h,c,k=8):
 vs=[];fs=[]
 for j,(z,r) in enumerate([(-.12,.84),(.29,1),(.78,.68),(1,.37)]):
  for i in range(k):
   a=tau*i/k+.11*j;f=R(.78,1.14)*r
   vs.append((p[0]+w*(cos(a)*f+.12*j),p[1]+d*sin(a)*f,p[2]+h*(z+R(-.09,.09))))
   m=j*k+i;l=j*k+(i+1)%k
   if j:fs.append((m-k,l-k,l,m))
 fs.append(tuple(range(k*3,k*4)));mesh(n,vs,fs,c)
for side in [-1,1]:
 for j in range(34):
  y=j*3.6-14
  stone('Rock',(side*R(17,26),y,-1),R(4,6),R(5,9),R(7,19),C(['626960','626052','555D56']))
 for j in range(95):
  y=R(-9,92);x=side*R(9.4,15)
  if 29<y<46 or 51<y<65:continue
  stone('Rock',(x,y,-.35),R(.65,2.1),R(.76,2.25),R(.7,4.55),C(['666551','797261','615F53','515748']))
 for j in range(81):
  x=side*R(9.5,16.8);y=R(-10,94);h=R(5.1,12.4)
  if 30<y<46 or 51<y<65:continue
  dx=R(-.68,.68)
  rod((x,y,-.2),(x+dx,y,h),h*.029,dark,.043,'Pine')
  for i in range(14):
   f=i/18+.19;a=i*2.4+j;w=(1.38-f)*R(.68,1.64)
   p=(x+dx*f,y,f*h);q=(p[0]+w*cos(a),p[1]+w*sin(a),p[2]+R(.2,.73))
   rod(p,q,.073,wood,.026,'Pine',5)
   stone('Pine',q,.83*w,.8*w,R(.46,1.23),C(['273E33','364A35','52613C','46532E','616733'] if j%7 else ['9F5029','BD682F','D18A39']),6)
 for j in range(1250):
  y=R(-9,91);x=side*R(4.96,10.3)
  if 32<y<44 and abs(x)>6:continue
  for k in range(7):
   w=R(.036,.082);a=R(-.28,.28)
   mesh('Reeds',[(x-w,y,0),(x+w,y+.03,0),(x+a,y+R(-.22,.22),R(.11,.57))],[(0,1,2),(2,1,0)],C(['90814B','B49755','67612F','7E7839']))
 for j in range(680):
  x=side*R(2,7);y=R(-9,91);w=R(.014,.081)
  mesh('Litter',[(x-w,y,.003),(x,y-w,.006),(x+w,y,.011),(x,y+2*w,.006)],[(0,1,2,3)],C(['BD813B','855837','75432B','CFA75B']))
box((0,41,-.105),(41,108,.2),'B29670',n='Trail')
save('Forest')
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Road/Props.blend'))
