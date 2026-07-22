using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.CameraControl;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 11: the camera (Fix 5) always followed the Player, even while operating the recon
    /// drone, so the player couldn't see what the drone was scouting. Wires the Player's
    /// DroneOperator into the existing CameraFollow component so it follows the drone while
    /// operating and reverts to the Player automatically once operation ends.
    /// </summary>
    public static class Fix11DroneCameraBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix11 Drone Camera")]
        public static void WireDroneCamera()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var cameraGo = GameObject.Find("Main Camera");
            var player = GameObject.Find("Player");
            if (cameraGo == null || player == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1, 2, 8 and Fix 5 bootstraps first.");
                return;
            }

            var follow = cameraGo.GetComponent<CameraFollow>();
            var droneOperator = player.GetComponent<DroneOperator>();
            if (follow == null || droneOperator == null)
            {
                Debug.LogError("CameraFollow or DroneOperator not found; run Fix 5 / Step 8 bootstraps first.");
                return;
            }

            var so = new SerializedObject(follow);
            so.FindProperty("droneOperator").objectReferenceValue = droneOperator;
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 11 drone camera wired.");
        }
    }
}
