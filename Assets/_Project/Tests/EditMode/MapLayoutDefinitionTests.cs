using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-3 contract tests. Reflection deliberately lets the red test run before the
    /// Runtime definition exists; after implementation every assertion reads the same catalog
    /// that later map builders will consume.
    /// </summary>
    public class MapLayoutDefinitionTests
    {
        private const string CatalogTypeName =
            "AngleZero.Map.MapLayoutCatalog, AngleZero.Runtime";
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string BaselineSceneSha256 =
            "20001BB418A0BD44168C19F068C63668B19BA9D70C843DEA454CC92ABA6D1634";
        private const float Tolerance = 0.0001f;

        [Test]
        public void TestA_MapDimensionsUseApprovedStep123Values()
        {
            object layout = RequireLayout();

            Assert.That(Get<string>(layout, "MapId"), Is.Not.Empty);
            Assert.That(Get<string>(layout, "MapName"), Is.Not.Empty);
            Assert.That(Get<float>(layout, "Width"), Is.InRange(40f, 50f));
            Assert.That(Get<float>(layout, "Height"), Is.InRange(40f, 50f));
            Assert.That(Get<float>(layout, "Width"), Is.EqualTo(44f).Within(Tolerance));
            Assert.That(Get<float>(layout, "Height"), Is.EqualTo(44f).Within(Tolerance));
            AssertVector2(Get<Vector2>(layout, "Center"), Vector2.zero, "map center");
            Assert.That(Get<float>(layout, "MinimumX"), Is.EqualTo(-22f).Within(Tolerance));
            Assert.That(Get<float>(layout, "MaximumX"), Is.EqualTo(22f).Within(Tolerance));
            Assert.That(Get<float>(layout, "MinimumY"), Is.EqualTo(-22f).Within(Tolerance));
            Assert.That(Get<float>(layout, "MaximumY"), Is.EqualTo(22f).Within(Tolerance));
            AssertVector2(Get<Vector2>(layout, "BuildingSize"), new Vector2(36f, 32f),
                "building size");
            AssertVector2(Get<Vector2>(layout, "BuildingCenter"), Vector2.zero,
                "building center");
            Assert.That(Get<float>(layout, "HorizontalOutdoorBandWidth"),
                Is.EqualTo(4f).Within(Tolerance));
            Assert.That(Get<float>(layout, "VerticalOutdoorBandHeight"),
                Is.EqualTo(6f).Within(Tolerance));
            Assert.That(Get<float>(layout, "GridSize"), Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(Get<float>(layout, "WorldZ"), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Get<float>(layout, "MinimumIndoorAreaRatio"),
                Is.EqualTo(0.55f).Within(Tolerance));
            Assert.That(Get<string>(layout, "FinalValidationStepId"), Is.EqualTo("12-9"));
        }

        [Test]
        public void TestB_SymmetryAxisAndMirroredDefinitionsAreConsistent()
        {
            object layout = RequireLayout();
            Assert.That(GetEnumName(layout, "SymmetryAxis"), Is.EqualTo("VerticalX"));
            Assert.That(Get<float>(layout, "SymmetryAxisCoordinate"),
                Is.EqualTo(0f).Within(Tolerance));

            AssertMirrors(GetList(layout, "Regions"), isRegion: true);
            AssertMirrors(GetList(layout, "AllElements"), isRegion: false);
        }

        [Test]
        public void TestC_IdsPairsAndRegionReferencesAreValid()
        {
            object layout = RequireLayout();
            object[] regions = GetList(layout, "Regions");
            object[] elements = GetList(layout, "AllElements");
            object[] allDefinitions = regions.Concat(elements).ToArray();
            string[] ids = allDefinitions.Select(item => Get<string>(item, "Id")).ToArray();

            Assert.That(ids, Has.All.Not.Null.And.Not.Empty);
            Assert.That(ids.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(ids.Length),
                "Region and placement IDs share one collision-free namespace.");

            var regionIds = new HashSet<string>(
                regions.Select(region => Get<string>(region, "Id")),
                StringComparer.Ordinal);
            var regionsById = regions.ToDictionary(
                region => Get<string>(region, "Id"), StringComparer.Ordinal);
            var elementsById = elements.ToDictionary(
                item => Get<string>(item, "Id"), StringComparer.Ordinal);

            foreach (object region in regions)
            {
                string mode = GetEnumName(region, "SymmetryMode");
                string mirrorId = Get<string>(region, "MirrorId");
                Assert.That(regionsById.ContainsKey(mirrorId), Is.True,
                    $"{Get<string>(region, "Id")} references missing region mirror {mirrorId}.");
                Assert.That(Get<string>(regionsById[mirrorId], "MirrorId"),
                    Is.EqualTo(Get<string>(region, "Id")),
                    "Region mirror references must be reciprocal.");
                Assert.That(mode, Is.Not.EqualTo("AsymmetricAllowed"));
            }

            foreach (object element in elements)
            {
                string mode = GetEnumName(element, "SymmetryMode");
                string mirrorId = Get<string>(element, "MirrorId");
                if (mode == "MirroredPair")
                {
                    Assert.That(elementsById.ContainsKey(mirrorId), Is.True,
                        $"{Get<string>(element, "Id")} references missing mirror {mirrorId}.");
                    Assert.That(Get<string>(elementsById[mirrorId], "MirrorId"),
                        Is.EqualTo(Get<string>(element, "Id")),
                        "Mirror references must be reciprocal.");
                }
                else if (mode == "SelfSymmetric")
                {
                    Assert.That(mirrorId, Is.EqualTo(Get<string>(element, "Id")));
                }

                foreach (string regionId in GetList(element, "ConnectedRegionIds").Cast<string>())
                {
                    Assert.That(regionIds.Contains(regionId), Is.True,
                        $"{Get<string>(element, "Id")} references missing region {regionId}.");
                }
            }

            string[] placementSteps = elements
                .Select(element => Get<string>(element, "PlacementStepId"))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            Assert.That(placementSteps, Does.Contain("12-4"));
            Assert.That(placementSteps, Does.Contain("12-5"));
            Assert.That(placementSteps, Does.Contain("12-6"));
            Assert.That(placementSteps, Does.Contain("12-7"));
            Assert.That(placementSteps, Does.Contain("12-8"));
        }

        [Test]
        public void TestD_AllCoordinatesSizesAndZAreFiniteAndInsideMap()
        {
            object layout = RequireLayout();
            float minX = Get<float>(layout, "MinimumX");
            float maxX = Get<float>(layout, "MaximumX");
            float minY = Get<float>(layout, "MinimumY");
            float maxY = Get<float>(layout, "MaximumY");
            float worldZ = Get<float>(layout, "WorldZ");

            foreach (object item in GetList(layout, "Regions")
                .Concat(GetList(layout, "AllElements")))
            {
                Vector3 position = Get<Vector3>(item, "Position");
                Vector2 size = Get<Vector2>(item, "Size");
                float rotation = Get<float>(item, "RotationDegrees");
                AssertFinite(position, $"{Get<string>(item, "Id")} position");
                AssertFinite(size, $"{Get<string>(item, "Id")} size");
                Assert.That(float.IsNaN(rotation) || float.IsInfinity(rotation), Is.False,
                    $"{Get<string>(item, "Id")} rotation");
                Assert.That(size.x, Is.GreaterThan(0f));
                Assert.That(size.y, Is.GreaterThan(0f));
                Assert.That(position.z, Is.EqualTo(worldZ).Within(Tolerance));
                Assert.That(position.x - size.x * 0.5f,
                    Is.GreaterThanOrEqualTo(minX - Tolerance));
                Assert.That(position.x + size.x * 0.5f,
                    Is.LessThanOrEqualTo(maxX + Tolerance));
                Assert.That(position.y - size.y * 0.5f,
                    Is.GreaterThanOrEqualTo(minY - Tolerance));
                Assert.That(position.y + size.y * 0.5f,
                    Is.LessThanOrEqualTo(maxY + Tolerance));
            }
        }

        [Test]
        public void TestE_DestructibleWallPlanHasTenWallsInFiveMirrorPairs()
        {
            object layout = RequireLayout();
            object[] walls = GetList(layout, "DestructibleWalls");
            Assert.That(walls.Length, Is.EqualTo(10));
            Assert.That(walls, Has.All.Matches<object>(
                wall => GetEnumName(wall, "SymmetryMode") == "MirroredPair"));
            Assert.That(walls, Has.None.Matches<object>(
                wall => Get<bool>(wall, "IsOnSymmetryAxis")));

            int pairCount = walls
                .Select(wall => new[]
                {
                    Get<string>(wall, "Id"),
                    Get<string>(wall, "MirrorId")
                }.OrderBy(id => id, StringComparer.Ordinal))
                .Select(pair => string.Join("|", pair))
                .Distinct(StringComparer.Ordinal)
                .Count();
            Assert.That(pairCount, Is.EqualTo(5));

            string[] allowedPurposes =
                { "NewLineOfSight", "NewMovementRoute", "Both" };
            foreach (object wall in walls)
            {
                Assert.That(GetList(wall, "ConnectedRegionIds").Length,
                    Is.GreaterThanOrEqualTo(2));
                Assert.That(Get<string>(wall, "PlacementIntent"), Is.Not.Empty);
                Assert.That(allowedPurposes, Does.Contain(GetEnumName(wall, "BreachPurpose")));
                Assert.That(Get<string>(wall, "PlacementStepId"), Is.EqualTo("12-6"));
                Vector2 size = Get<Vector2>(wall, "Size");
                if (GetEnumName(wall, "Orientation") == "Horizontal")
                    AssertVector2(size, new Vector2(3f, 0.3f), "horizontal wall size");
                else
                    AssertVector2(size, new Vector2(0.3f, 3f), "vertical wall size");
            }
        }

        [Test]
        public void TestF_BombSitesAreSymmetricIndoorAndMediumDistance()
        {
            object layout = RequireLayout();
            object[] sites = GetList(layout, "BombSites");
            Assert.That(sites.Length, Is.EqualTo(2));
            Assert.That(sites.Select(site => Get<string>(site, "Id")).Distinct().Count(),
                Is.EqualTo(2));

            Vector3 positionA = Get<Vector3>(sites[0], "Position");
            Vector3 positionB = Get<Vector3>(sites[1], "Position");
            float distance = Vector2.Distance(positionA, positionB);
            Assert.That(distance, Is.InRange(
                Get<float>(layout, "MinimumBombSiteStraightLineDistance"),
                Get<float>(layout, "MaximumBombSiteStraightLineDistance")));
            Assert.That(distance, Is.InRange(14f, 18f));
            Assert.That(positionA, Is.Not.EqualTo(positionB));

            Vector2 buildingCenter = Get<Vector2>(layout, "BuildingCenter");
            Vector2 buildingSize = Get<Vector2>(layout, "BuildingSize");
            var regionsById = GetList(layout, "Regions").ToDictionary(
                region => Get<string>(region, "Id"), StringComparer.Ordinal);
            foreach (object site in sites)
            {
                Vector3 position = Get<Vector3>(site, "Position");
                Vector2 size = Get<Vector2>(site, "Size");
                AssertInside(
                    position,
                    size,
                    buildingCenter - buildingSize * 0.5f,
                    buildingCenter + buildingSize * 0.5f,
                    Get<string>(site, "Id"));
                Assert.That(Get<string>(site, "PartnerSiteId"),
                    Is.EqualTo(Get<string>(site, "MirrorId")));
                string regionId = GetList(site, "ConnectedRegionIds").Cast<string>().Single();
                Assert.That(GetEnumName(regionsById[regionId], "RegionKind"),
                    Is.EqualTo("IndoorRoom"));
                Assert.That(Get<string>(site, "PlacementStepId"), Is.EqualTo("12-7"));
            }

            Assert.That(Get<float>(layout, "MinimumBombSitePathDistance"),
                Is.EqualTo(18f).Within(Tolerance));
            Assert.That(Get<float>(layout, "MaximumBombSitePathDistance"),
                Is.EqualTo(24f).Within(Tolerance));
        }

        [Test]
        public void TestG_PlayerAndBotSpawnPlansSupportLaterClearanceAndSightValidation()
        {
            object layout = RequireLayout();
            object[] spawns = GetList(layout, "Spawns");
            Assert.That(spawns.Length, Is.EqualTo(2));
            Assert.That(spawns.Count(spawn => GetEnumName(spawn, "Role") == "Player"),
                Is.EqualTo(1));
            Assert.That(spawns.Count(spawn => GetEnumName(spawn, "Role") == "Bot"),
                Is.EqualTo(1));

            Vector3 player = Get<Vector3>(
                spawns.Single(spawn => GetEnumName(spawn, "Role") == "Player"), "Position");
            Vector3 bot = Get<Vector3>(
                spawns.Single(spawn => GetEnumName(spawn, "Role") == "Bot"), "Position");
            Assert.That(player, Is.Not.EqualTo(bot));
            Assert.That(player.x, Is.Not.EqualTo(bot.x).Within(Tolerance),
                "Spawns must not share a trivial vertical line.");
            Assert.That(player.y, Is.Not.EqualTo(bot.y).Within(Tolerance),
                "Spawns must not share a trivial horizontal line.");

            foreach (object spawn in spawns)
            {
                Assert.That(Get<float>(spawn, "ClearanceRadius"), Is.GreaterThan(0f));
                Assert.That(Get<bool>(spawn, "AvoidInitialDirectLineOfSight"), Is.True);
                Assert.That(GetList(spawn, "AvoidElementKinds").Length,
                    Is.GreaterThanOrEqualTo(3));
                string[] avoidedKinds = GetList(spawn, "AvoidElementKinds")
                    .Select(kind => kind.ToString())
                    .ToArray();
                Assert.That(avoidedKinds, Does.Contain("DestructibleWall"));
                Assert.That(avoidedKinds, Does.Contain("BombSite"));
                Assert.That(Get<string>(spawn, "PlacementIntent"), Is.Not.Empty);
                Assert.That(Get<string>(spawn, "PlacementStepId"), Is.EqualTo("12-8"));
            }
        }

        [Test]
        public void TestH_Phase1SceneAssetAndExistingPlacementsRemainUnchanged()
        {
            string fullScenePath = Path.GetFullPath(ScenePath);
            using (SHA256 sha = SHA256.Create())
            {
                string actualHash = BitConverter
                    .ToString(sha.ComputeHash(File.ReadAllBytes(fullScenePath)))
                    .Replace("-", string.Empty);
                Assert.That(actualHash, Is.EqualTo(BaselineSceneSha256),
                    "Step 12-3 must not rewrite or reserialize Phase1.unity.");
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform player = RequireTransform(scene, "Player");
                Transform bot = RequireTransform(scene, "Bot");
                Transform fixedWall = RequireTransform(scene, "Walls_Generated")
                    .GetComponentsInChildren<BoxCollider2D>(true).Single().transform;
                Transform destructibleWall = RequireTransform(scene, "DestructibleWall_Generated");
                Transform siteA = RequireTransform(scene, "BombSite_A");
                Transform siteB = RequireTransform(scene, "BombSite_B");

                AssertVector3(player.position, Vector3.zero, "Player position");
                AssertVector3(bot.position, new Vector3(0f, 8f, 0f), "Bot position");
                AssertVector3(fixedWall.position, new Vector3(2f, 0f, 0f), "fixed Wall position");
                AssertVector3(fixedWall.localScale, new Vector3(0.3f, 3f, 1f),
                    "fixed Wall scale");
                AssertVector3(destructibleWall.position, new Vector3(-2f, 0f, 0f),
                    "destructible Wall position");
                AssertVector3(destructibleWall.localScale, new Vector3(0.3f, 3f, 1f),
                    "destructible Wall scale");
                AssertVector3(siteA.position, new Vector3(6f, 3f, 0f), "BombSite_A position");
                AssertVector3(siteB.position, new Vector3(6f, -3f, 0f), "BombSite_B position");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static object RequireLayout()
        {
            Type catalogType = Type.GetType(CatalogTypeName, throwOnError: false);
            Assert.IsNotNull(catalogType,
                "Step 12-3 Runtime map catalog does not exist yet.");
            PropertyInfo property = catalogType.GetProperty(
                "LaunchMap", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(property,
                "MapLayoutCatalog must expose the shared LaunchMap definition.");
            object layout = property.GetValue(null);
            Assert.IsNotNull(layout, "LaunchMap definition must not be null.");
            return layout;
        }

        private static T Get<T>(object target, string propertyName)
        {
            PropertyInfo property = target.GetType().GetProperty(
                propertyName, BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(property,
                $"{target.GetType().Name}.{propertyName} is required by Step 12-3.");
            return (T)property.GetValue(target);
        }

        private static string GetEnumName(object target, string propertyName) =>
            Get<object>(target, propertyName).ToString();

        private static object[] GetList(object target, string propertyName)
        {
            IEnumerable values = Get<IEnumerable>(target, propertyName);
            Assert.IsNotNull(values);
            return values.Cast<object>().ToArray();
        }

        private static void AssertMirrors(object[] items, bool isRegion)
        {
            var byId = items.ToDictionary(
                item => Get<string>(item, "Id"), StringComparer.Ordinal);
            foreach (object item in items)
            {
                string id = Get<string>(item, "Id");
                string mode = GetEnumName(item, "SymmetryMode");
                string mirrorId = Get<string>(item, "MirrorId");
                Vector3 position = Get<Vector3>(item, "Position");

                if (mode == "SelfSymmetric")
                {
                    Assert.That(mirrorId, Is.EqualTo(id));
                    Assert.That(position.x, Is.EqualTo(0f).Within(Tolerance),
                        $"{id} is marked self-symmetric but is not centered on X=0.");
                    continue;
                }

                if (mode == "AsymmetricAllowed")
                {
                    Assert.That(isRegion, Is.False,
                        "Only gameplay spawns may opt out of structural symmetry.");
                    Assert.That(new[] { "PlayerSpawn", "BotSpawn" },
                        Does.Contain(GetEnumName(item, "ElementKind")));
                    continue;
                }

                Assert.That(mode, Is.EqualTo("MirroredPair"));
                Assert.That(byId.ContainsKey(mirrorId), Is.True);
                object mirror = byId[mirrorId];
                Vector3 mirrorPosition = Get<Vector3>(mirror, "Position");
                Assert.That(mirrorPosition.x, Is.EqualTo(-position.x).Within(Tolerance),
                    $"{id}/{mirrorId} X mirror");
                Assert.That(mirrorPosition.y, Is.EqualTo(position.y).Within(Tolerance),
                    $"{id}/{mirrorId} Y mirror");
                Assert.That(mirrorPosition.z, Is.EqualTo(position.z).Within(Tolerance),
                    $"{id}/{mirrorId} Z mirror");
                AssertVector2(Get<Vector2>(mirror, "Size"), Get<Vector2>(item, "Size"),
                    $"{id}/{mirrorId} size");
                Assert.That(Mathf.DeltaAngle(
                        Get<float>(mirror, "RotationDegrees"),
                        Get<float>(item, "RotationDegrees")),
                    Is.EqualTo(0f).Within(Tolerance),
                    $"{id}/{mirrorId} rotation");
            }
        }

        private static void AssertInside(
            Vector3 position,
            Vector2 size,
            Vector2 minimum,
            Vector2 maximum,
            string context)
        {
            Assert.That(position.x - size.x * 0.5f,
                Is.GreaterThanOrEqualTo(minimum.x - Tolerance), $"{context} minimum X");
            Assert.That(position.x + size.x * 0.5f,
                Is.LessThanOrEqualTo(maximum.x + Tolerance), $"{context} maximum X");
            Assert.That(position.y - size.y * 0.5f,
                Is.GreaterThanOrEqualTo(minimum.y - Tolerance), $"{context} minimum Y");
            Assert.That(position.y + size.y * 0.5f,
                Is.LessThanOrEqualTo(maximum.y + Tolerance), $"{context} maximum Y");
        }

        private static Transform RequireTransform(Scene scene, string name)
        {
            Transform result = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform => transform.name == name);
            Assert.IsNotNull(result, $"Scene object {name} is missing.");
            return result;
        }

        private static void AssertFinite(Vector3 value, string context)
        {
            Assert.That(float.IsNaN(value.x) || float.IsInfinity(value.x), Is.False, context);
            Assert.That(float.IsNaN(value.y) || float.IsInfinity(value.y), Is.False, context);
            Assert.That(float.IsNaN(value.z) || float.IsInfinity(value.z), Is.False, context);
        }

        private static void AssertFinite(Vector2 value, string context)
        {
            Assert.That(float.IsNaN(value.x) || float.IsInfinity(value.x), Is.False, context);
            Assert.That(float.IsNaN(value.y) || float.IsInfinity(value.y), Is.False, context);
        }

        private static void AssertVector2(Vector2 actual, Vector2 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), $"{context} Y");
        }

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), $"{context} Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), $"{context} Z");
        }
    }
}
