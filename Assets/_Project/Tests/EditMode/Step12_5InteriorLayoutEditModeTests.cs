using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Environment;
using AngleZero.Map;
using AngleZero.UI;

namespace AngleZero.Tests
{
    public class Step12_5InteriorLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string InteriorRootName = "Stage12_5_Interior_Generated";
        private const string FoundationRootName = "Stage12_4_Generated";
        private const string StepId = "12-5";
        private const float Tolerance = 0.001f;

        [Test]
        public void TestA_RequiredIndoorRoomAreasExistInsideTheBuildingAndMirror()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                MapRegionDefinition[] rooms = layout.Regions
                    .Where(region => region.RegionKind == MapRegionKind.IndoorRoom)
                    .OrderBy(region => region.Id, StringComparer.Ordinal)
                    .ToArray();
                string[] requiredIds =
                {
                    "region_site_west",
                    "region_site_east",
                    "region_north_west",
                    "region_north_east",
                    "region_south_west",
                    "region_south_east",
                };

                Assert.That(rooms.Select(room => room.Id), Is.EquivalentTo(requiredIds));
                float buildingArea = layout.BuildingSize.x * layout.BuildingSize.y;
                float mapArea = layout.Width * layout.Height;
                Assert.That(buildingArea / mapArea,
                    Is.GreaterThanOrEqualTo(layout.MinimumIndoorAreaRatio));

