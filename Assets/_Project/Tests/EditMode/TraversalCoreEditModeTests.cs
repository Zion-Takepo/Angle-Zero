using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Combat;
using AngleZero.Map;

namespace AngleZero.Tests
{
    /// <summary>
    /// Core Gameplay Rework 1-1, Fix C: an exhaustive audit (built while investigating the user's
    /// report of newly-noticeable impassable spots after Visual Refresh 1-1) of every formal
    /// doorway's own <see cref="MapElementKind.Doorway"/> definition, confirming a Player/Bot-sized
    /// collision circle (radius 0.15m, matching PlayerController/BotAI's own default
    /// <c>collisionRadius</c>) can actually occupy every point across the doorway's walkable *wide*
    /// axis (the opening's width along the wall it's cut into) without straddling the flanking
    /// wall -- as opposed to a naive straight line between two room centers, which clips solid wall
    /// on almost every route and reports false positives everywhere.
    ///
    /// Finding: Visual Refresh 1-1 changed only SpriteRenderer.color/sharedMaterial (see that
    /// commit and Wall.prefab/DestructibleWall.prefab's diff) -- no Collider, Transform, scale, or
    /// wall/doorway count changed. Every one of the 14 formal doorways in the committed map audits
    /// clear across its full walkable width once tested this way, matching pre-Visual-Refresh-1-1
    /// geometry exactly; there is no Collider/geometry regression introduced by that commit.
    ///
    /// The one genuine, *pre-existing* (Step 12-5, unrelated to Visual Refresh 1-1) partial
    /// obstruction found is <c>fixed_central_cover</c> at the north corridor/connector doorway: its
    /// own doc comment ("leaves one-metre side passages") documents that it is meant to occupy the
    /// doorway's center while leaving the two 1m flanks open, as a sightline-blocking chicane, not a
    /// full blockage. Visual Refresh 1-1 gave FixedCovers a materially distinct (reinforced/metal)
    /// tone from ordinary walls and the corridor floor, which very plausibly made this always-there
    /// cover visually "pop" for the first time, without it ever having become any less passable.
    /// TestB below asserts that chicane's two side lanes are still genuinely open (and that its
    /// center is, exactly as documented, not) rather than asserting the whole opening is clear.
    /// </summary>
    public class TraversalCoreEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        // Matches PlayerController.collisionRadius/BotAI.collisionRadius's own shared default
        // (Step 12-10's own doc: "matches PlayerController's own collisionRadius/blockingMask").
        private const float ActorRadius = 0.15f;

        // A sample placed exactly one ActorRadius from a doorway's own edge still legitimately
        // touches the flanking wall it's built flush against (their boundaries coincide by
        // construction) -- matching DestructibleWall.cs's own documented reasoning for its
        // SegmentOverlapPadding. A small skin width keeps every sampled point strictly inside the
        // doorway's own walkable core instead of exactly on that seam.
        private const float SkinWidth = 0.03f;

        private static readonly string[] KnownPartialChicaneDoorways = { "fixed_door_interior_north_axis" };

        [Test]
        public void TestA_EveryOrdinaryDoorwayIsFullyOpenAcrossItsWalkableWidth()
        {
            WithScene(scene =>
            {
                LayerMask mask = LayerMask.GetMask(PhysicsLayers.Wall, PhysicsLayers.WallBlocking);
                var doorways = MapLayoutCatalog.LaunchMap.FixedStructures
                    .Where(item => item.ElementKind == MapElementKind.Doorway)
                    .Where(item => !KnownPartialChicaneDoorways.Contains(item.Id))
                    .ToArray();
                Assert.That(doorways.Length, Is.GreaterThan(0));

                var failures = new System.Collections.Generic.List<string>();
                foreach (MapElementDefinition door in doorways)
                    CheckWideAxisClear(door.Id, door.Position, door.Size, mask, failures);

                Assert.That(failures, Is.Empty, string.Join("\n", failures));
            });
        }

