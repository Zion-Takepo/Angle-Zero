using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    public class Step12_11DroneWallCollisionEditModeTests
    {
        private const string DronePrefabPath = "Assets/_Project/Prefabs/Drone.prefab";

        [Test]
        public void TestA_DronePrefabBlocksAgainstWallAndWallBlockingLayers()
        {
            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.That(dronePrefab, Is.Not.Null);

            Drone drone = dronePrefab.GetComponent<Drone>();
            Assert.That(drone, Is.Not.Null);

            SerializedProperty mask = new SerializedObject(drone).FindProperty("blockingMask");
            SerializedProperty radius = new SerializedObject(drone).FindProperty("collisionRadius");
            Assert.That(mask, Is.Not.Null, "Drone must serialize its own blockingMask.");
            Assert.That(radius, Is.Not.Null, "Drone must serialize its own collisionRadius.");
            Assert.That(mask.intValue, Is.EqualTo(
                (1 << LayerMask.NameToLayer("Wall")) | (1 << LayerMask.NameToLayer("WallBlocking"))));
            Assert.That(radius.floatValue, Is.GreaterThan(0f));
        }

        [Test]
        public void TestB_BuilderCanRunTwiceWithoutChangingTheOutcome()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_11DroneWallCollisionBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-11 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            Assert.That(rebuild, Is.Not.Null);

            rebuild.Invoke(null, null);
            rebuild.Invoke(null, null);

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.That(dronePrefab.GetComponents<Drone>(), Has.Length.EqualTo(1));
            SerializedProperty mask =
                new SerializedObject(dronePrefab.GetComponent<Drone>()).FindProperty("blockingMask");
            Assert.That(mask.intValue, Is.EqualTo(
                (1 << LayerMask.NameToLayer("Wall")) | (1 << LayerMask.NameToLayer("WallBlocking"))));
        }
    }
}
