using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Match;
using AngleZero.Objective;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>Step 10: adds a MatchManager to the Phase1 scene, wired to the Player's
    /// BombPlanter (round outcomes) and DroneOperator/BombPlanter (per-round resource resets).</summary>
    public static class Step10RoundLoopBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step10 Round Loop")]
        public static void BuildStep10RoundLoop()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("Player not found in scene.");
                return;
            }

            var existing = GameObject.Find("MatchManager");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var matchManagerGo = new GameObject("MatchManager");
            var matchManager = matchManagerGo.AddComponent<MatchManager>();

            var planter = player.GetComponent<BombPlanter>();
            var defuser = player.GetComponent<BombDefuser>();
            var droneOperator = player.GetComponent<DroneOperator>();

            var so = new SerializedObject(matchManager);
            var dronesProp = so.FindProperty("droneOperatorsToResetEachRound");
            dronesProp.arraySize = 1;
            dronesProp.GetArrayElementAtIndex(0).objectReferenceValue = droneOperator;
            var plantersProp = so.FindProperty("bombPlantersToResetEachRound");
            plantersProp.arraySize = 1;
            plantersProp.GetArrayElementAtIndex(0).objectReferenceValue = planter;
            var defusersProp = so.FindProperty("defusersToNotifyOnPlant");
            defusersProp.arraySize = 1;
            defusersProp.GetArrayElementAtIndex(0).objectReferenceValue = defuser;
            so.ApplyModifiedProperties();

            // Note: MatchManager wires ObservePlanter itself at runtime (Start()), from the
            // bombPlantersToResetEachRound/defusersToNotifyOnPlant references set above -- event
            // subscriptions aren't serialized data, so calling ObservePlanter() here in the editor
            // bootstrap would have no effect once the scene is saved and later played.

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 10 round loop built.");
        }
    }
}
