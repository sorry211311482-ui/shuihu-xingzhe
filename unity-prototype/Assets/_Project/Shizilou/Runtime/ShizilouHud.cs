using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Xingzhe.Shizilou
{
    /// <summary>
    /// Native uGUI HUD for Chapter 2 Shizilou: Wu Song vitals/gourd/drunk/weapon,
    /// Ximen Qing HP/posture, Red-to-Gold Parry cue, Crimson Danger cue, Red-Dot Finisher reticle,
    /// four-tier single-line dynamic subtitle (silenced during danger/finisher), and cutscene overlay.
    /// </summary>
    public sealed class ShizilouHud
    {
        private static readonly Color Ivory = new Color32(242, 233, 212, 255);
        private static readonly Color Gold = new Color32(248, 206, 104, 255);
        private static readonly Color DimText = new Color32(186, 176, 156, 255);
        private static readonly Color PanelBg = new Color32(22, 20, 18, 224);
        private static readonly Color BarTrack = new Color32(46, 42, 38, 235);
        private static readonly Color HeroHpGreen = new Color32(94, 178, 104, 255);
        private static readonly Color StaminaAmber = new Color32(224, 178, 86, 255);
        private static readonly Color BossHpCrimson = new Color32(198, 56, 48, 255);
        private static readonly Color PostureGold = new Color32(238, 188, 76, 255);
        private static readonly Color DangerRed = new Color32(236, 44, 38, 255);
        private static readonly Color OutlineBlack = new Color32(14, 10, 8, 245);

        private readonly Canvas _canvas;
        private readonly Camera _camera;
        private readonly Font _font;
        private readonly bool _ownsDynamicFont;

        // Gameplay HUD groups
        private readonly RectTransform _gameplayRoot;
        private readonly Text _modeAndLocationText;
        private readonly Text _objectiveText;
        private readonly RectTransform _bossPanel;
        private readonly Text _bossHeaderText;
        private readonly RectTransform _bossHpFill;
        private readonly RectTransform _bossPostureFill;
        private readonly RectTransform _heroPanel;
        private readonly RectTransform _heroHpFill;
        private readonly RectTransform _heroStaminaFill;
        private readonly Text _heroStatsText;
        private readonly Text _feedbackBannerText;

        // Center Combat Callouts
        private readonly RectTransform _parryCalloutPane;
        private readonly Image _parryCalloutBg;
        private readonly Text _parryCalloutText;
        private readonly RectTransform _dangerCalloutPane;
        private readonly Text _dangerCalloutText;
        private readonly RectTransform _finisherCalloutPane;
        private readonly Text _finisherCalloutText;

        // Field Subtitle & Interact Prompt
        private readonly Text _interactPromptText;
        private readonly Text _fieldSubtitleText;
        private readonly Text _controlsHintText;

        // Cutscene & Chapter Title Card Overlay
        private readonly RectTransform _cutsceneRoot;
        private readonly Text _cutsceneSubtitleText;
        private readonly Text _cutsceneSkipHintText;
        private readonly RectTransform _titleCardOverlay;
        private readonly Text _titleCardMainText;
        private readonly Text _titleCardSubText;

        // Defeat Overlay
        private readonly RectTransform _defeatOverlay;
        private readonly Text _defeatText;

        public string RenderedObjectiveText => _objectiveText != null ? _objectiveText.text : string.Empty;
        public string RenderedFieldSubtitleText =>
            (_fieldSubtitleText != null && _fieldSubtitleText.gameObject.activeInHierarchy) ? _fieldSubtitleText.text : string.Empty;
        public string RenderedCutsceneSubtitleText =>
            (_cutsceneSubtitleText != null && _cutsceneRoot.gameObject.activeSelf) ? _cutsceneSubtitleText.text : string.Empty;
        public string RenderedHeroStatsText => _heroStatsText != null ? _heroStatsText.text : string.Empty;
        public string RenderedBossHeaderText => _bossHeaderText != null ? _bossHeaderText.text : string.Empty;
        public bool IsParryCalloutVisible => _parryCalloutPane != null && _parryCalloutPane.gameObject.activeInHierarchy;
        public string RenderedParryCalloutText => IsParryCalloutVisible ? _parryCalloutText.text : string.Empty;
        public bool IsDangerCalloutVisible => _dangerCalloutPane != null && _dangerCalloutPane.gameObject.activeInHierarchy;
        public string RenderedDangerCalloutText => IsDangerCalloutVisible ? _dangerCalloutText.text : string.Empty;
        public bool IsFinisherCalloutVisible => _finisherCalloutPane != null && _finisherCalloutPane.gameObject.activeInHierarchy;
        public string RenderedFinisherCalloutText => IsFinisherCalloutVisible ? _finisherCalloutText.text : string.Empty;
        public bool IsTitleCardVisible => _titleCardOverlay != null && _titleCardOverlay.gameObject.activeInHierarchy;
        public string RenderedTitleCardText => IsTitleCardVisible ? _titleCardMainText.text : string.Empty;
        public bool IsDefeatBannerVisible => _defeatOverlay != null && _defeatOverlay.gameObject.activeInHierarchy;
        public bool IsCombatHudVisible => _gameplayRoot != null && _gameplayRoot.gameObject.activeSelf;

        public float HeroHpFillRatio { get; private set; } = 1f;
        public float HeroStaminaFillRatio { get; private set; } = 1f;
        public float BossHpFillRatio { get; private set; } = 1f;
        public float BossPostureFillRatio { get; private set; } = 1f;

        public ShizilouHud(
            Transform parent,
            Camera camera,
            Action onJumpCheckpointA = null,
            Action onJumpCheckpointB = null)
        {
            _camera = camera;
            _font = SelectFont(out _ownsDynamicFont);

            var canvasGo = new GameObject("狮子楼_战斗与剧情HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            if (camera != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = camera;
                _canvas.planeDistance = 0.35f;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var rootRect = (RectTransform)canvasGo.transform;
            _gameplayRoot = CreateFullStretch(rootRect, "战斗常驻层");

            // Top-Left Objective Card
            RectTransform objCard = CreatePane(_gameplayRoot, "章节目标栏", new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(450f, 82f), new Vector2(0f, 1f), PanelBg);
            CreatePane(objCard, "左侧金线", new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 82f), new Vector2(0f, 1f), Gold);
            _modeAndLocationText = CreateLabel(objCard, "模式与区域", new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(424f, 22f), 14, DimText, TextAnchor.MiddleLeft, new Vector2(0f, 1f));
            _objectiveText = CreateLabel(objCard, "当前目标", new Vector2(0f, 1f), new Vector2(14f, -34f), new Vector2(424f, 38f), 18, Gold, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

            // Top-Right Checkpoint Tuning Quick-Jump Buttons
            RectTransform tuneCard = CreatePane(_gameplayRoot, "战斗调优跳点栏", new Vector2(1f, 1f), new Vector2(-20f, -18f), new Vector2(290f, 64f), new Vector2(1f, 1f), PanelBg);
            CreateTuningButton(tuneCard, "跳检查点A按钮", new Vector2(8f, -8f), new Vector2(134f, 48f), "[F5] 跳二楼 P1", onJumpCheckpointA);
            CreateTuningButton(tuneCard, "跳检查点B按钮", new Vector2(148f, -8f), new Vector2(134f, 48f), "[F6] 跳长街 P2", onJumpCheckpointB);

            // Top-Center Ximen Qing Boss HP & Posture Bar
            _bossPanel = CreatePane(_gameplayRoot, "西门庆首领血架栏", new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(460f, 84f), new Vector2(0.5f, 1f), PanelBg);
            _bossHeaderText = CreateLabel(_bossPanel, "首领名号", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(430f, 24f), 18, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), outline: true);
            RectTransform bossHpTrack = CreatePane(_bossPanel, "首领气血槽底", new Vector2(0f, 1f), new Vector2(20f, -38f), new Vector2(420f, 16f), new Vector2(0f, 1f), BarTrack);
            _bossHpFill = CreatePane(bossHpTrack, "首领气血条", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(420f, 16f), new Vector2(0f, 0.5f), BossHpCrimson);
            RectTransform bossPostureTrack = CreatePane(_bossPanel, "首领架势槽底", new Vector2(0f, 1f), new Vector2(20f, -60f), new Vector2(420f, 11f), new Vector2(0f, 1f), BarTrack);
            _bossPostureFill = CreatePane(bossPostureTrack, "首领架势条", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(420f, 11f), new Vector2(0f, 0.5f), PostureGold);

            // Bottom-Left Wu Song Vitals, Wine Gourd, Drunk Tier & Active Stance
            _heroPanel = CreatePane(_gameplayRoot, "武松状态栏", new Vector2(0f, 0f), new Vector2(20f, 52f), new Vector2(390f, 108f), new Vector2(0f, 0f), PanelBg);
            RectTransform heroHpTrack = CreatePane(_heroPanel, "武松气血槽底", new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(358f, 16f), new Vector2(0f, 1f), BarTrack);
            _heroHpFill = CreatePane(heroHpTrack, "武松气血条", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(358f, 16f), new Vector2(0f, 0.5f), HeroHpGreen);
            RectTransform heroStamTrack = CreatePane(_heroPanel, "武松体力槽底", new Vector2(0f, 1f), new Vector2(16f, -36f), new Vector2(358f, 10f), new Vector2(0f, 1f), BarTrack);
            _heroStaminaFill = CreatePane(heroStamTrack, "武松体力条", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(358f, 10f), new Vector2(0f, 0.5f), StaminaAmber);
            _heroStatsText = CreateLabel(_heroPanel, "葫芦醉意与兵刃", new Vector2(0f, 1f), new Vector2(16f, -52f), new Vector2(358f, 48f), 15, Ivory, TextAnchor.UpperLeft, new Vector2(0f, 1f));

            // Center Combat Feedback & Parry / Danger / Finisher Callouts
            _feedbackBannerText = CreateLabel(_gameplayRoot, "招式命中反馈", new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(520f, 34f), 20, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);

            _parryCalloutPane = CreatePane(_gameplayRoot, "红转金弹反提示框", new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(310f, 44f), new Vector2(0.5f, 0.5f), DangerRed);
            _parryCalloutBg = _parryCalloutPane.GetComponent<Image>();
            _parryCalloutText = CreateLabel(_parryCalloutPane, "弹反文字", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(296f, 40f), 22, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _parryCalloutPane.gameObject.SetActive(false);

            _dangerCalloutPane = CreatePane(_gameplayRoot, "红光危招警示框", new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(260f, 54f), new Vector2(0.5f, 0.5f), new Color32(148, 18, 16, 235));
            _dangerCalloutText = CreateLabel(_dangerCalloutPane, "危字警示", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(246f, 48f), 28, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _dangerCalloutPane.gameObject.SetActive(false);

            _finisherCalloutPane = CreatePane(_gameplayRoot, "终局红点处决提示", new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(340f, 52f), new Vector2(0.5f, 0.5f), new Color32(176, 22, 20, 242));
            _finisherCalloutText = CreateLabel(_finisherCalloutPane, "红点处决文字", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(324f, 46f), 22, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _finisherCalloutPane.gameObject.SetActive(false);

            // Lower-Center Single-Line Field Subtitle (above controls) & Interaction Prompt
            _fieldSubtitleText = CreateLabel(_gameplayRoot, "场上单行动态字幕", new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(780f, 38f), 24, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _interactPromptText = CreateLabel(_gameplayRoot, "交互提示", new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(560f, 32f), 18, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);

            RectTransform controlStrip = CreatePane(_gameplayRoot, "底部键位说明条", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(830f, 28f), new Vector2(0.5f, 0f), PanelBg);
            _controlsHintText = CreateLabel(controlStrip, "键位提示", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(812f, 24f), 13, DimText, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            _controlsHintText.text = "WASD 移动 | 左键 挥砍/铁肘 | 右键/F 格挡弹反 | 空格 闪避 | C/Tab 切刀拳 | 1 饮酒 | E 交互/抄家伙 | R/中键 破防处决";

            // Defeat Retry Overlay
            _defeatOverlay = CreatePane(_gameplayRoot, "战败重试横幅", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 118f), new Vector2(0.5f, 0.5f), new Color32(16, 12, 12, 240));
            _defeatText = CreateLabel(_defeatOverlay, "战败文字", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 96f), 22, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _defeatOverlay.gameObject.SetActive(false);

            // Real-Time Cutscene Letterbox & Subtitle Overlay
            _cutsceneRoot = CreateFullStretch(rootRect, "实时过场字幕层");
            CreatePane(_cutsceneRoot, "上遮幅", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1280f, 64f), new Vector2(0.5f, 1f), new Color32(8, 8, 10, 225));
            CreatePane(_cutsceneRoot, "下遮幅", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1280f, 88f), new Vector2(0.5f, 0f), new Color32(8, 8, 10, 225));
            _cutsceneSkipHintText = CreateLabel(_cutsceneRoot, "跳过提示", new Vector2(1f, 1f), new Vector2(-28f, -18f), new Vector2(280f, 28f), 17, Gold, TextAnchor.MiddleRight, new Vector2(1f, 1f), outline: true);
            _cutsceneSkipHintText.text = "Enter / Start   跳过";
            _cutsceneSubtitleText = CreateLabel(_cutsceneRoot, "SRT过场字幕", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(960f, 46f), 26, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _cutsceneRoot.gameObject.SetActive(false);

            // Chapter 2 Closing Title Card (32-35s of Cutscene 3 and post-clear state)
            _titleCardOverlay = CreatePane(rootRect, "章回落字层", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 210f), new Vector2(0.5f, 0.5f), new Color32(10, 10, 12, 236));
            _titleCardMainText = CreateLabel(_titleCardOverlay, "章回主标题", new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(680f, 62f), 38, Ivory, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), outline: true);
            _titleCardSubText = CreateLabel(_titleCardOverlay, "交接结算说明", new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(660f, 86f), 17, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            _titleCardOverlay.gameObject.SetActive(false);
        }

        public void Render(
            ShizilouCombatSimulation sim,
            ShizilouLaunchMode effectiveMode,
            ShizilouClearPersistResult? clearResult = null)
        {
            if (sim == null) return;
            ShizilouQuestState quest = sim.Quest;

            bool cutscenePlaying = quest.IsCutscenePlaying;
            bool chapterEnded = quest.HasFlag("flag.cutscene_ending_done");

            // Hide combat HUD completely during Cutscene 3 & post-ending title card, or during any cutscene
            _gameplayRoot.gameObject.SetActive(!cutscenePlaying && !chapterEnded);
            _cutsceneRoot.gameObject.SetActive(cutscenePlaying);

            bool showTitleCard = quest.TitleCardVisible || chapterEnded;
            _titleCardOverlay.gameObject.SetActive(showTitleCard);
            if (showTitleCard)
            {
                _titleCardMainText.text = "第二回 · 狮子楼 · 血债还";
                if (chapterEnded)
                {
                    string modeNote = quest.IsolatesFormalSave
                        ? "独立预览/重练会话：未改写正式主线跨章存档"
                        : (clearResult.HasValue && clearResult.Value.FirstTimeRewardGranted
                            ? $"主线首通已落盘：reward.chapter2_shizilou_clear · 解锁夺刃回斩 · 酒葫芦 {clearResult.Value.GourdCapacityAfter}口/{clearResult.Value.GourdHealAfter}HP"
                            : "主线已通关（首通奖励已去重） · 自投领枷待刺配孟州");
                    _titleCardSubText.text = $"{quest.ActiveObjective?.text ?? "武松自投领枷，待刺配孟州"}\n{modeNote}\n[F5] 重练二楼一阶段    [F6] 重练街面二阶段";
                }
                else
                {
                    _titleCardSubText.text = "武松卸牌封刀，自投阳谷县衙领枷";
                }
            }

            if (cutscenePlaying)
            {
                _cutsceneSubtitleText.text = quest.ActiveCutsceneSubtitleText;
                return;
            }

            if (chapterEnded)
                return;

            // Mode & Spot Header
            string modeLabel = effectiveMode == ShizilouLaunchMode.PreviewDefault
                ? "独立试玩 preview_default"
                : effectiveMode == ShizilouLaunchMode.PracticeReplay
                    ? "通关重练 practice_replay"
                    : "正式主线";
            string spotName = (!string.IsNullOrEmpty(quest.CurrentSpot) && quest.Catalog.Spots.TryGetValue(quest.CurrentSpot, out ShizilouSpotRow spot))
                ? $"{spot.code} {spot.name}"
                : "阳谷十字街";
            _modeAndLocationText.text = $"{modeLabel}  ｜  {spotName}";
            _objectiveText.text = quest.ActiveObjective != null ? quest.ActiveObjective.text : "需持有《紫石街疑案》线索或启用独立试玩";

            // Boss Bar (visible during P1 & P2)
            bool inCombat = sim.IsBossInP1 || sim.IsBossInP2;
            _bossPanel.gameObject.SetActive(inCombat);
            if (inCombat)
            {
                string phaseTitle = sim.IsBossInP2 ? "西门庆 · 困兽双刃 (二阶段 · 长街)" : "西门庆 · 临街窄席 (一阶段 · 二楼)";
                if (sim.IsBossWineSoaked) phaseTitle += " [酒湿易伤]";
                _bossHeaderText.text = $"{phaseTitle}   HP {sim.BossHp}/{sim.BossMaxHp}";

                BossHpFillRatio = Mathf.Clamp01(sim.BossHp / (float)Mathf.Max(1, sim.BossMaxHp));
                BossPostureFillRatio = Mathf.Clamp01(sim.BossPosture.Remaining / XimenPostureModel.Capacity);
                _bossHpFill.sizeDelta = new Vector2(420f * BossHpFillRatio, 16f);
                _bossPostureFill.sizeDelta = new Vector2(420f * BossPostureFillRatio, 11f);
            }

            // Wu Song Vitals, Gourd, Drunk Tier, Weapon Stance
            HeroHpFillRatio = Mathf.Clamp01(sim.HeroHp / (float)Mathf.Max(1, sim.HeroMaxHp));
            HeroStaminaFillRatio = Mathf.Clamp01(sim.HeroStamina / 100f);
            _heroHpFill.sizeDelta = new Vector2(358f * HeroHpFillRatio, 16f);
            _heroStaminaFill.sizeDelta = new Vector2(358f * HeroStaminaFillRatio, 10f);

            string weaponName = sim.HeldProp != null
                ? $"持物：{sim.HeldProp.DisplayName} [左键重砸 / E投掷]"
                : (sim.Stance == WuSongWeaponStance.ShortBlade ? "兵刃：短刀 [C/Tab 切拳脚]" : "兵刃：拳脚 [C/Tab 切短刀]");
            string stowedTag = quest.LongWeaponStowed ? " (长兵背挂)" : string.Empty;
            string drunkLabel = $"{ShizilouCombatSimulation.FormatDrunkTier(sim.Drunk.CurrentTier)} ({Mathf.RoundToInt(sim.Drunk.CurrentDrunk)}%)";
            if (sim.Drunk.IsHiccupActive) drunkLabel += " [酒嗝破绽!]";
            _heroStatsText.text =
                $"气血 {sim.HeroHp}/{sim.HeroMaxHp}   体力 {sim.HeroStamina}   酒葫芦 {sim.GourdSipsRemaining}/{quest.Loadout.GourdCapacity}口\n" +
                $"醉意：{drunkLabel}   {weaponName}{stowedTag}";

            _feedbackBannerText.text = sim.FeedbackBanner;

            // Red-to-Gold Parry & Iron Elbow Callout
            BossParryCue parryCue = sim.CurrentBossParryCue;
            if (sim.CanExecuteIronElbow)
            {
                _parryCalloutPane.gameObject.SetActive(true);
                _parryCalloutBg.color = new Color32(196, 138, 24, 242);
                _parryCalloutText.text = "金光破招！[左键] 铁肘反击";
            }
            else if (parryCue == BossParryCue.GoldWindow)
            {
                _parryCalloutPane.gameObject.SetActive(true);
                _parryCalloutBg.color = new Color32(214, 156, 22, 242);
                _parryCalloutText.text = "弹反！[右键 / F] 金光窗口";
            }
            else if (parryCue == BossParryCue.RedTell)
            {
                _parryCalloutPane.gameObject.SetActive(true);
                _parryCalloutBg.color = new Color32(156, 36, 30, 215);
                _parryCalloutText.text = "双刃起手（待红转金弹反）";
            }
            else
            {
                _parryCalloutPane.gameObject.SetActive(false);
            }

            // Crimson Unblockable Danger Callout
            bool showDanger = sim.IsBossDangerMoveActive;
            _dangerCalloutPane.gameObject.SetActive(showDanger);
            if (showDanger)
                _dangerCalloutText.text = "危！不可格挡 · 闪避绕侧";

            // Red-Dot Finisher Execution Reticle
            bool showFinisher = sim.IsFinisherWindowOpen;
            _finisherCalloutPane.gameObject.SetActive(showFinisher);
            if (showFinisher)
            {
                _finisherCalloutText.text = "● 破防处决 [R / 鼠标中键]";
                if (_camera != null)
                {
                    Vector3 vp = _camera.WorldToViewportPoint(sim.BossPosition + Vector3.up * 1.15f);
                    if (vp.z > 0.2f && vp.x > 0.15f && vp.x < 0.85f && vp.y > 0.20f && vp.y < 0.85f)
                    {
                        _finisherCalloutPane.anchorMin = _finisherCalloutPane.anchorMax = new Vector2(vp.x, vp.y);
                        _finisherCalloutPane.anchoredPosition = Vector2.zero;
                    }
                    else
                    {
                        _finisherCalloutPane.anchorMin = _finisherCalloutPane.anchorMax = new Vector2(0.5f, 0.5f);
                        _finisherCalloutPane.anchoredPosition = new Vector2(0f, -14f);
                    }
                }
            }

            // Interact / Pickup Prompt
            string prompt = quest.GetActiveInteractPrompt();
            if (string.IsNullOrEmpty(prompt) && sim.IsBossInP1 && sim.HeldProp == null)
            {
                for (int i = 0; i < sim.P1Props.Count; i++)
                {
                    if (sim.P1Props[i].CanPickUp &&
                        ShizilouCombatSimulation.HorizontalDistance(sim.HeroPosition, sim.P1Props[i].Position) <= 1.90f)
                    {
                        prompt = $"抄起{sim.P1Props[i].DisplayName}";
                        break;
                    }
                }
            }
            _interactPromptText.text = string.IsNullOrEmpty(prompt) ? string.Empty : $"[ E ]  {prompt}";

            // Lower-Center Single-Line Dynamic Field Subtitle (strictly suppressed during Danger or Finisher windows!)
            if (quest.DangerOrFinisherActive)
            {
                _fieldSubtitleText.text = string.Empty;
                _fieldSubtitleText.gameObject.SetActive(false);
            }
            else
            {
                ShizilouSubtitleView? sub = quest.ActiveFieldSubtitle;
                _fieldSubtitleText.gameObject.SetActive(sub.HasValue);
                _fieldSubtitleText.text = sub.HasValue ? $"{sub.Value.Speaker}：{sub.Value.Text}" : string.Empty;
            }

            // Defeat Checkpoint A/B Retry Overlay
            bool defeated = sim.IsHeroDefeated;
            _defeatOverlay.gameObject.SetActive(defeated);
            if (defeated)
            {
                string cpLabel = quest.HasCheckpoint("checkpoint.shizilou_street")
                    ? "检查点 B（一楼长街二阶段）"
                    : "检查点 A（二楼临街席开战态）";
                _defeatText.text = $"力竭失利\n按 Enter / Start 直接从 {cpLabel} 重试";
            }
        }

        private void CreateTuningButton(RectTransform parent, string name, Vector2 topLeftOffset, Vector2 size, string caption, Action onClick)
        {
            RectTransform btnRect = CreatePane(parent, name, new Vector2(0f, 1f), topLeftOffset, size, new Vector2(0f, 1f), new Color32(54, 46, 38, 245));
            btnRect.GetComponent<Image>().raycastTarget = true;
            var btn = btnRect.gameObject.AddComponent<Button>();
            if (onClick != null)
                btn.onClick.AddListener(() => onClick());
            CreateLabel(btnRect, "按钮文字", new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(8f, 4f), 13, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            btnRect.GetComponentInChildren<Text>().text = caption;
        }

        private static Font SelectFont(out bool ownsDynamic)
        {
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            foreach (string family in new[] { "PingFang SC", "PingFangSC-Regular", "Songti SC", "Microsoft YaHei", "Noto Sans CJK SC", "Heiti SC", "Arial Unicode MS" })
            {
                if (!installed.Contains(family)) continue;
                Font candidate = Font.CreateDynamicFontFromOSFont(family, 28);
                if (candidate != null && candidate.HasCharacter('狮'))
                {
                    ownsDynamic = true;
                    return candidate;
                }
                if (candidate != null)
                    DestroySafe(candidate);
            }
            ownsDynamic = false;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static RectTransform CreateFullStretch(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform CreatePane(
            Transform parent,
            string name,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            Vector2 pivot,
            Color color)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var img = rect.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        private Text CreateLabel(
            Transform parent,
            string name,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            int fontSize,
            Color color,
            TextAnchor alignment,
            Vector2 pivot,
            bool outline = false)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var txt = rect.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            if (outline)
            {
                var ol = rect.gameObject.AddComponent<Outline>();
                ol.effectColor = OutlineBlack;
                ol.effectDistance = new Vector2(1.4f, -1.4f);
            }
            return txt;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            if (_canvas != null)
                DestroySafe(_canvas.gameObject);
            if (_ownsDynamicFont && _font != null)
                DestroySafe(_font);
        }
    }
}
