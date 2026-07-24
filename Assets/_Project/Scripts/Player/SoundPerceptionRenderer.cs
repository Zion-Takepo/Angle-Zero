using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;

namespace AngleZero.Player
{
    /// <summary>
    /// Spec §19: a translucent circle centered on the player showing how far its own footsteps/
    /// gunfire carry (i.e. how far away an enemy could plausibly notice it by sound). Radius
    /// scales with the movement stick's current deflection (spec 3.4's same "how hard are you
    /// moving" input already used for the accuracy cone) and spikes for a short flat window after
    /// each shot fired, rather than a gradual accumulation like the cone -- a gunshot is a single
    /// loud event, not a rising pattern of noise.
    ///
    /// Purely a visual/logic layer: it does not feed into Bot detection (spec 6/BotAI's own sight
    /// -based detection is unchanged) -- this is player-facing feedback about their own noise
    /// footprint, matching the DoD's "visually confirm the radius changes" wording.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SoundPerceptionRenderer : MonoBehaviour
    {
        [SerializeField] private Transform viewer;
        [SerializeField] private InputReader input;
        [SerializeField] private WeaponController weapon;

        [SerializeField] private float minRadius = 3f;
        [SerializeField] private float maxRadius = 8f;
        [SerializeField] private float fireSpikeRadius = 12f;
        [SerializeField] private float fireBoostDurationSeconds = 1.5f;
        [SerializeField] private Color circleColor = new Color(1f, 1f, 1f, 0.12f);

        private SpriteRenderer spriteRenderer;
        private bool subscribedToWeapon;
        private float fireBoostRemaining;

        public float CurrentRadius { get; private set; }

        private void OnEnable()
        {
            EnsureSubscribed();
            ApplyColor();
        }

        private void OnDisable()
        {
            if (subscribedToWeapon && weapon != null)
                weapon.ShotFired -= OnShotFired;
            subscribedToWeapon = false;
        }

        private void EnsureSubscribed()
        {
            if (subscribedToWeapon || weapon == null)
                return;
            weapon.ShotFired += OnShotFired;
            subscribedToWeapon = true;
        }

        private void OnShotFired(Vector2 from, Vector2 to)
        {
            fireBoostRemaining = fireBoostDurationSeconds;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime)
        {
            EnsureSubscribed();
            fireBoostRemaining = Mathf.Max(0f, fireBoostRemaining - deltaTime);

            float moveFraction = input != null ? Mathf.Clamp01(input.MoveInput.magnitude) : 0f;
            float movementRadius = Mathf.Lerp(minRadius, maxRadius, moveFraction);
            CurrentRadius = fireBoostRemaining > 0f
                ? Mathf.Max(movementRadius, fireSpikeRadius)
                : movementRadius;

            ApplyVisual();
        }

        private void ApplyVisual()
        {
            spriteRenderer ??= GetComponent<SpriteRenderer>();
            if (viewer != null)
                transform.position = new Vector3(viewer.position.x, viewer.position.y, transform.position.z);

            Sprite sprite = spriteRenderer.sprite;
            if (sprite == null)
                return;

            float nativeDiameter = sprite.bounds.size.x;
            if (nativeDiameter <= 0f)
                return;

            float scale = (CurrentRadius * 2f) / nativeDiameter;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void ApplyColor()
        {
            spriteRenderer ??= GetComponent<SpriteRenderer>();
            spriteRenderer.color = circleColor;
        }
    }
}
