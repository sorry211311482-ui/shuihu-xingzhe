using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;

public class HighwayFeedbackHudProbeTests
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    GameObject root;

    static FieldInfo Field(string name) => typeof(HighwayView).GetField(name, PrivateInstance);
    static void Invoke(HighwayView view, string name) =>
        typeof(HighwayView).GetMethod(name, PrivateInstance).Invoke(view, null);

    static string ReadLabel(HighwayView view, string field)
    {
        var label = Field(field).GetValue(view);
        return (string)label.GetType().GetProperty("text").GetValue(label);
    }

    [TearDown]
    public void Cleanup()
    {
        if (root) Object.DestroyImmediate(root);
    }

    static Highway ParryAtFinalWave(int slot, int energy)
    {
        var journey = YangguJourney.Load("1|4155");
        Assert.That(journey.Depart(), Is.True);
        Assert.That(journey.Secure(0), Is.True);
        Assert.That(journey.ClaimStaff(), Is.True);
        Assert.That(journey.Wear(slot), Is.True);
        var road = new Highway(journey)
        {
            Wave = 2, Z = Highway.Second, Hp = 128, Energy = energy + 6
        };
        road.Foes.Clear();
        road.Foes.Add(new Highway.Foe(2, 1.3f, road.Z + 2) { Hp = 224, Recover = 30 });
        road.Foes.Add(new Highway.Foe(0, 0, road.Z + 1) { Tell = 1 });
        road.Tick(0, 0, false, false, true);
        Assert.That(road.Foes[1].State(), Is.EqualTo(FighterState.Stunned));
        return road;
    }

    Transform Child(string name, Vector3 position)
    {
        var child = new GameObject(name).transform;
        child.SetParent(root.transform, false);
        child.position = position;
        return child;
    }

    HighwayView BuildHud(Highway road)
    {
        root = new GameObject("Highway HUD probe");
        var view = root.AddComponent<HighwayView>();
        var camera = Child("Camera", new Vector3(0, 2, road.Z - 5)).gameObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.aspect = 16f / 9f;
        view.Men = new[]
        {
            Child("Unused", Vector3.zero),
            Child("Boss", new Vector3(road.Foes[0].X, 0, road.Foes[0].Z)),
            Child("Attacker", new Vector3(road.Foes[1].X, 0, road.Foes[1].Z))
        };
        Field("h").SetValue(view, road);
        Field("lens").SetValue(view, camera);
        Field("font").SetValue(view, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        var voice = root.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        Field("voice").SetValue(view, voice);
        Field("voiceClips").SetValue(view, new AudioClip[5]);
        Invoke(view, "BuildHud");
        return view;
    }

    static void ExpectHud(HighwayView view, int energy, string feedback, string action)
    {
        Invoke(view, "RefreshHud");
        Invoke(view, "DrawVitals");
        Assert.That(ReadLabel(view, "heroEnergy"), Is.EqualTo($"力  {energy}/100"));
        Assert.That(ReadLabel(view, "feedback"), Is.EqualTo(feedback));
        Assert.That(ReadLabel(view, "heroAction"), Is.EqualTo(action));
    }

    [TestCase(6, "破招", "招架")]
    [TestCase(12, "破招 · 趁势反击", "可反击")]
    public void FinalWaveStaffParryUpdatesActualHudLabels(int energy, string feedback, string action)
    {
        var road = ParryAtFinalWave(2, energy);
        var view = BuildHud(road);
        ExpectHud(view, energy, feedback, action);
        Assert.That(ReadLabel(view, "bossHp"), Is.EqualTo("224 / 520"));
        Assert.That(ReadLabel(view, "title"), Is.EqualTo("驿院   3 / 3"));
    }

    [Test]
    public void SwitchingWeaponsAndStartingCounterRefreshesHudBeforeNextImpact()
    {
        var road = ParryAtFinalWave(1, 10);
        var view = BuildHud(road);
        ExpectHud(view, 10, "破招 · 趁势反击", "可反击");

        Assert.That(road.Journey.Wear(2), Is.True);
        ExpectHud(view, 10, "破招", "招架");

        Assert.That(road.Journey.Wear(0), Is.True);
        ExpectHud(view, 10, "破招 · 趁势反击", "可反击");
        road.Tick(0, 0, true, false, true);
        ExpectHud(view, 2, "破招", "铁肘反击");
    }
}
