using System.IO;
using SimpleTowerDefense.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SimpleTowerDefense.EditorTools
{
    public static class BatchCapture
    {
        static int _step;
        static float _elapsed;
        static double _started;
        static bool _prevEnterPlayModeOptions;
        static EnterPlayModeOptions _prevOptions;

        public static void Run()
        {
            Directory.CreateDirectory(OutputDir());
            _started = EditorApplication.timeSinceStartup;
            _prevEnterPlayModeOptions = EditorSettings.enterPlayModeOptionsEnabled;
            _prevOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _started > 90d)
                Finish(1);

            if (!EditorApplication.isPlaying)
                return;

            _elapsed += Time.deltaTime;
            GamePresenter presenter = Object.FindAnyObjectByType<GamePresenter>();
            if (presenter == null)
                return;

            if (_step == 0 && _elapsed > 0.4f)
            {
                Shot(presenter, "01-menu", true, 1600, 900);
                Shot(presenter, "01-menu-phone", true, 2340, 1080);
                presenter.DebugStartLevel(0);
                _elapsed = 0f;
                _step = 1;
            }
            else if (_step == 1 && _elapsed > 0.4f)
            {
                Shot(presenter, "02-level1-prep", true, 1600, 900);
                presenter.DebugPlaceAndSelect();
                _elapsed = 0f;
                _step = 5;
            }
            else if (_step == 5 && _elapsed > 0.4f)
            {
                Shot(presenter, "06-command", true, 1600, 900);
                presenter.DebugShowResult(true);
                _elapsed = 0f;
                _step = 6;
            }
            else if (_step == 6 && _elapsed > 0.3f)
            {
                Shot(presenter, "07-victory", true, 1600, 900);
                presenter.DebugStartLevel(2);
                _elapsed = 0f;
                _step = 2;
            }
            else if (_step == 2 && _elapsed > 0.4f)
            {
                Shot(presenter, "03-level3-prep", true, 1600, 900);
                presenter.DebugStartLevel(5);
                _elapsed = 0f;
                _step = 3;
            }
            else if (_step == 3 && _elapsed > 0.4f)
            {
                Shot(presenter, "04-level6-prep", true, 1600, 900);
                presenter.DebugStartLevel(0);
                presenter.DebugSkipPreparation();
                _elapsed = 0f;
                _step = 4;
            }
            else if (_step == 4 && _elapsed > 2.5f)
            {
                Shot(presenter, "05-level1-wave", true, 1600, 900);
                Finish(0);
            }
        }

        static void Shot(GamePresenter presenter, string name, bool reframe, int width, int height)
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;
            if (height > 0)
                camera.aspect = (float)width / height;
            if (reframe)
                presenter.DebugReframe();

            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            RenderMode previousMode = RenderMode.ScreenSpaceOverlay;
            Camera previousCamera = null;
            float previousPlane = 1f;
            bool previousOverride = false;
            int previousOrder = 0;
            if (canvas != null)
            {
                previousMode = canvas.renderMode;
                previousCamera = canvas.worldCamera;
                previousPlane = canvas.planeDistance;
                previousOverride = canvas.overrideSorting;
                previousOrder = canvas.sortingOrder;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 200;
            }

            var target = new RenderTexture(width, height, 24);
            RenderTexture previousTarget = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(OutputDir(), name + ".png"), image.EncodeToPNG());
            camera.targetTexture = previousTarget;
            RenderTexture.active = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
            if (canvas != null)
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                canvas.overrideSorting = previousOverride;
                canvas.sortingOrder = previousOrder;
            }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            EditorSettings.enterPlayModeOptionsEnabled = _prevEnterPlayModeOptions;
            EditorSettings.enterPlayModeOptions = _prevOptions;
            EditorApplication.Exit(code);
        }

        static string OutputDir()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DebugShots"));
        }
    }
}
