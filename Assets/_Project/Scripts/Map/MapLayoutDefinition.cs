using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;

namespace AngleZero.Map
{
    public enum MapSymmetryAxis
    {
        VerticalX,
    }

    public enum SymmetryMode
    {
        MirroredPair,
        SelfSymmetric,
        AsymmetricAllowed,
    }

    public enum MapRegionKind
    {
        BuildingEnvelope,
        IndoorRoom,
        IndoorCorridor,
        OutdoorLane,
    }

    public enum MapElementKind
    {
        PerimeterWall,
        BuildingExteriorWall,
        IndoorFixedWall,
        FixedCover,
        Doorway,
        DestructibleWall,
        BombSite,
        PlayerSpawn,
        BotSpawn,
    }

    public enum LayoutPrefabKind
    {
        None,
        Wall,
        DestructibleWall,
        BombSite,
        Player,
        Bot,
    }

    public enum WallOrientation
    {
        Horizontal,
        Vertical,
    }

    public enum DestructionIntent
    {
        NewLineOfSight,
        NewMovementRoute,
        Both,
    }

    public enum SpawnRole
    {
        Player,
        Bot,
    }

    /// <summary>
    /// Logical area used by later placement, reachability, camera, minimap, and validation work.
    /// Size is the final axis-aligned world footprint, not a prefab-local scale.
    /// </summary>
    public sealed class MapRegionDefinition
    {
        public string Id { get; }
        public MapRegionKind RegionKind { get; }
        public Vector3 Position { get; }
        public Vector2 Size { get; }
        public float RotationDegrees { get; }
        public SymmetryMode SymmetryMode { get; }
        public string MirrorId { get; }
        public string PlacementIntent { get; }

        public MapRegionDefinition(
            string id,
            MapRegionKind regionKind,
            Vector3 position,
            Vector2 size,
            SymmetryMode symmetryMode,
            string mirrorId,
            string placementIntent)
        {
            Id = id;
            RegionKind = regionKind;
            Position = position;
            Size = size;
            RotationDegrees = 0f;
            SymmetryMode = symmetryMode;
            MirrorId = mirrorId;
            PlacementIntent = placementIntent;
        }
    }

    /// <summary>
    /// Shared placement contract. Later editor builders consume these values directly instead of
    /// duplicating coordinates in bootstrap code.
    /// </summary>
    public class MapElementDefinition
    {
        public string Id { get; }
        public MapElementKind ElementKind { get; }
        public Vector3 Position { get; }
        public Vector2 Size { get; }
        public float RotationDegrees { get; }
        public SymmetryMode SymmetryMode { get; }
        public string MirrorId { get; }
        public bool IsOnSymmetryAxis =>
            SymmetryMode == AngleZero.Map.SymmetryMode.SelfSymmetric;
        public IReadOnlyList<string> ConnectedRegionIds { get; }
        public string PlacementIntent { get; }
        public LayoutPrefabKind PrefabKind { get; }
        public string PlacementStepId { get; }

        public MapElementDefinition(
            string id,
            MapElementKind elementKind,
            Vector3 position,
            Vector2 size,
            float rotationDegrees,
            SymmetryMode symmetryMode,
            string mirrorId,
            IEnumerable<string> connectedRegionIds,
            string placementIntent,
            LayoutPrefabKind prefabKind,
            string placementStepId)
        {
            Id = id;
            ElementKind = elementKind;
            Position = position;
            Size = size;
            RotationDegrees = rotationDegrees;
            SymmetryMode = symmetryMode;
            MirrorId = mirrorId;
            ConnectedRegionIds = ReadOnly(connectedRegionIds);
            PlacementIntent = placementIntent;
            PrefabKind = prefabKind;
            PlacementStepId = placementStepId;
        }

