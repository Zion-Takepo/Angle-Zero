using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Draws a brief stretched-sprite flash from origin to end point each time the sibling
    /// WeaponController fires (spec §11 step 3 had no visual feedback for shots at all --
    /// players couldn't tell "I fired" apart from "nothing happened"). Uses a plain
    /// SpriteRenderer + a runtime-generated 1x1 white texture rather than a LineRenderer, so it
    /// renders through the exact same SpriteRenderer/default-material path already proven to work
    /// for every other placeholder in this URP 2D project (spec §10.2), instead of depending on a
    /// built-in shader lookup that was never otherwise exercised here.
    /// </summary>
    [RequireComponent(typeof(WeaponController))]
    public class TracerEffect : MonoBehaviour
    {
        [SerializeField] private float displaySeconds = 0.08f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.95f, 0.6f, 0.9f);
        [SerializeField] private float lineWidth = 0.03f;

        private static Sprite whitePixelSprite;

        private WeaponController weapon;
        private SpriteRenderer tracerRenderer;
        private float remainingSeconds;

        public bool IsTracerVisible => tracerRenderer != null && tracerRenderer.enabled;

        // Lazily subscribed rather than in Awake()/OnEnable()/Start(): none of Unity's magic
        // methods run outside Play Mode, so EditMode tests that instantiate this component
        // directly and drive it via Tick() need the subscription to happen on first access
        // instead (same reasoning as WeaponController's AccuracyCone / HealthComponent).
        private WeaponController Weapon
        {
            get
            {
                if (weapon == null)
                {
                    weapon = GetComponent<WeaponController>();
                    weapon.ShotFired += HandleShotFired;
                }
                return weapon;
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime)
        {
            _ = Weapon; // ensures the subscription above has been established

            if (tracerRenderer == null || !tracerRenderer.enabled)
                return;

            remainingSeconds -= deltaTime;
            if (remainingSeconds <= 0f)
                tracerRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (weapon != null)
                weapon.ShotFired -= HandleShotFired;
        }

        private void HandleShotFired(Vector2 origin, Vector2 endPoint)
        {
            if (tracerRenderer == null)
                tracerRenderer = BuildTracerRenderer();

            Vector2 delta = endPoint - origin;
            float length = delta.magnitude;
            if (length < 0.0001f)
            {
                tracerRenderer.enabled = false;
                return;
            }

            tracerRenderer.transform.position = origin + delta * 0.5f;
            tracerRenderer.transform.right = delta.normalized;
            tracerRenderer.transform.localScale = new Vector3(length, lineWidth, 1f);
            tracerRenderer.enabled = true;
            remainingSeconds = displaySeconds;
        }

        private SpriteRenderer BuildTracerRenderer()
        {
            var go = new GameObject("Tracer");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhitePixelSprite();
            sr.color = tracerColor;
            sr.sortingOrder = 10;
            return sr;
        }

        private static Sprite WhitePixelSprite()
        {
            if (whitePixelSprite == null)
            {
                var texture = new Texture2D(1, 1);
                texture.SetPixel(0, 0, Color.white);
                texture.Apply();
                whitePixelSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), pixelsPerUnit: 1f);
            }
            return whitePixelSprite;
        }
    }
}
