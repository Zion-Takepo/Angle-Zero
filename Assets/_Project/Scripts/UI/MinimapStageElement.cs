using System.Collections.Generic;
using UnityEngine;

namespace AngleZero.UI
{
    /// <summary>
    /// Marks a world object as static stage information for the minimap. Wall prefabs carry this
    /// component so current test walls and future map-builder instances share the same display
    /// responsibility without MinimapUI querying combatants or hard-coding scene object names.
    /// Each enabled renderer is exposed as an independent part, preserving a destructible wall's
    /// visible center gap instead of collapsing it to one outer bounds rectangle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MinimapStageElement : MonoBehaviour
    {
        [SerializeField] private Renderer[] geometryRenderers;

        private Renderer[] GeometryRenderers
        {
            get
            {
                if (geometryRenderers == null || geometryRenderers.Length == 0)
                    geometryRenderers = GetComponentsInChildren<Renderer>(true);
                return geometryRenderers;
            }
        }

        public void CollectVisibleRenderers(List<Renderer> results)
        {
            if (results == null)
                return;

            foreach (Renderer geometryRenderer in GeometryRenderers)
            {
                if (geometryRenderer != null &&
                    geometryRenderer.enabled &&
                    geometryRenderer.gameObject.activeInHierarchy)
                {
                    results.Add(geometryRenderer);
                }
            }
        }
    }
}
