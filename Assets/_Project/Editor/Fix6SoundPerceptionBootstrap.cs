using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 6 (game_spec.md §19): wires a SoundPerceptionRenderer onto a new scene root so the
    /// player's own sound-perception radius renders as a translucent circle centered on them,
    /// following the same "own scene root + viewer reference" shape as Step5's FogOfWar rather
    /// than parenting under Player, so the circle's world-space scale isn't affected by the
    /// Player prefab's own 1.6 localScale.
    /// </summary>
    public static class Fix6SoundPerceptionBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix6 Sound Perception")]
        public static void Apply()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            var inputManager = GameObject.Find("InputManager");
            if (player == null || inputManager == null)
            {
                Debug.LogError("Player or InputManager not found in scene; run Step1/Step2 bootstraps first.");
                return;
            }

            var weapon = player.GetComponent<WeaponController>();
            var input = inputManager.GetComponent<AngleZero.Input.InputReader>();

            var existing = GameObject.Find("SoundPerception");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var go = new GameObject("SoundPerception");
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.sortingOrder = -1; // above the floor/walls, below character sprites

            var renderer = go.AddComponent<SoundPerceptionRenderer>();
            var so = new SerializedObject(renderer);
            so.FindProperty("viewer").objectReferenceValue = player.transform;
            so.FindProperty("input").objectReferenceValue = input;
            so.FindProperty("weapon").objectReferenceValue = weapon;
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 6 sound perception radius applied.");
        }
    }
}
