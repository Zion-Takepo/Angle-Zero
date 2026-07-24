using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AngleZero.AI;
using AngleZero.Player;

namespace AngleZero.Tests
{
    public class Step12_10BotWallCollisionEditModeTests
    {
        private const string BotPrefabPath = "Assets/_Project/Prefabs/Bot.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        [Test]
        public void TestA_BotPrefabMatchesPlayerPrefabWallFootprint()
        {
            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.That(botPrefab, Is.Not.Null);
            Assert.That(playerPrefab, Is.Not.Null);

            BotAI botAI = botPrefab.GetComponent<BotAI>();
            PlayerController playerController = playerPrefab.GetComponent<PlayerController>();
            Assert.That(botAI, Is.Not.Null);
            Assert.That(playerController, Is.Not.Null);

            SerializedProperty botRadius = new SerializedObject(botAI).FindProperty("collisionRadius");
            SerializedProperty botMask = new SerializedObject(botAI).FindProperty("blockingMask");
            SerializedProperty playerRadius =
                new SerializedObject(playerController).FindProperty("collisionRadius");
            SerializedProperty playerMask =
                new SerializedObject(playerController).FindProperty("blockingMask");

            Assert.That(botRadius, Is.Not.Null, "BotAI must serialize its own collisionRadius.");
            Assert.That(botMask, Is.Not.Null, "BotAI must serialize its own blockingMask.");
            Assert.That(botRadius.floatValue, Is.EqualTo(playerRadius.floatValue).Within(0.0001f));
            Assert.That(botMask.intValue, Is.EqualTo(playerMask.intValue));
            Assert.That(botMask.intValue, Is.EqualTo(
                (1 << LayerMask.NameToLayer("Wall")) | (1 << LayerMask.NameToLayer("WallBlocking"))));
        }

        [Test]
        public void TestB_BuilderCanRunTwiceWithoutChangingTheOutcome()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_10BotWallCollisionBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-10 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            Assert.That(rebuild, Is.Not.Null);

            rebuild.Invoke(null, null);
            rebuild.Invoke(null, null);

            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            BotAI botAI = botPrefab.GetComponent<BotAI>();
            Assert.That(botPrefab.GetComponents<BotAI>(), Has.Length.EqualTo(1));
            SerializedProperty botRadius = new SerializedObject(botAI).FindProperty("collisionRadius");
            Assert.That(botRadius.floatValue, Is.EqualTo(0.15f).Within(0.0001f));
        }
    }
}
