using NUnit.Framework;
using Xingzhe.Progression;

public sealed class ShiHengPostureTests
{
    [Test]
    public void ThirdLandedFinisherInterruptsTheCurrentWindup()
    {
        var road = Duel(out var boss);
        for (int i = 0; i < 8; i++)
        {
            LandSwing(road, boss, i % 3 + 1);
            RestUntilReady(road);
        }

        boss.Recover = 0;
        boss.Tell = 27;
        int hp = road.Hp;
        LandSwing(road, boss, 3);

        Assert.That(boss.Tell, Is.Zero);
        Assert.That(boss.Stun, Is.GreaterThan(0));
        Assert.That(road.Hp, Is.EqualTo(hp));
    }

    [TestCase(1.2f, false, 66f)]
    [TestCase(4.8f, false, 100f)]
    [TestCase(1.2f, true, 100f)]
    public void OnlyAFinisherInsideTheExistingReachAndConeDrainsPosture(
        float range, bool behindPlayerAtContact, float remaining)
    {
        var road = Duel(out var boss);
        LandSwing(road, boss, 1);
        Assert.That(boss.Posture, Is.EqualTo(100f));
        RestUntilReady(road);
        LandSwing(road, boss, 2);
        Assert.That(boss.Posture, Is.EqualTo(100f));
        RestUntilReady(road);

        boss.Z = road.Z + range;
        int hp = boss.Hp;
        StartSwing(road, 3);
        if (behindPlayerAtContact) boss.Z = road.Z - range;
        WaitForContact(road);

        Assert.That(boss.Posture, Is.EqualTo(remaining));
        Assert.That(hp - boss.Hp, Is.EqualTo(remaining == 66f ? road.Journey.Damage + 12 : 0));
        Assert.That(road.Energy, Is.EqualTo(70));
    }