        internal static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> values) =>
            new ReadOnlyCollection<T>(values.ToArray());
    }

    public sealed class DestructibleWallDefinition : MapElementDefinition
    {
        public WallOrientation Orientation { get; }
        public DestructionIntent BreachPurpose { get; }

        public DestructibleWallDefinition(
            string id,
            Vector3 position,
            Vector2 size,
            WallOrientation orientation,
            string mirrorId,
            IEnumerable<string> connectedRegionIds,
            DestructionIntent breachPurpose,
            string placementIntent)
            : base(
                id,
                MapElementKind.DestructibleWall,
                position,
                size,
                0f,
                SymmetryMode.MirroredPair,
                mirrorId,
                connectedRegionIds,
                placementIntent,
                LayoutPrefabKind.DestructibleWall,
                "12-6")
        {
            Orientation = orientation;
            BreachPurpose = breachPurpose;
        }
    }

    public sealed class BombSiteDefinition : MapElementDefinition
    {
        public string PartnerSiteId { get; }

        public BombSiteDefinition(
            string id,
            Vector3 position,
            string regionId,
            string partnerSiteId,
            string placementIntent)
            : base(
                id,
                MapElementKind.BombSite,
                position,
                new Vector2(3f, 3f),
                0f,
                SymmetryMode.MirroredPair,
                partnerSiteId,
                new[] { regionId },
                placementIntent,
                LayoutPrefabKind.BombSite,
                "12-7")
        {
            PartnerSiteId = partnerSiteId;
        }
    }

    public sealed class SpawnDefinition : MapElementDefinition
    {
        public SpawnRole Role { get; }
        public float ClearanceRadius { get; }
        public bool AvoidInitialDirectLineOfSight { get; }
        public IReadOnlyList<MapElementKind> AvoidElementKinds { get; }

        public SpawnDefinition(
            string id,
            SpawnRole role,
            Vector3 position,
            float facingDegrees,
            string regionId,
            float clearanceRadius,
            string placementIntent)
            : base(
                id,
                role == SpawnRole.Player
                    ? MapElementKind.PlayerSpawn
                    : MapElementKind.BotSpawn,
                position,
                new Vector2(0.32f, 0.32f),
                facingDegrees,
                SymmetryMode.AsymmetricAllowed,
                string.Empty,
                new[] { regionId },
                placementIntent,
                role == SpawnRole.Player
                    ? LayoutPrefabKind.Player
                    : LayoutPrefabKind.Bot,
                "12-8")
        {
            Role = role;
            ClearanceRadius = clearanceRadius;
            AvoidInitialDirectLineOfSight = true;
            AvoidElementKinds = ReadOnly(new[]
            {
                MapElementKind.PerimeterWall,
                MapElementKind.BuildingExteriorWall,
                MapElementKind.IndoorFixedWall,
                MapElementKind.DestructibleWall,
                MapElementKind.BombSite,
            });
        }
    }

    /// <summary>
    /// One immutable source of truth for Step 12-4 through Step 12-9. This class stores plans
    /// only; it does not instantiate, move, or modify any scene object.
    /// </summary>
    public sealed class MapLayoutDefinition
    {
        public string MapId { get; }
        public string MapName { get; }
        public float Width { get; }
        public float Height { get; }
        public Vector2 Center { get; }
        public float MinimumX => Center.x - Width * 0.5f;
        public float MaximumX => Center.x + Width * 0.5f;
        public float MinimumY => Center.y - Height * 0.5f;
        public float MaximumY => Center.y + Height * 0.5f;
        public MapSymmetryAxis SymmetryAxis { get; }
        public float SymmetryAxisCoordinate { get; }
        public Vector2 BuildingSize { get; }
        public Vector2 BuildingCenter { get; }
        public float HorizontalOutdoorBandWidth { get; }
        public float VerticalOutdoorBandHeight { get; }
        public float GridSize { get; }
        public float WorldZ { get; }
        public float MinimumIndoorAreaRatio { get; }
        public float MinimumBombSiteStraightLineDistance { get; }
        public float MaximumBombSiteStraightLineDistance { get; }
        public float MinimumBombSitePathDistance { get; }
        public float MaximumBombSitePathDistance { get; }
        public string FinalValidationStepId { get; }
        public IReadOnlyList<MapRegionDefinition> Regions { get; }
        public IReadOnlyList<MapElementDefinition> FixedStructures { get; }
        public IReadOnlyList<DestructibleWallDefinition> DestructibleWalls { get; }
        public IReadOnlyList<BombSiteDefinition> BombSites { get; }
        public IReadOnlyList<SpawnDefinition> Spawns { get; }
        public IReadOnlyList<MapElementDefinition> AllElements { get; }

        public MapLayoutDefinition(
            string mapId,
            string mapName,
            float width,
            float height,
            Vector2 center,
            MapSymmetryAxis symmetryAxis,
            float symmetryAxisCoordinate,
            Vector2 buildingSize,
            Vector2 buildingCenter,
            float horizontalOutdoorBandWidth,
            float verticalOutdoorBandHeight,
            float gridSize,
            float worldZ,
            float minimumIndoorAreaRatio,
            float minimumBombSiteStraightLineDistance,
            float maximumBombSiteStraightLineDistance,
            float minimumBombSitePathDistance,
            float maximumBombSitePathDistance,
            IEnumerable<MapRegionDefinition> regions,
            IEnumerable<MapElementDefinition> fixedStructures,
            IEnumerable<DestructibleWallDefinition> destructibleWalls,
            IEnumerable<BombSiteDefinition> bombSites,
            IEnumerable<SpawnDefinition> spawns)
        {
            MapId = mapId;
            MapName = mapName;
            Width = width;
            Height = height;
            Center = center;
            SymmetryAxis = symmetryAxis;
            SymmetryAxisCoordinate = symmetryAxisCoordinate;
            BuildingSize = buildingSize;
            BuildingCenter = buildingCenter;
            HorizontalOutdoorBandWidth = horizontalOutdoorBandWidth;
            VerticalOutdoorBandHeight = verticalOutdoorBandHeight;
            GridSize = gridSize;
            WorldZ = worldZ;
            MinimumIndoorAreaRatio = minimumIndoorAreaRatio;
            MinimumBombSiteStraightLineDistance = minimumBombSiteStraightLineDistance;
            MaximumBombSiteStraightLineDistance = maximumBombSiteStraightLineDistance;
            MinimumBombSitePathDistance = minimumBombSitePathDistance;
            MaximumBombSitePathDistance = maximumBombSitePathDistance;
            FinalValidationStepId = "12-9";
            Regions = MapElementDefinition.ReadOnly(regions);
            FixedStructures = MapElementDefinition.ReadOnly(fixedStructures);
            DestructibleWalls = MapElementDefinition.ReadOnly(destructibleWalls);
            BombSites = MapElementDefinition.ReadOnly(bombSites);
            Spawns = MapElementDefinition.ReadOnly(spawns);
            AllElements = MapElementDefinition.ReadOnly(
                FixedStructures
                    .Concat<MapElementDefinition>(DestructibleWalls)
                    .Concat(BombSites)
                    .Concat(Spawns));
        }
    }

    /// <summary>
    /// Code-backed catalog fits the existing bootstrap workflow: Runtime owns the data, while
    /// future Editor builders and tests can both consume it without an Editor or asset dependency.
    /// </summary>
    public static class MapLayoutCatalog
    {
        public static MapLayoutDefinition LaunchMap { get; } = CreateLaunchMap();

        private const float WorldZ = 0f;

        private static MapLayoutDefinition CreateLaunchMap()
        {
            var regions = new[]
            {
                Region(
                    "region_building", MapRegionKind.BuildingEnvelope, 0f, 0f, 36f, 32f,
                    SymmetryMode.SelfSymmetric, "region_building",
                    "Indoor envelope; Step 12-5 must prove it occupies at least 55% of the map."),
                Region(
                    "region_outdoor_west", MapRegionKind.OutdoorLane, -20f, 0f, 4f, 44f,
                    SymmetryMode.MirroredPair, "region_outdoor_east",
                    "Four-metre west exterior circulation lane."),
                Region(
                    "region_outdoor_east", MapRegionKind.OutdoorLane, 20f, 0f, 4f, 44f,
                    SymmetryMode.MirroredPair, "region_outdoor_west",
                    "Four-metre east exterior circulation lane."),
                Region(
                    "region_outdoor_north", MapRegionKind.OutdoorLane, 0f, 19f, 36f, 6f,
                    SymmetryMode.SelfSymmetric, "region_outdoor_north",
                    "Six-metre north exterior approach band."),
                Region(
                    "region_outdoor_south", MapRegionKind.OutdoorLane, 0f, -19f, 36f, 6f,
                    SymmetryMode.SelfSymmetric, "region_outdoor_south",
                    "Six-metre south exterior approach band."),
                Region(
                    "region_site_west", MapRegionKind.IndoorRoom, -8f, 0f, 8f, 8f,
                    SymmetryMode.MirroredPair, "region_site_east",
                    "West objective room with multiple breach options."),
                Region(
                    "region_site_east", MapRegionKind.IndoorRoom, 8f, 0f, 8f, 8f,
                    SymmetryMode.MirroredPair, "region_site_west",
                    "East objective room with multiple breach options."),
                Region(
                    "region_north_west", MapRegionKind.IndoorRoom, -10f, 10f, 12f, 8f,
                    SymmetryMode.MirroredPair, "region_north_east",
                    "North-west room cluster."),
                Region(
                    "region_north_east", MapRegionKind.IndoorRoom, 10f, 10f, 12f, 8f,
                    SymmetryMode.MirroredPair, "region_north_west",
                    "North-east room cluster."),
                Region(
                    "region_south_west", MapRegionKind.IndoorRoom, -10f, -10f, 12f, 8f,
                    SymmetryMode.MirroredPair, "region_south_east",
                    "South-west room cluster."),
                Region(
                    "region_south_east", MapRegionKind.IndoorRoom, 10f, -10f, 12f, 8f,
                    SymmetryMode.MirroredPair, "region_south_west",
                    "South-east room cluster."),
                Region(
                    "region_central_corridor", MapRegionKind.IndoorCorridor, 0f, 0f, 4f, 24f,
                    SymmetryMode.SelfSymmetric, "region_central_corridor",
                    "Central north-south rotation corridor."),
                Region(
                    "region_north_connector", MapRegionKind.IndoorCorridor, 0f, 8f, 16f, 4f,
                    SymmetryMode.SelfSymmetric, "region_north_connector",
                    "Cross-connection between the northern room clusters."),
                Region(
                    "region_south_connector", MapRegionKind.IndoorCorridor, 0f, -8f, 16f, 4f,
                    SymmetryMode.SelfSymmetric, "region_south_connector",
                    "Cross-connection between the southern room clusters."),
            };

            var fixedStructures = new List<MapElementDefinition>
            {
                Fixed(
                    "fixed_perimeter_west", MapElementKind.PerimeterWall,
                    -21.85f, 0f, 0.3f, 44f,
                    SymmetryMode.MirroredPair, "fixed_perimeter_east",
                    new[] { "region_outdoor_west" },
                    "West map boundary.", LayoutPrefabKind.Wall, "12-4"),
                Fixed(
                    "fixed_perimeter_east", MapElementKind.PerimeterWall,
                    21.85f, 0f, 0.3f, 44f,
                    SymmetryMode.MirroredPair, "fixed_perimeter_west",
                    new[] { "region_outdoor_east" },
                    "East map boundary.", LayoutPrefabKind.Wall, "12-4"),
                Fixed(
                    "fixed_perimeter_north", MapElementKind.PerimeterWall,
                    0f, 21.85f, 44f, 0.3f,
                    SymmetryMode.SelfSymmetric, "fixed_perimeter_north",
                    new[] { "region_outdoor_north" },
                    "North map boundary.", LayoutPrefabKind.Wall, "12-4"),
                Fixed(
                    "fixed_perimeter_south", MapElementKind.PerimeterWall,
                    0f, -21.85f, 44f, 0.3f,
                    SymmetryMode.SelfSymmetric, "fixed_perimeter_south",
                    new[] { "region_outdoor_south" },
                    "South map boundary.", LayoutPrefabKind.Wall, "12-4"),
                Fixed(
                    "fixed_central_cover", MapElementKind.FixedCover,
                    0f, 4f, 2f, 4f,
                    SymmetryMode.SelfSymmetric, "fixed_central_cover",
                    new[] { "region_central_corridor" },
                    "Axis cover blocks dual-site observation while leaving one-metre side passages.",
                    LayoutPrefabKind.Wall, "12-5"),
                Fixed(
                    "fixed_door_west_north", MapElementKind.Doorway,
                    -18f, 8f, 0.3f, 2f,
                    SymmetryMode.MirroredPair, "fixed_door_east_north",
                    new[] { "region_outdoor_west", "region_north_west" },
                    "Planned west exterior-to-interior entrance.",
                    LayoutPrefabKind.None, "12-5"),
                Fixed(
                    "fixed_door_east_north", MapElementKind.Doorway,
                    18f, 8f, 0.3f, 2f,
                    SymmetryMode.MirroredPair, "fixed_door_west_north",
                    new[] { "region_outdoor_east", "region_north_east" },
                    "Planned east exterior-to-interior entrance.",
                    LayoutPrefabKind.None, "12-5"),
            };

            AddMirroredFixedPair(
                fixedStructures,
                "fixed_cover_site_west", "fixed_cover_site_east",
                MapElementKind.FixedCover, -8f, 2.5f, 2f, 1f,
                new[] { "region_site_west" }, new[] { "region_site_east" },
                "Site-room cover offset from the future objective footprint.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_cover_north_west", "fixed_cover_north_east",
                MapElementKind.FixedCover, -12f, 10f, 2f, 1f,
                new[] { "region_north_west" }, new[] { "region_north_east" },
                "Northern room cover with circulation on every side.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_cover_south_west", "fixed_cover_south_east",
                MapElementKind.FixedCover, -12f, -10f, 2f, 1f,
                new[] { "region_south_west" }, new[] { "region_south_east" },
                "Southern room cover with circulation on every side.");

            // Vertical room/corridor dividers. Their intervals exclude the two formal
            // Step 12-6 reservations at y=-8/+8, normal doors at y=-11/+11, and site doors at y=2.
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_south_outer",
                "fixed_interior_vertical_east_south_outer",
                MapElementKind.IndoorFixedWall, -4f, -12.75f, 0.3f, 2.5f,
                new[] { "region_south_west", "region_central_corridor" },
                new[] { "region_south_east", "region_central_corridor" },
                "Outer south divider segment.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_south_turn",
                "fixed_interior_vertical_east_south_turn",
                MapElementKind.IndoorFixedWall, -4f, -10f, 0.3f, 1f,
                new[] { "region_south_west", "region_central_corridor" },
                new[] { "region_south_east", "region_central_corridor" },
                "Short south turn between the normal door and breach reservation.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_site_south",
                "fixed_interior_vertical_east_site_south",
                MapElementKind.IndoorFixedWall, -4f, -2.75f, 0.3f, 7.5f,
                new[] { "region_site_west", "region_central_corridor" },
                new[] { "region_site_east", "region_central_corridor" },
                "South half of the site-to-central divider.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_site_north",
                "fixed_interior_vertical_east_site_north",
                MapElementKind.IndoorFixedWall, -4f, 4.75f, 0.3f, 3.5f,
                new[] { "region_site_west", "region_central_corridor" },
                new[] { "region_site_east", "region_central_corridor" },
                "North half of the site-to-central divider.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_north_turn",
                "fixed_interior_vertical_east_north_turn",
                MapElementKind.IndoorFixedWall, -4f, 10f, 0.3f, 1f,
                new[] { "region_north_west", "region_central_corridor" },
                new[] { "region_north_east", "region_central_corridor" },
                "Short north turn between the breach reservation and normal door.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_vertical_west_north_outer",
                "fixed_interior_vertical_east_north_outer",
                MapElementKind.IndoorFixedWall, -4f, 12.75f, 0.3f, 2.5f,
                new[] { "region_north_west", "region_central_corridor" },
                new[] { "region_north_east", "region_central_corridor" },
                "Outer north divider segment.");

            // Horizontal dividers create northern and southern room bands. The mirror pairs
            // leave the Step 12-6 x=-10/+10 intervals, ordinary x=-6/+6 doors, and the
            // four-metre central connector open.
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_north_west_outer", "fixed_interior_north_east_outer",
                MapElementKind.IndoorFixedWall, -13.75f, 6f, 4.5f, 0.3f,
                new[] { "region_north_west", "region_site_west" },
                new[] { "region_north_east", "region_site_east" },
                "North outer room divider.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_north_west_middle", "fixed_interior_north_east_middle",
                MapElementKind.IndoorFixedWall, -7.5f, 6f, 2f, 0.3f,
                new[] { "region_north_west", "region_site_west" },
                new[] { "region_north_east", "region_site_east" },
                "North divider between breach and ordinary door.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_north_west_inner", "fixed_interior_north_east_inner",
                MapElementKind.IndoorFixedWall, -3.75f, 6f, 3.5f, 0.3f,
                new[] { "region_north_connector", "region_central_corridor" },
                new[] { "region_north_connector", "region_central_corridor" },
                "North inner turn beside the central connector.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_south_west_outer", "fixed_interior_south_east_outer",
                MapElementKind.IndoorFixedWall, -13.75f, -6f, 4.5f, 0.3f,
                new[] { "region_south_west", "region_site_west" },
                new[] { "region_south_east", "region_site_east" },
                "South outer room divider.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_south_west_middle", "fixed_interior_south_east_middle",
                MapElementKind.IndoorFixedWall, -7.5f, -6f, 2f, 0.3f,
                new[] { "region_south_west", "region_site_west" },
                new[] { "region_south_east", "region_site_east" },
                "South divider between breach and ordinary door.");
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_interior_south_west_inner", "fixed_interior_south_east_inner",
                MapElementKind.IndoorFixedWall, -3.75f, -6f, 3.5f, 0.3f,
                new[] { "region_south_connector", "region_central_corridor" },
                new[] { "region_south_connector", "region_central_corridor" },
                "South inner turn beside the central connector.");

            AddMirroredFixedPair(
                fixedStructures,
                "fixed_door_interior_site_west", "fixed_door_interior_site_east",
                MapElementKind.Doorway, -4f, 2f, 0.3f, 2f,
                new[] { "region_site_west", "region_central_corridor" },
                new[] { "region_site_east", "region_central_corridor" },
                "Ordinary site-to-central passage.", LayoutPrefabKind.None);
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_door_interior_north_west", "fixed_door_interior_north_east",
                MapElementKind.Doorway, -4f, 11f, 0.3f, 1f,
                new[] { "region_north_west", "region_central_corridor" },
                new[] { "region_north_east", "region_central_corridor" },
                "Ordinary northern room-to-central passage.", LayoutPrefabKind.None);
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_door_interior_south_west", "fixed_door_interior_south_east",
                MapElementKind.Doorway, -4f, -11f, 0.3f, 1f,
                new[] { "region_south_west", "region_central_corridor" },
                new[] { "region_south_east", "region_central_corridor" },
                "Ordinary southern room-to-central passage.", LayoutPrefabKind.None);
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_door_interior_north_site_west",
                "fixed_door_interior_north_site_east",
                MapElementKind.Doorway, -6f, 6f, 1f, 0.3f,
                new[] { "region_north_west", "region_site_west" },
                new[] { "region_north_east", "region_site_east" },
                "Ordinary north-to-site passage.", LayoutPrefabKind.None);
            AddMirroredFixedPair(
                fixedStructures,
                "fixed_door_interior_south_site_west",
                "fixed_door_interior_south_site_east",
                MapElementKind.Doorway, -6f, -6f, 1f, 0.3f,
                new[] { "region_south_west", "region_site_west" },
                new[] { "region_south_east", "region_site_east" },
                "Ordinary south-to-site passage.", LayoutPrefabKind.None);
            fixedStructures.Add(Fixed(
                "fixed_door_interior_north_axis", MapElementKind.Doorway,
                0f, 6f, 4f, 0.3f,
                SymmetryMode.SelfSymmetric, "fixed_door_interior_north_axis",
                new[] { "region_central_corridor", "region_north_connector" },
                "Self-symmetric central-to-north passage.", LayoutPrefabKind.None, "12-5"));
            fixedStructures.Add(Fixed(
                "fixed_door_interior_south_axis", MapElementKind.Doorway,
                0f, -6f, 4f, 0.3f,
                SymmetryMode.SelfSymmetric, "fixed_door_interior_south_axis",
                new[] { "region_central_corridor", "region_south_connector" },
                "Self-symmetric central-to-south passage.", LayoutPrefabKind.None, "12-5"));

            AddMirroredFixedPair(
                fixedStructures,
                "reserved_breach_closure_west", "reserved_breach_closure_east",
                MapElementKind.BuildingExteriorWall, -18f, 0f, 0.3f, 3f,
                new[] { "region_outdoor_west", "region_site_west" },
                new[] { "region_outdoor_east", "region_site_east" },
                "Temporary fixed closure exactly replacing the exterior Step 12-6 reservation.");

            var destructibleWalls = new[]
            {
                BreachWall(
                    "breach_north_west", -10f, 6f, WallOrientation.Horizontal,
                    "breach_north_east",
                    "region_north_west", "region_site_west",
                    DestructionIntent.NewLineOfSight,
                    "Opens a sightline between the west site and north-west room."),
                BreachWall(
                    "breach_north_east", 10f, 6f, WallOrientation.Horizontal,
                    "breach_north_west",
                    "region_north_east", "region_site_east",
                    DestructionIntent.NewLineOfSight,
                    "Opens a sightline between the east site and north-east room."),
                BreachWall(
                    "breach_south_west", -10f, -6f, WallOrientation.Horizontal,
                    "breach_south_east",
                    "region_south_west", "region_site_west",
                    DestructionIntent.NewMovementRoute,
                    "Creates a south-west rotation route into the west site."),
                BreachWall(
                    "breach_south_east", 10f, -6f, WallOrientation.Horizontal,
                    "breach_south_west",
                    "region_south_east", "region_site_east",
                    DestructionIntent.NewMovementRoute,
                    "Creates a south-east rotation route into the east site."),
                BreachWall(
                    "breach_inner_north_west", -4f, 8f, WallOrientation.Vertical,
                    "breach_inner_north_east",
                    "region_central_corridor", "region_north_connector",
                    DestructionIntent.Both,
                    "Links the central corridor to the north connector with a new angle and route."),
                BreachWall(
                    "breach_inner_north_east", 4f, 8f, WallOrientation.Vertical,
                    "breach_inner_north_west",
                    "region_central_corridor", "region_north_connector",
                    DestructionIntent.Both,
                    "Mirrors the northern central breach option."),
                BreachWall(
                    "breach_inner_south_west", -4f, -8f, WallOrientation.Vertical,
                    "breach_inner_south_east",
                    "region_central_corridor", "region_south_connector",
                    DestructionIntent.Both,
                    "Links the central corridor to the south connector with a new angle and route."),
                BreachWall(
                    "breach_inner_south_east", 4f, -8f, WallOrientation.Vertical,
                    "breach_inner_south_west",
                    "region_central_corridor", "region_south_connector",
                    DestructionIntent.Both,
                    "Mirrors the southern central breach option."),
                BreachWall(
                    "breach_exterior_west", -18f, 0f, WallOrientation.Vertical,
                    "breach_exterior_east",
                    "region_outdoor_west", "region_site_west",
                    DestructionIntent.Both,
                    "Creates a direct exterior breach into the west objective room."),
                BreachWall(
                    "breach_exterior_east", 18f, 0f, WallOrientation.Vertical,
                    "breach_exterior_west",
                    "region_outdoor_east", "region_site_east",
                    DestructionIntent.Both,
                    "Creates a direct exterior breach into the east objective room."),
            };

            var bombSites = new[]
            {
                new BombSiteDefinition(
                    "site_west", P(-8f, 0f), "region_site_west", "site_east",
                    "West site; paired at a 16m straight-line medium distance."),
                new BombSiteDefinition(
                    "site_east", P(8f, 0f), "region_site_east", "site_west",
                    "East site; paired at a 16m straight-line medium distance."),
            };

            var spawns = new[]
            {
                // Fix 4 (game_spec.md, R6S-style attacker/defender placement): the Player
                // (attacker) starts outside the building entirely, at the west perimeter entrance
                // lane, and must breach in. The Bot (defender) starts inside the west site room it
                // is guarding, not at a remote map corner -- the prior placement (both spawns in
                // far outdoor corners, diagonally opposite and equidistant from both sites) had no
                // attacker/defender distinction at all, which is what left the Bot effectively
                // unencountered during a normal playtest near the Player's own spawn.
                new SpawnDefinition(
                    "spawn_player", SpawnRole.Player, P(-20f, 8f), 0f,
                    "region_outdoor_west", 0.5f,
                    "Attacker start: west perimeter entrance lane, outside the building shell."),
                new SpawnDefinition(
                    "spawn_bot", SpawnRole.Bot, P(-8f, -3f), 45f,
                    "region_site_west", 0.5f,
                    "Defender start: inside the west site room, guarding its own objective."),
            };

            return new MapLayoutDefinition(
                "launch_facility_01",
                "Launch Facility",
                44f,
                44f,
                Vector2.zero,
                MapSymmetryAxis.VerticalX,
                0f,
                new Vector2(36f, 32f),
                Vector2.zero,
                4f,
                6f,
                0.5f,
                WorldZ,
                0.55f,
                14f,
                18f,
                18f,
                24f,
                regions,
                fixedStructures,
                destructibleWalls,
                bombSites,
                spawns);
        }

        private static MapRegionDefinition Region(
            string id,
            MapRegionKind kind,
            float x,
            float y,
            float width,
            float height,
            SymmetryMode symmetryMode,
            string mirrorId,
            string intent) =>
            new MapRegionDefinition(
                id,
                kind,
                P(x, y),
                new Vector2(width, height),
                symmetryMode,
                mirrorId,
                intent);

        private static MapElementDefinition Fixed(
            string id,
            MapElementKind kind,
            float x,
            float y,
            float width,
            float height,
            SymmetryMode symmetryMode,
            string mirrorId,
            IEnumerable<string> connectedRegionIds,
            string intent,
            LayoutPrefabKind prefabKind,
            string stepId) =>
            new MapElementDefinition(
                id,
                kind,
                P(x, y),
                new Vector2(width, height),
                0f,
                symmetryMode,
                mirrorId,
                connectedRegionIds,
                intent,
                prefabKind,
                stepId);

        private static void AddMirroredFixedPair(
            ICollection<MapElementDefinition> definitions,
            string westId,
            string eastId,
            MapElementKind kind,
            float westX,
            float y,
            float width,
            float height,
            IEnumerable<string> westRegionIds,
            IEnumerable<string> eastRegionIds,
            string intent,
            LayoutPrefabKind prefabKind = LayoutPrefabKind.Wall)
        {
            definitions.Add(Fixed(
                westId,
                kind,
                westX,
                y,
                width,
                height,
                SymmetryMode.MirroredPair,
                eastId,
                westRegionIds,
                intent,
                prefabKind,
                "12-5"));
            definitions.Add(Fixed(
                eastId,
                kind,
                -westX,
                y,
                width,
                height,
                SymmetryMode.MirroredPair,
                westId,
                eastRegionIds,
                intent,
                prefabKind,
                "12-5"));
        }

        private static DestructibleWallDefinition BreachWall(
            string id,
            float x,
            float y,
            WallOrientation orientation,
            string mirrorId,
            string firstRegionId,
            string secondRegionId,
            DestructionIntent purpose,
            string intent) =>
            new DestructibleWallDefinition(
                id,
                P(x, y),
                orientation == WallOrientation.Horizontal
                    ? new Vector2(3f, 0.3f)
                    : new Vector2(0.3f, 3f),
                orientation,
                mirrorId,
                new[] { firstRegionId, secondRegionId },
                purpose,
                intent);

        private static Vector3 P(float x, float y) => new Vector3(x, y, WorldZ);
    }
}
