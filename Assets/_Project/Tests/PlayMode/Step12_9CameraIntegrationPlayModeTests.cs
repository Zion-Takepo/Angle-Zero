using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.CameraControl;
using AngleZero.Map;

namespace AngleZero.Tests
{
    public class Step12_9CameraIntegrationPlayModeTests : InputTestFixture
    {
        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestD_CameraNeverShowsPastTheMapEdge_AtAnyOfTheFourCorners()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            Camera camera = GameObject.Find("Main Camera").GetComponent<Camera>();
            CameraFollow follow = camera.GetComponent<CameraFollow>();
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;

            Vector2[] nearCorners =
            {
                new Vector2(layout.MinimumX + 0.1f, layout.MinimumY + 0.1f),
                new Vector2(layout.MaximumX - 0.1f, layout.MinimumY + 0.1f),
                new Vector2(layout.MinimumX + 0.1f, layout.MaximumY - 0.1f),
                new Vector2(layout.MaximumX - 0.1f, layout.MaximumY - 0.1f),
            };

            foreach (Vector2 corner in nearCorners)
            {
                player.transform.position = corner;
                follow.Tick();

                Vector3 viewMin = camera.ViewportToWorldPoint(new Vector3(0f, 0f, 10f));
                Vector3 viewMax = camera.ViewportToWorldPoint(new Vector3(1f, 1f, 10f));

                Assert.That(viewMin.x, Is.GreaterThanOrEqualTo(layout.MinimumX - 0.01f),
                    $"Camera view must not show west of the map edge at {corner}.");
                Assert.That(viewMax.x, Is.LessThanOrEqualTo(layout.MaximumX + 0.01f),
                    $"Camera view must not show east of the map edge at {corner}.");
                Assert.That(viewMin.y, Is.GreaterThanOrEqualTo(layout.MinimumY - 0.01f),
                    $"Camera view must not show south of the map edge at {corner}.");
                Assert.That(viewMax.y, Is.LessThanOrEqualTo(layout.MaximumY + 0.01f),
                    $"Camera view must not show north of the map edge at {corner}.");

                Vector3 playerViewport = camera.WorldToViewportPoint(player.transform.position);
                Assert.That(playerViewport.x, Is.InRange(0f, 1f),
                    $"Player must stay on screen at {corner}.");
                Assert.That(playerViewport.y, Is.InRange(0f, 1f),
                    $"Player must stay on screen at {corner}.");
            }
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Physics2D.SyncTransforms();
        }
    }
}
