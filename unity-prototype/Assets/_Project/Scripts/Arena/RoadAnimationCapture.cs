using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;

[DefaultExecutionOrder(1100)]
public sealed class RoadAnimationCapture : MonoBehaviour
{
    const int Fps = 30, Width = 960, Height = 540, LastFrame = 706, RaiderStart = 377, RaiderFrames = 92;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const float Slope = .31f;
    public string Output;
    public bool HighRate;
    int RunRate => HighRate ? 120 : Fps;
    Vector3 lastHighPosition;
    int tickFrames, betweenFrames;
    JingyanggangDriver driver;
    HighwayView route;
    Highway road;
    Camera lens;
    Transform spine, head, leftWrist, rightWrist, leftFoot, rightFoot;
    Transform foeHead, foeLeftWrist;
    RoadWeather weather;
    RoadCharacterAnimation heroAnim;
    readonly List<(Collider collider, RoadSurface surface)> strips = new List<(Collider, RoadSurface)>();
    readonly List<string> checks = new List<string>();
    readonly Dictionary<(string, RoadSurface), int> steps = new Dictionary<(string, RoadSurface), int>();
    MethodInfo driveMethod;
    FieldInfo attack, dodge;
    RenderTexture target;
    Texture2D pixels;
    StreamWriter data, landings;
    Vector3 initialLeft, initialFoeLeft, originalRoot;
    Vector3 guardGrip, guardTool, guardAnkle, foeAttackGrip, foeWeapon;
    Quaternion guardHead, guardFoot, foeAttackHead;
    bool started, failed, complete, slopeEnabled;
    int frame, readWeather, previousReads, totalSubsequentSteps, fixedFrames, wrongReads;
    float footDryAngle, footWetAngle, stopClothMin, stopClothMax;
    Vector3 soleUpInFoot;
    string scenePhase;
    int TimelineFrame => frame < RaiderStart ? frame : frame < RaiderStart + RaiderFrames ? -1 : frame - RaiderFrames;
    readonly Quaternion straight = Quaternion.identity;

    void Update()
    {
        if (complete) return;
        try
        {
            if (!started)
            {
                driver = FindAnyObjectByType<JingyanggangDriver>();
                if (!driver || !driver.Route.isActiveAndEnabled) return;
                StartCapture();
            }
            if (HighRate) SetHighRateFrame();
            else SetFrame();
        }
        catch (Exception exception) { Abort(exception); }
    }

    void StartCapture()
    {
        started = true;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Time.captureFramerate = RunRate;
        Application.targetFrameRate = RunRate;
        driver.enabled = false;
        route = driver.Route;
        var type = typeof(JingyanggangDriver);
        road = (Highway)type.GetField("highway", Private).GetValue(driver);
        driveMethod = type.GetMethod("DriveHighway", Private);
        attack = type.GetField("attack", Private);
        dodge = type.GetField("dodge", Private);
        spine = Bone(driver.Hero, "Spine"); head = Bone(driver.Hero, "Head");
        leftWrist = Bone(driver.Hero, "LeftHand"); rightWrist = Bone(driver.Hero, "RightHand");
        leftFoot = Bone(driver.Hero, "LeftFoot"); rightFoot = Bone(driver.Hero, "RightFoot");
        foeHead = Bone(route.Men[1], "Head"); foeLeftWrist = Bone(route.Men[1], "LeftHand");
        heroAnim = driver.Hero.GetComponent<RoadCharacterAnimation>();
        Check(heroAnim && route.Men.All(m => m.GetComponent<RoadCharacterAnimation>()), "Hero and all three runtime opponent instances have the animation component.");
        Check(road.Journey.Posts == 0 && !road.Active && driver.TownPreview, "Start is the official Highway Ambush preview with temporary progress.");

        lens = driver.View.GetComponent<Camera>();
        if (!HighRate)
        {
            target = new RenderTexture(Width, Height, 24);
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Directory.CreateDirectory(Path.Combine(Output, "frames"));
        }
        data = new StreamWriter(Path.Combine(Output, "frames.csv"), false);
        data.WriteLine("frame,phase,post,wave,active,guard,swing,evade,hp,x,y,z,spineUpX,spineUpZ,leftWristY,foeLeftWristY,leftFootY,rightFootY,groundReads,weatherReads,clothMeshes,actors");
        landings = new StreamWriter(Path.Combine(Output, "footfalls.csv"), false);
        landings.WriteLine("frame,actor,left,surface,x,y,z,nx,ny,nz");

        Watch(heroAnim, "WuSong");
        for (int n = 0; n < route.Men.Length; n++) Watch(route.Men[n].GetComponent<RoadCharacterAnimation>(), "Raider" + n);
        Strip(8.85f, 10.60f, RoadSurface.Mud, new Color(.25f, .15f, .075f));
        Strip(10.60f, 12.31f, RoadSurface.Puddle, new Color(.32f, .41f, .42f));
        Strip(12.31f, 14.9f, RoadSurface.Leaves, new Color(.43f, .30f, .128f));
        Physics.SyncTransforms();
        route.CharacterEnvironment = new RoadCharacterEnvironmentAdapter(ReadWeather, ReadGround);
        PosePoint(.18f, 4);
        road.Foes[0].X = -.92f; road.Foes[0].Z = 4.23f;
        road.Foes[1].X = 4.3f; road.Foes[1].Z = 21.5f;
        route.ResetActors(restoreJars: true);
        File.WriteAllLines(Path.Combine(Output, "rig.txt"),
            new[]{ Describe(driver.Hero), Describe(route.Men[1]) });
    }

