using System;
using Xingzhe.Player;

namespace Xingzhe.Arena
{
    public enum Stage { Forest, Hill, Notice, Fight, Lost, Won }

    public sealed class JingyangRun
    {
        readonly DrunkSystem wine = new DrunkSystem();
        public Stage StageNow { get; private set; }
        public bool Clue { get; private set; }
        public int Cups { get; private set; }
        public bool NearBag => StageNow == Stage.Forest && Length(X+4,Z-6)<2;
        public string Reflection { get; private set; }
        float noticeZ;
        public string DrinkStats(int cups)
        {
            var preview = new DrunkSystem();
            preview.AddDrunk(cups*30);
            string tier = new[]{"清醒","微醺","酣畅","烂醉"}[(int)preview.CurrentTier];
            return $"{tier} 攻×{preview.Modifiers.DamageMultiplier:F2} 受伤×{Exposure(cups):F2}";
        }
        static float Exposure(int cups) => 1 + cups*.15f;
        public float Power => wine.Modifiers.DamageMultiplier;
        public float Risk => Exposure(Cups);
        public float X { get; private set; }
        public float Z { get; private set; }
        public float TigerX { get; private set; }
        public float TigerZ { get; private set; }
        public int Health { get; private set; } = 100;
        public int TigerHealth { get; private set; } = 120;
        public int Stick { get; private set; } = 3;
        public float Timer { get; private set; }
        public int Move { get; private set; }
        public bool Warning => phase == 1;
        public bool Lunging => phase == 2;
        public float Swing { get; private set; }
        public float Evasion { get; private set; }
        public bool AtInn => StageNow == Stage.Forest && Z >= 12 && Math.Abs(X)<3;
        public float Distance => Length(TigerX-X,TigerZ-Z);
        int phase;
        float aimX, aimZ, dodgeCooldown;

        static float Length(float x,float z) => (float)Math.Sqrt(x*x+z*z);
        static float Limit(float n,float lo,float hi) => Math.Max(lo,Math.Min(hi,n));

        public void Drink()
        {
            if (!AtInn || Cups >= 3) return;
            Cups++;
            wine.AddDrunk(30);
        }

        public void Use()
        {
            if (NearBag) Clue = true;
            else if (AtInn) StageNow = Stage.Hill;
            else if (StageNow == Stage.Hill && Z >= 21) {
                StageNow = Stage.Notice;
                noticeZ = Z;
            }
            else if ((StageNow == Stage.Notice && Z >= 30) || StageNow == Stage.Lost)
            {
                StageNow = Stage.Fight;
                X = TigerX = 0;
                Z = 32;
                TigerZ = 39;
                Health = 100;
                TigerHealth = 120;
                Stick = 3;
                phase = Move = 0;
                Swing = Evasion = dodgeCooldown = Timer = 0;
            }
        }

        public void Hit()
        {
            if (StageNow != Stage.Fight || Swing > 0 || Evasion > 0) return;
            bool armed = Stick > 0;
            Swing = armed ? .52f : .32f;
            if (Distance > (armed ? 3.1f : 2.05f)) return;
            if (armed && --Stick == 0) Swing = 0;
            TigerHealth = Math.Max(0,TigerHealth-(int)((armed ? 16 : 10)*Power));
            if (TigerHealth == 0) StageNow = Stage.Won;
        }

        public void Dodge()
        {
            if (StageNow != Stage.Fight || dodgeCooldown > 0 || Swing > .24f) return;
            Evasion = wine.Modifiers.DodgeInvulnerabilityFrames / 60f + .1f;
            dodgeCooldown = .68f;
        }

        public void Tick(float dt,float dx,float dz)
        {
            if (StageNow == Stage.Lost || StageNow == Stage.Won) return;
            float step = dt * (Evasion > 0 ? 9 : 4.5f) / Math.Max(1,Length(dx,dz));
            bool fight = StageNow == Stage.Fight;
            float end = StageNow == Stage.Forest ? 14 : StageNow == Stage.Hill ? 23 : 32;
            X = Limit(X + dx*step, -7,7);
            Z = Limit(Z + dz*step, fight ? 30 : 0, fight ? 44 : end);
            if (StageNow == Stage.Notice && Reflection == null && Math.Abs(Z-noticeZ)>1.5f)
                Reflection = Z < noticeZ ? "这会儿回去，倒叫那厮笑话。" : "笑话。走都走到这儿了。";
            if (!fight && Z>11 && Z<17) X = Math.Min(X,2);
            if (!fight && Z>21 && Z<24) X = Math.Max(X,-.65f);
            if (!fight && Z>27 && Z<31) X = Math.Min(X,1);
            if (fight && Distance < 1 && Distance > .001f)
            {
                float scale = 1/Distance;
                X = Limit(TigerX + (X-TigerX)*scale,-7,7);
                Z = Limit(TigerZ + (Z-TigerZ)*scale,30,44);
            }
            if (!fight) return;
            Timer -= dt;
            Swing = Math.Max(0,Swing-dt);
            Evasion = Math.Max(0,Evasion-dt);
            dodgeCooldown -= dt;
            if (phase == 0)
            {
                float distance = Distance;
                if (distance > (Move == 0 ? 6 : 2.1f))
                {
                    float factor = Math.Min(1,dt*6/distance);
                    TigerX += (X-TigerX)*factor;
                    TigerZ += (Z-TigerZ)*factor;
                    return;
                }
                phase = 1;
                Timer = Move == 0 ? .8f : Move == 1 ? .55f : .7f;
                aimX = X;
                aimZ = Z;
            }
            else if (Warning && Timer <= 0)
            {
                phase = 2;
                Timer = .14f;
            }
            else if (Lunging)
            {
                float distance = Length(aimX-TigerX,aimZ-TigerZ);
                if (Move == 0 && distance > 1.25f)
                {
                    float factor = Math.Min(dt*45,distance-1.25f)/distance;
                    TigerX += (aimX-TigerX)*factor;
                    TigerZ += (aimZ-TigerZ)*factor;
                }
                if (Timer > 0) return;
                float reach = Move == 2 ? 3.3f : 2.45f;
                if (Evasion <= 0 && Distance <= reach)
                    Health = Math.Max(0,Health-(int)((Move == 0 ? 34 : 23)*Risk));
                if (Health == 0) StageNow = Stage.Lost;
                phase = 3;
                Timer = Move == 0 ? 1.15f : .8f;
            }
            else if (phase == 3 && Timer <= 0)
            {
                Move = (Move+1)%3;
                phase = 0;
            }
        }
    }
}
