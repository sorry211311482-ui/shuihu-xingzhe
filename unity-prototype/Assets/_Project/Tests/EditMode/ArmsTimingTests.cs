#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;
public class ArmsTimingTests {
 [Test] public void AllEightClipsAgreeWithCombat(){
  var data=JsonUtility.FromJson<ArmsPose.Bank>(Resources.Load<TextAsset>("Arms").text);
  var j=YangguJourney.Load("1|4155");j.Depart();j.ClaimStaff();
  Assert.AreEqual(8,data.clips.Length);
  for(int i=0;i<8;i++){
   j.Wear(i/4+1);
   var m=i%4==3?j.CounterMove:j.Technique(i%4+1);
   var clip=data.clips[i];
   Assert.AreEqual(clip.hit,m.Impact,clip.name);
   Assert.AreEqual(clip.cancel,m.Cancel,clip.name);
   Assert.AreEqual(clip.frames.Length-1,m.Duration,clip.name);
  }
 }
}
#endif