    static Transform Bone(Transform actor, string bone) =>
        actor.GetComponentsInChildren<Transform>(true).Last(t => t.name.EndsWith(":" + bone));

    static string Describe(Transform actor)
    {
        var group = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var loose = group.Where(x => x.name.StartsWith("Band tails") || x.name.StartsWith("Sash end")).Select(x => x.name);
        string leg = string.Join(" / ", new[]{"LeftUpLeg","LeftLeg","LeftFoot","LeftToeBase","RightUpLeg","RightLeg","RightFoot","RightToeBase"}.Select(x=>Bone(actor,x).name));
        return actor.name + ": " + leg + "\n  Free ends: " + string.Join(", ",loose) +
            "\n  Actor, ankle, left toe: " + actor.position.ToString("F3") + " / " + Bone(actor,"LeftFoot").position.ToString("F3") +
            " / " + Bone(actor,"LeftToeBase").position.ToString("F3");
    }

    void Watch(RoadCharacterAnimation animation, string actor)
    {
        animation.Footfall += contact =>
        {
            var g = contact.Ground;
            steps.TryGetValue((actor, g.Surface), out var n);
            steps[(actor, g.Surface)] = n + 1;
            if(TimelineFrame >= 560) totalSubsequentSteps++;
            landings.WriteLine($"{frame},{actor},{contact.IsLeft},{g.Surface},{g.Point.x:F4},{g.Point.y:F4},{g.Point.z:F4},{g.Normal.x:F4},{g.Normal.y:F4},{g.Normal.z:F4}");
        };
    }

    void Strip(float start, float finish, RoadSurface surface, Color color)
    {
        var go = new GameObject("Verification only - " + surface);
        go.transform.SetParent(route.transform, false);
        var mesh = new Mesh { name = go.name };
        const float min = -.23f, max = .97f;
        float HeightAt(float x) => .144f + Slope * (x - .18f);
        mesh.vertices = new[] { new Vector3(min,HeightAt(min),start), new Vector3(min,HeightAt(min),finish),
            new Vector3(max,HeightAt(max),finish), new Vector3(max,HeightAt(max),start) };
        mesh.triangles = new[]{0,1,2,0,2,3};
        mesh.RecalculateNormals();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mat = new Material(Shader.Find("Standard")) { color = color };
        mat.SetFloat("_Glossiness", surface == RoadSurface.Puddle ? .82f : .07f);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        strips.Add((collider,surface));
    }

    int groundReads;
    RoadWeather ReadWeather()
    {
        readWeather++;
        return weather;
    }

