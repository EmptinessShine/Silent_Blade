namespace SilentBlade.Combat.Prototype
{
    /// <summary>Optional contact callback for a surviving target of an unblocked Enemy impact attack.</summary>
    public interface IEnemyImpactReceiver
    {
        // Direction is -1 or +1 away from source. The receiver owns physical displacement.
        void RequestEnemyImpact(ICombatTarget source, int direction);
    }
}
