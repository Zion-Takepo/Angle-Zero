using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix (legacy round system removal): deletes the committed scene's root "MatchManager"
    /// GameObject -- and with it, MatchEliminationBridge, which has always lived as a second
    /// component on that same object rather than its own root (see Step12IntegrationBootstrap).
    ///
    /// MatchManager was the Phase 1/2 Prep(10s)/Main(150s) round-progression system. Since Phase 3
    /// Step 3-3 (Phase3RoundController), Step 3-6 (Phase3RoundOutcomeController) and Step 3-7
    /// (TeamRoster-driven survivor count / spectating) shipped, MatchManager's own timer and
    /// elimination notifications have had zero real listeners in the scene -- RoundTimerUI was
    /// re-wired to Phase3RoundController (see RoundStateSyncAndAllySpeedBootstrap), and
    /// SurvivorCountUI already reads TeamRoster directly. MatchManager kept running in the
    /// background regardless (its own Update() never stopped), which is exactly the dead
    /// parallel system this removes. Phase3RoundController / TeamRoster / SurvivorCountUI /
    /// Phase3RoundOutcomeController are the sole remaining round/timer/survivor/outcome sources
    /// after this runs.
    /// </summary>
    public static class LegacyMatchFlowRemovalBuilder
    {
        public static void RemoveLegacyMatchManager(Scene scene)
        {
            GameObject matchManagerGo = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "MatchManager");
            if (matchManagerGo == null)
                return; // Already removed -- idempotent, matching every other bootstrap's Rebuild().

            UnityEngine.Object.DestroyImmediate(matchManagerGo);
        }
    }

    public static class LegacyMatchFlowRemovalBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix Remove Legacy Match Flow")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            LegacyMatchFlowRemovalBuilder.RemoveLegacyMatchManager(scene);

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Legacy MatchManager/MatchEliminationBridge removed from the scene.");
        }
    }
}
