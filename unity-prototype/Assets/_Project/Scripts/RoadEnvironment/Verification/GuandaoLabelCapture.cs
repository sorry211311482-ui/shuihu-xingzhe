using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Arena;
using Xingzhe.Progression;
using Xingzhe.RoadEnvironment;

[DefaultExecutionOrder(31000)]
public sealed class GuandaoLabelCapture : MonoBehaviour
{
    static readonly (string Name, int Frames)[] Cases =
    {
        ("live_wave", 252), ("cluster", 128), ("left_edge", 144), ("right_edge", 144),
        ("lock_switch", 136), ("zoom", 180), ("upper_edge", 108), ("lower_edge", 108),
        ("cluster_parry", 96)
    };

    const int WarmupFrames = 32;
    const string HalfHealthLine = "石横   好身手！再接我一招！";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    JingyanggangDriver driver;
    HighwayView route;
    Highway road;
    Camera lens;
    Canvas canvas;
    RectTransform bossHud, heroHud;
    Text speech, feedback, tip;
    AudioSource voice;
    RectTransform[] tagRoots, tagTracks;
    Text[] captions;
    MeshRenderer[] parryEdges;
    MethodInfo drive;
    FieldInfo attack;
    RenderTexture target, previous;
    Texture2D readback;
    StreamWriter frames, tags;
    string output;
    int width, height, scenario, frame = 1 - WarmupFrames, total;
    int previousLock, automaticPairs;
    double unscaledStarted;
    bool ready, failed, proofOnly;
    readonly Rect?[] previousTags = new Rect?[3];
    readonly Vector3[] previousHeads = new Vector3[3];
    readonly Vector3[] corners = new Vector3[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartWhenRequested()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-qaOut") >= 0)
            new GameObject("Guandao label capture").AddComponent<GuandaoLabelCapture>();
    }

    static object Get(object instance, string name) => instance.GetType().GetField(name, Private).GetValue(instance);

    void Setup()
    {
        width = int.Parse(Argument("-qaWidth"), Invariant);
        height = int.Parse(Argument("-qaHeight"), Invariant);
        output = Argument("-qaOut");
        proofOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-qaPreflight") >= 0;
        if (!Application.isPlaying || SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Metal)
            throw new InvalidOperationException("Expected Unity Play with the Metal backend.");
        Directory.CreateDirectory(output);
        driver = FindAnyObjectByType<JingyanggangDriver>();
        route = driver.Route;
        road = (Highway)Get(driver, "highway");
        if (!driver.TownPreview || road == null || !route.isActiveAndEnabled)
            throw new InvalidOperationException("Expected the Yanggu project’s generated Highway preview scene in Play mode.");

        driver.enabled = false;
        Application.runInBackground = true;
        var environment = route.GetComponent<RoadEnvironmentController>();
        if (!environment) throw new InvalidOperationException("The packaged label audit must use the integrated scene.");
        environment.SelectWeather(RoadWeatherPreset.RainNight, true);
        drive = driver.GetType().GetMethod("DriveHighway", Private);
        attack = driver.GetType().GetField("attack", Private);
        lens = driver.View.GetComponent<Camera>();
        target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Combat22 QA framebuffer" };
        previous = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Combat22 QA previous frame" };
        if (!target.Create() || !previous.Create()) throw new InvalidOperationException("Could not create Metal framebuffers.");
        lens.enabled = false; // Render once in Record at the exact sampled HUD state.
        lens.targetTexture = target;
        lens.aspect = (float)width / height;
        readback = new Texture2D(width, height, TextureFormat.RGB24, false);
        canvas = ((Transform)Get(route, "panel")).GetComponent<Canvas>();
        bossHud = (RectTransform)Get(route, "bossPlate");
        heroHud = (RectTransform)((Text)Get(route, "heroHp")).transform.parent;
        speech = (Text)Get(route, "speech");
        feedback = (Text)Get(route, "feedback");
        tip = (Text)Get(route, "tip");
        voice = (AudioSource)Get(route, "voice");
        if (!voice) throw new InvalidOperationException("HighwaySpeech did not create its AudioSource.");
        parryEdges = (MeshRenderer[])Get(Get(Get(route, "fx"), "ink"), "breakEdge");
        var viewTags = (Array)Get(route, "tags");
        tagRoots = new RectTransform[viewTags.Length];
        tagTracks = new RectTransform[viewTags.Length];
        captions = new Text[viewTags.Length];
        for (int i = 0; i < viewTags.Length; i++)
        {
            object viewTag = viewTags.GetValue(i);
            tagRoots[i] = (RectTransform)viewTag.GetType().GetField("root").GetValue(viewTag);
            tagTracks[i] = (RectTransform)viewTag.GetType().GetField("track").GetValue(viewTag);
            captions[i] = (Text)viewTag.GetType().GetField("caption").GetValue(viewTag);
        }

        Time.captureFramerate = 60;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        frames = new StreamWriter(Path.Combine(output, "frames.csv"));
        frames.WriteLine("case,frame,unity_frame,lock,spread_m,camera_x,camera_y,camera_z,pitch,camera_to_hero_m,hero_x,hero_z,hero_hp,boss_hp,boss_hud,hero_hud,speech_box,speech,canvas_w,canvas_h,canvas_scale,delta_seconds,cue,voice_clip,voice_playing,voice_samples,feedback_box,tip_box");
        tags = new StreamWriter(Path.Combine(output, "tags.csv"));
        tags.WriteLine("case,frame,unity_frame,foe,kind,foe_x,foe_z,hp,tell,head_x,head_y,head_depth,visible,label_box,caption,foe_health_bar_box,stun,parry_edge_visible,body_on_screen");
        road.Journey.Secure(0);
        road.Journey.EquipStaff();
        unscaledStarted = Time.realtimeSinceStartupAsDouble;
        ready = true;
        Debug.Log($"[GuandaoQA] PLAY_BEGIN scene={driver.gameObject.scene.path} product={Application.productName} " +
                  $"utc={DateTime.UtcNow:o} unity={Application.unityVersion} batch={Application.isBatchMode} " +
                  $"graphics={SystemInfo.graphicsDeviceType} device={SystemInfo.graphicsDeviceName} target={width}x{height}");
    }