        [Test]
        public void TestB_NorthAxisChicane_SideLanesAreOpen_CenterIsIntentionallyNot()
        {
            WithScene(scene =>
            {
                LayerMask mask = LayerMask.GetMask(PhysicsLayers.Wall, PhysicsLayers.WallBlocking);
                MapElementDefinition door = MapLayoutCatalog.LaunchMap.FixedStructures
                    .Single(item => item.Id == "fixed_door_interior_north_axis");

                // The doorway spans x in [-2, 2] at y=6. fixed_central_cover occupies x in [-1, 1],
                // y in [2, 6], leaving x in [-2,-1] and [1,2] as the documented 1m side passages.
                // Probe points sit one ActorRadius+SkinWidth in from every real boundary (the
                // doorway's own outer edge and the cover's inner edge) rather than exactly on it.
                AssertClear(new Vector2(-2f + ActorRadius + SkinWidth, 6f), mask, "west side lane (near west wall)");
                AssertClear(new Vector2(-1.5f, 6f), mask, "west side lane (mid)");
                AssertClear(new Vector2(-1f - ActorRadius - SkinWidth, 6f), mask, "west side lane (near cover)");
                AssertClear(new Vector2(1f + ActorRadius + SkinWidth, 6f), mask, "east side lane (near cover)");
                AssertClear(new Vector2(1.5f, 6f), mask, "east side lane (mid)");
                AssertClear(new Vector2(2f - ActorRadius - SkinWidth, 6f), mask, "east side lane (near east wall)");

                Collider2D centerHit = Physics2D.OverlapCircle(new Vector2(0f, 6f), ActorRadius, mask);
                Assert.That(centerHit, Is.Not.Null,
                    "fixed_central_cover's center block is intentional (spec: 'leaves one-metre side " +
                    "passages') -- if this ever becomes clear, update this test's own documentation, " +
                    "don't just delete the assertion.");
            });
        }

        [Test]
        public void TestC_EveryDestructibleWallBlocksMovementWhileIntact_MatchingBreachDesign()
        {
            WithScene(scene =>
            {
                LayerMask mask = LayerMask.GetMask(PhysicsLayers.Wall, PhysicsLayers.WallBlocking);
                DestructibleWallDefinition[] walls = MapLayoutCatalog.LaunchMap.DestructibleWalls.ToArray();
                Assert.That(walls, Has.Length.EqualTo(10));

                foreach (DestructibleWallDefinition wall in walls)
                {
                    Collider2D hit = Physics2D.OverlapCircle(wall.Position, ActorRadius, mask);
                    Assert.That(hit, Is.Not.Null,
                        $"{wall.Id} must still block movement while Intact (breach-to-open design).");
                }
            });
        }

        [Test]
        public void TestD_SceneAudit_NoStrayOrDuplicateColliderOnDecorationObjects()
        {
            WithScene(scene =>
            {
                Transform environment = scene.GetRootGameObjects()
                    .Single(root => root.name == "VisualRefresh_Environment").transform;

                Collider2D[] strayColliders = environment.GetComponentsInChildren<Collider2D>(true);
                Assert.That(strayColliders, Is.Empty,
                    "VisualRefresh_Environment (corridor lines/room labels/props) must carry no " +
                    "Collider2D that could newly obstruct movement or vision.");
            });
        }

        private static void CheckWideAxisClear(
            string id, Vector2 position, Vector2 size, LayerMask mask, System.Collections.Generic.List<string> failures)
        {
            bool wideIsX = size.x >= size.y;
            float wideHalf = (wideIsX ? size.x : size.y) * 0.5f;
            float inset = Mathf.Max(0f, wideHalf - ActorRadius - SkinWidth);
            if (inset <= 0f)
            {
                // Narrower than one actor's own diameter along its wide axis would itself be a bug,
                // but every formal doorway on the committed map is at least 1m wide -- if this ever
                // fires, it's a real regression worth investigating, not a false positive to ignore.
                failures.Add($"{id}: wide axis ({(wideIsX ? size.x : size.y)}m) is narrower than one actor's diameter ({ActorRadius * 2}m).");
                return;
            }

            int steps = Mathf.Max(1, Mathf.CeilToInt(inset * 2f / 0.05f));
            for (int i = 0; i <= steps; i++)
            {
                float offset = -inset + inset * 2f * i / steps;
                Vector2 p = wideIsX
                    ? new Vector2(position.x + offset, position.y)
                    : new Vector2(position.x, position.y + offset);
                Collider2D hit = Physics2D.OverlapCircle(p, ActorRadius, mask);
                if (hit != null)
                    failures.Add($"{id} blocked at {p} by {hit.name} (path={GetPath(hit.transform)})");
            }
        }

        private static void AssertClear(Vector2 p, LayerMask mask, string label)
        {
            Collider2D hit = Physics2D.OverlapCircle(p, ActorRadius, mask);
            Assert.That(hit, Is.Null, $"{label} @ {p} must be open, but was blocked by {(hit != null ? hit.name : "")}.");
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static void WithScene(System.Action<Scene> assertions)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Physics2D.SyncTransforms();
                assertions(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
