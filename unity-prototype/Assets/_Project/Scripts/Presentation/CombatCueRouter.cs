using System;
using System.Collections.Generic;
using Xingzhe.Boss;
using Xingzhe.Environment;

namespace Xingzhe.Presentation
{
    public enum CombatCueType
    {
        Parry, FeintCounter, DangerWarning, FirstKick, SecondKick, Hiccup,
        VatBroken, WineSplash, PillarStun, PropPickedUp, PropThrown,
        PhaseChanged, Dialogue, TableFlipped, JarSmashed,
        Execution, FinalExecution, Victory, Defeat, Drink, HeavyHit
    }

    /// <summary>Frame counts fixed steps including hitstop. Sequence orders contacts within a round.</summary>
    public readonly struct CombatCueEvent
    {
        public CombatCueType Type { get; }
        public int Frame { get; }
        public int Sequence { get; }
        public BossPhase Phase { get; }
        public BossMove Move { get; }
        public int HitstopFrames { get; }
        public int DurationFrames { get; }
        public int ObjectIndex { get; }
        public PropKind? Prop { get; }
        public string Line { get; }

        internal CombatCueEvent(CombatCueType type, int frame, int sequence, BossPhase phase,
            BossMove move, int hitstopFrames, int durationFrames, int objectIndex, PropKind? prop, string line)
        {
            Type = type;
            Frame = frame;
            Sequence = sequence;
            Phase = phase;
            Move = move;
            HitstopFrames = hitstopFrames;
            DurationFrames = durationFrames;
            ObjectIndex = objectIndex;
            Prop = prop;
            Line = line;
        }
    }

    /// <summary>No clip, prefab or UI references. Poll the current step or subscribe across resets.</summary>
    public sealed class CombatCueRouter
    {
        private readonly List<CombatCueEvent> _events = new List<CombatCueEvent>();
        private int _sequence;
        private int _delivered;
        private int _batchDepth;
        private bool _dispatching;

        public int Frame { get; private set; }
        internal bool IsDispatching => _dispatching || _batchDepth > 0;
        public IReadOnlyList<CombatCueEvent> CurrentFrame { get; }
        public event Action<CombatCueEvent> Emitted;
        internal event Action<CombatCueEvent> Delivered;

        public CombatCueRouter() => CurrentFrame = _events.AsReadOnly();

        // Publish a compound action only after its costs, state and related cues have settled.
        internal readonly struct Batch : IDisposable
        {
            private readonly CombatCueRouter _router;

            internal Batch(CombatCueRouter router)
            {
                _router = router;
                router._batchDepth++;
            }

            public void Dispose()
            {
                _router._batchDepth--;
                _router.Dispatch();
            }
        }

        internal Batch DeferDelivery() => new Batch(this);

        internal void BeginFrame(int frame)
        {
            Frame = frame;
            if (frame == 0)
                _sequence = 0;
            _events.Clear();
            _delivered = 0;
        }

        internal void Emit(CombatCueType type, BossPhase phase, BossMove move = BossMove.None,
            int hitstopFrames = 0, int durationFrames = 0, int objectIndex = -1,
            PropKind? prop = null, string line = null)
        {
            _events.Add(new CombatCueEvent(type, Frame, ++_sequence, phase, move,
                hitstopFrames, durationFrames, objectIndex, prop, line));
            Dispatch();
        }

        private void Dispatch()
        {
            if (IsDispatching || _delivered == _events.Count)
                return;

            // If a subscriber triggers another cue, finish notifying all listeners of this one first.
            _dispatching = true;
            try
            {
                while (_delivered < _events.Count)
                {
                    CombatCueEvent next = _events[_delivered++];
                    Emitted?.Invoke(next);
                    Delivered?.Invoke(next);
                }
            }
            finally
            {
                _dispatching = false;
            }
        }
    }
}
