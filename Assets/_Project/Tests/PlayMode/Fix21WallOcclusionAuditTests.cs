using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 1 DoD: every real wall placed on the committed launch map -- every fixed wall/cover
    /// collider, and every destructible wall in both Intact and SmallHole's solid-remnant state --
    /// still blocks a Physics2D.Linecast fired straight through it. Exhaustively audits the actual
    /// scene geometry (63 fixed colliders, 10 destructible walls at time of writing) rather than a
    /// handful of hand-picked positions, so a future map edit that reintroduces a gap gets caught
    /// here instead of only in real play.
    /// </summary>
    public class Fix21WallOcclusionAuditTests : InputTestFixture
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
        public IEnumerator AuditAllFixedWalls_IntactState()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask mask = 1 << wallLayer;

            var colliders = Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None)
                .Where(c => c.gameObject.layer == wallLayer)
                .ToList();

            Debug.Log($"Fix1 audit: total wall-layer colliders = {colliders.Count}");

            var failures = new List<string>();
            foreach (var col in colliders)
            {
                Bounds b = col.bounds;
                bool thinIsX = b.size.x <= b.size.y;
                Vector2 center = b.center;
                Vector2 dir = thinIsX ? Vector2.right : Vector2.up;
                float half = (thinIsX ? b.size.x : b.size.y) * 0.5f + 0.3f;
                Vector2 from = center - dir * half;
                Vector2 to = center + dir * half;

                RaycastHit2D hit = Physics2D.Linecast(from, to, mask);
                if (hit.collider == null)
                {
                    failures.Add($"{col.transform.root.name}/{col.name} @ {col.transform.position} size={col.transform.lossyScale} bounds={b}");
                }
            }

            Debug.Log($"Fix1 audit: failures = {failures.Count}\n" + string.Join("\n", failures));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator AuditDestructibleWalls_IntactAndSmallHoleSolidRemnant()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask mask = 1 << wallLayer;

            var walls = Object.FindObjectsByType<DestructibleWall>(FindObjectsSortMode.None).ToList();
            Debug.Log($"Fix1 audit: total destructible walls = {walls.Count}");

            var failures = new List<string>();
            foreach (var wall in walls)
            {
                // Intact: fire through center.
                CheckThroughCenter(wall, mask, "Intact", failures);

                // Advance to SmallHole only (not past it).
                int guard = 200;
                while (wall.State != WallState.SmallHole && guard-- > 0)
                    wall.ApplyGunfireDamage(10f);
                Physics2D.SyncTransforms();
                Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
                CheckSolidRemnant(wall, mask, failures);
            }

            Debug.Log($"Fix1 audit: destructible failures = {failures.Count}\n" + string.Join("\n", failures));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        private static void CheckThroughCenter(DestructibleWall wall, LayerMask mask, string label, List<string> failures)
        {
            var cols = wall.GetComponentsInChildren<BoxCollider2D>()
                .Where(c => c.gameObject.layer == LayerMask.NameToLayer(PhysicsLayers.Wall)).ToArray();
            if (cols.Length == 0)
                return;
            Bounds combined = cols[0].bounds;
            foreach (var c in cols.Skip(1)) combined.Encapsulate(c.bounds);

            bool thinIsX = combined.size.x <= combined.size.y;
            Vector2 center = combined.center;
            Vector2 dir = thinIsX ? Vector2.right : Vector2.up;
            float half = (thinIsX ? combined.size.x : combined.size.y) * 0.5f + 0.3f;
            Vector2 from = center - dir * half;
            Vector2 to = center + dir * half;

            RaycastHit2D hit = Physics2D.Linecast(from, to, mask);
            if (hit.collider == null)
                failures.Add($"[{label}] {wall.name} center-fire not blocked. from={from} to={to} combinedBounds={combined}");
        }

        private static void CheckSolidRemnant(DestructibleWall wall, LayerMask mask, List<string> failures)
        {
            var cols = wall.GetComponentsInChildren<BoxCollider2D>()
                .Where(c => c.gameObject.layer == LayerMask.NameToLayer(PhysicsLayers.Wall)).ToArray();
            foreach (var c in cols)
            {
                Bounds b = c.bounds;
                bool thinIsX = b.size.x <= b.size.y;
                Vector2 center = b.center;
                Vector2 dir = thinIsX ? Vector2.right : Vector2.up;
                float half = (thinIsX ? b.size.x : b.size.y) * 0.5f + 0.05f;
                Vector2 from = center - dir * half;
                Vector2 to = center + dir * half;

                RaycastHit2D hit = Physics2D.Linecast(from, to, mask);
                if (hit.collider == null)
                    failures.Add($"[SmallHoleRemnant] {wall.name}/{c.name} @ {c.transform.position} bounds={b} not blocked. from={from} to={to}");
            }
        }
    }
}
