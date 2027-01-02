#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        public Transform Table, HomeBrother, SisterInLaw, NewChopsticks, WindowPaper;

        readonly Chopsticks chopsticks = new Chopsticks();
        readonly LeaveDoor leaveDoor = new LeaveDoor();
        ChopsticksLook chopsticksLook;
        LeaveDoorLook leaveDoorLook;
        Canvas indoorTitles;
        Text indoorDialogue;
        bool awaitInputRelease;
        bool lastUseHeld, lastSkipHeld;

        public bool ChopsticksPlaying => chopsticks.Playing;
        public bool LeaveDoorPlaying => leaveDoor.Playing;
        public bool IndoorCutscenePlaying => chopsticks.Playing || leaveDoor.Playing;
        public bool AwaitingInputRelease => awaitInputRelease;
        public float ActiveCutsceneTime => chopsticks.Playing ? chopsticks.Time : leaveDoor.Playing ? leaveDoor.Time : 0f;
        public string ActiveCutsceneSubtitle => chopsticks.Playing ? chopsticks.Subtitle : leaveDoor.Playing ? leaveDoor.Subtitle : "";
        public bool HoldingBowls => holding;
        public Street CurrentStreetStep => journey != null ? journey.StreetStep : Street.Entry;
        public bool HasDeliveredCake => journey != null && journey.Delivered;
        public string CurrentStreetPrompt => StreetPrompt();
        internal bool HasEquippedStaff => journey != null && journey.Staff;
        internal bool HasEquippedBlade => journey != null && journey.Blade;
        internal bool HasEquippedBracers => journey != null && journey.Braced;
        internal Transform ActiveBladeModel => blade ? blade : DaoModel;
        internal Transform ActiveCuffModel => cuff ? cuff : BracerModel;
        public LeaveDoorLook ActiveLeaveDoorLook => leaveDoorLook;

        static void DiscardOverlay(Object target)
        {
            if (!target) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        Transform FindNamedChild(string targetName)
        {
            foreach (var tr in GetComponentsInChildren<Transform>(true))
                if (tr.name == targetName) return tr;
            return null;
        }

        internal Transform ResolveTable()
        {
            if (!Table) Table = FindNamedChild("方桌");
            return Table;
        }

        internal Transform ResolveHomeBrother()
        {
            if (!HomeBrother) HomeBrother = FindNamedChild("武大郎");
            return HomeBrother ? HomeBrother : Brother;
        }

        internal Transform ResolveSisterInLaw()
        {
            if (!SisterInLaw) SisterInLaw = FindNamedChild("潘金莲");
            return SisterInLaw;
        }

        void EnsureOverlayFont()
        {
            if (!font)
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 20);
        }

        void OpenIndoorOverlay(Camera lens, string label)
        {
            CloseIndoorOverlay();
            if (!lens) return;
            EnsureOverlayFont();
            indoorTitles = CreateOverlay(lens, label);
            indoorDialogue = Title(indoorTitles, 0f, .13f, 31, TextAnchor.MiddleCenter);
            var skip = Title(indoorTitles, .75f, .92f, 18, TextAnchor.MiddleRight);
            skip.text = "Enter / Start   跳过";
            skip.color = new Color(1f, .89f, .66f);
        }

        void CleanupIndoorCutscenes()
        {
            if (chopsticks.Playing)
            {
                chopsticks.Abort();
                chopsticksLook?.End();
            }
            if (leaveDoor.Playing)
            {
                leaveDoor.Abort();
                leaveDoorLook?.End();
            }
            CloseIndoorOverlay();
        }

        void CloseIndoorOverlay()
        {
            if (!indoorTitles) return;
            indoorTitles.gameObject.SetActive(false);
            DiscardOverlay(indoorTitles.gameObject);
            indoorTitles = null;
            indoorDialogue = null;
        }

        void FilterDebouncedInputs(ref bool use, ref bool retry, bool useHeld, bool skipHeld)
        {
            lastUseHeld = useHeld;
            lastSkipHeld = skipHeld;
            if (!awaitInputRelease) return;
            use = false;
            retry = false;
            if (!useHeld && !skipHeld)
                awaitInputRelease = false;
        }

        void ArmInputDebounce(bool skipped)
        {
            if (skipped || lastUseHeld || lastSkipHeld)
                awaitInputRelease = true;
        }

        void BeginChopsticks()
        {
            if (!View)
            {
                NextStreet();
                return;
            }
            var lens = View.GetComponent<Camera>();
            if (!lens)
            {
                NextStreet();
                return;
            }
            if (!chopsticks.Begin(journey)) return;
            holding = false;
            if (chopsticksLook == null) chopsticksLook = new ChopsticksLook(this);
            chopsticksLook.Begin(lens, chopsticks.Delivered);
            OpenIndoorOverlay(lens, "添双筷子");
            DrawChopsticks();
            // Prevent held skip/interact keys at trigger instant from immediately skipping frame 0.
            if (lastSkipHeld) awaitInputRelease = true;
        }

        void TickChopsticks(float dt, bool skip)
        {
            attack = dodge = false;
            if (!chopsticks.Step(journey, dt, skip))
            {
                DrawChopsticks();
                return;
            }
            chopsticksLook?.End();
            CloseIndoorOverlay();
            holding = false;
            tracking = false;
            EnterStreet();
            Persist();
            Follow();
            ArmInputDebounce(skip);
        }

        void DrawChopsticks()
        {
            chopsticksLook?.Frame(chopsticks.Time);
            if (indoorDialogue) indoorDialogue.text = chopsticks.Subtitle;
        }

        void BeginLeaveDoor()
        {
            if (!View)
            {
                NextStreet();
                return;
            }
            var lens = View.GetComponent<Camera>();
            if (!lens)
            {
                NextStreet();
                return;
            }
            if (!leaveDoor.Begin(journey)) return;
            if (leaveDoorLook == null) leaveDoorLook = new LeaveDoorLook(this);
            leaveDoorLook.Begin(lens);
            OpenIndoorOverlay(lens, "留门");
            DrawLeaveDoor();
            if (lastSkipHeld) awaitInputRelease = true;
        }

        void TickLeaveDoor(float dt, bool skip)
        {
            attack = dodge = false;
            if (!leaveDoor.Step(journey, dt, skip))
            {
                DrawLeaveDoor();
                return;
            }
            leaveDoorLook?.End();
            CloseIndoorOverlay();
            tracking = false;
            EnterStreet();
            Persist();
            Follow();
            ArmInputDebounce(skip);
        }

        void DrawLeaveDoor()
        {
            leaveDoorLook?.Frame(leaveDoor.Time);
            if (indoorDialogue) indoorDialogue.text = leaveDoor.Subtitle;
        }

        // Deterministic driver entry points for EditMode integration tests & preview verification.
        public void BindJourneyForTest(YangguJourney state, bool preview = true)
        {
            TownPreview = preview;
            journey = state;
            awaitInputRelease = false;
            lastUseHeld = lastSkipHeld = false;
            if (chopsticks.Playing)
            {
                chopsticks.Abort();
                chopsticksLook?.End();
                CloseIndoorOverlay();
            }
            if (leaveDoor.Playing)
            {
                leaveDoor.Abort();
                leaveDoorLook?.End();
                CloseIndoorOverlay();
            }
            if (!bundle) OpenRoad();
            else
            {
                road = !journey.Officer ? Road.Hunter : journey.Looted ? Road.Kit : Road.Drop;
                if (road == Road.Hunter) Hero.position = new Vector3(0, 0, 44);
                else EnterTown(road == Road.Drop ? 12 : 20);
                RefreshKit();
                if (journey.RoadClear && journey.StreetStep != Street.Entry && journey.StreetStep != Street.Warrant)
                    EnterStreet();
            }
            if (journey.RoadClear && journey.StreetStep != Street.Warrant &&
                (StreetPreview || journey.StreetStep != Street.Entry))
                EnterStreet();
            Follow();
        }

        public void SimulateFrame(Vector3 move, bool usePressed, bool skipPressed, float dt, bool? useHeld = null, bool? skipHeld = null)
        {
            bool uHeld = useHeld ?? usePressed;
            bool sHeld = skipHeld ?? skipPressed;
            bool use = usePressed;
            bool retry = skipPressed;
            FilterDebouncedInputs(ref use, ref retry, uHeld, sHeld);

            if (reunion.Playing)
            {
                TickReunion(dt, retry);
                if (retry) ArmInputDebounce(true);
                return;
            }
            if (chopsticks.Playing)
            {
                TickChopsticks(dt, retry);
                return;
            }
            if (leaveDoor.Playing)
            {
                TickLeaveDoor(dt, retry);
                return;
            }
            if (road == Road.Market)
            {
                if (transfer != Transfer.None) TransferFrame(dt, retry);
                else StreetFrameWithDelta(move, use, dt);
                if (reunion.Playing || transfer == Transfer.Lift || IndoorCutscenePlaying) return;
            }
            Follow();
        }
    }
}
#endif
