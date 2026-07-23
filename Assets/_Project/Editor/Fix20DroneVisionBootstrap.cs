using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Player;
using AngleZero.Vision;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 20: wires the existing world-space fog renderer to DroneOperator. The existing
    /// Screen Space Overlay Canvas remains separate, so HUD, controls, and minimap are not
    /// darkened and no new raycast target is introduced.
    /// </summary>
    public static class Fix20DroneVisionBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix20 Drone Limited Vision")]
        public static void Apply()
        {
            EditorSceneManager.OpenScene(ScenePath);
            GameObject player = GameObject.Find("Player");
            GameObject fogObject = GameObject.Find("FogOfWar");
            if (player == null || fogObject == null)
            {
                Debug.LogError("Player or FogOfWar missing; run the Phase1 and Step5 bootstraps first.");
                return;
            }

            var droneOperator = player.GetComponent<DroneOperator>();
            var fog = fogObject.GetComponent<FogOfWarRenderer>();
            if (droneOperator == null || fog == null)
            {
                Debug.LogError("DroneOperator or FogOfWarRenderer missing.");
                return;
            }

            var serializedFog = new SerializedObject(fog);
            serializedFog.FindProperty("droneOperator").objectReferenceValue = droneOperator;
            serializedFog.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 20 Drone limited vision applied.");
        }
    }
}
