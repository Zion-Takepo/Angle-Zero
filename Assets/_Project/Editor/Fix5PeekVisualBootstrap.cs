using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Combat;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 5: PeekController and CharacterHitZones were already wired correctly to each other --
    /// bodyPivot/headAnchor genuinely move while peeking, and shot resolution genuinely reads
    /// those live positions (spec 2.3/2.4 already worked mechanically). The bug was purely
    /// visual: the Player's actual rendered sprites lived elsewhere -- the body SpriteRenderer
    /// directly on the Player root (which PeekController never moves, by design, since it's the
    /// character's logical position used everywhere else), and "Head" as root's direct sibling of
    /// HeadAnchor rather than its child. So holding Peek genuinely changed hit-zone exposure, but
    /// nothing on screen ever moved -- indistinguishable from the button doing nothing.
    ///
    /// This makes BodyPivot and HeadAnchor the actual visible carriers: adds a SpriteRenderer
    /// (copied from the old root one) onto BodyPivot and removes the root's own, and reparents
    /// Head under HeadAnchor (keeping its world position, so its existing local offset is
    /// unaffected). PeekController itself needs no code change -- it already moves
    /// bodyPivot/headAnchor in world space every frame; those objects (and now their sprites)
    /// simply weren't the same thing the player could see before.
    /// </summary>
    public static class Fix5PeekVisualBootstrap
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix5 Peek Visual Wiring")]
        public static void Apply()
        {
            UpdatePrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            UpdateScene();
        }

        private static void UpdatePrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform bodyPivot = root.transform.Find("BodyPivot");
                Transform headAnchor = root.transform.Find("HeadAnchor");
                Transform head = root.transform.Find("Head");
                SpriteRenderer rootRenderer = root.GetComponent<SpriteRenderer>();

                if (bodyPivot == null || headAnchor == null || head == null || rootRenderer == null)
                {
                    Debug.LogError("Player.prefab is missing an expected child/component; aborting.");
                    return;
                }

                if (bodyPivot.GetComponent<SpriteRenderer>() == null)
                {
                    SpriteRenderer bodySprite = bodyPivot.gameObject.AddComponent<SpriteRenderer>();
                    CopySpriteRenderer(rootRenderer, bodySprite);
                }
                Object.DestroyImmediate(rootRenderer);

                head.SetParent(headAnchor, worldPositionStays: true);

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void CopySpriteRenderer(SpriteRenderer from, SpriteRenderer to)
        {
            to.sprite = from.sprite;
            to.color = from.color;
            to.sortingOrder = from.sortingOrder;
            to.sortingLayerID = from.sortingLayerID;
            to.drawMode = from.drawMode;
            to.size = from.size;
            to.sharedMaterial = from.sharedMaterial;
        }

        private static void UpdateScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("Player missing from scene; aborting.");
                return;
            }

            var deathVisuals = player.GetComponent<DeathVisualsController>();
            if (deathVisuals == null)
            {
                Debug.LogError("Player has no DeathVisualsController; run Fix13 bootstrap first.");
                return;
            }

            Transform bodyPivot = player.transform.Find("BodyPivot");
            Transform head = player.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "Head");
            if (bodyPivot == null || head == null)
            {
                Debug.LogError("Player's BodyPivot/Head is missing after the prefab update.");
                return;
            }

            var serializedController = new SerializedObject(deathVisuals);
            SerializedProperty renderersProp = serializedController.FindProperty("renderersToHide");
            renderersProp.arraySize = 2;
            renderersProp.GetArrayElementAtIndex(0).objectReferenceValue = bodyPivot.GetComponent<SpriteRenderer>();
            renderersProp.GetArrayElementAtIndex(1).objectReferenceValue = head.GetComponent<SpriteRenderer>();
            serializedController.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 5 Peek visual wiring applied.");
        }
    }
}
