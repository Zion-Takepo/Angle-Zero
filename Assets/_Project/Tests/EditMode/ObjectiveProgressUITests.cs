using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Objective;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>Fix 6 DoD: the plant/defuse progress bar updates in real time.</summary>
    public class ObjectiveProgressUITests
    {
        private static void SetField(object target, System.Type type, string name, object value) =>
            type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [Test]
        public void PlantProgress_DrivesFillAmount()
        {
            var siteGo = new GameObject("Site");
            var site = siteGo.AddComponent<BombSite>();
            var bombPrefab = new GameObject("BombPrefab").AddComponent<Bomb>();

            var planterGo = new GameObject("Planter");
            var planter = planterGo.AddComponent<BombPlanter>();
            SetField(planter, typeof(BombPlanter), "sites", new[] { site });
            SetField(planter, typeof(BombPlanter), "bombPrefab", bombPrefab);
            SetField(planter, typeof(BombPlanter), "plantDuration", 8f);
            planter.transform.position = site.transform.position;

            var image = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            var progressUi = new GameObject("Progress").AddComponent<ObjectiveProgressUI>();
            SetField(progressUi, typeof(ObjectiveProgressUI), "planter", planter);
            SetField(progressUi, typeof(ObjectiveProgressUI), "fillImage", image);

            planter.Tick(4f, interactHeld: true); // half of the 8s plant duration
            progressUi.Tick();

            Assert.That(image.fillAmount, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void DefuseProgress_DrivesFillAmount()
        {
            var bomb = new GameObject("Bomb").AddComponent<Bomb>();
            bomb.Arm();

            var defuserGo = new GameObject("Defuser");
            var defuser = defuserGo.AddComponent<BombDefuser>();
            SetField(defuser, typeof(BombDefuser), "defuseDuration", 8f);
            defuser.SetTargetBomb(bomb);
            defuser.transform.position = bomb.transform.position;

            var image = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            var progressUi = new GameObject("Progress").AddComponent<ObjectiveProgressUI>();
            SetField(progressUi, typeof(ObjectiveProgressUI), "defuser", defuser);
            SetField(progressUi, typeof(ObjectiveProgressUI), "fillImage", image);

            defuser.Tick(2f, interactHeld: true); // quarter of the 8s defuse duration
            progressUi.Tick();

            Assert.That(image.fillAmount, Is.EqualTo(0.25f).Within(0.001f));
        }

        [Test]
        public void NoActionInProgress_FillIsZero()
        {
            var image = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            var progressUi = new GameObject("Progress").AddComponent<ObjectiveProgressUI>();
            SetField(progressUi, typeof(ObjectiveProgressUI), "fillImage", image);

            progressUi.Tick();

            Assert.That(image.fillAmount, Is.EqualTo(0f));
        }
    }
}
