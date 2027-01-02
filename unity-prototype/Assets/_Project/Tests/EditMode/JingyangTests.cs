using NUnit.Framework;
using Xingzhe.Arena;

public class JingyangTests
{
    static JingyangRun Arrive(int cups, int side = 0)
    {
        var r = new JingyangRun();
        r.Use();
        Assert.AreEqual(Stage.Forest, r.StageNow);
        for (int i=0; i<175; i++)
        {
            r.Tick(.02f, i<60 ? side : i<120 ? -side : 0, 1);
            if (side != 0 && i==70)
            {
                Assert.IsFalse(r.Clue);
                r.Use();
            }
        }
        if (side != 0) Assert.IsTrue(r.Clue);
        for (int i=0; i<cups; i++) r.Drink();
        r.Use();
        Assert.AreEqual(Stage.Hill, r.StageNow);
        for (int i=0; i<110; i++) r.Tick(.02f,0,1);
        r.Use();
        for (int i=0; i<120; i++) r.Tick(.02f,0,1);
        r.Use();
        Assert.AreEqual(Stage.Fight, r.StageNow);
        return r;
    }

    [Test] public void DetourAndRetryPreserveChoice()
    {
        var r = Arrive(5,-1);
        for(int i=0;i<2000;i++) r.Tick(.02f,0,0);
        Assert.AreEqual(Stage.Lost,r.StageNow);
        r.Use();
        Assert.AreEqual(Stage.Fight,r.StageNow);
        Assert.AreEqual(3,r.Cups);
        Assert.AreEqual(100,r.Health);
        Assert.AreEqual(3,r.Stick);
    }

    [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
    public void CanWinWithFists(int cups)
    {
        var r = Arrive(cups);
        r.Hit();
        Assert.AreEqual(3,r.Stick);
        for(int i=0;i<1500 && r.StageNow==Stage.Fight;i++)
        {
            if(r.Warning && r.Timer<.09f) r.Dodge();
            if(r.Distance<2) r.Hit();
            r.Tick(.02f,0,0);
        }
        Assert.AreEqual(0,r.Stick);
        Assert.AreEqual(Stage.Won,r.StageNow);
        Assert.AreEqual(100,r.Health);
    }

    [Test] public void BreakAllowsImmediateDodgeAndDeathRestoresStaff()
    {
        var r=Arrive(0);
        for(int i=0;i<500 && r.Stick>0;i++)
        {
            r.Tick(.02f,0,0);
            if (r.Distance<2) r.Hit();
        }
        Assert.AreEqual(0,r.Stick);
        r.Dodge();
        Assert.Greater(r.Evasion,0);
        for(int i=0;i<1000;i++) r.Tick(.02f,0,0);
        Assert.AreEqual(Stage.Lost,r.StageNow);
        r.Use();
        Assert.AreEqual(3,r.Stick);
        Assert.AreEqual(120,r.TigerHealth);
    }

    [Test] public void DrinkingRaisesBothDamageAndExposure()
    {
        var a=Arrive(0);
        var b=Arrive(3);
        Assert.Greater(b.Power,a.Power);
        Assert.Greater(b.Risk,a.Risk);
    }
}
