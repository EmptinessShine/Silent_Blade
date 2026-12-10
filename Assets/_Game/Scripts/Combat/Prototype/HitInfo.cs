namespace SilentBlade.Combat.Prototype
{
    public readonly struct HitInfo
    {
        public int Damage { get; }
        public ICombatTarget Source { get; }

        public HitInfo(int damage)
            : this(damage, null)
        {
        }

        public HitInfo(int damage, ICombatTarget source)
        {
            Damage = damage;
            Source = source;
        }
    }
}
