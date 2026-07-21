using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Player;

namespace AngleZero.Tests
{
    public class PeekControllerTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(PeekController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (PeekController peek, Transform root, Transform bodyPivot, Transform headAnchor) MakeRig()
        {
            var root = new GameObject("Root");
            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            var headAnchor = new GameObject("HeadAnchor").transform;
            headAnchor.SetParent(root.transform, false);

            var peek = root.AddComponent<PeekController>();
            SetField(peek, "bodyPivot", bodyPivot);
            SetField(peek, "headAnchor", headAnchor);
            SetField(peek, "bodyPeekOffset", 0.5f);
            SetField(peek, "headExtraPeekOffset", 0.3f);
            SetField(peek, "peekWorldDirection", Vector3.right);

            return (peek, root.transform, bodyPivot, headAnchor);
        }

        [Test]
        public void NotPeeking_BothAnchorsCoincideWithCenter()
        {
            var (peek, root, bodyPivot, headAnchor) = MakeRig();
            root.position = new Vector3(2f, 3f, 0f);

            peek.Apply(peeking: false);

            Assert.That(bodyPivot.position, Is.EqualTo(root.position));
            Assert.That(headAnchor.position, Is.EqualTo(root.position));
        }

        [Test]
        public void Peeking_BodyOffsetsByFixedAmount_HeadLeansFurtherOutAlongSameDirection()
        {
            var (peek, root, bodyPivot, headAnchor) = MakeRig();
            root.position = Vector3.zero;

            peek.Apply(peeking: true);

            Assert.That(bodyPivot.position, Is.EqualTo(new Vector3(0.5f, 0f, 0f)));
            Assert.That(headAnchor.position, Is.EqualTo(new Vector3(0.8f, 0f, 0f)),
                "Head should lean 0.5 (body) + 0.3 (extra) = 0.8 out from center.");
        }

        [Test]
        public void ReleasingPeek_SnapsBothAnchorsBackToCenterImmediately()
        {
            var (peek, root, bodyPivot, headAnchor) = MakeRig();
            root.position = Vector3.zero;

            peek.Apply(peeking: true);
            peek.Apply(peeking: false);

            Assert.That(bodyPivot.position, Is.EqualTo(Vector3.zero));
            Assert.That(headAnchor.position, Is.EqualTo(Vector3.zero));
        }
    }
}
