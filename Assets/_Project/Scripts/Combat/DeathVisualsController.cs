using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Fix (死亡時の見た目上の処理漏れ): hides every tracked SpriteRenderer once
    /// <see cref="HealthComponent.Died"/> fires, so a character at 0 HP actually disappears
    /// instead of visibly standing around (movement/firing are separately gated in
    /// PlayerController/BotAI/WeaponController -- this is the visual half).
    ///
    /// Subscribes in Start() rather than Awake()/OnEnable(): C# event subscriptions aren't
    /// serialized, so they must be (re-)established at runtime regardless (see
    /// MatchEliminationBridge for the same reasoning).
    /// </summary>
    public class DeathVisualsController : MonoBehaviour
    {
        [SerializeField] private HealthComponent health;
        [SerializeField] private SpriteRenderer[] renderersToHide;

        private void Start()
        {
            if (health != null)
                health.Died += HideRenderers;
        }

        private void HideRenderers()
        {
            if (renderersToHide == null)
                return;

            foreach (var spriteRenderer in renderersToHide)
            {
                if (spriteRenderer != null)
                    spriteRenderer.enabled = false;
            }
        }
    }
}
