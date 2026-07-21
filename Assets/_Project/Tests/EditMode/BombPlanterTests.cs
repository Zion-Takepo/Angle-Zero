using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Objective;

namespace AngleZero.Tests
{
    public class BombPlanterTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BombPlanter).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (BombPlanter planter, BombSite siteA, BombSite siteB, Bomb bombPrefab) MakeRig(float plantDuration = 8f)
        {
            var siteAGo = new GameObject("SiteA");
            siteAGo.transform.position = new Vector3(0f, 0f, 0f);
            var siteA = siteAGo.AddComponent<BombSite>();

            var siteBGo = new GameObject("SiteB");
            siteBGo.transform.position = new Vector3(20f, 0f, 0f);
            var siteB = siteBGo.AddComponent<BombSite>();

            var bombPrefab = new GameObject("BombPrefab").AddComponent<Bomb>();

            var planterGo = new GameObject("Planter");
            var planter = planterGo.AddComponent<BombPlanter>();
            SetField(planter, "sites", new[] { siteA, siteB });
            SetField(planter, "bombPrefab", bombPrefab);
            SetField(planter, "plantDuration", plantDuration);

            return (planter, siteA, siteB, bombPrefab);
        }

        [Test]
        public void HoldingAtSite_ForFullDuration_PlantsTheBomb()
        {
            var (planter, siteA, _, _) = MakeRig(plantDuration: 8f);
            planter.transform.position = siteA.transform.position;

            for (int i = 0; i < 7; i++)
            {
                planter.Tick(1f, interactHeld: true);
                Assert.IsNull(planter.PlantedBomb, $"Should not be planted yet after {i + 1}s.");
            }
            planter.Tick(1f, interactHeld: true); // 8th second

            Assert.IsNotNull(planter.PlantedBomb);
        }

        [Test]
        public void ReleasingInteract_ResetsProgress()
        {
            var (planter, siteA, _, _) = MakeRig(plantDuration: 8f);
            planter.transform.position = siteA.transform.position;

            planter.Tick(5f, interactHeld: true);
            Assert.That(planter.Progress01, Is.GreaterThan(0f));

            planter.Tick(1f, interactHeld: false); // released
            Assert.That(planter.Progress01, Is.EqualTo(0f));

            // Full duration held again, from scratch, should still be required.
            for (int i = 0; i < 7; i++)
                planter.Tick(1f, interactHeld: true);
            Assert.IsNull(planter.PlantedBomb, "Interrupted progress should not have carried over.");
        }

        [Test]
        public void LeavingSiteRange_ResetsProgress()
        {
            var (planter, siteA, _, _) = MakeRig(plantDuration: 8f);
            planter.transform.position = siteA.transform.position;

            planter.Tick(5f, interactHeld: true);
            Assert.That(planter.Progress01, Is.GreaterThan(0f));

            planter.transform.position = new Vector3(100f, 100f, 0f); // walk away from every site
            planter.Tick(1f, interactHeld: true);

            Assert.That(planter.Progress01, Is.EqualTo(0f));
        }

        [Test]
        public void OutOfRangeOfEverySite_NeverPlants()
        {
            var (planter, _, _, _) = MakeRig(plantDuration: 8f);
            planter.transform.position = new Vector3(999f, 999f, 0f);

            for (int i = 0; i < 20; i++)
                planter.Tick(1f, interactHeld: true);

            Assert.IsNull(planter.PlantedBomb);
        }

        [Test]
        public void EitherSiteWorks()
        {
            var (planter, _, siteB, _) = MakeRig(plantDuration: 8f);
            planter.transform.position = siteB.transform.position;

            for (int i = 0; i < 8; i++)
                planter.Tick(1f, interactHeld: true);

            Assert.IsNotNull(planter.PlantedBomb, "Planting at the second site should work too.");
        }
    }
}
