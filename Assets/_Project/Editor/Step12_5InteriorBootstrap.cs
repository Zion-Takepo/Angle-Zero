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
    /// Step 12-5 owns only Stage12_5_Interior_Generated and the exact legacy Step 4 wall root.
    /// All geometry is instantiated from MapLayoutCatalog.LaunchMap so Step 12-6 can replace
    /// reserved closures without searching for anonymous scene objects.
    /// </summary>
    public static class Step12_5InteriorBuilder
    {
        public const string GeneratedRootName = "Stage12_5_Interior_Generated";

        private const string FoundationRootName = "Stage12_4_Generated";
        private const string DestructibleWallsRootName =
            "Stage12_6_DestructibleWalls_Generated";
        private const string LegacyFixedWallRootName = "Walls_Generated";
        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string StepId = "12-5";
        private const float Tolerance = 0.001f;

        public static GameObject Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 12-5 requires a valid loaded scene.", nameof(scene));
            if (!scene.GetRootGameObjects().Any(root => root.name == FoundationRootName))
                throw new InvalidOperationException("Step 12-4 foundation is required before Step 12-5.");

            RemoveExactLegacyFixedWall(scene);

            GameObject[] existingRoots = scene.GetRootGameObjects()
                .Where(root => root.name == GeneratedRootName)
                .ToArray();
            if (existingRoots.Length > 1)
                throw new InvalidOperationException("Duplicate Step 12-5 roots must be resolved explicitly.");
            if (existingRoots.Length == 1)
                UnityEngine.Object.DestroyImmediate(existingRoots[0]);

            var root = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Transform roomsRoot = CreateContainer(root.transform, "Rooms");
            Transform corridorsRoot = CreateContainer(root.transform, "Corridors");
            Transform wallsRoot = CreateContainer(root.transform, "InteriorWalls");
            Transform coversRoot = CreateContainer(root.transform, "FixedCovers");
            Transform closuresRoot = CreateContainer(root.transform, "ReservedBreachClosures");
            bool formalDestructibleWallsExist = scene.GetRootGameObjects()
                .Any(sceneRoot => sceneRoot.name == DestructibleWallsRootName);

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            Sprite surfaceSprite =
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefabPath);
            if (wallPrefab == null)
                throw new InvalidOperationException($"Missing required fixed-wall prefab: {WallPrefabPath}");
            if (wallPrefab.GetComponent<MinimapStageElement>() == null)
                throw new InvalidOperationException("Wall.prefab must carry MinimapStageElement.");

            BuildRegionSurfaces(
                layout,
                MapRegionKind.IndoorRoom,
                roomsRoot,
                surfaceSprite,
                new Color(0.18f, 0.2f, 0.24f, 1f),
                sortingOrder: -18);
            BuildRegionSurfaces(
                layout,
                MapRegionKind.IndoorCorridor,
                corridorsRoot,
                surfaceSprite,
                new Color(0.22f, 0.24f, 0.28f, 1f),
                sortingOrder: -17);

            MapElementDefinition[] definitions = layout.FixedStructures
                .Where(item => item.PlacementStepId == StepId)
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray();
            foreach (MapElementDefinition definition in definitions)
            {
                if (formalDestructibleWallsExist && IsReservedClosure(definition))
                    continue;
                if (definition.PrefabKind == LayoutPrefabKind.None)
                    continue;
                if (definition.PrefabKind != LayoutPrefabKind.Wall)
                {
                    throw new InvalidOperationException(
                        $"Unsupported Step 12-5 prefab kind on {definition.Id}: {definition.PrefabKind}");
                }

                Transform parent;
                if (definition.ElementKind == MapElementKind.IndoorFixedWall)
                    parent = wallsRoot;
                else if (definition.ElementKind == MapElementKind.FixedCover)
                    parent = coversRoot;
                else if (IsReservedClosure(definition))
                    parent = closuresRoot;
                else
                    throw new InvalidOperationException(
                        $"Unclassified Step 12-5 wall definition: {definition.Id}");

                SpawnFixedWall(wallPrefab, parent, definition);
            }

            int expectedWallInstances = definitions.Count(
                definition =>
                    definition.PrefabKind == LayoutPrefabKind.Wall &&
                    (!formalDestructibleWallsExist || !IsReservedClosure(definition)));
            int actualWallInstances =
                wallsRoot.childCount + coversRoot.childCount + closuresRoot.childCount;
            if (actualWallInstances != expectedWallInstances)
            {
                throw new InvalidOperationException(
                    $"Step 12-5 spawned {actualWallInstances}/{expectedWallInstances} wall definitions.");
            }

            return root;
        }

        private static void RemoveExactLegacyFixedWall(Scene scene)
        {
            GameObject legacyRoot = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == LegacyFixedWallRootName);
            if (legacyRoot == null)
                return;

            BoxCollider2D[] colliders = legacyRoot.GetComponentsInChildren<BoxCollider2D>(true);
            Transform[] directChildren = legacyRoot.transform.Cast<Transform>().ToArray();
            bool exactLegacyObject =
                directChildren.Length == 1 &&
                colliders.Length == 1 &&
                directChildren[0] == colliders[0].transform &&
                directChildren[0].name == "Wall" &&
                Approximately(directChildren[0].position, new Vector3(2f, 0f, 0f)) &&
                Approximately(directChildren[0].localScale, new Vector3(0.3f, 3f, 1f));
            if (!exactLegacyObject)
            {
                throw new InvalidOperationException(
                    "Walls_Generated no longer matches the exact legacy Step 4 wall; refusing to delete it.");
            }

            UnityEngine.Object.DestroyImmediate(legacyRoot);
        }

        private static void BuildRegionSurfaces(
            MapLayoutDefinition layout,
            MapRegionKind kind,
            Transform parent,
            Sprite sprite,
            Color color,
            int sortingOrder)
        {
            foreach (MapRegionDefinition region in layout.Regions
                         .Where(item => item.RegionKind == kind)
                         .OrderBy(item => item.Id, StringComparer.Ordinal))
            {
                CreateSurface(
                    parent,
                    region.Id,
                    region.Position,
                    region.Size,
                    sprite,
                    color,
                    sortingOrder);
            }
        }

        private static bool IsReservedClosure(MapElementDefinition definition) =>
            definition.Id.StartsWith("reserved_breach_closure_", StringComparison.Ordinal);

        private static Transform CreateContainer(Transform parent, string name)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            return container.transform;
        }

        private static void CreateSurface(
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
        }

        private static void SpawnFixedWall(
            GameObject wallPrefab,
            Transform parent,
            MapElementDefinition definition)
        {
            var wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, parent);
            wall.name = definition.Id;
            wall.transform.position = definition.Position;
            wall.transform.localScale =
                new Vector3(definition.Size.x, definition.Size.y, 1f);
        }

        private static bool Approximately(Vector3 first, Vector3 second) =>
            Mathf.Abs(first.x - second.x) <= Tolerance &&
            Mathf.Abs(first.y - second.y) <= Tolerance &&
            Mathf.Abs(first.z - second.z) <= Tolerance;
    }

    public static class Step12_5InteriorBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-5 Interior")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_5InteriorBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-5 indoor rooms, corridors, fixed cover, and reservations applied.");
        }
    }
}
