using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Accuracy cone per spec §3.3/§3.4: movement and continuous fire each widen the cone
    /// and their contributions add together, capped at the weapon's full-move half-angle.
    /// The cone only recovers (-10 deg/s) while stationary and not firing.
    /// </summary>
    public class AccuracyCone
    {
        private const float FireBonusPerShotDegrees = 2f;
        private const float RecoveryDegreesPerSecond = 10f;

        private readonly float staticHalfAngle;
        private readonly float fullMoveHalfAngle;
        private float lastMoveSpeedFraction;

        public float FireBonusDegrees { get; private set; }
        public float CurrentHalfAngleDegrees { get; private set; }

        public AccuracyCone(float staticHalfAngle, float fullMoveHalfAngle)
        {
            this.staticHalfAngle = staticHalfAngle;
            this.fullMoveHalfAngle = fullMoveHalfAngle;
            CurrentHalfAngleDegrees = staticHalfAngle;
        }

        public void RegisterShot()
        {
            FireBonusDegrees += FireBonusPerShotDegrees;
            Recompute(lastMoveSpeedFraction);
        }

        public void Tick(float moveSpeedFraction, bool isTriggerHeld, float deltaTime)
        {
            moveSpeedFraction = Mathf.Clamp01(moveSpeedFraction);
            lastMoveSpeedFraction = moveSpeedFraction;

            bool stationaryAndIdle = moveSpeedFraction <= 0f && !isTriggerHeld;
            if (stationaryAndIdle)
                FireBonusDegrees = Mathf.Max(0f, FireBonusDegrees - RecoveryDegreesPerSecond * deltaTime);

            Recompute(moveSpeedFraction);
        }

        private void Recompute(float moveSpeedFraction)
        {
            float moveRange = fullMoveHalfAngle - staticHalfAngle;
            float baseFromMovement = staticHalfAngle + moveRange * moveSpeedFraction;
            CurrentHalfAngleDegrees = Mathf.Min(fullMoveHalfAngle, baseFromMovement + FireBonusDegrees);
        }
    }
}
