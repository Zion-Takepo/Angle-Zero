using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;
using AngleZero.Environment;
using AngleZero.Input;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>Fix 4: adds an on-screen breach-item button and wires BreachItemUser onto the
    /// Player, tracking every DestructibleWall currently in the scene.</summary>
    public static class Fix4BreachItemBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Fix4 Breach Item")]
        public static void AddBreachItem()
        {
            EditorSceneManager.OpenScene(ScenePath);

            var player = GameObject.Find("Player");
            var inputManager = GameObject.Find("InputManager");
            var canvas = GameObject.Find("Canvas");
            if (player == null || inputManager == null || canvas == null)
            {
                Debug.LogError("Missing scene dependency; run Steps 1, 2, 6 bootstraps first.");
                return;
            }

            AddBreachButtonToCanvas(canvas);
            WirePlayerBreachItemUser(player, inputManager.GetComponent<InputReader>());

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Fix 4 breach item added.");
        }

        private static void AddBreachButtonToCanvas(GameObject canvas)
        {
            // Destroys and rebuilds the whole button, so its Label child (Fix 8) is lost too --
            // re-run Fix8ButtonLabelsBootstrap.AddButtonLabels afterward to restore it.
            var existing = canvas.transform.Find("BreachItemButton");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var buttonGo = new GameObject("BreachItemButton", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(canvas.transform, false);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(130f, 130f);
            // Fix 9 (playtest finding): buttons floating up around y:480+ read as "middle of the
            // screen" and got in the way of play. MoveStick (step 1) occupies roughly
            // x:[60,380], y:[60,380] from this same bottom-left anchor; BreachItem now sits in a
            // row directly above it (15px gap) alongside PeekButton (Step 7), each 130-wide with
            // a 20px gap between them, symmetric within the stick's own 320-wide footprint, on
            // the outer side of the pair (closer to the screen edge).
            rect.anchoredPosition = new Vector2(145f, 460f);

            var image = buttonGo.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(0.9f, 0.6f, 0.15f, 0.85f); // orange, distinct from other buttons

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            var so = new SerializedObject(onScreenButton);
            so.FindProperty("m_ControlPath").stringValue = "<Gamepad>/leftTrigger";
            so.ApplyModifiedProperties();
        }

        private static void WirePlayerBreachItemUser(GameObject player, InputReader reader)
        {
            var user = player.GetComponent<BreachItemUser>();
            if (user == null)
                user = player.AddComponent<BreachItemUser>();

            var walls = Object.FindObjectsByType<DestructibleWall>(FindObjectsSortMode.None);

            var so = new SerializedObject(user);
            so.FindProperty("input").objectReferenceValue = reader;
            var wallsProp = so.FindProperty("trackedWalls");
            wallsProp.arraySize = walls.Length;
            for (int i = 0; i < walls.Length; i++)
                wallsProp.GetArrayElementAtIndex(i).objectReferenceValue = walls[i];
            so.ApplyModifiedProperties();
        }
    }
}
