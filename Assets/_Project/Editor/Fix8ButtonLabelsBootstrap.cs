using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 8: the Fire/Peek/Drone/BreachItem on-screen buttons were all just color-coded circles,
    /// indistinguishable at a glance (playtest finding). Adds a centered text label to each
    /// existing button, auto-sized to fit the button's circle regardless of label length, with an
    /// outline for legibility against any of the four button colors.
    /// </summary>
    public static class Fix8ButtonLabelsBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        private static readonly (string buttonName, string label)[] Labels =
        {
            ("FireButton", "撃つ"),
            ("PeekButton", "覗く"),
            ("DroneButton", "ドローン"),
            ("BreachItemButton", "破壊"),
        };

        [MenuItem("Angle Zero/Fix8 Button Labels")]
        public static void AddButtonLabels()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogError("Canvas not found in scene; run Step1 bootstrap first.");
                return;
            }

            int labeled = 0;
            foreach (var (buttonName, label) in Labels)
            {
                var buttonTransform = canvas.transform.Find(buttonName);
                if (buttonTransform == null)
                {
                    Debug.LogWarning($"{buttonName} not found in scene; skipping its label.");
                    continue;
                }

                AddLabel(buttonTransform, label);
                labeled++;
            }

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Fix 8 added labels to {labeled} button(s).");
        }

        private static void AddLabel(Transform buttonTransform, string label)
        {
            var existing = buttonTransform.Find("Label");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            labelGo.transform.SetParent(buttonTransform, false);
            var rect = labelGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;

            var text = labelGo.GetComponent<Text>();
            text.text = label;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            // Must not intercept the button's own touch input -- the button's Image underneath
            // is what OnScreenButton/EventSystem raycasts against for presses.
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 10;
            text.resizeTextMaxSize = 32;

            var outline = labelGo.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
