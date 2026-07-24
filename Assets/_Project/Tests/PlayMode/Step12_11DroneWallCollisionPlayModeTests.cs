using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-11 DoD: the Drone's own movement (not just detection) respects walls the same way
    /// Player/Bot movement already does -- fixed walls, intact/small-hole destructible walls, and
    /// the map perimeter all block it; only a large-hole destructible wall lets it through.
    /// </summary>
    public class Step12_11DroneWallCollisionPlayModeTests
    {
        [TearDown]
        public void TearDown()
        {
            // Every test here builds its own wall(s)/Drone directly in the active scene (no
            // SceneManager.LoadScene). Without cleanup they'd leak into the next test in the same
            // run -- e.g. an earlier test's still-Intact wall left sitting at the same position
            // would block a later test's Drone regardless of that later test's own wall state.
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
        }

        private static void SetField(object target, string name, object value) =>
            typeof(Drone).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        private static Drone MakeDrone(LayerMask blockingMask, float collisionRadius = 0.2f)
        {
            var go = new GameObject("Drone");
            var drone = go.AddComponent<Drone>();
            SetField(drone, "moveSpeed", 8f);
            SetField(drone, "collisionRadius", collisionRadius);
            SetField(drone, "blockingMask", blockingMask);
            drone.Launch(null);
            return drone;
        }

        private static GameObject MakeFixedWall(int layer, Vector3 position, Vector3 scale)
        {
            var go = new GameObject("FixedWall");
            go.layer = layer;
            go.transform.position = position;
            go.transform.localScale = scale;
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            return go;
        }

        private static DestructibleWall MakeDestructibleWall(
            int wallLayer, int wallBlockingLayer, Vector3 position, Vector3 scale)
        {
            var root = new GameObject("DestructibleWall");
            root.transform.position = position;
            root.transform.localScale = scale;

            BoxCollider2D occlusionA = MakeSegment(root.transform, "OcclusionA", wallLayer);
            BoxCollider2D occlusionB = MakeSegment(root.transform, "OcclusionB", wallLayer);
            BoxCollider2D blockingA = MakeSegment(root.transform, "BlockingA", wallBlockingLayer);
            BoxCollider2D blockingB = MakeSegment(root.transform, "BlockingB", wallBlockingLayer);

            var wall = root.AddComponent<DestructibleWall>();
            typeof(DestructibleWall).GetField("occlusionColliderA", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(wall, occlusionA);
            typeof(DestructibleWall).GetField("occlusionColliderB", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(wall, occlusionB);
            typeof(DestructibleWall).GetField("blockingColliderA", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(wall, blockingA);
            typeof(DestructibleWall).GetField("blockingColliderB", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(wall, blockingB);
            wall.InitializeGeometry();
            return wall;
        }

        private static BoxCollider2D MakeSegment(Transform parent, string name, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            return collider;
        }

        [UnityTest]
        public IEnumerator FixedWall_StopsTheDrone()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask blockingMask = 1 << wallLayer;
            MakeFixedWall(wallLayer, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));
            Drone drone = MakeDrone(blockingMask);
            yield return null; // let the wall collider register

            for (int i = 0; i < 60; i++)
                drone.Tick(0.05f, Vector2.right); // 3s at 8m/s: 24m if ever unblocked

            Assert.That(drone.transform.position.x, Is.LessThan(1.8f),
                "The Drone must stop at the wall's near face, not pass through it.");
        }

        [UnityTest]
        public IEnumerator IntactDestructibleWall_StopsTheDrone()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            LayerMask blockingMask = (1 << wallLayer) | (1 << wallBlockingLayer);
            MakeDestructibleWall(wallLayer, wallBlockingLayer, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));
            Drone drone = MakeDrone(blockingMask);
            yield return null;

            for (int i = 0; i < 60; i++)
                drone.Tick(0.05f, Vector2.right);

            Assert.That(drone.transform.position.x, Is.LessThan(1.8f),
                "An intact destructible wall must stop the Drone the same as a fixed wall.");
        }

        [UnityTest]
        public IEnumerator SmallHoleDestructibleWall_StillStopsTheDrone()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            LayerMask blockingMask = (1 << wallLayer) | (1 << wallBlockingLayer);
            DestructibleWall wall = MakeDestructibleWall(
                wallLayer, wallBlockingLayer, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));
            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Drone drone = MakeDrone(blockingMask);
            yield return null;

            for (int i = 0; i < 60; i++)
                drone.Tick(0.05f, Vector2.right);

            Assert.That(drone.transform.position.x, Is.LessThan(1.8f),
                "Spec 4.2: small hole blocks movement (only bullets/vision pass) -- the Drone " +
                "must still be stopped.");
        }

        [UnityTest]
        public IEnumerator LargeHoleDestructibleWall_LetsTheDroneThrough()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            LayerMask blockingMask = (1 << wallLayer) | (1 << wallBlockingLayer);
            DestructibleWall wall = MakeDestructibleWall(
                wallLayer, wallBlockingLayer, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));
            wall.ApplyBreachItem();
            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Drone drone = MakeDrone(blockingMask);
            yield return null;

            for (int i = 0; i < 60; i++)
                drone.Tick(0.05f, Vector2.right); // 3s at 8m/s: 24m, comfortably past the wall

            Assert.That(drone.transform.position.x, Is.GreaterThan(2f),
                "Once large-holed, the wall's gap must let the Drone pass through.");
        }

        [UnityTest]
        public IEnumerator MapPerimeter_StopsTheDroneFromLeavingTheMap()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask blockingMask = 1 << wallLayer;
            // Stand-in for a perimeter wall: a long solid segment across the Drone's path.
            MakeFixedWall(wallLayer, new Vector3(0f, 3f, 0f), new Vector3(10f, 0.3f, 1f));
            Drone drone = MakeDrone(blockingMask);
            yield return null;

            for (int i = 0; i < 60; i++)
                drone.Tick(0.05f, Vector2.up); // 3s at 8m/s: 24m north if ever unblocked

            Assert.That(drone.transform.position.y, Is.LessThan(2.8f),
                "The Drone must not cross a boundary wall and leave the playable map.");
        }

        /// <summary>
        /// Step 12-11's own stated concern: at 8 m/s, a naive "check only the final position"
        /// approach (as PlayerController/BotAI use at their slower 4 m/s) could tunnel clean
        /// through a thin wall within one large step -- e.g. a frame-rate dip. This drives a
        /// single oversized Tick() (a full second, 8m of intended travel) at a thin wall placed
        /// well within that distance, to confirm the swept check still catches it.
        /// </summary>
        [UnityTest]
        public IEnumerator LargeSingleFrameStep_StillCannotTunnelThroughAThinWall()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask blockingMask = 1 << wallLayer;
            MakeFixedWall(wallLayer, new Vector3(3f, 0f, 0f), new Vector3(0.1f, 3f, 1f));
            Drone drone = MakeDrone(blockingMask);
            yield return null;

            drone.Tick(1f, Vector2.right); // one oversized step: 8m of intended travel

            Assert.That(drone.transform.position.x, Is.LessThan(2.9f),
                "A single large-deltaTime step must not tunnel the Drone through a thin wall.");
        }

        /// <summary>
        /// Fix (Droneがカバー際で起動すると身動きが取れなくなる): the Drone launches at the
        /// Player's position, but Player's collisionRadius (0.15m) is smaller than the Drone's
        /// (0.2m) -- a Player pressed right up against a wall can still launch a Drone that
        /// starts already overlapping it. A naive swept CircleCast from an overlapping origin
        /// reports a same-spot hit for every direction, freezing the Drone in place for the rest
        /// of the round. This reproduces exactly that launch geometry and confirms the Drone can
        /// still move away instead of soft-locking.
        /// </summary>
        [UnityTest]
        public IEnumerator DroneLaunchedAlreadyOverlappingAWall_CanStillEscape_InsteadOfFreezingForever()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask blockingMask = 1 << wallLayer;
            // Player's own 0.15m collision lets it approach to x=1.849 before a wall whose near
            // face is at x=1.85. The Drone's larger 0.2m radius means it launches already
            // overlapping that same wall (its near face reaches x=1.849+0.2=2.049, past 1.85).
            MakeFixedWall(wallLayer, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));
            Drone drone = MakeDrone(blockingMask);
            drone.transform.position = new Vector3(1.7f, 0f, 0f);
            yield return null;
            Assert.That(Physics2D.OverlapCircle(drone.transform.position, 0.2f, blockingMask),
                Is.Not.Null, "Precondition: the Drone must actually start overlapping the wall.");

            drone.Tick(0.05f, Vector2.left); // away from the wall

            Assert.That(drone.transform.position.x, Is.LessThan(1.7f),
                "A Drone launched already overlapping a wall must still be able to move away from it.");
        }
    }
}
