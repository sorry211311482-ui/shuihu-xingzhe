using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.Arena
{
    public sealed class JingyangDriver : MonoBehaviour
    {
        JingyangRun run = new JingyangRun();
        readonly Dictionary<Color,Material> palette = new Dictionary<Color,Material>();
        static readonly Color Wood = new Color(.31f,.17f,.09f);
        static readonly Color Ink = new Color(.1f,.14f,.17f);
        static readonly Color Gold = new Color(.95f,.58f,.16f);
        static readonly Color Red = new Color(.8f,.14f,.06f);
        Transform hero, tiger, staff, arm, head, tail, view;
        Vector3 forward = Vector3.forward;
        Text hud;
        Font font;
        Light sun;

        Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Color tint,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent,false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            var renderer = item.GetComponent<Renderer>();
            if (!palette.TryGetValue(tint,out var material))
            {
                material = new Material(renderer.sharedMaterial) {color=tint};
                palette.Add(tint,material);
            }
            renderer.sharedMaterial = material;
            return item.transform;
        }

        Transform Root(string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform,false);
            return root;
        }

        void Start()
        {
            view = Root("Main Camera");
            view.gameObject.tag = "MainCamera";
            var camera = view.gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.55f,.56f,.52f);
            camera.fieldOfView = 58;
            sun = Root("暮光").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(40,-35,0);
            sun.intensity = 1.3f;
            Landscape();
            Actors();
            Overlay();
            Present();
        }

        void Landscape()
        {
            Part(transform,"冈",new Vector3(0,-.2f,20),new Vector3(42,.4f,70),new Color(.28f,.32f,.21f));
            var dirt = new Color(.59f,.45f,.31f);
            Part(transform,"官道",new Vector3(0,0,14),new Vector3(3,.04f,34),dirt);
            Part(transform,"青石坪",new Vector3(0,0,37),new Vector3(16,.05f,16),dirt);
            for (int i=0;i<=24;i++)
            {
                float x = -4*(float)System.Math.Sin(i*System.Math.PI/24);
                Part(transform,"溪径",new Vector3(x,.01f,i*.5f),new Vector3(1.6f,.04f,.8f),dirt);
            }
            Part(transform,"溪",new Vector3(-6.4f,.01f,6),new Vector3(1,.04f,13),new Color(.27f,.49f,.52f));
            Part(transform,"破包袱",new Vector3(-4,.21f,6),new Vector3(.7f,.4f,.6f),Red,PrimitiveType.Sphere);
            for(int i=0;i<17;i++)
            foreach(int side in new[]{-1,1})
            {
                float x = side*(9+i%3);
                Part(transform,"松",new Vector3(x,2,i*3),new Vector3(.5f,4,.5f),Wood);
                Part(transform,"冠",new Vector3(x,4,i*3),new Vector3(4,5+i%3,4),
                    new Color(.11f,.23f,.17f),PrimitiveType.Sphere);
            }
            Part(transform,"酒棚",new Vector3(5,3,14),new Vector3(6,.4f,5),Ink);
            foreach(int z in new[]{12,16})
            foreach(int x in new[]{3,7})
                Part(transform,"柱",new Vector3(x,1.5f,z),new Vector3(.22f,3,.22f),Wood);
            Part(transform,"木案",new Vector3(3,.5f,14),new Vector3(1,1,3),Wood);
            Part(transform,"酒旗",new Vector3(2,2.3f,12),new Vector3(1.5f,1.8f,.08f),Red);
            for(int i=0;i<3;i++)
                Part(transform,"碗",new Vector3(3,1.07f,13+i),new Vector3(.36f,.09f,.36f),Gold,PrimitiveType.Cylinder);
            Part(transform,"榜",new Vector3(-2,1.2f,23),new Vector3(1.6f,2.4f,.18f),Wood);
            Part(transform,"榜文",new Vector3(-2,1.5f,22.9f),new Vector3(1.2f,1.4f,.04f),Gold);
            Part(transform,"青石",new Vector3(3,.45f,29),new Vector3(3,1.3f,2),Ink,PrimitiveType.Sphere);
        }

        void Actors()
        {
            hero = Root("武松");
            Part(hero,"衣",new Vector3(0,.88f,0),new Vector3(.72f,.85f,.55f),Ink,PrimitiveType.Capsule);
            Part(hero,"头",new Vector3(0,1.78f,0),new Vector3(.44f,.45f,.44f),Wood,PrimitiveType.Sphere);
            Part(hero,"带",new Vector3(0,1,0),new Vector3(.75f,.14f,.58f),Red);
            arm = Part(hero,"拳",new Vector3(.42f,1.25f,.2f),new Vector3(.25f,.25f,.65f),Wood);
            staff = Part(hero,"哨棒",new Vector3(.45f,1.25f,.5f),new Vector3(.07f,1.25f,.07f),Gold,PrimitiveType.Cylinder);
            tiger = Root("大虫");
            Part(tiger,"身",new Vector3(0,.85f,0),new Vector3(1,.85f,2),Gold,PrimitiveType.Sphere);
            head = Part(tiger,"首",new Vector3(0,1,1),new Vector3(.84f,.75f,.8f),Gold);
            tail = Part(tiger,"尾",new Vector3(0,.85f,-1.45f),new Vector3(.13f,.13f,1.4f),Ink);
            foreach(int s in new[]{-1,1})
            {
                Part(tiger,"耳",new Vector3(s*.3f,1.4f,1),new Vector3(.2f,.2f,.2f),Ink);
                foreach(int t in new[]{-1,1})
                    Part(tiger,"足",new Vector3(s*.3f,.4f,t*.58f),new Vector3(.26f,.8f,.3f),Gold);
            }
            for(int i=-1;i<=1;i++)
                Part(tiger,"纹",new Vector3(0,.93f,.36f*i),new Vector3(1,.77f,.11f),Ink,PrimitiveType.Sphere);
        }

        void Overlay()
        {
            var canvas = new GameObject("提示",typeof(RectTransform));
            canvas.transform.SetParent(transform,false);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var panel = new GameObject("底",typeof(RectTransform)).AddComponent<Image>();
            panel.transform.SetParent(canvas.transform,false);
            panel.rectTransform.anchoredPosition = new Vector2(0,293);
            panel.rectTransform.sizeDelta = new Vector2(1120,94);
            panel.color = new Color(.05f,.06f,.07f,.86f);
            hud = new GameObject("回目",typeof(RectTransform)).AddComponent<Text>();
            hud.transform.SetParent(panel.transform,false);
            hud.rectTransform.sizeDelta = new Vector2(1100,90);
            font = Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Microsoft YaHei","Noto Sans CJK SC"},24);
            hud.font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hud.alignment = TextAnchor.MiddleCenter;
            hud.fontSize = 23;
            hud.color = new Color(1,.9f,.7f);
        }

        void Update()
        {
            float x = 0, z = 0;
            bool use = false, drink = false, dodge = false, attack = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                x = (k.dKey.isPressed ? 1 : 0)-(k.aKey.isPressed ? 1 : 0);
                z = (k.wKey.isPressed ? 1 : 0)-(k.sKey.isPressed ? 1 : 0);
                use = k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame;
                drink = k.cKey.wasPressedThisFrame;
                dodge = k.spaceKey.wasPressedThisFrame;
            }
            attack = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            x = (Input.GetKey(KeyCode.D) ? 1 : 0)-(Input.GetKey(KeyCode.A) ? 1 : 0);
            z = (Input.GetKey(KeyCode.W) ? 1 : 0)-(Input.GetKey(KeyCode.S) ? 1 : 0);
            use = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);
            drink = Input.GetKeyDown(KeyCode.C);
            dodge = Input.GetKeyDown(KeyCode.Space);
            attack = Input.GetMouseButtonDown(0);
