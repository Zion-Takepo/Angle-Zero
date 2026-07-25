using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Map;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 2 DoD: near any of the map's corners/edges, the far side of the map (well outside
    /// vision range) still renders dark instead of the undarkened patch the old viewer-centered,
    /// farRange-sized overlay left behind once the viewer wasn't near dead center. Exercised on
    /// the real committed scene/map so it catches a regression in either FogOfWarRenderer's own
    /// logic or the scene's worldSize wiring.
    /// </summary>
    public class Fix2FogMapEdgeCoverageTests : InputTestFixture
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
        public IEnumerator NearEachMapCorner_TheOppositeCornerStaysDark()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            GameObject player = GameObject.Find("Player");
            var fog = GameObject.Find("FogOfWar").GetComponent<FogOfWarRenderer>();

            // Each formal corner, well inside the map bounds (not embedded in the perimeter wall),
            // paired with the diagonally-opposite corner it must keep dark.
            Vector2[] corners =
            {
                new Vector2(layout.MinimumX + 1f, layout.MinimumY + 1f),
                new Vector2(layout.MaximumX - 1f, layout.MinimumY + 1f),
                new Vector2(layout.MinimumX + 1f, layout.MaximumY - 1f),
                new Vector2(layout.MaximumX - 1f, layout.MaximumY - 1f),
            };

            foreach (Vector2 corner in corners)
            {
                // The diagonally-opposite corner is always ~60m away on this 44m map, far past
                // the 15m far-vision range regardless of aim direction -- so this exercises the
                // overlay's own bounds, not the vision cone/aim.
                player.transform.position = corner;
                fog.RefreshNow();

                Vector2 oppositeCorner = new Vector2(-corner.x, -corner.y);
                Color? sampled = fog.SampleWorldPosition(oppositeCorner);
                Assert.That(sampled.HasValue,
                    $"The overlay must still cover {oppositeCorner} while the viewer is at {corner}.");
                Assert.That(sampled.Value.a, Is.GreaterThan(0.5f),
                    $"The far corner {oppositeCorner} must render dark while the viewer is at {corner}, " +
                    "not fall outside the overlay's own bounds.");
            }
        }
    }
}
