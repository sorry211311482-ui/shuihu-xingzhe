using UnityEngine;
using Xingzhe.Player;

namespace Xingzhe.Combat
{
    [CreateAssetMenu(fileName = "AttackData", menuName = "Xingzhe/Combat/Attack Data")]
    public sealed class AttackDataSO : ScriptableObject
    {
        public string id;
        public string displayName;
        [Min(0)] public int startupFrames;
        [Min(0)] public int activeFrames;
        [Min(0)] public int recoveryFrames;
        [Tooltip("First cancel frame measured from the start of the move.")]
        [Min(0)] public int cancelWindowFrame;
        [Min(0f)] public float damage;
        [Min(0f)] public float postureDamage;
        public float courageDelta;
        public float drunkDelta;
        public bool isUnblockable;
        public bool isParryable;
        [Min(0)] public int hitstopFrames;
        [Min(0f)] public float knockbackDistance;
        public bool hasLowPoise;
        [Tooltip("Minimum drunk tier required for this move's low poise.")]
        public DrunkTier lowPoiseMinTier;

        public bool HasLowPoiseAt(DrunkTier tier)
        {
            return hasLowPoise && (int)tier >= (int)lowPoiseMinTier;
        }
    }
}