#endif
            if (drink) run.Drink();
            if (use)
            {
                if (run.StageNow == Stage.Won) run = new JingyangRun();
                else run.Use();
            }
            if (attack && (!dodge || run.Stick == 1)) run.Hit();
            if (dodge) run.Dodge();
            var dir = forward*z + new Vector3(forward.z,0,-forward.x)*x;
            float remaining = Mathf.Min(Time.deltaTime,.15f);
            while (remaining > 0)
            {
                float dt = Mathf.Min(.016f,remaining);
                run.Tick(dt,dir.x,dir.z);
                remaining -= dt;
            }
            Present();
        }

        void Present()
        {
            bool arena = run.StageNow == Stage.Fight || run.StageNow == Stage.Lost || run.StageNow == Stage.Won;
            var p = new Vector3(run.X,0,run.Z);
            var t = new Vector3(run.TigerX,0,run.TigerZ);
            if (!arena) forward = Vector3.forward;
            else if (run.Distance > .1f) forward = (t-p).normalized;
            hero.position = p;
            hero.forward = forward;
            staff.gameObject.SetActive(run.Stick > 0);
            staff.localRotation = Quaternion.Euler(run.Swing > .32f ? 85 : 24,0,0);
            arm.localPosition = new Vector3(.42f,1.25f,run.Swing > .17f ? .67f : .2f);
            hero.localRotation = hero.localRotation * Quaternion.Euler(run.Evasion > 0 ? 40 : 0,0,0);
            tiger.gameObject.SetActive(arena);
            tiger.position = t + new Vector3(0,run.Lunging ? .32f : 0,0);
            tiger.forward = forward * -1;
            if (run.StageNow == Stage.Won) tiger.localRotation = tiger.localRotation * Quaternion.Euler(0,0,90);
            head.localPosition = new Vector3(0,run.Warning ? (run.Move == 0 ? .64f : 1.28f) : 1,1);
            tail.localRotation = Quaternion.Euler(0,run.Move == 2 && run.Warning ? 75 : 0,0);
            sun.color = run.Z < 23 ? new Color(1,.8f,.57f) : new Color(.72f,.83f,1);
            float back = arena ? 5 : 4;
            if (arena && Mathf.Abs(forward.x) > .01f)
                back = Mathf.Min(back,(8 + (forward.x > 0 ? p.x : -p.x))/Mathf.Abs(forward.x));
            view.position = p - forward*back + new Vector3(forward.z*.7f,arena ? 4 : 2.9f,-forward.x*.7f);
            view.LookAt(p + forward*(arena ? run.Distance*.45f : 4) + new Vector3(0,1,0));
            hud.text = Hint();
        }

        string Hint()
        {
            switch(run.StageNow)
            {
                case Stage.Forest:
                    if (run.NearBag) return run.Clue ? "包袱在这儿……人倒叫拖走了？" : "E 检查溪边的破包袱";
                    if (run.AtInn)
                    {
                        string line = run.Clue ? "店家：昨儿两个脚夫，今早只回来一个。" : "店家：冈上有大虫！";
                        string next = run.Cups == 3 ? "三碗不过冈" : "C 再饮 " + run.DrinkStats(run.Cups+1);
                        return $"{line}  已饮 {run.Cups}/3 碗\nE 上冈 {run.DrinkStats(run.Cups)}    {next}";
                    }
                    return "景阳冈  ·  WASD 行走    往红旗下的官道走\n" +
                        (run.Clue ? "沿溪径回到酒旗旁。" : "左边溪畔，似乎落了什么。");
                case Stage.Hill: return run.Z < 21 ? "武松：莫非想留我住店？    沿路上冈" : "E 细看官府榜文";
                case Stage.Notice: return run.Z < 30 ? ("榜文：冈上有虎，行人结伴过冈。\n武松：" + (run.Reflection ?? "阳谷县的印……倒是我错怪他了。")) : "E 在青石旁歇脚";
                case Stage.Lost: return "命丧虎口    E 从青石重试";
                case Stage.Won: return "第一回 · 景阳冈 · 哨棒折\n店家……你那房钱，倒该给的。    E 重走山路";
                default:
                    string cue = run.Warning ? (run.Move == 0 ? "伏肩 · 扑" : run.Move == 1 ? "抬身 · 掀" : "甩尾 · 剪") : "";
                    string weapon = run.Stick > 0 ? "哨棒 "+run.Stick : "棒折！近身出拳";
                    return $"武松 {run.Health}    {weapon}    酒 {run.Cups} 碗    大虫 {run.TigerHealth}    {cue}\n左键攻击    空格闪避    WASD 移动";
            }
        }

        void OnDestroy()
        {
            foreach (var material in palette.Values) Destroy(material);
            if (font != null) Destroy(font);
        }
    }
}
