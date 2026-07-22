using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>
    /// §18 HUD DoD: minimap markers track world positions, scaled and clamped to the panel.
    /// This is explicitly a placeholder (linear projection of tracked transforms), not a
    /// rendered top-down camera view.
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

        private static (MinimapUI ui, RectTransform panel, Transform tracked, RectTransform marker) MakeUi(float worldExtent = 25f)
        {
            var ui = new GameObject("Minimap").AddComponent<MinimapUI>();
            var panel = MakeRect("Panel", new Vector2(200f, 200f));
            var trackedGo = new GameObject("Tracked");
            var marker = MakeRect("Marker", new Vector2(10f, 10f));

            SetField(ui, "mapPanel", panel);
            SetField(ui, "trackedTransforms", new[] { trackedGo.transform });
            SetField(ui, "markers", new[] { marker });
            SetField(ui, "worldExtentMeters", worldExtent);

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
        public void TargetHalfwayToWorldExtent_MapsHalfwayToPanelEdge()
        {
            var (ui, _, tracked, marker) = MakeUi(worldExtent: 25f);
            tracked.position = new Vector3(12.5f, 0f, 0f); // half of 25m extent

            ui.Tick();

            Assert.That(marker.anchoredPosition.x, Is.EqualTo(50f).Within(0.01f)); // half of panel's 100 half-width
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void TargetBeyondWorldExtent_ClampsToPanelEdge_InsteadOfOverflowing()
        {
            var (ui, _, tracked, marker) = MakeUi(worldExtent: 25f);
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
            SetField(ui, "trackedTransforms", new[] { trackedGo.transform });
            SetField(ui, "markers", new[] { marker });

            Assert.DoesNotThrow(() => ui.Tick());
        }
    }
}
