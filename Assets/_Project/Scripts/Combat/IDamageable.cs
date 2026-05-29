namespace MyShooter.Combat
{
    /// <summary>
    /// Anything that can receive damage — players, AI, destructible props. Weapons and other
    /// damage sources depend only on this interface, never on a concrete <see cref="Health"/>,
    /// so combat stays decoupled from how a given entity tracks its hit points.
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(in DamageInfo info);
    }
}