    RoadGround? ReadGround(Vector3 sole)
    {
        groundReads++;
        if (slopeEnabled)
            foreach (var strip in strips)
                if (strip.collider.Raycast(new Ray(sole + Vector3.up * .55f, Vector3.down), out var hit, 1.15f))
                    return new RoadGround(hit.point, hit.normal, strip.surface);
        return new RoadGround(new Vector3(sole.x,route.transform.position.y,sole.z),Vector3.up,RoadSurface.Firm);
    }

    void PosePoint(float x, float z)
    {
        road.X = x; road.Z = z; road.FaceX = 0; road.FaceZ = 1;
        driver.Hero.SetPositionAndRotation(route.World(x,z), straight);
    }

    void Drive(float forward = 0, bool guard = false, bool hit = false, bool evade = false, bool retry = false, bool leave = false)
    {
        attack.SetValue(driver, hit);
        dodge.SetValue(driver, evade);
        driveMethod.Invoke(driver, new object[]{ new Vector3(0,0,forward), leave, false, retry, guard, 1f / RunRate });
    }

    void PlaceTargets()
    {
        for (int i = 0; i < road.Foes.Count; i++)
        {
            var foe = road.Foes[i];
            foe.X = road.X + (i % 2 == 0 ? -.22f : .23f);
            foe.Z = road.Z + .97f + .26f * i;
            foe.Hp = 1;
        }
        road.FaceX = 0; road.FaceZ = 1;
        route.SpawnWave();
    }

    void SetFrame()
    {
        int frame = TimelineFrame;
        if (frame < 0)
        {
            scenePhase = "raider_surface_steps";
            weather = new RoadWeather(Vector3.back, .7f, .5f);
            slopeEnabled = true;
            if (this.frame == RaiderStart)
            {
                PosePoint(.18f, 16.4f);
                road.Foes[0].X = .39f; road.Foes[0].Z = 9.12f;
                route.ResetActors(restoreJars: false);
            }
            else
                road.Foes[0].Z += .059f;
            return;
        }
        if (frame <= 41) { scenePhase = "clear"; weather = default; }
        else if (frame <= 83) { scenePhase = "headwind"; weather = new RoadWeather(Vector3.back,1,0); }
        else if (frame <= 118) { scenePhase = "sidewind"; weather = new RoadWeather(Vector3.right,1,0); }
        else if (frame <= 164) { scenePhase = "downpour"; weather = new RoadWeather(Vector3.right,1,1); }
        else if (frame <= 207)
        {
            scenePhase = frame < 190 ? "run" : "stop";
            weather = default;
            if(frame == 165)
            {
                heroAnim.ResetMotion();
                road.Foes[0].X=.6f; road.Foes[0].Z=21;
                route.SpawnWave();
            }
            Drive(frame < 190 ? .84f : 0);
        }
        else if (frame <= 249)
        {
            scenePhase = "slope_reference"; slopeEnabled = false; weather = default;
            if (frame == 208)
            {
                PosePoint(.18f, 9.27f); route.ResetActors(restoreJars: false);
                originalRoot = driver.Hero.position;
            }
        }
        else if (frame <= 289) { scenePhase = "slope_ik"; slopeEnabled = true; weather = default; }
        else if (frame <= 376)
        {
            scenePhase = "surface_steps";
            weather = new RoadWeather(Vector3.right, .73f, .50f);
            Drive(.46f);
        }
        else if (frame <= 471)
        {
            slopeEnabled = false;
            if (frame == 377)
            {
                road.Retry();
                PosePoint(.18f,16.7f); route.ResetActors(restoreJars: false);
                road.Journey.EquipBlade();
            }
            if (frame <= 421)
            {
                scenePhase = frame <= 404 ? "guard_clear" : "guard_rain";
                weather = frame <= 404 ? default : new RoadWeather(Vector3.right,1,1);
                if(frame is >= 393 and <= 419) road.Freeze = 2;
                else Drive(guard: true);
            }
            else if (frame <= 447)
            {
                scenePhase = "attack";
                Drive(hit: frame == 422);
            }
            else
            {
                scenePhase = "dodge";
                Drive(evade: frame == 448);
            }
        }
        else if (frame <= 548)
        {
            weather = new RoadWeather(Vector3.right,1,1);
            scenePhase = road.Journey.Posts == 0 ? "finish_combat" : "after_combat";
            if (frame == 472) { PosePoint(0,17.1f); PlaceTargets(); }
            if (frame == 510 && road.Journey.Posts == 0) PlaceTargets();
            if (road.Journey.Posts == 0) Drive(hit: frame == 473 || frame == 511 || frame == 529);
            else Drive();
        }
        else if (frame <= 583)
        {
            scenePhase = frame <= 559 ? "defeat" : "retry";
            if (frame == 549) road.Hp = 0;
            if (frame == 560) Drive(retry: true);
        }
        else
        {
            scenePhase = "leave";
            if (frame == 584) { road.Hp=0; Drive(leave: true); }
        }
    }

