using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Round;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>
    /// §18 HUD DoD: the round timer shows the current phase's remaining time, synchronized with
    /// the real Phase3RoundController state machine. Previously read a completely separate
    /// AngleZero.Match.MatchManager timer (Prep 10s / Main 150s) that ran independently of
    /// Phase3RoundController's own Countdown(3s)/Active(150s) clock -- see RoundTimerUI.cs's own
    /// doc for the Round State同期バグ this replaced.
    /// </summary>
    public class RoundTimerUITests
    {
        private static void SetUiField(object target, string name, object value) =>
            typeof(RoundTimerUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static Phase3RoundController MakeController()
        {
            var controller = new GameObject("Phase3RoundController").AddComponent<Phase3RoundController>();
            controller.InitializeRound(); // -> Countdown, 3s remaining (Phase3RoundSettingsCatalog.Default)
            return controller;
        }

        private static (RoundTimerUI ui, Text text) MakeUi(Phase3RoundController controller)
        {
            var ui = new GameObject("RoundTimer").AddComponent<RoundTimerUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetUiField(ui, "roundController", controller);
            SetUiField(ui, "timerText", text);
            return (ui, text);
        }

        [Test]
        public void DuringCountdown_ShowsCountdownRemaining()
        {
            Phase3RoundController controller = MakeController();

            var (ui, text) = MakeUi(controller);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("0:03"));
        }

        [Test]
        public void ActivePhase_ShowsWholeMinutesAndSeconds()
        {
            Phase3RoundController controller = MakeController();
            controller.Tick(3f); // -> Active, 150s remaining

            var (ui, text) = MakeUi(controller);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("2:30"));
        }

        [Test]
        public void ActivePhase_PadsSecondsBelowTen()
        {
            Phase3RoundController controller = MakeController();
            controller.Tick(3f);  // -> Active, 150s remaining
            controller.Tick(55f); // 95s remaining

            var (ui, text) = MakeUi(controller);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("1:35"));
        }

        [Test]
        public void NoRoundController_DoesNotThrow()
        {
            var ui = new GameObject("RoundTimer").AddComponent<RoundTimerUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetUiField(ui, "timerText", text);

            Assert.DoesNotThrow(() => ui.Tick());
        }
    }
}
