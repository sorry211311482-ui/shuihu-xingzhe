using System;
using System.Collections.Generic;

namespace Xingzhe.Combat
{
    public enum PlayerCommand
    {
        None,
        Light,
        Heavy,
        Guard,
        Dodge,
        Finisher,
        Drink,
        FeintDrunk,
        Interact
    }

    public sealed class InputBuffer
    {
        private const float FrameSeconds = 1f / 60f;
        public const int LifetimeFrames = 9;
        public const float LifetimeSeconds = LifetimeFrames * FrameSeconds;

        // Include the full ninth step even when the caller uses a float fixed timestep.
        private const double MaxAgeSeconds = LifetimeFrames * (double)FrameSeconds + 0.000000001d;

        private readonly struct BufferedCommand
        {
            public readonly PlayerCommand Command;
            public readonly int Priority;
            public readonly double PressedAt;

            public BufferedCommand(PlayerCommand command, int priority, double pressedAt)
            {
                Command = command;
                Priority = priority;
                PressedAt = pressedAt;
            }
        }

        private readonly Queue<BufferedCommand> _commands = new Queue<BufferedCommand>();
        private double _elapsedSeconds;

        public void Push(PlayerCommand command)
        {
            _commands.Enqueue(new BufferedCommand(command, GetPriority(command), _elapsedSeconds));
        }

        /// <summary>Consumes the highest-priority eligible command, FIFO for ties, and clears the queue on success.</summary>
        public bool TryConsume(Predicate<PlayerCommand> canConsume, out PlayerCommand command)
        {
            if (canConsume == null)
                throw new ArgumentNullException(nameof(canConsume));

            command = PlayerCommand.None;
            int bestPriority = 0;
            foreach (BufferedCommand buffered in _commands)
            {
                if (buffered.Priority > bestPriority && canConsume(buffered.Command))
                {
                    bestPriority = buffered.Priority;
                    command = buffered.Command;
                }
            }

            if (command == PlayerCommand.None)
                return false;

            _commands.Clear();
            _elapsedSeconds = 0d;
            return true;
        }

        public void Tick(float dt)
        {
            if (dt < 0f || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));

            _elapsedSeconds += dt;
            while (_commands.Count > 0 &&
                   _elapsedSeconds - _commands.Peek().PressedAt > MaxAgeSeconds)
            {
                _commands.Dequeue();
            }

            if (_commands.Count == 0)
                _elapsedSeconds = 0d;
        }

        private static int GetPriority(PlayerCommand command)
        {
            switch (command)
            {
                case PlayerCommand.Finisher: return 6;
                case PlayerCommand.Guard: return 5;
                case PlayerCommand.Dodge: return 4;
                case PlayerCommand.Light:
                case PlayerCommand.Heavy:
                case PlayerCommand.Interact: return 3;
                case PlayerCommand.Drink: return 2;
                case PlayerCommand.FeintDrunk: return 1;
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
        }
    }
}
