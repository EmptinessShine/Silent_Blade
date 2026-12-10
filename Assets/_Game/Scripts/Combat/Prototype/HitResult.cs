namespace SilentBlade.Combat.Prototype
{
    public readonly struct HitResult
    {
        public int DamageApplied { get; }
        public bool Killed { get; }
        public bool WasApplied => DamageApplied > 0;

        public HitResult(int damageApplied, bool killed)
        {
            DamageApplied = damageApplied;
            Killed = killed;
        }
    }
}
