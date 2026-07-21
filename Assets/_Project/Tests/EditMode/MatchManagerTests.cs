using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Match;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    public class MatchManagerTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(MatchManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static MatchManager MakeManager(float prep = 10f, float main = 150f, int roundsToWin = 4)
        {
            var mm = new GameObject("MatchManager").AddComponent<MatchManager>();
            SetField(mm, "prepDuration", prep);
            SetField(mm, "mainDuration", main);
            SetField(mm, "roundsToWin", roundsToWin);
            return mm;
        }

        [Test]
        public void StartNewMatch_BeginsRoundOneInPrepPhase()
        {
            var mm = MakeManager();
            mm.StartNewMatch();

            Assert.That(mm.CurrentRoundNumber, Is.EqualTo(1));
            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Prep));
            Assert.That(mm.PhaseTimeRemaining, Is.EqualTo(10f));
        }

        [Test]
        public void PrepPhase_TransitionsToMainPhase_WhenItsDurationElapses()
        {
            var mm = MakeManager(prep: 10f, main: 150f);
            mm.StartNewMatch();

            mm.Tick(9.9f);
            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Prep));

            mm.Tick(0.2f);
            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Main));
            Assert.That(mm.PhaseTimeRemaining, Is.EqualTo(150f).Within(0.01f));
        }

        [Test]
        public void MainPhaseTimeout_WithNoResolution_DefendersWinByTimeout()
        {
            var mm = MakeManager(prep: 1f, main: 2f);
            mm.StartNewMatch();
            mm.Tick(1.1f); // -> Main

            RoundWinner? winner = null;
            mm.RoundEnded += (w, _, _) => winner = w;

            mm.Tick(2.1f);

            Assert.That(winner, Is.EqualTo(RoundWinner.Defenders));
            Assert.That(mm.DefenderRoundWins, Is.EqualTo(1));
        }

        [TestCase(true, RoundWinner.Attackers)]
        [TestCase(false, RoundWinner.Defenders)]
        public void BombOutcome_DecidesTheRound(bool exploded, RoundWinner expectedWinner)
        {
            var mm = MakeManager();
            mm.StartNewMatch();

            RoundWinner? winner = null;
            mm.RoundEnded += (w, _, _) => winner = w;

            if (exploded) mm.NotifyBombExploded();
            else mm.NotifyBombDefused();

            Assert.That(winner, Is.EqualTo(expectedWinner));
            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Ended));
        }

        [TestCase(true, RoundWinner.Defenders)]
        [TestCase(false, RoundWinner.Attackers)]
        public void EliminationOutcome_DecidesTheRound(bool attackersEliminated, RoundWinner expectedWinner)
        {
            var mm = MakeManager();
            mm.StartNewMatch();

            RoundWinner? winner = null;
            mm.RoundEnded += (w, _, _) => winner = w;

            if (attackersEliminated) mm.NotifyAttackersEliminated();
            else mm.NotifyDefendersEliminated();

            Assert.That(winner, Is.EqualTo(expectedWinner));
        }

        [Test]
        public void SecondWinCondition_InSameRound_IsIgnored()
        {
            var mm = MakeManager();
            mm.StartNewMatch();

            mm.NotifyBombExploded();
            mm.NotifyBombDefused(); // should not also count

            Assert.That(mm.AttackerRoundWins, Is.EqualTo(1));
            Assert.That(mm.DefenderRoundWins, Is.EqualTo(0));
        }

        [Test]
        public void StartNextRound_IncrementsRoundNumber_AndReturnsToPrepPhase()
        {
            var mm = MakeManager();
            mm.StartNewMatch();
            mm.NotifyBombExploded();

            mm.StartNextRound();

            Assert.That(mm.CurrentRoundNumber, Is.EqualTo(2));
            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Prep));
        }

        [Test]
        public void MatchEnds_WhenASideReachesRoundsToWin()
        {
            var mm = MakeManager(roundsToWin: 3);
            mm.StartNewMatch();

            RoundWinner? matchWinner = null;
            mm.MatchEnded += w => matchWinner = w;

            for (int round = 0; round < 3; round++)
            {
                mm.NotifyBombExploded(); // attackers win every round
                mm.StartNextRound();
            }

            Assert.That(mm.AttackerRoundWins, Is.EqualTo(3));
            Assert.That(mm.MatchWinner, Is.EqualTo(RoundWinner.Attackers));
            Assert.That(matchWinner, Is.EqualTo(RoundWinner.Attackers));
        }

        [Test]
        public void StartNextRound_IsNoOp_OnceMatchIsDecided()
        {
            var mm = MakeManager(roundsToWin: 1);
            mm.StartNewMatch();
            mm.NotifyBombExploded(); // match over immediately (1 round to win)

            mm.StartNextRound();

            Assert.That(mm.CurrentRoundNumber, Is.EqualTo(1), "Should not advance past the deciding round.");
        }

        [Test]
        public void FullMatchPlaythrough_RecordsRoundAndWinProgressCorrectly()
        {
            // Step 10 DoD: play a full match, round count and win/loss progress correctly.
            var mm = MakeManager(roundsToWin: 4);
            mm.StartNewMatch();

            // Attackers win rounds 1-3, Defenders win round 4, Attackers win round 5 (clinching it).
            bool[] attackerWinsEachRound = { true, true, true, false, true };
            foreach (bool attackersWin in attackerWinsEachRound)
            {
                if (mm.MatchWinner != null)
                    break;

                if (attackersWin) mm.NotifyBombExploded();
                else mm.NotifyBombDefused();

                if (mm.MatchWinner == null)
                    mm.StartNextRound();
            }

            Assert.That(mm.AttackerRoundWins, Is.EqualTo(4));
            Assert.That(mm.DefenderRoundWins, Is.EqualTo(1));
            Assert.That(mm.CurrentRoundNumber, Is.EqualTo(5));
            Assert.That(mm.MatchWinner, Is.EqualTo(RoundWinner.Attackers));
        }

        [Test]
        public void NewRound_ResetsDroneOperatorsAndBombPlanters()
        {
            var mm = MakeManager();

            var droneTemplate = new GameObject("DroneTemplate").AddComponent<Drone>();
            var droneOpGo = new GameObject("DroneOp");
            var droneOp = droneOpGo.AddComponent<DroneOperator>();
            typeof(DroneOperator).GetField("dronePrefab", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(droneOp, droneTemplate);

            var planterGo = new GameObject("Planter");
            var planter = planterGo.AddComponent<BombPlanter>();

            SetField(mm, "droneOperatorsToResetEachRound", new[] { droneOp });
            SetField(mm, "bombPlantersToResetEachRound", new[] { planter });

            droneOp.TryActivate(); // uses up this round's drone

            mm.StartNewMatch(); // first prep phase should already reset (fresh match)
            Assert.IsTrue(droneOp.TryActivate(), "A fresh match's first round should make the drone usable again.");

            mm.StartNextRound();
            Assert.IsTrue(droneOp.TryActivate(), "Each new round should reset the once-per-round drone.");
        }

        [Test]
        public void ObservePlanter_WiresNewlyPlantedBombsIntoRoundOutcome()
        {
            var mm = MakeManager();
            mm.StartNewMatch();

            var siteGo = new GameObject("Site");
            var site = siteGo.AddComponent<BombSite>();
            var bombPrefab = new GameObject("BombPrefab").AddComponent<Bomb>();

            var planterGo = new GameObject("Planter");
            var planter = planterGo.AddComponent<BombPlanter>();
            typeof(BombPlanter).GetField("sites", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(planter, new[] { site });
            typeof(BombPlanter).GetField("bombPrefab", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(planter, bombPrefab);
            typeof(BombPlanter).GetField("plantDuration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(planter, 1f);
            planter.transform.position = site.transform.position;

            mm.ObservePlanter(planter);

            planter.Tick(1.1f, interactHeld: true); // completes the plant
            Assert.IsNotNull(planter.PlantedBomb);

            planter.PlantedBomb.TryDefuse();

            Assert.That(mm.CurrentPhase, Is.EqualTo(RoundPhase.Ended));
            Assert.That(mm.DefenderRoundWins, Is.EqualTo(1), "A defuse on a bomb from an observed planter should end the round via the bridge.");
        }
    }
}
