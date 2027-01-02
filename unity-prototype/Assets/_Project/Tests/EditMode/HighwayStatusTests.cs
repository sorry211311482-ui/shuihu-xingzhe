using NUnit.Framework;
using Xingzhe.Progression;

public class HighwayStatusTests
{
    static Highway Duel()
    {
        var journey = YangguJourney.Load("1|4155");
        journey.Depart();
        var road = new Highway(journey);
        road.Z = Highway.First;
        road.Foes[0].Z = road.Z + 1;
        road.Foes[0].Tell = 1;
        road.Tick(0,0,false,false,true);
        return road;
    }

    [Test] public void RetryClearsCounterPoseAndGuardAge()
    {
        var r = Duel();
        r.Tick(0,0,true,false,true);
        Assert.True(r.Riposte);
        r.Retry();
        Assert.False(r.Riposte);
        Assert.Zero(r.GuardAge);
    }

    [Test] public void ParryAndStunExpireIndependently()
    {
        var r = Duel();
        Assert.AreEqual(45, r.CounterFrames());
        Assert.AreEqual(FighterState.Stunned, r.Foes[0].State());
        Assert.AreEqual(FighterState.Idle, r.Foes[1].State());
        for(int i=0;i<45;i++) r.Tick(0,0,false,false,false);
        Assert.Zero(r.CounterFrames());
        Assert.AreEqual(7,r.Foes[0].Stun);
        Assert.AreEqual(FighterState.Stunned, r.Foes[0].State());
    }

    [Test] public void CounterRequiresEnergyAndEndsOnInput()
    {
        var r = Duel();
        r.Energy = 1;
        Assert.Zero(r.CounterFrames());
        r.Energy = 80;
        r.Tick(0,0,true,false,true);
        Assert.AreEqual(FighterState.Riposte, r.State());
        Assert.Zero(r.CounterFrames());
        r.Retry();
        Assert.AreEqual(FighterState.Idle, r.State());
    }

    [Test] public void BossPhaseIndependentOfActionAndHiddenOnDeath()
    {
        var r = Duel();
        var boss = new Highway.Foe(2,0,20){Hp=261,Tell=12};
        r.Foes.Add(boss);
        Assert.AreSame(boss,r.LiveBoss());
        Assert.False(boss.Furious);
        boss.Hp--;
        Assert.True(boss.Furious);
        Assert.AreEqual(FighterState.Windup,boss.State());
        boss.Hp=0;
        Assert.AreEqual(FighterState.Down,boss.State());
        Assert.IsNull(r.LiveBoss());
        r.Hp=0;
        Assert.Zero(r.CounterFrames());
        Assert.AreEqual(FighterState.Down,r.State());
    }

    [Test] public void LastTickCannotStartAnotherCounter()
    {
        var r = Duel();
        for (int i=0;i<44;i++) r.Tick(0,0,false,false,false);
        Assert.AreEqual(1,r.Counter);
        Assert.Zero(r.CounterFrames());
        r.Tick(0,0,true,false,false);
        Assert.False(r.Riposte);
    }

    [Test] public void HurtOverridesGuardAndRetryRemovesBoss()
    {
        var r = Duel();
        r.Foes.Add(new Highway.Foe(2,0,20));
        r.Energy=10;
        r.Parry=0;
        r.Foes[1].X=0;
        r.Foes[1].Z=r.Z+1;
        r.Foes[1].Tell=1;
        r.Tick(0,0,false,false,true);
        Assert.AreEqual(FighterState.Hurt,r.State());
        Assert.Zero(r.CounterFrames());
        r.Retry();
        Assert.IsNull(r.LiveBoss());
    }
}
