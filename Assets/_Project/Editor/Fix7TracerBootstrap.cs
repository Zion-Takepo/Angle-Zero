using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 7: shots had no visual feedback at all -- damage was applied but nothing on screen
    /// showed a bullet leaving the gun (playtest finding). Attaches TracerEffect next to every
    /// WeaponController already in the scene (Player, Bot) so every firing path (player input,
    /// Bot AI) draws a brief tracer via WeaponController.ShotFired.
    /// </summary>
    public static class Fix7TracerBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix7 Tracer")]
        public static void AddTracers()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var weapons = Object.FindObjectsByType<WeaponController>(FindObjectsSortMode.None);
            if (weapons.Length == 0)
            {
                Debug.LogError("No WeaponController found in scene; run Steps 3, 11, 12 bootstraps first.");
                return;
            }

            foreach (var weapon in weapons)
            {
                if (weapon.GetComponent<TracerEffect>() == null)
                    weapon.gameObject.AddComponent<TracerEffect>();
            }

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Fix 7 tracer added to {weapons.Length} weapon(s).");
        }
    }
}
