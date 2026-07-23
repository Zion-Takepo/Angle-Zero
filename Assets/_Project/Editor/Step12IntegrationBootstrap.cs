using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Match;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12: closes the integration gaps that isolated per-step testing never exercised --
    /// the Player never had a way to actually fire a weapon in the live scene, and death never
    /// notified the round loop. Wires WeaponController + PlayerCombat onto the Player (targeting
    /// the Bot), an on-screen Fire button, and a MatchEliminationBridge connecting both
    /// combatants' deaths to MatchManager's round-elimination outcome.
    /// </summary>
    public static class Step12IntegrationBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string ArWeaponPath = "Assets/_Project/Data/Weapons/AR.asset";

        [MenuItem("Angle Zero/Build Step12 Integration")]
        public static void BuildStep12Integration()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            var inputManager = GameObject.Find("InputManager");
            var matchManagerGo = GameObject.Find("MatchManager");
            var canvas = GameObject.Find("Canvas");

            if (player == null || bot == null || inputManager == null || matchManagerGo == null || canvas == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1, 2, 10, 11 bootstraps first.");
                return;
            }

            var reader = inputManager.GetComponent<InputReader>();
            var matchManager = matchManagerGo.GetComponent<MatchManager>();

            // The existing Step 4 wall (x=2, spanning y in [-1.5,1.5]) sits directly on the
            // straight line from the Player's default spot to the Bot's old (8,0) position,
            // which would occlude every shot -- moving the Bot to (0,8) gives a clear firing
            // lane along a different axis instead of touching that wall's placement.
            bot.transform.position = new Vector3(0f, 8f, 0f);

            WirePlayerCombat(player, bot, reader);
            AddFireButtonToCanvas(canvas);
            AddEliminationBridge(matchManagerGo, matchManager, player, bot);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12 integration built.");
        }

        private static void WirePlayerCombat(GameObject player, GameObject bot, InputReader reader)
        {
            var weapon = player.GetComponent<WeaponController>();
            if (weapon == null)
                weapon = player.AddComponent<WeaponController>();

            var weaponDef = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ArWeaponPath);
            var weaponSo = new SerializedObject(weapon);
            weaponSo.FindProperty("weapon").objectReferenceValue = weaponDef;
            weaponSo.FindProperty("input").objectReferenceValue = reader;
            // Fix (ドローン使用時間切れで自動終了しない, investigation): this was never wired at
            // all in any bootstrap script -- WeaponController.CanFire's drone check always saw
            // droneOperator == null, so the player was never actually unarmed while piloting the
            // drone (spec §6.2), in the real scene, despite DroneOperationSideEffectsTests (which
            // wires this field itself in its own synthetic rig) appearing to prove it worked.
            weaponSo.FindProperty("droneOperator").objectReferenceValue = player.GetComponent<DroneOperator>();
            weaponSo.ApplyModifiedProperties();

            var combat = player.GetComponent<PlayerCombat>();
            if (combat == null)
                combat = player.AddComponent<PlayerCombat>();

            var combatSo = new SerializedObject(combat);
            combatSo.FindProperty("input").objectReferenceValue = reader;
            combatSo.FindProperty("weapon").objectReferenceValue = weapon;
            combatSo.FindProperty("obstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            var targetsProp = combatSo.FindProperty("potentialTargets");
            targetsProp.arraySize = 1;
            targetsProp.GetArrayElementAtIndex(0).objectReferenceValue = bot;
            combatSo.ApplyModifiedProperties();
        }

        private static void AddFireButtonToCanvas(GameObject canvas)
        {
            // Destroys and rebuilds the whole button, so its Label child (Fix 8) is lost too --
            // re-run Fix8ButtonLabelsBootstrap.AddButtonLabels afterward to restore it.
            var existing = canvas.transform.Find("FireButton");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var buttonGo = new GameObject("FireButton", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(canvas.transform, false);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(130f, 130f);
            // Fix 9 (playtest finding): buttons floating up around y:480+ or anchored to the
            // screen's horizontal center (Peek/Drone, see Step7/Fix3) read as "middle of the
            // screen" and got in the way of play. AimStick (step 1) occupies roughly
            // x:[-380,-60], y:[60,380] from this same bottom-right anchor; Fire now sits in a
            // row directly above it (15px gap) alongside DroneButton (Fix 3), each 130-wide with
            // a 20px gap between them, symmetric within the stick's own 320-wide footprint.
            rect.anchoredPosition = new Vector2(-145f, 460f);

            var image = buttonGo.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(1f, 0.25f, 0.2f, 0.85f);

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            var so = new SerializedObject(onScreenButton);
            so.FindProperty("m_ControlPath").stringValue = "<Gamepad>/rightTrigger";
            so.ApplyModifiedProperties();
        }

        private static void AddEliminationBridge(GameObject matchManagerGo, MatchManager matchManager, GameObject player, GameObject bot)
        {
            var bridge = matchManagerGo.GetComponent<MatchEliminationBridge>();
            if (bridge == null)
                bridge = matchManagerGo.AddComponent<MatchEliminationBridge>();

            var so = new SerializedObject(bridge);
            so.FindProperty("matchManager").objectReferenceValue = matchManager;
            so.FindProperty("attackerHealth").objectReferenceValue = player.GetComponent<HealthComponent>();
            so.FindProperty("defenderHealth").objectReferenceValue = bot.GetComponent<HealthComponent>();
            so.ApplyModifiedProperties();
        }
    }
}
