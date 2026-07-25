using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Objective;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-6: wires a single "Phase3RoundOutcomeController" root onto the existing
    /// scene, referencing the real Phase3RoundController/Phase3BombController/TeamRoster. Does not
    /// create, move, or rename any Actor, and does not touch Step 12/Step 3-1..3-5's generated
    /// objects. Does not touch the legacy Phase 1/2 MatchManager -- Phase 3's TeamRoster/RoundState
    /// win system is a separate, parallel authority (spec §20), not a replacement for it.
    /// </summary>
    public static class Step3_6RoundOutcomeBuilder
    {
        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-6 requires a valid loaded scene.", nameof(scene));

            GameObject roundControllerGo = RequireRoot(scene, "Phase3RoundController");
            GameObject bombControllerGo = RequireRoot(scene, "Phase3BombController");
            GameObject rosterGo = RequireRoot(scene, "TeamRoster");

            var roundController = roundControllerGo.GetComponent<Phase3RoundController>();
            var bombController = bombControllerGo.GetComponent<Phase3BombController>();
            var roster = rosterGo.GetComponent<TeamRoster>();

            GameObject outcomeObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "Phase3RoundOutcomeController");
            if (outcomeObject == null)
            {
                outcomeObject = new GameObject("Phase3RoundOutcomeController");
                SceneManager.MoveGameObjectToScene(outcomeObject, scene);
            }

            var outcome = outcomeObject.GetComponent<Phase3RoundOutcomeController>();
            if (outcome == null)
                outcome = outcomeObject.AddComponent<Phase3RoundOutcomeController>();

            var so = new SerializedObject(outcome);
            so.FindProperty("roundController").objectReferenceValue = roundController;
            so.FindProperty("bombController").objectReferenceValue = bombController;
            so.FindProperty("roster").objectReferenceValue = roster;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"Expected exactly one root {name}, found {matches.Length}.");
            return matches[0];
        }
    }

    public static class Step3_6RoundOutcomeBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-6 Round Outcome")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_6RoundOutcomeBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-6 round outcome controller applied.");
        }
    }
}
