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

    [Test]
    public void WaitForTheLastShotBeforeHandingBackControl()
    {
        var journey=YangguJourney.Load("1|51");
        journey.AdvanceStreet(Street.Entry);
        var scene=new Reunion();
        scene.Begin(journey);
        Assert.False(scene.Step(journey,34.99f,false));
        Assert.True(scene.Step(journey,.02f,false));
    }

    [TestCase(1.0f,2.5f,"街坊：武都头！")]
    [TestCase(2.65f,4.5f,"街坊：打虎的那位！")]
    [TestCase(5.1f,6.5f,"人声里：二郎。")]
    [TestCase(9.5f,10.95f,"人声里：二郎！")]
    [TestCase(17.2f,18.8f,"武松：哥哥？")]
    [TestCase(21.1f,23.75f,"武大：我叫你三条街了。")]
    [TestCase(25.5f,27.4f,"武大：手给我瞧瞧。")]
    [TestCase(30.5f,32.4f,"武松：还挑得动。")]
    public void CaptionTiming(float begin,float end,string text)
    {
        var journey=YangguJourney.Load("1|51");
        journey.AdvanceStreet(Street.Entry);
        var scene=new Reunion();
        scene.Begin(journey);
        scene.Step(journey,begin-.01f,false);
        Assert.AreEqual("",scene.Subtitle);
        scene.Step(journey,.02f,false);
        Assert.AreEqual(text,scene.Subtitle);
        scene.Step(journey,end-begin,false);
        Assert.AreEqual("",scene.Subtitle);
    }
}
