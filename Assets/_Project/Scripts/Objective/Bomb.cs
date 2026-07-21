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
