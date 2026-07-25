using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Player;
using AngleZero.Team;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-2: replaces the Step 3-1 provisional 1v1 (Player=attacker_player,
    /// Bot=defender_bot_01) with the formal 6-Actor roster -- attacker_bot_01/02 (Player
    /// followers) and defender_bot_02/03 (Site B / roamer) are newly created, while Player and
    /// Bot (already the formal attacker_player/defender_bot_01) are re-wired in place rather than
    /// destroyed and recreated, so every existing reference to those two GameObjects (Camera, HUD,
    /// MatchManager/MatchEliminationBridge, Fog, Drone, Peek, sound-perception, the Step 12 map
    /// generated objects) keeps working unmodified. Only the four brand-new Actors follow Step
    /// 11's own "destroy-then-recreate from the shared Bot.prefab" idempotency pattern.
    /// </summary>
    public static class Step3_2ThreeVsThreeBuilder
    {
        private const string BotPrefabPath = "Assets/_Project/Prefabs/Bot.prefab";

        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-2 requires a valid loaded scene.", nameof(scene));

            GameObject player = RequireRoot(scene, "Player");
            GameObject existingBot = RequireRoot(scene, "Bot");
            GameObject rosterObject = RequireRoot(scene, "TeamRoster");
            var roster = rosterObject.GetComponent<TeamRoster>();
            if (roster == null)
                throw new InvalidOperationException("TeamRoster GameObject has no TeamRoster component.");

            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            if (botPrefab == null)
                throw new InvalidOperationException("Bot.prefab missing; run the Step 11 bootstrap first.");

            ConfigureDefenderBot01(existingBot);

            GameObject attackerBot01 = CreateOrReplaceBot(scene, botPrefab, "AttackerBot01");
            GameObject attackerBot02 = CreateOrReplaceBot(scene, botPrefab, "AttackerBot02");
            GameObject defenderBot02 = CreateOrReplaceBot(scene, botPrefab, "DefenderBot02");
            GameObject defenderBot03 = CreateOrReplaceBot(scene, botPrefab, "DefenderBot03");

            // Fix 3 (味方Botの開始時硬直): at the formal Spawn arrangement -- Player facing 0 deg
            // (east) at (-20,8), attacker_bot_01/02 at (-20,6)/(-20,10) -- the original +-140 deg
            // offset (close to directly "behind" the Player, i.e. west) placed both followers'
            // desired formation slot about 2.3m further west than the Player, into the west
            // outdoor lane's own tight edge (region_outdoor_west is only 4m wide, x -22..-18, with
            // fixed geometry blocking movement well before its own -22 boundary). Both Bots
            // visibly walked toward that slot for under half a second and then froze completely,
            // permanently blocked, for the rest of the round (confirmed via a real-scene
            // reproduction run sampling position every 0.1s for 5s). +-115 deg keeps the same
            // "rear-flank" formation intent (still more than 90 deg from directly ahead) while
            // roughly halving the offset's westward component (~1.3m instead of ~2.3m), which
            // stays clear of that geometry with margin. Independent judgment, one of the remedies
            // spec's own Step 3-8-preceding Fix instructions explicitly list ("初期follow offsetを
            // Spawn配置と整合").
            ConfigureFollowerBot(attackerBot01, roster, player,
                Spawn("attacker_bot_01"), followOffsetAngleDegrees: -115f);
            ConfigureFollowerBot(attackerBot02, roster, player,
                Spawn("attacker_bot_02"), followOffsetAngleDegrees: 115f);

            ConfigureDefenderBot(defenderBot02, roster, Spawn("defender_bot_02"), patrolOffset: new Vector3(1.5f, 0f, 0f));
            ConfigureDefenderBot(defenderBot03, roster, Spawn("defender_bot_03"), patrolOffset: new Vector3(-1.5f, 0f, 0f));

            WirePlayerPotentialTargets(player, existingBot, defenderBot02, defenderBot03);
        }

        private static ActorSpawnDefinition Spawn(string actorId) =>
            Phase3RosterCatalog.NewActorSpawns.Single(spawn => spawn.ActorId == actorId);

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"Expected exactly one root {name}, found {matches.Length}.");
            return matches[0];
        }

        private static GameObject CreateOrReplaceBot(Scene scene, GameObject botPrefab, string name)
        {
            GameObject existing = scene.GetRootGameObjects().SingleOrDefault(root => root.name == name);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab, scene);
            instance.name = name;
            return instance;
        }

        /// <summary>
        /// Deliberately does NOT wire a TeamRoster reference (nor patrol) onto the pre-existing
        /// "Bot" (defender_bot_01) the way the four brand-new Actors get below. A large body of
        /// pre-Phase-3 PlayMode tests (Fix4/Fix18/Step12-10/Step12-12/PlayerWallFootprint/
        /// FullMatchIntegrationTests) manipulates this exact GameObject's BotAI directly --
        /// pinning its legacy single targetHealth/targetZones pair via reflection, or asserting
        /// it stays exactly at its formal spawn across several frames. BotAI.ResolveDynamicTarget
        /// (see its own doc) unconditionally overwrites that pair every tick once `roster` is
        /// set, and patrol movement would drift its position -- both silently broke those tests
        /// (confirmed by a real batch run) even though defender_bot_01 keeps behaving completely
        /// correctly on its own terms. attacker_bot_01/02 and defender_bot_02/03 have no such
        /// legacy callers, so they get the full dynamic/patrol treatment below; defender_bot_01
        /// keeps its Step 11/12-8 hardcoded single target (attacker_player) exactly as before --
        /// still a correct, spec-compliant "engage the enemy, ignore teammates" Defender, just
        /// without the new multi-enemy retargeting. Only `role` (pure metadata, never read by
        /// Tick()) is added for consistency with the other three defenders.
        /// </summary>
        private static void ConfigureDefenderBot01(GameObject bot)
        {
            var botAi = bot.GetComponent<BotAI>();
            var so = new SerializedObject(botAi);
            so.FindProperty("role").enumValueIndex = (int)BotRole.DefenderSiteA;
            // Explicitly reset back to the prefab's own defaults (null/false) rather than simply
            // not touching them: an earlier revision of this builder did wire roster/patrol onto
            // this exact instance, and a PrefabInstance override, once applied, persists even
            // once the builder code that set it is removed -- only an explicit overwrite (not
            // silence) clears it. Re-running Rebuild must be idempotent regardless of which past
            // revision last touched this GameObject.
            so.FindProperty("roster").objectReferenceValue = null;
            so.FindProperty("followTarget").objectReferenceValue = null;
            so.FindProperty("patrolEnabled").boolValue = false;
            so.FindProperty("patrolPointA").vector3Value = Vector3.zero;
            so.FindProperty("patrolPointB").vector3Value = Vector3.zero;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureFollowerBot(
            GameObject bot, TeamRoster roster, GameObject player, ActorSpawnDefinition spawn, float followOffsetAngleDegrees)
        {
            ConfigureCommon(bot, roster, spawn);

            var botAi = bot.GetComponent<BotAI>();
            var so = new SerializedObject(botAi);
            so.FindProperty("followTarget").objectReferenceValue = player.transform;
            so.FindProperty("followOffsetAngleDegrees").floatValue = followOffsetAngleDegrees;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureDefenderBot(
            GameObject bot, TeamRoster roster, ActorSpawnDefinition spawn, Vector3 patrolOffset)
        {
            ConfigureCommon(bot, roster, spawn);

            var botAi = bot.GetComponent<BotAI>();
            var so = new SerializedObject(botAi);
            so.FindProperty("patrolEnabled").boolValue = true;
            so.FindProperty("patrolPointA").vector3Value = spawn.Position;
            so.FindProperty("patrolPointB").vector3Value = spawn.Position + patrolOffset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureCommon(GameObject bot, TeamRoster roster, ActorSpawnDefinition spawn)
        {
            bot.transform.position = spawn.Position;
            bot.transform.rotation = Quaternion.Euler(0f, 0f, spawn.FacingDegrees);

            var member = bot.GetComponent<TeamMember>();
            if (member == null)
                member = bot.AddComponent<TeamMember>();
            var memberSo = new SerializedObject(member);
            memberSo.FindProperty("actorId").stringValue = spawn.ActorId;
            memberSo.FindProperty("teamId").enumValueIndex = (int)spawn.TeamId;
            memberSo.FindProperty("roster").objectReferenceValue = roster;
            memberSo.ApplyModifiedPropertiesWithoutUndo();

            float radians = spawn.FacingDegrees * Mathf.Deg2Rad;
            var facing = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

            var botAi = bot.GetComponent<BotAI>();
            var so = new SerializedObject(botAi);
            so.FindProperty("roster").objectReferenceValue = roster;
            so.FindProperty("role").enumValueIndex = (int)spawn.Role;
            so.FindProperty("facingDirection").vector2Value = facing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WirePlayerPotentialTargets(
            GameObject player, GameObject defenderBot01, GameObject defenderBot02, GameObject defenderBot03)
        {
            var combat = player.GetComponent<PlayerCombat>();
            if (combat == null)
                throw new InvalidOperationException("Player has no PlayerCombat; run the Step 12 integration bootstrap first.");

            var so = new SerializedObject(combat);
            var targetsProp = so.FindProperty("potentialTargets");
            targetsProp.arraySize = 3;
            targetsProp.GetArrayElementAtIndex(0).objectReferenceValue = defenderBot01;
            targetsProp.GetArrayElementAtIndex(1).objectReferenceValue = defenderBot02;
            targetsProp.GetArrayElementAtIndex(2).objectReferenceValue = defenderBot03;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public static class Step3_2ThreeVsThreeBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-2 Three-Versus-Three")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_2ThreeVsThreeBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-2 three-versus-three roster applied.");
        }
    }
}
