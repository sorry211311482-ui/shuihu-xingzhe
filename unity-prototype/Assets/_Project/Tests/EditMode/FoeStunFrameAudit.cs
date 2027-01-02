#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;

public sealed class FoeStunFrameAudit
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo LateUpdate = typeof(HighwayView).GetMethod("LateUpdate", PrivateInstance);
    static readonly FieldInfo Clock = typeof(HighwayView).GetField("clock", PrivateInstance);
    static readonly MethodInfo Track = typeof(HighwayView).GetMethod("Track", PrivateInstance);

    readonly string output;
    readonly StreamWriter csv;
    readonly JingyanggangDriver driver;
    readonly HighwayView view;
    readonly Camera detail;
    readonly RenderTexture target = new RenderTexture(512, 512, 24);
    readonly Texture2D pixels = new Texture2D(512, 512, TextureFormat.RGB24, false);
    Highway road;
    Transform actor, hips, spine, head, leftFoot, rightFoot, rightHand, weapon;
    Vector3 leftAnchor, rightAnchor;
    Quaternion stance;
    float clock;

    public static void Run()
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "frame-audit");
        Directory.CreateDirectory(folder);
        QualitySettings.vSyncCount = 0;
        JingyanggangSceneBuilder.PreviewHighway();
        var driver = UnityEngine.Object.FindAnyObjectByType<JingyanggangDriver>();
        using var csv = new StreamWriter(Path.Combine(folder, "frames.csv"));
        csv.WriteLine("case,frame,stun,freeze,hp,tell,strike,counter,clock,hip_x_m,hip_y_m,hip_z_m,spine_from_ready_deg,head_x_m,head_y_m,head_z_m,hand_x_m,hand_y_m,hand_z_m,left_foot_drift_mm,right_foot_drift_mm,grip_gap_mm");
        var audit = new FoeStunFrameAudit(driver, folder, csv);
        foreach (int length in new[] {9, 25, 43, 52})
            audit.Countdown(length);
        audit.Hitstop();
        audit.RehitAndRetry();
        audit.NaturalParry();
        Debug.Log("FoeStunFrameAudit complete");
    }

    FoeStunFrameAudit(JingyanggangDriver d, string folder, StreamWriter results)
    {
        output = folder;
        csv = results;
        driver = d;
        view = d.Route;
        view.gameObject.SetActive(true);
        detail = new GameObject("Pose Audit Camera").AddComponent<Camera>();
        detail.enabled = false;
        detail.orthographic = true;
        detail.orthographicSize = 1.23f;
        detail.clearFlags = CameraClearFlags.SolidColor;
        detail.backgroundColor = RenderSettings.fogColor;
        detail.targetTexture = target;
    }

    Highway.Foe NewAmbush()
    {
        var journey = YangguJourney.Load("1|4155");
        journey.ClaimStaff();
        journey.Depart();
        journey.Secure(0);
        journey.EquipStaff();
        road = new Highway(journey) { Z = Highway.Second, Active = true, Wave = 2 };
        road.Foes.Clear();
        road.Foes.Add(new Highway.Foe(2, 1.75f, 61.5f) { Hp = 224 });
        road.Foes.Add(new Highway.Foe(0, -1.55f, 57.1f));
        road.Foes.Add(new Highway.Foe(1, 4.25f, 63));
        road.ToggleLock();
        var font = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Arial" }, 20);
        view.Begin(driver, road, font);
        actor = view.Men[1];
        weapon = view.Weapons[1];
        var bones = actor.GetComponentsInChildren<Transform>();
        Transform Bone(string name) => Array.Find(bones, bone => bone.name.EndsWith(":" + name, StringComparison.Ordinal));
        hips = Bone("Hips");
        spine = Bone("Spine");
        head = Bone("Head");
        leftFoot = Bone("LeftFoot");
        rightFoot = Bone("RightFoot");
        rightHand = Bone("RightHand");
        clock = 0;
        SamplePose(0);
        leftAnchor = Local(leftFoot);
        rightAnchor = Local(rightFoot);
        stance = spine.localRotation;
        return road.Foes[1];
    }

    Vector3 Local(Transform joint) => actor.InverseTransformPoint(joint.position);

    void SamplePose(float time)
    {
        Clock.SetValue(view, time);
        LateUpdate.Invoke(view, null);
    }

    void Frame(string name, int index, Highway.Foe foe, bool render = false)
    {
        SamplePose(clock);
        Vector3 hip = Local(hips);
        Vector3 skull = Local(head);
        Vector3 hand = Local(rightHand);
        float left = Vector3.Distance(leftAnchor, Local(leftFoot)) * 1000;
        float right = Vector3.Distance(rightAnchor, Local(rightFoot)) * 1000;
        float grip = Vector3.Distance(weapon.position, rightHand.position) * 1000;
        if (grip > .001f) throw new Exception($"Weapon grip lost at {name}/{index}: {grip} mm");
        float lean = Quaternion.Angle(stance, spine.localRotation);
        csv.WriteLine(FormattableString.Invariant($"{name},{index},{foe.Stun},{road.Freeze},{foe.Hp},{foe.Tell},{foe.Strike},{road.Counter},{clock:F6},{hip.x:F6},{hip.y:F6},{hip.z:F6},{lean:F4},{skull.x:F6},{skull.y:F6},{skull.z:F6},{hand.x:F6},{hand.y:F6},{hand.z:F6},{left:F4},{right:F4},{grip:F4}"));
        if (render)
        {
            string directory = Path.Combine(output, name);
            Directory.CreateDirectory(directory);
            Capture(detail, Path.Combine(directory, $"{index:D3}.png"));
        }
    }

    void Capture(Camera camera, string filename)
    {
        RenderTexture original = RenderTexture.active;
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
        pixels.Apply();
        File.WriteAllBytes(filename, pixels.EncodeToPNG());
        RenderTexture.active = original;
    }

    void Countdown(int duration)
    {
        var foe = NewAmbush();
        string name = $"stun-{duration}";
        var focus = actor.position + Vector3.up * 1.02f;
        var offset = 3.8f * actor.right + 1.65f * actor.forward + Vector3.up * .65f;
        detail.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        Frame(name, 0, foe, true);
        for (int remaining = duration; remaining >= 1; remaining--)
        {
            clock += 1f / 60;
            foe.Stun = remaining;
            Frame(name, duration - remaining + 1, foe, true);
        }
        clock += 1f / 60;
        foe.Stun = 0;
        Frame(name, duration + 1, foe, true);
    }

    void Hitstop()
    {
        var foe = NewAmbush();
        foe.Stun = 9;
        road.Freeze = 2;
        Frame("hitstop", 0, foe);
        for (int index = 1; index <= 3; index++)
        {
            clock += 1f / 60;
            road.Tick(0, 0, false, false, false);
            Frame("hitstop", index, foe);
        }
    }

    void RehitAndRetry()
    {
        var foe = NewAmbush();
        for (int remaining = 52; remaining >= 20; remaining--)
        {
            foe.Stun = remaining;
            Frame("rehit", 52 - remaining, foe);
            clock += 1f / 60;
        }
        foe.Hp -= 20;
        for (int remaining = 9; remaining >= 1; remaining--)
        {
            foe.Stun = remaining;
            Frame("rehit", 42 - remaining, foe);
            clock += 1f / 60;
        }
        road.Retry();
        view.ResetActors();
        var replacement = road.Foes[1];
        Frame("retry", 0, replacement);
        replacement.Stun = 9;
        Frame("retry", 1, replacement);
    }

    void NaturalParry()
    {
        var foe = NewAmbush();
        foe.Tell = 1;
        road.Tick(0, 0, false, false, true);
        if (foe.Stun != 52 || road.Counter != 45)
            throw new Exception($"Expected parry with 52 stun and a 45-tick counter, got {foe.Stun}/{road.Counter}");
        for (int index = 0; index <= 52; index++)
        {
            clock = index / 60f;
            Frame("natural-parry", index, foe);
            road.Tick(0, 0, false, false, false);
        }
    }
}
#endif
