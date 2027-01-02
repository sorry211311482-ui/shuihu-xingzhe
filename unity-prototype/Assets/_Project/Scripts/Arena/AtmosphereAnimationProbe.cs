using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.Arena;
using Xingzhe.GuandaoAtmosphere;
using Xingzhe.GuandaoAtmosphere.Demo;
using Xingzhe.Progression;

[DefaultExecutionOrder(1220)]
public sealed class AtmosphereAnimationProbe : MonoBehaviour
{
    const int Rate = 120, Width = 1280, Height = 720;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const float Step = 1f / Rate;
    readonly Vector3 PresetDirection = new Vector3(-.8f, 0, .6f);

    sealed class Tail
    {
        public string Actor;
        public Transform Root, Anchor;
        public SkinnedMeshRenderer Source;
        public MeshRenderer Display;
        public MeshFilter Filter;
        public Mesh OriginalMesh;
        public Mesh CheckedTopology;
        public bool IndicesMatch;
    }

    public string Output;
    bool diagnoseOnly;
    bool hasFirstAnomaly;
    GuandaoAtmosphereDemo demo;
    JingyanggangDriver driver;
    HighwayView route;
    Highway game;
    Camera lens;
    MethodInfo drive;
    FieldInfo attack;
    FieldInfo clothMotion;
    readonly List<Tail> tails = new List<Tail>(10);
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> reference = new List<Vector3>();
    readonly List<string> results = new List<string>();
    readonly List<string> geometryFaults = new List<string>();
    Mesh scratch;
    RenderTexture screen, resolved;
    Texture2D pixels;
    StreamWriter frames, meshRows;
    string section;
    int frame, indexedFrame, captureIndex, visibleCount, previousDrawCheck, geometryRows, referenceRows, invalidMeshes;
    int atmosphericDraws, missingDraws, leftGuardContacts, feetDuringRetry, ratesNear120;
    bool running, failed, finished, stopAfterGeometry;
    float maximumSize, maximumAnchorRadius, maximumDisplacement, maximumRendererGap;
    float preStopHeroZ, preStopTailZ, maxAfterStopTailZ;
    Vector3 previousHero;
    RoadWeather stress;
    IRoadCharacterEnvironment originalPreview;
    Transform heroWrist;
    CameraShot station, combat, retry;

    struct CameraShot
    {
        public Vector3 Position;
        public Quaternion Rotation;

        public CameraShot(Vector3 position, Vector3 focus)
        {
            Position = position;
            Rotation = Quaternion.LookRotation(focus - position);
        }
    }

    IEnumerator Start()
    {
        yield return null;
        var stack = new Stack<IEnumerator>();
        stack.Push(Run());
        while (stack.Count != 0 && !finished)
        {
            object next = null;
            try
            {
                var current = stack.Peek();
                if (current.MoveNext()) next = current.Current;
                else { stack.Pop(); continue; }
            }
            catch (Exception error)
            {
                results.Add("ERROR " + error);
                failed = true;
                break;
            }
            if (next is IEnumerator routine) { stack.Push(routine); continue; }
            yield return next;
        }
        Finish();
    }

    IEnumerator Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        diagnoseOnly=Environment.GetCommandLineArgs().Contains("-diagnoseTailBake");
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory(Path.Combine(Output, "frames"));
        Directory.CreateDirectory(Path.Combine(Output, "stills"));
        demo = FindAnyObjectByType<GuandaoAtmosphereDemo>();
        if (!demo || demo.Game == null) throw new InvalidOperationException("The official preview did not initialize.");
        driver = demo.driver;
        driver.enabled = false;
        route = driver.Route;
        game = demo.Game;
        lens = demo.View;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 2;
        Application.targetFrameRate = -1;
        Time.captureFramerate = Rate;
        lens.allowMSAA = true;
        lens.renderingPath = RenderingPath.Forward;
        demo.atmosphere.Quality = GuandaoAtmosphereQuality.High;
        demo.SetPreset(2);
        originalPreview = demo.WeatherSource;
        drive = driver.GetType().GetMethod("DriveHighway", Private);
        attack = driver.GetType().GetField("attack", Private);
        clothMotion = typeof(RoadCharacterAnimation).GetField("clothOffset", Private);
        heroWrist = Bone(driver.Hero,"LeftHand");
        RegisterActor(driver.Hero, "WuSong");
        for (int slot = 0; slot < route.Men.Length; slot++) RegisterActor(route.Men[slot], "Raider" + slot);