    void Update()
    {
        if (failed || Time.frameCount < 9) return;
        try
        {
            if (!ready) Setup();
            string name = proofOnly ? "proof" : Cases[scenario].Name;
            if (frame == 1 - WarmupFrames) Prepare(name);
            if (frame <= 0) return;

            if (proofOnly)
            {
                if (frame == 2)
                {
                    road.Foes[0].Hp = road.Foes[0].Max / 2;
                    road.Tick(0, 0, false, false, false);
                }
                return;
            }

            if (frame == 1) road.Speech.Step(road);
            // Stage the authentic cue again for later edge reentry and camera return.
            // The runtime voice and HUD still govern when the text appears and expires.
            if ((name is "left_edge" or "right_edge") && frame == 85 || name == "zoom" && frame == 118)
                road.Speech.Clear();
            if ((name is "left_edge" or "right_edge") && frame == 86 || name == "zoom" && frame == 119)
                road.Speech.Step(road);
            SetStimulus(name, frame);
        }
        catch (Exception exception) { Exit(exception); }
    }

    void Prepare(string name)
    {
        road.Retry();
        road.X = 0;
        road.Z = 57.3f;
        road.Active = true;
        var reinforce = typeof(Highway).GetMethod("Reinforce", Private);
        reinforce.Invoke(road, null);
        reinforce.Invoke(road, null);
        if (road.Wave != 2 || road.Journey.Posts != 1 || road.Foes.Count != 3)
            throw new InvalidOperationException("Expected the third wave of the relay courtyard.");
        road.Foes[0].Hp = name == "proof" ? road.Foes[0].Max / 2 + 1 : 224;
        road.Foes[0].Tell = name == "live_wave" ? 0 : 24;
        if (name == "proof") road.Speech.Step(road);
        SetPoses(name, 0);
        LockBoss();
        if (name is "upper_edge" or "lower_edge") road.ToggleLock();
        route.ResetActors();
        automaticPairs = 0;
        previousLock = -99;
        Array.Clear(previousTags, 0, previousTags.Length);
        Debug.Log($"[GuandaoQA] CASE_PREPARE {name} post={road.Journey.Posts} wave={road.Wave + 1}/{road.Waves} " +
                  $"boss_hp={road.Foes[0].Hp} subtitle={road.Speech.Line}");
    }

