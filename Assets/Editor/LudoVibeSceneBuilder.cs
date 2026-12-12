using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LudoVibe.Editor
{
    /// <summary>
    /// Builds and wires Assets/Scenes/Main.unity cleanly with URP 2D Camera, Global Light 2D, Global Volume,
    /// InputSystem EventSystem, ScreenSpaceCamera Canvas (1080x1920), SfxManager, and LudoVibeApp.
    /// </summary>
    public static class LudoVibeSceneBuilder
    {
        [MenuItem("Ludo Vibe/Rebuild Main Scene")]
        public static void RebuildMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera (2D Ortho, Deep Navy background, Post-Processing ON)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.DeepNavy;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = 1 << 0;

            // 2. Global Light 2D
            var lightGo = new GameObject("Global Light 2D");
            var light2d = lightGo.AddComponent<Light2D>();
            light2d.lightType = Light2D.LightType.Global;
            light2d.intensity = 1f;
            light2d.color = Color.white;

            // 3. Global Volume (reusing saved LudoVibeVolumeProfile)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/LudoVibeVolumeProfile.asset");
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume");
                volGo.layer = 0;
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            // 4. EventSystem with InputSystemUIInputModule (matching activeInputHandler == 1)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 5. ScreenSpaceCamera Canvas (1080x1920 portrait ref, renders in both URP PP & GameView captures)
            var canvasGo = new GameObject("MainCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasGo.AddComponent<GraphicRaycaster>();

            // 6. Audio & Game Coordinator
            var sfxGo = new GameObject("SfxManager");
            sfxGo.AddComponent<SfxManager>();

            var appGo = new GameObject("LudoVibeApp");
            var app = appGo.AddComponent<LudoVibeApp>();
            var so = new SerializedObject(app);
            so.FindProperty("rootCanvas").objectReferenceValue = canvas;
            so.ApplyModifiedPropertiesWithoutUndo();

            const string scenePath = "Assets/Scenes/Main.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[LudoVibe] Rebuilt Assets/Scenes/Main.unity cleanly.");
        }
    }
}
