using System;
using NUnit.Framework;
using Xingzhe.Arena;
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
public class RoadTagTests
{
    const int Width = 1280;
    const int BadgeWidth = 146;
    const int BadgeHeight = 36;
    const float FrameTime = 1f / 60;

    static void Begin(BadgeLayout layout, int height = 720) =>
        layout.Begin(Width, height, BadgeWidth, BadgeHeight, FrameTime);

    static (float X, float Y) Position(BadgeLayout layout, int slot)
    {
        Assert.That(layout.TryGetPosition(slot, out float x, out float y), Is.True);
        return (x, y);
    }

    static void AssertNoOverlap(BadgeLayout layout, int count)
    {
        for (int i = 0; i < count; i++)
        for (int j = i + 1; j < count; j++)
        {
            var a = Position(layout, i);
            var b = Position(layout, j);
            Assert.That(Math.Abs(a.X - b.X) >= BadgeWidth ||
                        Math.Abs(a.Y - b.Y) >= BadgeHeight, Is.True);
        }
    }

    [TestCase(720)]
    [TestCase(800)]
    public void ThreeTagsFitBesideTheTopEdge(int height)
    {
        var layout = new BadgeLayout();
        Begin(layout, height);
        layout.Submit(0, new object(), .04f, .95f, 1, BadgeLayout.Priority.Normal);
        layout.Submit(1, new object(), .04f, .95f, 1, BadgeLayout.Priority.Locked);
        layout.Submit(2, new object(), .04f, .95f, 1, BadgeLayout.Priority.Attacking);
        layout.Resolve();

        Assert.That(Position(layout, 0).X, Is.EqualTo(79));
        Assert.That(Position(layout, 1).Y, Is.EqualTo(.82f * height - 20).Within(.001f));
        Assert.That(Position(layout, 2).Y, Is.GreaterThan(Position(layout, 0).Y));
        AssertNoOverlap(layout, 3);
    }

    [Test]
    public void NewLockGetsRoomWithoutReorderingTheSameActors()
    {
        var layout = new BadgeLayout();
        object[] actors = { new object(), new object(), new object() };
        float priorLockedY = 0;
        float priorNewLockY = 0;
        for (int frame = 0; frame <= 60; frame++)
        {
            int locked = frame == 0 ? 0 : 2;
            Begin(layout);
            for (int i = 0; i < actors.Length; i++)
                layout.Submit(i, actors[i], .5f, .6f, 1,
                    i == locked ? BadgeLayout.Priority.Locked : BadgeLayout.Priority.Normal);
            layout.Resolve();

            var oldLock = Position(layout, 0);
            var newLock = Position(layout, 2);
            Assert.That(oldLock.Y, Is.GreaterThan(newLock.Y));
            AssertNoOverlap(layout, 3);
            if (frame > 0)
            {
                Assert.That(Math.Abs(oldLock.Y - priorLockedY), Is.LessThan(6));
                Assert.That(Math.Abs(newLock.Y - priorNewLockY), Is.LessThan(6));
            }
            if (frame == 1)
                Assert.That(newLock.Y, Is.GreaterThan(priorNewLockY));
            priorLockedY = oldLock.Y;
            priorNewLockY = newLock.Y;
        }

        Assert.That(priorNewLockY, Is.EqualTo(.6f * 720).Within(.01f));
    }

    [TestCase(720)]
    [TestCase(800)]
    public void MovingIntoAndOutOfAClusterKeepsAllTagsContinuous(int height)
    {
        var layout = new BadgeLayout();
        object boss = new object(), swordsman = new object(), clubman = new object();
        float previousY = 0;
        for (int frame = 0; frame <= 100; frame++)
        {
            float separation = Math.Abs(50 - frame) * 4;
            Begin(layout, height);
            layout.Submit(0, boss, .5f, .65f, 1, BadgeLayout.Priority.Locked);
            layout.Submit(1, swordsman, .5f + separation / Width, .65f, 1, BadgeLayout.Priority.Normal);
            layout.Submit(2, clubman, .5f - separation / Width, .66f, 1, BadgeLayout.Priority.Normal);
            layout.Resolve();

            var label = Position(layout, 1);
            Assert.That(label.X, Is.EqualTo(Width * .5f + separation).Within(.01f));
            if (frame > 0)
                Assert.That(Math.Abs(label.Y - previousY), Is.LessThan(10), $"frame {frame}");
            previousY = label.Y;
            AssertNoOverlap(layout, 3);
        }
    }

