using NUnit.Framework;
using Xingzhe.Arena;
using Xingzhe.Weapons;

namespace Xingzhe.Tests
{
    public class JingyanggangTests
    {
        static Jingyanggang Fight(bool more)
        {
            var run = new Jingyanggang();
            Assert.False(run.StartFight());
            Assert.True(run.Choose(more));
            Assert.False(run.Choose(!more));
            Assert.True(run.StartFight());
            Assert.False(run.StartFight());
            return run;
        }

        [Test]
        public void WineTradesRecoveryForDamage()
        {
            var stop = Fight(false);
            var more = Fight(true);
            Assert.AreEqual(56, stop.Wine);
            Assert.AreEqual(90, more.Wine);
            stop.Step(1, true, false);
            more.Step(1, true, false);
            Assert.Less(more.TigerHp, stop.TigerHp);
            Assert.Greater(more.Recovery, stop.Recovery);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BreakOnContactAndFinishWithSameButton(bool more)
        {
            var run = Fight(more);
            run.Step(6, true, false);
            Assert.AreEqual(3, run.Durability);
            for (int i = 0; i < 3; i++)
            {
                while (run.Recovery > 0) run.Step(8, false, false);
                run.Step(1, true, i == 2);
            }
            Assert.True(run.Dodging);
            Assert.AreEqual(WeaponStyle.Unarmed, run.Style);
            Assert.Greater(run.TigerHp, 0);
            float hp = run.TigerHp;
            for (int i = 0; i < 200; i++) run.Step(2.2f, true, false);
            Assert.AreEqual(hp, run.TigerHp);
            for (int i = 0; i < 250; i++) run.Step(1, true, false);
            Assert.AreEqual(ChapterStage.Won, run.Stage);
            Assert.False(run.Retry());
        }

        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void RetryRestoresStoneCheckpoint(bool more, bool broken)
        {
            var run = Fight(more);
            Assert.False(run.Retry());
            for (int i = 0; i < 600; i++)
                run.Step(1, broken && run.Durability > 0, false);
            Assert.AreEqual(ChapterStage.Lost, run.Stage);
            Assert.AreEqual(broken ? 0 : 3, run.Durability);
            Assert.True(run.Retry());
            Assert.AreEqual(100, run.Hp);
            Assert.AreEqual(100, run.TigerHp);
            Assert.AreEqual(3, run.Durability);
            Assert.AreEqual(WeaponStyle.Staff, run.Style);
            Assert.AreEqual(more ? 90 : 56, run.Wine);
            Assert.AreEqual(0, run.Frame);
            Assert.False(run.Choose(!more));
        }

        [Test]
        public void EachTelegraphCanBeDodged()
        {
            var run = Fight(false);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, run.Move);
                do run.Step(1, false, run.Frame == run.StrikeFrame - 5);
                while (run.Frame != 0);
            }
            Assert.AreEqual(100, run.Hp);
        }
    }
}
