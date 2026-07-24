using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Map;
using AngleZero.Vision;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 2: resizes the fog overlay to cover the whole launch map instead of a fixed 32m patch
    /// around the viewer, so the far side of the map is never left undarkened when the viewer is
    /// away from dead center (see FogOfWarRenderer's class remarks for the full explanation).
    /// </summary>
    public static class Fix2FogMapCoverageBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix2 Fog Map Coverage")]
        public static void Apply()
        {
            EditorSceneManager.OpenScene(ScenePath);
            GameObject fogObject = GameObject.Find("FogOfWar");
            if (fogObject == null)
            {
                Debug.LogError("FogOfWar missing; run the Step5 vision bootstrap first.");
                return;
            }

            var fog = fogObject.GetComponent<FogOfWarRenderer>();
            if (fog == null)
            {
                Debug.LogError("FogOfWarRenderer missing on FogOfWar.");
                return;
            }

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            float coverage = Mathf.Max(layout.Width, layout.Height);

            var serializedFog = new SerializedObject(fog);
            serializedFog.FindProperty("worldSize").floatValue = coverage;
            serializedFog.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Fix 2 Fog map coverage applied: worldSize={coverage}.");
        }
    }
}
