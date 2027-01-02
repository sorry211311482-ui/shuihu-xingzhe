using NUnit.Framework;
using Xingzhe.Progression;

public class HighwayTests
{
    static YangguJourney Ready()=>YangguJourney.Load("1|4155");
    [Test] public void GateAndLegacy()
    {
        Assert.False(YangguJourney.Load("1|51").Depart());
        var j=Ready();
        Assert.AreEqual(Street.Warrant,j.StreetStep);
        Assert.True(j.Depart());
        Assert.True(YangguJourney.Load(j.Save()).Departed);
        Assert.False(YangguJourney.Load("2|51|1|1").Departed);
        Assert.False(YangguJourney.Load("2|4155|99|1").Departed);
    }
    [Test] public void LootAndProgressAreUnique()
    {
        var j=Ready(); j.Depart();
        Assert.False(j.Secure(2));
        for(int i=0;i<Highway.Count;i++){
            Assert.True(j.Secure(i));
            Assert.False(j.Secure(i));
            Assert.True(j.Collect(i));
            Assert.False(j.Collect(i));
            j=YangguJourney.Load(j.Save());
            Assert.AreEqual(i+1,j.Posts);
        }
        Assert.False(j.Finished); Assert.True(j.Finish()); Assert.False(j.Finish());
        Assert.True(YangguJourney.Load(j.Save()).Finished);
        Assert.AreEqual(300,j.Xp);
        Assert.False(j.Secure(Highway.Count));
        Assert.True(j.HasStaff);
        Assert.True(j.Saber);
    }
    [Test] public void AmbushTurnsAndRetry()
    {
        var j=Ready(); j.Depart();
        var h=new Highway(j);
        for(int i=0;i<2400 && h.Hp>0;i++){
            h.Tick(0,h.Active?0:1,false,false,false);
            Assert.LessOrEqual(h.Foes.FindAll(x=>x.Tell>0).Count,1);
        }
        Assert.AreEqual(0,h.Hp); Assert.AreEqual(0,j.Posts);
        h.Retry(); Assert.AreEqual(j.MaxHp,h.Hp); Assert.False(h.Active);
    }
    [TestCase(true)]
    [TestCase(false)]
    public void Defend(bool roll)
    {
        var j=Ready();j.Depart();
        var h=new Highway(j);
        for(int i=0;i<1600;i++){
            h.Tick(0,h.Active?0:1,false,false,false);
            if(h.Foes.Exists(x=>x.Tell==4))break;
        }
        Assert.True(h.Foes.Exists(x=>x.Tell==4));
        for(int i=0;i<5;i++)h.Tick(0,0,false,roll,!roll);
        Assert.AreEqual(j.MaxHp,h.Hp);
        Assert.Less(h.Energy,100);
        if(!roll)Assert.Greater(h.Counter,0);
    }

    [Test] public void SecondCheckpointRetriesKeepUnclaimedDrop()
    {
        var j=Ready();j.Depart();j.Secure(0);
        var h=new Highway(YangguJourney.Load(j.Save()));
        Assert.AreEqual(37,h.Z);
        for(int i=0;i<3200 && h.Hp>0;i++)h.Tick(0,h.Active?0:1,false,false,false);
        Assert.AreEqual(0,h.Hp);
        h.Retry();Assert.AreEqual(37,h.Z);Assert.False(h.Active);
        Assert.True(h.Journey.Available(0));
        Assert.AreEqual(250,h.Journey.Xp);
        Assert.True(h.Journey.Collect(0));
        h.Retry();
        Assert.False(h.Journey.Available(0));
    }
    [Test] public void ReinforcementsDoNotOpenGateOrPayEarly()
    {
        var j=Ready();j.Depart();
        var h=new Highway(j);
        h.Z=17; h.Tick(0,0,false,false,false);
        foreach(var foe in h.Foes)foe.Hp=0;
        h.Tick(0,0,false,false,false);
        Assert.True(h.Active);
        Assert.AreEqual(0,j.Posts);
        Assert.AreEqual(200,j.Xp);
        Assert.NotNull(h.Nearest());
    }
    [Test] public void LongGuardDoesNotGrantFreeCounter()
    {
        var j=Ready();j.Depart();
        var h=new Highway(j);h.Z=18;
        for(int i=0;i<240 && h.Hp==j.MaxHp;i++)h.Tick(0,0,false,false,true);
        Assert.AreEqual(0,h.Counter);
        Assert.Less(h.Hp,j.MaxHp); Assert.Greater(h.Hp,j.MaxHp-10);
    }
}
