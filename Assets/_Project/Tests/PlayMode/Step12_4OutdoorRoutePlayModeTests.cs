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
using AngleZero.UI;

namespace AngleZero.Tests
{
    public class Step12_4OutdoorRoutePlayModeTests : InputTestFixture
    {
        private const string RootName = "Stage12_4_Generated";
        private const float Tolerance = 0.001f;

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestE_PlayerFootprintCanTraverseAllOutdoorRoutesAndEntrancesButNotBoundary()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            GameObject stage = GameObject.Find(RootName);
            Assert.That(stage, Is.Not.Null, "Step 12-4 generated stage is missing.");
            Transform routes = stage.transform.Find("OutdoorRoutes");
            Assert.That(routes, Is.Not.Null);
            MapRegionDefinition[] outdoorRegions = layout.Regions
                .Where(region => region.RegionKind == MapRegionKind.OutdoorLane)
                .ToArray();
            Assert.That(routes.childCount, Is.EqualTo(outdoorRegions.Length));

            MapRegionDefinition west = outdoorRegions.Single(region =>
                region.Position.x < layout.Center.x && region.Size.y > region.Size.x);
            MapRegionDefinition east = outdoorRegions.Single(region =>
                region.Position.x > layout.Center.x && region.Size.y > region.Size.x);
            MapRegionDefinition north = outdoorRegions.Single(region =>
                region.Position.y > layout.Center.y && region.Size.x > region.Size.y);
            MapRegionDefinition south = outdoorRegions.Single(region =>
                region.Position.y < layout.Center.y && region.Size.x > region.Size.y);

            var playerController = GameObject.Find("Player").GetComponent<PlayerController>();
            float radius = ReadPrivate<float>(playerController, "collisionRadius");
            LayerMask blockingMask = ReadPrivate<LayerMask>(playerController, "blockingMask");

            Vector2 southWest = new Vector2(west.Position.x, south.Position.y);
            Vector2 northWest = new Vector2(west.Position.x, north.Position.y);
            Vector2 southEast = new Vector2(east.Position.x, south.Position.y);
            Vector2 northEast = new Vector2(east.Position.x, north.Position.y);
            AssertStraightOpen(southWest, northWest, layout.GridSize, radius, blockingMask);
            AssertStraightOpen(southEast, northEast, layout.GridSize, radius, blockingMask);
            AssertStraightOpen(northWest, northEast, layout.GridSize, radius, blockingMask);
            AssertStraightOpen(southWest, southEast, layout.GridSize, radius, blockingMask);

            var reachable = FloodFill(southWest, layout, radius, blockingMask);
            var waypoints = new List<Vector2>
            {
                northWest,
                northEast,
                southEast,
                north.Position,
                south.Position,
            };
            foreach (MapElementDefinition doorway in layout.FixedStructures
                         .Where(item =>
                             item.ElementKind == MapElementKind.Doorway &&
                             item.ConnectedRegionIds.Any(id => id.Contains("outdoor"))))
            {
                float outwardDirection = Mathf.Sign(doorway.Position.x - layout.Center.x);
                float entryDepth = doorway.Size.y;
                waypoints.Add(new Vector2(
                    doorway.Position.x + outwardDirection * west.Size.x * 0.5f,
                    doorway.Position.y));
                waypoints.Add(new Vector2(
                    doorway.Position.x - outwardDirection * entryDepth,
                    doorway.Position.y));
            }

            foreach (Vector2 waypoint in waypoints)
            {
                Assert.That(reachable, Does.Contain(ToGrid(waypoint, layout.GridSize)),
                    $"Outdoor waypoint {waypoint} must be connected.");
            }

            foreach (MapRegionDefinition region in layout.Regions
                         .Where(item => item.RegionKind == MapRegionKind.OutdoorLane))
            {
                Assert.That(reachable, Does.Contain(ToGrid(region.Position, layout.GridSize)),
                    $"{region.Id} must not be an isolated outdoor region.");
            }

