using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.EditorTools
{
    /// <summary>Step 8: creates the Drone prefab and wires DroneOperator onto the Player, so the
    /// recon-drone skill (spec §6) is usable from the Phase1 scene.</summary>
    public static class Step8DroneBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string DronePrefabPath = PrefabDir + "/Drone.prefab";
        private const string PlayerPrefabPath = PrefabDir + "/Player.prefab";

        [MenuItem("Angle Zero/Build Step8 Drone")]
        public static void BuildStep8Drone()
        {
            GameObject dronePrefab = CreateDronePrefab();
            AddDroneOperatorToPlayerPrefab(dronePrefab);

            EditorSceneManager.OpenScene(ScenePath);
            WireScenePlayerDrone();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 8 drone built.");
        }

        private static GameObject CreateDronePrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject("Drone");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(0.3f, 1f, 0.9f);
            root.transform.localScale = Vector3.one * 0.4f;

            var collider = root.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.5f;

            var drone = root.AddComponent<Drone>();
            var so = new SerializedObject(drone);
            so.FindProperty("visionObstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            so.ApplyModifiedProperties();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, DronePrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddDroneOperatorToPlayerPrefab(GameObject dronePrefab)
        {
            var contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

            var droneOperator = contents.GetComponent<DroneOperator>();
            if (droneOperator == null)
                droneOperator = contents.AddComponent<DroneOperator>();

            var opSo = new SerializedObject(droneOperator);
            opSo.FindProperty("dronePrefab").objectReferenceValue = dronePrefab;
            opSo.ApplyModifiedProperties();

            var playerController = contents.GetComponent<PlayerController>();
            var pcSo = new SerializedObject(playerController);
            pcSo.FindProperty("droneOperator").objectReferenceValue = droneOperator;
            pcSo.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void WireScenePlayerDrone()
        {
            var player = GameObject.Find("Player");
            var inputManager = GameObject.Find("InputManager");
            if (player == null || inputManager == null)
            {
                Debug.LogError("Player or InputManager not found in scene.");
                return;
            }

            var reader = inputManager.GetComponent<InputReader>();
            var droneOperator = player.GetComponent<DroneOperator>();
            var so = new SerializedObject(droneOperator);
            so.FindProperty("input").objectReferenceValue = reader;
            so.ApplyModifiedProperties();
        }
    }
}
