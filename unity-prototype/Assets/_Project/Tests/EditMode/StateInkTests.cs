using NUnit.Framework;
using UnityEngine;
using Xingzhe.Progression;
using Xingzhe.Arena;
public class StateInkTests {
 [Test] public void Art(){
    var ink=Resources.Load<GameObject>("Wuxia/StateInk");
    Assert.IsNotNull(ink);
    foreach(var name in new[]{"Fire","Break","Pulse","Breath","Answer"}){
       var mesh=ink.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;
       Assert.AreEqual(mesh.vertexCount,mesh.uv.Length);
       Assert.Greater(mesh.vertexCount,6);
    }
    Assert.IsTrue(Resources.Load<Shader>("Wuxia/StateWash").isSupported);
 }
}
