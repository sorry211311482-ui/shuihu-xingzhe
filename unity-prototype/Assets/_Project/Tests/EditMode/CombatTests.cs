using NUnit.Framework;
using Xingzhe.Progression;
public class CombatTests {
 static Highway Start(){
  var j=YangguJourney.Load("1|4155");j.Depart();j.ClaimStaff();
  var h=new Highway(j);h.Active=true;h.Z=18;
  h.Foes[0].X=0;h.Foes[0].Z=19.2f;return h;
 }
 [TestCase(0)][TestCase(1)][TestCase(2)]
 public void FirstContact(int slot){
  var h=Start();h.Journey.Wear(slot);var f=h.Foes[0];
  for(int i=1;i<=h.Journey.Technique(1).Impact;i++){
   Assert.AreEqual(f.Max,f.Hp);h.Tick(0,0,i==1,false,false);
  }
  Assert.Less(f.Hp,f.Max);
  Assert.Greater(h.Journey.Technique(1).Impact,slot==0?0:h.Journey.TechniqueFor(slot-1,1).Impact);
 }
 [Test] public void LockFollowsLiving(){
  var h=Start();h.ToggleLock();Assert.AreSame(h.Nearest(),h.Locked);
  h.NextTarget();Assert.AreSame(h.Foes[1],h.Locked);
  h.Locked.Hp=0;h.Tick(0,0,false,false,false);Assert.AreSame(h.Foes[0],h.Locked);
  h.Retry();Assert.Null(h.Locked);
 }
 [Test] public void TemperOncePerPost(){
  var j=Start().Journey;Assert.False(j.Improve(1));j.Secure(0);
  j.Wear(1);int prev=j.Damage;Assert.True(j.Improve(1));
  j=YangguJourney.Load(j.Save());Assert.Greater(j.Damage,prev);
  Assert.False(j.Improve(2));Assert.AreEqual(0,j.Points);
  Assert.False(YangguJourney.Load("2|4155|0|0|0|9").Departed);
 }

 [TestCase(0)][TestCase(1)][TestCase(2)]
 public void DodgeOnlyAfterCancel(int slot){
  var h=Start();h.Journey.Wear(slot);h.Active=false;h.Z=0;
  h.Tick(0,0,true,false,false);
  while(h.Phase<h.Move.Cancel)h.Tick(0,0,false,true,false);
  Assert.AreEqual(0,h.Evade);
  h.Tick(0,0,false,true,false);Assert.Greater(h.Evade,0);
 }
 [Test] public void StaffSweepCoversSideButNotBack(){
  var h=Start();h.Journey.Wear(2);
  h.Foes[1].X=1.6f;h.Foes[1].Z=18;h.Foes[1].Stun=50;
  var back=new Highway.Foe(0,0,16){Stun=50};h.Foes.Add(back);
  for(int i=0;i<14;i++)h.Tick(0,0,i==0,false,false);
  Assert.Less(h.Foes[1].Hp,h.Foes[1].Max);
  Assert.AreEqual(back.Max,back.Hp);
 }
}
