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
    /// <summary>
    /// Fix 3 DoD (game_spec.md §18.3): the Step 12-9 map-bounds clamp is gone -- the camera must
    /// keep the player exactly centered everywhere on the map, including right at the four
    /// corners, even though that means empty space past the map edge is now visible there.
    /// </summary>
    public class Fix3CameraCenterLockTests : InputTestFixture
    {
        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator PlayerStaysExactlyCentered_AtEveryMapCorner_AndPastMapBoundsToo()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            Camera camera = GameObject.Find("Main Camera").GetComponent<Camera>();
            CameraFollow follow = camera.GetComponent<CameraFollow>();
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;

            Vector2[] positions =
            {
                new Vector2(layout.MinimumX, layout.MinimumY),
                new Vector2(layout.MaximumX, layout.MinimumY),
                new Vector2(layout.MinimumX, layout.MaximumY),
                new Vector2(layout.MaximumX, layout.MaximumY),
                // Even past the map's own bounds: no clamp exists to pull the camera back.
                new Vector2(layout.MaximumX + 50f, layout.MaximumY + 50f),
            };

            foreach (Vector2 position in positions)
            {
                player.transform.position = position;
                follow.Tick();

                Assert.That(camera.transform.position.x, Is.EqualTo(position.x).Within(0.001f),
                    $"Camera must exactly center on the player at {position}.");
                Assert.That(camera.transform.position.y, Is.EqualTo(position.y).Within(0.001f),
                    $"Camera must exactly center on the player at {position}.");

                Vector3 playerViewport = camera.WorldToViewportPoint(player.transform.position);
                Assert.That(playerViewport.x, Is.EqualTo(0.5f).Within(0.001f),
                    $"Player must render at screen center at {position}.");
                Assert.That(playerViewport.y, Is.EqualTo(0.5f).Within(0.001f),
                    $"Player must render at screen center at {position}.");
            }
        }
    }
}
