using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Objective;
using AngleZero.UI;

namespace AngleZero.EditorTools
{
    /// <summary>Fix 6: adds a minimum HUD -- health bar, accuracy cone gauge, and bomb plant/
    /// defuse progress bar -- as simple horizontal fill bars along the top of the screen, clear
    /// of the button-crowded bottom area.</summary>
    public static class Fix6HudBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix6 HUD")]
        public static void AddHud()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var canvas = GameObject.Find("Canvas");
            var player = GameObject.Find("Player");
            if (canvas == null || player == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1, 2, 9 bootstraps first.");
                return;
            }

            var health = player.GetComponent<HealthComponent>();
            var weapon = player.GetComponent<WeaponController>();
            var planter = player.GetComponent<BombPlanter>();
            var defuser = player.GetComponent<BombDefuser>();

            Image healthFill = BuildBar(canvas.transform, "HealthBar", new Vector2(0f, 1f), new Vector2(180f, -60f), new Color(0.25f, 0.9f, 0.35f));
            var healthBarUi = GetOrAddComponent<HealthBarUI>(canvas, "HealthBar");
            SetField(healthBarUi, "health", health);
            SetField(healthBarUi, "fillImage", healthFill);

            Image coneFill = BuildBar(canvas.transform, "ConeGauge", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Color(0.9f, 0.8f, 0.2f));
            var coneGaugeUi = GetOrAddComponent<ConeGaugeUI>(canvas, "ConeGauge");
            SetField(coneGaugeUi, "weapon", weapon);
            SetField(coneGaugeUi, "fillImage", coneFill);

            Image objectiveFill = BuildBar(canvas.transform, "ObjectiveProgress", new Vector2(1f, 1f), new Vector2(-180f, -60f), new Color(0.9f, 0.4f, 0.15f));
            var objectiveProgressUi = GetOrAddComponent<ObjectiveProgressUI>(canvas, "ObjectiveProgress");
            SetField(objectiveProgressUi, "planter", planter);
            SetField(objectiveProgressUi, "defuser", defuser);
            SetField(objectiveProgressUi, "fillImage", objectiveFill);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 6 HUD added.");
        }

        private static Image BuildBar(Transform canvasTransform, string name, Vector2 anchor, Vector2 anchoredPosition, Color fillColor)
        {
            var existing = canvasTransform.Find(name);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite panel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(canvasTransform, false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = anchor;
            rootRect.anchorMax = anchor;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(300f, 36f);
            rootRect.anchoredPosition = anchoredPosition;

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(root.transform, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = panel;
            bgImage.color = new Color(0f, 0f, 0f, 0.5f);

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(root.transform, false);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;
            var fillImage = fill.GetComponent<Image>();
            fillImage.sprite = panel;
            fillImage.color = fillColor;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;

            return fillImage;
        }

        private static T GetOrAddComponent<T>(GameObject canvas, string barName) where T : Component
        {
            var barGo = canvas.transform.Find(barName).gameObject;
            var component = barGo.GetComponent<T>();
            return component != null ? component : barGo.AddComponent<T>();
        }

        private static void SetField(Object target, string name, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(name).objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
