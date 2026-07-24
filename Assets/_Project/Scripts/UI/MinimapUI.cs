using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using AngleZero.Map;

namespace AngleZero.UI
{
    /// <summary>
    /// Fix 19 minimap: permanently displays only the local Player and static stage information.
    /// World coordinates are projected through MapLayoutCatalog.LaunchMap, so camera movement and
    /// Drone operation cannot alter map coordinates and the 44m x 44m launch-map size has no
    /// duplicate serialized constant here.
    /// </summary>
    public class MinimapUI : MonoBehaviour
    {
        [SerializeField] private RectTransform mapPanel;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private RectTransform playerMarker;
        [SerializeField] private RectTransform stageGeometryRoot;
        [SerializeField] private Color stageColor = new Color(0.7f, 0.72f, 0.76f, 0.9f);

        private sealed class StageMarkerBinding
        {
            public Renderer Source;
            public RectTransform Marker;
        }

        private readonly List<StageMarkerBinding> stageMarkers = new();
        private readonly List<Renderer> rendererBuffer = new();

        private MapLayoutDefinition Layout => MapLayoutCatalog.LaunchMap;

        private void Start()
        {
            RefreshStageSources();
            Tick();
        }

        private void Update()
        {
            Tick();
        }

        /// <summary>Rebuilds the static-stage bindings after scene/map generation.</summary>
        public void RefreshStageSources()
        {
            ClearStageMarkers();
            if (stageGeometryRoot == null)
                return;

            var elements = FindObjectsByType<MinimapStageElement>(FindObjectsInactive.Exclude);

            foreach (MinimapStageElement element in elements)
            {
                rendererBuffer.Clear();
                element.CollectVisibleRenderers(rendererBuffer);
                for (int partIndex = 0; partIndex < rendererBuffer.Count; partIndex++)
                {
                    Renderer source = rendererBuffer[partIndex];
                    var markerObject = new GameObject(
                        $"StageElement_{element.GetEntityId()}_{partIndex}",
                        typeof(RectTransform),
                        typeof(Image));
                    markerObject.transform.SetParent(stageGeometryRoot, false);

                    var marker = markerObject.GetComponent<RectTransform>();
                    marker.anchorMin = new Vector2(0.5f, 0.5f);
                    marker.anchorMax = new Vector2(0.5f, 0.5f);
                    marker.pivot = new Vector2(0.5f, 0.5f);

                    var image = markerObject.GetComponent<Image>();
                    image.color = stageColor;
                    image.raycastTarget = false;

                    stageMarkers.Add(new StageMarkerBinding
                    {
                        Source = source,
                        Marker = marker,
                    });
                }
            }
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (mapPanel == null)
                return;

            if (playerTransform != null && playerMarker != null)
                playerMarker.anchoredPosition = ProjectWorldToMap(playerTransform.position);

            Vector2 pixelsPerMeter = new Vector2(
                mapPanel.rect.width / Layout.Width,
                mapPanel.rect.height / Layout.Height);

            foreach (StageMarkerBinding binding in stageMarkers)
            {
                if (binding.Source == null || binding.Marker == null)
                    continue;

                Bounds bounds = binding.Source.bounds;
                binding.Marker.anchoredPosition = ProjectWorldToMap(bounds.center);
                binding.Marker.sizeDelta = new Vector2(
                    Mathf.Max(1f, bounds.size.x * pixelsPerMeter.x),
                    Mathf.Max(1f, bounds.size.y * pixelsPerMeter.y));
            }
        }

        public Vector2 ProjectWorldToMap(Vector2 worldPosition)
        {
            if (mapPanel == null)
                return Vector2.zero;

            Vector2 normalized = new Vector2(
                Mathf.InverseLerp(Layout.MinimumX, Layout.MaximumX, worldPosition.x),
                Mathf.InverseLerp(Layout.MinimumY, Layout.MaximumY, worldPosition.y));
            normalized = new Vector2(
                Mathf.Clamp01(normalized.x),
                Mathf.Clamp01(normalized.y));

            return Vector2.Scale(normalized - Vector2.one * 0.5f, mapPanel.rect.size);
        }

        private void ClearStageMarkers()
        {
            stageMarkers.Clear();
            if (stageGeometryRoot == null)
                return;

            for (int i = stageGeometryRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = stageGeometryRoot.GetChild(i);
                if (Application.isPlaying)
                {
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    Destroy(child.gameObject);
                }
                else
                    DestroyImmediate(child.gameObject);
            }
        }
    }
}
