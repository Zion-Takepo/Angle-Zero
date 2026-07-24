using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 3: Step 12-9's map-bounds clamp was removed from CameraFollow entirely (game_spec.md
    /// §18.3), so this just re-saves the committed scene to drop its now-obsolete serialized
    /// clampToMapBounds value.
    /// </summary>
    public static class Fix3CameraCenterLockBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix3 Camera Center Lock")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 3 Camera center lock applied (map-bounds clamp field dropped).");
        }
    }
}
