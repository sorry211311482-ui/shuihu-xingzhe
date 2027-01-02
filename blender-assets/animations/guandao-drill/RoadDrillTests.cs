using NUnit.Framework;
using Xingzhe.Arena;
using Xingzhe.Player;
public class RoadDrillTests {
 [Test] public void CatalogCombo(){
  var d=new RoadDrill();
  for(int i=0;i<80;i++)d.Tick(i==0||i==11||i==28,false,false,false);
  Assert.AreEqual(3,d.Hits); Assert.AreEqual(66,d.Damage);
 }
 [Test] public void NoEarlyHit(){
  var d=new RoadDrill();
  for(int i=0;i<7;i++)d.Tick(i==0,false,false,false);
  Assert.AreEqual(0,d.Hits);
  d.Tick(false,false,false,false);Assert.AreEqual(1,d.Hits);
  int frame=d.Frame;
  for(int i=0;i<3;i++)d.Tick(false,false,false,false);
  Assert.AreEqual(frame,d.Frame);
 }
 [TestCase(true,false,RoadMove.Dodge)]
 [TestCase(false,true,RoadMove.Counter)]
 [TestCase(false,false,RoadMove.Hurt)]
 public void Defense(bool evade,bool guard,RoadMove move){
  var d=new RoadDrill();
  for(int i=0;i<=24;i++)d.Tick(false,evade&&i==18,guard&&i>=20,i==0);
  Assert.AreEqual(move,d.Move);
 }
 [Test] public void LongBlock(){
  var d=new RoadDrill();
  for(int i=0;i<=24;i++)d.Tick(false,false,true,i==0);
  Assert.AreEqual(RoadMove.Block,d.Move);
 }
}
