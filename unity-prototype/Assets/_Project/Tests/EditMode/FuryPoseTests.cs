#if UNITY_EDITOR
using UnityEditor;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;
public class FuryPoseTests {
 GameObject actor;
 RoadPose pose;
 Transform Bone(string id)=>System.Array.Find(actor.GetComponentsInChildren<Transform>(),t=>t.name.EndsWith(":"+id)||t.name==id);
 Highway.Foe boss;
 [SetUp] public void Setup(){
    actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Guandao/Raider.fbx"));
    actor.transform.localScale=new Vector3(1.15f,1.075f,1.15f);
    actor.transform.rotation=Quaternion.Euler(0,125,0);
    pose=new RoadPose(actor.transform);
    boss=new Highway.Foe(2,0,0);
 }
 [TearDown] public void Clear()=>Object.DestroyImmediate(actor);
 [Test] public void FuryLowersStanceWithoutMovingRoot(){
    pose.SampleFoe(boss,false,0);
    float y=Bone("Hips").position.y;
    boss.Hp=boss.Max/2;
    pose.SampleFoe(boss,false,0);
    Assert.Less(Bone("Hips").position.y,y-.04f);
    Assert.AreEqual(Vector3.zero,actor.transform.position);
 }
 [TestCase(520,51)] [TestCase(260,34)]
 public void BraceThenRelease(int hp,int duration){
    boss.Hp=hp;
    Assert.AreEqual(duration,boss.Windup);
    var hand=Bone("RightHand");var foot=Bone("LeftFoot");
    boss.Tell=duration;pose.SampleFoe(boss,false,0);
    var ankle=foot.position;float y=Bone("Hips").position.y;
    for(int n=duration;n>=6;n--){
      boss.Tell=n;pose.SampleFoe(boss,false,0);
      Assert.Less(Vector3.Distance(ankle,foot.position),.015f);
    }
    Assert.Less(Bone("Hips").position.y,y-.025f);
    var brace=hand.position;
    boss.Tell=0;boss.Strike=12;pose.SampleFoe(boss,false,0);
    Assert.Greater(Vector3.Dot(hand.position-brace,actor.transform.forward),.32f);
    Assert.AreEqual(12,boss.Strike);
 }
 [Test] public void StunOverridesFury(){
    boss.Hp=1;boss.Stun=12;boss.Strike=12;
    pose.SampleFoe(boss,false,0);
    var p=Bone("RightHand").position;
    pose.Sample(RoadMove.Hurt,5,0);
    Assert.Less(Vector3.Distance(p,Bone("RightHand").position),.001f);
 }
}
#endif
