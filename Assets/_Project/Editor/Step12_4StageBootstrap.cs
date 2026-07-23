using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Map;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-4 scene builder. It owns only Stage12_4_Generated, so rebuilding cannot remove
    /// legacy test walls or any object reserved for Step 12-5 and later.
    /// </summary>
    public static class Step12_4StageBuilder
    {
        public const string GeneratedRootName = "Stage12_4_Generated";

        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string StepId = "12-4";
        private const float Epsilon = 0.0001f;

        public static GameObject Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 12-4 requires a valid loaded scene.", nameof(scene));

            GameObject existing = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == GeneratedRootName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var root = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Transform floorRoot = CreateContainer(root.transform, "Floor");
            Transform outerWallsRoot = CreateContainer(root.transform, "OuterWalls");
            Transform buildingShellRoot = CreateContainer(root.transform, "BuildingShell");
            Transform outdoorRoutesRoot = CreateContainer(root.transform, "OutdoorRoutes");

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            Sprite surfaceSprite =
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefabPath);
            if (wallPrefab == null)
                throw new InvalidOperationException($"Missing required fixed-wall prefab: {WallPrefabPath}");
            if (wallPrefab.GetComponent<MinimapStageElement>() == null)
                throw new InvalidOperationException("Wall.prefab must carry MinimapStageElement from Fix19.");

            CreateSurface(
                floorRoot,
                "launch_map_floor",
                new Vector3(layout.Center.x, layout.Center.y, layout.WorldZ),
                new Vector2(layout.Width, layout.Height),
                surfaceSprite,
                new Color(0.12f, 0.14f, 0.17f, 1f),
                sortingOrder: -20);

            BuildPerimeter(layout, wallPrefab, outerWallsRoot);
            BuildBuildingShell(layout, wallPrefab, buildingShellRoot);
            BuildOutdoorRoutes(layout, surfaceSprite, outdoorRoutesRoot);
            return root;
        }

        private static void BuildPerimeter(
            MapLayoutDefinition layout,
            GameObject wallPrefab,
            Transform parent)
        {
            MapElementDefinition[] perimeterDefinitions = layout.FixedStructures
                .Where(item =>
                    item.PlacementStepId == StepId &&
                    item.ElementKind == MapElementKind.PerimeterWall)
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray();
            if (perimeterDefinitions.Length != 4)
                throw new InvalidOperationException("LaunchMap must define exactly four Step 12-4 perimeter walls.");

            foreach (MapElementDefinition definition in perimeterDefinitions)
                SpawnFixedWall(wallPrefab, parent, definition.Id, definition.Position, definition.Size);
        }

        private static void BuildBuildingShell(
            MapLayoutDefinition layout,
            GameObject wallPrefab,
            Transform parent)
        {
            Vector2 half = layout.BuildingSize * 0.5f;
            float minimumX = layout.BuildingCenter.x - half.x;
            float maximumX = layout.BuildingCenter.x + half.x;
            float minimumY = layout.BuildingCenter.y - half.y;
            float maximumY = layout.BuildingCenter.y + half.y;

            MapElementDefinition[] perimeter = layout.FixedStructures
                .Where(item => item.ElementKind == MapElementKind.PerimeterWall)
                .ToArray();
            float verticalThickness = perimeter
                .Where(item => item.Size.x < item.Size.y)
                .Select(item => item.Size.x)
                .Distinct()
                .Single();
            float horizontalThickness = perimeter
                .Where(item => item.Size.y < item.Size.x)
                .Select(item => item.Size.y)
                .Distinct()
                .Single();

            BuildVerticalSide(
                layout,
                wallPrefab,
                parent,
                "west",
                minimumX + verticalThickness * 0.5f,
                minimumX,
                minimumY,
                maximumY,
                verticalThickness);
            BuildVerticalSide(
                layout,
                wallPrefab,
                parent,
                "east",
                maximumX - verticalThickness * 0.5f,
                maximumX,
                minimumY,
                maximumY,
                verticalThickness);

            SpawnFixedWall(
                wallPrefab,
                parent,
                "building_shell_north",
                new Vector3(
                    layout.BuildingCenter.x,
                    maximumY - horizontalThickness * 0.5f,
                    layout.WorldZ),
                new Vector2(layout.BuildingSize.x, horizontalThickness));
            SpawnFixedWall(
                wallPrefab,
                parent,
                "building_shell_south",
                new Vector3(
                    layout.BuildingCenter.x,
                    minimumY + horizontalThickness * 0.5f,
                    layout.WorldZ),
                new Vector2(layout.BuildingSize.x, horizontalThickness));
        }

        private static void BuildVerticalSide(
            MapLayoutDefinition layout,
            GameObject wallPrefab,
            Transform parent,
            string sideName,
            float wallCenterX,
            float boundaryX,
            float minimumY,
            float maximumY,
            float thickness)
        {
            List<Vector2> openings = ExteriorOpeningIntervals(layout, boundaryX, minimumY, maximumY);
            float cursor = minimumY;
            int segmentIndex = 0;
            foreach (Vector2 opening in openings)
            {
                AddVerticalSegment(cursor, opening.x);
                cursor = Mathf.Max(cursor, opening.y);
            }
            AddVerticalSegment(cursor, maximumY);

            void AddVerticalSegment(float segmentMinimumY, float segmentMaximumY)
            {
                float length = segmentMaximumY - segmentMinimumY;
                if (length <= Epsilon)
                    return;

                SpawnFixedWall(
                    wallPrefab,
                    parent,
                    $"building_shell_{sideName}_{segmentIndex:00}",
                    new Vector3(
                        wallCenterX,
                        (segmentMinimumY + segmentMaximumY) * 0.5f,
                        layout.WorldZ),
                    new Vector2(thickness, length));
                segmentIndex++;
            }
        }

        private static List<Vector2> ExteriorOpeningIntervals(
            MapLayoutDefinition layout,
            float boundaryX,
            float minimumY,
            float maximumY)
        {
            IEnumerable<MapElementDefinition> doorways = layout.FixedStructures
                .Where(item =>
                    item.ElementKind == MapElementKind.Doorway &&
                    Mathf.Abs(item.Position.x - boundaryX) <= layout.GridSize);
            IEnumerable<MapElementDefinition> reservedExteriorBreaches = layout.DestructibleWalls
                .Where(item =>
                    Mathf.Abs(item.Position.x - boundaryX) <= layout.GridSize &&
                    item.ConnectedRegionIds.Any(regionId => regionId.Contains("outdoor")));

            var intervals = doorways
                .Concat<MapElementDefinition>(reservedExteriorBreaches)
                .Select(item => new Vector2(
                    Mathf.Max(minimumY, item.Position.y - item.Size.y * 0.5f),
                    Mathf.Min(maximumY, item.Position.y + item.Size.y * 0.5f)))
                .Where(interval => interval.y - interval.x > Epsilon)
                .OrderBy(interval => interval.x)
                .ToList();

            var merged = new List<Vector2>();
            foreach (Vector2 interval in intervals)
            {
                if (merged.Count == 0 || interval.x > merged[^1].y + Epsilon)
                {
                    merged.Add(interval);
                    continue;
                }

                Vector2 previous = merged[^1];
                previous.y = Mathf.Max(previous.y, interval.y);
                merged[^1] = previous;
            }
            return merged;
        }

        private static void BuildOutdoorRoutes(
            MapLayoutDefinition layout,
            Sprite surfaceSprite,
            Transform parent)
        {
            MapRegionDefinition[] routes = layout.Regions
                .Where(region => region.RegionKind == MapRegionKind.OutdoorLane)
                .OrderBy(region => region.Id, StringComparer.Ordinal)
                .ToArray();
            foreach (MapRegionDefinition route in routes)
            {
                CreateSurface(
                    parent,
                    route.Id,
                    route.Position,
                    route.Size,
                    surfaceSprite,
                    new Color(0.2f, 0.24f, 0.28f, 1f),
                    sortingOrder: -19);
            }
        }

        private static Transform CreateContainer(Transform parent, string name)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            return container.transform;
        }

        private static GameObject CreateSurface(
            Transform parent,
            string name,
            Vector3 position,
            Vector2 size,
            Sprite sprite,
            Color color,
            int sortingOrder)
        {
            var surface = new GameObject(name);
            surface.transform.SetParent(parent, false);
            surface.transform.position = position;
            surface.transform.localScale = new Vector3(size.x, size.y, 1f);

            var renderer = surface.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Vector2.one;
            renderer.sortingOrder = sortingOrder;
            surface.AddComponent<MinimapStageElement>();
            return surface;
        }

        private static GameObject SpawnFixedWall(
            GameObject wallPrefab,
            Transform parent,
            string name,
            Vector3 position,
            Vector2 size)
        {
            var wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, parent);
            wall.name = name;
            wall.transform.position = position;
            wall.transform.localScale = new Vector3(size.x, size.y, 1f);
            return wall;
        }
    }

    public static class Step12_4StageBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-4 Stage Foundation")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_4StageBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-4 floor, perimeter, building shell, and outdoor routes applied.");
        }
    }
}
