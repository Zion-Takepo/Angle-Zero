using UnityEngine;
using AngleZero.Map;
using AngleZero.Player;

namespace AngleZero.Vision
{
    /// <summary>
    /// Darkens everything outside the hybrid vision shape (spec §5.2's "dark ~ semi-transparent
    /// overlay" from §5.2's last bullet). Implemented as a CPU-computed Texture2D rather than a
    /// stencil-masked shader: cheap at prototype resolution, and its pixels can be read back
    /// directly in automated tests without needing a live Editor session to eyeball the result.
    ///
    /// Fix (マップ端でFog of Warが破綻する): the overlay quad used to recenter on the viewer every
    /// frame, sized only just past farRange (worldSize 32m for a 15m far range). That's enough to
    /// darken everything within vision-shape distance of the viewer, but the quad itself stops
    /// existing beyond half its own width from the viewer -- so on this 44m map, whenever the
    /// viewer wasn't near dead center (i.e. almost always), the far side of the map fell entirely
    /// outside the quad and rendered with no overlay at all: fully bright, not hidden, regardless
    /// of actual visibility. The overlay is now fixed over the whole map (via
    /// MapLayoutCatalog.LaunchMap, the same single source of truth Minimap/Step12_4+ use) instead
    /// of following the viewer, so it always covers every point on the map. Per-pixel visibility
    /// still uses the live viewer position/facing (see RefreshNow), so the near-circle/far-cone
    /// shape and Drone spotlight behavior are unaffected -- only the quad's own placement changed.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FogOfWarRenderer : MonoBehaviour
    {
        [SerializeField] private Transform viewer;
        [SerializeField] private DroneOperator droneOperator;
        [SerializeField] private float nearRadius = 4f;
        [SerializeField] private float farConeHalfAngleDegrees = 50f;
        [SerializeField] private float farRange = 15f;
        [SerializeField] private LayerMask obstructionMask;
        [SerializeField] private int resolution = 64;
        [SerializeField] private float worldSize = 32f;

        private MapLayoutDefinition Layout => MapLayoutCatalog.LaunchMap;
        [SerializeField] private Color hiddenColor = new Color(0f, 0f, 0f, 0.85f);
        [SerializeField] private Color visibleColor = new Color(0f, 0f, 0f, 0f);

        private Texture2D texture;
        private SpriteRenderer spriteRenderer;
        private Vector2 lastOrigin;
        private float lastStep;

        // Phase 3 Step 3-7: runtime-only (see CameraFollow.spectateTarget's own doc for why).
        // Non-null takes priority over even Drone vision -- a dead Player can never be operating
        // the Drone (DroneOperator's own Health.IsDead guards already force-stop it), so the two
        // never actually compete, but spectating still wins the ordering on principle.
        private Transform spectateViewer;

        public void SetSpectateViewer(Transform viewer)
        {
            spectateViewer = viewer;
        }

        public Texture2D FogTexture => texture;
        public bool IsDroneVisionActive =>
            droneOperator != null &&
            droneOperator.IsOperatingDrone &&
            droneOperator.ActiveDrone != null;
        public float ActiveVisionRadius =>
            IsDroneVisionActive ? droneOperator.ActiveDrone.DetectionRadius : nearRadius;

        private void EnsureTexture()
        {
            if (texture != null)
                return;

            texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, resolution, resolution),
                new Vector2(0.5f, 0.5f),
                resolution / worldSize);
            spriteRenderer.sortingOrder = 100;
        }

        private void Update()
        {
            RefreshNow();
        }

        public void RefreshNow()
        {
            bool droneVisionActive = IsDroneVisionActive;
            Transform activeViewer =
                spectateViewer != null ? spectateViewer :
                droneVisionActive ? droneOperator.ActiveDroneTransform :
                viewer;
            if (activeViewer == null)
                return;

            EnsureTexture();

            Vector2 viewerPos = activeViewer.position;
            Vector2 aimDirection = activeViewer.right;

            // Fixed over the map's own center/extent, not the viewer -- see class remarks.
            Vector2 overlayCenter = Layout.Center;
            transform.position = new Vector3(overlayCenter.x, overlayCenter.y, transform.position.z);

            lastOrigin = overlayCenter - new Vector2(worldSize, worldSize) * 0.5f;
            lastStep = worldSize / resolution;

            var pixels = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    Vector2 worldPos = PixelCenterToWorld(x, y);
                    bool visible = droneVisionActive
                        ? VisionShape.IsPointVisible(
                            viewerPos,
                            aimDirection,
                            worldPos,
                            ActiveVisionRadius,
                            0f,
                            0f,
                            obstructionMask)
                        : VisionShape.IsPointVisible(
                            viewerPos,
                            aimDirection,
                            worldPos,
                            nearRadius,
                            farConeHalfAngleDegrees,
                            farRange,
                            obstructionMask);
                    pixels[y * resolution + x] = visible ? visibleColor : hiddenColor;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
        }

        private Vector2 PixelCenterToWorld(int x, int y)
        {
            return lastOrigin + new Vector2((x + 0.5f) * lastStep, (y + 0.5f) * lastStep);
        }

        /// <summary>Reads back the fog color at a world position, using the same mapping RefreshNow
        /// just used to write the texture. Intended for tests; a null result means out of bounds.</summary>
        public Color? SampleWorldPosition(Vector2 worldPos)
        {
            if (texture == null)
                return null;

            Vector2 local = (worldPos - lastOrigin) / lastStep;
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y);
            if (x < 0 || y < 0 || x >= resolution || y >= resolution)
                return null;

            return texture.GetPixel(x, y);
        }
    }
}