    [Test]
    public void PreciseGuardDamagesPostureButStillNeedsEnoughEnergyToCounter()
    {
        var road = Duel(out var boss);
        Assert.That(road.Journey.ClaimStaff(), Is.True);
        Assert.That(road.Journey.Wear(2), Is.True);
        road.Energy = 12;
        boss.Tell = 1;
        Tick(road, guard: true);

        Assert.That(boss.Posture, Is.EqualTo(64f));
        Assert.That(boss.Stun, Is.EqualTo(52));
        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.Energy, Is.EqualTo(6));
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Feedback, Is.EqualTo("破招"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnOutOfReachAttackOrAHeldBlockDoesNotDamagePosture(bool outOfReach)
    {
        var road = Duel(out var boss);
        int hp = road.Hp;
        if (outOfReach) boss.Z = road.Z + 3f;
        else for (int i = 0; i < 14; i++) Tick(road, guard: true);
        boss.Tell = 1;
        Tick(road, guard: true);

        Assert.That(boss.Posture, Is.EqualTo(100f));
        Assert.That(road.Hp, Is.EqualTo(outOfReach ? hp : hp - 7));
        Assert.That(road.Energy, Is.EqualTo(outOfReach ? 94 : 76));
        Assert.That(road.CounterFrames(), Is.Zero);
    }

    [Test]
    public void GuardAgainstAnAllyLeavesShiHengAtFullPosture()
    {
        var road = Duel(out var boss);
        var ally = new Highway.Foe(1, 1, road.Z + 1);
        road.Foes.Add(ally);
        Parry(road, ally);

        Assert.That(boss.Posture, Is.EqualTo(100f));
        Assert.That(ally.MaxPosture, Is.Zero);
        Assert.That(road.CounterFrames(), Is.EqualTo(45));
        Assert.That(road.Feedback, Is.EqualTo("破招 · 趁势反击"));
    }

    [Test]
    public void RecoveryNeedsContinuousDistanceAndIgnoresHitstop()
    {
        var road = Duel(out var boss);
        for (int combo = 1; combo <= 3; combo++)
        {
            LandSwing(road, boss, combo);
            RestUntilReady(road);
        }
        Tick(road, 200);
        Assert.That(boss.Posture, Is.EqualTo(66f));

        boss.Z = road.Z + 5;
        Tick(road, 119);
        Assert.That(boss.Posture, Is.EqualTo(66f));
        boss.Z = road.Z + 1.2f;
        Tick(road);

        boss.Z = road.Z + 5;
        road.Freeze = 10;
        Tick(road, 130);
        Assert.That(boss.Posture, Is.EqualTo(66f));
        Tick(road, 30);
        Assert.That(boss.Posture, Is.EqualTo(76f).Within(.001f));
        Tick(road, 200);
        Assert.That(boss.Posture, Is.EqualTo(100f));
    }

    [Test]
    public void FollowupDoesNotExtendTheBreakAndRebreakNeedsRecoveredPosture()
    {
        var road = Duel(out var boss);
        for (int i = 0; i < 3; i++) Parry(road, boss);
        Assert.That(boss.PostureBroken, Is.True);
        Assert.That(boss.Stun, Is.EqualTo(72));
        Assert.That(boss.Posture, Is.Zero);

        LandSwing(road, boss, 1);
        Assert.That(road.Riposte, Is.True);
        Assert.That(boss.Stun, Is.EqualTo(72 - road.Move.Impact));
        for (int i = 0; i < 80 && boss.PostureBroken; i++) Tick(road);
        Assert.That(boss.PostureBroken, Is.False);
        Assert.That(boss.Stun, Is.Zero);
        Assert.That(boss.Tell, Is.Positive, "The boss can attack again as soon as the window ends.");

        Parry(road, boss);
        Assert.That(boss.Posture, Is.Zero);
        Assert.That(boss.Stun, Is.Zero, "Rebracing protects against renewed stun.");
        Assert.That(road.CounterFrames(), Is.Positive);

        boss.Recover = 900;
        boss.Strike = 0;
        boss.Z = road.Z + 5;
        Tick(road, 240);
        Assert.That(boss.Posture, Is.EqualTo(40f).Within(.001f));
        boss.Z = road.Z + 1.2f;
        Parry(road, boss);
        Assert.That(boss.Posture, Is.EqualTo(40f).Within(.001f));
        boss.Recover = 900;
        boss.Stun = boss.Strike = 0;
        boss.Z = road.Z + 5;
        Tick(road, 180);
        Assert.That(boss.Posture, Is.EqualTo(60f).Within(.001f));

        boss.Z = road.Z + 1.2f;
        Parry(road, boss);
        Assert.That(boss.Posture, Is.EqualTo(24f).Within(.001f));
        Parry(road, boss);
        Assert.That(boss.PostureBroken, Is.True);
    }

    [Test]
    public void TheOldStanceDamageReductionAndExactHalfHealthThresholdStillApply()
    {
        var road = Duel(out var boss);
        int reducedDamage = road.Journey.Damage / 3;
        boss.Hp = boss.Max / 2 + reducedDamage;
        boss.Recover = 0;
        Assert.That(boss.Furious, Is.False);
        Assert.That(boss.Windup, Is.EqualTo(51));

        LandSwing(road, boss, 1);

        Assert.That(boss.Hp, Is.EqualTo(260));
        Assert.That(boss.Furious, Is.True);
        Assert.That(boss.Windup, Is.EqualTo(34));
        Assert.That(boss.Posture, Is.EqualTo(100f));
        Assert.That(road.Energy, Is.EqualTo(92));
    }

    static Highway Duel(out Highway.Foe boss)
    {
        var journey = YangguJourney.Load("1|4155");
        Assert.That(journey.Depart(), Is.True);
        Assert.That(journey.Secure(0), Is.True);
        var road = new Highway(journey) { Z = Highway.Second, Active = true, Wave = 2 };
        road.Foes.Clear();
        boss = new Highway.Foe(2, 0, road.Z + 1.2f) { Recover = 1500 };
        road.Foes.Add(boss);
        return road;
    }

    static void LandSwing(Highway road, Highway.Foe boss, int combo)
    {
        boss.X = road.X;
        boss.Z = road.Z + 1.2f;
        int hp = boss.Hp;
        StartSwing(road, combo);
        WaitForContact(road);
        Assert.That(boss.Hp, Is.LessThan(hp));
    }

    static void StartSwing(Highway road, int combo)
    {
        Tick(road, attack: true);
        Assert.That(road.Swing, Is.Positive);
        Assert.That(road.Combo, Is.EqualTo(combo));
    }

    static void WaitForContact(Highway road)
    {
        int impacts = road.Contacts;
        for (int i = 0; i < 45 && road.Contacts == impacts; i++) Tick(road);
        Assert.That(road.Contacts, Is.EqualTo(impacts + 1));
    }

    static void RestUntilReady(Highway road)
    {
        for (int i = 0; i < 50 && (road.Swing > 0 || road.Freeze > 0); i++) Tick(road);
        Assert.That(road.Swing + road.Freeze, Is.Zero);
    }

    static void Parry(Highway road, Highway.Foe attacker)
    {
        Tick(road);
        attacker.Tell = 1;
        Tick(road, guard: true);
    }

    static void Tick(Highway road, int ticks)
    {
        for (int i = 0; i < ticks; i++) Tick(road);
    }

    static void Tick(Highway road, bool attack = false, bool guard = false) =>
        road.Tick(0, 0, attack, false, guard);
}
