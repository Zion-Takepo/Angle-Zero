using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 6 DoD (game_spec.md §19): the sound-perception circle's radius must visibly differ
    /// between standing still, moving at full stick deflection, and firing. Initial values:
    /// minRadius 3m (stationary), maxRadius 8m (full move), fireSpikeRadius 12m for 1.5s after a
    /// shot (see SoundPerceptionRenderer).
    /// </summary>
    public class Fix6SoundPerceptionTests : InputTestFixture
    {
        private static readonly FieldInfo InputField =
            typeof(SoundPerceptionRenderer).GetField("input", BindingFlags.NonPublic | BindingFlags.Instance);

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
            Phase3RoundTestSupport.SkipCountdownIfPresent();
        }

        [UnityTest]
        public IEnumerator RadiusChanges_BetweenStationary_Moving_AndFiring()
        {
            yield return LoadScene();

            GameObject soundGo = GameObject.Find("SoundPerception");
            Assert.That(soundGo, Is.Not.Null, "SoundPerception must exist in the committed scene.");
            var renderer = soundGo.GetComponent<SoundPerceptionRenderer>();
            Assert.That(renderer, Is.Not.Null);

            var input = (AngleZero.Input.InputReader)InputField.GetValue(renderer);
            Assert.That(input, Is.Not.Null, "SoundPerceptionRenderer must be wired to the real InputReader.");

            var player = GameObject.Find("Player");
            var weapon = player.GetComponent<WeaponController>();
            Assert.That(weapon, Is.Not.Null);

            // Stationary: no move input.
            SetMoveInput(input, Vector2.zero);
            renderer.Tick(0.1f);
            float stationaryRadius = renderer.CurrentRadius;

            // Full-speed movement: max stick deflection.
            SetMoveInput(input, Vector2.up);
            renderer.Tick(0.1f);
            float movingRadius = renderer.CurrentRadius;

            Assert.That(movingRadius, Is.GreaterThan(stationaryRadius),
                "Moving at full stick deflection must widen the radius versus standing still.");

            // Firing: back to stationary input, but a shot was just fired.
            SetMoveInput(input, Vector2.zero);
            renderer.Tick(0.1f); // let the radius settle back down before firing
            float settledRadius = renderer.CurrentRadius;
            Assert.That(settledRadius, Is.EqualTo(stationaryRadius).Within(0.01f));

            weapon.TryFireInDirection(Vector2.right, ~0);
            renderer.Tick(0.1f);
            float firingRadius = renderer.CurrentRadius;

            Assert.That(firingRadius, Is.GreaterThan(settledRadius),
                "Firing must temporarily spike the radius even while otherwise stationary.");
            Assert.That(firingRadius, Is.GreaterThan(movingRadius),
                "The firing spike must exceed even full-speed movement's radius.");
        }

        private static void SetMoveInput(AngleZero.Input.InputReader input, Vector2 value)
        {
            typeof(AngleZero.Input.InputReader)
                .GetProperty("MoveInput", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(input, value);
        }
    }
}
