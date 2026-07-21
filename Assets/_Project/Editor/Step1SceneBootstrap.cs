using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AngleZero.Input;
using AngleZero.Debugging;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// One-off scene builder for the Step 1 DoD check: a scene with left/right virtual
    /// sticks (Move/Aim) driving a dummy object, built without hand-authoring scene YAML.
    /// </summary>
    public static class Step1SceneBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string InputActionsPath = "Assets/_Project/Input/PlayerControls.inputactions";

        [MenuItem("Angle Zero/Build Step1 Verification Scene")]
        public static void BuildStep1Scene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildCamera();
            BuildEventSystem();

            var actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (actionsAsset == null)
            {
                Debug.LogError($"Could not load input actions at {InputActionsPath}");
                return;
            }

            InputReader inputReader = BuildInputManager(actionsAsset);
            BuildCanvas(actionsAsset);
            BuildDummyTarget(inputReader);

            string dir = Path.GetDirectoryName(ScenePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Step 1 verification scene built at {ScenePath}");
        }

        private static void BuildCamera()
        {
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            camGO.transform.position = new Vector3(0f, 0f, -10f);
            camGO.AddComponent<AudioListener>();
        }

        private static void BuildEventSystem()
        {
            var esGO = new GameObject("EventSystem");
            esGO.AddComponent<EventSystem>();
            esGO.AddComponent<InputSystemUIInputModule>();
        }

        private static InputReader BuildInputManager(InputActionAsset actionsAsset)
        {
            var go = new GameObject("InputManager");
            var reader = go.AddComponent<InputReader>();
            var so = new SerializedObject(reader);
            so.FindProperty("actions").objectReferenceValue = actionsAsset;
            so.ApplyModifiedProperties();
            return reader;
        }

        private static void BuildDummyTarget(InputReader inputReader)
        {
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var dummy = new GameObject("DummyTarget");
            var sr = dummy.AddComponent<SpriteRenderer>();
            sr.sprite = knob;
            sr.color = new Color(0.25f, 0.6f, 1f);
            dummy.transform.localScale = Vector3.one * 2f;

            var nose = new GameObject("Nose");
            nose.transform.SetParent(dummy.transform, false);
            var noseSr = nose.AddComponent<SpriteRenderer>();
            noseSr.sprite = knob;
            noseSr.color = new Color(1f, 0.4f, 0.1f);
            noseSr.sortingOrder = 1;
            nose.transform.localPosition = new Vector3(0.6f, 0f, 0f);
            nose.transform.localScale = Vector3.one * 0.35f;

            var mover = dummy.AddComponent<InputDebugMover>();
            var so = new SerializedObject(mover);
            so.FindProperty("input").objectReferenceValue = inputReader;
            so.ApplyModifiedProperties();
        }

        private static void BuildCanvas(InputActionAsset actionsAsset)
        {
            var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            BuildStick(canvasGO.transform, "MoveStick", new Vector2(0f, 0f), new Vector2(220f, 220f), "<Gamepad>/leftStick");
            BuildStick(canvasGO.transform, "AimStick", new Vector2(1f, 0f), new Vector2(-220f, 220f), "<Gamepad>/rightStick");
        }

        private static void BuildStick(Transform canvasTransform, string name, Vector2 anchor, Vector2 anchoredPosition, string controlPath)
        {
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var area = new GameObject(name, typeof(RectTransform));
            area.transform.SetParent(canvasTransform, false);
            var areaRect = area.GetComponent<RectTransform>();
            areaRect.anchorMin = anchor;
            areaRect.anchorMax = anchor;
            areaRect.pivot = new Vector2(0.5f, 0.5f);
            areaRect.sizeDelta = new Vector2(320f, 320f);
            areaRect.anchoredPosition = anchoredPosition;

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(area.transform, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = knob;
            bgImage.color = new Color(1f, 1f, 1f, 0.25f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image), typeof(OnScreenStick));
            handle.transform.SetParent(area.transform, false);
            var handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0.5f, 0.5f);
            handleRect.anchorMax = new Vector2(0.5f, 0.5f);
            handleRect.sizeDelta = new Vector2(140f, 140f);
            handleRect.anchoredPosition = Vector2.zero;
            var handleImage = handle.GetComponent<Image>();
            handleImage.sprite = knob;
            handleImage.color = new Color(1f, 1f, 1f, 0.85f);

            var stick = handle.GetComponent<OnScreenStick>();
            var so = new SerializedObject(stick);
            so.FindProperty("m_ControlPath").stringValue = controlPath;
            so.FindProperty("m_MovementRange").floatValue = 90f;
            so.ApplyModifiedProperties();
        }
    }
}
