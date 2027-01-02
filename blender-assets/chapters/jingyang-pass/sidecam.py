p='unity-prototype/Assets/Editor/StreetPlay.cs'
s=open(p).read().replace('if(n<=165) Capture(d.View.GetComponent<Camera>(),n);','''if(n<=165){
 var cam=d.View.GetComponent<Camera>();Capture(cam,n,false);
 var here=cam.transform.position;var facing=cam.transform.rotation;
 cam.transform.position=d.Hero.position+new Vector3(2.02f,1.1f,.17f);
 cam.transform.LookAt(d.Hero.position+Vector3.up*.965f);
 cam.fieldOfView=59; Capture(cam,n,true);
 cam.fieldOfView=51;cam.transform.SetPositionAndRotation(here,facing);
 }''').replace('Camera c,int z)','Camera c,int z,bool side)').replace('"../movie/frame"+z','(side?"../side/view":"../movie/frame")+z')
open(p,'w').write(s)
