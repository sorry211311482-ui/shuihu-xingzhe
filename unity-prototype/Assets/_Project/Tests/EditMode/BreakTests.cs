using NUnit.Framework;
using UnityEngine;
public class BreakTests {
 [TestCase("Crate",20)] [TestCase("Jar",24)]
 public void Pieces(string key,int count){
   var prefab=Resources.Load<GameObject>("Wuxia/"+key+"Bits");
   Assert.IsNotNull(prefab,key);
   var parts=prefab.GetComponentsInChildren<MeshFilter>();
   Assert.AreEqual(count,parts.Length);
   foreach(var part in parts){
     Assert.Greater(part.sharedMesh.bounds.size.sqrMagnitude,.001f);
     Assert.IsNotNull(part.GetComponent<Renderer>().sharedMaterial);
     Assert.IsFalse(part.TryGetComponent<Collider>(out _));
   }
 }
}
