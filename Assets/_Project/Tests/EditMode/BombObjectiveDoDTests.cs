using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Objective;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 9 DoD: plant -> time elapses -> explosion, OR plant -> defuse completes -- either
    /// way the round resolves correctly (exactly one outcome fires, never both).
    /// </summary>
    public class BombObjectiveDoDTests
    {
        private static void SetField<T>(T target, string name, object value) =>
            typeof(T).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (BombPlanter planter, BombSite site, Bomb bombPrefab) MakePlantRig(float plantDuration, float fuseDuration)
        {
            var siteGo = new GameObject("Site");
            var site = siteGo.AddComponent<BombSite>();

            var bombPrefab = new GameObject("BombPrefab").AddComponent<Bomb>();
            SetField(bombPrefab, "fuseDuration", fuseDuration);

            var planterGo = new GameObject("Planter");
            var planter = planterGo.AddComponent<BombPlanter>();
            SetField(planter, "sites", new[] { site });
            SetField(planter, "bombPrefab", bombPrefab);
            SetField(planter, "plantDuration", plantDuration);
            planter.transform.position = site.transform.position;

            return (planter, site, bombPrefab);
        }

        [Test]
        public void PlantThenLetFuseExpire_ExplodesAndRoundEndsByExplosion()
        {
            var (planter, _, _) = MakePlantRig(plantDuration: 8f, fuseDuration: 10f);

            for (int i = 0; i < 8; i++)
                planter.Tick(1f, interactHeld: true);
            Bomb bomb = planter.PlantedBomb;
            Assert.IsNotNull(bomb, "Plant should have completed.");

            bool exploded = false;
            bool defused = false;
            bomb.OnExploded += () => exploded = true;
            bomb.OnDefused += () => defused = true;

            for (int i = 0; i < 10; i++)
                bomb.Tick(1f);

            Assert.IsTrue(bomb.IsResolved);
            Assert.IsTrue(exploded);
            Assert.IsFalse(defused);
        }

        [Test]
        public void PlantThenDefuseInTime_DefusesAndRoundEndsByDefuse_NoExplosion()
        {
            var (planter, site, _) = MakePlantRig(plantDuration: 8f, fuseDuration: 30f);

            for (int i = 0; i < 8; i++)
                planter.Tick(1f, interactHeld: true);
            Bomb bomb = planter.PlantedBomb;
            Assert.IsNotNull(bomb);

            bool exploded = false;
            bool defused = false;
            bomb.OnExploded += () => exploded = true;
            bomb.OnDefused += () => defused = true;

            var defuserGo = new GameObject("Defuser");
            var defuser = defuserGo.AddComponent<BombDefuser>();
            SetField(defuser, "defuseDuration", 8f);
            defuser.SetTargetBomb(bomb);
            defuser.transform.position = site.transform.position;

            for (int i = 0; i < 5; i++)
            {
                bomb.Tick(1f); // fuse ticking down concurrently, as it would in the real game
                defuser.Tick(1f, interactHeld: true);
            }
            for (int i = 0; i < 3; i++)
            {
                bomb.Tick(1f);
                defuser.Tick(1f, interactHeld: true);
            }

            Assert.IsTrue(bomb.IsResolved);
            Assert.IsTrue(defused);
            Assert.IsFalse(exploded, "Defusing before the fuse expires must prevent the explosion outcome.");
        }
    }
}
