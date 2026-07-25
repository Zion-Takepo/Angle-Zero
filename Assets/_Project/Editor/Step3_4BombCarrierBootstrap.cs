using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Round;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-4: wires the formal Bomb Carrier/Site/Controller onto the existing scene --
    /// Player becomes the sole BombCarrier ("attacker_player"), BombSite_A/B get their type-safe
    /// BombSiteId, and a single new "Phase3BombController" root owns real carrying/planting state.
    /// Does not create, move, or rename any Actor, and does not touch TeamRoster/RoundController/
    /// the Step 12 map generated objects.
    /// </summary>
    public static class Step3_4BombCarrierBuilder
    {
        private const string BombPrefabPath = "Assets/_Project/Prefabs/Bomb.prefab";

        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-4 requires a valid loaded scene.", nameof(scene));

            GameObject player = RequireRoot(scene, "Player");
            GameObject siteAGo = RequireRoot(scene, "BombSite_A");
            GameObject siteBGo = RequireRoot(scene, "BombSite_B");
            GameObject inputManager = RequireRoot(scene, "InputManager");
            GameObject roundControllerGo = RequireRoot(scene, "Phase3RoundController");

            var roundController = roundControllerGo.GetComponent<Phase3RoundController>();
            var reader = inputManager.GetComponent<InputReader>();
            var siteA = siteAGo.GetComponent<BombSite>();
            var siteB = siteBGo.GetComponent<BombSite>();
            if (siteA == null || siteB == null)
                throw new InvalidOperationException("BombSite_A/B must already have a BombSite component (run Step 9/12-7 first).");

            ConfigureSiteId(siteA, BombSiteId.A);
            ConfigureSiteId(siteB, BombSiteId.B);

            BombCarrier carrier = ConfigureCarrier(player);

            GameObject controllerObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "Phase3BombController");
            if (controllerObject == null)
            {
                controllerObject = new GameObject("Phase3BombController");
                SceneManager.MoveGameObjectToScene(controllerObject, scene);
            }

            var controller = controllerObject.GetComponent<Phase3BombController>();
            if (controller == null)
                controller = controllerObject.AddComponent<Phase3BombController>();

            Bomb bombPrefab = AssetDatabase.LoadAssetAtPath<Bomb>(BombPrefabPath);
            if (bombPrefab == null)
                throw new InvalidOperationException("Bomb.prefab missing; run the Step 9 bootstrap first.");

            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("carrier").objectReferenceValue = carrier;
            controllerSo.FindProperty("siteA").objectReferenceValue = siteA;
            controllerSo.FindProperty("siteB").objectReferenceValue = siteB;
            controllerSo.FindProperty("bombPrefab").objectReferenceValue = bombPrefab;
            controllerSo.FindProperty("roundController").objectReferenceValue = roundController;
            controllerSo.FindProperty("input").objectReferenceValue = reader;
            controllerSo.FindProperty("droneOperator").objectReferenceValue = player.GetComponent<DroneOperator>();
            controllerSo.FindProperty("peekController").objectReferenceValue = player.GetComponent<PeekController>();
            controllerSo.FindProperty("obstructionMask").intValue = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            var planter = player.GetComponent<BombPlanter>();
            if (planter != null)
            {
                var planterSo = new SerializedObject(planter);
                planterSo.FindProperty("bombController").objectReferenceValue = controller;
                planterSo.ApplyModifiedPropertiesWithoutUndo();
            }

            AddPlantButtonIfMissing(scene);
        }

        private static void ConfigureSiteId(BombSite site, BombSiteId id)
        {
            var so = new SerializedObject(site);
            so.FindProperty("formalSiteId").enumValueIndex = (int)id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BombCarrier ConfigureCarrier(GameObject player)
        {
            var carrier = player.GetComponent<BombCarrier>();
            if (carrier == null)
                carrier = player.AddComponent<BombCarrier>();

            var so = new SerializedObject(carrier);
            so.FindProperty("carrierActorId").stringValue = "attacker_player";
            so.FindProperty("hasBombAtRoundStart").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return carrier;
        }

        private static void AddPlantButtonIfMissing(Scene scene)
        {
            GameObject canvas = scene.GetRootGameObjects().SingleOrDefault(root => root.name == "Canvas");
            if (canvas == null)
                return; // no HUD in this rig (e.g. a minimal test scene); nothing to wire.

            Transform existing = canvas.transform.Find("PlantButton");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var buttonGo = new GameObject("PlantButton", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(canvas.transform, false);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(130f, 130f);
            // Independent judgment (spec explicitly allows a minimal input if none exists yet):
            // stacked directly above the existing Fire button (-145, 460), same column, one row
            // up -- keeps it inside the right-hand cluster above AimStick rather than introducing
            // a new screen region, and never touches Fix9's horizontal-center-anchor ban.
            rect.anchoredPosition = new Vector2(-145f, 610f);

            var image = buttonGo.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(1f, 0.75f, 0.2f, 0.85f);

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            var buttonSo = new SerializedObject(onScreenButton);
            buttonSo.FindProperty("m_ControlPath").stringValue = "<Gamepad>/buttonSouth";
            buttonSo.ApplyModifiedProperties();

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(buttonGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<Text>();
            text.text = "PLANT";
            text.alignment = TextAnchor.MiddleCenter;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.color = Color.black;
            text.raycastTarget = false;
        }

        private static GameObject RequireRoot(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"Expected exactly one root {name}, found {matches.Length}.");
            return matches[0];
        }
    }

    public static class Step3_4BombCarrierBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-4 Bomb Carrier")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_4BombCarrierBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-4 bomb carrier applied.");
        }
    }
}
