using UnityEngine;

namespace AngleZero.UI
{
    /// <summary>
    /// §18 HUD: minimap placeholder. Explicitly not a rendered top-down camera view (out of
    /// scope for a "simple" placeholder) -- linearly projects each tracked world transform's XY
    /// position onto the minimap panel's rect, clamped to its bounds, and moves a marker there.
    /// trackedTransforms[i] maps to markers[i].
    /// </summary>
    public class MinimapUI : MonoBehaviour
    {
        [SerializeField] private RectTransform mapPanel;
        [SerializeField] private Transform[] trackedTransforms;
        [SerializeField] private RectTransform[] markers;
        [SerializeField] private float worldExtentMeters = 25f;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (mapPanel == null || trackedTransforms == null || markers == null)
                return;

            Vector2 halfSize = mapPanel.rect.size * 0.5f;
            int count = Mathf.Min(trackedTransforms.Length, markers.Length);

            for (int i = 0; i < count; i++)
            {
                if (trackedTransforms[i] == null || markers[i] == null)
                    continue;

                Vector2 worldPos = trackedTransforms[i].position;
                Vector2 normalized = worldExtentMeters > 0f
                    ? new Vector2(
                        Mathf.Clamp(worldPos.x / worldExtentMeters, -1f, 1f),
                        Mathf.Clamp(worldPos.y / worldExtentMeters, -1f, 1f))
                    : Vector2.zero;

                markers[i].anchoredPosition = normalized * halfSize;
            }
        }
    }
}
