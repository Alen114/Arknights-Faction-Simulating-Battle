using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class ProjectileState
    {
        public const float DefaultSingleHitRadius = 0.68f;
        public const float DirectAimHeight = 1.15f;
        public const float DefaultArtillerySplashRadius = 1.45f;

        private readonly float _duration;
        private float _elapsed;

        internal BattleUnitState Source;
        internal float NeuralPerHit;
        public bool CarriesNeuralDamage => NeuralPerHit > 0f;
        public int SourceUnitId { get; internal set; }
        public string SourceDefinitionId { get; internal set; }
        public bool AppliesFracture => Fracture != null;
        internal SkullParameters Fracture { get; set; }
        public bool IsBloodShot { get; internal set; }
        public bool IsExecution { get; internal set; }
        public bool IsSponsorShot { get; internal set; }
        public int ProjectileId { get; }
        public FactionSide Side { get; }
        public float StartX { get; }
        public float X { get; private set; }
        public float TargetX { get; private set; }
        public float StartYOffset { get; }
        public float EndYOffset { get; }
        public float VisualYOffset { get; private set; }
        public float ArcHeight { get; }
        public float FlightProgress { get; private set; }
        public float FlightAngleDeg { get; private set; }
        public float Speed { get; }
        public float Damage { get; }
        public float KnockbackForce { get; }
        public float HitRadius { get; }
        public float SplashRadius { get; }
        public int TargetUnitId { get; }
        public bool TargetsBase { get; }
        public bool IsTowerArtsShot { get; }
        public bool IsHoming { get; }
        public ProjectileVisualKind VisualKind { get; }
        public bool IsAlive { get; private set; } = true;
        public int Direction => Side == FactionSide.Left ? 1 : -1;

        public ProjectileState(
            int id,
            FactionSide side,
            float startX,
            float targetX,
            float startYOffset,
            float endYOffset,
            float speed,
            float damage,
            float knockbackForce,
            int targetUnitId,
            bool targetsBase,
            bool isTowerArtsShot = false,
            bool isHoming = false,
            float arcHeight = 0f,
            ProjectileVisualKind visualKind = ProjectileVisualKind.CrossbowBolt,
            float hitRadius = DefaultSingleHitRadius,
            float splashRadius = 0f)
        {
            ProjectileId = id;
            Side = side;
            StartX = startX;
            X = startX;
            TargetX = targetX;
            StartYOffset = startYOffset;
            EndYOffset = endYOffset;
            VisualYOffset = startYOffset;
            Speed = Mathf.Max(0.5f, speed);
            Damage = damage;
            KnockbackForce = knockbackForce;
            TargetUnitId = targetUnitId;
            TargetsBase = targetsBase;
            IsTowerArtsShot = isTowerArtsShot;
            IsHoming = isHoming;
            ArcHeight = isHoming ? 0f : Mathf.Max(0f, arcHeight);
            VisualKind = visualKind;
            HitRadius = Mathf.Max(0.15f, hitRadius);
            SplashRadius = Mathf.Max(0f, splashRadius);

            float horizDist = Mathf.Abs(targetX - startX);
            _duration = Mathf.Max(0.12f, horizDist / Speed);
            _elapsed = 0f;
            FlightProgress = 0f;
            FlightAngleDeg = ComputeTangentAngleDeg(0f);
        }

        public bool Advance(float dt, float? liveHomingTargetX = null)
        {
            if (!IsAlive) return false;

            if (IsHoming)
            {
                if (liveHomingTargetX.HasValue)
                {
                    TargetX = liveHomingTargetX.Value;
                }

                float dx = TargetX - X;
                float dist = Mathf.Abs(dx);
                float step = Speed * dt;
                float totalSpan = Mathf.Max(0.01f, Mathf.Abs(TargetX - StartX));
                if (step >= dist)
                {
                    X = TargetX;
                    VisualYOffset = EndYOffset;
                    FlightProgress = 1f;
                    FlightAngleDeg = Mathf.Atan2(EndYOffset - StartYOffset, TargetX - StartX) * Mathf.Rad2Deg;
                    IsAlive = false;
                    return true;
                }

                X += Mathf.Sign(dx) * step;
                FlightProgress = Mathf.Clamp01(Mathf.Abs(X - StartX) / totalSpan);
                VisualYOffset = Mathf.Lerp(StartYOffset, EndYOffset, FlightProgress);
                FlightAngleDeg = Mathf.Atan2(EndYOffset - VisualYOffset, TargetX - X) * Mathf.Rad2Deg;
                return false;
            }

            _elapsed += dt;
            float u = Mathf.Clamp01(_elapsed / _duration);
            FlightProgress = u;
            X = Mathf.Lerp(StartX, TargetX, u);
            float baselineY = Mathf.Lerp(StartYOffset, EndYOffset, u);
            float parabolaY = 4f * ArcHeight * u * (1f - u);
            VisualYOffset = baselineY + parabolaY;
            FlightAngleDeg = ComputeTangentAngleDeg(u);

            if (u >= 1f)
            {
                IsAlive = false;
                return true;
            }

            return false;
        }

        internal void StopAt(float fraction, float previousProgress, float previousX, float previousY)
        {
            FlightProgress = Mathf.Lerp(previousProgress, FlightProgress, fraction);
            X = Mathf.Lerp(previousX, X, fraction);
            VisualYOffset = Mathf.Lerp(previousY, VisualYOffset, fraction);
            if (!IsHoming)
            {
                float u = FlightProgress;
                VisualYOffset = Mathf.Lerp(StartYOffset, EndYOffset, u) + 4f * ArcHeight * u * (1f - u);
                FlightAngleDeg = ComputeTangentAngleDeg(u);
            }
            IsAlive = false;
        }

        private float ComputeTangentAngleDeg(float u)
        {
            float dx = TargetX - StartX;
            if (Mathf.Abs(dx) < 0.001f)
            {
                dx = Direction * 0.001f;
            }
            float vx = dx / _duration;
            float vy = (EndYOffset - StartYOffset) / _duration + (4f * ArcHeight * (1f - 2f * u)) / _duration;
            return Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;
        }
    }
}
