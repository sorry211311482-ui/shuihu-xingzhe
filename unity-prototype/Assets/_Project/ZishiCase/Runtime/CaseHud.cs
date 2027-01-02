using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Xingzhe.ZishiCase
{
    internal sealed class CaseHud
    {
        static readonly Color Ivory = new Color32(240, 229, 203, 255);
        static readonly Color Gold = new Color32(244, 213, 155, 255);
        static readonly Color Dim = new Color32(192, 181, 157, 255);
        static readonly Color Panel = new Color32(30, 28, 24, 231);
        static readonly Color OutlineInk = new Color32(22, 15, 10, 245);

        readonly Canvas canvas;
        readonly Camera camera;
        readonly Font font;
        readonly bool ownsFont;
        readonly RectTransform chapter;
        readonly RectTransform opening;
        readonly Text openStatus;
        readonly Text location;
        readonly Text goal;
        readonly Text scenery;
        readonly Text prompt;
        readonly Text subtitle;
        readonly Text status;
        readonly Text controls;
        readonly RectTransform journal;
        readonly Text journalHeader;
        readonly Text journalDetails;
        readonly Text journalLimits;
        readonly Text journalPager;
        readonly List<Text> labels = new List<Text>();

        internal string RenderedSubtitle => subtitle.text;
        internal string RenderedJournal => journalDetails.text;
        internal bool HasChineseFont => font && font.HasCharacter('紫');

        internal CaseHud(Transform parent, Camera camera)
        {
            this.camera = camera;
            font = SelectFont(out ownsFont);
            var ui = new GameObject("紫石街疑案 · 屏幕界面", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            ui.transform.SetParent(parent, false);
            canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = .36f;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;

            var baseRect = (RectTransform)ui.transform;
            var topLeft = new Vector2(0, 1);
            var topRight = new Vector2(1, 1);
            var center = new Vector2(.5f, .5f);
            var bottom = new Vector2(.5f, 0);

            chapter = Pane(baseRect, "任务目标", topLeft, new Vector2(20, -18), new Vector2(475, 102), new Vector2(0, 1), Panel);
            Pane(chapter, "金线", topLeft, Vector2.zero, new Vector2(3, 102), new Vector2(0, 1), Gold);
            location = Label(chapter, "地点", topLeft, new Vector2(17, -9), new Vector2(441, 23), 15, Dim, TextAnchor.MiddleLeft, new Vector2(0, 1));
            Label(chapter, "标题", topLeft, new Vector2(17, -30), new Vector2(441, 37), 28, Ivory, TextAnchor.MiddleLeft, new Vector2(0, 1)).text = "紫石街疑案";
            goal = Label(chapter, "目标", topLeft, new Vector2(17, -68), new Vector2(441, 25), 17, Gold, TextAnchor.MiddleLeft, new Vector2(0, 1));
            scenery = Label(baseRect, "街景来源", topRight, new Vector2(-23, -21), new Vector2(360, 25), 15, Ivory, TextAnchor.MiddleRight, new Vector2(1, 1), true);

            for (var i = 0; i < 8; i++)
                labels.Add(Label(baseRect, "街上标牌", center, Vector2.zero, new Vector2(148, 26), 17, Gold, TextAnchor.MiddleCenter, center, true));

            subtitle = Label(baseRect, "短字幕", bottom, new Vector2(0, 120), new Vector2(860, 42), 25, Gold, TextAnchor.MiddleCenter, center, true);
            prompt = Label(baseRect, "近处交互", bottom, new Vector2(0, 75), new Vector2(730, 34), 18, Ivory, TextAnchor.MiddleCenter, center, true);
            var controlBar = Pane(baseRect, "操作条", bottom, new Vector2(0, 31), new Vector2(680, 34), center, Panel);
            controls = Label(controlBar, "操作", center, Vector2.zero, new Vector2(650, 30), 15, Ivory, TextAnchor.MiddleCenter, center);
            status = Label(baseRect, "存档状态", new Vector2(1, 0), new Vector2(-24, 30), new Vector2(345, 25), 14, Dim,
                TextAnchor.MiddleRight, new Vector2(1, .5f), true);

            journal = Pane(baseRect, "案卷", topRight, new Vector2(-23, -73), new Vector2(386, 322), new Vector2(1, 1), Panel);
            journalHeader = Label(journal, "案卷标题", topLeft, new Vector2(22, -15), new Vector2(342, 60), 23, Gold, TextAnchor.UpperLeft, new Vector2(0, 1));
            journalDetails = Label(journal, "来源与记录", topLeft, new Vector2(22, -87), new Vector2(342, 108), 17, Ivory, TextAnchor.UpperLeft, new Vector2(0, 1));
            journalLimits = Label(journal, "证据边界", topLeft, new Vector2(22, -187), new Vector2(342, 82), 16, Dim, TextAnchor.UpperLeft, new Vector2(0, 1));
            journalPager = Label(journal, "翻页", topLeft, new Vector2(22, -271), new Vector2(342, 26), 15, Gold, TextAnchor.UpperLeft, new Vector2(0, 1));

            opening = Pane(baseRect, "选择预览档", center, new Vector2(0, 24), new Vector2(514, 264), center, Panel);
            Label(opening, "回目", topLeft, new Vector2(33, -27), new Vector2(438, 26), 18, Gold, TextAnchor.MiddleLeft, new Vector2(0, 1)).text = "第二回   ·   原创改编";
            Label(opening, "预览标题", topLeft, new Vector2(30, -54), new Vector2(448, 58), 39, Ivory, TextAnchor.MiddleLeft, new Vector2(0, 1)).text = "紫石街疑案";
            openStatus = Label(opening, "预览档选择", topLeft, new Vector2(33, -130), new Vector2(448, 108), 18, Ivory, TextAnchor.UpperLeft, new Vector2(0, 1));
        }

        internal void Open(bool canResume, string notice)
        {
            opening.gameObject.SetActive(true);
            chapter.gameObject.SetActive(false);
            journal.gameObject.SetActive(false);
            foreach (var label in labels) label.gameObject.SetActive(false);
            subtitle.text = prompt.text = controls.text = status.text = scenery.text = string.Empty;
            openStatus.text = (canResume ? "Enter  继续上次预览\n" : "从东京驿署交差开始\n") +
                "1  新预览 · 此前送过饼\n2  新预览 · 此前没送饼" +
                (string.IsNullOrEmpty(notice) ? string.Empty : "\n" + notice);
        }

        internal void Draw(CaseSession session, Vector2 position, int reusedParts, bool showJournal, int page, string notice)
        {
            opening.gameObject.SetActive(false);
            chapter.gameObject.SetActive(true);
            var inYanggu = session.Travel == CaseTravel.Yanggu;
            location.text = inYanggu ? "第二回   /   阳谷县" : "第二回   /   东京驿署";
            goal.text = session.Objective?.text ?? string.Empty;
            scenery.text = !inYanggu ? "东京驿署 · 行程占位" : reusedParts == 0 ? "街景与人物 · 预览占位" : $"复用阳谷街景 {reusedParts} 处 · 人物为占位";
            var primary = session.Prompt();
            var secondary = session.Prompt(1);
            prompt.text = primary == null ? string.Empty : $"[ E ]  {primary}" + (secondary == null ? string.Empty : $"      [ R ]  {secondary}");
            var line = session.Subtitle;
            subtitle.text = line.HasValue ? $"{line.Value.Speaker}    {line.Value.Text}" : string.Empty;
            controls.text = $"WASD 行走      Shift 快走      E 交互      J 案卷  {session.EvidenceCount}";
            status.text = notice;
            DrawMarkers(session, position);
            journal.gameObject.SetActive(showJournal);
            if (showJournal) DrawJournal(session, page);
        }

        void DrawMarkers(CaseSession session, Vector2 position)
        {
            var points = CaseMap.Points(session.Travel);
            for (var i = 0; i < labels.Count; i++)
            {
                var label = labels[i];
                if (i >= points.Count)
                {
                    label.gameObject.SetActive(false);
                    continue;
                }
                var point = points[i];
                var view = camera.WorldToViewportPoint(new Vector3(point.Position.x, 1.9f, point.Position.y));
                var near = (point.Position - position).sqrMagnitude < 57f;
                var onScreen = view.z > 0 && view.x > .075f && view.x < .925f && view.y > .23f && view.y < .87f;
                var relevant = MarkerVisible(session, point.Zone);
                var active = point.Zone == session.Zone;
                label.gameObject.SetActive(near && onScreen && relevant && !(active && session.PendingSubtitles > 0));
                if (!label.gameObject.activeSelf) continue;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(view.x, view.y);
                label.text = active ? $"〈{point.Label}〉" : point.Label;
                label.color = active ? Gold : Ivory;
            }
        }

        static bool MarkerVisible(CaseSession session, string zone)
        {
            switch (zone)
            {
                case "zone.wu_room": return session.HasFlag(CaseSession.Knocked);
                case "zone.yun_lane": return session.HasFlag(CaseSession.Reported) && !session.HasFlag(CaseSession.Blocked);
                case "zone.wang_tea":
                case "zone.he_workbench": return session.HasFlag(CaseSession.Reported);
                default: return true;
            }
        }

        void DrawJournal(CaseSession session, int page)
        {
            var item = session.Journal.ElementAtOrDefault(page);
            journalHeader.text = item == null ? "案卷" : $"案卷  {page + 1}/{session.EvidenceCount}\n{item.KindLabel} · {session.SpeakerName(item.source)}";
            journalDetails.text = item == null ? "尚未收集线索。" : item.claim;
            journalLimits.text = item == null ? string.Empty : item.limits;
            journalPager.text = "← → 翻页    J 收起";
        }

        static Font SelectFont(out bool dynamic)
        {
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), System.StringComparer.OrdinalIgnoreCase);
            foreach (var family in new[] { "PingFang SC", "PingFangSC-Regular", "Songti SC", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Heiti SC" })
            {
                if (!installed.Contains(family)) continue;
                var candidate = Font.CreateDynamicFontFromOSFont(family, 34);
                if (candidate && candidate.HasCharacter('紫'))
                {
                    dynamic = true;
                    return candidate;
                }
                if (candidate) UnityEngine.Object.Destroy(candidate);
            }
            dynamic = false;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Vector2 pivot)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        static RectTransform Pane(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, Vector2 pivot, Color color)
        {
            var rect = Rect(parent, name, anchor, at, size, pivot);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        Text Label(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, int em, Color color,
            TextAnchor alignment, Vector2 pivot, bool outline = false)
        {
            var rect = Rect(parent, name, anchor, at, size, pivot);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = em;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.lineSpacing = 1.14f;
            if (outline)
            {
                var edge = label.gameObject.AddComponent<Outline>();
                edge.effectColor = OutlineInk;
                edge.effectDistance = new Vector2(1.55f, -1.55f);
            }
            return label;
        }

        internal void Dispose()
        {
            if (ownsFont && font) UnityEngine.Object.Destroy(font);
        }
    }
}
