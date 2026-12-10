using UnityEngine;

namespace SilentBlade.Combat.Prototype
{
    public interface ICombatTarget
    {
        bool IsAlive { get; }
        Vector2 Position { get; }
        int FacingDirection { get; }

        HitResult ReceiveHit(HitInfo hit);
    }
}
