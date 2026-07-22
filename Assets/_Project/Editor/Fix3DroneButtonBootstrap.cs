using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Fix 3: the Drone input action (step 8) was bound to a gamepad shoulder button but never
    /// got an on-screen tappable button, unlike Fire/Peek -- so it was unreachable by touch.
    /// </summary>
    public static class Fix3DroneButtonBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix3 Drone Button")]
        public static void AddDroneButton()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogError("Canvas not found in scene; run Step1 bootstrap first.");
                return;
            }

            // Destroys and rebuilds the whole button, so its Label child (Fix 8) is lost too --
            // re-run Fix8ButtonLabelsBootstrap.AddButtonLabels afterward to restore it.
            var existing = canvas.transform.Find("DroneButton");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var buttonGo = new GameObject("DroneButton", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(canvas.transform, false);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(130f, 130f);
            // Fix 9 (playtest finding): anchoring at screen-center-bottom (0.5, 0) read as "the
            // middle of the screen" and got in the way of play. Re-anchored to sit beside Fire
            // (Step 12) in a row directly above the AimStick (15px gap above its y:[60,380]
            // footprint), on the inner side of the pair (further from the screen edge).
            rect.anchoredPosition = new Vector2(-295f, 460f);

            var image = buttonGo.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(0.3f, 1f, 0.9f, 0.85f); // matches the Drone prefab's own tint

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            var so = new SerializedObject(onScreenButton);
            so.FindProperty("m_ControlPath").stringValue = "<Gamepad>/rightShoulder";
            so.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 3 drone button added.");
        }
    }
}