    [Test]
    public void NewlyVisibleLockUsesFreeSpaceWithoutMovingExistingTags()
    {
        var layout = new BadgeLayout();
        object first = new object(), second = new object();
        Begin(layout);
        layout.Submit(0, first, .5f, .95f, 1, BadgeLayout.Priority.Attacking);
        layout.Submit(1, second, .5f, .95f, 1, BadgeLayout.Priority.Normal);
        layout.Resolve();
        float top = Position(layout, 0).Y;
        float middle = Position(layout, 1).Y;

        Begin(layout);
        layout.Submit(0, first, .5f, .95f, 1, BadgeLayout.Priority.Attacking);
        layout.Submit(1, second, .5f, .95f, 1, BadgeLayout.Priority.Normal);
        layout.Submit(2, new object(), .5f, .95f, 1, BadgeLayout.Priority.Locked);
        layout.Resolve();

        Assert.That(Position(layout, 0).Y, Is.EqualTo(top).Within(.001f));
        Assert.That(Position(layout, 1).Y, Is.EqualTo(middle).Within(.001f));
        Assert.That(Position(layout, 2).Y, Is.LessThan(middle - BadgeHeight));
        AssertNoOverlap(layout, 3);
    }

    [Test]
    public void ScreenEdgeHidesAndReentryPlacesTheSameActor()
    {
        var layout = new BadgeLayout();
        var actor = new object();

        Begin(layout);
        layout.Submit(0, actor, .01f, .6f, 1, BadgeLayout.Priority.Locked);
        layout.Resolve();
        Assert.That(Position(layout, 0).X, Is.EqualTo(79));

        Begin(layout);
        layout.Submit(0, actor, -.001f, .6f, 1, BadgeLayout.Priority.Locked);
        layout.Submit(1, new object(), .5f, 1.001f, 1, BadgeLayout.Priority.Normal);
        layout.Submit(2, new object(), .5f, .5f, -1, BadgeLayout.Priority.Normal);
        layout.Resolve();
        for (int i = 0; i < 3; i++)
            Assert.That(layout.TryGetPosition(i, out _, out _), Is.False);

        Begin(layout);
        layout.Submit(0, actor, 0, .6f, 1, BadgeLayout.Priority.Locked);
        layout.Resolve();
        Assert.That(Position(layout, 0).X, Is.EqualTo(79));
        Assert.That(Position(layout, 0).Y, Is.EqualTo(.6f * 720).Within(.001f));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ResetOrNewActorInTheSlotDropsTheOldOffset(bool reset)
    {
        var layout = new BadgeLayout();
        var oldActor = new object();
        Begin(layout);
        layout.Submit(0, oldActor, .5f, .6f, 1, BadgeLayout.Priority.Normal);
        layout.Submit(1, new object(), .5f, .6f, 1, BadgeLayout.Priority.Locked);
        layout.Resolve();
        Assert.That(Position(layout, 0).Y, Is.LessThan(.6f * 720 - BadgeHeight));

        if (reset)
        {
            layout.Reset();
            Assert.That(layout.TryGetPosition(0, out _, out _), Is.False);
        }

        Begin(layout);
        layout.Submit(0, reset ? oldActor : new object(), .5f, .6f, 1, BadgeLayout.Priority.Normal);
        layout.Resolve();
        Assert.That(Position(layout, 0).Y, Is.EqualTo(.6f * 720).Within(.001f));
    }
}
