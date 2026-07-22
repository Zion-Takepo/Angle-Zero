using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.CameraControl;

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
    }
}
