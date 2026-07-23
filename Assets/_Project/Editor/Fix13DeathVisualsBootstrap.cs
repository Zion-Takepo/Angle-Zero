using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 13: HealthComponent.Died only ever notified MatchManager (via
    /// MatchEliminationBridge) for round-ending purposes -- nothing hid a dead character or
    /// stopped it from moving/firing (see PlayerController/BotAI/WeaponController's own
    /// IsDead checks, added alongside this). Wires DeathVisualsController onto both Player and
    /// Bot, hiding their root + Head SpriteRenderers once they die.
    /// </summary>
    public static class Fix13DeathVisualsBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix13 Death Visuals")]
        public static void WireDeathVisuals()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            if (player == null || bot == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 2 and 11 bootstraps first.");
                return;
            }

            Wire(player);
            Wire(bot);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 13 death visuals wired.");
        }

        private static void Wire(GameObject character)
        {
            var health = character.GetComponent<HealthComponent>();
            if (health == null)
            {
                Debug.LogWarning($"{character.name} has no HealthComponent; skipping.");
                return;
            }

            var controller = character.GetComponent<DeathVisualsController>();
            if (controller == null)
                controller = character.AddComponent<DeathVisualsController>();

            var rootRenderer = character.GetComponent<SpriteRenderer>();
            var headTransform = character.transform.Find("Head");
            var headRenderer = headTransform != null ? headTransform.GetComponent<SpriteRenderer>() : null;

            var renderers = headRenderer != null
                ? new[] { rootRenderer, headRenderer }
                : new[] { rootRenderer };

            var so = new SerializedObject(controller);
            so.FindProperty("health").objectReferenceValue = health;
            var renderersProp = so.FindProperty("renderersToHide");
            renderersProp.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
                renderersProp.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.ApplyModifiedProperties();
        }
    }
}
