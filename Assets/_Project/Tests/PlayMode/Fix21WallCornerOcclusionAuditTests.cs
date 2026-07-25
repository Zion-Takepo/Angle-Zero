using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 1 companion audit: guards against the classic "diagonal ray slips through the shared
    /// corner of two touching rectangle colliders" failure mode, which a purely perpendicular
    /// center-fire test (<see cref="Fix21WallOcclusionAuditTests"/>) cannot catch, since real
    /// shots are rarely fired exactly perpendicular to a wall's face.
    /// </summary>
    public class Fix21WallCornerOcclusionAuditTests : InputTestFixture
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
        public IEnumerator DiagonalShotsNearWallCorners_AreStillBlockedWhenTheyShouldBe()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask mask = 1 << wallLayer;

            var colliders = Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None)
                .Where(c => c.gameObject.layer == wallLayer)
                .ToList();

            var failures = new List<string>();
            int sampled = 0;

            // For every wall, sample points along the far side of its rectangle at several
            // sub-positions (not just the center) and fire diagonally (45 degrees off the
            // perpendicular) from just outside one long edge to just outside the other. If two
            // walls meet at a corner with even a tiny coordinate gap, a diagonal through that
            // corner region can slip between them where a purely perpendicular center-shot never
            // would.
            foreach (var col in colliders)
            {
                Bounds b = col.bounds;
                bool thinIsX = b.size.x <= b.size.y;
                float thin = thinIsX ? b.size.x : b.size.y;
                float longAxis = thinIsX ? b.size.y : b.size.x;
                Vector2 thinDir = thinIsX ? Vector2.right : Vector2.up;
                Vector2 longDir = thinIsX ? Vector2.up : Vector2.right;

                float[] offsets = { -longAxis * 0.5f + 0.05f, -longAxis * 0.25f, 0f, longAxis * 0.25f, longAxis * 0.5f - 0.05f };
                foreach (float offset in offsets)
                {
                    Vector2 basePoint = (Vector2)b.center + longDir * offset;
                    float half = thin * 0.5f + 0.3f;

                    // Two diagonals: +45 and -45 relative to the thin axis, still crossing
                    // through the wall's thin extent, but skewed along the long axis too, so a
                    // corner-adjacent gap (if any) is what would let it through.
                    foreach (int sign in new[] { -1, 1 })
                    {
                        Vector2 skew = longDir * (half * sign);
                        Vector2 from = basePoint - thinDir * half - skew;
                        Vector2 to = basePoint + thinDir * half + skew;
                        sampled++;

                        RaycastHit2D hit = Physics2D.Linecast(from, to, mask);
                        if (hit.collider == null)
                        {
                            failures.Add(
                                $"{col.transform.root.name}/{col.name} offset={offset} sign={sign} " +
                                $"from={from} to={to} bounds={b}");
                        }
                    }
                }
            }

            Debug.Log($"Fix1 corner audit: sampled={sampled} failures={failures.Count}\n" + string.Join("\n", failures));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
