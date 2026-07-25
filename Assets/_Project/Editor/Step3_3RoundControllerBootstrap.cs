using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-3: creates the single scene-root Phase3RoundController and wires its
    /// optional roundController reference onto every existing gate-aware component (Player's
    /// PlayerController/PlayerCombat/PeekController/DroneOperator/BombPlanter/BombDefuser/
    /// BreachItemUser, and each of the 6 Actors' BotAI where present). Does not create, move, or
    /// rename any Actor, and does not touch TeamRoster/TeamMember, MatchManager, or any Step 12
    /// map generated object.
    /// </summary>
    public static class Step3_3RoundControllerBuilder
    {
        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-3 requires a valid loaded scene.", nameof(scene));

            GameObject player = RequireRoot(scene, "Player");
            GameObject rosterObject = RequireRoot(scene, "TeamRoster");
            var roster = rosterObject.GetComponent<TeamRoster>();
            if (roster == null)
                throw new InvalidOperationException("TeamRoster GameObject has no TeamRoster component.");

            GameObject controllerObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "Phase3RoundController");
            if (controllerObject == null)
            {
                controllerObject = new GameObject("Phase3RoundController");
                // A plain `new GameObject` lands in whichever scene is currently active, which is
                // not necessarily the (possibly additively-loaded) `scene` parameter -- explicit
                // move required, the same reasoning PrefabUtility.InstantiatePrefab(prefab, scene)
                // handles automatically for Step 3-2's Actor instances.
                SceneManager.MoveGameObjectToScene(controllerObject, scene);
            }

            var controller = controllerObject.GetComponent<Phase3RoundController>();
            if (controller == null)
                controller = controllerObject.AddComponent<Phase3RoundController>();

            var droneOperator = player.GetComponent<DroneOperator>();

            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("teamRoster").objectReferenceValue = roster;
            var droneStopProp = controllerSo.FindProperty("droneOperatorsToStopOnEnded");
            droneStopProp.arraySize = droneOperator != null ? 1 : 0;
            if (droneOperator != null)
                droneStopProp.GetArrayElementAtIndex(0).objectReferenceValue = droneOperator;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            WireField(player.GetComponent<PlayerController>(), controller);
            WireField(player.GetComponent<PlayerCombat>(), controller);
            WireField(player.GetComponent<PeekController>(), controller);
            WireField(droneOperator, controller);
            WireField(player.GetComponent<BombPlanter>(), controller);
            WireField(player.GetComponent<BombDefuser>(), controller);
            WireField(player.GetComponent<BreachItemUser>(), controller);

            foreach (string botName in new[] { "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
            {
                GameObject bot = scene.GetRootGameObjects().SingleOrDefault(root => root.name == botName);
                if (bot != null)
                    WireField(bot.GetComponent<BotAI>(), controller);
            }
        }

        private static void WireField(UnityEngine.Object component, Phase3RoundController controller)
        {
            if (component == null)
                return;

            var so = new SerializedObject(component);
            so.FindProperty("roundController").objectReferenceValue = controller;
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

    public static class Step3_3RoundControllerBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-3 Round Controller")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_3RoundControllerBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-3 round controller applied.");
        }
    }
}
