using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Progression;

public sealed class HighwayJarKnockbackTests
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    static Highway Road(int posts, out List<Vector4> sweeps)
    {
        var journey = YangguJourney.Load("1|4155");
        Assert.IsTrue(journey.Depart());
        for (int index = 0; index < posts; index++) Assert.IsTrue(journey.Secure(index));
        var road = new Highway(journey) { Active = true };
        road.Foes.Clear();
        var paths = new List<Vector4>();
        var knockback = typeof(Highway).GetEvent("FoeKnockedBack", PrivateInstance);
        Assert.That(knockback, Is.Not.Null);
        Action<float, float, float, float> record = (x, z, endX, endZ) => paths.Add(new Vector4(x, z, endX, endZ));
        knockback.GetAddMethod(true).Invoke(road, new object[] { record });
        sweeps = paths;
        return road;
    }

    static Highway.Foe AddFoe(Highway road, float x, float z, int stun = 240)
    {
        var foe = new Highway.Foe(0, x, z) { Stun = stun };
        road.Foes.Add(foe);
        return foe;
    }

    static void Riposte(Highway road)
    {
        road.Counter = 44;
        road.Tick(0, 0, true, false, false);
        for (int i = 0; i < 45 && road.Contacts == 0; i++) road.Tick(0, 0, false, false, false);
        Assert.That(road.Contacts, Is.EqualTo(1));
    }

    [TestCase(0, 1)]
    [TestCase(1, -1)]
    public void HitReportsOnlyTheReachableSegmentAtEachLateralEdge(int post, int side)
    {
        var road = Road(post, out var sweeps);
        float z = post == 0 ? Highway.First : Highway.Second;
        var foe = AddFoe(road, side * 4.62f, z);
        road.X = side * 3.12f;
        road.Z = z;
        Riposte(road);
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(sweeps, Has.Count.EqualTo(1));
        Assert.That(sweeps[0], Is.EqualTo(new Vector4(side * 4.62f, z, side * 4.8f, z)));
    }

    [TestCase(0, 1)]
    [TestCase(0, -1)]
    [TestCase(1, 1)]
    [TestCase(1, -1)]
    public void HitStopsAtEachLongitudinalEdge(int post, int direction)
    {
        var road = Road(post, out var sweeps);
        float center = post == 0 ? Highway.First : Highway.Second;
        float edge = center + (direction == 1 ? 8.5f : -7.5f);
        float start = edge - direction * .12f;
        var foe = AddFoe(road, 0, start);
        road.Z = start - direction * 1.5f;
        Riposte(road);
        Assert.That(sweeps, Has.Count.EqualTo(1));
        Assert.That(sweeps[0], Is.EqualTo(new Vector4(0, start, 0, edge)));
        Assert.That(foe.Z, Is.EqualTo(edge));
    }

    [TestCase(4.8f)]
    [TestCase(5.02f)]
    public void BoundaryBlockedHitAndOutOfBoundsCorrectionEmitNoSweep(float foeX)
    {
        var road = Road(0, out var sweeps);
        var foe = AddFoe(road, foeX, Highway.First);
        road.X = 3.35f;
        road.Z = Highway.First;
        Riposte(road);
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(foe.X, Is.EqualTo(4.8f));
        Assert.That(sweeps, Is.Empty);
    }

    [Test]
    public void OrdinaryFoeMovementAndPlayerAttackMissEmitNoSweep()
    {
        var road = Road(1, out var sweeps);
        var foe = AddFoe(road, 4.5f, Highway.Second, stun: 0);
        road.Z = Highway.Second;
        for (int i = 0; i < 8; i++) road.Tick(0, 0, false, false, false);
        Assert.That(foe.X, Is.LessThan(4.5f));
        Riposte(road);
        Assert.That(foe.Hp, Is.EqualTo(foe.Max));
        Assert.That(sweeps, Is.Empty);
    }
}
