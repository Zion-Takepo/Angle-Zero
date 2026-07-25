using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Map;
using AngleZero.Player;

namespace AngleZero.Tests
{
    public class Step12_5InteriorTraversalPlayModeTests : InputTestFixture
    {
        private const string InteriorRootName = "Stage12_5_Interior_Generated";
        private const float Tolerance = 0.001f;

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestC_AllIndoorRoomsAndCorridorsAreReachableFromBothEntrances()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();

            Assert.That(GameObject.Find(InteriorRootName), Is.Not.Null,
                "Step 12-5 generated interior is missing.");
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            var player = GameObject.Find("Player").GetComponent<PlayerController>();
            float radius = ReadPrivate<float>(player, "collisionRadius");
            LayerMask blockingMask = ReadPrivate<LayerMask>(player, "blockingMask");
            MapElementDefinition[] exteriorDoors = layout.FixedStructures
                .Where(item =>
                    item.ElementKind == MapElementKind.Doorway &&
                    item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                .OrderBy(item => item.Position.x)
                .ToArray();
            Assert.That(exteriorDoors, Has.Length.EqualTo(2));

            HashSet<Vector2Int>[] reachableByEntrance = exteriorDoors
                .Select(door =>
                {
                    float outward = Mathf.Sign(door.Position.x - layout.Center.x);
                    Vector2 start = new Vector2(
                        door.Position.x + outward * layout.HorizontalOutdoorBandWidth * 0.5f,
                        door.Position.y);
                    return FloodFill(start, layout, radius, blockingMask);
                })
                .ToArray();

            MapRegionDefinition[] indoorRegions = layout.Regions
                .Where(region =>
                    region.RegionKind == MapRegionKind.IndoorRoom ||
                    region.RegionKind == MapRegionKind.IndoorCorridor)
                .ToArray();
            foreach (MapRegionDefinition region in indoorRegions)
            {
                Vector2Int sample = FindReachableSample(
                    region, reachableByEntrance[0], layout, radius, blockingMask);
                Assert.That(reachableByEntrance[0], Does.Contain(sample),
                    $"{region.Id} is isolated from the west entrance.");
                Assert.That(reachableByEntrance[1], Does.Contain(sample),
                    $"{region.Id} is isolated from the east entrance.");
            }

            foreach (MapElementDefinition door in exteriorDoors)
            {
                float outward = Mathf.Sign(door.Position.x - layout.Center.x);
                Vector2Int outside = ToGrid(
                    new Vector2(
                        door.Position.x + outward * layout.HorizontalOutdoorBandWidth * 0.5f,
                        door.Position.y),
                    layout.GridSize);
                Assert.That(reachableByEntrance[0], Does.Contain(outside));
                Assert.That(reachableByEntrance[1], Does.Contain(outside),
                    "The connected indoor network must allow returning to either outdoor entrance.");
            }

            foreach (MapElementDefinition cover in layout.FixedStructures.Where(item =>
                         item.PlacementStepId == "12-5" &&
                         item.ElementKind == MapElementKind.FixedCover))
            {
                float horizontalOffset = cover.Size.x * 0.5f + radius + layout.GridSize;
                float verticalOffset = cover.Size.y * 0.5f + radius + layout.GridSize;
                foreach (Vector2 sample in new[]
                         {
                             new Vector2(cover.Position.x - horizontalOffset, cover.Position.y),
                             new Vector2(cover.Position.x + horizontalOffset, cover.Position.y),
                             new Vector2(cover.Position.x, cover.Position.y - verticalOffset),
                             new Vector2(cover.Position.x, cover.Position.y + verticalOffset),
                         })
                {
                    Assert.That(Physics2D.OverlapCircle(sample, radius, blockingMask), Is.Null,
                        $"{cover.Id} has no Player clearance at {sample}.");
                    Assert.That(reachableByEntrance[0],
                        Does.Contain(ToGrid(sample, layout.GridSize)),
                        $"{cover.Id} cannot be circulated around at {sample}.");
                }
            }
        }

        [UnityTest]
        public IEnumerator TestD_FixedTurnsBlockFullWidthSightlinesAndDualSiteObservation()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();

            GameObject interior = GameObject.Find(InteriorRootName);
            Assert.That(interior, Is.Not.Null, "Step 12-5 generated interior is missing.");
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            int wallMask = LayerMask.GetMask(AngleZero.Combat.PhysicsLayers.Wall);
            Vector2 half = layout.BuildingSize * 0.5f;
            float inset = layout.GridSize;
            float westX = layout.BuildingCenter.x - half.x + inset;
            float eastX = layout.BuildingCenter.x + half.x - inset;

