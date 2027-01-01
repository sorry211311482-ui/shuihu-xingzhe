using System;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public readonly struct ArenaPoint
    {
        public float X { get; }
        public float Z { get; }

        public ArenaPoint(float x, float z)
        {
            WetZone.ValidatePosition(x, z);
            X = x;
            Z = z;
        }

        public float DistanceSquared(ArenaPoint other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return dx * dx + dz * dz;
        }

        internal ArenaPoint Approach(ArenaPoint target, float step)
        {
            float distance = (float)Math.Sqrt(DistanceSquared(target));
            if (distance <= step)
                return target;
            float scale = step / distance;
            return new ArenaPoint(X + (target.X - X) * scale, Z + (target.Z - Z) * scale);
        }

        // A displacement vector, not an endpoint. The charge continues past the initial target.
        internal ArenaPoint DirectionStep(ArenaPoint target, float distance)
        {
            float length = (float)Math.Sqrt(DistanceSquared(target));
            if (length < 0.0001f)
                return new ArenaPoint(0f, distance);
            return new ArenaPoint((target.X - X) * distance / length, (target.Z - Z) * distance / length);
        }
    }

    /// <summary>Shared XZ layout in metres. Paired objects use west = 0, east = 1.</summary>
    public static class KuaihuolinLayout
    {
        public const float Width = 22f;
        public const float Depth = 18f;
        public const float PillarRadius = 0.4f;
        public static ArenaPoint PlayerSpawn => new ArenaPoint(0f, -5f);
        public static ArenaPoint BossSpawn => new ArenaPoint(0f, 1f);
        public static ArenaPoint Vat(int index) => Pair(index, 7f, 6f);
        public static ArenaPoint Pillar(int index) => Pair(index, 4.5f, -1.5f);
        public static ArenaPoint Table(int index) => Pair(index, 6f, 3f);
        public static ArenaPoint Stool(int index) => Pair(index, 6f, 1.6f);
        public static ArenaPoint Jar(int index) => Pair(index, 6f, -5f);

        private static ArenaPoint Pair(int index, float x, float z)
        {
            if ((uint)index >= 2)
                throw new ArgumentOutOfRangeException(nameof(index));
            return new ArenaPoint(index == 0 ? -x : x, z);
        }
    }

    public enum EncounterOutcome { Fighting, Victory, Defeat }

    /// <summary>
    /// One duel. Standalone callers use TickFrame and planar contact tests. In a scene the
    /// existing drivers own the two clocks and physics, and the encounter receives their contacts.
    /// </summary>
    public sealed class KuaihuolinEncounter
    {
        private const float MeleeReach = 2f;
        private const float PillarReach = 1f;
        internal const int LaunchFrames = 12;
        private readonly WineVat[] _vats = new WineVat[2];
        private readonly bool[] _flipped = new bool[2];
        private readonly PropDurability[] _stools = new PropDurability[2];
        private readonly PropDurability[] _jars = new PropDurability[2];
        private readonly bool _sceneDriven;
        private readonly PlayerSaveData _save;
        private HitboxWindow _playerWindow;
        private HitboxWindow _bossWindow;
        private ArenaPoint _chargeStep;
        private ArenaPoint _launchStep;
        private int _launchRemaining;
        private bool _resolvingThrow;
        internal bool ResetPending { get; private set; }

        public PlayerStateMachine Player { get; private set; }
        public JiangMenshenStateMachine Boss { get; private set; }
        public ArenaPoint PlayerPosition { get; private set; }
        public ArenaPoint BossPosition { get; private set; }
        public CombatCueRouter Cues { get; } = new CombatCueRouter();
        public CombatRating Rating { get; private set; }
        public WusanguowangOpening Opening { get; private set; }
        public bool InOpening => Opening?.Active == true;
        internal bool OpeningFrame { get; private set; }
        public ArenaPoint StoolDrop { get; private set; }
        public bool HasDroppedStool { get; private set; }
        public int Frame => Cues.Frame;
        public EncounterOutcome Outcome { get; private set; }
        public bool IsComplete => Outcome != EncounterOutcome.Fighting;
        public bool FinalExecution { get; private set; }
        public event Action RoundReset;
        public event Action<EncounterOutcome> Finished;

        public KuaihuolinEncounter() : this(new PlayerStateMachine(), new JiangMenshenStateMachine(), false) { }

        public KuaihuolinEncounter(PlayerSaveData save) : this(new PlayerStateMachine(),
            new JiangMenshenStateMachine(), false, save ?? throw new ArgumentNullException(nameof(save))) { }

        internal KuaihuolinEncounter(PlayerStateMachine player, JiangMenshenStateMachine boss, bool sceneDriven,
            PlayerSaveData save = null)
        {
            _sceneDriven = sceneDriven;
            _save = save;
            Cues.Delivered += OnCueDelivered;
            StartRound(player, boss);
        }

        /// <summary>Subscribers survive. Requests inside a cue or finish callback wait for the next fixed step.</summary>
        public void Reset()
        {
            if (Cues.IsDispatching)
            {
                ResetPending = true;
                return;
            }
            ResetPending = false;
            var player = new PlayerStateMachine(Player.TargetId, Player.MaxHp, Player.Catalog);
            var boss = new JiangMenshenStateMachine(Boss.TargetId);
            Unsubscribe();
            StartRound(player, boss);
            RoundReset?.Invoke();
        }

        private void StartRound(PlayerStateMachine player, JiangMenshenStateMachine boss)
        {
            Player = player;
            Boss = boss;
            Outcome = EncounterOutcome.Fighting;
            FinalExecution = false;
            Rating = new CombatRating();
            HasDroppedStool = false;
            StoolDrop = default;
            OpeningFrame = _save != null;
            Cues.BeginFrame(0);
            _playerWindow = new HitboxWindow();
            _bossWindow = new HitboxWindow();
            _chargeStep = _launchStep = default;
            _launchRemaining = 0;
            _resolvingThrow = false;
            SetPositions(KuaihuolinLayout.PlayerSpawn, KuaihuolinLayout.BossSpawn);
            for (int i = 0; i < 2; i++)
            {
                ArenaPoint point = KuaihuolinLayout.Vat(i);
                _vats[i] = new WineVat(point.X, point.Z);
                _flipped[i] = false;
                _stools[i] = new PropDurability(PropKind.Stool);
                _jars[i] = new PropDurability(PropKind.WineJar);
            }

            // The first leg gets a short freeze in this encounter. The launching leg uses the catalog.
            Player.FirstKickHitstopFrames = 4;
            if (!_sceneDriven)
            {
                Player.ExecutionTarget = Boss;
                Player.ExecutionApproach += ApproachForExecution;
            }
            Player.PickupRequested += PickUpNearest;
            Player.PropThrown += ThrowProp;
            Player.HiccupStarted += OnHiccup;
            Player.Died += OnDefeat;
            Boss.DangerStarted += OnDanger;
            Boss.HitReceived += OnHit;
            Boss.PhaseChanged += OnPhase;
            Boss.Executed += OnExecution;
            Boss.Died += OnVictory;
            if (_save != null)
            {
                Player.FillGourd(_save.Gourd);
                Player.Practiced += _save.Mastery.Gain;
                Opening = new WusanguowangOpening(this);
            }
        }

        internal void Unsubscribe()
        {
            Opening?.Detach();
            if (_save != null)
                Player.Practiced -= _save.Mastery.Gain;
            Player.ExecutionTarget = null;
            Player.ExecutionApproach -= ApproachForExecution;
            Player.PickupRequested -= PickUpNearest;
            Player.PropThrown -= ThrowProp;
            Player.HiccupStarted -= OnHiccup;
            Player.Died -= OnDefeat;
            Boss.DangerStarted -= OnDanger;
            Boss.HitReceived -= OnHit;
            Boss.PhaseChanged -= OnPhase;
            Boss.Executed -= OnExecution;
            Boss.Died -= OnVictory;
        }

        public void SetPositions(ArenaPoint player, ArenaPoint boss)
        {
            PlayerPosition = player;
            BossPosition = boss;
            Boss.SetPosition(boss.X, boss.Z);
        }

        internal void BeginFrame(ArenaPoint player, ArenaPoint boss)
        {
            if (IsComplete)
                return;
            SetPositions(player, boss);
            Cues.BeginFrame(Frame + 1);
            Rating.BeginFrame(Frame);
            // Snapshot ownership before resolving the last guard. The duel starts next frame.
            OpeningFrame = InOpening;
            if (OpeningFrame)
                Opening.TickFrame();
        }

        internal void EnterCourtyard(ArenaPoint stool)
        {
            StoolDrop = stool;
            HasDroppedStool = true;
            Player.FillGourd(_save.Gourd);
            if (!_sceneDriven)
                Player.ExecutionTarget = Boss;
        }

        /// <summary>Advance one fixed step. Disable decisions to script moves through Boss.TryStartAttack.</summary>
        public bool TickFrame(bool allowBossDecisions = true)
        {
            if (_sceneDriven)
                throw new InvalidOperationException("The scene drivers already advance this encounter.");
            if (Cues.IsDispatching)
                return false;
            if (ResetPending)
                Reset();
            if (IsComplete)
                return false;

            BeginFrame(PlayerPosition, BossPosition);
            if (OpeningFrame)
                return true;
            bool bossAdvanced = Boss.TickFrame(Player.WillBeBaiting, allowBossDecisions);
            if (bossAdvanced)
                MoveBoss(allowBossDecisions);
            if (IsComplete)
                return true;
            bool playerAdvanced = TickPlayer();
            if (IsComplete)
                return true;

            if (playerAdvanced && Player.UsesMeleeHitbox)
                using (Cues.DeferDelivery())
                    ResolvePlayerSwing();
            if (!IsComplete && bossAdvanced && Boss.Attack != null && !Boss.StrikeParried)
                using (Cues.DeferDelivery())
                    ResolveBossSwing();
            return true;
        }

        private void ResolvePlayerSwing()
        {
            PlayerAttack attack = Player.Attack;
            _playerWindow.SetFrame(Player.SwingId, Player.StateFrame, attack.StartupFrames, attack.ActiveFrames);
            if (!_playerWindow.IsActive)
                return;
            BreakNearbyVats(PlayerPosition, MeleeReach);
            if (InReach && _playerWindow.TryHit(Boss, Player.CurrentHit, Player) && !IsComplete)
                Player.ConfirmHit();
        }

        private void ResolveBossSwing()
        {
            _bossWindow.SetFrame(Boss.SwingId, Boss.StrikeFrame, Boss.Strike.StartupFrames, Boss.Strike.ActiveFrames);
            if (!_bossWindow.IsActive)
                return;
            BreakNearbyVats(BossPosition, MeleeReach);
            if (InReach && !IsChargeBlocked(Boss.CurrentHit) && _bossWindow.TryHit(Player, Boss.CurrentHit, Boss))
                Boss.ConfirmHit();
        }

        internal bool TickPlayer()
        {
            // TryExecute raises boss events synchronously, before the player's drunk cost is paid.
            using (Cues.DeferDelivery())
            {
                int charges = Player.GourdCharges;
                bool advanced = Player.TickFrame();
                if (Player.GourdCharges < charges)
                    Cues.Emit(CombatCueType.Drink, Boss.CurrentPhase);
                return advanced;
            }
        }

        private bool InReach => BossPosition.DistanceSquared(PlayerPosition) <= MeleeReach * MeleeReach;

        // The front of a charge hitbox can reach behind a pillar before its owner's body hits it.
        internal bool IsChargeBlocked(DamageInfo hit)
        {
            if (hit.attackerId != Boss.TargetId || Boss.Attack?.Move != BossMove.Charge)
                return false;
            float lengthSquared = BossPosition.DistanceSquared(PlayerPosition);
            if (lengthSquared <= 0f)
                return false;
            float dx = PlayerPosition.X - BossPosition.X;
            float dz = PlayerPosition.Z - BossPosition.Z;
            for (int i = 0; i < 2; i++)
            {
                ArenaPoint pillar = KuaihuolinLayout.Pillar(i);
                float t = ((pillar.X - BossPosition.X) * dx + (pillar.Z - BossPosition.Z) * dz) / lengthSquared;
                if (t <= 0f || t >= 1f)
                    continue;
                var nearest = new ArenaPoint(BossPosition.X + dx * t, BossPosition.Z + dz * t);
                if (pillar.DistanceSquared(nearest) <= KuaihuolinLayout.PillarRadius * KuaihuolinLayout.PillarRadius)
                    return true;
            }
            return false;
        }

        private void DisplaceBoss(ArenaPoint step)
        {
            const float x = KuaihuolinLayout.Width * 0.5f;
            const float z = KuaihuolinLayout.Depth * 0.5f;
            SetPositions(PlayerPosition, new ArenaPoint(
                Math.Max(-x, Math.Min(x, BossPosition.X + step.X)),
                Math.Max(-z, Math.Min(z, BossPosition.Z + step.Z))));
        }

        private void MoveBoss(bool chase)
        {
            if (_launchRemaining > 0)
            {
                _launchRemaining--;
                DisplaceBoss(_launchStep);
                BreakNearbyVats(BossPosition, 1.2f);
            }
            else if (Boss.Attack?.Move == BossMove.Charge && Boss.IsSwingActive(Boss.SwingId))
            {
                DisplaceBoss(_chargeStep);
                for (int i = 0; i < 2; i++)
                    if (TryHitPillar(i))
                        return;
                BreakNearbyVats(BossPosition, 1.2f);
            }
            else if (chase && Boss.State == BossState.Idle && !InReach)
                SetPositions(PlayerPosition, BossPosition.Approach(PlayerPosition, 2.5f / 60f));
        }

        private void ApproachForExecution(int remaining)
        {
            if (InOpening)
                return;
            float distance = (float)Math.Sqrt(PlayerPosition.DistanceSquared(BossPosition));
            if (distance > 1.5f)
                PlayerPosition = PlayerPosition.Approach(BossPosition, (distance - 1.5f) / remaining);
        }

        public bool IsVatBroken(int index) => _vats[index].IsBroken;
        public bool IsTableFlipped(int index) => _flipped[index];
        public bool IsPropAvailable(PropKind kind, int index) => Props(kind)[index] != null;

        private PropDurability[] Props(PropKind kind)
        {
            if (kind == PropKind.Stool) return _stools;
            if (kind == PropKind.WineJar) return _jars;
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        public bool TryHitPillar(int index)
        {
            return BossPosition.DistanceSquared(KuaihuolinLayout.Pillar(index)) <= PillarReach * PillarReach &&
                   ResolvePillarContact(index);
        }

        internal bool ResolvePillarContact(int index)
        {
            if (IsComplete || !Boss.TryHitPillar())
                return false;
            Cues.Emit(CombatCueType.PillarStun, Boss.CurrentPhase, BossMove.Charge,
                durationFrames: JiangMenshenStateMachine.PillarStunFrames, objectIndex: index);
            return true;
        }

        internal void BreakNearbyVats(ArenaPoint origin, float reach)
        {
            for (int i = 0; i < 2; i++)
                if (origin.DistanceSquared(KuaihuolinLayout.Vat(i)) <= reach * reach)
                    TryBreakVat(i);
        }

        /// <summary>Resolve one confirmed contact, either a strike or a collision.</summary>
        public bool TryBreakVat(int index)
        {
            if (IsComplete || !Boss.TryBreakVat(_vats[index]))
                return false;
            using (Cues.DeferDelivery())
            {
                Cues.Emit(CombatCueType.VatBroken, Boss.CurrentPhase, objectIndex: index);
                Cues.Emit(CombatCueType.WineSplash, Boss.CurrentPhase, durationFrames: 720, objectIndex: index);
            }
            return true;
        }

        private static ArenaPoint PropPosition(PropKind kind, int i) =>
            kind == PropKind.Stool ? KuaihuolinLayout.Stool(i) : KuaihuolinLayout.Jar(i);

        public bool TryPickUp(PropKind kind, int index)
        {
            PropDurability[] props = Props(kind);
            if (IsComplete || PlayerPosition.DistanceSquared(PropPosition(kind, index)) > 4f ||
                !Player.TryEquipWeapon(props[index]))
                return false;
            props[index] = null;
            Cues.Emit(CombatCueType.PropPickedUp, Boss.CurrentPhase, objectIndex: index, prop: kind);
            return true;
        }

        private void PickUpNearest()
        {
            if (HasDroppedStool && PlayerPosition.DistanceSquared(StoolDrop) <= 4f &&
                Player.TryEquipWeapon(new PropDurability(PropKind.Stool)))
            {
                HasDroppedStool = false;
                Cues.Emit(CombatCueType.PropPickedUp, Boss.CurrentPhase, prop: PropKind.Stool);
                return;
            }
            float best = 4f;
            int index = -1;
            PropKind kind = PropKind.Stool;
            for (int i = 0; i < 4; i++)
            {
                PropKind candidate = i < 2 ? PropKind.Stool : PropKind.WineJar;
                float distance = PlayerPosition.DistanceSquared(PropPosition(candidate, i % 2));
                if (distance <= best && IsPropAvailable(candidate, i % 2))
                {
                    best = distance;
                    index = i % 2;
                    kind = candidate;
                }
            }
            if (index >= 0)
                TryPickUp(kind, index);
        }

        private void ThrowProp(PropDurability prop, DamageInfo hit)
        {
            if (IsComplete)
                return;
            Cues.Emit(CombatCueType.PropThrown, Boss.CurrentPhase, prop: prop.Kind);
            if (InOpening)
            {
                Opening.ThrowAtGuard(prop, hit);
                return;
            }
            _resolvingThrow = true;
            try
            {
                if (!Boss.TryHitWithProp(prop, hit))
                    return;
                Player.ConfirmThrowHit();
                if (prop.Kind == PropKind.WineJar)
                    Cues.Emit(CombatCueType.WineSplash, Boss.CurrentPhase, durationFrames: 300, prop: prop.Kind);
            }
            finally
            {
                _resolvingThrow = false;
                if (Boss.State == BossState.Dead)
                    OnVictory();
            }
        }

        internal void OnHit(DamageInfo hit)
        {
            // A lethal strike invalidates the swing before the usual hit-confirm callback.
            if (Boss.Hp <= 0f && hit.attackerId == Player.TargetId)
                Player.ConfirmHit();

            CombatCueType type;
            switch (hit.kind)
            {
                case HitKind.Parry: type = CombatCueType.Parry; break;
                case HitKind.FeintCounter: type = CombatCueType.FeintCounter; break;
                case HitKind.Heavy: type = CombatCueType.HeavyHit; break;
                case HitKind.FirstKick: type = CombatCueType.FirstKick; break;
                case HitKind.Launch:
                    type = CombatCueType.SecondKick;
                    if (!_sceneDriven && !InOpening)
                    {
                        _launchStep = PlayerPosition.DirectionStep(BossPosition, hit.knockbackDistance / LaunchFrames);
                        _launchRemaining = LaunchFrames;
                    }
                    break;
                default: return;
            }
            Cues.Emit(type, Boss.CurrentPhase, Boss.Attack?.Move ?? BossMove.None,
                hitstopFrames: hit.hitstopFrames);
        }

        private void OnDanger(BossMove move)
        {
            if (move == BossMove.Charge)
                _chargeStep = BossPosition.DirectionStep(PlayerPosition, 12f / 60f);
            Cues.Emit(CombatCueType.DangerWarning, Boss.CurrentPhase, move,
                durationFrames: BossMoveCatalog.Get(move)[0].StartupFrames);
        }

        private void OnHiccup() => Cues.Emit(CombatCueType.Hiccup, Boss.CurrentPhase,
            durationFrames: DrunkSystem.HiccupFrames);

        private void OnPhase(BossPhase phase)
        {
            using (Cues.DeferDelivery())
                PlayTransition(phase);
        }

        private void PlayTransition(BossPhase phase)
        {
            Cues.Emit(CombatCueType.PhaseChanged, phase, durationFrames: JiangMenshenStateMachine.TransitionFrames);
            if (phase == BossPhase.P2)
            {
                Cues.Emit(CombatCueType.Dialogue, phase, line: "醉汉找死！");
                int table = BossPosition.DistanceSquared(KuaihuolinLayout.Table(0)) <=
                            BossPosition.DistanceSquared(KuaihuolinLayout.Table(1)) ? 0 : 1;
                _flipped[table] = true;
                Cues.Emit(CombatCueType.TableFlipped, phase, durationFrames: 12, objectIndex: table);
            }
            else if (phase == BossPhase.P3)
            {
                // If both pickups have gone, the boss uses the broken jar from the transition.
                int jar = BossPosition.X <= 0f ? 0 : 1;
                if (_jars[jar] == null)
                    jar = 1 - jar;
                if (_jars[jar] == null)
                    jar = -1;
                else
                    _jars[jar] = null;
                Cues.Emit(CombatCueType.JarSmashed, phase, objectIndex: jar, prop: PropKind.WineJar);
                Cues.Emit(CombatCueType.WineSplash, phase, objectIndex: jar, prop: PropKind.WineJar);
            }
        }

        private void OnExecution(BossPhase phase)
        {
            FinalExecution = phase == BossPhase.P3;
            Cues.Emit(FinalExecution ? CombatCueType.FinalExecution : CombatCueType.Execution, phase);
        }

        private void OnVictory()
        {
            // Prop impact resolves synchronously. Publish its feedback before the terminal cue.
            if (!_resolvingThrow)
                Finish(EncounterOutcome.Victory);
        }
        private void OnDefeat() => Finish(EncounterOutcome.Defeat);

        private void Finish(EncounterOutcome result)
        {
            if (IsComplete)
                return;
            Outcome = result;
            if (result == EncounterOutcome.Victory)
                _save?.CompleteChapter(3);
            _playerWindow.Close();
            _bossWindow.Close();
            Unsubscribe();
            Cues.Emit(result == EncounterOutcome.Victory ? CombatCueType.Victory : CombatCueType.Defeat,
                Boss.CurrentPhase);
        }

        private void OnCueDelivered(CombatCueEvent cue)
        {
            Rating.Record(cue.Type);
            if (cue.Type == CombatCueType.Victory || cue.Type == CombatCueType.Defeat)
                Finished?.Invoke(Outcome);
        }
    }
}
