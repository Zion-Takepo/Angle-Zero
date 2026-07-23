using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.EditorTools
{
    /// <summary>Step 4: adds a dedicated Wall physics layer, a Wall prefab/instances in the
    /// scene, and hit-zone/health components on the Player so there's a real occludable target.</summary>
    public static class Step4WallsBootstrap
    {
        private const string WallLayerName = PhysicsLayers.Wall;
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string WallPrefabPath = PrefabDir + "/Wall.prefab";

        [MenuItem("Angle Zero/Build Step4 Walls")]
        public static void BuildStep4Walls()
        {
            EnsureWallLayerExists();

            EditorSceneManager.OpenScene(ScenePath);

            GameObject wallPrefab = CreateWallPrefab();

            var existingWallsRoot = GameObject.Find("Walls_Generated");
            if (existingWallsRoot != null)
                Object.DestroyImmediate(existingWallsRoot);
            var wallsRoot = new GameObject("Walls_Generated");

            SpawnWall(wallPrefab, wallsRoot.transform, new Vector3(2f, 0f, 0f), new Vector3(0.3f, 3f, 1f));

            AddCombatComponentsToPlayer();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 4 walls built.");
        }

        private static void EnsureWallLayerExists()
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
                if (layerProp.stringValue == WallLayerName)
                    return; // already exists

                if (string.IsNullOrEmpty(layerProp.stringValue))
                {
                    layerProp.stringValue = WallLayerName;
                    tagManager.ApplyModifiedProperties();
                    return;
                }
            }

            Debug.LogError("No free user layer slot available to create the Wall layer.");
        }

        private static GameObject CreateWallPrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite panel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("Wall");
            root.layer = LayerMask.NameToLayer(WallLayerName);

            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = panel;
            sr.color = new Color(0.45f, 0.45f, 0.5f);
            // The built-in UI sprite is only 0.16 world units in Simple mode, while the wall
            // collider is authored as a 1x1 unit panel and scaled per instance. Sliced mode with
            // a 1x1 renderer size makes the visible panel use that same authored unit footprint.
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = Vector2.one;

            var box = root.AddComponent<BoxCollider2D>();
            box.size = Vector2.one; // scaled per-instance via transform.localScale

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, WallPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SpawnWall(GameObject prefab, Transform parent, Vector3 position, Vector3 scale)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = position;
            instance.transform.localScale = scale;
        }

        private static void AddCombatComponentsToPlayer()
        {
            string playerPrefabPath = PrefabDir + "/Player.prefab";
            var contents = PrefabUtility.LoadPrefabContents(playerPrefabPath);

            if (contents.GetComponent<HealthComponent>() == null)
                contents.AddComponent<HealthComponent>();
            if (contents.GetComponent<CharacterHitZones>() == null)
                contents.AddComponent<CharacterHitZones>();

            PrefabUtility.SaveAsPrefabAsset(contents, playerPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
