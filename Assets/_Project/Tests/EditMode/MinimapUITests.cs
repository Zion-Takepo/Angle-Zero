using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Map;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 19: the local Player is projected through the shared launch-map definition.
    /// </summary>
    public class MinimapUITests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(MinimapUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static RectTransform MakeRect(string name, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            return rect;
        }

        private static (MinimapUI ui, RectTransform panel, Transform tracked, RectTransform marker) MakeUi()
        {
            var ui = new GameObject("Minimap").AddComponent<MinimapUI>();
            var panel = MakeRect("Panel", new Vector2(200f, 200f));
            var trackedGo = new GameObject("Tracked");
            var marker = MakeRect("Marker", new Vector2(10f, 10f));
            var stageRoot = MakeRect("StageGeometry", new Vector2(200f, 200f));

            SetField(ui, "mapPanel", panel);
            SetField(ui, "playerTransform", trackedGo.transform);
            SetField(ui, "playerMarker", marker);
            SetField(ui, "stageGeometryRoot", stageRoot);

            return (ui, panel, trackedGo.transform, marker);
        }

        [Test]
        public void TargetAtWorldOrigin_MapsToPanelCenter()
        {
            var (ui, _, tracked, marker) = MakeUi();
            tracked.position = Vector3.zero;

            ui.Tick();

            Assert.That(marker.anchoredPosition, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void LaunchMapHalfExtent_MapsToPanelEdge()
        {
            var (ui, _, tracked, marker) = MakeUi();
            tracked.position = new Vector3(MapLayoutCatalog.LaunchMap.MaximumX, 0f, 0f);

            ui.Tick();

            Assert.That(marker.anchoredPosition.x, Is.EqualTo(100f).Within(0.01f));
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void TargetBeyondWorldExtent_ClampsToPanelEdge_InsteadOfOverflowing()
        {
            var (ui, _, tracked, marker) = MakeUi();
            tracked.position = new Vector3(500f, -500f, 0f); // far outside the mapped world extent

            ui.Tick();

            Assert.That(marker.anchoredPosition.x, Is.EqualTo(100f).Within(0.01f));
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(-100f).Within(0.01f));
        }

        [Test]
        public void MissingPanel_DoesNotThrow()
        {
            var ui = new GameObject("Minimap").AddComponent<MinimapUI>();
            var trackedGo = new GameObject("Tracked");
            var marker = MakeRect("Marker", new Vector2(10f, 10f));
            SetField(ui, "playerTransform", trackedGo.transform);
            SetField(ui, "playerMarker", marker);

            Assert.DoesNotThrow(() => ui.Tick());
        }

        [Test]
        public void ProjectionUsesLaunchMapCatalogEdges()
        {
            var (ui, panel, _, _) = MakeUi();
            var layout = MapLayoutCatalog.LaunchMap;
            Vector2 halfPanel = panel.rect.size * 0.5f;

            Assert.That(
                ui.ProjectWorldToMap(new Vector2(layout.MinimumX, layout.MinimumY)),
                Is.EqualTo(-halfPanel));
            Assert.That(
                ui.ProjectWorldToMap(new Vector2(layout.MaximumX, layout.MaximumY)),
                Is.EqualTo(halfPanel));
        }
    }
}
