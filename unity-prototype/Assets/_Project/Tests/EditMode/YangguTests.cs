using NUnit.Framework;
using Xingzhe.Progression;

public class YangguTests
{
    [Test] public void OnlyFirstVictoryPaysAndLootRequiresPickup()
    {
        var p = new YangguJourney();
        Assert.False(p.TakeLoot());
        Assert.False(p.EquipBlade());
        Assert.False(p.StartDuel());
        Assert.True(p.ClearTiger());
        Assert.False(p.ClearTiger());
        Assert.AreEqual(100,p.Xp);
        Assert.AreEqual(2,p.Level);
        Assert.True(p.AcceptPost());
        Assert.False(p.AcceptPost());
        Assert.True(p.Chapters.Moves.IsUnlocked("wusong_iron_elbow_counter"));
        Assert.False(p.EquipBlade());
        Assert.True(p.TakeLoot());
        Assert.False(p.TakeLoot());
        Assert.True(p.EquipBlade());
        Assert.True(p.WearBracers());
        Assert.Greater(p.Reach,1.6f);
        Assert.Greater(p.MaxHp,110);
        var loaded = YangguJourney.Load(p.Save());
        Assert.AreEqual(p.Save(),loaded.Save());
        Assert.False(loaded.ClearTiger());
        Assert.True(loaded.Blade && loaded.Braced);
    }

    [TestCase(true)] [TestCase(false)]
    public void DeathDoesNotPayAndReplayNeverDuplicates(bool armed)
    {
        var p = new YangguJourney();
        p.ClearTiger();
        p.AcceptPost();
        p.TakeLoot();
        if (armed) p.EquipBlade();
        p.WearBracers();
        Assert.True(p.StartDuel());
        Assert.False(p.StartDuel());
        Assert.False(p.EquipBlade());
        for(int i=0;i<600;i++) p.Step(1,false,false);
        Assert.AreEqual(0,p.Hp);
        Assert.AreEqual(100,p.Xp);
        for(int round=0;round<2;round++)
        {
            Assert.True(p.StartDuel());
            Assert.AreEqual(p.MaxHp,p.Hp);
            for(int i=0;i<300;i++) p.Step(1,true,p.Windup==5);
            Assert.AreEqual(0,p.EnemyHp);
            Assert.AreEqual(p.MaxHp,p.Hp);
            Assert.AreEqual(3,p.Level);
            Assert.AreEqual(200,p.Xp);
            if (round==0)
            {
                p=YangguJourney.Load(p.Save());
                Assert.True(p.ClaimStaff());
                Assert.True(p.EquipStaff());
                Assert.False(p.Blade);
            }
            Assert.False(p.ClaimStaff());
            p=YangguJourney.Load(p.Save());
            Assert.True(p.RoadClear);
        }
    }

    [Test] public void OldFirstClearSkipsTigerWithoutDuplicatingGourd()
    {
        var old = new PlayerSaveData();
        old.CompleteChapter(1);
        var p = YangguJourney.Load("",old);
        Assert.True(p.TigerClear);
        Assert.False(p.ClearTiger());
        Assert.AreEqual(1,p.Chapters.Gourd.Level);
        Assert.False(p.ClaimStaff());
        Assert.False(p.TakeLoot());
        Assert.True(p.AcceptPost());
    }

    [Test] public void UnclaimedDropSurvivesReloadAndBreakOnlyLastsOneDuel()
    {
        var p = new YangguJourney();
        p.ClearTiger(true);
        p.AcceptPost();
        p.TakeLoot();
        p.StartDuel();
        for (int i=0;i<300;i++) p.Step(1,true,p.Windup==5);
        var loaded=YangguJourney.Load(p.Save());
        Assert.True(loaded.KnowsHunter);
        Assert.True(loaded.ClaimStaff());
        Assert.True(loaded.EquipStaff());
        Assert.True(loaded.StartDuel());
        for (int i=0;i<69;i++) loaded.Step(2.6f,true,false);
        Assert.AreEqual(0,loaded.Durability);
        Assert.AreEqual(1.6f,loaded.Reach);
        for (int i=0;i<500;i++) loaded.Step(1,false,false);
        Assert.True(loaded.StartDuel());
        Assert.AreEqual(3,loaded.Durability);
        Assert.AreEqual(2.8f,loaded.Reach);
        Assert.AreEqual(200,loaded.Xp);
    }

    [Test] public void BladeReachesPastFists()
    {
        foreach(bool armed in new[]{false,true})
        {
            var p = new YangguJourney();
            p.ClearTiger();
            p.AcceptPost();
            p.TakeLoot();
            if(armed) p.EquipBlade();
            p.StartDuel();
            p.Step(2,true,false);
            Assert.AreEqual(armed,p.EnemyHp<100);
        }
    }

    [TestCase("1|1024")] [TestCase("1|4")] [TestCase("2|3")] [TestCase(null)]
    public void BadSaveCannotGrantGear(string data)
    {
        Assert.AreEqual(1,YangguJourney.Load(data).Level);
    }
}
