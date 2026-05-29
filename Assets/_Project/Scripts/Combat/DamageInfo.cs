using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// Immutable description of a single damage event. Passed by <c>in</c> reference so it stays
    /// allocation-free on the hot path (a weapon may raise many of these per second).
    /// </summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 HitPoint;
        public readonly Vector3 HitNormal;
        public readonly Vector3 Direction;
        public readonly GameObject Source;

        public DamageInfo(float amount, Vector3 hitPoint, Vector3 hitNormal, Vector3 direction, GameObject source)
        {
            Amount = amount;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Direction = direction;
            Source = source;
        }
    }
}
