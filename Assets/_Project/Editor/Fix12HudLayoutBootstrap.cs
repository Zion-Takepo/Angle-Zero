using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 12 (game_spec.md §18): repositions Fix 6's HUD bars into the spec's zone layout and
    /// adds the elements that didn't exist yet in Phase 1 -- minimap, survivor count, round
    /// timer, settings/volume icons, and a player name label. Minimap and survivor count in
    /// particular are simple placeholders (see MinimapUI/SurvivorCountUI's own doc comments),
    /// not full implementations: the minimap is a linear projection of tracked transforms onto a
    /// static panel, not a rendered top-down camera view, and survivor count only ever has one
    /// combatant per side in Phase 1.
    /// </summary>
    public static class Fix12HudLayoutBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix12 HUD Layout")]
        public static void ApplyHudLayout()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var canvas = GameObject.Find("Canvas");
            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            var roundControllerGo = GameObject.Find("Phase3RoundController");
            if (canvas == null || player == null || bot == null || roundControllerGo == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1, 2, 9, 10, 11 and Fix 6 bootstraps first.");
                return;
            }

            RepositionExistingBars(canvas);
            AddPlayerName(canvas);
            AddSettingsAndVolumeIcons(canvas);
            AddMinimap(canvas, player);
            AddRoundTimer(canvas, roundControllerGo.GetComponent<Phase3RoundController>());
            AddSurvivorCount(canvas, player.GetComponent<HealthComponent>(), bot.GetComponent<HealthComponent>());

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 12 HUD layout applied.");
        }

        /// <summary>§18.1: HealthBar -> bottom-left; ConeGauge/ObjectiveProgress -> bottom-center,
        /// between the two stick clusters. Only the root's anchor/position change -- each bar's
        /// Background/Fill children stay stretched to fill it (Fix 6), so they follow for free.</summary>
        private static void RepositionExistingBars(GameObject canvas)
        {
            SetAnchorAndPosition(canvas, "HealthBar", new Vector2(0f, 0f), new Vector2(220f, 600f));
            SetAnchorAndPosition(canvas, "ConeGauge", new Vector2(0.5f, 0f), new Vector2(0f, 110f));
            SetAnchorAndPosition(canvas, "ObjectiveProgress", new Vector2(0.5f, 0f), new Vector2(0f, 60f));
        }

        private static void SetAnchorAndPosition(GameObject canvas, string name, Vector2 anchor, Vector2 anchoredPosition)
        {
            var found = canvas.transform.Find(name);
            if (found == null)
            {
                Debug.LogWarning($"{name} not found in scene; skipping its reposition. Run Fix 6 first.");
                return;
            }

            var rect = (RectTransform)found;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPosition;
        }

        private static void AddPlayerName(GameObject canvas)
        {
            var existing = canvas.transform.Find("PlayerNameLabel");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject("PlayerNameLabel", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(300f, 30f);
            rect.anchoredPosition = new Vector2(220f, 650f);

            var text = go.GetComponent<Text>();
            text.text = "Player"; // placeholder -- no player-naming system exists yet in Phase 1
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>§18.1 top-left: static, non-interactive icons -- Phase 1 has no settings menu
        /// or volume control to wire them to, so these are placeholders occupying the zone.</summary>
        private static void AddSettingsAndVolumeIcons(GameObject canvas)
        {
            BuildIcon(canvas, "SettingsIcon", new Vector2(60f, -60f));
            BuildIcon(canvas, "VolumeIcon", new Vector2(150f, -60f));
        }

        private static void BuildIcon(GameObject canvas, string name, Vector2 anchoredPosition)
        {
            var existing = canvas.transform.Find(name);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(70f, 70f);
            rect.anchoredPosition = anchoredPosition;

            var image = go.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(0.7f, 0.7f, 0.75f, 0.85f);
            image.raycastTarget = false;
        }

        /// <summary>§18.1 top-right minimap. Fix 19 limits permanent information to the local
        /// Player plus stage structure and shares projection bounds with MapLayoutCatalog.</summary>
        internal static void AddMinimap(GameObject canvas, GameObject player)
        {
            var existing = canvas.transform.Find("Minimap");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var panelGo = new GameObject("Minimap", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(canvas.transform, false);
            var panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(1f, 1f);
            panelRect.anchorMax = new Vector2(1f, 1f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(180f, 180f);
            panelRect.anchoredPosition = new Vector2(-110f, -110f);

            var panelImage = panelGo.GetComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);
            panelImage.raycastTarget = false;

            var stageGeometryGo = new GameObject("StageGeometry", typeof(RectTransform));
            stageGeometryGo.transform.SetParent(panelGo.transform, false);
            var stageGeometryRect = stageGeometryGo.GetComponent<RectTransform>();
            stageGeometryRect.anchorMin = Vector2.zero;
            stageGeometryRect.anchorMax = Vector2.one;
            stageGeometryRect.offsetMin = Vector2.zero;
            stageGeometryRect.offsetMax = Vector2.zero;

            RectTransform playerMarker = BuildMarker(
                panelGo.transform,
                "PlayerMarker",
                new Color(0.25f, 0.6f, 1f));

            var minimapUi = panelGo.AddComponent<MinimapUI>();
            var so = new SerializedObject(minimapUi);
            so.FindProperty("mapPanel").objectReferenceValue = panelRect;
            so.FindProperty("playerTransform").objectReferenceValue = player.transform;
            so.FindProperty("playerMarker").objectReferenceValue = playerMarker;
            so.FindProperty("stageGeometryRoot").objectReferenceValue = stageGeometryRect;
            so.ApplyModifiedProperties();
        }

        private static RectTransform BuildMarker(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(14f, 14f);
            rect.anchoredPosition = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            return rect;
        }

        private static void AddRoundTimer(GameObject canvas, Phase3RoundController roundController)
        {
            var existing = canvas.transform.Find("RoundTimer");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject("RoundTimer", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(180f, 40f);
            rect.anchoredPosition = new Vector2(-110f, -220f);

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var timerUi = go.AddComponent<RoundTimerUI>();
            var so = new SerializedObject(timerUi);
            so.FindProperty("roundController").objectReferenceValue = roundController;
            so.FindProperty("timerText").objectReferenceValue = text;
            so.ApplyModifiedProperties();
        }

        private static void AddSurvivorCount(GameObject canvas, HealthComponent playerHealth, HealthComponent botHealth)
        {
            var existing = canvas.transform.Find("SurvivorCount");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject("SurvivorCount", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(180f, 40f);
            rect.anchoredPosition = new Vector2(-110f, -270f);

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.fontSize = 18;
            text.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var survivorUi = go.AddComponent<SurvivorCountUI>();
            var so = new SerializedObject(survivorUi);
            var alliesProp = so.FindProperty("allies");
            alliesProp.arraySize = 1;
            alliesProp.GetArrayElementAtIndex(0).objectReferenceValue = playerHealth;
            var enemiesProp = so.FindProperty("enemies");
            enemiesProp.arraySize = 1;
            enemiesProp.GetArrayElementAtIndex(0).objectReferenceValue = botHealth;
            so.FindProperty("countText").objectReferenceValue = text;
            so.ApplyModifiedProperties();
        }
    }
}
