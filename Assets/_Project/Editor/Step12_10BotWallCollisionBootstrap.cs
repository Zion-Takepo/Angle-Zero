using System;
using UnityEditor;
using UnityEngine;
using AngleZero.AI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-10 gives BotAI the same wall-collision footprint as PlayerController: same
    /// collisionRadius (0.15m, matching the shared 1.6 prefab scale from Step 12-2) and the same
    /// blockingMask (Wall + WallBlocking, so fixed walls and a destructible wall's separate
    /// movement-blocking collider both stop the Bot the same way they stop the Player).
    /// </summary>
    public static class Step12_10BotWallCollisionBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Bot.prefab";

        public static void Rebuild()
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                BotAI botAI = prefabRoot.GetComponent<BotAI>();
                if (botAI == null)
                    throw new InvalidOperationException("Bot.prefab must keep its BotAI.");

                SerializedObject serializedBot = new SerializedObject(botAI);
                serializedBot.FindProperty("collisionRadius").floatValue = 0.15f;
                serializedBot.FindProperty("blockingMask").intValue =
                    (1 << LayerMask.NameToLayer("Wall")) |
                    (1 << LayerMask.NameToLayer("WallBlocking"));
                serializedBot.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
    }

    public static class Step12_10BotWallCollisionBootstrap
    {
        [MenuItem("Angle Zero/Build Step 12-10 Bot Wall Collision")]
        public static void Apply()
        {
            Step12_10BotWallCollisionBuilder.Rebuild();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-10 Bot wall collision footprint applied.");
        }
    }
}
