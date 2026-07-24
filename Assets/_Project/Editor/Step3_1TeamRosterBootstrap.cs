using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Team;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-1: creates a single scene-root TeamRoster and wires the existing Player and
    /// Bot to it via TeamMember (Player=Attackers/"attacker_player", Bot=Defenders/
    /// "defender_bot_01"). Deliberately does not add, move, or rename any Actor -- the current
    /// 1v1 placement stays exactly as Fix 4 left it; Step 3-2 replaces it with the formal 3v3
    /// roster.
    /// </summary>
    public static class Step3_1TeamRosterBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-1 Team Roster")]
        public static void Apply()
        {
            EditorSceneManager.OpenScene(ScenePath);

            GameObject player = GameObject.Find("Player");
            GameObject bot = GameObject.Find("Bot");
            if (player == null || bot == null)
            {
                Debug.LogError("Player or Bot missing; run the Step2/Step11 bootstraps first.");
                return;
            }

            GameObject rosterObject = GameObject.Find("TeamRoster");
            if (rosterObject == null)
            {
                rosterObject = new GameObject("TeamRoster");
                rosterObject.AddComponent<TeamRoster>();
            }
            var roster = rosterObject.GetComponent<TeamRoster>();

            WireMember(player, roster, TeamId.Attackers, "attacker_player");
            WireMember(bot, roster, TeamId.Defenders, "defender_bot_01");

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-1 team roster applied.");
        }

        private static void WireMember(GameObject actor, TeamRoster roster, TeamId teamId, string actorId)
        {
            var member = actor.GetComponent<TeamMember>();
            if (member == null)
                member = actor.AddComponent<TeamMember>();

            var so = new SerializedObject(member);
            so.FindProperty("actorId").stringValue = actorId;
            so.FindProperty("teamId").enumValueIndex = (int)teamId;
            so.FindProperty("roster").objectReferenceValue = roster;
            so.ApplyModifiedProperties();
        }
    }
}
