using System;

namespace Xingzhe.Boss
{
    public enum BossMove
    {
        None,
        StraightPunch,
        SweepingPalm,
        TriplePunch,
        TauntSmash,
        Charge,
        Grab,
        FeintBackfist,
        LowSweep,
        FourSmashes
    }

    /// <summary>Each strike starts immediately after the previous strike's active frames.</summary>
    public readonly struct BossStrike
    {
        public int StartupFrames { get; }
        public int ActiveFrames { get; }
        public float Damage { get; }

        internal BossStrike(int startupFrames, int activeFrames, float damage)
        {
            StartupFrames = startupFrames;
            ActiveFrames = activeFrames;
            Damage = damage;
        }
    }

    public sealed class BossAttack
    {
        private readonly BossStrike[] _strikes;

        public BossMove Move { get; }
        public string Name { get; }
        public BossPhase MinPhase { get; }
        public bool IsUnblockable => Move == BossMove.Charge || Move == BossMove.Grab || Move == BossMove.LowSweep;
        public bool IsParryable => !IsUnblockable;
        public int RecoveryFrames { get; }
        public int HitCount => _strikes.Length;
        public int TotalFrames { get; }
        public BossStrike this[int index] => _strikes[index];

        /// <summary>Already included in the first strike's startup. The feint has no hitbox.</summary>
        public int FeintFrames => Move == BossMove.FeintBackfist ? 14 : 0;

        internal BossAttack(BossMove move, string name, BossPhase minPhase, int recoveryFrames,
            params BossStrike[] strikes)
        {
            Move = move;
            Name = name;
            MinPhase = minPhase;
            RecoveryFrames = recoveryFrames;
            _strikes = strikes;

            int total = recoveryFrames;
            foreach (BossStrike strike in strikes)
                total += strike.StartupFrames + strike.ActiveFrames;
            TotalFrames = total;
        }
    }

    public static class BossMoveCatalog
    {
        // Indexed by BossMove. Recovery applies once after the last strike.
        private static readonly BossAttack[] Moves =
        {
            null,
            new BossAttack(BossMove.StraightPunch, "崩山直拳", BossPhase.P1, 24,
                new BossStrike(18, 5, 22)),
            new BossAttack(BossMove.SweepingPalm, "横扫抡掌", BossPhase.P1, 24,
                new BossStrike(20, 6, 20)),
            new BossAttack(BossMove.TriplePunch, "垫步连拳", BossPhase.P1, 28,
                new BossStrike(16, 4, 16), new BossStrike(14, 4, 16), new BossStrike(22, 6, 28)),
            new BossAttack(BossMove.TauntSmash, "醉汉嘲讽·踏步重劈", BossPhase.P1, 30,
                new BossStrike(28, 6, 34)),
            new BossAttack(BossMove.Charge, "铁山撞柱", BossPhase.P2, 34,
                new BossStrike(32, 18, 40)),
            new BossAttack(BossMove.Grab, "霸王锁喉扑摔", BossPhase.P2, 36,
                new BossStrike(26, 8, 48)),
            new BossAttack(BossMove.FeintBackfist, "翻腕虚晃 → 回身鞭拳", BossPhase.P2, 22,
                new BossStrike(14 + 14, 5, 24)),
            new BossAttack(BossMove.LowSweep, "掀地扫腿", BossPhase.P3, 28,
                new BossStrike(24, 6, 30)),
            new BossAttack(BossMove.FourSmashes, "穷途四连砸", BossPhase.P3, 38,
                new BossStrike(15, 4, 18), new BossStrike(13, 4, 18),
                new BossStrike(15, 4, 20), new BossStrike(26, 7, 38))
        };

        /// <summary>Returns null for BossMove.None.</summary>
        public static BossAttack Get(BossMove move)
        {
            if ((uint)move >= Moves.Length)
                throw new ArgumentOutOfRangeException(nameof(move));
            return Moves[(int)move];
        }
    }
}
