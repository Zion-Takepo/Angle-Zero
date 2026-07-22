using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Player;

namespace AngleZero.EditorTools
{
    /// <summary>Step 7: adds BodyPivot/HeadAnchor children + PeekController to the Player prefab,
    /// and an on-screen Peek button to the scene UI.</summary>
    public static class Step7PeekBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        [MenuItem("Angle Zero/Build Step7 Peek")]
        public static void BuildStep7Peek()
        {
            UpdatePlayerPrefab();

            EditorSceneManager.OpenScene(ScenePath);
            WireScenePlayerPeekInput();
            AddPeekButtonToCanvas();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 7 peek built.");
        }

        private static void UpdatePlayerPrefab()
        {
            var contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

            Transform bodyPivot = contents.transform.Find("BodyPivot");
            if (bodyPivot == null)
            {
                var go = new GameObject("BodyPivot");
                go.transform.SetParent(contents.transform, false);
                bodyPivot = go.transform;
            }

            Transform headAnchor = contents.transform.Find("HeadAnchor");
            if (headAnchor == null)
            {
                var go = new GameObject("HeadAnchor");
                go.transform.SetParent(contents.transform, false);
                headAnchor = go.transform;
            }

            var zones = contents.GetComponent<CharacterHitZones>();
            var zonesSo = new SerializedObject(zones);
            zonesSo.FindProperty("bodyAnchor").objectReferenceValue = bodyPivot;
            zonesSo.FindProperty("headAnchor").objectReferenceValue = headAnchor;
            zonesSo.ApplyModifiedProperties();

            var peek = contents.GetComponent<PeekController>();
            if (peek == null)
                peek = contents.AddComponent<PeekController>();
            var peekSo = new SerializedObject(peek);
            peekSo.FindProperty("bodyPivot").objectReferenceValue = bodyPivot;
            peekSo.FindProperty("headAnchor").objectReferenceValue = headAnchor;
            peekSo.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void WireScenePlayerPeekInput()
        {
            var player = GameObject.Find("Player");
            var inputManager = GameObject.Find("InputManager");
            if (player == null || inputManager == null)
            {
                Debug.LogError("Player or InputManager not found in scene.");
                return;
            }

            var reader = inputManager.GetComponent<InputReader>();
            var peek = player.GetComponent<PeekController>();
            var so = new SerializedObject(peek);
            so.FindProperty("input").objectReferenceValue = reader;
            so.ApplyModifiedProperties();
        }

        private static void AddPeekButtonToCanvas()
        {
            var canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogError("Canvas not found in scene; run Step1 bootstrap first.");
                return;
            }

            // Destroys and rebuilds the whole button, so its Label child (Fix 8) is lost too --
            // re-run Fix8ButtonLabelsBootstrap.AddButtonLabels afterward to restore it.
            var existing = canvas.transform.Find("PeekButton");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var buttonGo = new GameObject("PeekButton", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(canvas.transform, false);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(130f, 130f);
            // Fix 9 (playtest finding): anchoring at screen-center-bottom (0.5, 0) read as "the
            // middle of the screen" and got in the way of play. Re-anchored to sit beside
            // BreachItem (Fix 4) in a row directly above the MoveStick (15px gap above its
            // y:[60,380] footprint), on the inner side of the pair (further from the screen edge).
            rect.anchoredPosition = new Vector2(295f, 460f);

            var image = buttonGo.GetComponent<Image>();
            image.sprite = knob;
            image.color = new Color(1f, 0.85f, 0.3f, 0.85f);

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            var so = new SerializedObject(onScreenButton);
            so.FindProperty("m_ControlPath").stringValue = "<Gamepad>/leftShoulder";
            so.ApplyModifiedProperties();
        }
    }
}
