#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
namespace Xingzhe.Arena {
 public sealed class ArmsPose {
  [Serializable] public class Bank { public string[] bones;public Clip[] clips; }
  [Serializable] public class Clip { public string name;public int hit,end,cancel;public Frame[] frames; }
  [Serializable] public class Frame {
   public float[] p,r,g,d;
   public Quaternion Delta(int i){i*=4;return new Quaternion(r[i],r[i+1],r[i+2],r[i+3]);}
  }
  static Bank bank;
  readonly Transform root;
  readonly Transform[] bones;
  readonly Quaternion[] rest,local;
  readonly Vector3 hips;
  public ArmsPose(Transform actor){
   root=actor;
   if(bank==null)bank=JsonUtility.FromJson<Bank>(Resources.Load<TextAsset>("Arms").text);
   var map=new Dictionary<string,Transform>();
   foreach(var b in root.GetComponentsInChildren<Transform>(true))map[b.name.Substring(b.name.LastIndexOf(':')+1)]=b;
   bones=Array.ConvertAll(bank.bones,n=>map[n]);
   rest=Array.ConvertAll(bones,b=>Quaternion.Inverse(root.rotation)*b.rotation);
   local=Array.ConvertAll(bones,b=>b.localRotation);
   hips=root.InverseTransformPoint(bones[0].position);
  }
  public void Reset(){
   bones[0].position=root.TransformPoint(hips);
   for(int i=0;i<bones.Length;i++)bones[i].localRotation=local[i];
  }
  public static Clip Get(int id)=>bank.clips[id];
  static Vector3 V(float[] v)=>new Vector3(v[0],v[1],v[2]);
  public void Play(int id,float frame,Transform tool,bool upperOnly=false){
   var c=Get(id);frame=Mathf.Clamp(frame,0,c.frames.Length-1);
   int k=(int)frame;float t=frame-k;
   var a=c.frames[k];var b=c.frames[Math.Min(k+1,c.frames.Length-1)];
   if(!upperOnly)bones[0].position=root.TransformPoint(hips+Vector3.Lerp(V(a.p),V(b.p),t));
   for(int i=0;i<bones.Length;i++){
    if(upperOnly&&(i==0||i>=3&&i<=5||i>=21&&i<=23))continue;
    bones[i].rotation=root.rotation*Quaternion.Slerp(a.Delta(i),b.Delta(i),t)*rest[i];
   }
   var dir=root.TransformDirection(Vector3.Slerp(V(a.d),V(b.d),t));
   var anchor=root.TransformPoint(Vector3.Lerp(V(a.g),V(b.g),t));
   if(upperOnly)anchor+=bones[0].position-root.TransformPoint(hips+Vector3.Lerp(V(a.p),V(b.p),t));
   var spin=Quaternion.LookRotation(dir,root.right)*Quaternion.Euler(90,0,0);
   tool.SetPositionAndRotation(anchor,spin);
  }
 }
}
#endif
