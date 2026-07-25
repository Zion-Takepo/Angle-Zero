using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Map;
using AngleZero.Player;
using AngleZero.Recon;
using AngleZero.UI;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    public class Step12_6DestructibleWallIntegrationPlayModeTests : InputTestFixture
    {
        private const string GeneratedRootName = "Stage12_6_DestructibleWalls_Generated";
        private static readonly FieldInfo WeaponField = typeof(WeaponController).GetField(
            "weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestE_AllTenIntactWallsBlockPlayerBulletsLinesAndVision()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;
            LayerMask movementMask =
                wallMask | (1 << LayerMask.NameToLayer(PhysicsLayers.WallBlocking));
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            Transform root = Require(GeneratedRootName);

            foreach (DestructibleWallDefinition definition in layout.DestructibleWalls)
            {
                DestructibleWall wall = RequireWall(root, definition.Id);
                Assert.That(wall.State, Is.EqualTo(WallState.Intact));
                Assert.That(wall.GetComponentsInChildren<BoxCollider2D>(true)
                    .Count(collider => collider.enabled), Is.EqualTo(4));

                Vector2 normal = Normal(definition);
                Vector2 center = definition.Position;
                RaycastHit2D sightHit = Physics2D.Linecast(
                    center - normal, center + normal, wallMask);
                Assert.That(sightHit.collider, Is.Not.Null, definition.Id);
                Assert.That(sightHit.collider.GetComponentInParent<DestructibleWall>(),
                    Is.SameAs(wall), definition.Id);
                Assert.That(LineOfSight.IsClear(center - normal, center + normal, wallMask),
                    Is.False, definition.Id);
                Assert.That(Physics2D.OverlapCircle(center, 0.15f, movementMask),
                    Is.Not.Null, definition.Id);
                RaycastHit2D movementHit = Physics2D.CircleCast(
                    center - normal,
                    0.15f,
                    normal,
                    2f,
                    movementMask);
                Assert.That(movementHit.collider, Is.Not.Null, definition.Id);
            }
        }

        [UnityTest]
        public IEnumerator TestF_FormalGunfireOpensMovementBulletsAndVisionForAllTenWalls()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            Transform root = Require(GeneratedRootName);
            WeaponDefinition weapon = ReadSceneWeapon();
            var shooter = new GameObject("Step12_6_DamageShooter");
            var controller = shooter.AddComponent<WeaponController>();
            WeaponField.SetValue(controller, weapon);
            LayerMask wallMask = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask movementMask = wallMask |
                (1 << LayerMask.NameToLayer(PhysicsLayers.WallBlocking));

            foreach (DestructibleWallDefinition definition in layout.DestructibleWalls)
            {
                DestructibleWall wall = RequireWall(root, definition.Id);
                FireAtWallUntilState(controller, weapon, wall, WallState.LargeHole);
                Assert.That(wall.State, Is.EqualTo(WallState.LargeHole), definition.Id);

                Vector2 normal = Normal(definition);
                Vector2 center = definition.Position;
                Assert.That(Physics2D.Linecast(
                    center - normal, center + normal, wallMask).collider,
                    Is.Null, definition.Id);
                Assert.That(LineOfSight.IsClear(center - normal, center + normal, wallMask),
                    Is.True, definition.Id);
                Assert.That(Physics2D.OverlapCircle(center, 0.15f, movementMask),
                    Is.Null, definition.Id);

                TickPastFireAndReload(controller, weapon);
                Assert.DoesNotThrow(() => controller.TryFireAtWall(wall), definition.Id);
                Assert.That(wall.State, Is.EqualTo(WallState.LargeHole), definition.Id);
            }
        }

        [UnityTest]
        public IEnumerator TestG_MinimapTracksAllTenWallsAndTheirDestroyedGeometry()
        {
            yield return LoadScene();

            Transform root = Require(GeneratedRootName);
            Transform minimap = Require("Minimap");
            Transform stageGeometry = minimap.Find("StageGeometry");
            var ui = minimap.GetComponent<MinimapUI>();
            ui.RefreshStageSources();
            ui.Tick();

            DestructibleWall[] walls = root.GetComponentsInChildren<DestructibleWall>(true);
            Assert.That(walls, Has.Length.EqualTo(10));
            int markerCountAfterFirstRefresh = stageGeometry.childCount;
            ui.RefreshStageSources();
            ui.Tick();
            Assert.That(stageGeometry.childCount, Is.EqualTo(markerCountAfterFirstRefresh),
                "Refreshing minimap stage sources must not duplicate markers.");
            foreach (DestructibleWall wall in walls)
            {
                var element = wall.GetComponent<MinimapStageElement>();
                Assert.That(element, Is.Not.Null, wall.name);
                var renderers = new List<Renderer>();
                element.CollectVisibleRenderers(renderers);
                Assert.That(renderers, Has.Count.EqualTo(2), wall.name);

                RectTransform[] markers = renderers.Select((renderer, index) =>
                    (RectTransform)stageGeometry.Find(
                        $"StageElement_{element.GetEntityId()}_{index}")).ToArray();
                Assert.That(markers.All(marker => marker != null), Is.True, wall.name);
                Vector2 intactCombinedSize =
                    markers.Aggregate(Vector2.zero, (sum, marker) => sum + marker.sizeDelta);

                wall.ApplyBreachItem();
                wall.ApplyBreachItem();
                ui.Tick();
                Vector2 breachedCombinedSize =
                    markers.Aggregate(Vector2.zero, (sum, marker) => sum + marker.sizeDelta);
                Assert.That(breachedCombinedSize.sqrMagnitude,
                    Is.LessThan(intactCombinedSize.sqrMagnitude), wall.name);

                for (int index = 0; index < renderers.Count; index++)
                {
                    Vector2 expected = ui.ProjectWorldToMap(renderers[index].bounds.center);
                    Assert.That(markers[index].anchoredPosition.x,
                        Is.EqualTo(expected.x).Within(0.01f), wall.name);
                    Assert.That(markers[index].anchoredPosition.y,
                        Is.EqualTo(expected.y).Within(0.01f), wall.name);
                }
            }

            Assert.That(minimap.Find("BotMarker"), Is.Null);
            Assert.That(minimap.Find("DroneMarker"), Is.Null);
        }

        [UnityTest]
        public IEnumerator TestH_RealWallStateControlsFogAndDroneDetectionWithoutChangingFiveMeters()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            DestructibleWallDefinition definition = layout.DestructibleWalls.Single(
                item => item.Id == "breach_exterior_west");
            DestructibleWall wall = RequireWall(Require(GeneratedRootName), definition.Id);
            var player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.That(droneOperator.TryActivate(), Is.True);
            Drone drone = droneOperator.ActiveDroneTransform.GetComponent<Drone>();
            var fog = GameObject.Find("FogOfWar").GetComponent<FogOfWarRenderer>();

            Vector2 normal = Normal(definition);
            drone.transform.position = (Vector2)definition.Position - normal * 1.2f;
            var targetObject = new GameObject("Step12_6_DroneTarget");
            targetObject.transform.position = (Vector2)definition.Position + normal * 1.2f;
            targetObject.AddComponent<CircleCollider2D>();
            Detectable target = targetObject.AddComponent<Detectable>();
            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            fog.RefreshNow();
            Assert.That(drone.DetectionRadius, Is.EqualTo(5f).Within(0.001f));
            Assert.That(drone.DetectedTargets, Has.No.Member(target));
            Assert.That(fog.SampleWorldPosition(target.transform.position)?.a,
                Is.GreaterThan(0.5f));

            wall.ApplyBreachItem();
            wall.ApplyBreachItem();
            drone.Tick(0.01f, Vector2.zero);
            fog.RefreshNow();
            Assert.That(drone.DetectedTargets, Has.Member(target));
            Assert.That(fog.SampleWorldPosition(target.transform.position)?.a,
                Is.LessThan(0.1f));
            Assert.That(Require("Minimap").gameObject.activeInHierarchy, Is.True);
            Assert.That(GameObject.Find("FogOfWar").GetComponent<Graphic>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator TestI_Fix17FreeFireDamagesWallStopsTracerThenPassesAfterBreach()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            DestructibleWallDefinition definition = layout.DestructibleWalls.Single(
                item => item.Id == "breach_exterior_west");
            DestructibleWall wall = RequireWall(Require(GeneratedRootName), definition.Id);
            WeaponDefinition weapon = ReadSceneWeapon();
            var shooter = new GameObject("Step12_6_FreeFireShooter");
            var controller = shooter.AddComponent<WeaponController>();
            WeaponField.SetValue(controller, weapon);
            LayerMask wallMask = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            var tracerEnds = new List<Vector2>();
            controller.ShotFired += (_, end) => tracerEnds.Add(end);

            Vector2 normal = Normal(definition);
            shooter.transform.position = (Vector2)definition.Position - normal * 2f;
            FireDirectionUntilState(
                controller, weapon, normal, wallMask, wall, WallState.SmallHole);
            Assert.That(tracerEnds.Last().x,
                Is.EqualTo(definition.Position.x).Within(0.25f));

            Vector2 tangent = new Vector2(-normal.y, normal.x);
            shooter.transform.position =
                (Vector2)definition.Position - normal * 2f + tangent * 1.4f;
            FireDirectionUntilState(
                controller, weapon, normal, wallMask, wall, WallState.LargeHole);

            shooter.transform.position = (Vector2)definition.Position - normal * 2f;
            TickPastFireAndReload(controller, weapon);
            int beforePassShot = tracerEnds.Count;
            Assert.That(controller.TryFireInDirection(normal, wallMask), Is.True);
            Assert.That(tracerEnds, Has.Count.EqualTo(beforePassShot + 1));
            Assert.That(Vector2.Dot(
                    tracerEnds.Last() - (Vector2)definition.Position, normal),
                Is.GreaterThan(1f), "The post-breach tracer must travel beyond the wall.");

            Transform fixedWallRoot = Require("Stage12_5_Interior_Generated")
                .Find("InteriorWalls");
            Transform fixedWall = fixedWallRoot.GetChild(0);
            Assert.That(fixedWall.GetComponent<DestructibleWall>(), Is.Null);
            BoxCollider2D fixedCollider = fixedWall.GetComponent<BoxCollider2D>();
            Assert.That(fixedCollider.enabled, Is.True);
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        private static WeaponDefinition ReadSceneWeapon()
        {
            var controller = GameObject.Find("Player").GetComponent<WeaponController>();
            WeaponDefinition result = (WeaponDefinition)WeaponField.GetValue(controller);
            Assert.That(result, Is.Not.Null);
            return result;
        }

        private static void FireAtWallUntilState(
            WeaponController controller,
            WeaponDefinition weapon,
            DestructibleWall wall,
            WallState target)
        {
            int guard = 32;
            while (wall.State != target && guard-- > 0)
            {
                TickPastFireAndReload(controller, weapon);
                Assert.That(controller.TryFireAtWall(wall), Is.True);
            }
            Assert.That(guard, Is.GreaterThan(0), wall.name);
        }

        private static void FireDirectionUntilState(
            WeaponController controller,
            WeaponDefinition weapon,
            Vector2 direction,
            LayerMask mask,
            DestructibleWall wall,
            WallState target)
        {
            int guard = 32;
            while (wall.State != target && guard-- > 0)
            {
                TickPastFireAndReload(controller, weapon);
                Assert.That(controller.TryFireInDirection(direction, mask), Is.True);
            }
            Assert.That(guard, Is.GreaterThan(0), wall.name);
        }

        private static Vector2 Normal(DestructibleWallDefinition definition) =>
            definition.Orientation == WallOrientation.Vertical
                ? Vector2.right
                : Vector2.up;

        private static void TickPastFireAndReload(
            WeaponController controller,
            WeaponDefinition weapon)
        {
            controller.Tick(Mathf.Max(
                weapon.fireInterval + 0.01f,
                weapon.reloadSeconds + 0.01f));
        }

        private static Transform Require(string name)
        {
            GameObject result = GameObject.Find(name);
            Assert.That(result, Is.Not.Null, $"Scene object {name} is missing.");
            return result.transform;
        }

        private static DestructibleWall RequireWall(Transform root, string id)
        {
            DestructibleWall result = root.GetComponentsInChildren<DestructibleWall>(true)
                .SingleOrDefault(item => item.name == id);
            Assert.That(result, Is.Not.Null, $"{root.name}/{id} is missing.");
            return result;
        }
    }
}
