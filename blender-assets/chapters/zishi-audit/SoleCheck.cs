using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
using System.Linq;
public static class SoleCheck{
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 var g=Object.FindFirstObjectByType<WuSongStride>();
 g.SendMessage("Awake");var root=g.transform;
 foreach(var r in root.GetComponentsInChildren<Renderer>().Where(r=>r.bounds.min.y<.02f)){
 Mesh m=new Mesh();if(r is SkinnedMeshRenderer sk)sk.BakeMesh(m,true);else m=r.GetComponent<MeshFilter>().sharedMesh;
 var points=m.vertices.Select(p=>root.InverseTransformPoint(r.transform.TransformPoint(p))).ToList();
 Debug.Log($"SOLE {r.name} min={points.Min(p=>p.y)} max={points.Max(p=>p.y)} scale={r.transform.lossyScale} bounds={m.bounds}");
 }
 }
}