            MapRegionDefinition north = layout.Regions.Single(
                region => region.Id == "region_north_west");
            MapRegionDefinition south = layout.Regions.Single(
                region => region.Id == "region_south_west");
            foreach (float y in new[]
                     {
                         layout.BuildingCenter.y,
                         north.Position.y,
                         south.Position.y,
                     })
            {
                RaycastHit2D[] hits = Physics2D.LinecastAll(
                    new Vector2(westX, y),
                    new Vector2(eastX, y),
                    wallMask);
                Assert.That(hits.Any(hit => hit.collider != null), Is.True,
                    $"A full-width indoor sightline remains open at y={y}.");
                Assert.That(hits.Any(hit =>
                        hit.collider != null &&
                        hit.collider.transform.IsChildOf(interior.transform)),
                    Is.True,
                    $"Sightline at y={y} must be blocked by Step 12-5 fixed structure.");
            }

            Vector2 westSite = layout.BombSites.Single(site => site.Position.x < layout.Center.x).Position;
            Vector2 eastSite = layout.BombSites.Single(site => site.Position.x > layout.Center.x).Position;
            MapRegionDefinition central = layout.Regions.Single(
                region => region.Id == "region_central_corridor");
            for (float y = central.Position.y - central.Size.y * 0.5f + layout.GridSize;
                 y <= central.Position.y + central.Size.y * 0.5f - layout.GridSize;
                 y += layout.GridSize)
            {
                Vector2 observer = new Vector2(central.Position.x, y);
                bool seesWest = IsClear(observer, westSite, wallMask);
                bool seesEast = IsClear(observer, eastSite, wallMask);
                Assert.That(seesWest && seesEast, Is.False,
                    $"Observer {observer} can directly monitor both planned sites.");
            }

            Transform walls = interior.transform.Find("InteriorWalls");
            Transform[] westTurns = walls.Cast<Transform>()
                .Where(child => child.name.Contains("_west_"))
                .ToArray();
            Transform[] eastTurns = walls.Cast<Transform>()
                .Where(child => child.name.Contains("_east_"))
                .ToArray();
            Assert.That(westTurns.Length, Is.GreaterThan(0));
            Assert.That(eastTurns, Has.Length.EqualTo(westTurns.Length));
        }

        private static HashSet<Vector2Int> FloodFill(
            Vector2 start,
            MapLayoutDefinition layout,
            float radius,
            LayerMask blockingMask)
        {
            float step = layout.GridSize;
            int minimumX = Mathf.CeilToInt((layout.MinimumX + step) / step);
            int maximumX = Mathf.FloorToInt((layout.MaximumX - step) / step);
            int minimumY = Mathf.CeilToInt((layout.MinimumY + step) / step);
            int maximumY = Mathf.FloorToInt((layout.MaximumY - step) / step);
            Vector2Int startGrid = ToGrid(start, step);
            var visited = new HashSet<Vector2Int> { startGrid };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(startGrid);
            Vector2Int[] directions =
            {
                Vector2Int.left,
                Vector2Int.right,
                Vector2Int.up,
                Vector2Int.down,
            };

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                foreach (Vector2Int direction in directions)
                {
                    Vector2Int next = current + direction;
                    if (next.x < minimumX || next.x > maximumX ||
                        next.y < minimumY || next.y > maximumY ||
                        visited.Contains(next))
                        continue;

                    Vector2 world = new Vector2(next.x * step, next.y * step);
                    if (Physics2D.OverlapCircle(world, radius, blockingMask) != null)
                        continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }

            return visited;
        }

        private static Vector2Int FindReachableSample(
            MapRegionDefinition region,
            HashSet<Vector2Int> reachable,
            MapLayoutDefinition layout,
            float radius,
            LayerMask blockingMask)
        {
            float step = layout.GridSize;
            Vector2 half = region.Size * 0.5f;
            for (float y = region.Position.y - half.y + step;
                 y <= region.Position.y + half.y - step;
                 y += step)
            {
                for (float x = region.Position.x - half.x + step;
                     x <= region.Position.x + half.x - step;
                     x += step)
                {
                    Vector2 point = new Vector2(x, y);
                    Vector2Int grid = ToGrid(point, step);
                    if (reachable.Contains(grid) &&
                        Physics2D.OverlapCircle(point, radius, blockingMask) == null)
                        return grid;
                }
            }

            Assert.Fail($"No reachable Player-footprint sample exists in {region.Id}.");
            return default;
        }

        private static bool IsClear(Vector2 start, Vector2 end, int mask) =>
            Physics2D.Linecast(start, end, mask).collider == null;

        private static Vector2Int ToGrid(Vector2 point, float step) =>
            new Vector2Int(
                Mathf.RoundToInt(point.x / step),
                Mathf.RoundToInt(point.y / step));

        private static T ReadPrivate<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"{target.GetType().Name}.{fieldName} is missing.");
            return (T)field.GetValue(target);
        }
    }
}
