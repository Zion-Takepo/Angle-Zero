using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Map;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Recon;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-12 DoD: the finalized §12 map plays a full round end to end -- Player, Bot, Drone,
    /// gunfire, destructible walls, both objective sites, Fog, and the minimap all present and
    /// working together, on the real formal spawns/positions (no repositioning workarounds), with
    /// no leftover legacy/test objects (covered separately in Step12_12FinalMapEditModeTests).
    /// </summary>
    public class Step12_12FinalIntegrationPlayModeTests : InputTestFixture
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        // Fix (legacy round system removal): originally played two consecutive rounds through
        // MatchManager.StartNextRound() -- plant+defuse at the west site, then plant+explosion at
        // the east site. Phase 3's own round system has no in-place "next round" (a fresh Scene
        // reload is Step 3-9's own job, not yet wired here), so this is split into one real-plant-
        // then-explosion scenario per site, one scene load each (matching every other test in this
        // file's own LoadScene() pattern). Defuse-mechanics correctness itself (now Bot-driven per
        // spec §20.9, not Player-driven) is already covered by Step3_5DefuseSceneIntegrationTests/
        // Step3_6RoundOutcomeSceneIntegrationTests -- this test's own remaining purpose is proving
        // both real formal sites individually support a real plant through to a real round outcome
        // on the finalized map.
        [UnityTest]
        public IEnumerator TestA_WestSiteSupportsARealPlantThenExplosion()
        {
            yield return RunPlantThenExplosionScenario("BombSite_A");
        }

        [UnityTest]
        public IEnumerator TestA_EastSiteSupportsARealPlantThenExplosion()
        {
            yield return RunPlantThenExplosionScenario("BombSite_B");
        }

        private IEnumerator RunPlantThenExplosionScenario(string siteName)
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject canvas = GameObject.Find("Canvas");
            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            var bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            var outcomeController = GameObject.Find("Phase3RoundOutcomeController").GetComponent<Phase3RoundOutcomeController>();
            GameObject site = GameObject.Find(siteName);

            // HUD/minimap/Fog must already be present before anything else happens.
            Assert.That(canvas.transform.Find("HealthBar"), Is.Not.Null);
            Assert.That(canvas.transform.Find("Minimap"), Is.Not.Null);
            Assert.That(canvas.transform.Find("RoundTimer"), Is.Not.Null);
            Assert.That(GameObject.Find("FogOfWar"), Is.Not.Null);

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Active));

            // Real plant at the given site.
            player.transform.position = site.transform.position;
            Physics2D.SyncTransforms();
            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true); // exceeds the 3s plant duration
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted),
                $"{siteName} must accept a real plant.");
            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.BombPlanted));

            // Real fuse expiry (not a direct Notify call) -> real OnExploded wiring ->
            // Phase3RoundOutcomeController declares the round for real.
            bombController.TickBombTimer(1000f); // exceeds the 35s fuse
            outcomeController.Evaluate();

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(roundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(roundController.EndReason, Is.EqualTo(RoundEndReason.BombExploded));
        }

        [UnityTest]
        public IEnumerator TestB_MajorRoutesAreReachableFromBothFormalSpawnsToBothSites()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            var playerController = GameObject.Find("Player").GetComponent<PlayerController>();
            float radius = ReadPrivate<float>(playerController, "collisionRadius");
            LayerMask mask = ReadPrivate<LayerMask>(playerController, "blockingMask");

            Vector2 playerSpawn = layout.Spawns.Single(item => item.Role == SpawnRole.Player).Position;
            Vector2 botSpawn = layout.Spawns.Single(item => item.Role == SpawnRole.Bot).Position;
            Vector2 siteWest = GameObject.Find("BombSite_A").transform.position;
            Vector2 siteEast = GameObject.Find("BombSite_B").transform.position;

            Dictionary<Vector2Int, int> fromPlayer = FloodFill(playerSpawn, layout, radius, mask);
            Dictionary<Vector2Int, int> fromBot = FloodFill(botSpawn, layout, radius, mask);

            Assert.That(fromPlayer, Does.ContainKey(ToGrid(siteWest, layout.GridSize)),
                "Player's formal spawn must be able to reach the west site.");
            Assert.That(fromPlayer, Does.ContainKey(ToGrid(siteEast, layout.GridSize)),
                "Player's formal spawn must be able to reach the east site.");
            Assert.That(fromBot, Does.ContainKey(ToGrid(siteWest, layout.GridSize)),
                "Bot's formal spawn must be able to reach the west site.");
            Assert.That(fromBot, Does.ContainKey(ToGrid(siteEast, layout.GridSize)),
                "Bot's formal spawn must be able to reach the east site.");
            Assert.That(fromPlayer, Does.ContainKey(ToGrid(botSpawn, layout.GridSize)),
                "The two formal spawns must be mutually reachable via the outdoor perimeter.");
        }

        [UnityTest]
        public IEnumerator TestC_DestructibleWallBreach_OpensANewRouteNotReachableWhileIntact()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            LayerMask movementMask = (1 << wallLayer) | (1 << wallBlockingLayer);

            // breach_exterior_west (-18, 0): connects region_outdoor_west directly to
            // region_site_west once destroyed -- a route that plainly doesn't exist while intact.
            Vector2 justOutside = new Vector2(-19f, 0f);
            Vector2 justInside = new Vector2(-17f, 0f);

            RaycastHit2D beforeHit = Physics2D.Linecast(justOutside, justInside, movementMask);
            Assert.That(beforeHit.collider, Is.Not.Null,
                "An intact breach_exterior_west must still block this new route.");

            var player = GameObject.Find("Player");
            var controller = player.GetComponent<WeaponController>();
            var weapon = (WeaponDefinition)WeaponField.GetValue(controller);
            DestructibleWall wall = GameObject.Find("breach_exterior_west")
                .GetComponent<DestructibleWall>();

            int guard = 32;
            while (wall.State != WallState.LargeHole && guard-- > 0)
            {
                controller.Tick(Mathf.Max(weapon.fireInterval, weapon.reloadSeconds) + 0.01f);
                Assert.That(controller.TryFireAtWall(wall), Is.True);
            }
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));

            RaycastHit2D afterHit = Physics2D.Linecast(justOutside, justInside, movementMask);
            Assert.That(afterHit.collider, Is.Null,
                "Once large-holed, breach_exterior_west must open this new route.");
        }

        [UnityTest]
        public IEnumerator TestD_DroneInRealScene_MovesAndIsBlockedByARealWall_CoreSystemsIntact()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            var cameraFollow = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
            var fog = GameObject.Find("FogOfWar");

            Assert.That(droneOperator.TryActivate(), Is.True);
            Transform drone = droneOperator.ActiveDroneTransform;
            Drone droneComponent = drone.GetComponent<Drone>();
            Vector3 launchPosition = drone.position;

            // Sanity: the Player's own formal spawn is clear (Step 12-8), so this exercises real
            // "approach and stop" blocking, not the just-fixed already-embedded escape path.
            Assert.That(droneComponent.DetectionRadius, Is.EqualTo(5f).Within(0.001f));

            // Drive it south, toward the nearby real south perimeter wall (Y=-21.85).
            droneComponent.Tick(3f, Vector2.down); // 3s * 8m/s = 24m if ever unblocked
            Assert.That(drone.position.y, Is.GreaterThan(-21.7f),
                "The Drone must not cross the real south perimeter wall.");
            Assert.That(drone.position.y, Is.LessThan(launchPosition.y),
                "The Drone must still have actually moved south before being stopped.");

            // Camera keeps following the Drone while operating.
            cameraFollow.Tick();
            Assert.That(Mathf.Abs(Camera.main.transform.position.x - drone.position.x),
                Is.LessThan(0.5f), "Camera should track the Drone (map-bounds clamp aside).");

            // 8s usable time still ends the operation via the Drone's own countdown.
            droneComponent.Tick(8.01f, Vector2.zero);
            Assert.That(droneComponent.IsActive, Is.False,
                "The Drone's usable time limit must still be 8 seconds.");

            Assert.That(fog, Is.Not.Null, "FogOfWar must still exist through Drone operation.");
        }

        [UnityTest]
        public IEnumerator TestE_BotInRealScene_DoesNotPassThroughTheNearbyPerimeterWall()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("Bot");
            BotAI botAI = bot.GetComponent<BotAI>();
            Vector3 botStart = bot.transform.position;

            // A target placed *beyond* the north perimeter would never be detected in the first
            // place (the same wall blocks line of sight, not just movement), so Engaging could
            // never trigger and the Bot would never even try to move -- not a useful test of
            // movement blocking. Instead, place a throwaway target just south (within the 4m near
            // circle, so it's unconditionally visible regardless of facing/cone) and widen
            // retreatRange so the Bot backs steadily north, away from it, for the whole test --
            // requiring it to cross the real perimeter to ever stop retreating.
            var nearSouthTarget = new GameObject("NearSouthTarget");
            nearSouthTarget.transform.position = new Vector3(botStart.x, botStart.y - 2f, 0f);
            var targetHealth = nearSouthTarget.AddComponent<HealthComponent>();
            var targetZones = nearSouthTarget.AddComponent<CharacterHitZones>();
            SetField(botAI, "targetHealth", targetHealth);
            SetField(botAI, "targetZones", targetZones);
            SetField(botAI, "facingDirection", Vector2.down);
            SetField(botAI, "retreatRange", 50f);

            for (int i = 0; i < 300; i++)
                botAI.Tick(0.05f); // up to 15s of simulated retreat at 4m/s: 60m if ever unblocked

            Assert.That(bot.transform.position.y, Is.LessThan(21.7f),
                "The Bot must not cross the real north perimeter wall.");
            Assert.That(bot.transform.position.y, Is.GreaterThan(botStart.y),
                "The Bot must still have actually moved north before being stopped.");

            Object.DestroyImmediate(nearSouthTarget);
        }

        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        private static T ReadPrivate<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }

        private static Dictionary<Vector2Int, int> FloodFill(
            Vector2 start, MapLayoutDefinition layout, float radius, LayerMask mask)
        {
            float step = layout.GridSize;
            int minX = Mathf.CeilToInt((layout.MinimumX + step) / step);
            int maxX = Mathf.FloorToInt((layout.MaximumX - step) / step);
            int minY = Mathf.CeilToInt((layout.MinimumY + step) / step);
            int maxY = Mathf.FloorToInt((layout.MaximumY - step) / step);
            Vector2Int startGrid = ToGrid(start, step);
            var distances = new Dictionary<Vector2Int, int> { [startGrid] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(startGrid);
            Vector2Int[] directions =
                { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                foreach (Vector2Int direction in directions)
                {
                    Vector2Int next = current + direction;
                    if (next.x < minX || next.x > maxX ||
                        next.y < minY || next.y > maxY ||
                        distances.ContainsKey(next))
                        continue;
                    Vector2 world = new Vector2(next.x * step, next.y * step);
                    if (Physics2D.OverlapCircle(world, radius, mask) != null)
                        continue;
                    distances[next] = distances[current] + 1;
                    queue.Enqueue(next);
                }
            }
            return distances;
        }

        private static Vector2Int ToGrid(Vector2 point, float step) =>
            new Vector2Int(Mathf.RoundToInt(point.x / step), Mathf.RoundToInt(point.y / step));
    }
}
