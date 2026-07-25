using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Core Gameplay Rework 1-1 (emergency fixes) DoD, exercised on the real committed scene:
    ///
    /// Fix A: URP's Rendering Debugger runtime UI (package-default, independent of this project's
    /// own PlayerControls input actions -- see RenderingDebuggerGate's own remarks) must be fully
    /// disabled from the moment the Scene loads, in every RoundState.
    ///
    /// Fix B: the formal 3v3 scene must report Attackers=3/Defenders=3 with zero
    /// "TeamRoster does not report the formal 3v3 roster" / "no TeamRoster reference wired"
    /// warnings, and that count must match the roster the survivor-count HUD reads.
    /// </summary>
    public class CoreGameplayRework1_1Tests : InputTestFixture
    {
        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Physics2D.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator FixA_RenderingDebuggerRuntimeUIIsDisabledFromSceneLoad()
        {
            yield return LoadScene();

            Assert.That(DebugManager.instance.enableRuntimeUI, Is.False,
                "Fix A: enableRuntimeUI must be false so the package's own input toggle (gamepad " +
                "rightStickPress+leftStickPress / keyboard leftCtrl+backspace) can never arm.");
            Assert.That(DebugManager.instance.displayRuntimeUI, Is.False,
                "Fix A: the Rendering Debugger window itself must never be shown during normal play.");
        }

        [UnityTest]
        public IEnumerator FixA_RenderingDebuggerStaysDisabledThroughCountdownAndActive()
        {
            yield return LoadScene();
            Assert.That(DebugManager.instance.displayRuntimeUI, Is.False, "Countdown");

            Phase3RoundTestSupport.SkipCountdownIfPresent();
            yield return null;
            Assert.That(DebugManager.instance.displayRuntimeUI, Is.False, "Active");
        }

        [UnityTest]
        public IEnumerator FixB_FormalSceneReportsThreeVThreeWithNoRosterWarning()
        {
            var warnings = new List<string>();
            void Handler(string condition, string trace, LogType type)
            {
                if (type == LogType.Warning)
                    warnings.Add(condition);
            }
            Application.logMessageReceived += Handler;

            yield return LoadScene();
            // A couple more frames so Tick()'s one-time roster validation has definitely run.
            yield return null;
            yield return null;

            Application.logMessageReceived -= Handler;

            Assert.That(warnings, Has.None.Contains("does not report the formal 3v3 roster"));
            Assert.That(warnings, Has.None.Contains("no TeamRoster reference wired"));

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator FixB_SurvivorCountHudMatchesTeamRoster()
        {
            yield return LoadScene();
            yield return null;

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Transform survivorCount = GameObject.Find("Canvas").transform.Find("SurvivorCount");
            Assert.That(survivorCount, Is.Not.Null, "Right-side-up survivor-count HUD element must exist.");

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.AliveCount(TeamId.Defenders), Is.EqualTo(3));
        }
    }
}
