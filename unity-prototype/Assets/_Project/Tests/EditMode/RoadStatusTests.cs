using NUnit.Framework;
using Xingzhe.Progression;
public class RoadStatusTests
{
    static Highway Game(){
        var j=YangguJourney.Load("1|4155");j.Depart();return new Highway(j);
    }
    [Test] public void BossOnlyDuringLivingEncounter(){
        var h=Game();var b=new Highway.Foe(2,0,18);h.Foes.Add(b);
        Assert.Null(RoadStatus.Boss(h));h.Active=true;
        Assert.AreSame(b,RoadStatus.Boss(h));
        b.Hp=260;Assert.True(RoadStatus.Enemy(b).Rage);
        Assert.AreEqual(.5f,RoadStatus.Enemy(b).Fraction);
        b.Hp=0;Assert.Null(RoadStatus.Boss(h));b.Hp=100;h.Hp=0;Assert.Null(RoadStatus.Boss(h));
        h.Retry();Assert.Null(RoadStatus.Boss(h));
    }
    [Test] public void IndependentActions(){
        var h=Game();var a=h.Foes[0];var b=h.Foes[1];
        a.Tell=13;b.Stun=5;
        Assert.AreEqual("蓄势",RoadStatus.Enemy(a).Action);
        Assert.AreEqual("硬直",RoadStatus.Enemy(b).Action);
        a.Tell=12;Assert.AreEqual("格挡！",RoadStatus.Enemy(a).Action);
        b.Hp=0;Assert.AreEqual("倒地",RoadStatus.Enemy(b).Action);
    }
    [Test] public void HeroPriorityAndRetry(){
        var h=Game();h.Active=true;h.Energy=18;h.Blocking=true;h.Counter=8;
        Assert.AreEqual("可反击",RoadStatus.Hero(h).Action);
        h.Energy=0;Assert.AreNotEqual("可反击",RoadStatus.Hero(h).Action);
        h.Hurt=4;Assert.AreEqual("受击",RoadStatus.Hero(h).Action);
        h.Retry();Assert.AreEqual("就绪",RoadStatus.Hero(h).Action);
        Assert.AreEqual(1f,RoadStatus.Hero(h).Fraction);
    }
}
public class RoadTagTests {
    [Test] public void ThreeTagsAvoidEachOther(){
        var layout=new Xingzhe.Arena.BadgeLayout();layout.Begin(1280,720,146,36);
        float[] x=new float[3],y=new float[3];
        for(int i=0;i<3;i++){
            Assert.True(layout.Place(.04f,.95f,1,out x[i],out y[i]));
            Assert.Less(y[i],.82f*720);
            for(int k=0;k<i;k++)Assert.True(System.Math.Abs(x[k]-x[i])>=146 || System.Math.Abs(y[k]-y[i])>=36);
        }
    }
}
