using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Input;
using AngleZero.Objective;

namespace AngleZero.EditorTools
{
    /// <summary>Step 9: creates the Bomb prefab, places the map's 2 plant sites in the Phase1
    /// scene, and wires BombPlanter/BombDefuser onto the Player.</summary>
    public static class Step9BombBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string BombPrefabPath = PrefabDir + "/Bomb.prefab";

        [MenuItem("Angle Zero/Build Step9 Bomb")]
        public static void BuildStep9Bomb()
        {
            GameObject bombPrefab = CreateBombPrefab();

            EditorSceneManager.OpenScene(ScenePath);

            BombSite siteA = CreateOrUpdateSite("BombSite_A", new Vector3(6f, 3f, 0f));
            BombSite siteB = CreateOrUpdateSite("BombSite_B", new Vector3(6f, -3f, 0f));

            WirePlayer(bombPrefab, siteA, siteB);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 9 bomb objective built.");
        }

        private static GameObject CreateBombPrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject("Bomb");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(1f, 0.2f, 0.15f);
            root.transform.localScale = Vector3.one * 0.5f;
            root.AddComponent<Bomb>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BombPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static BombSite CreateOrUpdateSite(string name, Vector3 position)
        {
            var existing = GameObject.Find(name);
            if (existing != null)
                Object.DestroyImmediate(existing);

            var go = new GameObject(name);
            go.transform.position = position;

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(1f, 0.85f, 0.2f, 0.35f);
            sr.sortingOrder = -1;
            go.transform.localScale = Vector3.one * 3f; // visualizes the interact radius footprint

            return go.AddComponent<BombSite>();
        }

        private static void WirePlayer(GameObject bombPrefab, BombSite siteA, BombSite siteB)
        {
            var player = GameObject.Find("Player");
            var inputManager = GameObject.Find("InputManager");
            if (player == null || inputManager == null)
            {
                Debug.LogError("Player or InputManager not found in scene.");
                return;
            }

            var reader = inputManager.GetComponent<InputReader>();

            var planter = player.GetComponent<BombPlanter>();
            if (planter == null)
                planter = player.AddComponent<BombPlanter>();
            var planterSo = new SerializedObject(planter);
            planterSo.FindProperty("input").objectReferenceValue = reader;
            planterSo.FindProperty("bombPrefab").objectReferenceValue = bombPrefab.GetComponent<Bomb>();
            var sitesProp = planterSo.FindProperty("sites");
            sitesProp.arraySize = 2;
            sitesProp.GetArrayElementAtIndex(0).objectReferenceValue = siteA;
            sitesProp.GetArrayElementAtIndex(1).objectReferenceValue = siteB;
            planterSo.ApplyModifiedProperties();

            var defuser = player.GetComponent<BombDefuser>();
            if (defuser == null)
                defuser = player.AddComponent<BombDefuser>();
            var defuserSo = new SerializedObject(defuser);
            defuserSo.FindProperty("input").objectReferenceValue = reader;
            defuserSo.ApplyModifiedProperties();
        }
    }
}
