#if UNITY_5_3_OR_NEWER
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver : MonoBehaviour
    {
        public Transform Hero, Hand, Staff, Tiger, Head, Tail, View;
        private readonly Jingyanggang run = new Jingyanggang();
        private static readonly string Choices = "\n" + Option(false) + "\n" + Option(true);
        private bool inspected, readNotice, reflected, attack, dodge;
        private float elapsed, captionTime;
        private Vector3 aim;
        private string caption;
        private Font font;
        private static readonly string[] Cues = { "伏肩 · 扑", "转胯 · 掀", "甩尾 · 剪" };

        public bool StreetPreview;
        bool running, tracking;
        private void Start()
        {
            font = Font.CreateDynamicFontFromOSFont(new[]
                { "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 20);
            if (TownPreview)
            {
                journey=new Progression.YangguJourney();
                journey.ClearTiger();
                if(StreetPreview)
                {
                    // Temporary save with tiger, appointment, loot and sparring complete.
                    journey=Progression.YangguJourney.Load("1|51");
                    OpenRoad();
                    EnterStreet();
                    Follow();
                    return;
                }
                OpenRoad();
                road=Road.Court;
                EnterTown(0);
                Follow();
                return;
            }
            LoadJourney();
            Say("过了这冈，明儿就能见着哥哥了。");
        }

        private void OnDestroy()
        {
            CleanupIndoorCutscenes();
            if (font != null) DiscardOverlay(font);
        }

        private void Say(string line)
        {
            caption = line;
            captionTime = 2.4f;
        }

        private void Update()
        {
            running=false;
            Vector3 move = Vector3.zero;
            bool use = false, more = false, retry = false;
            bool useHeld = false, skipHeld = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                move.x = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
                move.z = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
                running=k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                use = k.eKey.wasPressedThisFrame;
                more = k.cKey.wasPressedThisFrame;
                retry = k.enterKey.wasPressedThisFrame;
                dodge |= k.spaceKey.wasPressedThisFrame;
                useHeld |= k.eKey.isPressed;
                skipHeld |= k.enterKey.isPressed;
            }
            attack |= Mouse.current?.leftButton.wasPressedThisFrame == true;
            var pad = Gamepad.current;
            if (pad != null)
            {
                running |= pad.leftStickButton.isPressed;
                var stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > .04f) move = new Vector3(stick.x,0,stick.y);
                use |= pad.buttonSouth.wasPressedThisFrame;
                more |= pad.buttonNorth.wasPressedThisFrame;
                retry |= pad.startButton.wasPressedThisFrame;
                attack |= pad.buttonWest.wasPressedThisFrame;
                dodge |= pad.buttonEast.wasPressedThisFrame;
                useHeld |= pad.buttonSouth.isPressed;
                skipHeld |= pad.startButton.isPressed;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            move.x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            move.z = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            running=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            use = Input.GetKeyDown(KeyCode.E);
            more = Input.GetKeyDown(KeyCode.C);
            retry = Input.GetKeyDown(KeyCode.Return);
            dodge |= Input.GetKeyDown(KeyCode.Space);
            attack |= Input.GetMouseButtonDown(0);
            useHeld = Input.GetKey(KeyCode.E);
            skipHeld = Input.GetKey(KeyCode.Return);
#endif
            FilterDebouncedInputs(ref use, ref retry, useHeld, skipHeld);
            if (move.sqrMagnitude > 1) move = move.normalized;
            captionTime -= Time.deltaTime;
            if(reunion.Playing)
            {
                TickReunion(Time.deltaTime,retry);
                if(retry) ArmInputDebounce(true);
                return;
            }
            if(chopsticks.Playing)
            {
                TickChopsticks(Time.deltaTime,retry);
                return;
            }
            if(leaveDoor.Playing)
            {
                TickLeaveDoor(Time.deltaTime,retry);
                return;
            }
            if (road != Road.Off || (journey.TigerClear && retry && run.Stage == ChapterStage.Forest))
            {
                if (road == Road.Off) { firstTiger=false; OpenRoad(); }
                else UpdateRoad(move,use,more,retry);
                if(reunion.Playing || transfer==Transfer.Lift || IndoorCutscenePlaying) return;
                if (road != Road.Duel) attack = dodge = false;
                Follow();
                return;
            }
            if (run.Stage == ChapterStage.Lost && retry && run.Retry()) PlaceActors();
            if (run.Stage == ChapterStage.Forest || run.Stage == ChapterStage.Ascent)
            {
                Explore(move, use, more);
                attack = dodge = false;
            }
            else if (run.Stage == ChapterStage.Fight)
            {
                elapsed += Mathf.Min(.1f, Time.deltaTime);
                while (elapsed >= 1f/60 && run.Stage == ChapterStage.Fight)
                {
                    Combat(move);
                    elapsed -= 1f/60;
                    attack = dodge = false;
                }
            }
            if (run.Stage == ChapterStage.Won)
            {
                firstTiger = journey.ClearTiger(inspected);
                OpenRoad();
                Persist();
            }
            Follow();
        }

        private void Follow()
        {
            if (road == Road.Highway) return; // HighwayView tracks the road camera in LateUpdate.
            var forward = road == Road.Duel || (road==Road.Off && Tiger.gameObject.activeSelf) ? Hero.forward : Vector3.forward;
            var right = new Vector3(forward.z,0,-forward.x);
            if (road==Road.Market && journey.StreetStep==Progression.Street.Morning)
                forward=-Vector3.forward;
            if (road==Road.Market && (journey.StreetStep==Progression.Street.Kitchen || journey.StreetStep==Progression.Street.Dinner))
            {
                tracking=false;
                View.position=new Vector3(130,6.7f,-2.2f);
                View.LookAt(new Vector3(130,.7f,4));
                return;
            }
            bool fight=road==Road.Duel || (road==Road.Off && Tiger.gameObject.activeSelf);
            if(fight)
            {
                tracking=false;
                View.position=Hero.position-forward*4+right*.65f+Vector3.up*2.7f;
                View.forward=forward-Vector3.up*.29f;
                return;
            }
            right=new Vector3(forward.z,0,-forward.x);
            bool atDoor=road==Road.Market && journey.StreetStep==Progression.Street.Door;
            float distance=carrying ? 3.95f : 3.58f;
            var target=Hero.position-forward*distance+right*(atDoor ? 1.25f : .68f)+Vector3.up*1.82f;
            if(Hero.position.x>90 && Hero.position.z>39) target.x=Mathf.Clamp(target.x,98.65f,101.35f);
            var look=forward-Vector3.up*.168f-right*(atDoor ? .78f : .025f);
            float mix=tracking && (View.position-target).sqrMagnitude<9 ? 1-Mathf.Exp(-14*Time.deltaTime) : 1;
            View.position=Vector3.Lerp(View.position,target,mix);
            View.rotation=Quaternion.Slerp(View.rotation,Quaternion.LookRotation(look),mix);
            tracking=true;
        }

        private bool ByBag => Vector3.Distance(Hero.position,new Vector3(-4,0,12)) < 1.6f;
        private bool ByInn => Hero.position.z >= 18 && Hero.position.z <= 23 && Hero.position.x < .5f;

        private void Explore(Vector3 move, bool use, bool more)
        {
            var p = Hero.position + move * (4 * Mathf.Min(Time.deltaTime,.1f));
            p.z = Mathf.Clamp(p.z,0,run.Stage == ChapterStage.Forest ? 23 : 40);
            p.x = Mathf.Clamp(p.x,-5,5);
            if (p.z > 13 && p.z <= 24) p.x = Mathf.Max(Mathf.Min(-2,-5 + (p.z-13)*.75f),p.x);
            if (p.z > 24) p.x = Mathf.Clamp(p.x,Mathf.Min(-1,p.z-26),Mathf.Max(1.6f,29-p.z));
            if (p.z > 7 && p.z < 13 && Mathf.Abs(p.x)<2.2f)
            {
                if (Hero.position.z <= 7 || Hero.position.z >= 13) p.z = Hero.position.z;
                else p.x = Hero.position.x;
            }
            Hero.position = p;
            if (move.sqrMagnitude > 0) Hero.forward = move;
            if (run.Stage == ChapterStage.Forest)
            {
                if (ByBag && use && !inspected)
                {
                    inspected = true;
                    Say("包袱在这儿……人倒叫拖走了？");
                }
                if (ByInn && (use || more) && run.Choose(more))
                    Say("醉意 " + run.Wine + "   店家：客官！回来也不收你房钱！");
                return;
            }
            if (!readNotice && p.z >= 30)
            {
                readNotice = true;
                Say("阳谷县示：猛虎伤人，须结伴过冈。倒是我错怪他了。");
            }
            if (readNotice && !reflected && (p.z < 27 || p.z > 34))
            {
                reflected = true;
                Say(p.z < 27 ? "这会儿回去，倒叫那厮笑话。" : "走都走到这儿了。");
            }
            if (p.z >= 39 && run.StartFight()) PlaceActors();
        }

        private void PlaceActors()
        {
            Hero.position = new Vector3(0,0,44);
            Hero.forward = Vector3.forward;
            Tiger.position = new Vector3(0,0,50);
            Tiger.forward = -Vector3.forward;
            Tiger.gameObject.SetActive(true);
            Staff.gameObject.SetActive(true);
            Staff.localRotation = Quaternion.identity;
            Hand.localPosition = new Vector3(.42f,1,.3f);
            Head.localPosition = new Vector3(0,1,1);
            Tail.localRotation = Quaternion.identity;
            elapsed = captionTime = 0;
            attack = dodge = false;
        }

        private void Combat(Vector3 move)
        {
            Vector3 center = new Vector3(0,0,48);
            Vector3 forward = (Tiger.position-Hero.position).normalized;
            Vector3 right = new Vector3(forward.z,0,-forward.x);
            var offset = Hero.position-center + (forward*move.z + right*move.x) * (run.Dodging ? .14f : .062f);
            if (offset.magnitude > 7) offset = offset.normalized*7;
            if (Vector3.Distance(center+offset,Tiger.position) >= 1.25f) Hero.position = center+offset;
            Hero.forward = (Tiger.position-Hero.position).normalized;

            // Commit the final approach to the position seen twelve frames before impact.
            int left = run.StrikeFrame-run.Frame;
            if (left >= 12) aim = Hero.position;
            Vector3 line = aim-Tiger.position;
            if (left > 0)
            {
                float speed = run.Move == 0 ? (left <= 12 ? .38f : .03f) : .085f;
                Tiger.position += line.normalized * Mathf.Min(speed,Mathf.Max(0,line.magnitude-1.3f));
                if (line.sqrMagnitude > .001f) Tiger.forward = line.normalized;
            }
            float cue = run.InWindup ? run.Frame/(float)run.StrikeFrame : 0;
            Head.localPosition = new Vector3(0,1-(run.Move == 0 ? cue*.5f : 0),1);
            if (run.Move == 1 && left > 0 && line.sqrMagnitude > .001f)
                Tiger.rotation *= Quaternion.Euler(0,80*cue,0);
            Tail.localRotation = Quaternion.Euler(0,run.Move == 2 ? cue*95 : 0,0);

            int before = run.Durability;
            run.Step(Vector3.Distance(Hero.position,Tiger.position),attack,dodge);
            if (before == 0 && attack && run.Recovery >= Jingyanggang.BaseRecovery) captionTime = 0;
            if (before > 0 && run.Durability == 0)
            {
                Staff.gameObject.SetActive(false);
                Say("哨棒折！左键 / X 继续出拳");
            }
            float reach = Mathf.Max(0,run.Recovery-18)*.075f;
            Hand.localPosition = new Vector3(.42f,1,.3f+reach);
            Staff.localRotation = Quaternion.Euler(90*reach,0,0);
        }

        private static string Tier(float value) => value >= Player.DrunkSystem.HiccupRecoveryDrunk ? "大醉 " : "微醺 ";

        private static string Option(bool more)
        {
            var wine = Jingyanggang.Preview(more);
            return (more ? "C / Y 续饮 · " : "E / A 停杯 · ") + Tier(wine.CurrentDrunk) + wine.CurrentDrunk +
                "   伤害 ×" + wine.Modifiers.DamageMultiplier +
                "   攻击间隔 " + (Jingyanggang.BaseRecovery+wine.Modifiers.HeavyRecoveryExtraFrames) + " 帧";
        }

        private string Prompt()
        {
            switch (run.Stage)
            {
                case ChapterStage.Won: return "第一回 · 景阳冈 · 哨棒折\n店家……你那房钱，倒该给的。";
                case ChapterStage.Lost: return "倒在冈上   Enter / Start 从青石重试";
                case ChapterStage.Fight:
                    return $"气血 {run.Hp:0}    醉意 {run.Wine}    猛虎 {run.TigerHp:0}    " +
                        (run.Durability > 0 ? "哨棒 " + run.Durability : "拳脚") +
                        "\n" + (run.InWindup ? Cues[run.Move] + (run.StrikeFrame-run.Frame <= 12 ? " · 闪！" : "") : "近身反击") +
                        "    左键 / X 攻击    空格 / B 闪避" + (run.Dodging ? " · 闪" : "");
                case ChapterStage.Ascent: return Tier(run.Wine) + run.Wine + "   沿古道过榜文，前往青石";
                default:
                    if (ByInn) return (inspected ? "两个脚夫，只回来一个。" : "三碗不过冈！") +
                        Choices;
                    if (Hero.position.z >= 18) return "靠近左侧红旗下的酒案";
                    if (ByBag && !inspected) return "E / A 查看破包袱";
                    return "WASD / 左摇杆   绕过山岩，往红旗下的酒案走";
            }
        }

        private void OnGUI()
        {
            if(reunion.Playing || transfer==Transfer.Lift || IndoorCutscenePlaying) return;
            string prompt=road==Road.Off ? Prompt() : RoadPrompt();
            if(road==Road.Off && journey.TigerClear && run.Stage==ChapterStage.Forest)
                prompt+="    Enter / Start 继续阳谷县";
            int size=Mathf.Clamp(Screen.height/39,14,26);
            var style=new GUIStyle(GUI.skin.label) { font=font,fontSize=size,
                alignment=TextAnchor.MiddleCenter,wordWrap=true,richText=false };
            var ivory=new Color(1,.95f,.82f);
            var gold=new Color(1,.81f,.48f);
            float width=Screen.width*.92f;
            float bottom=Screen.height*.94f;
            var lines=prompt.Split('\n');
            for(int i=lines.Length-1;i>=0;i--)
            {
                var line=lines[i];
                bool action=line.Contains("E / A") || line.Contains("Enter / Start") || line.Contains("C / Y");
                float height=style.CalcHeight(new GUIContent(line),width)+3;
                bottom-=height;
                Ink(new Rect((Screen.width-width)*.5f,bottom,width,height),line,style,action ? gold : ivory);
            }
            style.fontSize=Mathf.Max(12,size-3);
            if(TownPreview || unsaved)
            {
                style.alignment=TextAnchor.MiddleRight;
                Ink(new Rect(0,12,Screen.width-20,32),unsaved ? "存档失败" : "试玩 · 不存档",style,gold);
            }
            if(road==Road.Off && captionTime>0 && run.Stage!=ChapterStage.Lost && run.Stage!=ChapterStage.Won)
            {
                style.alignment=TextAnchor.MiddleCenter;
                Ink(new Rect(16,16,Screen.width-32,64),caption,style,ivory);
            }
        }

        static void Ink(Rect rect,string words,GUIStyle style,Color tint)
        {
            style.normal.textColor=new Color(.07f,.04f,.02f,.92f);
            for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                    if(x!=0 || y!=0) GUI.Label(new Rect(rect.x+x,rect.y+y,rect.width,rect.height),words,style);
            style.normal.textColor=tint;
            GUI.Label(rect,words,style);
        }
    }
}
#endif
