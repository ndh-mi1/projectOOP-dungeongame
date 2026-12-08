#if UNITY_EDITOR
using System;
using System.IO;
using Game.Presentation.UnityBridge;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrystalDepths.Editor
{
    /// <summary>
    /// Enforces pixel-perfect import settings (PPU = 32, Point filter, Uncompressed)
    /// for all locked 2x2 art assets under Assets/Resources/Art/.
    /// </summary>
    public sealed class PixelArtImportProcessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/"))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
        }
    }

    /// <summary>
    /// Editor utility creating the playable Assets/Scenes/DungeonRun.unity scene
    /// wired to <see cref="DungeonRunController"/>.
    /// </summary>
    public static class DungeonSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/DungeonRun.unity";

        [MenuItem("Crystal Depths/Create & Open DungeonRun Scene")]
        public static void CreateAndOpenDungeonRunScene()
        {
            CreateDungeonRunSceneInternal(interactive: true);
        }

        public static void CreateDungeonRunSceneBatch()
        {
            CreateDungeonRunSceneInternal(interactive: false);
        }

        [MenuItem("Crystal Depths/Build Windows x64 (.exe)")]
        public static void BuildWindowsStandaloneMenu()
        {
            BuildWindowsStandaloneInternal(interactive: true);
        }

        public static void BuildWindowsStandaloneBatch()
        {
            BuildWindowsStandaloneInternal(interactive: false);
        }

        private static void BuildWindowsStandaloneInternal(bool interactive)
        {
            if (!File.Exists(ScenePath))
            {
                CreateDungeonRunSceneInternal(interactive: false);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            PlayerSettings.productName = "Crystal Depths";
            PlayerSettings.companyName = "HUST-MI4090";
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "build", "CrystalDepths_Win64"));
            Directory.CreateDirectory(outputDir);
            string exePath = Path.Combine(outputDir, "CrystalDepths.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                string message = $"[Crystal Depths] Windows x64 build FAILED: {report.summary.result} ({report.summary.totalErrors} errors).";
                Debug.LogError(message);
                if (!interactive)
                {
                    EditorApplication.Exit(1);
                }

                return;
            }

            Debug.Log($"[Crystal Depths] Windows x64 build SUCCEEDED -> {exePath} ({report.summary.totalSize / (1024 * 1024)} MB).");
        }

        private static void CreateDungeonRunSceneInternal(bool interactive)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.0f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.051f, 0.082f, 1.0f);
            cameraGo.transform.position = new Vector3(20.0f, 20.0f, -10.0f);
            cameraGo.AddComponent<AudioListener>();

            var runnerGo = new GameObject("DungeonRunController");
            runnerGo.AddComponent<DungeonRunController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Crystal Depths] Created playable scene at {ScenePath} (interactive={interactive}).");
        }
    }
}
#endif