    void LateUpdate()
    {
        if (!started || complete) return;
        try
        {
            if (HighRate)
            {
                VerifyHighRateFrame();
                RecordFrame();
            }
            else
            {
                VerifyFrame();
                RecordFrame();
            }
            if (frame == (HighRate ? 729 : LastFrame))
            {
                foreach (var entry in steps) checks.Add($"{entry.Key.Item1} / {entry.Key.Item2}: {entry.Value} footfalls.");
                Finish();
                return;
            }
            frame++;
        }
        catch (Exception exception) { Abort(exception); }
    }

    void SetHighRateFrame()
    {
        slopeEnabled = true;
        weather = new RoadWeather(Vector3.right,.65f,.52f);
        if (frame == 0)
        {
            PosePoint(.18f,16.3f);
            road.Foes[0].X=.39f; road.Foes[0].Z=9.08f;
            route.ResetActors();
        }
        if (frame == 365)
        {
            road.Retry();
            PosePoint(.18f,9.09f);
            route.ResetActors();
        }

        if (frame < 365)
        {
            scenePhase = "raider_120";
            if (frame > 0 && frame % 2 == 0) road.Foes[0].Z += .03f;
        }
        else
        {
            scenePhase = "wusong_120";
            if (frame > 365) Drive(.46f);
        }
    }

    void VerifyHighRateFrame()
    {
        var root = frame < 365 ? route.Men[1] : driver.Hero;
        if (frame != 0 && frame != 365)
        {
            if ((root.position - lastHighPosition).sqrMagnitude > .000001f) tickFrames++;
            else betweenFrames++;
        }
        lastHighPosition = root.position;
        if (frame != 729) return;

        Check(Math.Abs(tickFrames - betweenFrames) <= 5 && betweenFrames > 345,
            $"120 Hz rendered frames include {tickFrames} travel updates and {betweenFrames} inter-tick frames.");
        foreach (var actor in new[]{"Raider1", "WuSong"})
            foreach (var surface in new[]{RoadSurface.Mud, RoadSurface.Puddle, RoadSurface.Leaves})
                Check(steps.GetValueOrDefault((actor,surface))>0, $"{actor} contacts {surface} with 120 Hz sampling.");
    }

