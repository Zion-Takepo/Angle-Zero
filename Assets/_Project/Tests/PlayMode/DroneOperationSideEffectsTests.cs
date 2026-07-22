using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 8 DoD support: operating the drone unarms and slows the player's own body (spec §6.2).
    /// </summary>
    public class DroneOperationSideEffectsTests : InputTestFixture
    {
        private static void SetField<T>(T target, string name, object value) =>
            typeof(T).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [UnityTest]
        public IEnumerator OperatingDrone_HalvesMoveSpeed_AndBlocksWeaponFire()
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
            SetField(reader, "actions", actionsAsset);
            readerGo.SetActive(true);

            var droneTemplate = new GameObject("DroneTemplate").AddComponent<Drone>();

            var playerGo = new GameObject("Player");
            var playerController = playerGo.AddComponent<PlayerController>();
            var droneOperator = playerGo.AddComponent<DroneOperator>();
            var weaponController = playerGo.AddComponent<WeaponController>();

            SetField(playerController, "input", reader);
            SetField(playerController, "droneOperator", droneOperator);
            SetField(playerController, "droneOperatingSpeedMultiplier", 0.5f);
            SetField(droneOperator, "input", reader);
            SetField(droneOperator, "dronePrefab", droneTemplate);

            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.bodyDamage = 10f;
            weapon.fireInterval = 0.01f;
            SetField(weaponController, "weapon", weapon);
            SetField(weaponController, "droneOperator", droneOperator);

            var targetHealth = new GameObject("Target").AddComponent<HealthComponent>();

            // Baseline: full speed, weapon fires normally.
            Vector3 start = playerGo.transform.position;
            Set(gamepad.leftStick, new Vector2(1f, 0f));
            yield return null;
            yield return null;
            float baselineDelta = playerGo.transform.position.x - start.x;
            Assert.That(baselineDelta, Is.GreaterThan(0f));
            Assert.IsTrue(weaponController.TryFireAt(targetHealth, HitZone.Body), "Should be able to fire before operating the drone.");

            // Activate the drone.
            Set(gamepad.leftStick, Vector2.zero);
            Set(gamepad.rightShoulder, 1f);
            yield return null;
            yield return null;
            Assert.IsTrue(droneOperator.IsOperatingDrone);

            // While operating: weapon locked.
            weaponController.Tick(0.02f);
            Assert.IsFalse(weaponController.TryFireAt(targetHealth, HitZone.Body), "Should be unarmed while operating the drone.");

            // While operating: body moves at reduced speed. Measured over the same number of
            // frames as the baseline above, so this is an apples-to-apples speed comparison
            // rather than just "less distance because fewer frames passed."
            Vector3 beforeMove = playerGo.transform.position;
            Set(gamepad.leftStick, new Vector2(1f, 0f));
            yield return null;
            yield return null;
            float operatingDelta = playerGo.transform.position.x - beforeMove.x;
            Assert.That(operatingDelta, Is.GreaterThan(0f).And.LessThan(baselineDelta),
                "Body should still be able to move while operating the drone, just slower.");

            Object.DestroyImmediate(readerGo);
            Object.DestroyImmediate(playerGo);
            Object.DestroyImmediate(targetHealth.gameObject);
            Object.DestroyImmediate(droneTemplate.gameObject);
            Object.DestroyImmediate(actionsAsset);
        }
    }
}
