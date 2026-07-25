using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Map;
using AngleZero.Player;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 19 regression coverage: the minimap exposes only the local Player plus stage
    /// structure, and projects both from world space using the launch-map definition.
    /// </summary>
    public class Fix19MinimapInformationTests : InputTestFixture
    {
        public override void TearDown()
        {
            UnloadScene();
            base.TearDown();
        }

        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
        }

        [UnityTest]
        public IEnumerator TestA_OnlyPlayerAndStageInformationAreDisplayed()
        {
            yield return LoadScene();

            Transform minimap = GameObject.Find("Canvas").transform.Find("Minimap");
            Assert.That(minimap, Is.Not.Null);
            Assert.That(minimap.Find("PlayerMarker"), Is.Not.Null, "The local Player marker must exist.");
            Assert.That(minimap.Find("BotMarker"), Is.Null, "Bot/enemy positions must not be shown permanently.");
            Assert.That(minimap.Find("DroneMarker"), Is.Null, "Drone position must not be shown permanently.");
        }

        [UnityTest]
        public IEnumerator TestB_PlayerMarkerTracksWorldMovement_NotCameraMovement()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player").transform;
            var camera = Camera.main;
            var minimap = GameObject.Find("Canvas").transform.Find("Minimap");
            var ui = minimap.GetComponent<MinimapUI>();
            var marker = (RectTransform)minimap.Find("PlayerMarker");

            player.position = new Vector3(-4f, -3f, player.position.z);
            ui.Tick();
            Vector2 southWest = marker.anchoredPosition;

            player.position = new Vector3(4f, 3f, player.position.z);
            ui.Tick();
            Vector2 northEast = marker.anchoredPosition;
            Assert.That(northEast.x, Is.GreaterThan(southWest.x));
            Assert.That(northEast.y, Is.GreaterThan(southWest.y));

            camera.transform.position += new Vector3(100f, -100f, 0f);
            ui.Tick();
            Assert.That(marker.anchoredPosition.x, Is.EqualTo(northEast.x).Within(0.01f),
                "Camera movement must not alter the Player's map X coordinate.");
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(northEast.y).Within(0.01f),
                "Camera movement must not alter the Player's map Y coordinate.");

        }

        [UnityTest]
        public IEnumerator TestC_DroneOperationKeepsSelfMarkerOnPlayer()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var minimap = GameObject.Find("Canvas").transform.Find("Minimap");
            var ui = minimap.GetComponent<MinimapUI>();
            var marker = (RectTransform)minimap.Find("PlayerMarker");
            var droneOperator = player.GetComponent<DroneOperator>();

            ui.Tick();
            Vector2 playerMapPosition = marker.anchoredPosition;
            Assert.That(droneOperator.TryActivate(), Is.True);

            droneOperator.ActiveDroneTransform.position += new Vector3(8f, 8f, 0f);
            ui.Tick();

            Assert.That(marker.anchoredPosition.x, Is.EqualTo(playerMapPosition.x).Within(0.01f));
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(playerMapPosition.y).Within(0.01f));
            Assert.That(minimap.Find("DroneMarker"), Is.Null);

        }

        [UnityTest]
        public IEnumerator TestD_LaunchMapEdgesFillThePanel_WithoutDuplicateExtentConstant()
        {
            yield return LoadScene();

            var layout = MapLayoutCatalog.LaunchMap;
            var player = GameObject.Find("Player").transform;
            var minimap = GameObject.Find("Canvas").transform.Find("Minimap");
            var panel = (RectTransform)minimap;
            var marker = (RectTransform)minimap.Find("PlayerMarker");
            var ui = minimap.GetComponent<MinimapUI>();
            Vector2 halfPanel = panel.rect.size * 0.5f;

            player.position = new Vector3(layout.MinimumX, layout.MinimumY, player.position.z);
            ui.Tick();
            Assert.That(marker.anchoredPosition.x, Is.EqualTo(-halfPanel.x).Within(0.01f));
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(-halfPanel.y).Within(0.01f));

            player.position = new Vector3(layout.MaximumX, layout.MaximumY, player.position.z);
            ui.Tick();
            Assert.That(marker.anchoredPosition.x, Is.EqualTo(halfPanel.x).Within(0.01f));
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(halfPanel.y).Within(0.01f));

            FieldInfo duplicateExtent = typeof(MinimapUI).GetField(
                "worldExtentMeters", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(duplicateExtent, Is.Null,
                "Map dimensions must come from MapLayoutCatalog.LaunchMap, not a second serialized constant.");

        }

        [UnityTest]
        public IEnumerator TestE_ExistingTestWallsAreDisplayedAsStaticStageInformation()
        {
            yield return LoadScene();

            Transform minimap = GameObject.Find("Canvas").transform.Find("Minimap");
            var ui = minimap.GetComponent<MinimapUI>();
            Transform stageGeometry = minimap.Find("StageGeometry");
            Assert.That(stageGeometry, Is.Not.Null, "The minimap needs a dedicated static-stage layer.");

            var elements = Object.FindObjectsByType<MinimapStageElement>(FindObjectsInactive.Exclude);
            Assert.That(elements.Length, Is.GreaterThanOrEqualTo(2),
                "Wall and DestructibleWall prefab instances must opt into stage display.");

            int expectedPartCount = 0;
            var renderers = new List<Renderer>();
            foreach (MinimapStageElement element in elements)
            {
                renderers.Clear();
                element.CollectVisibleRenderers(renderers);
                for (int partIndex = 0; partIndex < renderers.Count; partIndex++)
                {
                    expectedPartCount++;
                    var marker = (RectTransform)stageGeometry.Find(
                        $"StageElement_{element.GetEntityId()}_{partIndex}");
                    Assert.That(marker, Is.Not.Null);

                    Vector2 expectedPosition = ui.ProjectWorldToMap(renderers[partIndex].bounds.center);
                    Assert.That(marker.anchoredPosition.x, Is.EqualTo(expectedPosition.x).Within(0.01f));
                    Assert.That(marker.anchoredPosition.y, Is.EqualTo(expectedPosition.y).Within(0.01f));
                }
            }

            Assert.That(stageGeometry.childCount, Is.EqualTo(expectedPartCount));
        }
    }
}
