using System;

namespace Xingzhe.Presentation
{
    public enum CombatSound { None, Ring, Clapper, Shatter, Gulp, Launch, Impact }

    /// <summary>Short, deterministic mono sound effects. Silence for cues with no assigned sound.</summary>
    public static class CombatSoundBank
    {
        public const int SampleRate = 24000;

        public static CombatSound Map(CombatCueType cue)
        {
            switch (cue)
            {
                case CombatCueType.Parry:
                case CombatCueType.FeintCounter: return CombatSound.Ring;
                case CombatCueType.DangerWarning: return CombatSound.Clapper;
                case CombatCueType.JarSmashed:
                case CombatCueType.VatBroken: return CombatSound.Shatter;
                case CombatCueType.Drink: return CombatSound.Gulp;
                case CombatCueType.SecondKick:
                case CombatCueType.FinalExecution: return CombatSound.Launch;
                case CombatCueType.HeavyHit:
                case CombatCueType.FirstKick:
                case CombatCueType.PillarStun:
                case CombatCueType.Execution: return CombatSound.Impact;
                default: return CombatSound.None;
            }
        }

        public static float[] Render(CombatSound sound)
        {
            if (sound == CombatSound.None)
                return Array.Empty<float>();
            var noise = new Random(73);
            var samples = new float[SampleRate * 2 / 5];
            double previous = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / SampleRate;
                double n = 2 * noise.NextDouble() - 1;
                double value;
                switch (sound)
                {
                    case CombatSound.Ring:
                        value = (0.6 * Tone(1810, t) + 0.3 * Tone(2977, t)) * Math.Exp(-10 * t);
                        break;
                    case CombatSound.Clapper:
                        double beat = t % 0.14;
                        value = (0.65 * Tone(813, beat) + 0.25 * n) * Math.Exp(-55 * beat);
                        break;
                    case CombatSound.Shatter:
                        value = (0.32 * (n - previous) + 0.28 * Tone(3211, t)) * Math.Exp(-8 * t);
                        break;
                    case CombatSound.Gulp:
                        double bubble = t % 0.18;
                        value = 0.72 * Tone(135 + 800 * bubble, bubble) * Math.Sin(Math.PI * bubble / 0.18);
                        break;
                    case CombatSound.Launch:
                        value = (0.5 * Tone(265 - 260 * t, t) + 0.4 * n) * Math.Exp(-7 * t);
                        break;
                    case CombatSound.Impact:
                        value = (0.75 * Tone(100, t) + 0.2 * n) * Math.Exp(-22 * t);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(sound));
                }

                // Short attack and release ramps avoid clicks at the clip boundaries.
                double gain = Math.Min(1d, Math.Min(i / 24d, (samples.Length - 1 - i) / 240d));
                samples[i] = (float)(value * gain);
                previous = n;
            }
            return samples;
        }

        private static double Tone(double hz, double t) => Math.Sin(2 * Math.PI * hz * t);
    }
}