            float inset = layout.GridSize;
            float outset = layout.GridSize;
            AssertBlockedCrossing(
                new Vector2(layout.MaximumX - inset, 0f),
                new Vector2(layout.MaximumX + outset, 0f),
                layout.GridSize * 0.25f,
                radius,
                blockingMask);
            AssertBlockedCrossing(
                new Vector2(layout.MinimumX + inset, 0f),
                new Vector2(layout.MinimumX - outset, 0f),
                layout.GridSize * 0.25f,
                radius,
                blockingMask);
            AssertBlockedCrossing(
                new Vector2(0f, layout.MaximumY - inset),
                new Vector2(0f, layout.MaximumY + outset),
                layout.GridSize * 0.25f,
                radius,
                blockingMask);
            AssertBlockedCrossing(
                new Vector2(0f, layout.MinimumY + inset),
                new Vector2(0f, layout.MinimumY - outset),
                layout.GridSize * 0.25f,
                radius,
                blockingMask);

            var minimap = GameObject.Find("Minimap").GetComponent<MinimapUI>();
            minimap.RefreshStageSources();
            minimap.Tick();
            Transform stageGeometry = GameObject.Find("Minimap").transform.Find("StageGeometry");
            int visibleParts = CountVisibleStageParts();
            Assert.That(stageGeometry.childCount, Is.EqualTo(visibleParts));
            int expectedGeneratedStageElements =
                1
                + outdoorRegions.Length
                + layout.FixedStructures.Count(item =>
                    item.ElementKind == MapElementKind.PerimeterWall
                    && item.PlacementStepId == "12-4")
                + stage.transform.Find("BuildingShell").childCount;
            Assert.That(stage.GetComponentsInChildren<MinimapStageElement>(true).Length,
                Is.EqualTo(expectedGeneratedStageElements),
                "Floor, perimeter, building shell, and outdoor route surfaces must opt into minimap display.");
        }

        private static HashSet<Vector2Int> FloodFill(
            Vector2 start,
            MapLayoutDefinition layout,
            float radius,
            LayerMask blockingMask)
        {
            float step = layout.GridSize;
            int minX = Mathf.CeilToInt((layout.MinimumX + step) / step);
            int maxX = Mathf.FloorToInt((layout.MaximumX - step) / step);
            int minY = Mathf.CeilToInt((layout.MinimumY + step) / step);
            int maxY = Mathf.FloorToInt((layout.MaximumY - step) / step);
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
                    if (next.x < minX || next.x > maxX || next.y < minY || next.y > maxY)
                        continue;
                    if (visited.Contains(next))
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

        private static void AssertStraightOpen(
            Vector2 start,
            Vector2 end,
            float step,
            float radius,
            LayerMask blockingMask)
        {
            int count = Mathf.CeilToInt(Vector2.Distance(start, end) / step);
            for (int i = 0; i <= count; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, i / (float)count);
                Assert.That(Physics2D.OverlapCircle(point, radius, blockingMask), Is.Null,
                    $"Outdoor route is blocked at {point}.");
            }
        }

        private static void AssertBlockedCrossing(
            Vector2 start,
            Vector2 end,
            float step,
            float radius,
            LayerMask blockingMask)
        {
            int count = Mathf.CeilToInt(Vector2.Distance(start, end) / step);
            bool encounteredWall = false;
            for (int i = 0; i <= count; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, i / (float)count);
                if (Physics2D.OverlapCircle(point, radius, blockingMask) != null)
                {
                    encounteredWall = true;
                    break;
                }
            }

            Assert.That(encounteredWall, Is.True, $"Player footprint can cross map boundary from {start} to {end}.");
        }

        private static int CountVisibleStageParts()
        {
            int count = 0;
            var buffer = new List<Renderer>();
            foreach (MinimapStageElement element in
                     Object.FindObjectsByType<MinimapStageElement>(FindObjectsInactive.Exclude))
            {
                buffer.Clear();
                element.CollectVisibleRenderers(buffer);
                count += buffer.Count;
            }

            return count;
        }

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
