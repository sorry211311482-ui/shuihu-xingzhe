using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Xingzhe.ShizilouStory
{
    /// <summary>
    /// uGUI HUD for Chapter 2 《狮子楼 · 血债还》:
    /// - Single-line bottom-center light-gold outlined subtitle shared by Cutscene SRT and On-Field dialogue
    ///   (automatically silenced during Boss danger/parry-warning/finisher windows)
    /// - Top objective bar, cutscene Enter/Start skip badge, 2F/Street combat HP &amp; Posture bars,
    ///   controls bar, and ink-wash chapter closing title card 「第二回 · 狮子楼 · 血债还」.
    /// </summary>
    public sealed class ShizilouHud : IDisposable
    {
        static readonly Color Ivory = new Color32(242, 232, 208, 255);
        static readonly Color LightGold = new Color32(246, 215, 152, 255);
        static readonly Color DimSand = new Color32(188, 176, 152, 255);
        static readonly Color PanelInk = new Color32(26, 24, 21, 224);
        static readonly Color OutlineInk = new Color32(18, 13, 9, 248);
        static readonly Color HpCrimson = new Color32(182, 52, 42, 255);
        static readonly Color HeroJade = new Color32(84, 156, 112, 255);
        static readonly Color PostureAmber = new Color32(228, 174, 68, 255);
        static readonly Color DangerRed = new Color32(236, 58, 44, 255);

        readonly Canvas canvas;
        readonly Font font;
        readonly bool ownsDynamicFont;

        readonly RectTransform objectivePanel;
        readonly Text modeBadgeText;
        readonly Text spotHeaderText;
        readonly Text objectiveText;
        readonly Text skipHintText;

        readonly RectTransform combatHudRoot;
        readonly Text bossTitleText;
        readonly Image bossHpFill;
        readonly Image bossPostureFill;
        readonly Text bossCueBannerText;
        readonly Image heroHpFill;
        readonly Text heroStatsText;
        readonly Text defeatRetryText;

        readonly Text subtitleText;
        readonly Text interactionPromptText;
        readonly RectTransform controlsBar;
        readonly Text controlsText;

        readonly Image titleCardBackdrop;
        readonly Text titleCardMainText;
        readonly Text titleCardSubText;

        public string RenderedSubtitle => subtitleText ? subtitleText.text : string.Empty;
        public string RenderedObjective => objectiveText ? objectiveText.text : string.Empty;
        public string RenderedTitleCard => titleCardBackdrop && titleCardBackdrop.gameObject.activeSelf
            ? titleCardMainText.text
            : string.Empty;
        public bool IsSubtitleVisible => !string.IsNullOrEmpty(RenderedSubtitle);
        public bool IsCombatHudVisible => combatHudRoot && combatHudRoot.gameObject.activeSelf;
        public bool HasChineseFont => font && font.HasCharacter('狮');

        public ShizilouHud(Transform parent, Camera worldCamera)
        {
            font = SelectFont(out ownsDynamicFont);

            var uiGo = new GameObject("狮子楼 · 血债还 · HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            uiGo.transform.SetParent(parent, false);
            canvas = uiGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = worldCamera;
            canvas.planeDistance = 0.35f;

            var scaler = uiGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = (RectTransform)uiGo.transform;
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var topCenter = new Vector2(0.5f, 1f);
            var center = new Vector2(0.5f, 0.5f);
            var bottomCenter = new Vector2(0.5f, 0f);
            var bottomLeft = new Vector2(0f, 0f);

            // Top-left Chapter & Objective Card
            objectivePanel = CreatePanel(root, "目标面板", topLeft, new Vector2(20f, -18f), new Vector2(470f, 96f), topLeft, PanelInk);
            CreatePanel(objectivePanel, "左侧金线", topLeft, Vector2.zero, new Vector2(3f, 96f), topLeft, LightGold);
            spotHeaderText = CreateLabel(objectivePanel, "节点位置", topLeft, new Vector2(16f, -8f), new Vector2(438f, 22f),
                14, DimSand, TextAnchor.MiddleLeft, topLeft);
            CreateLabel(objectivePanel, "章回名", topLeft, new Vector2(16f, -28f), new Vector2(438f, 34f),
                25, Ivory, TextAnchor.MiddleLeft, topLeft).text = "狮子楼 · 血债还";
            objectiveText = CreateLabel(objectivePanel, "当前目标", topLeft, new Vector2(16f, -64f), new Vector2(438f, 24f),
                16, LightGold, TextAnchor.MiddleLeft, topLeft);

            // Top-right Mode & Cutscene Skip Hint
            modeBadgeText = CreateLabel(root, "模式标识", topRight, new Vector2(-22f, -18f), new Vector2(420f, 24f),
                14, DimSand, TextAnchor.MiddleRight, topRight, withOutline: true);
            skipHintText = CreateLabel(root, "跳过提示", topRight, new Vector2(-24f, -46f), new Vector2(280f, 30f),
                18, LightGold, TextAnchor.MiddleRight, topRight, withOutline: true);
            skipHintText.text = "Enter / Start   跳过";
            skipHintText.gameObject.SetActive(false);

            // Combat HUD (2F & Street phases)
            combatHudRoot = CreateRect(root, "战斗HUD层", Vector2.zero, Vector2.zero, Vector2.zero, center);
            combatHudRoot.anchorMin = Vector2.zero;
            combatHudRoot.anchorMax = Vector2.one;

            var bossPane = CreatePanel(combatHudRoot, "西门庆状态框", topCenter, new Vector2(0f, -20f), new Vector2(440f, 76f), topCenter, PanelInk);
            bossTitleText = CreateLabel(bossPane, "首领标题", topCenter, new Vector2(0f, -6f), new Vector2(410f, 24f),
                16, Ivory, TextAnchor.MiddleCenter, topCenter);
            var bossHpBg = CreatePanel(bossPane, "气血底槽", topCenter, new Vector2(0f, -34f), new Vector2(400f, 14f), topCenter, new Color32(52, 46, 44, 255));
            bossHpFill = CreateFilledBar(bossHpBg, "气血填充", HpCrimson);
            var bossPostureBg = CreatePanel(bossPane, "架势底槽", topCenter, new Vector2(0f, -54f), new Vector2(400f, 9f), topCenter, new Color32(46, 44, 38, 255));
            bossPostureFill = CreateFilledBar(bossPostureBg, "架势填充", PostureAmber);

            bossCueBannerText = CreateLabel(combatHudRoot, "危招与弹反读招提示", topCenter, new Vector2(0f, -104f), new Vector2(540f, 36f),
                22, LightGold, TextAnchor.MiddleCenter, topCenter, withOutline: true);

            var heroPane = CreatePanel(combatHudRoot, "武松状态框", bottomLeft, new Vector2(20f, 76f), new Vector2(360f, 68f), bottomLeft, PanelInk);
            var heroHpBg = CreatePanel(heroPane, "武松气血底槽", topLeft, new Vector2(14f, -12f), new Vector2(332f, 14f), topLeft, new Color32(44, 52, 46, 255));
            heroHpFill = CreateFilledBar(heroHpBg, "武松气血填充", HeroJade);
            heroStatsText = CreateLabel(heroPane, "武松葫芦与姿态", topLeft, new Vector2(14f, -32f), new Vector2(332f, 28f),
                15, Ivory, TextAnchor.MiddleLeft, topLeft);

            defeatRetryText = CreateLabel(combatHudRoot, "战败重试提示", center, new Vector2(0f, 18f), new Vector2(760f, 64f),
                24, LightGold, TextAnchor.MiddleCenter, center, withOutline: true);
            defeatRetryText.gameObject.SetActive(false);

            // Bottom-center Single-Line Light-Gold Outlined Subtitle
            subtitleText = CreateLabel(root, "底部居中浅金单行字幕", bottomCenter, new Vector2(0f, 118f), new Vector2(960f, 44f),
                25, LightGold, TextAnchor.MiddleCenter, center, withOutline: true);
            subtitleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            subtitleText.verticalOverflow = VerticalWrapMode.Overflow;

            interactionPromptText = CreateLabel(root, "交互与处决提示", bottomCenter, new Vector2(0f, 74f), new Vector2(720f, 32f),
                19, Ivory, TextAnchor.MiddleCenter, center, withOutline: true);

            controlsBar = CreatePanel(root, "底部操作提示栏", bottomCenter, new Vector2(0f, 26f), new Vector2(880f, 34f), center, PanelInk);
            controlsText = CreateLabel(controlsBar, "操作键位", center, Vector2.zero, new Vector2(856f, 30f),
                14, Ivory, TextAnchor.MiddleCenter, center);

            // Ink-Wash Chapter Closing Title Card (水墨章回落字卡)
            titleCardBackdrop = CreatePanel(root, "章回水墨落字幕", center, Vector2.zero, new Vector2(1600f, 960f), center,
                new Color(0.05f, 0.05f, 0.06f, 0f)).GetComponent<Image>();
            titleCardMainText = CreateLabel(titleCardBackdrop.rectTransform, "章回正题", center, new Vector2(0f, 18f), new Vector2(920f, 72f),
                42, Ivory, TextAnchor.MiddleCenter, center, withOutline: true);
            titleCardSubText = CreateLabel(titleCardBackdrop.rectTransform, "章回交接附注", center, new Vector2(0f, -44f), new Vector2(860f, 64f),
                18, LightGold, TextAnchor.MiddleCenter, center, withOutline: true);
            titleCardBackdrop.gameObject.SetActive(false);
        }

        public void Render(
            ShizilouSession session,
            ShizilouCutscenePlayer cutscenePlayer,
            IShizilouCombatBridge combatBridge)
        {
            if (session == null) return;

            bool inCutscene = cutscenePlayer != null && cutscenePlayer.IsPlaying;
            var snap = combatBridge != null ? combatBridge.GetSnapshot() : default;
            bool inCombat = !inCutscene &&
                            (snap.Stage == ShizilouCombatStage.Phase1UpperFloor ||
                             snap.Stage == ShizilouCombatStage.Phase2Street ||
                             snap.Stage == ShizilouCombatStage.FinisherWindow ||
                             snap.Stage == ShizilouCombatStage.Defeated);

            // Objective & Mode panel
            objectivePanel.gameObject.SetActive(!inCutscene && string.IsNullOrEmpty(session.ChapterTitleCard));
            string spotLabel = session.CurrentSpot != null && session.Catalog.Spots.TryGetValue(session.CurrentSpot, out var sp)
                ? $"第二回   /   {sp.code} · {sp.name}"
                : "第二回   /   阳谷县 · 狮子楼";
            spotHeaderText.text = spotLabel;
            objectiveText.text = session.Objective != null ? session.Objective.text : "需持有狮子楼线索方可入场";

            string cakeTag = session.IsTrue("fact.cake_delivered") ? "已送饼" : "未送饼";
            modeBadgeText.text = session.EntryMode switch
            {
                ShizilouEntryMode.PreviewDefault => $"独立预览 preview_default（{cakeTag} · 零存档污染）",
                ShizilouEntryMode.PracticeReplay => $"重练狮子楼（{cakeTag} · 正式档隔离）",
                _ => $"正式主线档（{cakeTag}）"
            };
            modeBadgeText.gameObject.SetActive(!inCutscene);
            skipHintText.gameObject.SetActive(inCutscene);

            // Combat HUD
            combatHudRoot.gameObject.SetActive(inCombat);
            if (inCombat)
            {
                bool isP1 = snap.Stage == ShizilouCombatStage.Phase1UpperFloor;
                bossTitleText.text = isP1 ? "西门庆   ·   二楼临街窄席（一阶段）" : "西门庆   ·   门前长街困兽（二阶段）";
                SetBarRatio(bossHpFill, snap.BossMaxHp > 0 ? snap.BossHp / (float)snap.BossMaxHp : 0f);
                SetBarRatio(bossPostureFill, snap.BossMaxPosture > 0 ? snap.BossPosture / (float)snap.BossMaxPosture : 0f);

                bossCueBannerText.text = FormatBossCue(snap);
                bossCueBannerText.color = (snap.BossCue == ShizilouBossCue.UnblockableDangerThrust ||
                                           snap.BossCue == ShizilouBossCue.FinisherExposed)
                    ? DangerRed
                    : LightGold;

                SetBarRatio(heroHpFill, snap.HeroMaxHp > 0 ? snap.HeroHp / (float)snap.HeroMaxHp : 0f);
                string stanceName = snap.WeaponStance switch
                {
                    ShizilouWeaponStance.ShortBlade => "短刀",
                    ShizilouWeaponStance.Unarmed => "拳脚",
                    _ => "坐墩/酒坛"
                };
                heroStatsText.text = $"持械：{stanceName}    酒葫芦：{snap.GourdSips}/{snap.GourdMaxSips}（+{snap.GourdHealPerSip}）    醉意：{snap.DrunkValue}";

                defeatRetryText.gameObject.SetActive(snap.Stage == ShizilouCombatStage.Defeated);
                if (snap.Stage == ShizilouCombatStage.Defeated)
                {
                    string cpName = session.HasCheckpoint(ShizilouData.CheckpointStreetId)
                        ? "检查点 B（一楼长街决战）"
                        : "检查点 A（二楼临街开战）";
                    defeatRetryText.text = $"力竭落败\n按 [ Enter / Start ] 从 {cpName} 立即再战";
                }
            }

            // Subtitle Layer:
            // Cutscene SRT has rank 4; On-Field subtitle is IMMEDIATELY silenced during Boss danger / parry-warning / finisher windows!
            if (inCutscene)
            {
                subtitleText.text = cutscenePlayer.ActiveSubtitleText;
            }
            else if (session.IsDangerOrFinisherActive || snap.DangerOrFinisherSilent)
            {
                subtitleText.text = string.Empty;
            }
            else
            {
                var visible = session.VisibleSubtitle;
                subtitleText.text = visible.HasValue ? visible.Value.FormattedDisplay : string.Empty;
            }

            // Near-spot Interaction / Finisher Prompt
            if (inCutscene)
            {
                interactionPromptText.text = string.Empty;
            }
            else if (inCombat && snap.Stage == ShizilouCombatStage.FinisherWindow)
            {
                interactionPromptText.text = snap.FinisherReady
                    ? $"[ R / 鼠标中键 ]   破防终结（{snap.FinisherRemainingSeconds:0.0}s）"
                    : $"贴近西门庆（<=2.0m）按 [ R ] 破防终结（{snap.FinisherRemainingSeconds:0.0}s）";
            }
            else
            {
                var prompt = session.GetActiveInteractionPrompt();
                interactionPromptText.text = string.IsNullOrEmpty(prompt) ? string.Empty : $"[ E ]   {prompt}";
            }

            // Bottom Controls Hint Bar
            controlsBar.gameObject.SetActive(!inCutscene && string.IsNullOrEmpty(session.ChapterTitleCard));
            controlsText.text = inCombat
                ? "WASD 移动   LMB 刀/拳攻击   C/Tab 切刀拳   RMB/F 格挡接铁肘   Space 闪避   E 抄坐墩   Q 饮酒   R 破防处决"
                : "WASD 行走   Shift 快走   E 街口交互   F2 切换送饼预览重开";

            // Ink-Wash Chapter Closing Title Card
            float cardAlpha = inCutscene ? cutscenePlayer.TitleCardAlpha
                            : (!string.IsNullOrEmpty(session.ChapterTitleCard) ? 1f : 0f);
            bool showCard = cardAlpha > 0.01f;
            titleCardBackdrop.gameObject.SetActive(showCard);
            if (showCard)
            {
                titleCardBackdrop.color = new Color(0.05f, 0.05f, 0.06f, 0.84f * cardAlpha);
                titleCardMainText.text = !string.IsNullOrEmpty(session.ChapterTitleCard)
                    ? session.ChapterTitleCard
                    : "第二回 · 狮子楼 · 血债还";
                titleCardMainText.color = new Color(Ivory.r, Ivory.g, Ivory.b, cardAlpha);

                string rewardLine = session.HasReward(ShizilouData.ClearRewardId)
                    ? (session.IsolatesFormalSave
                        ? "武松自投阳谷县衙领枷 · 独立预览已结（正式主线存档零改动）"
                        : "已解锁交接奖励：夺刃回斩（wusong_blade_reversal）· 酒葫芦升级 · 待赴孟州快活林")
                    : "血债讨清 · 自投领枷";
                titleCardSubText.text = rewardLine;
                titleCardSubText.color = new Color(LightGold.r, LightGold.g, LightGold.b, cardAlpha);
            }
        }

        static string FormatBossCue(in ShizilouCombatHudSnapshot snap)
        {
            if (snap.ParryCounterReady)
                return "【 金光弹开！立即按 LMB 打出铁肘反击 】";
            return snap.BossCue switch
            {
                ShizilouBossCue.ParryRedWarning => "【 红光沉肩预警 —— 准备格挡 】",
                ShizilouBossCue.ParryGoldWindow => "【 金光窗口！按 RMB / F 精准格挡 】",
                ShizilouBossCue.HiddenDartWindup => "【 袖簧微响 —— 闪避或格挡暗器 】",
                ShizilouBossCue.UnblockableDangerThrust => "【 危 · 垫步双刃突刺（不可格挡，Space 闪避） 】",
                ShizilouBossCue.DartVolley => "【 危 · 退步袖箭连发 】",
                ShizilouBossCue.FinisherExposed => "【 ● 破防红点暴露 —— 贴近按 R 亲手处决 】",
                _ => string.Empty
            };
        }

        static void SetBarRatio(Image bar, float ratio01)
        {
            if (!bar) return;
            var rt = bar.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(ratio01), 1f);
        }

        static Font SelectFont(out bool createdDynamic)
        {
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            foreach (var family in new[] { "PingFang SC", "PingFangSC-Regular", "Songti SC", "Heiti SC", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS" })
            {
                if (!installed.Contains(family)) continue;
                var candidate = Font.CreateDynamicFontFromOSFont(family, 32);
                if (candidate && candidate.HasCharacter('狮'))
                {
                    createdDynamic = true;
                    return candidate;
                }
                if (candidate) DestroySafe(candidate);
            }
            createdDynamic = false;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static RectTransform CreateRect(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Vector2 pivot)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Vector2 pivot, Color color)
        {
            var rt = CreateRect(parent, name, anchor, offset, size, pivot);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        static Image CreateFilledBar(RectTransform parent, string name, Color color)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text CreateLabel(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, int fontSize,
            Color color, TextAnchor alignment, Vector2 pivot, bool withOutline = false)
        {
            var rt = CreateRect(parent, name, anchor, offset, size, pivot);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            txt.lineSpacing = 1.15f;
            if (withOutline)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = OutlineInk;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return txt;
        }

        static void DestroySafe(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            if (ownsDynamicFont && font)
                DestroySafe(font);
        }
    }
}
