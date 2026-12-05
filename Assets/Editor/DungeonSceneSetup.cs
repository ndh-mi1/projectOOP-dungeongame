#if UNITY_EDITOR
using Game.Presentation.UnityBridge;
using UnityEditor;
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
