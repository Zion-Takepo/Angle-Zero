using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Input;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 2: replaces the Step 1 throwaway dummy with the real Player prefab
    /// (circle placeholder + facing indicator) driven by PlayerController.
    /// </summary>
    public static class Step2PlayerBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string PrefabPath = PrefabDir + "/Player.prefab";

        [MenuItem("Angle Zero/Build Step2 Player")]
        public static void BuildStep2Player()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var oldDummy = GameObject.Find("DummyTarget");
            if (oldDummy != null)
                Object.DestroyImmediate(oldDummy);

            GameObject playerPrefab = CreatePlayerPrefab();

            var inputManager = GameObject.Find("InputManager");
            var reader = inputManager != null ? inputManager.GetComponent<InputReader>() : null;
            if (reader == null)
            {
                Debug.LogError("InputManager/InputReader not found in scene; run Step1 bootstrap first.");
                return;
            }

            var existingPlayer = GameObject.Find("Player");
            if (existingPlayer != null)
                Object.DestroyImmediate(existingPlayer);

            var playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerInstance.transform.position = Vector3.zero;
            var controller = playerInstance.GetComponent<PlayerController>();
            var so = new SerializedObject(controller);
            so.FindProperty("input").objectReferenceValue = reader;
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 2 player wired into scene.");
        }

        private static GameObject CreatePlayerPrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject("Player");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(0.25f, 0.6f, 1f);
            root.transform.localScale = Vector3.one * 1.6f;

            var head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            var headSr = head.AddComponent<SpriteRenderer>();
            headSr.sprite = knob;
            headSr.color = new Color(1f, 1f, 1f);
            headSr.sortingOrder = 1;
            // Keep the facing indicator inside the body's movement footprint.
            head.transform.localPosition = new Vector3(0.07f, 0f, 0f);
            head.transform.localScale = Vector3.one * 0.3f;

            root.AddComponent<PlayerController>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