    void LockBoss()
    {
        if (road.Locked == null) road.ToggleLock();
        for (int i = 0; i < road.Foes.Count && road.Locked != road.Foes[0]; i++) road.NextTarget();
    }

    void SetStimulus(string name, int f)
    {
        if (name == "live_wave")
        {
            if (f is 45 or 90 or 135 or 180) road.NextTarget();
            if (f is 211 or 230) road.ToggleLock();
            Vector3 movement = f <= 50 ? Vector3.forward :
                               f <= 100 ? new Vector3(.8f, 0, .21f) :
                               f <= 160 ? new Vector3(-.82f, 0, -.25f) :
                               f <= 210 ? new Vector3(.35f, 0, -.81f) : Vector3.zero;
            bool guard = road.Foes.Exists(enemy => enemy.Tell > 0 && enemy.Tell <= 10);
            attack.SetValue(driver, false);
            drive.Invoke(driver, new object[] { movement, false, false, false, guard, Time.deltaTime });
            return;
        }

        SetPoses(name, f);
        if (name == "cluster_parry" && f >= 31)
        {
            bool parryFrame = f == 31;
            if (parryFrame)
            {
                road.Foes[0].Tell = 0;
                road.Foes[2].Tell = 1;
            }
            road.Tick(0, 0, false, false, parryFrame);
        }
        if (name == "lock_switch")
        {
            if (f is 31 or 55 or 79 or 103) road.NextTarget();
            if (f is 115 or 125) road.ToggleLock();
        }
        driver.Hero.position = route.World(road.X, road.Z);
    }

    void SetPoses(string name, int f)
    {
        if (name == "live_wave") return;

        void Position(int i, float x, float z)
        {
            road.Foes[i].X = x;
            road.Foes[i].Z = z;
        }

        float Phase(int start, int end) => Mathf.InverseLerp(start, end, f);
        switch (name)
        {
            case "cluster":
                float drift = .85f * Mathf.Sin(f / 128f * 2 * Mathf.PI);
                Position(0, drift, 60.1f);
                Position(1, drift + .22f + .55f * Mathf.Sin(f / 128f * 2 * Mathf.PI), 61.23f);
                Position(2, drift - .28f, 58.97f);
                break;
            case "proof":
            case "cluster_parry":
            case "lock_switch":
                Position(0, 0, 60.1f);
                Position(1, .22f, 61.23f);
                Position(2, -.28f, 58.97f);
                break;
            case "left_edge":
            case "right_edge":
                int side = name == "left_edge" ? -1 : 1;
                road.X = -3.45f * side;
                road.Z = 57.7f;
                Position(0, -2.45f * side, 59.8f);
                float across = f <= 60 ? Mathf.Lerp(-1.4f, 4.7f, Phase(12, 60)) :
                                         Mathf.Lerp(4.7f, -1.4f, Phase(74, 128));
                Position(side == -1 ? 2 : 1, side * across, 55.6f);
                Position(side == -1 ? 1 : 2, -4.5f * side, 60.0f);
                break;
            case "zoom":
                float zoom = f <= 86 ? Mathf.SmoothStep(0, 1, Phase(20, 86)) :
                                       Mathf.SmoothStep(1, 0, Phase(106, 167));
                Position(0, -.18f, 59.0f);
                Position(1, Mathf.Lerp(.62f, 4.35f, zoom), Mathf.Lerp(59.5f, 63.1f, zoom));
                Position(2, -.7f, 58.28f);
                break;
            case "upper_edge":
                road.Z = 49.05f;
                Position(0, 0, 52.8f);
                Position(1, 1.2f, Mathf.Lerp(57.2f, 64.45f, Phase(9, 82)));
                Position(2, -.90f, 55.8f);
                break;
            case "lower_edge":
                road.Z = 61.3f;
                Position(0, 0, 64.2f);
                Position(1, 1.25f, 62.45f);
                Position(2, -.70f, Mathf.Lerp(60f, 49.0f, Phase(9, 84)));
                break;
        }
    }

