using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Environment;

namespace AngleZero.EditorTools
{
    /// <summary>Step 6: adds a WallBlocking physics layer (for movement collision, separate from
    /// the Wall layer used for bullet/vision occlusion), a DestructibleWall prefab whose two
    /// child colliders are toggled independently per wall stage, and wires the Player to be
    /// physically blocked by solid walls.</summary>
    public static class Step6DestructibleWallsBootstrap
    {
        private const string WallBlockingLayerName = PhysicsLayers.WallBlocking;
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string DestructibleWallPrefabPath = PrefabDir + "/DestructibleWall.prefab";

        [MenuItem("Angle Zero/Build Step6 Destructible Walls")]
        public static void BuildStep6DestructibleWalls()
        {
            EnsureLayerExists(WallBlockingLayerName);

            EditorSceneManager.OpenScene(ScenePath);

            GameObject wallPrefab = CreateDestructibleWallPrefab();

            var existing = GameObject.Find("DestructibleWall_Generated");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab);
            instance.name = "DestructibleWall_Generated";
            instance.transform.position = new Vector3(-2f, 0f, 0f);
            instance.transform.localScale = new Vector3(0.3f, 3f, 1f);

            WireUpPlayerBlockingMask();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 6 destructible walls built.");
        }

        private static void EnsureLayerExists(string layerName)
        {
            var tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets.Length == 0)
            {
                Debug.LogError("Could not load ProjectSettings/TagManager.asset");
                return;
            }

            var tagManager = new SerializedObject(tagManagerAssets[0]);
            var layers = tagManager.FindProperty("layers");

            for (int i = 8; i < layers.arraySize; i++)
            {
                var layerProp = layers.GetArrayElementAtIndex(i);
                if (layerProp.stringValue == layerName)
                    return;

                if (string.IsNullOrEmpty(layerProp.stringValue))
                {
                    layerProp.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                    return;
                }
            }

            Debug.LogError($"No free user layer slot available to create the {layerName} layer.");
        }

        private static GameObject CreateDestructibleWallPrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite panel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("DestructibleWall");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = panel;

            var occlusionGo = new GameObject("OcclusionCollider");
            occlusionGo.transform.SetParent(root.transform, false);
            occlusionGo.layer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            var occlusionCollider = occlusionGo.AddComponent<BoxCollider2D>();
            occlusionCollider.size = Vector2.one;

            var blockingGo = new GameObject("BlockingCollider");
            blockingGo.transform.SetParent(root.transform, false);
            blockingGo.layer = LayerMask.NameToLayer(WallBlockingLayerName);
            var blockingCollider = blockingGo.AddComponent<BoxCollider2D>();
            blockingCollider.size = Vector2.one;

            var wall = root.AddComponent<DestructibleWall>();
            var so = new SerializedObject(wall);
            so.FindProperty("occlusionCollider").objectReferenceValue = occlusionCollider;
            so.FindProperty("blockingCollider").objectReferenceValue = blockingCollider;
            so.FindProperty("spriteRenderer").objectReferenceValue = sr;
            so.ApplyModifiedProperties();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, DestructibleWallPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void WireUpPlayerBlockingMask()
        {
            string playerPrefabPath = PrefabDir + "/Player.prefab";
            var contents = PrefabUtility.LoadPrefabContents(playerPrefabPath);

            var controller = contents.GetComponent<AngleZero.Player.PlayerController>();
            if (controller == null)
            {
                Debug.LogError("Player prefab has no PlayerController.");
                return;
            }

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(WallBlockingLayerName);
            var so = new SerializedObject(controller);
            so.FindProperty("blockingMask").intValue = (1 << wallLayer) | (1 << wallBlockingLayer);
            so.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(contents, playerPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
