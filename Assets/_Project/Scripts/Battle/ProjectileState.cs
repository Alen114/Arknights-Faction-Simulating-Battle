using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class ProjectileState
    {
        public int ProjectileId { get; }
        public FactionSide Side { get; }
        public float X { get; private set; }
        public float TargetX { get; }
        public float VisualYOffset { get; }
        public float Speed { get; }
        public float Damage { get; }
        public float KnockbackForce { get; }
        public int TargetUnitId { get; }
        public bool TargetsBase { get; }
        public bool IsTowerArtsShot { get; }
        public bool IsAlive { get; private set; } = true;
        public int Direction => Side == FactionSide.Left ? 1 : -1;

        public ProjectileState(
            int id,
            FactionSide side,
            float startX,
            float targetX,
            float visualYOffset,
            float speed,
            float damage,
            float knockbackForce,
            int targetUnitId,
            bool targetsBase,
            bool isTowerArtsShot = false)
        {
            ProjectileId = id;
            Side = side;
            X = startX;
            TargetX = targetX;
            VisualYOffset = visualYOffset;
            Speed = Mathf.Max(0.5f, speed);
            Damage = damage;
            KnockbackForce = knockbackForce;
            TargetUnitId = targetUnitId;
            TargetsBase = targetsBase;
            IsTowerArtsShot = isTowerArtsShot;
        }

        public bool Advance(float dt)
        {
            if (!IsAlive) return false;
            float step = Speed * dt;
            float dist = Mathf.Abs(TargetX - X);
            if (step >= dist)
            {
                X = TargetX;
                IsAlive = false;
                return true;
            }

            X += Mathf.Sign(TargetX - X) * step;
            return false;
        }
    }
}
