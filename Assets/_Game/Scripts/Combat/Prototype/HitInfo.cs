namespace SilentBlade.Combat.Prototype
{
    public readonly struct HitInfo
    {
        public int Damage { get; }

        public HitInfo(int damage)
        {
            Damage = damage;
        }
    }
}
