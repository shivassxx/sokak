using Sokak.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sokak.Editor
{
    /// <summary>Applies the project's fixed player settings and creates the Boot scene. Idempotent.
    /// Run: Unity -batchmode -quit -executeMethod Sokak.Editor.ProjectSetup.Apply</summary>
    public static class ProjectSetup
    {
        public const string BootScene = "Assets/Scenes/Boot.unity";
        public const string AppIcon = "Assets/Art/AppIcon.png";

        static void SetIcon()
        {
            AssetDatabase.ImportAsset(AppIcon);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AppIcon);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIcon);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any);
        }

        [MenuItem("Sokak/Apply project setup")]
        public static void Apply()
        {
            PlayerSettings.companyName = "Shivassai";
            PlayerSettings.productName = "Sokak Okey";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.shivassai.sokakokey");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.bundleVersion = "1.0";
            SetIcon();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Boot").AddComponent<BootScreen>();
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, BootScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScene, true) };
            AssetDatabase.SaveAssets();
        }
    }
}
