using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
using System;
using System.Linq;
public static class StrideAudit {
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 var gait=UnityEngine.Object.FindFirstObjectByType<WuSongStride>();
 gait.SendMessage("Awake");
 var root=gait.transform;
 var feet=root.GetComponentsInChildren<Transform>().Where(t=>t.name.EndsWith("Foot")).ToArray();
 Debug.Assert(feet.Length==2);
 bool ok=true;
 foreach(float v in new[]{2.15f,5.35f}){
 float slip=0;int samples=0,air=0;
 var old=feet.Select(t=>t.position).ToArray();
 for(int i=0;i<360;i++){
 root.position+=root.forward*v/60;gait.Pose(v/60,1f/60,false);
 bool grounded=false;
 for(int k=0;k<2;k++){
 Vector3 p=feet[k].position;
 if(p.y<.087f && old[k].y<.087f){
 grounded=true;
 if(i>=60){slip+=Mathf.Abs(p.z-old[k].z);samples++;}
 }
 old[k]=p;
 }
 if(!grounded && i>=60)air++;
 }
 float drift=slip*60/Mathf.Max(samples,1);
 Debug.Log($"GAIT {v} contact samples={samples} airborne={air} mean ankle drift={drift:F3}m/s");
 ok&=samples>100 && drift<.32f;
 }
 if(!ok)throw new Exception("Contact slide");
 }
}
