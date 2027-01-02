using NUnit.Framework;
using Xingzhe.Progression;

public class HighwayCounterFeedbackTests
{
    const string BreakFeedback = "破招";
    const string CounterPrompt = "破招 · 趁势反击";

    static Highway CreateRoad(int slot)
    {
        var journey = YangguJourney.Load("1|4155");
        Assert.That(journey.Depart(), Is.True);
        Assert.That(journey.ClaimStaff(), Is.True);
        Assert.That(journey.Wear(slot), Is.True);
        return new Highway(journey);
    }

    static void ParryWithEnergy(Highway road, int energyAfterGuard)
    {
        road.Z = Highway.First;
        road.Energy = energyAfterGuard + 6;
        var attacker = road.Foes[1];
        attacker.X = 0;
        attacker.Z = road.Z + 1;
        attacker.Tell = 1;
        road.Tick(0, 0, false, false, true);
    }

    [Test]
    public void StaffAtSixEnergyShowsBreakAndCannotStartCounter()
    {
        var road = CreateRoad(2);
        ParryWithEnergy(road, 6);

        Assert.That(road.Energy, Is.EqualTo(6));
        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.Foes[1].State(), Is.EqualTo(FighterState.Stunned));
        Assert.That(road.CounterFrames(), Is.Zero);
        string feedbackAtParry = road.Feedback;

        road.Tick(0, 0, true, false, true);
        Assert.That(road.Swing, Is.Zero);
        Assert.That(feedbackAtParry, Is.EqualTo(BreakFeedback));
    }

    [TestCase(0, 0, 7, false)]
    [TestCase(0, 0, 8, true)]
    [TestCase(0, 1, 8, false)]
    [TestCase(0, 1, 9, true)]
    [TestCase(0, 2, 12, false)]
    [TestCase(0, 2, 13, true)]
    [TestCase(1, 0, 9, false)]
    [TestCase(1, 0, 10, true)]
    [TestCase(2, 0, 11, false)]
    [TestCase(2, 0, 12, true)]
    public void FeedbackAndAttackAgreeAtMoveThreshold(int slot, int priorPunches, int energy, bool canCounter)
    {
        var road = CreateRoad(slot);
        for (int i = 0; i < priorPunches; i++)
        {
            road.Tick(0, 0, true, false, false);
            while (road.Swing > 0)
                road.Tick(0, 0, false, false, false);
        }
        Assert.That(road.Combo, Is.EqualTo(priorPunches));

        ParryWithEnergy(road, energy);
        Assert.That(road.Energy, Is.EqualTo(energy));
        Assert.That(road.CounterFrames() > 0, Is.EqualTo(canCounter));
        Assert.That(road.Feedback, Is.EqualTo(canCounter ? CounterPrompt : BreakFeedback));

        road.Tick(0, 0, true, false, true);
        Assert.That(road.State(), Is.EqualTo(canCounter ? FighterState.Riposte : FighterState.Parry));
        Assert.That(road.Energy, Is.EqualTo(canCounter ? 0 : energy));
        Assert.That(road.Feedback, Is.EqualTo(BreakFeedback));
    }

    [Test]
    public void DodgeHidesCounterPromptWithEnoughEnergyRemaining()
    {
        var road = CreateRoad(2);
        ParryWithEnergy(road, 50);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));

        road.Tick(0, 0, true, true, false);

        Assert.That(road.State(), Is.EqualTo(FighterState.Dodge));
        Assert.That(road.Energy, Is.GreaterThanOrEqualTo(12));
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Flash, Is.Positive);
        Assert.That(road.Feedback, Is.EqualTo(BreakFeedback));
    }

    [Test]
    public void TakingAHitReplacesCounterPrompt()
    {
        var road = CreateRoad(2);
        ParryWithEnergy(road, 50);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));

        var attacker = road.Foes[0];
        attacker.X = 1;
        attacker.Z = road.Z + 1;
        attacker.Tell = 1;
        road.Tick(0, 0, false, false, false);

        Assert.That(road.State(), Is.EqualTo(FighterState.Hurt));
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Feedback, Does.StartWith("受击"));
    }

    [Test]
    public void StartingCounterHidesPromptBeforeTheAttackLands()
    {
        var road = CreateRoad(2);
        ParryWithEnergy(road, 24);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));

        road.Tick(0, 0, true, false, true);

        Assert.That(road.State(), Is.EqualTo(FighterState.Riposte));
        Assert.That(road.Phase, Is.LessThan(road.Move.Impact));
        Assert.That(road.Energy, Is.EqualTo(12));
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Feedback, Is.EqualTo(BreakFeedback));
    }

    [Test]
    public void SwitchingWeaponsUpdatesPromptBeforeTheNextTick()
    {
        var road = CreateRoad(1);
        ParryWithEnergy(road, 10);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));

        Assert.That(road.Journey.Wear(2), Is.True);
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Feedback, Is.EqualTo(BreakFeedback));

        Assert.That(road.Journey.Wear(0), Is.True);
        Assert.That(road.CounterFrames(), Is.Positive);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));
        road.Tick(0, 0, true, false, true);
        Assert.That(road.State(), Is.EqualTo(FighterState.Riposte));
        Assert.That(road.Energy, Is.EqualTo(2));
    }

    [Test]
    public void RetryClearsTheBreakAndCounterPrompt()
    {
        var road = CreateRoad(2);
        ParryWithEnergy(road, 12);
        Assert.That(road.Feedback, Is.EqualTo(CounterPrompt));

        road.Retry();

        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(road.Flash, Is.Zero);
        Assert.That(road.Feedback, Is.Empty);
    }
}
