using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.CameraControl;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-9 turns on CameraFollow's map-bounds clamp for the real Main Camera only, so it
    /// never shows the void past the finalized 44x44 LaunchMap edge. No other Camera/HUD change
    /// was needed: the minimap already projects from MapLayoutCatalog.LaunchMap (Fix19) and the
    /// rest of the HUD reads live component state rather than any map-size assumption.
    /// </summary>
    public static class Step12_9CameraBuilder
    {
        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException(
                    "Step 12-9 requires a valid loaded scene.", nameof(scene));

            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == "Main Camera")
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException(
                    $"Expected exactly one root Main Camera, found {matches.Length}.");

            CameraFollow follow = matches[0].GetComponent<CameraFollow>();
            if (follow == null)
                throw new InvalidOperationException("Main Camera must keep its CameraFollow.");

            SerializedObject serializedFollow = new SerializedObject(follow);
            serializedFollow.FindProperty("clampToMapBounds").boolValue = true;
            serializedFollow.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public static class Step12_9CameraBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-9 Camera Bounds")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_9CameraBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-9 Main Camera map-bounds clamp enabled.");
        }
    }
}
