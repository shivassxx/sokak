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
        public const string KahveScene = "Assets/Scenes/Kahve.unity";
        const string MaterialDir = "Assets/Art/Materials";
        public const string AppIcon = "Assets/Art/AppIcon.png";

        const string UrpAsset = "Assets/Settings/SokakURP.asset";
        const string UrpRenderer = "Assets/Settings/SokakURP_Renderer.asset";

        /// <summary>One mobile URP asset for every quality level: short shadow distance, 2x MSAA, no HDR.</summary>
        static void SetupUrp()
        {
            System.IO.Directory.CreateDirectory("Assets/Settings");
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(UrpAsset);
            if (asset == null)
            {
                var data = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.UniversalRendererData>();
                AssetDatabase.CreateAsset(data, UrpRenderer);
                asset = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(asset, UrpAsset);
            }
            asset.shadowDistance = 30;
            asset.msaaSampleCount = 2;
            asset.supportsHDR = false;
            EditorUtility.SetDirty(asset);
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = asset;
            var current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        static void BuildKahveScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Sokak.World.WorldBuilder.Build(Sokak.World.WorldData.Load(), MaterialFor);
            var session = new GameObject("Session").AddComponent<Sokak.World.KahveSession>();
            // low warm evening sun from the west-southwest, short shadows
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.78f, 0.55f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(28, 115, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.55f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.2f, 0.18f);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cam.tag = "MainCamera";
            cam.GetComponent<Camera>().nearClipPlane = 0.1f;
            // until the first snapshot: a view from the terrace toward the hall (web spawn z = -2.6)
            cam.transform.SetPositionAndRotation(Sokak.World.WebSpace.ToUnity(-3, 3, 4), Quaternion.Euler(15, 0, 0));
            var follow = cam.AddComponent<Sokak.World.FollowCamera>();
            follow.Session = session;
            var hud = new GameObject("Hud").AddComponent<Sokak.UI.Hud>();
            hud.Session = session;
            hud.Cam = follow;
            var okey = new GameObject("OkeyTables").AddComponent<Sokak.UI.OkeyTableUi>();
            okey.Session = session;
            okey.Cam = follow;
            okey.Hud = hud;
            var tavla = new GameObject("TavlaTables").AddComponent<Sokak.UI.TavlaTableUi>();
            tavla.Session = session;
            tavla.Cam = follow;
            okey.Tavla = tavla;
            var vapur = new GameObject("VapurIskele");
            vapur.AddComponent<Sokak.World.VapurView>().Session = session;
            vapur.AddComponent<Sokak.UI.VapurUi>().Session = session;
            new GameObject("Activities").AddComponent<Sokak.UI.ActivityUi>().Session = session;
            new GameObject("QuickChat").AddComponent<Sokak.UI.ChatUi>().Session = session;
            new GameObject("Profile").AddComponent<Sokak.UI.ProfileUi>().Session = session;
            NewEventSystem();
            EditorSceneManager.SaveScene(scene, KahveScene);
        }

        /// <summary>The characters' material lives in Resources: PlayerView loads it at runtime.</summary>
        static void CharacterMaterial()
        {
            const string dir = "Assets/Resources/Materials";
            var path = $"{dir}/Character.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            System.IO.Directory.CreateDirectory(dir);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.white };
            m.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(m, path);
        }

        static Material MaterialFor(string key)
        {
            System.IO.Directory.CreateDirectory(MaterialDir);
            var path = $"{MaterialDir}/{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var kind = key.StartsWith("car") ? "car" : key;
            int tint = key.StartsWith("car") && int.TryParse(key.Substring(3), out var t) ? t : -1;
            m.color = key switch
            {
                Sokak.World.WorldBuilder.GroundMaterial => new Color(0.66f, 0.62f, 0.56f),
                Sokak.World.WorldBuilder.StreetMaterial => new Color(0.22f, 0.22f, 0.24f),
                Sokak.World.WorldBuilder.FloorMaterial => new Color(0.55f, 0.38f, 0.24f),
                Sokak.World.WorldBuilder.SeaMaterial => new Color(0.12f, 0.32f, 0.45f),
                _ => Sokak.World.WorldBuilder.ColorOf(kind, tint),
            };
            if (Sokak.World.WorldBuilder.IsTransparent(kind)) MakeTransparent(m);
            m.SetFloat("_Smoothness", key == Sokak.World.WorldBuilder.SeaMaterial || kind == "car" ? 0.8f : 0.25f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static void NewEventSystem() =>
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        /// <summary>Input System package only (the legacy Input class is not used anywhere).</summary>
        static void SetInputSystemOnly()
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            var so = new SerializedObject(ps);
            so.FindProperty("activeInputHandler").intValue = 1;
            so.ApplyModifiedProperties();
        }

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
            SetupUrp();
            CharacterMaterial();
            SetInputSystemOnly();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Boot").AddComponent<BootScreen>();
            NewEventSystem();
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, BootScene);
            BuildKahveScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScene, true), new EditorBuildSettingsScene(KahveScene, true) };
            AssetDatabase.SaveAssets();
        }
    }
}
