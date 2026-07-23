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
            instance.GetComponent<DestructibleWall>().InitializeGeometry();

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

            // Occlusion segments double as the wall's own visible SpriteRenderer -- what you see
            // is exactly what blocks a Physics2D.Linecast, by construction (see DestructibleWall's
            // own doc comment). Each starts covering half the wall's long-axis extent; together
            // they reconstruct a seamless full-length wall with no gap (State.Intact).
            var occlusionA = CreateSegment(root.transform, "OcclusionA", LayerMask.NameToLayer(PhysicsLayers.Wall), panel);
            var occlusionB = CreateSegment(root.transform, "OcclusionB", LayerMask.NameToLayer(PhysicsLayers.Wall), panel);

            var blockingA = CreateSegment(root.transform, "BlockingA", LayerMask.NameToLayer(WallBlockingLayerName), sprite: null);
            var blockingB = CreateSegment(root.transform, "BlockingB", LayerMask.NameToLayer(WallBlockingLayerName), sprite: null);

            var wall = root.AddComponent<DestructibleWall>();
            var so = new SerializedObject(wall);
            so.FindProperty("occlusionColliderA").objectReferenceValue = occlusionA;
            so.FindProperty("occlusionColliderB").objectReferenceValue = occlusionB;
            so.FindProperty("blockingColliderA").objectReferenceValue = blockingA;
            so.FindProperty("blockingColliderB").objectReferenceValue = blockingB;
            so.ApplyModifiedProperties();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, DestructibleWallPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static BoxCollider2D CreateSegment(Transform parent, string name, int layer, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;

            if (sprite != null)
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                // Match the segment's 1x1 BoxCollider2D authored footprint. In Simple mode the
                // built-in UI sprite is only 0.16 units, so every visible remnant/hole would be
                // 6.25x smaller than the physics geometry along each axis.
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = Vector2.one;
            }

            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            // Starts as the "left/bottom half" (A) or "right/top half" (B) of the wall -- set to
            // its actual per-state size/position by DestructibleWall.ApplyGap once instantiated
            // (Intact's own 50/50-no-gap split matches this default anyway).
            go.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            return collider;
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
