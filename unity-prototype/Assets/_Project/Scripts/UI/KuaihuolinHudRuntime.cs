using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Arena;
using Xingzhe.Environment;
using Xingzhe.Weapons;

namespace Xingzhe.UI
{
    /// <summary>Build a non-interactive overlay at play time. No scene Canvas, EventSystem or prefab required.</summary>
    [DisallowMultipleComponent]
    public sealed class KuaihuolinHudRuntime : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.078f, 0.067f, 0.055f, 0.88f);
        private static readonly Color Slate = new Color(0.31f, 0.325f, 0.34f);
        private static readonly Color Gold = new Color(0.886f, 0.643f, 0.345f);
        private static readonly Color Linen = new Color(0.953f, 0.925f, 0.878f);
        private static readonly Color Red = new Color(0.65f, 0.204f, 0.161f);
        private static readonly Color Warning = new Color(0.831f, 0.278f, 0.227f);

        private KuaihuolinEncounterDriver _driver;
        private KuaihuolinEncounter _encounter;
        private GameObject _canvas;
        private Font _font;
        private Font _systemFont;
        private Sprite _disc;
        private Sprite _gourd;
        private Image _playerHp, _bleed, _playerPosture, _liquid;
        private Image _bossHp, _bossGhost, _bossPosture;
        private readonly Image[] _beads = new Image[3];
        private readonly Image[] _phases = new Image[3];
        private Text _playerLabel, _pain, _courage, _drink, _weapon;
        private Text _bossLabel, _bossStats, _suspicion;
        private Text _chapter;
        private string _chapterLine;
        private GameObject _danger, _execute;

        public HudRuntimeState State { get; } = new HudRuntimeState();

        private void Start()
        {
            EnsureCanvas();
            Bind();
        }

        /// <summary>Also usable by EditMode validation, before Start or without a combat driver.</summary>
        public void EnsureCanvas()
        {
            if (_canvas != null)
                return;
            BuildCanvas();
            Draw(State.View);
        }

        private void OnEnable()
        {
            if (_canvas == null)
                return;
            _canvas.SetActive(true);
            Bind();
        }

        private void Bind()
        {
            if (_encounter != null)
                return;
            _driver = GetComponent<KuaihuolinEncounterDriver>();
            if (_driver == null || _driver.Encounter == null)
            {
                Draw(State.View);
                return;
            }

            _encounter = _driver.Encounter;
            _driver.HudChanged += Apply;
            _encounter.RoundReset += OnRoundReset;
            OnRoundReset();
        }

        private void OnDisable()
        {
            if (_driver != null)
                _driver.HudChanged -= Apply;
            if (_encounter != null)
                _encounter.RoundReset -= OnRoundReset;
            _encounter = null;
            if (_canvas != null)
                _canvas.SetActive(false);
        }

        private void OnDestroy() => ReleaseCanvas();

        public void ReleaseCanvas()
        {
            DisposeOwned(_canvas);
            DisposeOwned(_systemFont);
            Release(_disc);
            Release(_gourd);
            _canvas = null;
            _font = _systemFont = null;
            _disc = _gourd = null;
        }

        private static void DisposeOwned(Object item)
        {
            if (item == null)
                return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(item);
                return;
            }
