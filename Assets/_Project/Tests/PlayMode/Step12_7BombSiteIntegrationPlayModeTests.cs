using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Map;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Round;
using AngleZero.Team;
using AngleZero.UI;

namespace AngleZero.Tests
{
    public class Step12_7BombSiteIntegrationPlayModeTests : InputTestFixture
    {
        private const float Tolerance = 0.001f;

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestC_PlantRangesAreDistinctAccurateAndNonBlocking()
        {
            yield return LoadScene();
            BombSite[] sites = RequireFormalSites();
            foreach (BombSite site in sites)
            {
                Vector2 center = site.transform.position;
                float radius = site.InteractRadius;
                Assert.That(radius, Is.EqualTo(1.5f).Within(Tolerance));
                Assert.That(site.IsWithinRange(center), Is.True);
                Assert.That(site.IsWithinRange(center + Vector2.right * (radius - 0.01f)), Is.True);
                Assert.That(site.IsWithinRange(center + Vector2.right * (radius + 0.01f)), Is.False);
                Assert.That(site.GetComponents<Collider2D>(), Is.Empty);
                Assert.That(sites.Single(other => other != site).IsWithinRange(center), Is.False);
            }

            BombSite west = sites.Single(site => site.transform.position.x < 0f);
            Vector2 beyondDivider = new Vector2(-3.5f, west.transform.position.y);
            Assert.That(west.IsWithinRange(beyondDivider), Is.False);
            Assert.That(Physics2D.Linecast(west.transform.position, beyondDivider,
                LayerMask.GetMask(PhysicsLayers.Wall)).collider, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator TestD_SitesHaveSymmetricReachableMediumDistanceRoutes()
        {
            yield return LoadScene();
            BombSite[] sites = RequireFormalSites();
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            PlayerController player = GameObject.Find("Player").GetComponent<PlayerController>();
            float radius = ReadPrivate<float>(player, "collisionRadius");
            LayerMask mask = ReadPrivate<LayerMask>(player, "blockingMask");
            Vector2 west = sites.Single(site => site.transform.position.x < 0f).transform.position;
            Vector2 east = sites.Single(site => site.transform.position.x > 0f).transform.position;

            Dictionary<Vector2Int, int> westDistances = FloodDistances(west, layout, radius, mask);
            Dictionary<Vector2Int, int> eastDistances = FloodDistances(east, layout, radius, mask);
            Vector2Int westGrid = ToGrid(west, layout.GridSize);
            Vector2Int eastGrid = ToGrid(east, layout.GridSize);
            Assert.That(westDistances, Does.ContainKey(eastGrid));
            Assert.That(eastDistances, Does.ContainKey(westGrid));
            float routeDistance = westDistances[eastGrid] * layout.GridSize;
            Assert.That(routeDistance,
                Is.InRange(
                    layout.MinimumBombSitePathDistance,
                    layout.MaximumBombSitePathDistance));
            Assert.That(eastDistances[westGrid] * layout.GridSize,
                Is.EqualTo(routeDistance).Within(Tolerance));

            DestructibleWallDefinition breach = layout.DestructibleWalls.First();
            Collider2D[] colliders = GameObject.Find(breach.Id)
                .GetComponentsInChildren<Collider2D>(true);
            Assert.That(colliders, Is.Not.Empty);
            Vector2 crossing = breach.Position +
                (breach.Orientation == WallOrientation.Vertical ? Vector3.right : Vector3.up) *
                (breach.Size.x + breach.Size.y);
            Assert.That(westDistances.ContainsKey(ToGrid(crossing, layout.GridSize)), Is.True,
                "The intact route network must remain connected around formal breaches.");
        }

        [UnityTest]
        public IEnumerator TestE_SightlinesAndApproachBalanceAreSymmetric()
        {
            yield return LoadScene();
            BombSite[] sites = RequireFormalSites();
            BombSite west = sites.Single(site => site.transform.position.x < 0f);
            BombSite east = sites.Single(site => site.transform.position.x > 0f);
            int wallMask = LayerMask.GetMask(PhysicsLayers.Wall);
            Assert.That(Physics2D.Linecast(west.transform.position, east.transform.position,
                wallMask).collider, Is.Not.Null,
                "The two sites must not have a permanent full direct sightline.");

            MapRegionDefinition central = MapLayoutCatalog.LaunchMap.Regions
                .Single(region => region.Id == "region_central_corridor");
            for (float y = central.Position.y - central.Size.y * 0.5f + 0.5f;
                 y <= central.Position.y + central.Size.y * 0.5f - 0.5f;
                 y += 0.5f)
            {
                Vector2 observer = new Vector2(central.Position.x, y);
                bool seesWest = Physics2D.Linecast(
                    observer, west.transform.position, wallMask).collider == null;
                bool seesEast = Physics2D.Linecast(
                    observer, east.transform.position, wallMask).collider == null;
                Assert.That(seesWest && seesEast, Is.False,
                    $"{observer} can directly observe both sites.");
            }
        }

        // Fix (legacy round system removal): originally drove BombPlanter/BombDefuser.Tick()
        // directly (a Player-as-defuser debug path that predates Phase 3 and has no MatchManager
        // dependency of its own) and read the round outcome off MatchManager.DefenderRoundWins.
        // Phase 3 defuse is Bot-only (spec §20.9) -- already covered end to end by
        // Step3_5DefuseSceneIntegrationTests/Step3_6RoundOutcomeSceneIntegrationTests -- so this
        // now drives the real Phase3BombController plant path (the component that actually gates
        // Player input in the live scene) through to a real explosion outcome via
        // Phase3RoundController/Phase3RoundOutcomeController instead. This test's own remaining
        // purpose -- both real formal sites individually accept a real plant, including a
        // release-resets-progress check -- is unchanged.
        [UnityTest]
        public IEnumerator TestF_RealPlantAndRoundOutcomeWorkAtWestSite()
        {
            yield return RunPlantScenario("site_west", BombSiteId.A);
        }

        [UnityTest]
        public IEnumerator TestF_RealPlantAndRoundOutcomeWorkAtEastSite()
        {
            yield return RunPlantScenario("site_east", BombSiteId.B);
        }

        // Split into one scene load per test (matching every other PlayMode test in this
        // project): reloading the scene a second time within a single test destroys the
        // on-screen stick/button UI from the first load, and OnScreenControl.OnDisable throws
        // when it runs against an InputTestFixture device that has already been torn down.
        private IEnumerator RunPlantScenario(string expectedId, BombSiteId expectedSiteId)
        {
            yield return LoadScene();
            BombSite site = RequireFormalSites().Single(item => ReadSiteId(item) == expectedId);
            GameObject player = GameObject.Find("Player");
            var bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            var outcomeController = GameObject.Find("Phase3RoundOutcomeController").GetComponent<Phase3RoundOutcomeController>();

            player.transform.position = site.transform.position + Vector3.right * 2f;
            Physics2D.SyncTransforms();
            bombController.Tick(9f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Carried), "Planting started outside the site.");

            player.transform.position = site.transform.position;
            Physics2D.SyncTransforms();
            bombController.Tick(0.02f, true); // establishes the candidate site and starts planting
            bombController.Tick(1.5f, true); // partial progress
            bombController.Tick(0f, false); // release
            Assert.That(bombController.PlantProgress01, Is.Zero, "Release must reset partial progress.");
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Carried));

            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true); // exceeds the 3s plant duration
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(bombController.PlantedSiteId, Is.EqualTo(expectedSiteId));