        screen = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2, name = "Guandao probe camera" };
        resolved = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
        pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        scratch = new Mesh { name = "Independent reference bake" };
        frames = new StreamWriter(Path.Combine(Output, "frames.csv"));
        frames.WriteLine("probe_frame,unity_frame,section,step,dt,actor_source,rain,wetness,wind_x,wind_z,active_tails,bad_tails,max_bounds_diag_m,max_anchor_distance_m,max_reference_shift_m,hero_x,hero_z,hero_delta_m,cloth_x,cloth_y,cloth_z,guard,counter,hp,post,wave,combat,camera_x,camera_y,camera_z,atmosphere_draws,captured_file");
        meshRows = new StreamWriter(Path.Combine(Output, "tail-meshes.csv"));
        meshRows.WriteLine("probe_frame,section,actor,tail,visible,source_hidden,vertices,triangles,finite,index_layout_valid,world_center_x,world_center_y,world_center_z,world_bounds_diag_m,anchor_distance_m,renderer_bounds_gap_m,reference_shift_m,sewn_shift_m");
        Camera.onPreRender += CountAtmosphere;
        running = true;
        Check(route.CharacterEnvironment == null && originalPreview != null && game.Journey.Posts == 1,
            "Official demo initializes at the inn with scene-only preview weather.");
        Check(GraphicsSettings.currentRenderPipeline == null && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal,
            "Built-in Forward on Metal, camera sample target MSAA 2x.");
        Check(tails.Count == 10, "Four Wu Song loose ends and two sash ends per raider are registered.");
        File.WriteAllText(Path.Combine(Output,"render-settings.txt"), FormattableString.Invariant(
            $"{Application.unityVersion}; {SystemInfo.graphicsDeviceType}; {SystemInfo.graphicsDeviceName}; {QualitySettings.activeColorSpace}; {Width}x{Height}; target MSAA={screen.antiAliasing}; path={lens.actualRenderingPath}; sampled rate={Rate}\n"));
        driver.Hero.GetComponent<RoadCharacterAnimation>().Footfall += CountFootfall;
        game.Contact += CountContact;

        station = new CameraShot(At(.9f,29.45f,1.55f), At(-.79f,35.88f,1.26f));
        combat = new CameraShot(At(3.05f,52.1f,2.65f), At(-.15f,56.7f,1.1f));
        retry = new CameraShot(At(1.82f,33.98f,1.74f), At(-.64f,38.12f,1.23f));
        var publishedCamera = new CameraShot(At(1.45f,28.7f,2.62f), At(-3.9f,42.6f,2.72f));
        yield return Frames("published-sample", 24, () => publishedCamera);
        Render(publishedCamera, Path.Combine(Output,"stills","00-official-camera.png"));

        Pose(-.64f,33.05f, .71f,33.66f);
        driver.Hero.rotation = Quaternion.LookRotation(new Vector3(.10f,0,-.99f));
        previousHero=driver.Hero.position;
        yield return Frames("sample-scene-only", 108, () => station, filmFrom: 48);
        int renderersBefore = visibleCount;
        float dryWrist = heroWrist.position.y;
        var fixedRoot = driver.Hero.position;
        Render(station, Path.Combine(Output,"stills","01-scene-only.png"));

        route.CharacterEnvironment = originalPreview;
        yield return Frames("same-preset-shared", 132, () => station, filmFrom: 52, after: i =>
        {
            if(i!=1 || diagnoseOnly) return;
            Render(station,Path.Combine(Output,"stills","exact-early-close.png"));
            var wide=new CameraShot(At(6,43,6),At(-9,14,11));
            Render(wide,Path.Combine(Output,"stills","exact-early-wide.png"));
        });
        if(diagnoseOnly) yield break;
        var actual = originalPreview.ReadWeather();
        Check(renderersBefore == 0 && visibleCount == 10 && ReferenceEquals(route.CharacterEnvironment, demo.WeatherSource) &&
            Mathf.Abs(actual.Rain-.92f) < .0001f && Mathf.Abs(actual.Wind.magnitude-.68f) < .0001f && actual.Wetness == 1,
            "Exact released rain preset (.68 wind, .92 rain, 1 wetness) activates all ten tails when shared with the characters.");
        Check(Vector3.Distance(driver.Hero.position, fixedRoot) < .0001f && heroWrist.position.y > dryWrist+.23f,
            FormattableString.Invariant($"Same root and camera; hero raises free wrist by {heroWrist.position.y-dryWrist:F3}m after the shared preset."));
        Render(station, Path.Combine(Output,"stills","02-same-preset-shared.png"));
        ReferenceRenderPair("exact-preset", station);

        route.CharacterEnvironment = new RoadCharacterEnvironmentAdapter(() => stress);
        SetStress(Vector3.left);
        Pose(.02f,37.25f,.88f,51.12f);
        previousHero=driver.Hero.position;
        yield return Frames("max-wind-run", 138, RunCamera, i =>
        {
            if ((i & 1) != 0) game.Foes[1].Z -= .038f;
            Drive(Vector3.forward);
        }, filmFrom: 40);
        preStopHeroZ=game.Z;
        preStopTailZ=ClothVector().z;
        maxAfterStopTailZ=float.NegativeInfinity;
        yield return Frames("hard-stop", 100, RunCamera, i => Drive(), filmFrom: 0, after: i =>
        {
            maxAfterStopTailZ=Mathf.Max(maxAfterStopTailZ,ClothVector().z);
            if (i==9) Render(RunCamera(), Path.Combine(Output,"stills","03-hard-stop.png"));
        });
        Check(Mathf.Abs(game.Z-preStopHeroZ)<.0002f && preStopTailZ<-.006f && maxAfterStopTailZ>.005f,
            FormattableString.Invariant($"After a real run and stop the root holds; wet tail Z offset moved from {preStopTailZ:F4}m to {maxAfterStopTailZ:F4}m."));
        ReferenceRenderPair("after-stop",RunCamera());

        yield return Frames("gust-turn", 176, RunCamera, i =>
        {
            if (i%22==0) SetStress(i%44==0 ? new Vector3(.8f,0,-.6f) : PresetDirection);
            if (i%44==0 || i%44==20)
            {
                float angle=(i%44==0) ? 0 : 175;
                driver.Hero.rotation=Quaternion.Euler(0,angle,0);
            }
        }, filmFrom: 118);

        game.Retry();
        game.X=-.15f; game.Z=55.85f;
        game.Tick(0,0,false,false,false);
        for(int i=0;i<3 && game.Wave<2 && game.Active;i++)
        {
            foreach(var foe in game.Foes) foe.Hp=0;
            game.Tick(0,0,false,false,false);
        }
        if (game.Wave!=2 || game.Foes.Count!=3) throw new InvalidOperationException("Third courtyard wave wasn't reached.");
        var boss=game.Foes[0];
        boss.Hp=224;
        if (!game.Journey.Staff) game.Journey.EquipStaff();
        boss.X=game.X+.78f; boss.Z=game.Z+2.08f;
        game.Foes[1].X=-2.35f; game.Foes[1].Z=game.Z+.75f; game.Foes[1].Stun=250;
        game.Foes[2].X=3.10f; game.Foes[2].Z=game.Z+2.65f; game.Foes[2].Stun=250;
        route.ResetActors();
        ClearAccumulator();
        SetStress(PresetDirection);
        int windupReached = 0;
        yield return Frames("fight-windup", 232, () => combat, i =>
        {
            if (boss.Tell==1) windupReached=1;
            if (windupReached==0) Drive();
        }, filmFrom: 191);
        Check(windupReached==1 && game.Active, "Existing third-wave boss reached the final windup frame.");
        yield return Frames("rain-guard", 73, () => combat, i =>
        {
            if (i<2) Drive(guard:true);
            else if(i==2) game.Freeze=3;
        }, filmFrom: 0);
        Check(game.Active && game.Blocking && game.Counter>0 && leftGuardContacts==1, 
            $"Existing rain-night guard intercepted the boss strike. Counter {game.Counter}; contacts {leftGuardContacts}.");
        Render(combat, Path.Combine(Output,"stills","04-rain-guard.png"));
        ReferenceRenderPair("rain-guard",combat);

        game.Freeze=0;
        boss.Stun=0; boss.Strike=0; boss.Recover=0; boss.Tell=1;
        game.Hp=1;
        yield return Frames("defeat", 48, () => combat, i =>
        {
            if (i<2) Drive();
        }, filmFrom: 0);
        Check(game.Hp==0, "A core enemy strike caused the staged defeat.");
        int heldStepEvents=feetDuringRetry;
        section="checkpoint-reset";
        Drive(retry:true);
        Check(game.Z==37 && game.Hp==game.Journey.MaxHp && game.Energy==100 && !game.Active &&
            demo.WeatherSource.ReadWeather().Rain==1 && tails.All(t=>!t.Source.forceRenderingOff),
            "Retry restored the existing checkpoint and cleared all wind display replacements synchronously.");
        yield return Frames("retry-rain", 119, () => retry, filmFrom: 0);
        Check(feetDuringRetry == heldStepEvents && visibleCount>0 && game.Z==37,
            "No retry teleport footfalls. Shared wind tails returned at the stationary checkpoint.");
        Render(retry, Path.Combine(Output,"stills","05-retry-rain.png"));
        ReferenceRenderPair("after-retry",retry);
        Check(geometryFaults.Count==0,
            $"All measured tail meshes stay finite, bound to the rig and index-matched. Suspect samples {geometryFaults.Count}.");
        Check(atmosphericDraws>0 && missingDraws==0,"Manual camera renders used the unchanged atmospheric command and restored it afterwards.");
        Check(ratesNear120 >= frame-6, "Audited Play cadence was 120 Hz under 60 Hz combat ticks.");
    }

    IEnumerator Frames(string name, int count, Func<CameraShot> camera, Action<int> before = null, int filmFrom = -1, Action<int> after=null)
    {
        section=name;
        for(int i=0;i<count;i++)
        {
            before?.Invoke(i);
            yield return null;
            indexedFrame = i;
            var pose = camera();
            float delta = Vector3.Distance(driver.Hero.position,previousHero);
            previousHero = driver.Hero.position;
            if (Mathf.Abs(Time.deltaTime-Step)<.0002f) ratesNear120++;
            (float size,float anchor,float offset,int invalid) sample = AuditTails(frame%30==0);
            string capture = "";
            if (filmFrom>=0 && i>=filmFrom && (i-filmFrom)%4==0)
                capture=$"{captureIndex++:D4}.jpg";
            if (sample.invalid>0)
            {
                stopAfterGeometry=diagnoseOnly;
                if(!hasFirstAnomaly)
                {
                    hasFirstAnomaly=true;
                    Render(pose,Path.Combine(Output,"stills",$"anomaly-{frame:D4}.png"));
                    ReferenceRenderPair($"anomaly-{frame:D4}",pose);
                    DiagnoseBake();
                }
            }
            Render(pose, capture.Length==0 ? null : Path.Combine(Output,"frames",capture));
            var weather=demo.WeatherSource.ReadWeather();
            var windOffset=ClothVector();
            frames.WriteLine(FormattableString.Invariant(
                $"{frame},{Time.frameCount},{section},{i},{Time.deltaTime:F7},{(route.CharacterEnvironment!=null ? "shared" : "scene-only")},{weather.Rain:F3},{weather.Wetness:F3},{weather.Wind.x:F4},{weather.Wind.z:F4},{visibleCount},{sample.invalid},{sample.size:F5},{sample.anchor:F5},{sample.offset:F5},{game.X:F4},{game.Z:F4},{delta:F5},{windOffset.x:F5},{windOffset.y:F5},{windOffset.z:F5},{game.Blocking},{game.Counter},{game.Hp},{game.Journey.Posts},{game.Wave},{game.Active},{pose.Position.x:F4},{pose.Position.y:F4},{pose.Position.z:F4},{atmosphericDraws},{capture}"));
            after?.Invoke(i);
            frame++;
            if (stopAfterGeometry) yield break;
        }
        frames.Flush();
        meshRows.Flush();
    }

    void RegisterActor(Transform actor, string name)
    {
        foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            bool head=renderer.name.StartsWith("Band tails",StringComparison.Ordinal);
            if (!head && !renderer.name.StartsWith("Sash end",StringComparison.Ordinal)) continue;
            tails.Add(new Tail { Actor=name, Root=actor, Anchor=Bone(actor,head?"Head":"Hips"), Source=renderer, OriginalMesh=renderer.sharedMesh });
        }
    }

    (float,float,float,int) AuditTails(bool compareNeutral)
    {
        visibleCount=0;
        float biggest=0, furthest=0, shifted=0;
        int errors=0;
        foreach(var t in tails)
        {
            if(!t.Display)
            {
                var child=t.Source.transform.Find("Wind-driven "+t.Source.name);
                if(child) { t.Display=child.GetComponent<MeshRenderer>(); t.Filter=child.GetComponent<MeshFilter>(); }
            }
            if(!t.Display || !t.Display.enabled || !t.Display.gameObject.activeInHierarchy)
            {
                bool hidden=t.Source.forceRenderingOff;
                if(hidden && t.Source.gameObject.activeInHierarchy) ReportMeshFault(t,"source hidden without replacement",ref errors);
                meshRows.WriteLine($"{frame},{section},{t.Actor},{t.Source.name},False,{hidden},0,0,True,True,,,,,,,,");
                geometryRows++;
                continue;
            }

            visibleCount++;
            var mesh=t.Filter.sharedMesh;
            mesh.GetVertices(vertices);
            if(t.CheckedTopology != mesh || compareNeutral)
            {
                t.CheckedTopology=mesh;
                t.IndicesMatch=SameTopology(t.OriginalMesh,mesh,vertices.Count);
            }
            bool finite=vertices.Count>0 && vertices.All(Finite);
            Bounds b=t.Display.bounds;
            float size=b.size.magnitude, anchor=0, rendererGap=0;
            if(finite)
            {
                foreach(var v in vertices)
                {
                    var world=t.Display.transform.TransformPoint(v);
                    finite &= Finite(world);
                    anchor=Mathf.Max(anchor,Vector3.Distance(world,t.Anchor.position));
                    rendererGap=Mathf.Max(rendererGap,Vector3.Distance(world,b.ClosestPoint(world)));
                }
            }
            biggest=Mathf.Max(biggest,size);
            furthest=Mathf.Max(furthest,anchor);
            maximumSize=Mathf.Max(maximumSize,size);
            maximumAnchorRadius=Mathf.Max(maximumAnchorRadius,anchor);
            maximumRendererGap=Mathf.Max(maximumRendererGap,rendererGap);
            float shift=-1, sewn=-1;
            if(compareNeutral)
            {
                t.Source.BakeMesh(scratch, useScale: true);
                scratch.GetVertices(reference);
                for(int sub=0;sub<mesh.subMeshCount && sub<scratch.subMeshCount;sub++)
                    if(!mesh.GetIndices(sub).SequenceEqual(scratch.GetIndices(sub)))
                        ReportMeshFault(t,"rendered triangle indices differ from independent bake",ref errors);
                shift=0; sewn=float.PositiveInfinity;
                if(reference.Count!=vertices.Count) ReportMeshFault(t,"independent bake vertex count changed",ref errors);
                else for(int i=0;i<vertices.Count;i++)
                {
                    float distance=t.Source.transform.TransformVector(vertices[i]-reference[i]).magnitude;
                    shift=Mathf.Max(shift,distance);
                    sewn=Mathf.Min(sewn,distance);
                }
                shifted=Mathf.Max(shifted,shift);
                maximumDisplacement=Mathf.Max(maximumDisplacement,shift);
                referenceRows++;
                if(shift>.28f || sewn>.003f) ReportMeshFault(t,"reference displacement or sewn anchor exceeded range",ref errors);
            }

            if(!finite || !Finite(b.center) || !Finite(b.size) || size>.90f || anchor>1.1f ||
                rendererGap>.002f || !t.IndicesMatch || !t.Source.forceRenderingOff)
                ReportMeshFault(t,FormattableString.Invariant($"finite={finite}; diagonal={size:F4}; anchor={anchor:F4}; bounds gap={rendererGap:F5}; indices={t.IndicesMatch}; source hidden={t.Source.forceRenderingOff}"),ref errors);
            meshRows.WriteLine(FormattableString.Invariant(
                $"{frame},{section},{t.Actor},{t.Source.name},True,{t.Source.forceRenderingOff},{vertices.Count},{IndexCount(mesh)/3},{finite},{t.IndicesMatch},{b.center.x:F5},{b.center.y:F5},{b.center.z:F5},{size:F5},{anchor:F5},{rendererGap:F6},{shift:F6},{sewn:F6}"));
            geometryRows++;
        }
        return (biggest,furthest,shifted,errors);
    }

    static bool SameTopology(Mesh original, Mesh result, int vertexCount)
    {
        if(original.vertexCount!=vertexCount || original.subMeshCount!=result.subMeshCount) return false;
        for(int sub=0;sub<result.subMeshCount;sub++)
        {
            if(result.GetTopology(sub)!=MeshTopology.Triangles || result.GetIndexCount(sub)!=original.GetIndexCount(sub)) return false;
            var indices=result.GetIndices(sub);
            if(indices.Any(index=>index<0 || index>=vertexCount)) return false;
            // Some mesh import layouts keep the base vertex separately. A reference bake uses the same layout.
            if(original.isReadable && !original.GetIndices(sub).SequenceEqual(indices)) return false;
        }
        return true;
    }

    static uint IndexCount(Mesh mesh)
    {
        uint count=0;
        for(int i=0;i<mesh.subMeshCount;i++) count+=mesh.GetIndexCount(i);
        return count;
    }

    void DiagnoseBake()
    {
        using var log=new StreamWriter(Path.Combine(Output,"bake-diagnostics.tsv"));
        log.WriteLine("actor\ttail\tvariant\tsource_position\tsource_scale\troot_bone_position\troot_scale\tanchor_position\traw_center\traw_diagonal\ttransform_center\ttransform_size\ttransform_anchor_error\trenderer_center\trenderer_size\trenderer_anchor_error\tunit_center\tunit_size\tunit_anchor_error\troot_center\troot_size\troot_anchor_error");
        foreach(var tail in tails)
        {
            if(!tail.Display || !tail.Display.enabled || !tail.Source.gameObject.activeInHierarchy) continue;
            var source=tail.Source;
            var proxyPosition=source.transform.position;
            var proxyRotation=source.transform.rotation;
            Matrix4x4 unscaled=Matrix4x4.TRS(proxyPosition,proxyRotation,Vector3.one);
            bool hidden=source.forceRenderingOff, update=source.updateWhenOffscreen;
            Write("display-existing",tail.Filter.sharedMesh);
            try
            {
                source.BakeMesh(scratch,false);
                Write("Bake false hidden",scratch);
                source.BakeMesh(scratch,true);
                Write("Bake true hidden",scratch);
                source.forceRenderingOff=false;
                source.BakeMesh(scratch,false);
                Write("Bake false shown",scratch);
                source.BakeMesh(scratch,true);
                Write("Bake true shown",scratch);
                source.updateWhenOffscreen=true;
                source.BakeMesh(scratch,false);
                Write("Bake false shown offscreen",scratch);
                source.BakeMesh(scratch,true);
                Write("Bake true shown offscreen",scratch);

                var node=new GameObject("Independent unscaled diagnostic skin");
                node.transform.SetPositionAndRotation(proxyPosition,proxyRotation);
                var proxy=node.AddComponent<SkinnedMeshRenderer>();
                proxy.sharedMesh=source.sharedMesh;
                proxy.bones=source.bones;
                proxy.rootBone=source.rootBone;
                proxy.updateWhenOffscreen=true;
                proxy.forceRenderingOff=true;
                var unitMesh=new Mesh();
                proxy.BakeMesh(unitMesh,false);
                Write("unscaled proxy",unitMesh);
                Destroy(unitMesh);
                Destroy(node);
            }
            finally
            {
                source.forceRenderingOff=hidden;
                source.updateWhenOffscreen=update;
            }

            void Write(string variant,Mesh mesh)
            {
                var array=mesh.vertices;
                var raw=mesh.bounds;
                string RootDetail=source.rootBone ? Describe(source.rootBone.localToWorldMatrix,array) : "---";
                log.WriteLine(FormattableString.Invariant(
                    $"{tail.Actor}\t{source.name}\t{variant}\t{source.transform.position:F5}\t{source.transform.lossyScale:F5}\t{(source.rootBone?source.rootBone.position:Vector3.zero):F5}\t{(source.rootBone?source.rootBone.lossyScale:Vector3.zero):F5}\t{tail.Anchor.position:F5}\t{raw.center:F6}\t{raw.size.magnitude:F6}\t{Describe(source.transform.localToWorldMatrix,array)}\t{Describe(source.localToWorldMatrix,array)}\t{Describe(unscaled,array)}\t{RootDetail}"));
            }

            string Describe(Matrix4x4 matrix,Vector3[] points)
            {
                if(points.Length==0)return "empty";
                var bounds=new Bounds(matrix.MultiplyPoint3x4(points[0]),Vector3.zero);
                foreach(var point in points) bounds.Encapsulate(matrix.MultiplyPoint3x4(point));
                return FormattableString.Invariant($"{bounds.center:F5}\t{bounds.size.magnitude:F5}\t{Vector3.Distance(bounds.center,tail.Anchor.position):F5}");
            }
        }

        var wide=new CameraShot(At(6,43,6),At(-9,14,11));
        ReferenceRenderPair("anomaly-wide",wide);
    }

    void ReportMeshFault(Tail tail,string detail,ref int errors)
    {
        errors++; invalidMeshes++; failed=true;
        geometryFaults.Add($"{frame} {section} {tail.Actor}/{tail.Source.name} {detail}");
    }

    void CountFootfall(RoadFootfall step) { if(section=="retry-rain" || section=="checkpoint-reset") feetDuringRetry++; }
    void CountContact(Highway.Impact kind,float x,float z,float dx,float dz)
    { if(kind==Highway.Impact.Parry || kind==Highway.Impact.Guard) leftGuardContacts++; }

    void CountAtmosphere(Camera camera)
    {
        if(running && camera==lens && camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Any(b=>b.name=="Guandao Atmosphere"))
            atmosphericDraws++;
    }

    void Render(CameraShot shot, string path)
    {
        lens.transform.SetPositionAndRotation(shot.Position,shot.Rotation);
        var oldTarget=lens.targetTexture;
        var oldActive=RenderTexture.active;
        float oldAspect=lens.aspect;
        try
        {
            lens.targetTexture=screen;
            lens.aspect=Width/(float)Height;
            Canvas.ForceUpdateCanvases();
            previousDrawCheck=atmosphericDraws;
            lens.Render();
            if(atmosphericDraws!=previousDrawCheck+1 ||
                lens.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Any(b=>b.name=="Guandao Atmosphere")) missingDraws++;
            if(path==null) return;
            Graphics.Blit(screen,resolved);
            RenderTexture.active=resolved;
            pixels.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
            pixels.Apply(false);
            File.WriteAllBytes(path,path.EndsWith(".png",StringComparison.Ordinal) ? pixels.EncodeToPNG() : pixels.EncodeToJPG(92));
        }
        finally
        {
            lens.targetTexture=oldTarget;
            lens.aspect=oldAspect;
            RenderTexture.active=oldActive;
        }
    }

    void ReferenceRenderPair(string name, CameraShot shot)
    {
        string folder=Path.Combine(Output,"stills");
        Render(shot,Path.Combine(folder,name+"-deformed.png"));
        var replaced=tails.Where(t=>t.Display && t.Display.enabled && t.Display.gameObject.activeInHierarchy &&
            t.Source.forceRenderingOff).ToArray();
        try
        {
            foreach(var tail in replaced) { tail.Display.enabled=false; tail.Source.forceRenderingOff=false; }
            Render(shot,Path.Combine(folder,name+"-source.png"));
        }
        finally
        {
            foreach(var tail in replaced) { tail.Source.forceRenderingOff=true; tail.Display.enabled=true; }
        }
    }

    void SetStress(Vector3 direction) => stress=new RoadWeather(direction,1,1,1);
    Vector3 ClothVector()=>(Vector3)clothMotion.GetValue(driver.Hero.GetComponent<RoadCharacterAnimation>());
    Vector3 At(float x,float z,float y)=>route.World(x,z)+Vector3.up*y;
    CameraShot RunCamera() => new CameraShot(driver.Hero.position+new Vector3(-2.4f,1.6f,3.65f),
        driver.Hero.position+new Vector3(.14f,1f,.05f));
    static Transform Bone(Transform actor,string name)=>actor.GetComponentsInChildren<Transform>(true)
        .Last(t=>t.name.EndsWith(":"+name,StringComparison.Ordinal));
    static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);

    void Pose(float x,float z,float foeX,float foeZ)
    {
        game.X=x; game.Z=z; game.FaceX=0; game.FaceZ=1;
        game.Foes[1].X=foeX; game.Foes[1].Z=foeZ;
        game.Foes[0].X=-2.21f; game.Foes[0].Z=Mathf.Max(35.18f,foeZ+.9f);
        game.Foes[2].X=2.78f; game.Foes[2].Z=Mathf.Max(36.25f,foeZ+1.6f);
        route.ResetActors();
        ClearAccumulator();
    }

    void ClearAccumulator()=>driver.GetType().GetField("accumulator",Private).SetValue(driver,0f);
    void Drive(Vector3 motion=default,bool guard=false,bool retry=false)
    {
        attack.SetValue(driver,false);
        drive.Invoke(driver,new object[]{motion,false,false,retry,guard,Step});
    }

    void Check(bool ok,string message)
    {
        results.Add((ok?"PASS ":"FAIL ")+message);
        if(!ok) failed=true;
    }

    void Finish()
    {
        if(finished) return;
        finished=true;
        running=false;
        Camera.onPreRender -= CountAtmosphere;
        frames?.Dispose();
        meshRows?.Dispose();
        File.WriteAllLines(Path.Combine(Output,"checks.txt"),results);
        File.WriteAllLines(Path.Combine(Output,"geometry-faults.txt"),geometryFaults);
        File.WriteAllText(Path.Combine(Output,"summary.txt"),FormattableString.Invariant(
            $"frames={frame}\nactive_reference_samples={referenceRows}\ntail_rows={geometryRows}\ninvalid_mesh_samples={invalidMeshes}\nmaximum_bounds_diagonal_m={maximumSize:F6}\nmaximum_anchor_distance_m={maximumAnchorRadius:F6}\nmaximum_reference_deformation_m={maximumDisplacement:F6}\nmaximum_renderer_bounds_gap_m={maximumRendererGap:F6}\natmosphere_draws={atmosphericDraws}\nmissing_or_retained_draws={missingDraws}\n120hz_frames={ratesNear120}\n"));
        File.WriteAllText(Path.Combine(Output,"exit-code.txt"),failed?"2":"0");
        if(scratch) Destroy(scratch);
        if(screen) Destroy(screen);
        if(resolved) Destroy(resolved);
        if(pixels) Destroy(pixels);
    }
}