    void LateUpdate()
    {
        if (!ready || failed) return;
        try
        {
            if (frame > 0)
            {
                Record();
                if (proofOnly && frame == 12)
                {
                    frames.Dispose();
                    tags.Dispose();
                    Debug.Log($"[GuandaoQA] PREFLIGHT_END proof_frames={total} utc={DateTime.UtcNow:o}");
                    failed = true;
                    Application.Quit(0);
                    return;
                }
            }
            if (++frame <= (proofOnly ? 12 : Cases[scenario].Frames)) return;

            frames.Flush();
            tags.Flush();
            Debug.Log($"[GuandaoQA] CASE_END {Cases[scenario].Name} rendered_frames={Cases[scenario].Frames} total={total}");
            if (++scenario == Cases.Length)
            {
                frames.Dispose();
                tags.Dispose();
                Debug.Log($"[GuandaoQA] PLAY_END target={width}x{height} rendered_frames={total} " +
                          $"elapsed={Time.realtimeSinceStartupAsDouble - unscaledStarted:0.0}s utc={DateTime.UtcNow:o}");
                Application.Quit(0);
                failed = true;
            }
            frame = 1 - WarmupFrames;
        }
        catch (Exception exception) { Exit(exception); }
    }

    void Record()
    {
        var name = proofOnly ? "proof" : Cases[scenario].Name;
        if (road.Foes.Count != 3 || road.Wave != 2 || road.Hp <= 0)
            throw new InvalidOperationException($"{name} frame {frame}: expected three live-wave actors and a living player.");

        Canvas.ForceUpdateCanvases();
        lens.Render();
        if (frame == 1)
            Debug.Log($"[GuandaoQA] VIEW {name} camera={lens.pixelWidth}x{lens.pixelHeight} " +
                      $"screen={Screen.width}x{Screen.height} canvas={canvas.pixelRect} scale={canvas.scaleFactor:0.000}");
        if (lens.pixelWidth != width || lens.pixelHeight != height ||
            Mathf.Abs(canvas.pixelRect.width - width) > .1f || Mathf.Abs(canvas.pixelRect.height - height) > .1f)
            throw new InvalidOperationException($"Incorrect camera/canvas pixel resolution {lens.pixelRect} / {canvas.pixelRect}.");

        if (proofOnly || (name == "live_wave" && frame == 1))
            VerifyOpening(name);
        if (name == "cluster_parry" && frame == 31)
        {
            bool ringVisible = parryEdges[2].enabled;
            if (road.Foes[2].Stun != 52 || !ringVisible || speech.text != HalfHealthLine ||
                !Array.TrueForAll(tagRoots, tag => tag.gameObject.activeInHierarchy))
                throw new InvalidOperationException("The parry did not render the new ring, all three labels, and the half-health subtitle together.");
            Debug.Log($"[GuandaoQA] PARRY_RENDERED frame={frame} unity_frame={Time.frameCount} " +
                      $"foe=2 stun={road.Foes[2].Stun} ring={ringVisible} subtitle={speech.text}");
        }

        int locked = road.Foes.IndexOf(road.Locked);
        var offset = lens.transform.position - driver.Hero.position;
        float spread = Mathf.Max(road.Distance(road.Foes[0]), road.Distance(road.Foes[1]), road.Distance(road.Foes[2]));
        AudioClip currentClip = voice.clip;
        int samplePosition = currentClip ? voice.timeSamples : 0;
        frames.WriteLine($"{name},{frame},{Time.frameCount},{locked},{N(spread)}," +
                         $"{N(offset.x + road.X)},{N(offset.y)},{N(offset.z + road.Z)},{N(lens.transform.eulerAngles.x)},{N(offset.magnitude)}," +
                         $"{N(road.X)},{N(road.Z)},{road.Hp},{road.Foes[0].Hp}," +
                         $"{Box(Contents(bossHud))},{Box(Contents(heroHud))},{Box(string.IsNullOrEmpty(speech.text) ? null : Bounds(speech.rectTransform))}," +
                         $"{Quote(speech.text)},{N(canvas.pixelRect.width)},{N(canvas.pixelRect.height)},{N(canvas.scaleFactor)},{N(Time.deltaTime)}," +
                         $"{road.Speech.Current},{Quote(currentClip ? currentClip.name : "")},{(voice.isPlaying ? 1 : 0)},{samplePosition}," +
                         $"{Box(TextBounds(feedback))},{Box(TextBounds(tip))}");
        bool jump = false, clipped = false;
        for (int i = 0; i < tagRoots.Length; i++)
        {
            var foe = road.Foes[i];
            var head = Project(route.Men[i].position + Vector3.up * 2.22f);
            var tag = Contents(tagRoots[i]);
            tags.WriteLine($"{name},{frame},{Time.frameCount},{i},{foe.Kind},{N(foe.X)},{N(foe.Z)},{foe.Hp},{foe.Tell}," +
                           $"{N(head.x)},{N(head.y)},{N(head.z)},{(tag.HasValue ? 1 : 0)},{Box(tag)}," +
                           $"{Quote(tag.HasValue ? captions[i].text : "")},{Box(Contents(tagTracks[i]))}," +
                           $"{foe.Stun},{(parryEdges[i].enabled ? 1 : 0)},{(BodyIntersectsScreen(route.Men[i].position) ? 1 : 0)}");
            if (frame > 1 && tag.HasValue && previousTags[i].HasValue)
            {
                Vector2 labelDelta = tag.Value.center - previousTags[i].Value.center;
                Vector2 headDelta = (Vector2)(head - previousHeads[i]);
                jump |= labelDelta.magnitude >= 34 && headDelta.magnitude <= 12;
            }
            if (frame > 1 && foe.Kind != 2 && tag.HasValue != previousTags[i].HasValue) clipped = true;
            previousTags[i] = tag;
            previousHeads[i] = head;
        }

        bool lockChanged = frame > 1 && locked != previousLock;
        if ((proofOnly && frame is 1 or 2 or 12) || (!proofOnly &&
            (frame == 1 || frame == Cases[scenario].Frames ||
            (name == "cluster" && fIn(frame, 32, 64, 96)) ||
            (name == "zoom" && fIn(frame, 20, 53, 86, 106, 167)) ||
            (name == "cluster_parry" && fIn(frame, 30, 31, 45, 72, 73)) ||
            ((name == "left_edge" || name == "right_edge" || name == "lower_edge") && fIn(frame, 30, 60, 80, 120)))))
            SaveImage(target, name, frame);
        if (lockChanged || ((jump || clipped) && automaticPairs < 14))
        {
            SaveImage(previous, name, frame - 1);
            SaveImage(target, name, frame);
            if (!lockChanged) automaticPairs++;
            Debug.Log($"[GuandaoQA] EVENT {name} frame={frame} lock={previousLock}->{locked} jump={jump} side_visibility_change={clipped}");
        }
        previousLock = locked;
        Graphics.CopyTexture(target, previous);
        total++;
    }

