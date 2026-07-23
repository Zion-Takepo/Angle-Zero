using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 19: marks wall prefabs as minimap stage information and rebuilds the Phase1 minimap
    /// with only the local Player marker. Does not place or move any map/world object.
    /// </summary>
    public static class Fix19MinimapBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private static readonly string[] StagePrefabPaths =
        {
            "Assets/_Project/Prefabs/Wall.prefab",
            "Assets/_Project/Prefabs/DestructibleWall.prefab",
        };

        [MenuItem("Angle Zero/Fix19 Minimap Information")]
        public static void Apply()
        {
            foreach (string prefabPath in StagePrefabPaths)
                AddStageElementToPrefab(prefabPath);

            EditorSceneManager.OpenScene(ScenePath);
            GameObject canvas = GameObject.Find("Canvas");
            GameObject player = GameObject.Find("Player");
            if (canvas == null || player == null)
            {
                Debug.LogError("Canvas or Player missing; run the Phase1 and Fix12 bootstraps first.");
                return;
            }

            Fix12HudLayoutBootstrap.AddMinimap(canvas, player);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 19 minimap information applied.");
        }

        private static void AddStageElementToPrefab(string prefabPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (root.GetComponent<MinimapStageElement>() == null)
                    root.AddComponent<MinimapStageElement>();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
