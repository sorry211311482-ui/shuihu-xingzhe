using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Progression;

public sealed class HighwayJarPlayTests
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly FieldInfo RoadField = typeof(JingyanggangDriver).GetField("highway", PrivateInstance);
    static readonly FieldInfo AttackField = typeof(JingyanggangDriver).GetField("attack", PrivateInstance);
    static readonly MethodInfo Drive = typeof(JingyanggangDriver).GetMethod("DriveHighway", PrivateInstance);
    JingyanggangDriver driver;
    HighwayView route;
    Highway road;
    Gamepad pad;
    Keyboard keyboard;
    int previousCaptureRate;

    [UnitySetUp]
    public IEnumerator OpenHighwayPreview()
    {
        previousCaptureRate = Time.captureFramerate;
        Time.captureFramerate = 60;
        EditorSceneManager.LoadSceneInPlayMode("Assets/SongfengWeatherDemo.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        driver = Object.FindFirstObjectByType<JingyanggangDriver>();
        Assert.That(driver, Is.Not.Null);
        route = driver.Route;
        road = (Highway)RoadField.GetValue(driver);
        Assert.That(road, Is.Not.Null);
        Assert.That(route.gameObject.activeInHierarchy, Is.True);
        driver.enabled = false;
        Assert.That(route.Breakables.Select(prop => prop.name), Is.EqualTo(new[] { "Crate", "Jar", "Jar", "Crate" }));
        Assert.That(route.KnockbackJars, Has.Length.EqualTo(14));
        Assert.That(route.KnockbackJars.Intersect(route.Breakables), Is.Empty);
    }

    [TearDown]
    public void RestoreTimeAndInput()
    {
        if (pad != null) InputSystem.RemoveDevice(pad);
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        Time.captureFramerate = previousCaptureRate;
    }

    Transform[] JarsIn(int post, int side)
    {
        float center = post == 0 ? Highway.First : Highway.Second;
        var jars = route.KnockbackJars
            .Where(jar => Mathf.Sign(jar.localPosition.x) == side && Mathf.Abs(jar.localPosition.z - center) < 8f)
            .OrderBy(jar => jar.localPosition.z)
            .ToArray();
        Assert.That(jars, Has.Length.EqualTo(post == 0 ? 3 : 4));
        return jars;
    }

    void GoToSecondPost()
    {
        Assert.That(road.Journey.Secure(0), Is.True);
        road.Retry();
        route.ResetActors(restoreJars: true);
    }

    Highway.Foe PlaceFoe(float enemyX, float enemyZ, float heroX, float heroZ, int stun = 240)
    {
        road.Active = true;
        road.Foes.Clear();
        var foe = new Highway.Foe(0, enemyX, enemyZ) { Stun = stun };
        road.Foes.Add(foe);
        road.X = heroX;
        road.Z = heroZ;
        road.Hp = road.Journey.MaxHp - 30;
        route.SpawnWave();
        return foe;
    }

    void Frame(bool attack = false)
    {
        AttackField.SetValue(driver, attack);
        Drive.Invoke(driver, new object[] { Vector3.zero, false, false, false, false, 1f / 60 });
        AttackField.SetValue(driver, false);
    }

    void Swing(bool counter = false)
    {
        if (counter) road.Counter = 44;
        int impacts = road.Contacts;
        Frame(attack: true);
        for (int frame = 0; frame < 55 && road.Contacts == impacts; frame++) Frame();
        Assert.That(road.Contacts, Is.EqualTo(impacts + 1));
    }

    static Transform[] ShardGroups(Transform jar)
    {
        return jar.parent.Cast<Transform>().Where(t => t.name == "JarBits(Clone)").ToArray();
    }

    static void VerifyBurst(Transform debris, Transform source)
    {
        Assert.That(debris.gameObject.activeInHierarchy, Is.True);
        Assert.That(debris.position, Is.EqualTo(source.position));
        Assert.That(debris.GetComponentsInChildren<MeshFilter>(), Has.Length.EqualTo(24));
        Assert.That(debris.GetComponentsInChildren<Collider>(), Is.Empty);
    }

    Highway.Foe PlaceAlongRow(Transform first, int side, int direction = 1)
    {
        float z = first.localPosition.z - .05f * direction;
        return PlaceFoe(side * 4.8f, z, side * 4.65f, z - 1.45f * direction);
    }

    static bool CanCapture => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

    void CaptureView(string file)
    {
        var camera = driver.View.GetComponent<Camera>();
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var shot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-highwayEvidence");
            if (at >= 0 && at + 1 < args.Length)
            {
                string directory = Path.Combine(args[at + 1], "jars");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, file), shot.EncodeToPNG());
            }
        }
        finally {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(shot);
        }
    }

    void AssertAllIntact()
    {
        Assert.That(route.KnockbackJars.All(jar => jar.gameObject.activeSelf), Is.True);
        Assert.That(route.Breakables.All(prop => prop.gameObject.activeSelf), Is.True);
    }

    [UnityTest]
    public IEnumerator FirstPostSweepsOnlyFirstOfTwoJarsAndDebrisRecycles()
    {
        var row = JarsIn(0, 1);
        var foe = PlaceAlongRow(row[0], 1);
        if (CanCapture) {
            Frame();
            for (int frame = 0; frame < 52; frame++) yield return null;
            CaptureView("first-post-before.png");
        }
        int hp = road.Hp;
        Swing(counter: true);
        Assert.That(foe.Z, Is.GreaterThan(row[1].localPosition.z),
            "Both jar centers are ahead of the start and behind the end of this sweep.");
        Assert.That(foe.X, Is.EqualTo(4.8f));
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(route.KnockbackJars.Where(jar => !jar.gameObject.activeSelf), Is.EqualTo(new[] { row[0] }));
        Assert.That(route.Breakables.All(prop => prop.gameObject.activeSelf), Is.True);
        Assert.That(road.Hp, Is.EqualTo(hp));
        var debris = ShardGroups(row[0]).Single();
        VerifyBurst(debris, row[0]);
        var piece = debris.GetComponentsInChildren<MeshFilter>()[0].transform;
        Vector3 initial = piece.position;
        yield return null;
        yield return null;
        Assert.That(Vector3.Distance(initial, piece.position), Is.GreaterThan(.01f));
        if (CanCapture) {
            for (int frame = 0; frame < 6; frame++) yield return null;
            CaptureView("first-post-after.png");
        }

        foe.Hp = 0;
        road.Freeze = 0;
        Frame();
        Assert.That(road.Wave, Is.EqualTo(1));
        Assert.That(row[0].gameObject.activeSelf, Is.False);
        foreach (var last in road.Foes) last.Hp = 0;
        Frame();
        Assert.That(road.Journey.Posts, Is.EqualTo(1));
        Assert.That(row[0].gameObject.activeSelf, Is.False);
        Assert.That(debris.gameObject.activeSelf, Is.True);

        float checkUntil = Time.time + 4f;
        while (debris.gameObject.activeSelf && Time.time < checkUntil) yield return null;
        Assert.That(debris.gameObject.activeSelf, Is.False);
        Assert.That(row[0].gameObject.activeSelf, Is.False);
        Assert.That(row[1].gameObject.activeSelf, Is.True);
        Debug.Log("JAR QA first post: first of two jars only, no HP gain, 24 moving shards, retained through wave and clear, shards recycled.");
    }

    [UnityTest]
    public IEnumerator SecondPostBreaksAtOppositeEdgeAndStartRetriesWithSameDebris()
    {
        GoToSecondPost();
        var row = JarsIn(1, -1);
        var nearest = row.Last();
        var farther = row[row.Length - 2];
        Assert.That(System.Array.IndexOf(route.KnockbackJars, farther),
            Is.LessThan(System.Array.IndexOf(route.KnockbackJars, nearest)));
        var foe = PlaceAlongRow(nearest, -1, direction: -1);
        int hp = road.Hp;
        Swing(counter: true);
        Assert.That(foe.Z, Is.LessThan(farther.localPosition.z));
        Assert.That(foe.X, Is.EqualTo(-4.8f));
        Assert.That(route.KnockbackJars.Where(jar => !jar.gameObject.activeSelf), Is.EqualTo(new[] { nearest }));
        Assert.That(road.Hp, Is.EqualTo(hp));
        var debris = ShardGroups(nearest).Single();
        VerifyBurst(debris, nearest);
        if (CanCapture)
        {
            yield return null;
            yield return null;
            CaptureView("second-post-after.png");
        }

        road.Hp = 0;
        pad = InputSystem.AddDevice<Gamepad>();
        pad.MakeCurrent();
        driver.enabled = true;
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Start));
        for (int frame = 0; frame < 12 && road.Hp == 0; frame++) yield return null;
        driver.enabled = false;
        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.Journey.Posts, Is.EqualTo(1));
        Assert.That(road.Z, Is.EqualTo(37));
        Assert.That(debris.gameObject.activeSelf, Is.False);
        AssertAllIntact();

        PlaceAlongRow(nearest, -1, direction: -1);
        Swing(counter: true);
        Assert.That(nearest.gameObject.activeSelf, Is.False);
        Assert.That(ShardGroups(nearest).Single(), Is.SameAs(debris));
        VerifyBurst(debris, nearest);
        Debug.Log("JAR QA second post: later-authored jar was struck first along the actual path. Start restored jars and cleared live shards at checkpoint 37, and the next break reused its debris.");
    }

    [UnityTest]
    public IEnumerator FirstPostEnterRetryRestoresDecorationWithoutReplenishingConsumedCrate()
    {
        var crate = route.Breakables[0];
        road.Foes.Clear();
        road.X = crate.localPosition.x;
        road.Z = crate.localPosition.z - 1.2f;
        Swing();
        yield return null;
        Assert.That(crate.gameObject.activeSelf, Is.False);

        road.Retry();
        route.ResetActors();
        var jar = JarsIn(0, 1).First();
        PlaceAlongRow(jar, 1);
        Swing(counter: true);
        Assert.That(jar.gameObject.activeSelf, Is.False);
        var debris = ShardGroups(jar).Single();
        VerifyBurst(debris, jar);

        road.Hp = 0;
        var input = InputSystem.settings;
        var editorRouting = input.editorInputBehaviorInPlayMode;
        var backgroundBehavior = input.backgroundBehavior;
        bool runInBackground = Application.runInBackground;
        try {
            // Batch Game View has no focus. Route the test keyboard to the running game.
            Application.runInBackground = true;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            driver.enabled = true;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
            for (int frame = 0; frame < 12 && road.Hp == 0; frame++) yield return null;
        }
        finally {
            driver.enabled = false;
            input.editorInputBehaviorInPlayMode = editorRouting;
            input.backgroundBehavior = backgroundBehavior;
            Application.runInBackground = runInBackground;
        }
        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.Journey.Posts, Is.Zero);
        Assert.That(road.Z, Is.Zero);
        Assert.That(debris.gameObject.activeSelf, Is.False);
        Assert.That(route.KnockbackJars.All(prop => prop.gameObject.activeSelf), Is.True);
        Assert.That(crate.gameObject.activeSelf, Is.False);
        Debug.Log("JAR QA first post: Enter restored decorative jars at checkpoint 0, cleared their live shards and retained the consumed crate.");
    }

    [UnityTest]
    public IEnumerator OrdinaryChaseThroughJarReachDoesNotBreak()
    {
        var jar = JarsIn(0, 1).Last();
        float z = jar.localPosition.z;
        var foe = PlaceFoe(4.8f, z + .5f, 4.65f, z - 2.35f, stun: 0);
        int impacts = road.Contacts;
        float nearest = float.MaxValue;
        for (int i = 0; i < 22; i++) {
            Frame();
            nearest = Mathf.Min(nearest, Highway.Length(foe.X - jar.localPosition.x, foe.Z - z));
        }
        yield return null;
        Assert.That(foe.Z, Is.LessThan(z));
        Assert.That(nearest, Is.LessThan(.85f));
        Assert.That(road.Contacts, Is.EqualTo(impacts));
        AssertAllIntact();
        Assert.That(ShardGroups(jar), Is.Empty);
        Debug.Log($"JAR QA ordinary chase: jar approach {nearest:F3} m, no break.");
    }

    [UnityTest]
    public IEnumerator ReverseHitFromOverlappingJarDoesNotBreak()
    {
        var jar = JarsIn(0, 1).Last();
        float z = jar.localPosition.z + .10f;
        var foe = PlaceFoe(4.8f, z, 4.65f, z - 1.45f);
        Assert.That(Highway.Length(foe.X - jar.localPosition.x, foe.Z - jar.localPosition.z), Is.LessThan(.85f));
        Swing(counter: true);
        yield return null;
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(foe.Z, Is.GreaterThan(z + .6f));
        AssertAllIntact();
        Assert.That(ShardGroups(jar), Is.Empty);
    }

    [UnityTest]
    public IEnumerator UnclampedPathWouldHitButRealBoundaryStopsTheSweep()
    {
        var jar = JarsIn(0, 1).Last();
        float z = jar.localPosition.z + .48f;
        var foe = PlaceFoe(4.70f, z, 3.25f, z);
        Assert.That(Highway.Length(foe.X + .7f - jar.localPosition.x, foe.Z - jar.localPosition.z), Is.LessThan(.85f));
        Swing(counter: true);
        yield return null;
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(foe.X, Is.EqualTo(4.8f));
        Assert.That(Highway.Length(foe.X - jar.localPosition.x, foe.Z - jar.localPosition.z), Is.GreaterThan(.85f));
        AssertAllIntact();
        Assert.That(ShardGroups(jar), Is.Empty);
    }

    [UnityTest]
    public IEnumerator NormalHitClipsAtEdgeAndReachesJarByBodyRadius()
    {
        var jar = JarsIn(0, 1).First();
        float z = jar.localPosition.z;
        Assert.That(road.Journey.EquipStaff(), Is.True);
        var foe = PlaceFoe(4.65f, z, 3.20f, z);
        Assert.That(jar.localPosition.x - foe.X, Is.GreaterThan(.85f));
        Swing();
        yield return null;
        Assert.That(foe.Hp, Is.LessThan(foe.Max));
        Assert.That(foe.X, Is.EqualTo(4.8f));
        Assert.That(jar.localPosition.x - foe.X, Is.GreaterThan(.25f));
        Assert.That(jar.gameObject.activeSelf, Is.False);
        VerifyBurst(ShardGroups(jar).Single(), jar);
    }

    [UnityTest]
    public IEnumerator AllFourOriginalPropsStillBreakAndHealFromDirectAttacks()
    {
        foreach (var prop in route.Breakables) {
            road.Retry();
            road.Foes.Clear();
            road.X = prop.localPosition.x;
            road.Z = prop.localPosition.z - 1.2f;
            road.Hp = road.Journey.MaxHp - 30;
            int hp = road.Hp;
            Swing();
            yield return null;
            Assert.That(prop.gameObject.activeSelf, Is.False, prop.name + " z=" + prop.localPosition.z);
            Assert.That(road.Hp, Is.EqualTo(hp + 18));
        }
        Assert.That(route.KnockbackJars.All(jar => jar.gameObject.activeSelf), Is.True);
        Debug.Log("JAR QA original props: all four directed attacks still break their original objects and heal +18 each.");
    }
}
