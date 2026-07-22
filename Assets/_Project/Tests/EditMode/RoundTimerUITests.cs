using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Match;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>§18 HUD DoD: the round timer shows the current phase's remaining time.</summary>
    public class RoundTimerUITests
    {
        private static void SetMatchManagerField(object target, string name, object value) =>
            typeof(MatchManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static void SetUiField(object target, string name, object value) =>
            typeof(RoundTimerUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static MatchManager MakeManager(float prep = 10f, float main = 150f)
        {
            var mm = new GameObject("MatchManager").AddComponent<MatchManager>();
            SetMatchManagerField(mm, "prepDuration", prep);
            SetMatchManagerField(mm, "mainDuration", main);
            SetMatchManagerField(mm, "roundsToWin", 4);
            return mm;
        }

        private static (RoundTimerUI ui, Text text) MakeUi(MatchManager matchManager)
        {
            var ui = new GameObject("RoundTimer").AddComponent<RoundTimerUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetUiField(ui, "matchManager", matchManager);
            SetUiField(ui, "timerText", text);
            return (ui, text);
        }

        [Test]
        public void ShowsWholeMinutesAndSeconds()
        {
            var mm = MakeManager(main: 150f);
            mm.StartNewMatch();
            mm.Tick(10f); // -> Main phase, 150s remaining

            var (ui, text) = MakeUi(mm);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("2:30"));
        }

        [Test]
        public void PadsSecondsBelowTen()
        {
            var mm = MakeManager(prep: 10f, main: 65f);
            mm.StartNewMatch();
            mm.Tick(10f); // -> Main, 65s remaining

            var (ui, text) = MakeUi(mm);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("1:05"));
        }

        [Test]
        public void NoMatchManager_DoesNotThrow()
        {
            var ui = new GameObject("RoundTimer").AddComponent<RoundTimerUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetUiField(ui, "timerText", text);

            Assert.DoesNotThrow(() => ui.Tick());
        }
    }
}
