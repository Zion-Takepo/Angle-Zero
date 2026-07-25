using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Objective;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-5: wires a single "Phase3DefuseCoordinator" root onto the existing scene,
    /// referencing the real Phase3BombController/Phase3RoundController/TeamRoster and the three
    /// formal defender Bots (Bot=defender_bot_01, DefenderBot02, DefenderBot03). Does not create,
    /// move, or rename any Actor, and does not touch Step 12/Step 3-1..3-4's generated objects.
    /// BombDefuser is deliberately left untouched and unwired here -- see this class's own note in
    /// the Rebuild body for why.
    /// </summary>
    public static class Step3_5DefuseBuilder
    {
        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-5 requires a valid loaded scene.", nameof(scene));

            GameObject bombControllerGo = RequireRoot(scene, "Phase3BombController");
            GameObject roundControllerGo = RequireRoot(scene, "Phase3RoundController");
            GameObject rosterGo = RequireRoot(scene, "TeamRoster");
            GameObject defenderBot01 = RequireRoot(scene, "Bot");
            GameObject defenderBot02 = RequireRoot(scene, "DefenderBot02");
            GameObject defenderBot03 = RequireRoot(scene, "DefenderBot03");

            var bombController = bombControllerGo.GetComponent<Phase3BombController>();
            var roundController = roundControllerGo.GetComponent<Phase3RoundController>();
            var roster = rosterGo.GetComponent<TeamRoster>();

            GameObject coordinatorObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "Phase3DefuseCoordinator");
            if (coordinatorObject == null)
            {
                coordinatorObject = new GameObject("Phase3DefuseCoordinator");
                SceneManager.MoveGameObjectToScene(coordinatorObject, scene);
            }

            var coordinator = coordinatorObject.GetComponent<Phase3DefuseCoordinator>();
            if (coordinator == null)
                coordinator = coordinatorObject.AddComponent<Phase3DefuseCoordinator>();

            var so = new SerializedObject(coordinator);
            so.FindProperty("bombController").objectReferenceValue = bombController;
            so.FindProperty("roundController").objectReferenceValue = roundController;
            so.FindProperty("roster").objectReferenceValue = roster;

            var defendersProp = so.FindProperty("defenders");
            GameObject[] defenderGos = { defenderBot01, defenderBot02, defenderBot03 };
            defendersProp.arraySize = defenderGos.Length;
            for (int i = 0; i < defenderGos.Length; i++)
                defendersProp.GetArrayElementAtIndex(i).objectReferenceValue = defenderGos[i].GetComponent<BotAI>();

            so.FindProperty("obstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Independent judgment: BombDefuser (Step 3-4's own prototype, 8s/interactRadius 1.5m,
            // driven by SetTargetBomb()+its own Update()) is NOT attached to any defender Bot and
            // NOT wired to the real Bomb here. Phase3DefuseCoordinator fully replaces its role in
            // the real-play path (assignment, movement, the formal 5s timer, gating) by driving
            // BotAI.ExternalActionsSuspended directly rather than through a BombDefuser component,
            // exactly the way Step 3-4 left BombPlanter's own legacy Tick() path completely
            // untouched-but-inert once Phase3BombController took over. BombDefuserTests keeps
            // exercising the prototype in total isolation (its own synthetic Bomb rig, never the
            // scene's real one), so no double timer can ever run against the same Bomb.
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

    public static class Step3_5DefuseBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-5 Defuse")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_5DefuseBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-5 defuse coordinator applied.");
        }
    }
}
