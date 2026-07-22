using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.CameraControl;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>Fix 5 DoD: the character stays on screen (i.e. the camera tracks it) as it moves.</summary>
    public class CameraFollowTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(CameraFollow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (CameraFollow follow, Transform target) MakeRig(Vector3 cameraStart, Vector2 offset = default)
        {
            var camGo = new GameObject("Camera", typeof(Camera));
            camGo.transform.position = cameraStart;
            var follow = camGo.AddComponent<CameraFollow>();

            var targetGo = new GameObject("Target");
            SetField(follow, "target", targetGo.transform);
            SetField(follow, "offset", offset);

            return (follow, targetGo.transform);
        }

        private static DroneOperator MakeDroneOperator(float duration)
        {
            var droneTemplate = new GameObject("DroneTemplate").AddComponent<Drone>();
            typeof(Drone).GetField("duration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(droneTemplate, duration);

            var opGo = new GameObject("Operator");
            var op = opGo.AddComponent<DroneOperator>();
            typeof(DroneOperator).GetField("dronePrefab", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(op, droneTemplate);
            return op;
        }

        [Test]
        public void CameraMovesToTarget_PreservingItsOwnZDepth()
        {
            var (follow, target) = MakeRig(new Vector3(0f, 0f, -10f));
            target.position = new Vector3(15f, -7f, 0f);

            follow.Tick();

            Assert.That(follow.transform.position, Is.EqualTo(new Vector3(15f, -7f, -10f)));
        }

        [Test]
        public void CameraTracksTarget_AsItContinuesToMove()
        {
            var (follow, target) = MakeRig(Vector3.zero);

            target.position = new Vector3(5f, 0f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position.x, Is.EqualTo(5f));

            target.position = new Vector3(50f, 20f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position, Is.EqualTo(new Vector3(50f, 20f, 0f)));
        }

        [Test]
        public void OffsetIsApplied()
        {
            var (follow, target) = MakeRig(Vector3.zero, offset: new Vector2(1f, 2f));
            target.position = new Vector3(10f, 10f, 0f);

            follow.Tick();

            Assert.That(follow.transform.position, Is.EqualTo(new Vector3(11f, 12f, 0f)));
        }

        [Test]
        public void NoTarget_DoesNotThrow_AndCameraStaysPut()
        {
            var camGo = new GameObject("Camera", typeof(Camera));
            camGo.transform.position = new Vector3(3f, 4f, -10f);
            var follow = camGo.AddComponent<CameraFollow>();

            Assert.DoesNotThrow(() => follow.Tick());
            Assert.That(follow.transform.position, Is.EqualTo(new Vector3(3f, 4f, -10f)));
        }

        [Test]
        public void WhileOperatingDrone_FollowsTheDrone_NotThePlayer()
        {
            var (follow, playerTarget) = MakeRig(Vector3.zero);
            playerTarget.position = new Vector3(3f, 3f, 0f);

            var op = MakeDroneOperator(duration: 8f);
            SetField(follow, "droneOperator", op);

            op.TryActivate();
            op.ActiveDroneTransform.position = new Vector3(50f, 60f, 0f);

            follow.Tick();

            Assert.That(follow.transform.position.x, Is.EqualTo(50f));
            Assert.That(follow.transform.position.y, Is.EqualTo(60f));
        }

        [Test]
        public void OnceDroneDurationRunsOut_RevertsToFollowingThePlayer()
        {
            var (follow, playerTarget) = MakeRig(Vector3.zero);
            playerTarget.position = new Vector3(3f, 3f, 0f);

            var op = MakeDroneOperator(duration: 1f);
            SetField(follow, "droneOperator", op);

            op.TryActivate();
            op.ActiveDroneTransform.position = new Vector3(50f, 60f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position.x, Is.EqualTo(50f), "Sanity check: following the drone while operating.");

            op.ActiveDroneTransform.GetComponent<Drone>().Tick(2f, Vector2.zero); // exceeds the 1s duration

            follow.Tick();

            Assert.That(follow.transform.position.x, Is.EqualTo(3f));
            Assert.That(follow.transform.position.y, Is.EqualTo(3f));
        }

        [Test]
        public void DroneDestroyedByHit_AlsoRevertsCameraToThePlayer()
        {
            var (follow, playerTarget) = MakeRig(Vector3.zero);
            playerTarget.position = new Vector3(7f, 8f, 0f);

            var op = MakeDroneOperator(duration: 8f);
            SetField(follow, "droneOperator", op);

            op.TryActivate();
            op.ActiveDroneTransform.GetComponent<Drone>().DestroyByHit();

            follow.Tick();

            Assert.That(follow.transform.position.x, Is.EqualTo(7f));
            Assert.That(follow.transform.position.y, Is.EqualTo(8f));
        }
    }
}
