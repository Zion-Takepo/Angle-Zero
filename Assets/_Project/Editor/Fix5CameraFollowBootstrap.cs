using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.CameraControl;

namespace AngleZero.EditorTools
{
    /// <summary>Fix 5: wires CameraFollow onto the Main Camera, targeting the Player.</summary>
    public static class Fix5CameraFollowBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix5 Camera Follow")]
        public static void AddCameraFollow()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var cameraGo = GameObject.Find("Main Camera");
            var player = GameObject.Find("Player");
            if (cameraGo == null || player == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1 and 2 bootstraps first.");
                return;
            }

            var follow = cameraGo.GetComponent<CameraFollow>();
            if (follow == null)
                follow = cameraGo.AddComponent<CameraFollow>();

            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = player.transform;
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 5 camera follow added.");
        }
    }
}
