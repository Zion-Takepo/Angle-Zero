using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using AngleZero.Input;
using AngleZero.Debugging;

namespace AngleZero.Tests
{
    /// <summary>
    /// Automated stand-in for the Step 1 DoD ("stick input moves/rotates a dummy object
    /// in the Editor"), since no interactive Editor session is available in this workflow.
    /// </summary>
    public class Step1_MoveAimTests : InputTestFixture
    {
        private static readonly FieldInfo ReaderActionsField =
            typeof(InputReader).GetField("actions", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo MoverInputField =
            typeof(InputDebugMover).GetField("input", BindingFlags.NonPublic | BindingFlags.Instance);

        [UnityTest]
        public IEnumerator MoveStick_TranslatesObject_AimStick_RotatesObject()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            var actionsAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actionsAsset.AddActionMap("Gameplay");
            map.AddAction("Move", binding: "<Gamepad>/leftStick");
            map.AddAction("Aim", binding: "<Gamepad>/rightStick");

            var readerGo = new GameObject("Reader");
            readerGo.SetActive(false);
            var reader = readerGo.AddComponent<InputReader>();
            ReaderActionsField.SetValue(reader, actionsAsset);
            readerGo.SetActive(true);

            var dummyGo = new GameObject("Dummy");
            var mover = dummyGo.AddComponent<InputDebugMover>();
            MoverInputField.SetValue(mover, reader);

            Vector3 startPos = dummyGo.transform.position;

            Set(gamepad.leftStick, new Vector2(1f, 0f));
            yield return null;
            yield return null;

            Assert.That(dummyGo.transform.position.x, Is.GreaterThan(startPos.x),
                "Move stick input should translate the dummy object along +X.");
            Assert.That(Mathf.Abs(dummyGo.transform.position.y - startPos.y), Is.LessThan(0.01f),
                "Move stick input along X only should not move the object along Y.");

            Set(gamepad.leftStick, Vector2.zero);
            Set(gamepad.rightStick, new Vector2(0f, 1f));
            yield return null;
            yield return null;

            float facingAngle = dummyGo.transform.rotation.eulerAngles.z;
            Assert.That(facingAngle, Is.EqualTo(90f).Within(2f),
                "Aim stick pointing +Y should rotate the dummy object to face +Y (90 degrees), independent of move input.");

            Object.Destroy(readerGo);
            Object.Destroy(dummyGo);
            Object.Destroy(actionsAsset);
        }
    }
}
