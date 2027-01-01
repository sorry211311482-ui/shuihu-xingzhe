using NUnit.Framework;
using Xingzhe.Progression;

public class ReunionTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void BothExitsStopBeforeTakingTheYoke(bool skip)
    {
        var journey=YangguJourney.Load("1|51");
        var scene=new Reunion();
        Assert.False(scene.Begin(journey));
        journey.AdvanceStreet(Street.Entry);
        Assert.True(scene.Begin(journey));
        Assert.False(scene.Begin(journey));
        scene.Step(journey,2,false);
        Assert.True(scene.Playing);
        Assert.AreEqual(Street.Crowd,YangguJourney.Load(journey.Save()).StreetStep);
        Assert.True(scene.Step(journey,skip ? 0 : Reunion.Duration,skip));
        Assert.False(scene.Playing);
        Assert.False(scene.Step(journey,1,true));
        var restored=YangguJourney.Load(journey.Save());
        Assert.AreEqual(Street.Brother,restored.StreetStep);
        Assert.False(scene.Begin(restored));
        Assert.AreEqual(200,restored.Xp);
        Assert.True(restored.AdvanceStreet(Street.Brother));
    }
}
