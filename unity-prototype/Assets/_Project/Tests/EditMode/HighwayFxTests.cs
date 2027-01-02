using NUnit.Framework;
using UnityEngine;
using Xingzhe.Progression;
public class HighwayFxTests {
 [Test] public void MeshesAndShaderShip(){
   var p=Resources.Load<GameObject>("Wuxia/Brush");
   Assert.IsNotNull(p);
   foreach(var key in new[]{"Sweep","Flash","Flare","Sparks","Dust","Halo","Streak"})
     Assert.Greater(p.transform.Find(key).GetComponent<MeshFilter>().sharedMesh.vertexCount,2);
   Assert.IsTrue(Resources.Load<Shader>("Wuxia/BrushFX").isSupported);
 }
 [TestCase(true)] [TestCase(false)] public void ContactOnlyOnDamage(bool near){
   var j=YangguJourney.Load("1|4155");j.Depart();var h=new Highway(j);
   h.Active=true;h.Z=18;h.Foes[0].X=0;h.Foes[0].Z=near?19.1f:25;
   int hits=0;h.Contact+=(kind,x,z,dx,dz)=>{if(kind==Highway.Impact.Hit)hits++;};
   for(int i=0;i<16;i++)h.Tick(0,0,i==0,false,false);
   Assert.AreEqual(near?1:0,hits);
 }
 [TestCase(0)] [TestCase(1)] [TestCase(2)] public void Defense(int mode){
   var j=YangguJourney.Load("1|4155");j.Depart();var h=new Highway(j);
   h.Active=true;h.Z=18;h.Foes[0].X=0;h.Foes[0].Z=19.2f;h.Foes[0].Tell=mode==1?17:2;
   int count=0;h.Contact+=(kind,x,z,dx,dz)=>{
    Assert.AreEqual(mode==0?Highway.Impact.Hurt:mode==1?Highway.Impact.Guard:Highway.Impact.Parry,kind); count++;};
   for(int i=0;i<20;i++)h.Tick(0,0,false,false,mode!=0);
   Assert.AreEqual(1,count);
 }
}