    bool BodyIntersectsScreen(Vector3 basePosition)
    {
        // Independent screen-space check of the visible torso, hips and head.
        Vector3 lower = basePosition + Vector3.up * .42f;
        Vector3 upper = basePosition + Vector3.up * 1.90f;
        Vector3 side = lens.transform.right * .29f;
        Vector3 a = Project(lower - side), b = Project(lower + side);
        Vector3 c = Project(upper - side), d = Project(upper + side);
        if (Mathf.Min(a.z, b.z, c.z, d.z) <= lens.nearClipPlane) return false;
        float overlapX = Mathf.Min(width, Mathf.Max(a.x,b.x,c.x,d.x)) - Mathf.Max(0, Mathf.Min(a.x,b.x,c.x,d.x));
        float overlapY = Mathf.Min(height, Mathf.Max(a.y,b.y,c.y,d.y)) - Mathf.Max(0, Mathf.Min(a.y,b.y,c.y,d.y));
        return overlapX >= 3 && overlapY >= 8;
    }

    void VerifyOpening(string name)
    {
        if (proofOnly && frame != 2 && frame != 12) return;
        bool tagGroupVisible = Array.TrueForAll(tagRoots, tag => tag.gameObject.activeInHierarchy) &&
                               captions[0].text.Contains("石横") && captions[1].text.Contains("刀客") &&
                               captions[2].text.Contains("棍手");
        bool expectedCue = road.Speech.Current == ShiHengSpeech.Cue.HalfHealth;
        bool actualSubtitle = speech.text == HalfHealthLine && speech.cachedTextGenerator.vertexCount > 4
                              && !speech.canvasRenderer.cull;
        bool playing = voice.clip && voice.clip.name == "HalfHealth" && voice.isPlaying;
        if (!expectedCue || !actualSubtitle || !tagGroupVisible || !playing)
            throw new InvalidOperationException($"Half-health frame did not render as expected: case={name} frame={frame} " +
                $"cue={road.Speech.Current} subtitle={speech.text} tags={tagGroupVisible} clip={voice.clip} playing={voice.isPlaying}.");
        Debug.Log($"[GuandaoQA] BASELINE_RENDERED case={name} frame={frame} unity_frame={Time.frameCount} " +
                  $"boss={road.Foes[0].Hp}/{road.Foes[0].Max} cue={road.Speech.Current} " +
                  $"clip={voice.clip.name} duration={voice.clip.length:0.000} playing={voice.isPlaying} samples={voice.timeSamples} " +
                  $"glyph_vertices={speech.cachedTextGenerator.vertexCount} tags={tagGroupVisible} subtitle={speech.text}");
    }