            yield return null;
            bombController.TickBombTimer(1000f); // exceeds the 35s fuse
            outcomeController.Evaluate();

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(roundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(roundController.EndReason, Is.EqualTo(RoundEndReason.BombExploded));
        }

        [UnityTest]
        public IEnumerator TestH_MinimapDoesNotAddBombOrEnemyMarkers()
        {
            yield return LoadScene();
            RequireFormalSites();
            Transform minimap = GameObject.Find("Minimap").transform;
            Assert.That(minimap.Find("PlayerMarker"), Is.Not.Null);
            Assert.That(minimap.Find("BotMarker"), Is.Null);
            Assert.That(minimap.Find("DroneMarker"), Is.Null);
            Assert.That(minimap.GetComponentsInChildren<Transform>(true)
                .Any(item => item.name.Contains("BombSite") || item.name.Contains("SiteMarker")),
                Is.False);
            foreach (BombSite site in Object.FindObjectsByType<BombSite>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                Assert.That(site.GetComponent<MinimapStageElement>(), Is.Null);

            MinimapUI ui = minimap.GetComponent<MinimapUI>();
            Assert.That(ui, Is.Not.Null);
            Vector2 westEdge = ui.ProjectWorldToMap(new Vector2(-22f, 0f));
            Vector2 eastEdge = ui.ProjectWorldToMap(new Vector2(22f, 0f));
            Assert.That(westEdge.x, Is.EqualTo(-eastEdge.x).Within(Tolerance));
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        private static BombSite[] RequireFormalSites()
        {
            BombSite[] sites = Object.FindObjectsByType<BombSite>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(sites, Has.Length.EqualTo(2));
            Assert.That(sites.Select(ReadSiteId), Is.EquivalentTo(
                MapLayoutCatalog.LaunchMap.BombSites.Select(item => item.Id)));
            foreach (BombSiteDefinition definition in MapLayoutCatalog.LaunchMap.BombSites)
            {
                BombSite site = sites.Single(item => ReadSiteId(item) == definition.Id);
                Assert.That(site.transform.position.x,
                    Is.EqualTo(definition.Position.x).Within(Tolerance));
                Assert.That(site.transform.position.y,
                    Is.EqualTo(definition.Position.y).Within(Tolerance));
            }
            return sites;
        }

        private static string ReadSiteId(BombSite site)
        {
            FieldInfo field = typeof(BombSite).GetField(
                "siteId", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "BombSite formal Site ID is missing.");
            return (string)field.GetValue(site);
        }

        private static Dictionary<Vector2Int, int> FloodDistances(
            Vector2 start,
            MapLayoutDefinition layout,
            float radius,
            LayerMask mask)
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

        private static T ReadPrivate<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }
    }
}
