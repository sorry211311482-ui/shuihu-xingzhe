using NUnit.Framework;
using UnityEngine;
using Xingzhe.Progression;
using Cue = Xingzhe.Progression.ShiHengSpeech.Cue;

public class ShiHengTests
{
    Highway.Foe boss, ally;
    Highway road;
    [SetUp] public void Start()
    {
        var journey=YangguJourney.Load("1|4155"); journey.Depart(); road=new Highway(journey);
        road.Foes.Clear();
        road.Foes.Add(boss=new Highway.Foe(2,0,0));
        road.Foes.Add(ally=new Highway.Foe(1,0,0));
        road.Active=true;
        road.Speech.Step(road);
    }
    [Test] public void EntryExpiresOnce()
    {
        Assert.AreEqual(Cue.Entrance,road.Speech.Current);
        Assert.AreEqual("打虎的？我这儿也有头虎！",road.Speech.Line);
        for(int i=0;i<151;i++) road.Speech.Step(road);
        Assert.AreEqual(Cue.None,road.Speech.Current);
        Assert.IsNull(road.Speech.Line);
    }
    [Test] public void HalfAndRetry()
    {
        boss.Hp=260;
        road.Speech.Step(road);
        Assert.AreEqual(Cue.HalfHealth,road.Speech.Current);
        Assert.AreEqual("好身手！再接我一招！",road.Speech.Line);
        road.Retry();
        Assert.AreEqual(Cue.None,road.Speech.Current);
        Assert.IsNull(road.Speech.Line);
    }
    [TestCase(1,"弟兄们，拦住他！")]
    [TestCase(0,"这条道……老子还守得住！")]
    public void SkipHalf(int hp,string expected)
    {
        ally.Hp=hp;
        boss.Hp=104;
        road.Speech.Step(road);
        Assert.AreEqual(hp>0?Cue.CallAllies:Cue.StandAlone,road.Speech.Current);
        Assert.AreEqual(expected,road.Speech.Line);
        ally.Hp=0;
        road.Speech.Step(road);
        Assert.AreEqual(hp>0?null:expected,road.Speech.Line);
        boss.Hp=0;
        road.Speech.Step(road);
        Assert.IsNull(road.Speech.Line);
    }

    [Test]
    public void CallStopsOnlyAfterTheLastAllyFalls()
    {
        var secondAlly = new Highway.Foe(0, 0, 0);
        road.Foes.Add(secondAlly);
        boss.Hp = boss.Max / 5;
        road.Speech.Step(road);
        Assert.AreEqual(Cue.CallAllies, road.Speech.Current);

        ally.Hp = 0;
        road.Speech.Step(road);
        Assert.AreEqual(Cue.CallAllies, road.Speech.Current);

        secondAlly.Hp = 0;
        road.Speech.Step(road);
        Assert.AreEqual(Cue.None, road.Speech.Current);
        road.Speech.Step(road);
        Assert.AreEqual(Cue.None, road.Speech.Current);
    }

    [TestCase(Cue.Entrance, 150)]
    [TestCase(Cue.HalfHealth, 120)]
    [TestCase(Cue.CallAllies, 96)]
    [TestCase(Cue.StandAlone, 138)]
    public void VoiceHasSignalAndFitsTheSubtitleWindow(Cue cue, int ticks)
    {
        var clip = Resources.Load<AudioClip>("ShiHeng/" + cue);
        Assert.IsNotNull(clip, cue.ToString());
        Assert.That(clip.length, Is.InRange(.6f, ticks / 60f));
        var samples = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(samples, 0));
        Assert.IsTrue(System.Array.Exists(samples, sample => Mathf.Abs(sample) > .05f));
    }
}