                Transform roomRoot = RequireChild(Require(scene, InteriorRootName), "Rooms");
                Assert.That(roomRoot.childCount, Is.EqualTo(rooms.Length));
                foreach (MapRegionDefinition room in rooms)
                {
                    AssertRegionSurface(RequireChild(roomRoot, room.Id), room, layout);
                    MapRegionDefinition mirror = rooms.Single(candidate => candidate.Id == room.MirrorId);
                    Assert.That(mirror.Position.x, Is.EqualTo(-room.Position.x).Within(Tolerance));
                    Assert.That(mirror.Position.y, Is.EqualTo(room.Position.y).Within(Tolerance));
                    AssertVector2(mirror.Size, room.Size, room.Id + " mirror size");
                }
            });
        }

        [Test]
        public void TestB_CorridorAreasAndInteriorWallsProvideAllRequiredConnections()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                MapRegionDefinition[] corridors = layout.Regions
                    .Where(region => region.RegionKind == MapRegionKind.IndoorCorridor)
                    .OrderBy(region => region.Id, StringComparer.Ordinal)
                    .ToArray();
                Assert.That(corridors.Select(item => item.Id), Is.EquivalentTo(new[]
                {
                    "region_central_corridor",
                    "region_north_connector",
                    "region_south_connector",
                }));

                Transform root = Require(scene, InteriorRootName);
                Transform corridorRoot = RequireChild(root, "Corridors");
                Assert.That(corridorRoot.childCount, Is.EqualTo(corridors.Length));
                foreach (MapRegionDefinition corridor in corridors)
                    AssertRegionSurface(RequireChild(corridorRoot, corridor.Id), corridor, layout);

                MapElementDefinition[] walls = StepDefinitions(layout)
                    .Where(item => item.ElementKind == MapElementKind.IndoorFixedWall)
                    .ToArray();
                Assert.That(walls.Length, Is.GreaterThanOrEqualTo(12),
                    "Multiple walls are required to form rooms, branches, and turns.");
                Transform wallRoot = RequireChild(root, "InteriorWalls");
                Assert.That(wallRoot.childCount, Is.EqualTo(walls.Length));
                foreach (MapElementDefinition wall in walls)
                    AssertWallMatches(RequireChild(wallRoot, wall.Id), wall, layout);

                MapElementDefinition[] indoorDoors = StepDefinitions(layout)
                    .Where(item =>
                        item.ElementKind == MapElementKind.Doorway &&
                        item.Id.StartsWith("fixed_door_interior_", StringComparison.Ordinal))
                    .ToArray();
                Assert.That(indoorDoors.Length, Is.GreaterThanOrEqualTo(8),
                    "Formal indoor passages must distinguish normal routes from breach reservations.");
                Assert.That(indoorDoors.Any(door =>
                        door.ConnectedRegionIds.Contains("region_central_corridor") &&
                        door.ConnectedRegionIds.Any(id => id.StartsWith("region_site_"))),
                    Is.True);
                Assert.That(indoorDoors.Any(door => door.Position.y > layout.Center.y), Is.True);
                Assert.That(indoorDoors.Any(door => door.Position.y < layout.Center.y), Is.True);

                var indoorRegionIds = new HashSet<string>(
                    layout.Regions
                        .Where(region =>
                            region.RegionKind == MapRegionKind.IndoorRoom ||
                            region.RegionKind == MapRegionKind.IndoorCorridor)
                        .Select(region => region.Id),
                    StringComparer.Ordinal);
                var graph = indoorRegionIds.ToDictionary(
                    id => id,
                    _ => new HashSet<string>(StringComparer.Ordinal),
                    StringComparer.Ordinal);
                foreach (MapElementDefinition doorway in StepDefinitions(layout)
                             .Where(item => item.ElementKind == MapElementKind.Doorway))
                {
                    string[] indoorConnections = doorway.ConnectedRegionIds
                        .Where(indoorRegionIds.Contains)
                        .ToArray();
                    if (indoorConnections.Length != 2)
                        continue;
                    graph[indoorConnections[0]].Add(indoorConnections[1]);
                    graph[indoorConnections[1]].Add(indoorConnections[0]);
                }

                string start = "region_central_corridor";
                var visited = new HashSet<string>(StringComparer.Ordinal) { start };
                var queue = new Queue<string>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    foreach (string next in graph[queue.Dequeue()])
                    {
                        if (visited.Add(next))
                            queue.Enqueue(next);
                    }
                }

                Assert.That(visited, Is.EquivalentTo(indoorRegionIds),
                    "Ordinary non-breach doorways must connect every indoor room/corridor.");
                int edgeCount = graph.Sum(pair => pair.Value.Count) / 2;
                Assert.That(edgeCount, Is.GreaterThanOrEqualTo(indoorRegionIds.Count),
                    "The ordinary indoor graph must contain alternate routes instead of a single tree path.");
            });
        }

        [Test]
        public void TestE_FixedCoversAreSafePassableIndestructibleAndOnTheMinimap()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                MapElementDefinition[] covers = StepDefinitions(layout)
                    .Where(item => item.ElementKind == MapElementKind.FixedCover)
                    .OrderBy(item => item.Id, StringComparer.Ordinal)
                    .ToArray();
                Assert.That(covers.Length, Is.GreaterThanOrEqualTo(5));
                Assert.That(covers.Any(cover => cover.SymmetryMode == SymmetryMode.SelfSymmetric),
                    Is.True, "A central self-symmetric cover is required.");
                Assert.That(covers.Count(cover => cover.SymmetryMode == SymmetryMode.MirroredPair),
                    Is.GreaterThanOrEqualTo(4));

                Transform coverRoot = RequireChild(Require(scene, InteriorRootName), "FixedCovers");
                Assert.That(coverRoot.childCount, Is.EqualTo(covers.Length));
                foreach (MapElementDefinition cover in covers)
                {
                    Transform instance = RequireChild(coverRoot, cover.Id);
                    AssertWallMatches(instance, cover, layout);
                    Assert.That(instance.GetComponent<DestructibleWall>(), Is.Null);
                    Assert.That(instance.GetComponent<MinimapStageElement>(), Is.Not.Null);

                    foreach (BombSiteDefinition site in layout.BombSites)
                        AssertNoAreaOverlap(cover, site, $"{cover.Id}/{site.Id}");
                    foreach (DestructibleWallDefinition breach in layout.DestructibleWalls)
                        AssertNoAreaOverlap(cover, breach, $"{cover.Id}/{breach.Id}");
                }
            });
        }

        [Test]
        public void TestF_BreachReservationsDoNotOverlapRegularStructuresAndExteriorGapsAreClosed()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                MapElementDefinition[] stepDefinitions = StepDefinitions(layout).ToArray();
                MapElementDefinition[] closures = stepDefinitions
                    .Where(IsReservedClosure)
                    .OrderBy(item => item.Position.x)
                    .ToArray();
                DestructibleWallDefinition[] exteriorBreaches = layout.DestructibleWalls
                    .Where(item => item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                    .OrderBy(item => item.Position.x)
                    .ToArray();

                Assert.That(layout.DestructibleWalls, Has.Count.EqualTo(10));
                Assert.That(closures, Has.Length.EqualTo(exteriorBreaches.Length));
                Assert.That(closures, Has.Length.EqualTo(2));
                Transform closureRoot =
                    RequireChild(Require(scene, InteriorRootName), "ReservedBreachClosures");
                Assert.That(closureRoot.childCount, Is.Zero,
                    "Step 12-6 replaces the two temporary closures.");
                Transform destructibleRoot =
                    Require(scene, "Stage12_6_DestructibleWalls_Generated");

                foreach (DestructibleWallDefinition breach in layout.DestructibleWalls)
                {
                    foreach (MapElementDefinition fixedElement in stepDefinitions.Where(item =>
                                 item.PrefabKind == LayoutPrefabKind.Wall &&
                                 !IsReservedClosure(item)))
                    {
                        AssertNoAreaOverlap(fixedElement, breach,
                            $"{fixedElement.Id} overlaps future {breach.Id}");
                    }
                }

                for (int i = 0; i < closures.Length; i++)
                {
                    MapElementDefinition closure = closures[i];
                    DestructibleWallDefinition breach = exteriorBreaches[i];
                    AssertVector3(closure.Position, breach.Position, closure.Id + " position");
                    AssertVector2(closure.Size, breach.Size, closure.Id + " size");
                    Assert.That(closure.Id, Does.StartWith("reserved_breach_closure_"));
                    Transform replacement = RequireDescendant(destructibleRoot, breach.Id);
                    AssertVector3(replacement.position, breach.Position, breach.Id + " position");
                    AssertVector2(replacement.localScale, breach.Size, breach.Id + " size");
                    Assert.That(replacement.GetComponent<DestructibleWall>(), Is.Not.Null);
                }

                MapElementDefinition[] exteriorDoors = stepDefinitions
                    .Where(item =>
                        item.ElementKind == MapElementKind.Doorway &&
                        item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                    .ToArray();
                Assert.That(exteriorDoors, Has.Length.EqualTo(2));
                Assert.That(exteriorDoors.Select(item => item.Id),
                    Has.None.StartsWith("reserved_breach_closure_"));
            });
        }

        [Test]
        public void TestG_AllStep125StructuresAreMirrorSymmetric()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform root = Require(scene, InteriorRootName);
                MapElementDefinition[] definitions = StepDefinitions(layout).ToArray();
                var byId = definitions.ToDictionary(item => item.Id, StringComparer.Ordinal);

                foreach (MapElementDefinition definition in definitions)
                {
                    if (definition.SymmetryMode == SymmetryMode.MirroredPair)
                    {
                        Assert.That(byId.ContainsKey(definition.MirrorId), Is.True);
                        MapElementDefinition mirror = byId[definition.MirrorId];
                        Assert.That(mirror.Position.x,
                            Is.EqualTo(-definition.Position.x).Within(Tolerance));
                        Assert.That(mirror.Position.y,
                            Is.EqualTo(definition.Position.y).Within(Tolerance));
                        AssertVector2(mirror.Size, definition.Size, definition.Id + " size");
                    }
                    else if (definition.SymmetryMode == SymmetryMode.SelfSymmetric)
                    {
                        Assert.That(definition.Position.x,
                            Is.EqualTo(layout.SymmetryAxisCoordinate).Within(Tolerance));
                    }

                    if (definition.PrefabKind != LayoutPrefabKind.Wall)
                        continue;
                    if (IsReservedClosure(definition))
                        continue;
                    Transform instance = RequireDescendant(root, definition.Id);
                    if (definition.SymmetryMode == SymmetryMode.MirroredPair)
                        AssertMirrored(instance, RequireDescendant(root, definition.MirrorId));
                    else
                        Assert.That(instance.position.x,
                            Is.EqualTo(layout.SymmetryAxisCoordinate).Within(Tolerance));
                }
            });
        }

        [Test]
        public void TestH_LegacyFixedWallIsRemovedAndLaterStepObjectsAndWiringRemain()
        {
            WithScene(scene =>
            {
                Assert.That(Find(scene, "Walls_Generated"), Is.Null,
                    "The legacy Step 4 test fixed wall must be removed in Step 12-5.");
                Transform foundation = Require(scene, FoundationRootName);
                Assert.That(RequireChild(foundation, "Floor"), Is.Not.Null);
                Assert.That(RequireChild(foundation, "OuterWalls").childCount, Is.EqualTo(4));
                Assert.That(RequireChild(foundation, "BuildingShell").childCount,
                    Is.GreaterThan(0));
                Assert.That(RequireChild(foundation, "OutdoorRoutes").childCount, Is.EqualTo(4));

                Assert.That(Find(scene, "DestructibleWall_Generated"), Is.Null,
                    "Step 12-6 removes the legacy destructible wall.");
                Assert.That(Require(scene, "Stage12_6_DestructibleWalls_Generated")
                    .GetComponentsInChildren<DestructibleWall>(true), Has.Length.EqualTo(10));
                AssertVector3(Require(scene, "BombSite_A").position,
                    new Vector3(-8f, 0f, 0f), "BombSite_A");
                AssertVector3(Require(scene, "BombSite_B").position,
                    new Vector3(8f, 0f, 0f), "BombSite_B");
                AssertVector3(Require(scene, "Player").position,
                    new Vector3(-15f, -19f, 0f), "Player");
                AssertVector3(Require(scene, "Bot").position,
                    new Vector3(13f, 19f, 0f), "Bot");

                Assert.That(Require(scene, "Main Camera").GetComponent<Camera>(), Is.Not.Null);
                Assert.That(Require(scene, "FogOfWar").GetComponent("FogOfWarRenderer"), Is.Not.Null);
                Transform minimap = Require(scene, "Minimap");
                Assert.That(minimap.GetComponent("MinimapUI"), Is.Not.Null);
                Assert.That(minimap.Find("PlayerMarker"), Is.Not.Null);
                Assert.That(minimap.Find("BotMarker"), Is.Null);
                Assert.That(minimap.Find("DroneMarker"), Is.Null);
                Assert.That(Require(scene, "Player").GetComponent("DroneOperator"), Is.Not.Null);
            });
        }

        [Test]
        public void TestI_BuilderCanRunTwiceWithoutDuplicatesOrDeletingOtherStageContent()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_5InteriorBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-5 builder is missing.");
            MethodInfo rebuild = builderType.GetMethod(
                "Rebuild",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Scene) },
                modifiers: null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform foundationBefore = Require(scene, FoundationRootName);
                Transform destructibleWallsBefore =
                    Require(scene, "Stage12_6_DestructibleWalls_Generated");
                var sentinel = new GameObject("Step12_5_Unrelated_Sentinel");
                SceneManager.MoveGameObjectToScene(sentinel, scene);

                rebuild.Invoke(null, new object[] { scene });
                Transform first = Require(scene, InteriorRootName);
                int transformCount = first.GetComponentsInChildren<Transform>(true).Length;
                int minimapCount = first.GetComponentsInChildren<MinimapStageElement>(true).Length;

                rebuild.Invoke(null, new object[] { scene });
                Transform second = Require(scene, InteriorRootName);
                Assert.That(scene.GetRootGameObjects().Count(go => go.name == InteriorRootName),
                    Is.EqualTo(1));
                Assert.That(second.GetComponentsInChildren<Transform>(true).Length,
                    Is.EqualTo(transformCount));
                Assert.That(second.GetComponentsInChildren<MinimapStageElement>(true).Length,
                    Is.EqualTo(minimapCount));
                Assert.That(Require(scene, FoundationRootName), Is.SameAs(foundationBefore));
                Assert.That(Require(scene, "Stage12_6_DestructibleWalls_Generated"),
                    Is.SameAs(destructibleWallsBefore));
                Assert.That(RequireChild(second, "ReservedBreachClosures").childCount, Is.Zero,
                    "Re-running Step 12-5 must not restore replaced closures.");
                Assert.That(scene.GetRootGameObjects().Any(go => go == sentinel), Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static IEnumerable<MapElementDefinition> StepDefinitions(MapLayoutDefinition layout) =>
            layout.FixedStructures.Where(item => item.PlacementStepId == StepId);

        private static bool IsReservedClosure(MapElementDefinition definition) =>
            definition.Id.StartsWith("reserved_breach_closure_", StringComparison.Ordinal);

        private static void AssertRegionSurface(
            Transform surface,
            MapRegionDefinition definition,
            MapLayoutDefinition layout)
        {
            var renderer = surface.GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(surface.GetComponent<Collider2D>(), Is.Null);
            Assert.That(surface.GetComponent<MinimapStageElement>(), Is.Not.Null);
            AssertVector3(surface.position, definition.Position, definition.Id + " position");
            AssertVector2(renderer.bounds.size, definition.Size, definition.Id + " size");
            Assert.That(surface.position.z, Is.EqualTo(layout.WorldZ).Within(Tolerance));

            Vector2 buildingHalf = layout.BuildingSize * 0.5f;
            Assert.That(renderer.bounds.min.x,
                Is.GreaterThanOrEqualTo(layout.BuildingCenter.x - buildingHalf.x - Tolerance));
            Assert.That(renderer.bounds.max.x,
                Is.LessThanOrEqualTo(layout.BuildingCenter.x + buildingHalf.x + Tolerance));
            Assert.That(renderer.bounds.min.y,
                Is.GreaterThanOrEqualTo(layout.BuildingCenter.y - buildingHalf.y - Tolerance));
            Assert.That(renderer.bounds.max.y,
                Is.LessThanOrEqualTo(layout.BuildingCenter.y + buildingHalf.y + Tolerance));
        }

        private static void AssertWallMatches(
            Transform instance,
            MapElementDefinition definition,
            MapLayoutDefinition layout)
        {
            AssertVector3(instance.position, definition.Position, definition.Id + " position");
            AssertVector2(instance.GetComponent<BoxCollider2D>().bounds.size,
                definition.Size, definition.Id + " size");
            Assert.That(instance.position.z, Is.EqualTo(layout.WorldZ).Within(Tolerance));
            Assert.That(instance.GetComponent<DestructibleWall>(), Is.Null);
            Assert.That(instance.GetComponent<MinimapStageElement>(), Is.Not.Null);
        }

        private static void AssertNoAreaOverlap(
            MapElementDefinition first,
            MapElementDefinition second,
            string context)
        {
            float overlapX = Mathf.Min(
                    first.Position.x + first.Size.x * 0.5f,
                    second.Position.x + second.Size.x * 0.5f)
                - Mathf.Max(
                    first.Position.x - first.Size.x * 0.5f,
                    second.Position.x - second.Size.x * 0.5f);
            float overlapY = Mathf.Min(
                    first.Position.y + first.Size.y * 0.5f,
                    second.Position.y + second.Size.y * 0.5f)
                - Mathf.Max(
                    first.Position.y - first.Size.y * 0.5f,
                    second.Position.y - second.Size.y * 0.5f);
            Assert.That(overlapX > Tolerance && overlapY > Tolerance, Is.False, context);
        }

        private static void AssertMirrored(Transform first, Transform second)
        {
            Assert.That(first.position.x, Is.EqualTo(-second.position.x).Within(Tolerance));
            Assert.That(first.position.y, Is.EqualTo(second.position.y).Within(Tolerance));
            Assert.That(first.position.z, Is.EqualTo(second.position.z).Within(Tolerance));
            AssertVector3(first.localScale, second.localScale, first.name + " scale");
        }

        private static void WithScene(Action<Scene> assertions)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                assertions(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static Transform Find(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform => transform.name == name);

        private static Transform Require(Scene scene, string name)
        {
            Transform transform = Find(scene, name);
            Assert.That(transform, Is.Not.Null, $"Scene object {name} is missing.");
            return transform;
        }

        private static Transform RequireChild(Transform root, string path)
        {
            Transform child = root.Find(path);
            Assert.That(child, Is.Not.Null, $"{root.name}/{path} is missing.");
            return child;
        }

        private static Transform RequireDescendant(Transform root, string name)
        {
            Transform result = root.GetComponentsInChildren<Transform>(true)
                .SingleOrDefault(transform => transform.name == name);
            Assert.That(result, Is.Not.Null, $"{root.name}/{name} is missing.");
            return result;
        }

        private static void AssertVector2(Vector2 actual, Vector2 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), context + " X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), context + " Y");
        }

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), context + " X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), context + " Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), context + " Z");
        }
    }
}
