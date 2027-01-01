using System;
using Xingzhe.Player;
using Xingzhe.Weapons;

namespace Xingzhe.Arena
{
    public enum ChapterStage { Forest, Ascent, Fight, Lost, Won }

    // One step per 60 Hz combat frame. Distances are horizontal metres.
    public sealed class Jingyanggang
    {
        public const int StaffHits = 3;
        public const int BaseRecovery = 26;
        private WeaponLoadout weapon;
        private int dodgeCooldown;
        private int invulnerable;
        private DrunkSystem drink = Preview(false);

        public ChapterStage Stage { get; private set; }
        public float Wine => drink.CurrentDrunk;
        public float Hp { get; private set; } = 100;
        public float TigerHp { get; private set; } = 100;
        public int Durability { get; private set; } = StaffHits;
        public WeaponStyle Style => weapon?.Current ?? WeaponStyle.Staff;
        public int Recovery { get; private set; }
        public bool Dodging => invulnerable > 0;
        public int Frame { get; private set; }
        public int Move { get; private set; }
        public int StrikeFrame => Move == 0 ? 54 : Move == 1 ? 42 : 36;
        public bool InWindup => Frame < StrikeFrame;

        public static DrunkSystem Preview(bool more)
        {
            var result = new DrunkSystem();
            result.AddDrunk(more ? 90 : 56);
            return result;
        }

        public bool Choose(bool more)
        {
            if (Stage != ChapterStage.Forest) return false;
            drink = Preview(more);
            Stage = ChapterStage.Ascent;
            return true;
        }

        public bool StartFight()
        {
            if (Stage != ChapterStage.Ascent) return false;
            RestoreStone();
            return true;
        }

        public bool Retry()
        {
            if (Stage != ChapterStage.Lost) return false;
            RestoreStone();
            return true;
        }

        // Wine is the only variable on the approach. Recreate timers and pending bleed.
        private void RestoreStone()
        {
            var restored = new DrunkSystem();
            restored.AddDrunk(Wine);
            drink = restored;
            weapon = new WeaponLoadout();
            weapon.TrySwitch();
            Hp = TigerHp = 100;
            Durability = StaffHits;
            Frame = Move = Recovery = invulnerable = dodgeCooldown = 0;
            Stage = ChapterStage.Fight;
        }

        public void Step(float distance, bool attack, bool dodge)
        {
            if (Stage != ChapterStage.Fight) return;
            Hp = drink.Tick(1f / 60, Hp);
            weapon.TickFrame();
            if (Recovery > 0) Recovery--;
            if (invulnerable > 0) invulnerable--;
            if (dodgeCooldown > 0) dodgeCooldown--;
            if (dodge && dodgeCooldown == 0)
            {
                invulnerable = drink.Modifiers.DodgeInvulnerabilityFrames;
                dodgeCooldown = 32;
            }

            if (attack && Recovery == 0)
            {
                bool staff = Style == WeaponStyle.Staff;
                Recovery = BaseRecovery + drink.Modifiers.HeavyRecoveryExtraFrames;
                if (distance <= (staff ? 2.8f : 1.6f))
                {
                    TigerHp = Math.Max(0, TigerHp - (staff ? 12 : 10) * drink.Modifiers.DamageMultiplier);
                    if (staff && --Durability == 0) weapon.TryBreakStaff();
                    if (TigerHp == 0)
                    {
                        Stage = ChapterStage.Won;
                        return;
                    }
                }
            }

            if (++Frame == StrikeFrame && !Dodging && distance <= (Move == 2 ? 2.1f : 1.9f))
            {
                Hp = Math.Max(0, Hp - drink.ApplyIncomingDamage(Move == 0 ? 40 : 34));
                if (Hp == 0) Stage = ChapterStage.Lost;
            }
            if (Frame == StrikeFrame + 42)
            {
                Frame = 0;
                Move = (Move + 1) % 3;
            }
        }
    }
}