    void VerifyFrame()
    {
        if (this.frame >= 2 && route.isActiveAndEnabled)
        {
            fixedFrames++;
            if (readWeather-previousReads != 1) wrongReads++;
        }
        previousReads = readWeather;
        if (this.frame == RaiderStart + RaiderFrames - 1)
            foreach(var surface in new[]{RoadSurface.Mud,RoadSurface.Puddle,RoadSurface.Leaves})
                Check(steps.GetValueOrDefault(("Raider1",surface))>0, "Raider contacts " + surface + " on the same collider strips.");
        int frame = TimelineFrame;
        if (frame == 40)
        {
            initialLeft = leftWrist.position; initialFoeLeft = foeLeftWrist.position;
        }
        if (frame == 82) Check(Vector3.Dot(spine.up,driver.Hero.forward)>.19f,"Wu Song braces into the headwind.");
        if (frame == 117) Check(Vector3.Dot(spine.up,driver.Hero.right)<-.18f,"Wu Song leans against the sidewind.");
        if (frame == 162)
        {
            Check(leftWrist.position.y>initialLeft.y+.25f && foeLeftWrist.position.y>initialFoeLeft.y+.20f, "Both real rigs raise the free forearm in the downpour.");
            Check(ClothMeshes(driver.Hero)==4 && ClothMeshes(route.Men[1])==2, "Wu Song uses two band tails and two sash ends, and the raider uses two sash ends.");
        }
        if (frame >= 190 && frame < 204)
        {
            var sash = driver.Hero.GetComponentsInChildren<SkinnedMeshRenderer>().First(x=>x.name=="Sash end");
            var display = sash.transform.Find("Wind-driven Sash end");
            if (display && display.GetComponent<MeshRenderer>().enabled)
            {
                var mesh = new Mesh();
                sash.BakeMesh(mesh);
                var original = mesh.vertices;
                var bent = display.GetComponent<MeshFilter>().sharedMesh.vertices;
                var offsets = bent.Zip(original,(a,b)=>Vector3.Dot(driver.Hero.forward,sash.transform.TransformVector(a-b))).ToArray();
                stopClothMin = Mathf.Min(stopClothMin,offsets.Min());
                stopClothMax = Mathf.Max(stopClothMax,offsets.Max());
                Destroy(mesh);
            }
        }
        if (frame == 206)
            Check(stopClothMin < -.012f && stopClothMax > .020f, $"Dry sash moves from trailing to forward overshoot after braking ({stopClothMin:F3} to {stopClothMax:F3} m).");
        if (frame == 245)
        {
            soleUpInFoot = leftFoot.InverseTransformDirection(Vector3.up);
            footDryAngle = Vector3.Angle(leftFoot.TransformDirection(soleUpInFoot),Vector3.up);
        }
        if (frame == 286)
        {
            footWetAngle = Vector3.Angle(leftFoot.TransformDirection(soleUpInFoot),Vector3.up);
            Check(Vector3.Distance(driver.Hero.position,originalRoot)<.0001f && Mathf.Abs(leftFoot.position.y-rightFoot.position.y)>.035f && Mathf.Abs(footWetAngle - Mathf.Atan(Slope)*Mathf.Rad2Deg)<2,
                $"Slope changes both ankles' support at the same root (left {leftFoot.position.y:F3}, right {rightFoot.position.y:F3} m; sole angle {footDryAngle:F1}° to {footWetAngle:F1}°).");
        }
        if (frame == 376)
        {
            foreach(var surface in new[]{RoadSurface.Mud,RoadSurface.Puddle,RoadSurface.Leaves})
                Check(steps.GetValueOrDefault(("WuSong",surface))>0, "Wu Song contacts " + surface + " on the collider strip while walking.");
        }
        if (frame == 398)
        {
            guardGrip=rightWrist.position; guardTool=driver.DaoModel.position; guardAnkle=leftFoot.position;
            guardHead=head.rotation; guardFoot=leftFoot.rotation;
            foeAttackGrip=Bone(route.Men[2],"RightHand").position; foeWeapon=route.Weapons[2].position;
            foeAttackHead=Bone(route.Men[2],"Head").rotation;
            Check(road.Active&&road.Blocking,"The actual combat model is guarding in the paired test.");
        }
        if(frame == 416)
        {
            Check(Vector3.Distance(guardGrip,rightWrist.position)<.001f && Vector3.Distance(guardTool,driver.DaoModel.position)<.001f &&
                Vector3.Distance(guardAnkle,leftFoot.position)<.001f && Quaternion.Angle(guardHead,head.rotation)<.1f &&
                Quaternion.Angle(guardFoot,leftFoot.rotation)<.1f,
                "Guard wrist, weapon, head and sole match at a fixed combat frame with clear and storm input.");
            Check(Vector3.Distance(foeAttackGrip,Bone(route.Men[2],"RightHand").position)<.002f &&
                Vector3.Distance(foeWeapon,route.Weapons[2].position)<.002f &&
                Quaternion.Angle(foeAttackHead,Bone(route.Men[2],"Head").rotation)<.2f,
                "Raider grip, weapon and head match under clear and storm input in combat.");
        }
        if(frame==425) Check(road.Swing>0 && road.Journey.Blade, "The actual combat driver enters an armed swing in rain.");
        if(frame==451) Check(road.Evade>0,"The actual combat driver enters evade in rain.");
        if(frame==548)
        {
            Check(road.Journey.Posts==1 && !road.Active,"Winning both waves exits combat and advances the checkpoint.");
            Check(leftWrist.position.y>1.27f,"Rain shelter returns after combat.");
        }
        if(frame==560)
            Check(road.Hp==road.Journey.MaxHp && road.Z==37 && !road.Active && EnabledFootEffects()==0 && ClothMeshes(driver.Hero)==0,
                "Real retry restores the next checkpoint and clears footfall renderers and loose cloth displacement.");
        if(frame==582)
            Check(totalSubsequentSteps==0 && leftWrist.position.y>1.27f, "No phantom footfall after retry; weather posture settles again.");
        if(frame==584)
            Check(!route.gameObject.activeSelf && ClothMeshes(driver.Hero)==0, "Leaving to town through the actual driver resets the highway animation.");
        if(this.frame==LastFrame) Check(wrongReads==0 && fixedFrames>0,$"One shared weather read on each of the {fixedFrames} running frames (see weatherReads column).");
    }

