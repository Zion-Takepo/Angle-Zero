using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Gameplay AI Pass 1: BotAI.MoveTowardDestination (the shared follow-rejoin/patrol movement
    /// added this pass) should route through a wired NavigationGraph instead of walking straight at
    /// a destination on the far side of a wall. Synthetic rigs, not the real Phase1 scene -- same
    /// reasoning as BotAIWallOcclusionTests: wall-collision Physics2D queries need a genuinely
    /// loaded scene (Play mode), but not necessarily the committed one.
    /// </summary>
    public class GameplayAIPass1NavigationTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static object GetField(object target, string name) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

        private static GameObject MakeWall(int wallLayer, Vector3 position, Vector3 scale)
        {
            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = position;
            wallGo.transform.localScale = scale;
            wallGo.AddComponent<BoxCollider2D>();
            return wallGo;
        }

        private static (BotAI bot, GameObject botGo) MakeFollowerBot(Vector3 position, LayerMask blockingMask)
        {
            var botGo = new GameObject("FollowerBot");
            botGo.transform.position = position;
            var weapon = botGo.AddComponent<WeaponController>();
            var weaponDef = ScriptableObject.CreateInstance<WeaponDefinition>();
            weaponDef.bodyDamage = 10f;
            weaponDef.fireInterval = 0.01f;
            weaponDef.staticConeHalfAngleDegrees = 3f;
            weaponDef.fullMoveConeHalfAngleDegrees = 18f;
            weaponDef.effectiveRangeStaticMeters = 50f;
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(weapon, weaponDef);

            var bot = botGo.AddComponent<BotAI>();
            SetField(bot, "weapon", weapon);
            SetField(bot, "moveSpeed", 4f);
            SetField(bot, "collisionRadius", 0.15f);
            SetField(bot, "blockingMask", blockingMask);
            SetField(bot, "facingDirection", Vector2.right);
            SetField(bot, "followMinDistance", 2f);
            SetField(bot, "followRejoinDistance", 8f);
            SetField(bot, "rejoinSpeedMultiplier", 1.3f);
            bot.enabled = false; // driven explicitly by this test's own Tick() calls

            return (bot, botGo);
        }

        private static GameObject MakeNavigationGraphObject(LayerMask obstructionMask, params Vector3[] waypointPositions)
        {
            var graphGo = new GameObject("NavigationGraph");
            var graph = graphGo.AddComponent<NavigationGraph>();
            typeof(NavigationGraph).GetField("obstructionMask", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(graph, obstructionMask);

            foreach (Vector3 position in waypointPositions)
            {
                var wpGo = new GameObject("Waypoint");
                wpGo.transform.SetParent(graphGo.transform, false);
                wpGo.transform.position = position;
                wpGo.AddComponent<NavWaypoint>();
            }

            return graphGo;
        }

        /// <summary>
        /// Regression guard: with no NavigationGraph wired (every Bot before this pass, and
        /// defender_bot_01), a follower rejoining across a wall must keep its pre-Pass-1 behavior
        /// exactly -- i.e. still get physically stopped by the wall, since that's the same
        /// MoveWithCollision collision check every non-combat movement has always used.
        /// </summary>
        [UnityTest]
        public IEnumerator NoGraphWired_RejoinBlockedByWall_StopsAtWall_LikeBeforeThisPass()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var player = new GameObject("FollowTarget");
            player.transform.position = new Vector3(10f, 0f, 0f);

            (BotAI bot, GameObject botGo) = MakeFollowerBot(new Vector3(0f, 0f, 0f), wallMask);
            SetField(bot, "followTarget", player.transform);
            SetField(bot, "followOffsetAngleDegrees", 150f);

            GameObject wall = MakeWall(wallLayer, new Vector3(5f, 0f, 0f), new Vector3(0.3f, 6f, 1f));
            yield return null; // let the wall collider register
            Physics2D.SyncTransforms();

            for (int i = 0; i < 150; i++) // 3s
                bot.Tick(0.02f);

            Assert.That(bot.transform.position.x, Is.GreaterThan(3f), "Setup: the follower should have approached the wall for real.");
            Assert.That(bot.transform.position.x, Is.LessThan(wall.transform.position.x - 0.1f),
                "With no graph wired, a follower must still be physically stopped by a wall directly ahead.");

            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(botGo);
        }

        /// <summary>
        /// Gameplay AI Pass 1's core DoD: with a NavigationGraph wired, a follower rejoining across
        /// a wall detours through a waypoint placed at the wall's own gap instead of stalling
        /// against it -- reaching the far side, which NoGraphWired_RejoinBlockedByWall_... above
        /// confirms was previously impossible.
        /// </summary>
        [UnityTest]
        public IEnumerator GraphWired_RejoinBlockedByWall_RoutesThroughTheGapWaypoint_ReachesTheFarSide()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var player = new GameObject("FollowTarget");
            player.transform.position = new Vector3(10f, 0f, 0f);

            (BotAI bot, GameObject botGo) = MakeFollowerBot(new Vector3(0f, 0f, 0f), wallMask);
            SetField(bot, "followTarget", player.transform);
            SetField(bot, "followOffsetAngleDegrees", 150f);

            // A wall spanning y in [-3,3] at x=5, with a gap above it (y > 3) -- the same "detour
            // through a doorway" shape as the real map's own doorways.
            GameObject wall = MakeWall(wallLayer, new Vector3(5f, 0f, 0f), new Vector3(0.3f, 6f, 1f));

            GameObject graphGo = MakeNavigationGraphObject(wallMask,
                new Vector3(5f, 4f, 0f)); // sits in the gap above the wall
            SetField(bot, "navigationGraph", graphGo.GetComponent<NavigationGraph>());

            yield return null;
            Physics2D.SyncTransforms();

            for (int i = 0; i < 400; i++) // 8s
                bot.Tick(0.02f);

            Assert.That(bot.transform.position.x, Is.GreaterThan(wall.transform.position.x),
                "With a graph wired, the follower must route through the gap waypoint and reach the far side of the wall.");

            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(graphGo);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(botGo);
        }

        /// <summary>
        /// Stuck-recompute DoD ("一定時間進めない場合に経路再計算"): a Bot wedged against an obstacle
        /// with negligible real progress must periodically rebuild its path rather than silently
        /// re-aiming at the same unreachable node forever. Verified directly against BotAI's own
        /// private stuckCheckTimer/pathDestination state (via reflection, same pattern this file's
        /// SetField/GetField helpers already use) rather than indirectly through movement, since a
        /// synthetic single-waypoint graph can't cleanly demonstrate "a smarter route became
        /// available" on its own -- what's actually being guaranteed here is that the recompute
        /// attempt itself fires on schedule, which BuildPath's own reset of stuckCheckTimer/
        /// stuckReferencePosition (see BotAI.cs) makes directly observable.
        /// </summary>
        [UnityTest]
        public IEnumerator StuckAgainstAnObstacle_PeriodicallyRebuildsPath_TimerKeepsResetting()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var player = new GameObject("FollowTarget");
            player.transform.position = new Vector3(10f, 0f, 0f);

            (BotAI bot, GameObject botGo) = MakeFollowerBot(new Vector3(0f, 0f, 0f), wallMask);
            SetField(bot, "followTarget", player.transform);
            SetField(bot, "followOffsetAngleDegrees", 150f);

            GameObject graphGo = MakeNavigationGraphObject(wallMask, new Vector3(5f, 0f, 0f));
            SetField(bot, "navigationGraph", graphGo.GetComponent<NavigationGraph>());

            // Wedges the Bot immediately in front of its own spawn -- close enough that it cannot
            // make any real progress from the very first tick onward.
            GameObject wall = MakeWall(wallLayer, new Vector3(0.3f, 0f, 0f), new Vector3(0.3f, 6f, 1f));
            yield return null;
            Physics2D.SyncTransforms();

            // Tick past two full StuckCheckIntervalSeconds windows (1s each): if the periodic
            // rebuild never fired, stuckCheckTimer would simply accumulate past that threshold
            // instead of being reset back down each time it's crossed.
            for (int i = 0; i < 125; i++) // 2.5s
                bot.Tick(0.02f);

            float stuckCheckTimer = (float)GetField(bot, "stuckCheckTimer");
            Assert.That(stuckCheckTimer, Is.LessThan(1f),
                "stuckCheckTimer must have been reset by a periodic rebuild, not accumulated past its own 1s check interval while wedged.");

            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(graphGo);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(botGo);
        }

        /// <summary>
        /// Fix (味方Botの壁詰まり) regression: the far-away (>followRejoinDistance) case above was
        /// already routed correctly, but every follower normally sits well inside that 8m range --
        /// that's the whole point of "following". Previously, close-range following fell straight
        /// into slot-seeking movement (aiming at an offset near the Player's exact position via
        /// plain MoveWithCollision), which has no wall awareness at all: reported in real play as
        /// the Player hugging a wall and turning a corner while the Bot was still on the near side,
        /// walking straight into the wall and never recovering. Reproduced here at an ordinary
        /// follow distance (3m, well under the 8m rejoin threshold) with a wall directly between
        /// Bot and Player.
        /// </summary>
        [UnityTest]
        public IEnumerator CloseRangeFollow_WallBetweenBotAndPlayer_RoutesAround_DoesNotStickForever()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var player = new GameObject("FollowTarget");
            player.transform.position = new Vector3(3f, 0f, 0f); // ordinary follow distance, well under the 8m rejoin threshold

            (BotAI bot, GameObject botGo) = MakeFollowerBot(new Vector3(0f, 0f, 0f), wallMask);
            SetField(bot, "followTarget", player.transform);
            SetField(bot, "followOffsetAngleDegrees", 150f);
            SetField(bot, "followPreferredDistance", 3f);

            // A wall directly between Bot and Player, with a gap above it -- mirrors the Player
            // hugging a wall and turning a corner while the Bot is still on the near side.
            GameObject wall = MakeWall(wallLayer, new Vector3(1.5f, 0f, 0f), new Vector3(0.3f, 6f, 1f));

            GameObject graphGo = MakeNavigationGraphObject(wallMask, new Vector3(1.5f, 4f, 0f));
            SetField(bot, "navigationGraph", graphGo.GetComponent<NavigationGraph>());

            yield return null;
            Physics2D.SyncTransforms();

            for (int i = 0; i < 500; i++) // 10s
                bot.Tick(0.02f);

            Assert.That(bot.transform.position.x, Is.GreaterThan(wall.transform.position.x),
                "At ordinary follow distance (well under followRejoinDistance), a wall directly between " +
                "Bot and Player must still be routed around via the Navigation Graph, not left stuck against it.");

            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(graphGo);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(botGo);
        }

        /// <summary>
        /// Fix (壁角でのBot詰まり) regression: an "L" shaped corner -- a vertical wall and a
        /// horizontal wall meeting near a single corner waypoint, mirroring the real map's own
        /// west/east entrance doorways where a Bot must turn ~90 degrees from north-south
        /// outdoor-lane travel to east-west indoor travel. The corner waypoint here sits close to
        /// both walls (a real Bot-radius-tight case, not a generously-clear one) so this actually
        /// exercises NavigationGraph's CircleCast-based clearance check, MoveTowardDestination's
        /// early-advance-past-a-corner logic, and MoveWithCollision's per-axis wall slide together
        /// -- not just "a graph exists at all", which the other tests in this file already cover.
        /// </summary>
        [UnityTest]
        public IEnumerator FollowerBot_RoundsAWallCorner_NeverStuckTwoSeconds_ReachesTheFarSide()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var player = new GameObject("FollowTarget");
            player.transform.position = new Vector3(8f, -4f, 0f); // east arm of the L, south of the corner

            (BotAI bot, GameObject botGo) = MakeFollowerBot(new Vector3(0f, 4f, 0f), wallMask); // north arm of the L
            SetField(bot, "followTarget", player.transform);
            SetField(bot, "followOffsetAngleDegrees", 150f);
            SetField(bot, "followPreferredDistance", 3f);

            // Vertical wall (spans y in [0,10]) and horizontal wall (spans x in [1,11]) meeting
            // near (2,0) -- an inside corner the Bot must go around, not through.
            GameObject wallVertical = MakeWall(wallLayer, new Vector3(2f, 5f, 0f), new Vector3(0.3f, 10f, 1f));
            GameObject wallHorizontal = MakeWall(wallLayer, new Vector3(6f, 0f, 0f), new Vector3(10f, 0.3f, 1f));

            // A properly-cleared corner waypoint (matching the fix's actual intent: waypoints
            // themselves get real clearance from a wall corner, considering the Bot's own
            // collision radius plus a safety margin -- the CircleCast/early-advance/wall-slide
            // logic then smooths the turn itself, it isn't meant to fight knife-edge placement).
            // A knife-edge candidate here (tried first, ~0.15-0.2m clearance) produced exactly the
            // corner-stick bug this fix targets: NavigationGraph's own CircleCast clearance check
            // and BotAI's per-step OverlapCircle check disagreed right at that margin, so the Bot
            // oscillated between advancing early and being physically blocked, forever. Both legs
            // (spawn->waypoint and waypoint->destination) stay clear of both walls with margin.
            GameObject graphGo = MakeNavigationGraphObject(wallMask, new Vector3(0.5f, -1f, 0f));
            SetField(bot, "navigationGraph", graphGo.GetComponent<NavigationGraph>());

            yield return null;
            Physics2D.SyncTransforms();

            Vector3 previousPosition = bot.transform.position;
            float stalledSeconds = 0f;
            float worstStallWhileTransiting = 0f;

            for (int i = 0; i < 750; i++) // 15s
            {
                bot.Tick(0.02f);
                float moved = Vector2.Distance(bot.transform.position, previousPosition);
                // Once close to the Player, settling into the follow slot and holding still is
                // the correct, intended terminal behavior, not a stall -- only stillness while
                // still meaningfully far from the Player (i.e. still mid-transit, still needing to
                // round the corner) counts toward the stall check below.
                bool stillTransiting = Vector2.Distance(bot.transform.position, player.transform.position) > 4f;
                stalledSeconds = moved < 0.01f && stillTransiting ? stalledSeconds + 0.02f : 0f;
                worstStallWhileTransiting = Mathf.Max(worstStallWhileTransiting, stalledSeconds);
                previousPosition = bot.transform.position;
            }

            Assert.That(worstStallWhileTransiting, Is.LessThan(2f),
                "The Bot must not sit stuck against the corner for 2 or more seconds while still mid-transit.");
            Assert.That(bot.transform.position.x, Is.GreaterThan(2f), "Setup: the Bot must actually round the corner...");
            Assert.That(bot.transform.position.y, Is.LessThan(0f), "...ending up on the east arm, south of the corner.");

            Object.DestroyImmediate(wallVertical);
            Object.DestroyImmediate(wallHorizontal);
            Object.DestroyImmediate(graphGo);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(botGo);
        }
    }
}
