using System;
using UnityEngine;

namespace AngleZero.Objective
{
    /// <summary>
    /// The armed, ticking bomb (spec §7.2/§7.5): once planted it counts down to detonation
    /// unless defused first. The spec gives the plant/defuse *action* duration (7-10s) but no
    /// explicit post-plant fuse length, so <see cref="fuseDuration"/> is a placeholder in that
    /// same spirit -- shorter than the round's 150s main phase so planting still creates
    /// meaningful time pressure, per genre convention (R6S/CS-style).
    /// </summary>
    public class Bomb : MonoBehaviour
    {
        [SerializeField] private float fuseDuration = 30f;

        private float remaining;
        private bool resolved;

        public bool IsResolved => resolved;
        public bool Exploded { get; private set; }
        public bool WasDefused { get; private set; }
        public float RemainingFuse => remaining;

        public event Action OnExploded;
        public event Action OnDefused;

        public void Arm()
        {
            remaining = fuseDuration;
            resolved = false;
            Exploded = false;
            WasDefused = false;
        }

        /// <summary>Phase 3 Step 3-5: the real-play entry point, taking the fuse length explicitly
        /// rather than relying on <see cref="fuseDuration"/>'s own inspector-configured default
        /// (30s, a Step 3-4 placeholder never meant to be the formal value). Phase3BombController
        /// always calls this with <c>Phase3RoundSettingsCatalog.Default.BombDuration</c> (35s) on
        /// plant completion -- <see cref="fuseDuration"/> stays only as the parameterless
        /// <see cref="Arm()"/>'s own default, which existing prototype-only rigs (BombDefuserTests)
        /// still use in isolation.</summary>
        public void Arm(float duration)
        {
            fuseDuration = duration;
            Arm();
        }

        public void Tick(float deltaTime)
        {
            if (resolved)
                return;

            remaining = Mathf.Max(0f, remaining - deltaTime);
            if (remaining <= 0f)
                Detonate();
        }

        private void Detonate()
        {
            resolved = true;
            Exploded = true;
            OnExploded?.Invoke();
        }

        public bool TryDefuse()
        {
            if (resolved)
                return false;

            resolved = true;
            WasDefused = true;
            OnDefused?.Invoke();
            return true;
        }
    }
}
