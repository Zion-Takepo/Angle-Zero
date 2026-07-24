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
    public class Step12_4StageLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string RootName = "Stage12_4_Generated";
        private const float Tolerance = 0.001f;

        [Test]
        public void TestA_FloorMatchesLaunchMapAndIsNonBlockingStageInformation()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform root = Require(scene, RootName);
                Transform floor = RequireChild(root, "Floor/launch_map_floor");
                var renderer = floor.GetComponent<SpriteRenderer>();

                Assert.That(renderer, Is.Not.Null);
                Assert.That(floor.GetComponent<Collider2D>(), Is.Null,
                    "The visual floor must not block Physics2D movement.");
                Assert.That(floor.GetComponent<MinimapStageElement>(), Is.Not.Null);
                AssertVector2(renderer.bounds.center, layout.Center, "floor center");
                AssertVector2(renderer.bounds.size, new Vector2(layout.Width, layout.Height), "floor size");
                Assert.That(floor.position.z, Is.EqualTo(layout.WorldZ).Within(Tolerance));
                Assert.That(renderer.sortingOrder, Is.LessThan(0), "Floor must render behind gameplay.");
                AssertBounds(renderer.bounds, layout.MinimumX, layout.MaximumX, layout.MinimumY, layout.MaximumY);
            });
        }

        [Test]
        public void TestB_PerimeterUsesFourIndestructibleWallPrefabInstancesAtMapBounds()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform perimeter = RequireChild(Require(scene, RootName), "OuterWalls");
                MapElementDefinition[] definitions = layout.FixedStructures
                    .Where(item => item.ElementKind == MapElementKind.PerimeterWall)
                    .ToArray();

                Assert.That(definitions, Has.Length.EqualTo(4));
                Assert.That(perimeter.childCount, Is.EqualTo(definitions.Length));
                foreach (MapElementDefinition definition in definitions)
                {
                    Transform wall = RequireChild(perimeter, definition.Id);
                    AssertWallMatches(wall, definition.Position, definition.Size);
                }

                Bounds bounds = CombinedBounds(perimeter);
                AssertBounds(bounds, layout.MinimumX, layout.MaximumX, layout.MinimumY, layout.MaximumY);

                foreach (float x in new[] { layout.MinimumX + 0.05f, layout.MaximumX - 0.05f })
                foreach (float y in new[] { layout.MinimumY + 0.05f, layout.MaximumY - 0.05f })
                {
                    Assert.That(ContainsPoint(perimeter, new Vector2(x, y)), Is.True,
                        $"Perimeter corner ({x},{y}) must not have a gap.");
                }
            });
        }

        [Test]
        public void TestC_BuildingShellMatchesEnvelopeAndOnlyHasDefinedOpenings()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform shell = RequireChild(Require(scene, RootName), "BuildingShell");
                Bounds bounds = CombinedBounds(shell);
                Vector2 half = layout.BuildingSize * 0.5f;

                AssertVector2(bounds.center, layout.BuildingCenter, "building center");
                AssertVector2(bounds.size, layout.BuildingSize, "building size");
                AssertBounds(
                    bounds,
                    layout.BuildingCenter.x - half.x,
                    layout.BuildingCenter.x + half.x,
                    layout.BuildingCenter.y - half.y,
                    layout.BuildingCenter.y + half.y);
                Assert.That(shell.Cast<Transform>().Any(child => child.name.StartsWith("building_shell_west_")),
                    Is.True);
                Assert.That(shell.Cast<Transform>().Any(child => child.name.StartsWith("building_shell_east_")),
                    Is.True);
                Assert.That(shell.Find("building_shell_north"), Is.Not.Null);
                Assert.That(shell.Find("building_shell_south"), Is.Not.Null);

                foreach (Transform wall in shell)
                {
                    Assert.That(wall.GetComponent<BoxCollider2D>(), Is.Not.Null);
                    Assert.That(wall.GetComponent<DestructibleWall>(), Is.Null);
                    Assert.That(wall.GetComponent<MinimapStageElement>(), Is.Not.Null);
                    Assert.That(wall.position.z, Is.EqualTo(layout.WorldZ).Within(Tolerance));
                }

                AssertVerticalShellCoverage(shell, layout, west: true);
                AssertVerticalShellCoverage(shell, layout, west: false);
            });
        }

        [Test]
        public void TestD_DefinedMirroredDoorwaysAreOpenWithoutDoorComponents()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform shell = RequireChild(Require(scene, RootName), "BuildingShell");
                MapElementDefinition[] doorways = layout.FixedStructures
                    .Where(item =>
                        item.ElementKind == MapElementKind.Doorway &&
                        item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                    .OrderBy(item => item.Position.x)
                    .ToArray();

                Assert.That(doorways, Has.Length.EqualTo(2));
                Assert.That(doorways[0].Position.x, Is.EqualTo(-doorways[1].Position.x).Within(Tolerance));
                Assert.That(doorways[0].Position.y, Is.EqualTo(doorways[1].Position.y).Within(Tolerance));
                AssertVector2(doorways[0].Size, doorways[1].Size, "mirrored doorway size");
                Assert.That(doorways[0].Size.y, Is.GreaterThan(0.32f),
                    "Doorway must comfortably exceed the Player visual/movement footprint.");

                float halfWidth = layout.BuildingSize.x * 0.5f;
                foreach (MapElementDefinition doorway in doorways)
                {
                    Vector2 sample = new Vector2(
                        layout.BuildingCenter.x + Mathf.Sign(doorway.Position.x) * halfWidth,
                        doorway.Position.y);
                    Assert.That(ContainsPoint(shell, sample), Is.False,
                        $"{doorway.Id} must be an open passage.");
                }

                Component forbiddenDoorComponent = shell
                    .GetComponentsInChildren<Component>(true)
                    .FirstOrDefault(component =>
                        component != null &&
                        component.GetType().Name.Contains("Door", StringComparison.OrdinalIgnoreCase));
                Assert.That(forbiddenDoorComponent, Is.Null, "Step 12-4 must not add door behaviour.");
            });
        }

        [Test]
        public void TestF_GeneratedStageIsMirrorSymmetricAcrossXZero()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform root = Require(scene, RootName);
                Assert.That(layout.SymmetryAxisCoordinate, Is.EqualTo(0f).Within(Tolerance));

                Transform perimeter = RequireChild(root, "OuterWalls");
                foreach (MapElementDefinition definition in layout.FixedStructures
                             .Where(item =>
                                 item.ElementKind == MapElementKind.PerimeterWall &&
                                 item.SymmetryMode == SymmetryMode.MirroredPair))
                {
                    AssertMirrored(
                        RequireChild(perimeter, definition.Id),
                        RequireChild(perimeter, definition.MirrorId));
                }

                Transform shell = RequireChild(root, "BuildingShell");
                Transform[] west = shell.Cast<Transform>()
                    .Where(child => child.name.StartsWith("building_shell_west_"))
                    .OrderBy(child => child.name)
                    .ToArray();
                Transform[] east = shell.Cast<Transform>()
                    .Where(child => child.name.StartsWith("building_shell_east_"))
                    .OrderBy(child => child.name)
                    .ToArray();
                Assert.That(west.Length, Is.GreaterThan(0));
                Assert.That(east, Has.Length.EqualTo(west.Length));
                for (int i = 0; i < west.Length; i++)
                    AssertMirrored(west[i], east[i]);

                Assert.That(RequireChild(shell, "building_shell_north").position.x,
                    Is.EqualTo(layout.SymmetryAxisCoordinate).Within(Tolerance));
                Assert.That(RequireChild(shell, "building_shell_south").position.x,
                    Is.EqualTo(layout.SymmetryAxisCoordinate).Within(Tolerance));

                Transform routes = RequireChild(root, "OutdoorRoutes");
                foreach (MapRegionDefinition region in layout.Regions
                             .Where(item =>
                                 item.RegionKind == MapRegionKind.OutdoorLane &&
                                 item.SymmetryMode == SymmetryMode.MirroredPair))
                {
                    AssertMirrored(RequireChild(routes, region.Id), RequireChild(routes, region.MirrorId));
                }
            });
        }

        [Test]
        public void TestG_ExistingStep12_5PlusObjectsAndFix19Fix20WiringRemain()
        {
            WithScene(scene =>
            {
                AssertVector3(Require(scene, "Player").position,
                    new Vector3(-15f, -19f, 0f), "Player");
                AssertVector3(Require(scene, "Bot").position,
                    new Vector3(13f, 19f, 0f), "Bot");
                Assert.That(scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                        .Any(transform => transform.name == "DestructibleWall_Generated"),
                    Is.False,
                    "Step 12-6 removes the superseded test destructible wall.");
                Transform destructibleWalls =
                    Require(scene, "Stage12_6_DestructibleWalls_Generated");
                Assert.That(destructibleWalls
                    .GetComponentsInChildren<DestructibleWall>(true), Has.Length.EqualTo(10));
                AssertVector3(Require(scene, "BombSite_A").position, new Vector3(-8f, 0f, 0f), "site A");
                AssertVector3(Require(scene, "BombSite_B").position, new Vector3(8f, 0f, 0f), "site B");

                Assert.That(scene.GetRootGameObjects().Any(root => root.name == "Walls_Generated"),
                    Is.False, "Step 12-5 removes the superseded Step 4 fixed-wall root.");
                Assert.That(Require(scene, "Stage12_5_Interior_Generated"), Is.Not.Null);

                Assert.That(Require(scene, "Main Camera").GetComponent<Camera>(), Is.Not.Null);
                Assert.That(Require(scene, "FogOfWar").GetComponent("FogOfWarRenderer"), Is.Not.Null);
                Transform minimap = Require(scene, "Minimap");
                Assert.That(minimap.GetComponent<MinimapUI>(), Is.Not.Null);
                Assert.That(minimap.Find("PlayerMarker"), Is.Not.Null);
                Assert.That(minimap.Find("BotMarker"), Is.Null);
                Assert.That(minimap.Find("DroneMarker"), Is.Null);
                Assert.That(Require(scene, "Player").GetComponent("DroneOperator"), Is.Not.Null);
            });
        }

        [Test]
        public void TestH_BuilderCanRunTwiceWithoutDuplicatesOrDeletingUnrelatedObjects()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_4StageBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-4 builder does not exist.");
            MethodInfo rebuild = builderType.GetMethod(
                "Rebuild",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Scene) },
                modifiers: null);
            Assert.That(rebuild, Is.Not.Null, "Step 12-4 builder needs a scene-scoped Rebuild method.");

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var sentinel = new GameObject("Unrelated_Sentinel");
                SceneManager.MoveGameObjectToScene(sentinel, scene);

                rebuild.Invoke(null, new object[] { scene });
                Transform firstRoot = Require(scene, RootName);
                int firstTransformCount = firstRoot.GetComponentsInChildren<Transform>(true).Length;
                int firstStageElementCount =
                    firstRoot.GetComponentsInChildren<MinimapStageElement>(true).Length;

                rebuild.Invoke(null, new object[] { scene });
                Transform secondRoot = Require(scene, RootName);
                Assert.That(scene.GetRootGameObjects().Count(go => go.name == RootName), Is.EqualTo(1));
                Assert.That(secondRoot.GetComponentsInChildren<Transform>(true).Length,
                    Is.EqualTo(firstTransformCount));
                Assert.That(secondRoot.GetComponentsInChildren<MinimapStageElement>(true).Length,
                    Is.EqualTo(firstStageElementCount));
                Assert.That(scene.GetRootGameObjects().Any(go => go == sentinel), Is.True,
                    "Rebuild must preserve unrelated scene objects.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static void AssertVerticalShellCoverage(
            Transform shell,
            MapLayoutDefinition layout,
            bool west)
        {
            float x = layout.BuildingCenter.x +
                      (west ? -1f : 1f) * layout.BuildingSize.x * 0.5f;
            float minY = layout.BuildingCenter.y - layout.BuildingSize.y * 0.5f;
            float maxY = layout.BuildingCenter.y + layout.BuildingSize.y * 0.5f;
            IReadOnlyList<MapElementDefinition> openings = ExteriorOpenings(layout, west);

            for (float y = minY + layout.GridSize * 0.5f;
                 y < maxY;
                 y += layout.GridSize)
            {
                bool shouldBeOpen = openings.Any(opening =>
                    y > opening.Position.y - opening.Size.y * 0.5f + Tolerance &&
                    y < opening.Position.y + opening.Size.y * 0.5f - Tolerance);
                Assert.That(
                    ContainsPoint(shell, new Vector2(x, y)),
                    Is.EqualTo(!shouldBeOpen),
                    $"{(west ? "west" : "east")} shell coverage at y={y}");
            }
        }

        private static IReadOnlyList<MapElementDefinition> ExteriorOpenings(
            MapLayoutDefinition layout,
            bool west)
        {
            float side = west ? -1f : 1f;
            float boundaryX = layout.BuildingCenter.x + side * layout.BuildingSize.x * 0.5f;
            IEnumerable<MapElementDefinition> doorways = layout.FixedStructures
                .Where(item =>
                    item.ElementKind == MapElementKind.Doorway &&
                    Mathf.Abs(item.Position.x - boundaryX) <= layout.GridSize);
            IEnumerable<MapElementDefinition> exteriorBreaches = layout.DestructibleWalls
                .Where(item =>
                    Mathf.Abs(item.Position.x - boundaryX) <= layout.GridSize &&
                    item.ConnectedRegionIds.Any(regionId => regionId.Contains("outdoor")));
            return doorways.Concat(exteriorBreaches).OrderBy(item => item.Position.y).ToArray();
        }

        private static void AssertWallMatches(Transform wall, Vector3 position, Vector2 size)
        {
            AssertVector3(wall.position, position, wall.name + " position");
            AssertVector2(wall.GetComponent<BoxCollider2D>().bounds.size, size, wall.name + " size");
            Assert.That(wall.GetComponent<DestructibleWall>(), Is.Null);
            Assert.That(wall.GetComponent<MinimapStageElement>(), Is.Not.Null);
        }

        private static void AssertMirrored(Transform first, Transform second)
        {
            Assert.That(first.position.x, Is.EqualTo(-second.position.x).Within(Tolerance));
            Assert.That(first.position.y, Is.EqualTo(second.position.y).Within(Tolerance));
            Assert.That(first.position.z, Is.EqualTo(second.position.z).Within(Tolerance));
            AssertVector3(first.localScale, second.localScale, first.name + " mirrored scale");
            Assert.That(first.eulerAngles.z, Is.EqualTo(second.eulerAngles.z).Within(Tolerance));
        }

        private static Bounds CombinedBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0), $"{root.name} has no renderers.");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static bool ContainsPoint(Transform root, Vector2 point) =>
            root.GetComponentsInChildren<BoxCollider2D>(true)
                .Any(collider => collider.bounds.Contains(new Vector3(point.x, point.y, collider.bounds.center.z)));

        private static void AssertBounds(
            Bounds bounds,
            float minimumX,
            float maximumX,
            float minimumY,
            float maximumY)
        {
            Assert.That(bounds.min.x, Is.EqualTo(minimumX).Within(Tolerance));
            Assert.That(bounds.max.x, Is.EqualTo(maximumX).Within(Tolerance));
            Assert.That(bounds.min.y, Is.EqualTo(minimumY).Within(Tolerance));
            Assert.That(bounds.max.y, Is.EqualTo(maximumY).Within(Tolerance));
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

        private static Transform Require(Scene scene, string name)
        {
            Transform result = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform => transform.name == name);
            Assert.That(result, Is.Not.Null, $"Scene object {name} is missing.");
            return result;
        }

        private static Transform RequireChild(Transform root, string path)
        {
            Transform child = root.Find(path);
            Assert.That(child, Is.Not.Null, $"{root.name}/{path} is missing.");
            return child;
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
