using System;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.ZishiCase
{
    public struct CaseInput
    {
        public Vector2 Move;
        public bool Run;
        public bool Use;
        public bool Alternate;
        public bool Journal;
        public int Page;
        public bool Resume;
        public bool StartDelivered;
        public bool StartUndelivered;
    }

    public sealed class CasePreview : MonoBehaviour
    {
        public const string StreetAsset = "Assets/_Project/Models/Yanggu/Street.fbx";
        public const string BowlAsset = "Assets/_Project/Models/Yanggu/Bowl0.fbx";

        CaseData definition;
        CaseSave save;
        CaseWorld world;
        CaseHud hud;
        CaseSession resume;
        Vector2 resumeAt;
        Vector2 position;
        bool journal;
        int page;
        string notice;

        public CaseSession Session { get; private set; }
        public Vector2 Position => position;
        public Camera PreviewCamera => world?.Camera;
        public bool CanResume => resume != null;
        public string ShownSubtitle => hud?.RenderedSubtitle;
        public string ShownJournal => journal ? hud?.RenderedJournal : string.Empty;
        public bool HasChineseFont => hud != null && hud.HasChineseFont;
        public int ReusedStreetParts => world?.ReusedStreetParts ?? 0;
        public CaseInteraction LastInteraction { get; private set; }

        public void Initialize(string previewFile, GameObject streetModel = null, GameObject bowlModel = null)
        {
            if (world != null) throw new InvalidOperationException("预览已初始化");
            definition = CaseData.Load();
            save = new CaseSave(previewFile);
            save.TryRestore(definition, out resume, out resumeAt, out notice);
            world = new CaseWorld(transform, streetModel, bowlModel);
            hud = new CaseHud(transform, world.Camera);
            world.SetTravel(CaseTravel.TokyoDesk);
            world.Track(CaseMap.Spawn(CaseTravel.TokyoDesk), Vector2.zero, 0f, true);
            hud.Open(CanResume, notice);
        }

        void Update() => Process(ReadInput(), Time.unscaledDeltaTime);

        public void Process(CaseInput input, float seconds)
        {
            if (world == null) return;
            if (Session == null)
            {
                if (input.Resume && CanResume) Begin(resume, resumeAt, false);
                else if (input.StartDelivered || input.StartUndelivered)
                    Begin(new CaseSession(definition, input.StartDelivered), CaseMap.Spawn(CaseTravel.TokyoDesk), true);
                return;
            }

            Session.AdvanceSubtitles(seconds);
            var before = position;
            Move(input.Move, input.Run, Mathf.Min(seconds, .05f));
            var needsSave = Session.ChangeZone(CaseMap.ZoneAt(Session.Travel, position));
            var stage = Session.Travel;
            LastInteraction = default;
            if (input.Use || input.Alternate)
            {
                LastInteraction = Session.Interact(input.Use ? 0 : 1);
                needsSave |= LastInteraction.NeedsSave;
            }
            var returned = stage != CaseTravel.Yanggu && Session.Travel == CaseTravel.Yanggu;
            if (returned) position = CaseMap.Spawn(Session.Travel);
            if (stage != Session.Travel) world.SetTravel(Session.Travel);
            if (needsSave) Store();

            if (input.Journal) journal = !journal;
            if (journal) page = Mathf.Clamp(page + input.Page, 0, Mathf.Max(0, Session.EvidenceCount - 1));
            world.UpdateCharacters(Session);
            world.Track(position, returned || seconds <= 0f ? Vector2.zero : (position - before) / seconds, seconds, returned);
            hud.Draw(Session, position, ReusedStreetParts, journal, page, notice);
        }

        void Begin(CaseSession session, Vector2 at, bool write)
        {
            Session = session;
            notice = string.Empty;
            position = CaseMap.CanWalk(Session.Travel, at, Session.HasFlag(CaseSession.Knocked)) ? at : CaseMap.Spawn(Session.Travel);
            world.SetTravel(Session.Travel);
            world.UpdateCharacters(Session);
            world.Track(position, Vector2.zero, 0f, true);
            var checkpoint = Session.ChangeZone(CaseMap.ZoneAt(Session.Travel, position));
            if (write || checkpoint) Store();
            hud.Draw(Session, position, ReusedStreetParts, journal, page, notice);
        }

        void Move(Vector2 input, bool run, float seconds)
        {
            var step = Vector2.ClampMagnitude(input, 1f) * (run ? 5.9f : 3.75f) * seconds;
            var open = Session.HasFlag(CaseSession.Knocked);
            var horizontally = position + new Vector2(step.x, 0);
            if (CaseMap.CanWalk(Session.Travel, horizontally, open)) position = horizontally;
            var vertically = position + new Vector2(0, step.y);
            if (CaseMap.CanWalk(Session.Travel, vertically, open)) position = vertically;
        }

        void Store()
        {
            try
            {
                save.Write(Session, position);
                notice = string.Empty;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                notice = "预览档未写入";
                Debug.LogWarning($"[ZishiCase] {notice}。{error.Message}");
            }
        }

        static CaseInput ReadInput()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                return new CaseInput
                {
                    Move = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                        (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)),
                    Run = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed,
                    Use = keyboard.eKey.wasPressedThisFrame,
                    Alternate = keyboard.rKey.wasPressedThisFrame,
                    Journal = keyboard.jKey.wasPressedThisFrame,
                    Page = (keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (keyboard.leftArrowKey.wasPressedThisFrame ? 1 : 0),
                    Resume = keyboard.enterKey.wasPressedThisFrame,
                    StartDelivered = keyboard.digit1Key.wasPressedThisFrame,
                    StartUndelivered = keyboard.digit2Key.wasPressedThisFrame
                };
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new CaseInput
            {
                Move = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                    (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0)),
                Run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Use = Input.GetKeyDown(KeyCode.E),
                Alternate = Input.GetKeyDown(KeyCode.R),
                Journal = Input.GetKeyDown(KeyCode.J),
                Page = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0),
                Resume = Input.GetKeyDown(KeyCode.Return),
                StartDelivered = Input.GetKeyDown(KeyCode.Alpha1),
                StartUndelivered = Input.GetKeyDown(KeyCode.Alpha2)
            };
#else
            return default;
#endif
        }

        void OnDestroy()
        {
            world?.Dispose();
            hud?.Dispose();
        }
    }
}
