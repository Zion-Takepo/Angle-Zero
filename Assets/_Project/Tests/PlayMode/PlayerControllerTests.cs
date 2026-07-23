using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Automated stand-in for the Step 2 DoD ("move direction and aim direction work
    /// independently"), since no interactive Editor session is available in this workflow.
    /// </summary>
    public class PlayerControllerTests : InputTestFixture
    {
        private static readonly FieldInfo ReaderActionsField =
            typeof(InputReader).GetField("actions", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo PlayerInputField =
            typeof(PlayerController).GetField("input", BindingFlags.NonPublic | BindingFlags.Instance);

        [UnityTest]
        public IEnumerator MoveAndAim_ActIndependently()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            var actionsAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actionsAsset.AddActionMap("Gameplay");
            map.AddAction("Move", binding: "<Gamepad>/leftStick");
            map.AddAction("Aim", binding: "<Gamepad>/rightStick");
            map.AddAction("Peek", type: InputActionType.Button, binding: "<Gamepad>/leftShoulder");
            map.AddAction("Drone", type: InputActionType.Button, binding: "<Gamepad>/rightShoulder");
            map.AddAction("Interact", type: InputActionType.Button, binding: "<Gamepad>/buttonSouth");
            map.AddAction("Fire", type: InputActionType.Button, binding: "<Gamepad>/rightTrigger");
            map.AddAction("BreachItem", type: InputActionType.Button, binding: "<Gamepad>/leftTrigger");

            var readerGo = new GameObject("Reader");
            readerGo.SetActive(false);
            var reader = readerGo.AddComponent<InputReader>();
            ReaderActionsField.SetValue(reader, actionsAsset);
            readerGo.SetActive(true);

            var playerGo = new GameObject("Player");
            var controller = playerGo.AddComponent<PlayerController>();
            PlayerInputField.SetValue(controller, reader);

            Vector3 startPos = playerGo.transform.position;

            // Move only: position changes, facing does not.
            Set(gamepad.leftStick, new Vector2(1f, 0f));
            yield return null;
            yield return null;

            Assert.That(playerGo.transform.position.x, Is.GreaterThan(startPos.x));
            Assert.That(playerGo.transform.rotation.eulerAngles.z, Is.EqualTo(0f).Within(0.5f),
                "Moving without aim input should not rotate the player.");

            // Aim only (move released): facing changes, but position holds while unmoving.
            Set(gamepad.leftStick, Vector2.zero);
            Set(gamepad.rightStick, new Vector2(0f, 1f));
            yield return null;
            yield return null;

            Vector3 posAfterAimOnly = playerGo.transform.position;
            yield return null;
            yield return null;

            Assert.That(playerGo.transform.rotation.eulerAngles.z, Is.EqualTo(90f).Within(2f),
                "Aim stick pointing +Y should face the player toward +Y.");
            Assert.That(Vector3.Distance(playerGo.transform.position, posAfterAimOnly), Is.LessThan(0.01f),
                "Aiming without move input should not translate the player.");

            Object.DestroyImmediate(readerGo);
            Object.DestroyImmediate(playerGo);
            Object.DestroyImmediate(actionsAsset);
        }

        /// <summary>
        /// Fix (死亡時の見た目上の処理漏れ) DoD: a dead player must not keep moving or turning to
        /// aim, even while move/aim input is actively held.
        /// </summary>
        [UnityTest]
        public IEnumerator DeadPlayer_DoesNotMoveOrRotate_EvenWithInputHeld()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            var actionsAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actionsAsset.AddActionMap("Gameplay");
            map.AddAction("Move", binding: "<Gamepad>/leftStick");
            map.AddAction("Aim", binding: "<Gamepad>/rightStick");
            map.AddAction("Peek", type: InputActionType.Button, binding: "<Gamepad>/leftShoulder");
            map.AddAction("Drone", type: InputActionType.Button, binding: "<Gamepad>/rightShoulder");
            map.AddAction("Interact", type: InputActionType.Button, binding: "<Gamepad>/buttonSouth");
            map.AddAction("Fire", type: InputActionType.Button, binding: "<Gamepad>/rightTrigger");
            map.AddAction("BreachItem", type: InputActionType.Button, binding: "<Gamepad>/leftTrigger");

            var readerGo = new GameObject("Reader");
            readerGo.SetActive(false);
            var reader = readerGo.AddComponent<InputReader>();
            ReaderActionsField.SetValue(reader, actionsAsset);
            readerGo.SetActive(true);

            var playerGo = new GameObject("Player");
            var health = playerGo.AddComponent<HealthComponent>();
            var controller = playerGo.AddComponent<PlayerController>();
            PlayerInputField.SetValue(controller, reader);

            health.ApplyDamage(999f, HitZone.Body);
            Assert.IsTrue(health.IsDead);

            Vector3 startPos = playerGo.transform.position;
            Quaternion startRotation = playerGo.transform.rotation;

            Set(gamepad.leftStick, new Vector2(1f, 0f));
            Set(gamepad.rightStick, new Vector2(0f, 1f));
            yield return null;
            yield return null;
            yield return null;

            Assert.That(playerGo.transform.position, Is.EqualTo(startPos), "A dead player should not move even with move input held.");
            Assert.That(playerGo.transform.rotation, Is.EqualTo(startRotation), "A dead player should not rotate to aim even with aim input held.");

            Object.DestroyImmediate(readerGo);
            Object.DestroyImmediate(playerGo);
            Object.DestroyImmediate(actionsAsset);
        }
    }
}