    int EnabledFootEffects()=>route.transform.Find("Road footfalls").GetComponentsInChildren<MeshRenderer>(true).Count(x=>x.enabled);
    static int ClothMeshes(Transform actor) => actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(x=>x.forceRenderingOff);

    void RecordFrame()
    {
        data.WriteLine($"{frame},{scenePhase},{road.Journey.Posts},{road.Wave},{road.Active},{road.Blocking},{road.Swing},{road.Evade},{road.Hp}," +
            $"{driver.Hero.position.x:F4},{driver.Hero.position.y:F4},{driver.Hero.position.z:F4},{spine.up.x:F4},{spine.up.z:F4},{leftWrist.position.y:F4},"+
            $"{foeLeftWrist.position.y:F4},{leftFoot.position.y:F4},{rightFoot.position.y:F4},{groundReads},{readWeather},{ClothMeshes(driver.Hero)},"+
            $"{route.Men.Count(m=>m.gameObject.activeInHierarchy)}");
        if (HighRate) return;
        var focus = driver.Hero.position;
        Vector3 eye, aim;
        int shot = TimelineFrame;
        if (shot < 0)
        {
            focus = route.Men[1].position;
            eye = new Vector3(-1.36f, 1.19f, 2.45f);
            aim = focus + Vector3.up * .86f;
        }
        else if (shot <= 164)
        {
            eye = new Vector3(-.73f,1.57f,3.35f);
            aim = focus + new Vector3(-.48f,1.17f,0);
            focus = originalRoot == Vector3.zero ? route.World(.18f,4) : originalRoot;
        }
        else if (shot <= 207)
        {
            eye = new Vector3(1.45f,1.52f,2.06f);
            aim = focus + Vector3.up*1.08f;
        }
        else if (shot <= 376)
        {
            eye = new Vector3(1.02f, .94f, 2.21f);
            aim = focus + Vector3.up*.68f;
        }
        else if (road.Active)
        {
            eye = new Vector3(2.72f,2.37f,-3.14f);
            aim = focus + new Vector3(0,.97f,.69f);
        }
        else
        {
            eye = new Vector3(1.3f,1.74f,2.9f);
            aim = focus + Vector3.up*1.09f;
        }
        lens.transform.position = focus + eye;
        lens.transform.LookAt(aim);
        lens.targetTexture = target;
        lens.Render();
        var before = RenderTexture.active;
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0,0,Width,Height),0,0);
        pixels.Apply(false);
        RenderTexture.active = before;
        lens.targetTexture = null;
        File.WriteAllBytes(Path.Combine(Output,"frames",$"frame{frame:D4}.jpg"),pixels.EncodeToJPG(91));
    }

    void Check(bool ok, string message)
    {
        checks.Add((ok ? "PASS " : "FAIL ") + message);
        if (!ok) failed = true;
    }

    void Abort(Exception exception)
    {
        Debug.LogException(exception);
        checks.Add("ERROR "+exception);
        failed = true;
        Finish();
    }

    void Finish()
    {
        complete = true;
        data?.Dispose();
        landings?.Dispose();
        File.WriteAllLines(Path.Combine(Output, "checks.txt"), checks);
        File.WriteAllText(Path.Combine(Output, "exit-code.txt"), failed ? "2" : "0");
    }
}
