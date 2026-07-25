using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Map;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Gameplay AI Pass 1: builds the fixed map's hand-placed Navigation Graph (NavigationGraph +
    /// NavWaypoint, both authored in an earlier session -- see their own doc comments for why this
    /// map uses a small hand-placed graph rather than a NavMesh) and wires it onto every Bot that
    /// does cross-room movement, so BotAI's own MoveTowardDestination (follow-rejoin and patrol)
    /// can route around a wall instead of walking straight at a destination on the far side of one.
    /// defender_bot_01 (the legacy "Bot" GameObject) is deliberately left unwired -- Step 3-2's own
    /// ConfigureDefenderBot01 doc explains why a large body of pre-Phase-3 tests pin that exact
    /// GameObject's position/behavior and must not be disturbed.
    /// </summary>
    public static class GameplayAIPass1NavigationBuilder
    {
        public const string GraphRootName = "NavigationGraph";

        // Every doorway a Bot might need to route through, lifted directly from
        // MapLayoutCatalog.LaunchMap by Id so this graph can never silently drift out of sync with
        // the map's own real geometry.
        private static readonly string[] CatalogDoorwayWaypointIds =
        {
            "fixed_door_west_north",
            "fixed_door_east_north",
            "fixed_door_interior_site_west",
            "fixed_door_interior_site_east",
            "fixed_door_interior_north_west",
            "fixed_door_interior_north_east",
            "fixed_door_interior_south_west",
            "fixed_door_interior_south_east",
            "fixed_door_interior_north_site_west",
            "fixed_door_interior_north_site_east",
            "fixed_door_interior_south_site_west",
            "fixed_door_interior_south_site_east",
            "fixed_door_interior_north_axis",
            "fixed_door_interior_south_axis",
        };

        private static readonly string[] CatalogSiteWaypointIds = { "site_west", "site_east" };

        // A handful of open-floor junctions/landmarks that aren't formal catalog elements in their
        // own right (map center, the two connector midpoints, the west outdoor entrance lane) but
        // are useful intermediate nodes for routing between the doorways above.
        private static readonly (string name, Vector2 position)[] ExtraWaypoints =
        {
            ("wp_center", new Vector2(0f, 0f)),
            ("wp_north_connector", new Vector2(0f, 8f)),
            ("wp_south_connector", new Vector2(0f, -8f)),
            ("wp_west_entrance_lane", new Vector2(-20f, 8f)),

            // Fix (壁角でのBot詰まり): fixed_door_west_north/east_north sit exactly on the
            // building's own exterior wall centerline (x=-18/+18) -- the single sharpest turns on
            // the map, since a Bot must swing a genuine ~90 degree corner right at that doorway to
            // go from north-south outdoor-lane travel to east-west indoor travel (or the reverse).
            // A single waypoint sitting on the corner itself gave routes nothing to actually turn
            // around: whichever node came after it, the Bot's straight line away from the corner
            // could clip the flanking wall in the first instants of that turn. These four points
            // bracket each doorway on its own outdoor and indoor sides -- "入口手前 / (existing
            // door-center waypoint) / 曲がった先" -- so a route naturally goes lane-side point ->
            // door center -> room-side point instead of cutting straight through the corner.
            ("wp_west_entrance_before", new Vector2(-19.5f, 8f)),
            ("wp_west_entrance_after", new Vector2(-14f, 8f)),
            ("wp_east_entrance_before", new Vector2(19.5f, 8f)),
            ("wp_east_entrance_after", new Vector2(14f, 8f)),
        };

        public static GameObject Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Gameplay AI Pass 1 requires a valid loaded scene.", nameof(scene));

            GameObject existing = scene.GetRootGameObjects().SingleOrDefault(root => root.name == GraphRootName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var root = new GameObject(GraphRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var graph = root.AddComponent<NavigationGraph>();

            var graphSo = new SerializedObject(graph);
            graphSo.FindProperty("obstructionMask").intValue =
                (1 << LayerMask.NameToLayer(PhysicsLayers.Wall)) |
                (1 << LayerMask.NameToLayer(PhysicsLayers.WallBlocking));
            graphSo.ApplyModifiedPropertiesWithoutUndo();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;

            foreach (string id in CatalogDoorwayWaypointIds)
            {
                MapElementDefinition door = layout.FixedStructures.Single(item => item.Id == id);
                CreateWaypoint(root.transform, id, door.Position);
            }
            foreach (string id in CatalogSiteWaypointIds)
            {
                BombSiteDefinition site = layout.BombSites.Single(item => item.Id == id);
                CreateWaypoint(root.transform, id, site.Position);
            }
            foreach ((string name, Vector2 position) in ExtraWaypoints)
                CreateWaypoint(root.transform, name, new Vector3(position.x, position.y, 0f));

            return root;
        }

        private static void CreateWaypoint(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<NavWaypoint>();
        }

        /// <summary>
        /// Wires the graph onto every Bot that already does cross-room movement (the two attacker
        /// followers and the two dynamically-targeting defenders). defender_bot_03's own patrol
        /// destination is left exactly as Step 3-2's own bootstrap set it (a small in-place
        /// oscillation at its spawn) -- widening it is a separate, still-open follow-up, not part
        /// of this pass's own minimal wiring.
        /// </summary>
        public static void WireBots(Scene scene, GameObject graphRoot)
        {
            var graph = graphRoot.GetComponent<NavigationGraph>();

            foreach (string name in new[] { "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
            {
                GameObject bot = RequireRoot(scene, name);
                var so = new SerializedObject(bot.GetComponent<BotAI>());
                so.FindProperty("navigationGraph").objectReferenceValue = graph;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject match = scene.GetRootGameObjects().SingleOrDefault(root => root.name == name);
            if (match == null)
                throw new InvalidOperationException($"Expected exactly one root {name}.");
            return match;
        }
    }

    public static class GameplayAIPass1NavigationBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Gameplay AI Pass1 Navigation")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject graphRoot = GameplayAIPass1NavigationBuilder.Rebuild(scene);
            GameplayAIPass1NavigationBuilder.WireBots(scene, graphRoot);

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Gameplay AI Pass 1 navigation graph applied.");
        }
    }
}
