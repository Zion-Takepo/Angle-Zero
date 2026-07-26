using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Round;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix (Round State同期バグ + 味方Bot速度):
    ///
    /// 1. Re-wires the committed scene's RoundTimerUI to RoundTimerUI.cs's new roundController
    ///    field (renamed from matchManager, and retyped from AngleZero.Match.MatchManager to
    ///    Phase3RoundController -- see that file's own doc for why). A renamed+retyped
    ///    SerializedField can't carry over from the old serialized value, so the scene's own
    ///    RoundTimerUI instance needs this explicit re-wiring independent of the C# change.
    ///
    /// 2. Slows AttackerBot01/AttackerBot02's own ordinary follow/rejoin speed -- confirmed too
    ///    fast relative to the Player in real play. Only these two Actors' BotAI instances are
    ///    touched: defender_bot_01/02/03 keep the shared BotAI prefab's own default moveSpeed/
    ///    rejoinSpeedMultiplier untouched, matching the explicit "敵Bot速度は今回は変更しない"
    ///    instruction. moveSpeed 4 -> 3.2 (20% below PlayerController's own moveSpeed of 4, so an
    ///    ordinary-range follower is never faster than the Player it's following) and
    ///    rejoinSpeedMultiplier 1.3 -> 1.15 (still lets a far-behind follower close the gap --
    ///    effective rejoin speed 3.2*1.15=3.68, still under the Player's own 4 -- without the
    ///    previous, much larger catch-up burst). Corner-turning/Waypoint-routing/stuck-recovery
    ///    logic (MoveTowardDestination, NavigationGraph, TrackStuck) is untouched by this --
    ///    it only ever reads whatever speed value its caller passes in.
    /// </summary>
    public static class RoundStateSyncAndAllySpeedBuilder
    {
        private const float AllyMoveSpeed = 3.2f;
        private const float AllyRejoinSpeedMultiplier = 1.15f;

        public static void RewireRoundTimer(Scene scene)
        {
            GameObject roundTimerGo = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoundTimerUI>(true))
                .Select(ui => ui.gameObject)
                .SingleOrDefault();
            if (roundTimerGo == null)
                throw new InvalidOperationException("Expected exactly one RoundTimerUI in the scene.");

            GameObject roundControllerGo = RequireRoot(scene, "Phase3RoundController");

            var so = new SerializedObject(roundTimerGo.GetComponent<RoundTimerUI>());
            so.FindProperty("roundController").objectReferenceValue =
                roundControllerGo.GetComponent<Phase3RoundController>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SlowAllyBots(Scene scene)
        {
            foreach (string name in new[] { "AttackerBot01", "AttackerBot02" })
            {
                GameObject bot = RequireRoot(scene, name);
                var so = new SerializedObject(bot.GetComponent<BotAI>());
                so.FindProperty("moveSpeed").floatValue = AllyMoveSpeed;
                so.FindProperty("rejoinSpeedMultiplier").floatValue = AllyRejoinSpeedMultiplier;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject match = scene.GetRootGameObjects().SingleOrDefault(root => root.name == name);
            if (match == null)
                throw new InvalidOperationException($"Expected exactly one root {name}.");
            return match;
        }
    }

    public static class RoundStateSyncAndAllySpeedBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix Round State Sync And Ally Speed")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            RoundStateSyncAndAllySpeedBuilder.RewireRoundTimer(scene);
            RoundStateSyncAndAllySpeedBuilder.SlowAllyBots(scene);

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Round state sync + ally Bot speed fix applied.");
        }
    }
}