    Rect? TextBounds(Text text) => string.IsNullOrEmpty(text.text) ? null : Bounds(text.rectTransform);

    static bool fIn(int frame, params int[] options) => Array.IndexOf(options, frame) >= 0;

    Rect? Contents(RectTransform root)
    {
        if (!root.gameObject.activeInHierarchy) return null;
        Rect? union = null;
        foreach (var graphic in root.GetComponentsInChildren<Graphic>())
        {
            if (!graphic.isActiveAndEnabled || graphic.color.a <= 0 ||
                graphic is Text text && string.IsNullOrEmpty(text.text)) continue;
            Rect r = Bounds(graphic.rectTransform);
            if (!union.HasValue) union = r;
            else
            {
                Rect old = union.Value;
                union = Rect.MinMaxRect(Mathf.Min(r.xMin, old.xMin), Mathf.Min(r.yMin, old.yMin),
                                        Mathf.Max(r.xMax, old.xMax), Mathf.Max(r.yMax, old.yMax));
            }
        }
        return union;
    }

    Rect Bounds(RectTransform rect)
    {
        rect.GetWorldCorners(corners);
        var a = Project(corners[0]);
        var b = Project(corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    Vector3 Project(Vector3 world)
    {
        var viewport = lens.WorldToViewportPoint(world);
        return new Vector3(viewport.x * width, viewport.y * height, viewport.z);
    }

    void SaveImage(RenderTexture texture, string name, int f)
    {
        string path = Path.Combine(output, $"{name}-{f:0000}.png");
        if (File.Exists(path)) return;
        var active = RenderTexture.active;
        RenderTexture.active = texture;
        readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
        RenderTexture.active = active;
        readback.Apply(false);
        File.WriteAllBytes(path, readback.EncodeToPNG());
    }

    static string N(float v) => v.ToString("0.####", Invariant);
    static string Box(Rect? rect) => rect is Rect r ? $"{N(r.xMin)}|{N(r.yMin)}|{N(r.xMax)}|{N(r.yMax)}" : "";
    static string Quote(string s) => "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";

    static string Argument(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, key);
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException(key);
        return args[index + 1];
    }

    void Exit(Exception exception)
    {
        failed = true;
        frames?.Dispose();
        tags?.Dispose();
        Debug.LogError("[GuandaoQA] FAILED");
        Debug.LogException(exception);
        Application.Quit(1);
    }
}
