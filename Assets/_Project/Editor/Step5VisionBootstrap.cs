using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Player;
using AngleZero.Vision;

namespace AngleZero.EditorTools
{
    /// <summary>Step 5: wires a FogOfWarRenderer onto the Player so the hybrid near-circle
    /// + far-cone vision shape darkens everything outside it in the Phase1 scene.</summary>
    public static class Step5VisionBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step5 Vision")]
        public static void BuildStep5Vision()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("Player not found in scene; run Step2 bootstrap first.");
                return;
            }

            var existing = GameObject.Find("FogOfWar");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var fogGo = new GameObject("FogOfWar");
            var sr = fogGo.AddComponent<SpriteRenderer>();
            sr.color = Color.white; // tint comes from the generated texture itself

            var fog = fogGo.AddComponent<FogOfWarRenderer>();
            var so = new SerializedObject(fog);
            so.FindProperty("viewer").objectReferenceValue = player.transform;
            so.FindProperty("droneOperator").objectReferenceValue = player.GetComponent<DroneOperator>();
            so.FindProperty("obstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 5 vision built.");
        }
    }
}
