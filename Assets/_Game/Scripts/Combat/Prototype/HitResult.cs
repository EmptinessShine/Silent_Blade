namespace SilentBlade.Combat.Prototype
{
    public readonly struct HitResult
    {
        public int DamageApplied { get; }
        public bool Killed { get; }
        public bool WasBlocked { get; }
        public bool WasApplied => DamageApplied > 0;

        public HitResult(int damageApplied, bool killed)
            : this(damageApplied, killed, false)
        {
        }

        public HitResult(int damageApplied, bool killed, bool wasBlocked)
        {
            DamageApplied = damageApplied;
            Killed = killed;
            WasBlocked = wasBlocked;
        }
    }
}
