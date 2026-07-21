using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Recon;

namespace AngleZero.EditorTools
{
    /// <summary>Step 11: creates the Bot prefab (health/hitzones/weapon/AI/Detectable) and places
    /// an instance in the Phase1 scene, targeting the Player.</summary>
    public static class Step11BotBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string BotPrefabPath = PrefabDir + "/Bot.prefab";
        private const string ArWeaponPath = "Assets/_Project/Data/Weapons/AR.asset";

        [MenuItem("Angle Zero/Build Step11 Bot")]
        public static void BuildStep11Bot()
        {
            GameObject botPrefab = CreateBotPrefab();

            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("Player not found in scene; run Step2 bootstrap first.");
                return;
            }

            var existing = GameObject.Find("Bot");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var botInstance = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab);
            botInstance.name = "Bot";
            botInstance.transform.position = new Vector3(8f, 0f, 0f);

            WireBotTargets(botInstance, player);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 11 bot built.");
        }

        private static GameObject CreateBotPrefab()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject("Bot");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(1f, 0.35f, 0.3f);
            root.transform.localScale = Vector3.one * 1.6f;

            var head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            var headSr = head.AddComponent<SpriteRenderer>();
            headSr.sprite = knob;
            headSr.color = Color.white;
            headSr.sortingOrder = 1;
            head.transform.localPosition = new Vector3(0.35f, 0f, 0f);
            head.transform.localScale = Vector3.one * 0.3f;

            root.AddComponent<HealthComponent>();
            root.AddComponent<CharacterHitZones>();
            root.AddComponent<Detectable>();

            var weapon = root.AddComponent<WeaponController>();
            var weaponDef = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ArWeaponPath);
            var weaponSo = new SerializedObject(weapon);
            weaponSo.FindProperty("weapon").objectReferenceValue = weaponDef;
            weaponSo.ApplyModifiedProperties();

            var bot = root.AddComponent<BotAI>();
            var botSo = new SerializedObject(bot);
            botSo.FindProperty("weapon").objectReferenceValue = weapon;
            botSo.FindProperty("obstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            botSo.ApplyModifiedProperties();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BotPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void WireBotTargets(GameObject botInstance, GameObject player)
        {
            var bot = botInstance.GetComponent<BotAI>();
            var so = new SerializedObject(bot);
            so.FindProperty("targetHealth").objectReferenceValue = player.GetComponent<HealthComponent>();
            so.FindProperty("targetZones").objectReferenceValue = player.GetComponent<CharacterHitZones>();
            so.ApplyModifiedProperties();
        }
    }
}
