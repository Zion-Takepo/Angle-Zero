using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 8 DoD: "4つのボタンそれぞれにラベルが表示され、機能と対応が視覚的に分かる". Loads the
    /// real Phase1 scene and checks each of the four on-screen buttons has a non-empty text
    /// label, and that the label doesn't swallow the button's own touch input.
    /// </summary>
    public class Fix8ButtonLabelsTests : InputTestFixture
    {
        private static readonly (string buttonName, string expectedLabel)[] Expected =
        {
            ("FireButton", "撃つ"),
            ("PeekButton", "覗く"),
            ("DroneButton", "ドローン"),
            ("BreachItemButton", "破壊"),
        };

        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator EachButton_HasAVisibleNonRaycastingLabel()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var canvasGo = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasGo, "Canvas should exist in the scene.");

            foreach (var (buttonName, expectedLabel) in Expected)
            {
                var buttonTransform = canvasGo.transform.Find(buttonName);
                Assert.IsNotNull(buttonTransform, $"{buttonName} should exist in the scene.");

                var labelTransform = buttonTransform.Find("Label");
                Assert.IsNotNull(labelTransform, $"{buttonName} should have a Label child.");

                var text = labelTransform.GetComponent<Text>();
                Assert.IsNotNull(text, $"{buttonName}'s Label should have a Text component.");
                Assert.That(text.text, Is.EqualTo(expectedLabel));
                Assert.IsFalse(text.raycastTarget, $"{buttonName}'s label must not intercept touch input meant for the button.");
            }

            UnloadScene();
        }
    }
}
