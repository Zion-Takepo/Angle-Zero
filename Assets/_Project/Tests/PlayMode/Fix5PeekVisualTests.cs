using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 5 DoD: Peek was already implemented and its 2.3/2.4 partial-exposure hit-zone logic
    /// already worked (bodyPivot/headAnchor genuinely moved, and CharacterHitZones read them
    /// live) -- but nothing the player could actually see moved, since the visible sprites lived
    /// on separate, un-offset objects. This confirms the real, rendered SpriteRenderers now move
    /// with the peek offset, on the real committed Player.
    /// </summary>
    public class Fix5PeekVisualTests : InputTestFixture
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
            Phase3RoundTestSupport.SkipCountdownIfPresent();
        }

        [UnityTest]
        public IEnumerator HoldingPeek_MovesTheActualVisibleSprites_AndReleasingRestoresThem()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            PeekController peek = player.GetComponent<PeekController>();
            Transform bodyPivot = player.transform.Find("BodyPivot");
            Transform head = player.GetComponentsInChildren<Transform>(true)
                .First(t => t.name == "Head");

            SpriteRenderer bodyRenderer = bodyPivot.GetComponent<SpriteRenderer>();
            SpriteRenderer headRenderer = head.GetComponent<SpriteRenderer>();
            Assert.That(bodyRenderer, Is.Not.Null, "The Player's body sprite must live on BodyPivot.");
            Assert.That(headRenderer, Is.Not.Null, "The Player's head sprite must still render.");
            Assert.That(bodyRenderer.enabled, Is.True);
            Assert.That(headRenderer.enabled, Is.True);

            Vector3 restPosition = player.transform.position;
            // Head keeps its own small forward local offset (unrelated to peeking) from its
            // parent HeadAnchor, so its rest world position isn't exactly the player's root --
            // capture it directly instead of assuming zero offset.
            Vector3 headRestPosition = head.position;
            Assert.That(bodyPivot.position, Is.EqualTo(restPosition));

            peek.Apply(peeking: true);

            Assert.That(bodyPivot.position.x, Is.Not.EqualTo(restPosition.x),
                "The visible body sprite's own transform must actually move while peeking.");
            Assert.That(head.position.x, Is.Not.EqualTo(headRestPosition.x),
                "The visible head sprite's own transform must actually move while peeking.");
            Assert.That(Mathf.Abs(head.position.x - restPosition.x),
                Is.GreaterThan(Mathf.Abs(bodyPivot.position.x - restPosition.x)),
                "The head must lean further out than the body while peeking (spec 2.4).");

            peek.Apply(peeking: false);

            Assert.That(bodyPivot.position, Is.EqualTo(restPosition),
                "Releasing Peek must snap the body back to the cover position.");
            Assert.That(Vector2.Distance(head.position, headRestPosition), Is.LessThan(0.001f),
                "Releasing Peek must snap the head back to its cover position.");
        }
    }
}
