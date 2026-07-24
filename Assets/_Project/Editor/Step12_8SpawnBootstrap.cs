using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Map;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-8 moves the existing Player/Bot to their formal LaunchMap spawn placements.
    /// The GameObjects themselves are retained so all serialized combat/HUD/match references
    /// remain stable. No Step 12-9 camera/HUD work is performed here.
    /// </summary>
    public static class Step12_8SpawnBuilder
    {
        private const float Tolerance = 0.001f;

        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException(
                    "Step 12-8 requires a valid loaded scene.", nameof(scene));

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            SpawnDefinition playerSpawn =
                layout.Spawns.Single(item => item.Role == SpawnRole.Player);
            SpawnDefinition botSpawn =
                layout.Spawns.Single(item => item.Role == SpawnRole.Bot);

            GameObject player = RequireRoot(scene, "Player");
            GameObject bot = RequireRoot(scene, "Bot");

            PlayerController playerController = player.GetComponent<PlayerController>();
            if (playerController == null)
                throw new InvalidOperationException("Player must keep its PlayerController.");
            BotAI botAI = bot.GetComponent<BotAI>();
            if (botAI == null)
                throw new InvalidOperationException("Bot must keep its BotAI.");

            ConfigureTransform(player.transform, playerSpawn, layout, "Player");
            ConfigureTransform(bot.transform, botSpawn, layout, "Bot");
            ConfigureBotFacing(botAI, botSpawn);
        }

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException(
                    $"Expected exactly one root {name}, found {matches.Length}.");
            return matches[0];
        }

        private static void ConfigureTransform(
            Transform transform,
            SpawnDefinition spawn,
            MapLayoutDefinition layout,
            string label)
        {
            transform.position = spawn.Position;
            transform.rotation = Quaternion.Euler(0f, 0f, spawn.RotationDegrees);
            if (Mathf.Abs(transform.position.z - layout.WorldZ) > Tolerance)
                throw new InvalidOperationException($"{label} has the wrong world Z.");
        }

        private static void ConfigureBotFacing(BotAI botAI, SpawnDefinition spawn)
        {
            // BotAI's own facing (independent of transform.rotation while Searching, see its
            // class doc) is what the vision cone actually uses at round start, so it must match
            // the formal spawn's facingDegrees for the "no initial direct sightline" placement
            // intent to hold.
            float radians = spawn.RotationDegrees * Mathf.Deg2Rad;
            Vector2 facing = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

            SerializedObject serializedBot = new SerializedObject(botAI);
            serializedBot.FindProperty("facingDirection").vector2Value = facing;
            serializedBot.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public static class Step12_8SpawnBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-8 Spawns")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_8SpawnBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-8 formal Player/Bot spawn placements applied.");
        }
    }
}