#endif
            Destroy(item);
        }

        private static void Release(Sprite sprite)
        {
            if (sprite == null)
                return;
            var texture = sprite.texture;
            DisposeOwned(sprite);
            DisposeOwned(texture);
        }

        private void OnRoundReset()
        {
            _chapterLine = null;
            _chapter.transform.parent.gameObject.SetActive(_encounter.Opening != null);
            DrawChapter();
            State.Reset(_driver.Hud);
            Draw(State.View);
        }

        public void Apply(HudViewState view)
        {
            State.Apply(view);
            if (_canvas != null)
                Draw(view);
        }

        private void LateUpdate()
        {
            if (_canvas == null)
                return;
            if (_encounter == null && _driver != null && _driver.Encounter != null)
                Bind();
            State.Tick(Time.unscaledDeltaTime);
            DrawChapter();
            Animate();
        }

        private void DrawChapter()
        {
            WusanguowangOpening opening = _encounter?.Opening;
            if (opening == null)
                return;
            CombatRating rating = _encounter.Rating;
            WeaponLoadout kit = _encounter.Player.Loadout;
            string line;
            if (rating.Title != null)
            {
                if (_chapterLine == rating.Title)
                    return;
                _chapterLine = rating.Title;
                _chapter.text = $"{rating.Title}    喝彩 {rating.Cheers}    弹反 {rating.Parries}    识破 {rating.FeintCounters}    " +
                    $"破缸 {rating.BrokenVats}    撞柱 {rating.PillarStuns}    {rating.ElapsedSeconds:0.0} 秒    Enter 重开";
                return;
            }
            if (opening.InShops)
                line = kit.Secondary == WeaponStyle.Staff
                    ? "C 饮一碗    E 进场    2 哨棒（已选）    3 戒刀"
                    : "C 饮一碗    E 进场    2 哨棒    3 戒刀（已选）";
            else if (_encounter.Player.HasTemporaryWeapon)
                line = _encounter.Player.WillSmashProp ? "重击挥砸    E 投掷" : "E 投掷";
            else if (kit.StaffBroken)
                line = "哨棒已折    拳脚";
            else if (kit.Current != WeaponStyle.Unarmed)
                line = kit.Current == WeaponStyle.Staff ? "哨棒    Tab 收棒" : "戒刀    Tab 收刀";
            else
                line = kit.Secondary == WeaponStyle.Staff ? "拳脚    Tab 哨棒" : "拳脚    Tab 戒刀";
            if (_chapterLine != line)
                _chapter.text = _chapterLine = line;
        }

        private void Draw(HudViewState view)
        {
            Span(_playerHp, 0f, view.PlayerHpFill);
            Span(_bleed, view.PlayerHpFill, view.PendingBleedEdge);
            Span(_playerPosture, State.PlayerPostureLeft, State.PlayerPostureRight);
            _playerPosture.gameObject.SetActive(view.ShowPlayerPosture);
            _playerLabel.text = $"武松    {view.PlayerHp:0.#} / {view.PlayerMaxHp:0}";
            _pain.text = view.ShowPendingBleed ? $"缓扣  {view.PendingBleed:0.#}" : "";
            _beads[0].fillAmount = view.CourageBead1 / 100f;
            _beads[1].fillAmount = view.CourageBead2 / 100f;
            _beads[2].fillAmount = view.CourageBead3 / 100f;
            _courage.text = $"胆气  {view.Courage:0}" + (view.IsKickReady ? "   R  鸳鸯脚" : "");
            _liquid.fillAmount = view.DrunkFill;
            _liquid.color = Tint(view.DrunkBottomColor);
            _drink.color = Tint(view.DrunkTopColor);
            _drink.text = $"{view.DrunkLabel}  {view.Drunk:0}   |   余 {view.GourdCharges} 口";
            string weapon = view.WeaponKind == PropKind.WineJar ? "酒坛" : "木凳";
            _weapon.text = view.HasTemporaryWeapon ? $"{weapon}  {view.SmashesRemaining}/3   E 投掷" : "";

            _bossLabel.text = view.BossPhase > 0 ? $"{view.BossName}    P{view.BossPhase}" : view.BossName;
            _bossStats.text = view.BossMaxHp > 0
                ? $"气血  {view.BossHp:0} / {view.BossMaxHp:0}       架势  {view.BossPosture:0} / {view.BossPostureMax:0}"
                : $"烈酒  {_encounter?.Opening?.Bowls ?? 0} / 3     醉意  {view.Drunk:0}     可直接进场";
            _suspicion.text = view.BossPhase > 0 ? $"警惕  {view.Suspicion * 100f:0}%" : "";
            _suspicion.color = Tint(view.SuspicionColor);
            Span(_bossHp, 0f, view.BossHpFill);
            Span(_bossPosture, 0.5f - view.BossPostureFill * 0.5f, 0.5f + view.BossPostureFill * 0.5f);
            for (int i = 0; i < _phases.Length; i++)
                _phases[i].color = i < view.BossPhaseDots ? Warning : Slate;
            _danger.SetActive(view.UnblockableWarning);
            _execute.SetActive(view.CanExecute);
            Animate();
        }

        private void Animate()
        {
            Span(_bossGhost, 0f, State.BossGhostFill);
            Color red = Red;
            red.a = State.BleedAlpha;
            _bleed.color = red;
            Color gold = Gold;
            gold.a = State.CourageAlpha;
            _beads[0].color = _beads[1].color = gold;
        }

        private static Color Tint(string hex) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color tint) ? tint : Linen;

        private void BuildCanvas()
        {
            _systemFont = Font.CreateDynamicFontFromOSFont(new[]
                { "Noto Sans SC", "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 20);
            _font = _systemFont != null ? _systemFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _disc = MakeSprite(false);
            _gourd = MakeSprite(true);
            _canvas = new GameObject("快活林 HUD", typeof(RectTransform));
            _canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1440, 840);

            Transform root = _canvas.transform;
            var chapter = Panel(root, "回目", 0.5f, 0.70f, 0, 0, 880, 40, Ink);
            _chapter = Label(chapter, "回目提示", 0, 0, 860, 18, Linen, TextAnchor.MiddleCenter);
            chapter.gameObject.SetActive(false);
            var boss = Panel(root, "蒋门神", 0.5f, 1f, 0, -64, 620, 100, Ink);
            _bossLabel = Label(boss, "首领", -55, 29, 468, 20, Linen);
            for (int i = 0; i < 3; i++)
                _phases[i] = Art(boss, "阶段 " + (i + 1), 231 + 24 * i, 29, 14, 14, Red, _disc);
            _bossPosture = Track(boss, "架势", 0, 5, 578, 5, Gold);
            _bossGhost = Track(boss, "残影", 0, -9, 578, 13, Gold);
            _bossHp = Art(_bossGhost.transform.parent, "气血", 0, 0, 0, 0, Red);
            _bossStats = Label(boss, "首领数值", -68, -31, 442, 15, Linen);
            _suspicion = Label(boss, "警惕", 225, -31, 128, 15, Gold, TextAnchor.MiddleRight);

            var hero = Panel(root, "武松", 0f, 0f, 255, 110, 450, 160, Ink);
            _playerLabel = Label(hero, "气血值", -39, 57, 190, 19, Linen);
            _pain = Label(hero, "缓扣", 138, 57, 132, 16, Warning, TextAnchor.MiddleRight);
            _playerHp = Track(hero, "气血", 35, 32, 338, 13, Linen);
            _bleed = Art(_playerHp.transform.parent, "缓扣虚影", 0, 0, 0, 0, Red);
            _playerPosture = Track(hero, "架势", 35, 16, 338, 5, Gold);
            for (int i = 0; i < 3; i++)
            {
                int x = -121 + 33 * i;
                Art(hero, "胆珠底", x, -10, 26, 26, Slate, _disc);
                _beads[i] = Liquid(hero, "胆珠 " + (i + 1), x, -10, 22, 22, _disc);
            }
            _courage = Label(hero, "胆气", 88, -10, 232, 16, Gold);
            Art(hero, "葫芦", -180, 0, 65, 122, Slate, _gourd);
            _liquid = Liquid(hero, "酒液", -180, 0, 61, 118, _gourd);
            foreach (float tier in new[] { 0.25f, 0.6f, 0.85f })
                Art(hero, "醉意刻度", -151, (tier - 0.5f) * 118f, 10, 2, Linen);
            _drink = Label(hero, "醉意", -42, -51, 184, 15, Linen);
            _weapon = Label(hero, "兵器", 127, -51, 154, 15, Linen, TextAnchor.MiddleRight);

            _danger = Panel(root, "危招", 0.5f, 0.88f, 0, -68, 88, 88, Red).gameObject;
            Label(_danger.transform, "危", 0, 0, 88, 57, Linen, TextAnchor.MiddleCenter).text = "危";
            _execute = Panel(root, "处决", 0.5f, 0.32f, 0, 0, 244, 46, Ink).gameObject;
            Art(_execute.transform, "破防红点", -99, 0, 16, 16, Warning, _disc);
            Label(_execute.transform, "处决提示", 15, 0, 204, 20, Linen, TextAnchor.MiddleCenter).text = "破防  ·  R 处决";
        }

        private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Transform Panel(Transform parent, string name, float ax, float ay,
            float x, float y, float width, float height, Color color)
        {
            var rect = Art(parent, name, x, y, width, height, color).rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(ax, ay);
            return rect;
        }

        private static Image Art(Transform parent, string name, float x, float y,
            float width, float height, Color color, Sprite sprite = null)
        {
            var graphic = Place(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            graphic.raycastTarget = false;
            graphic.sprite = sprite;
            graphic.color = color;
            return graphic;
        }

        private static Image Liquid(Transform parent, string name, float x, float y,
            float width, float height, Sprite sprite)
        {
            Image fill = Art(parent, name, x, y, width, height, Gold, sprite);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            return fill;
        }

        private static Image Track(Transform panel, string name, float x, float y, float width, float height, Color color)
        {
            Image track = Art(panel, name + "槽", x, y, width, height, Slate);
            return Art(track.transform, name, 0, 0, 0, 0, color);
        }

        private static void Span(Image image, float from, float to)
        {
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(from, 0f);
            rect.anchorMax = new Vector2(to, 1f);
        }

        private Text Label(Transform parent, string name, float x, float y, float width, int size,
            Color tint, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var label = Place(parent, name, x, y, width, size * 1.5f).gameObject.AddComponent<Text>();
            label.raycastTarget = false;
            label.font = _font;
            label.fontSize = size;
            label.color = tint;
            label.alignment = alignment;
            return label;
        }

        // Two shared alpha masks keep the gourd and courage beads independent of texture imports.
        private static Sprite MakeSprite(bool gourd)
        {
            const int width = 64;
            int height = gourd ? 128 : 64;
            var texture = new Texture2D(width, height);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = x + 0.5f - 32f, v = y + 0.5f;
                bool inside = u * u + (v - 32f) * (v - 32f) <= 32f * 32f;
                if (gourd)
                    inside |= u * u + (v - 80f) * (v - 80f) <= 22f * 22f || (v > 90f && Mathf.Abs(u) < 9f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, inside ? 1f : 0f));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        }
    }
}
