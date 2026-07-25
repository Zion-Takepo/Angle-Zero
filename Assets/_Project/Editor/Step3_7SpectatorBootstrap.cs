using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Spectator;
using AngleZero.Team;
using AngleZero.UI;
using AngleZero.Vision;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Phase 3 Step 3-7: wires a single "Phase3SpectatorController" root onto the existing scene,
    /// referencing the real Player/attacker_bot_01/attacker_bot_02/TeamRoster/Phase3RoundController/
    /// Camera/Fog, adds a minimal spectator status text to the HUD, and re-points the existing
    /// SurvivorCount text (Fix 12) at the real TeamRoster instead of its old Phase 1 1v1
    /// HealthComponent-array wiring. Does not create, move, or rename any Actor, and does not
    /// touch the legacy Phase 1/2 MatchManager or Step 12/Step 3-1..3-6's generated objects.
    /// </summary>
    public static class Step3_7SpectatorBuilder
    {
        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Step 3-7 requires a valid loaded scene.", nameof(scene));

            GameObject player = RequireRoot(scene, "Player");
            GameObject attackerBot01Go = RequireRoot(scene, "AttackerBot01");
            GameObject attackerBot02Go = RequireRoot(scene, "AttackerBot02");
            GameObject rosterGo = RequireRoot(scene, "TeamRoster");
            GameObject roundControllerGo = RequireRoot(scene, "Phase3RoundController");
            GameObject cameraGo = RequireRoot(scene, "Main Camera");
            GameObject fogGo = RequireRoot(scene, "FogOfWar");
            GameObject canvas = RequireRoot(scene, "Canvas");

            var playerHealth = player.GetComponent<HealthComponent>();
            var attackerBot01 = attackerBot01Go.GetComponent<TeamMember>();
            var attackerBot02 = attackerBot02Go.GetComponent<TeamMember>();
            var roster = rosterGo.GetComponent<TeamRoster>();
            var roundController = roundControllerGo.GetComponent<Phase3RoundController>();
            var cameraFollow = cameraGo.GetComponent<CameraFollow>();
            var fogRenderer = fogGo.GetComponent<FogOfWarRenderer>();

            GameObject spectatorObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == "Phase3SpectatorController");
            if (spectatorObject == null)
            {
                spectatorObject = new GameObject("Phase3SpectatorController");
                SceneManager.MoveGameObjectToScene(spectatorObject, scene);
            }

            var spectator = spectatorObject.GetComponent<Phase3SpectatorController>();
            if (spectator == null)
                spectator = spectatorObject.AddComponent<Phase3SpectatorController>();

            var spectatorSo = new SerializedObject(spectator);
            spectatorSo.FindProperty("roundController").objectReferenceValue = roundController;
            spectatorSo.FindProperty("roster").objectReferenceValue = roster;
            spectatorSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
            spectatorSo.FindProperty("attackerBot01").objectReferenceValue = attackerBot01;
            spectatorSo.FindProperty("attackerBot02").objectReferenceValue = attackerBot02;
            spectatorSo.FindProperty("cameraFollow").objectReferenceValue = cameraFollow;
            spectatorSo.FindProperty("fogOfWarRenderer").objectReferenceValue = fogRenderer;
            spectatorSo.ApplyModifiedPropertiesWithoutUndo();

            RewireSurvivorCount(canvas, roster);
            AddSpectatorStatusText(canvas, spectator);
        }

        /// <summary>Fix 12's own "SurvivorCount" text, previously wired to exactly one Attacker
        /// HealthComponent and one Defender HealthComponent (a Phase 1 1v1 placeholder). Re-points
        /// its existing SurvivorCountUI component at the real TeamRoster; does not move, resize,
        /// or restyle the Text element itself.</summary>
        private static void RewireSurvivorCount(GameObject canvas, TeamRoster roster)
        {
            Transform existing = canvas.transform.Find("SurvivorCount");
            if (existing == null)
                throw new InvalidOperationException("SurvivorCount HUD element missing; run the Fix12 HUD bootstrap first.");

            var survivorUi = existing.GetComponent<SurvivorCountUI>();
            if (survivorUi == null)
                throw new InvalidOperationException("SurvivorCount has no SurvivorCountUI component.");

            var so = new SerializedObject(survivorUi);
            so.FindProperty("roster").objectReferenceValue = roster;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Independent judgment (spec explicitly allows a minimal addition where no
        /// existing affordance exists): a single centered, non-interactive text block, hidden
        /// until Player death, stacked away from the button clusters Fix9 already reserved (no
        /// horizontal-center anchor for interactive controls -- this is static display text, not a
        /// control, so that rule doesn't apply the same way, but it's still kept off the joystick
        /// zones on the left/right).</summary>
        private static void AddSpectatorStatusText(GameObject canvas, Phase3SpectatorController spectator)
        {
            Transform existing = canvas.transform.Find("SpectatorStatus");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject("SpectatorStatus", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.7f);
            rect.anchorMax = new Vector2(0.5f, 0.7f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(500f, 120f);
            rect.anchoredPosition = Vector2.zero;

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.fontSize = 26;
            text.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            go.SetActive(false); // SpectatorHudUI.Tick() re-activates it once the Player is dead

            // SpectatorHudUI itself lives on the always-active Canvas, not on "go" -- a component
            // on a deactivated GameObject never receives Update() calls, so it could never flip
            // "go" back on again once turned off.
            var hud = canvas.GetComponent<SpectatorHudUI>();
            if (hud == null)
                hud = canvas.AddComponent<SpectatorHudUI>();
            var so = new SerializedObject(hud);
            so.FindProperty("spectatorController").objectReferenceValue = spectator;
            so.FindProperty("statusText").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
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

    public static class Step3_7SpectatorBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Phase3 Step3-7 Spectator")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step3_7SpectatorBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 3 Step 3-7 spectator controller applied.");
        }
    }
}
