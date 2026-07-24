using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Environment;
using AngleZero.Map;
using AngleZero.Player;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Replaces Step 12-5's two exterior reservation closures and the exact legacy test wall
    /// with the ten formal LaunchMap destructible-wall placements. This builder owns only its
    /// generated root and never recreates fixed structure, objectives, combatants, HUD, or Fog.
    /// </summary>
    public static class Step12_6DestructibleWallBuilder
    {
        public const string GeneratedRootName = "Stage12_6_DestructibleWalls_Generated";

        private const string FoundationRootName = "Stage12_4_Generated";
        private const string InteriorRootName = "Stage12_5_Interior_Generated";
        private const string ReservedClosuresRootName = "ReservedBreachClosures";
        private const string LegacyWallName = "DestructibleWall_Generated";
        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string DestructibleWallPrefabPath =
            "Assets/_Project/Prefabs/DestructibleWall.prefab";
        private const float Tolerance = 0.001f;

        public static GameObject Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 12-6 requires a valid loaded scene.", nameof(scene));

            Transform foundation = RequireUniqueSceneObject(scene, FoundationRootName);
            Transform interior = RequireUniqueSceneObject(scene, InteriorRootName);
            if (foundation == null || interior == null)
                throw new InvalidOperationException(
                    "Step 12-4 and Step 12-5 generated roots are required before Step 12-6.");

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            ValidateFormalDefinitions(layout);
            RemoveReservedClosures(interior, layout);
            RemoveExactLegacyWall(scene);

            GameObject[] existingRoots = scene.GetRootGameObjects()
                .Where(root => root.name == GeneratedRootName)
                .ToArray();
            if (existingRoots.Length > 1)
                throw new InvalidOperationException("Duplicate Step 12-6 roots must be resolved explicitly.");
            if (existingRoots.Length == 1)
                UnityEngine.Object.DestroyImmediate(existingRoots[0]);

            GameObject wallPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(DestructibleWallPrefabPath);
            if (wallPrefab == null)
                throw new InvalidOperationException(
                    $"Missing required destructible-wall prefab: {DestructibleWallPrefabPath}");
            if (wallPrefab.GetComponent<DestructibleWall>() == null)
                throw new InvalidOperationException("DestructibleWall.prefab has no DestructibleWall component.");
            if (wallPrefab.GetComponent<MinimapStageElement>() == null)
                throw new InvalidOperationException(
                    "DestructibleWall.prefab must carry MinimapStageElement.");

            var root = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            DestructibleWallDefinition[][] pairs = BuildPairs(layout).ToArray();
            for (int pairIndex = 0; pairIndex < pairs.Length; pairIndex++)
            {
                Transform pairRoot = CreateContainer(
                    root.transform,
                    $"Pair_{pairIndex + 1:00}");
                foreach (DestructibleWallDefinition definition in pairs[pairIndex]
                             .OrderBy(item => item.Position.x))
                {
                    SpawnWall(wallPrefab, pairRoot, definition);
                }
            }

            DestructibleWall[] spawned = root.GetComponentsInChildren<DestructibleWall>(true);
            if (spawned.Length != layout.DestructibleWalls.Count)
            {
                throw new InvalidOperationException(
                    $"Step 12-6 spawned {spawned.Length}/{layout.DestructibleWalls.Count} walls.");
            }
            if (spawned.Select(wall => wall.name).Distinct(StringComparer.Ordinal).Count()
                != spawned.Length)
            {
                throw new InvalidOperationException("Step 12-6 generated duplicate wall IDs.");
            }
            WirePlayerBreachItemUser(scene, spawned);

            EditorSceneManager.MarkSceneDirty(scene);
            return root;
        }

        private static void ValidateFormalDefinitions(MapLayoutDefinition layout)
        {
            if (layout.DestructibleWalls.Count != 10)
                throw new InvalidOperationException(
                    $"LaunchMap must define exactly 10 destructible walls, not {layout.DestructibleWalls.Count}.");

            var byId = layout.DestructibleWalls.ToDictionary(
                definition => definition.Id,
                StringComparer.Ordinal);
            foreach (DestructibleWallDefinition definition in layout.DestructibleWalls)
            {
                if (!byId.TryGetValue(definition.MirrorId, out DestructibleWallDefinition mirror))
                    throw new InvalidOperationException(
                        $"{definition.Id} references missing mirror {definition.MirrorId}.");
                if (!string.Equals(mirror.MirrorId, definition.Id, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"{definition.Id}/{mirror.Id} do not reference each other.");
                if (definition.PrefabKind != LayoutPrefabKind.DestructibleWall ||
                    definition.PlacementStepId != "12-6")
                {
                    throw new InvalidOperationException(
                        $"{definition.Id} is not a formal Step 12-6 destructible-wall definition.");
                }
            }
        }

        private static IEnumerable<DestructibleWallDefinition[]> BuildPairs(
            MapLayoutDefinition layout)
        {
            var byId = layout.DestructibleWalls.ToDictionary(
                definition => definition.Id,
                StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (DestructibleWallDefinition definition in layout.DestructibleWalls
                         .OrderBy(item => item.Id, StringComparer.Ordinal))
            {
                if (!visited.Add(definition.Id))
                    continue;

                DestructibleWallDefinition mirror = byId[definition.MirrorId];
                visited.Add(mirror.Id);
                yield return new[] { definition, mirror };
            }
        }

        private static void RemoveReservedClosures(
            Transform interior,
            MapLayoutDefinition layout)
        {
            Transform closuresRoot = interior.Find(ReservedClosuresRootName);
            if (closuresRoot == null)
                throw new InvalidOperationException(
                    $"{InteriorRootName}/{ReservedClosuresRootName} is missing.");

            MapElementDefinition[] reservations = layout.FixedStructures
                .Where(definition =>
                    definition.Id.StartsWith(
                        "reserved_breach_closure_", StringComparison.Ordinal) &&
                    definition.PlacementStepId == "12-5")
                .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                .ToArray();
            if (reservations.Length != 2)
                throw new InvalidOperationException(
                    $"Expected two Step 12-5 exterior reservations, found {reservations.Length}.");

            Transform[] children = closuresRoot.Cast<Transform>().ToArray();
            string[] unknown = children
                .Select(child => child.name)
                .Except(reservations.Select(definition => definition.Id), StringComparer.Ordinal)
                .ToArray();
            if (unknown.Length > 0)
            {
                throw new InvalidOperationException(
                    $"ReservedBreachClosures contains unrelated objects: {string.Join(", ", unknown)}");
            }

            foreach (MapElementDefinition reservation in reservations)
            {
                Transform instance = closuresRoot.Find(reservation.Id);
                if (instance == null)
                    continue;

                bool exactReservation =
                    Approximately(instance.position, reservation.Position) &&
                    Approximately(instance.localScale,
                        new Vector3(reservation.Size.x, reservation.Size.y, 1f)) &&
                    instance.GetComponent<BoxCollider2D>() != null &&
                    instance.GetComponent<MinimapStageElement>() != null &&
                    instance.GetComponent<DestructibleWall>() == null &&
                    string.Equals(
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance.gameObject),
                        WallPrefabPath,
                        StringComparison.Ordinal);
                if (!exactReservation)
                {
                    throw new InvalidOperationException(
                        $"{reservation.Id} no longer matches its formal temporary closure; refusing to delete it.");
                }

                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }
        }

        private static void RemoveExactLegacyWall(Scene scene)
        {
            Transform legacy = RequireUniqueSceneObject(scene, LegacyWallName);
            if (legacy == null)
                return;

            bool exactLegacy =
                legacy.parent == null &&
                Approximately(legacy.position, new Vector3(-2f, 0f, 0f)) &&
                Approximately(legacy.localScale, new Vector3(0.3f, 3f, 1f)) &&
                legacy.GetComponent<DestructibleWall>() != null &&
                legacy.GetComponent<MinimapStageElement>() != null &&
                string.Equals(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(legacy.gameObject),
                    DestructibleWallPrefabPath,
                    StringComparison.Ordinal);
            if (!exactLegacy)
            {
                throw new InvalidOperationException(
                    "DestructibleWall_Generated no longer matches the exact legacy test wall; refusing to delete it.");
            }

            UnityEngine.Object.DestroyImmediate(legacy.gameObject);
        }

        private static void SpawnWall(
            GameObject prefab,
            Transform parent,
            DestructibleWallDefinition definition)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = definition.Id;
            instance.transform.position = definition.Position;
            instance.transform.rotation = Quaternion.Euler(
                0f, 0f, definition.RotationDegrees);
            instance.transform.localScale =
                new Vector3(definition.Size.x, definition.Size.y, 1f);
            instance.GetComponent<DestructibleWall>().InitializeGeometry();
        }

        private static void WirePlayerBreachItemUser(
            Scene scene,
            IEnumerable<DestructibleWall> walls)
        {
            Transform player = RequireUniqueSceneObject(scene, "Player");
            BreachItemUser user = player?.GetComponent<BreachItemUser>();
            if (user == null)
                throw new InvalidOperationException("Player BreachItemUser is missing.");

            DestructibleWall[] orderedWalls = walls
                .OrderBy(wall => wall.name, StringComparer.Ordinal)
                .ToArray();
            var serializedUser = new SerializedObject(user);
            SerializedProperty trackedWalls = serializedUser.FindProperty("trackedWalls");
            trackedWalls.arraySize = orderedWalls.Length;
            for (int index = 0; index < orderedWalls.Length; index++)
            {
                trackedWalls.GetArrayElementAtIndex(index).objectReferenceValue =
                    orderedWalls[index];
            }
            serializedUser.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform CreateContainer(Transform parent, string name)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            return container.transform;
        }

        private static Transform RequireUniqueSceneObject(Scene scene, string name)
        {
            Transform[] matches = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(transform => transform.name == name)
                .ToArray();
            if (matches.Length > 1)
                throw new InvalidOperationException($"Scene contains duplicate {name} objects.");
            return matches.SingleOrDefault();
        }

        private static bool Approximately(Vector3 first, Vector3 second) =>
            Mathf.Abs(first.x - second.x) <= Tolerance &&
            Mathf.Abs(first.y - second.y) <= Tolerance &&
            Mathf.Abs(first.z - second.z) <= Tolerance;
    }

    public static class Step12_6DestructibleWallBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-6 Destructible Walls")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_6DestructibleWallBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-6 ten formal destructible walls applied.");
        }
    }
}
