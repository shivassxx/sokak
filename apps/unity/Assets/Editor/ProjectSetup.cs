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

        /// <summary>One mobile URP asset for every quality level: one realtime light with a single 1024 shadow
        /// cascade over 30 m, SRP Batcher, 2x MSAA, no HDR.</summary>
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
            // some of these have no public setter; write the serialized fields
            var so = new SerializedObject(asset);
            so.FindProperty("m_ShadowCascadeCount").intValue = 1;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)UnityEngine.Rendering.Universal.LightRenderingMode.Disabled;
            so.FindProperty("m_UseSRPBatcher").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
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
            EveningLight();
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
            new GameObject("Gulls").AddComponent<Sokak.World.Gulls>();
            new GameObject("QuickChat").AddComponent<Sokak.UI.ChatUi>().Session = session;
            new GameObject("Profile").AddComponent<Sokak.UI.ProfileUi>().Session = session;
            new GameObject("Achievements").AddComponent<Sokak.UI.AchievementsUi>().Session = session;
            new GameObject("Tour").AddComponent<Sokak.UI.TourUi>().Session = session;
            new GameObject("Wardrobe").AddComponent<Sokak.UI.WardrobeUi>().Session = session;
            new GameObject("Friends").AddComponent<Sokak.UI.FriendsUi>().Session = session;
            NewEventSystem();
            EditorSceneManager.SaveScene(scene, KahveScene);
        }

        /// <summary>Summer sunset over the historic peninsula: a low orange sun from the west-southwest
        /// with short soft shadows, a procedural sky tinted to match, warm trilight ambient and a light
        /// sea haze. One realtime light only (mobile budget); the lamps glow through emission.</summary>
        static void EveningLight()
        {
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.66f, 0.4f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(14, 115, 0);
            RenderSettings.sun = sun;
            const string skyPath = "Assets/Art/Materials/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                System.IO.Directory.CreateDirectory(MaterialDir);
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_SunSizeConvergence", 4);
            sky.SetFloat("_AtmosphereThickness", 1.6f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.55f, 0.65f));
            sky.SetColor("_GroundColor", new Color(0.28f, 0.24f, 0.24f));
            sky.SetFloat("_Exposure", 1.2f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.52f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.55f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.18f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.62f, 0.5f);
            RenderSettings.fogStartDistance = 60;
            RenderSettings.fogEndDistance = 320;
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

        /// <summary>One material per kind (shared, so the world batches). Photo surfaces where the web
        /// has them, plain colour for the rest; properties are rewritten on every run.</summary>
        static Material MaterialFor(string key)
        {
            System.IO.Directory.CreateDirectory(MaterialDir);
            var path = $"{MaterialDir}/{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var kind = key.StartsWith("car") ? "car" : key;
            int tint = key.StartsWith("car") && int.TryParse(key.Substring(3), out var t) ? t : -1;
            var color = key switch
            {
                Sokak.World.WorldBuilder.GroundMaterial => new Color(0.66f, 0.62f, 0.56f),
                Sokak.World.WorldBuilder.StreetMaterial => new Color(0.22f, 0.22f, 0.24f),
                Sokak.World.WorldBuilder.FloorMaterial => new Color(0.55f, 0.38f, 0.24f),
                Sokak.World.WorldBuilder.SeaMaterial => new Color(0.06f, 0.2f, 0.3f),
                _ => Sokak.World.WorldBuilder.ColorOf(kind, tint),
            };
            var slice = Sokak.World.Surfaces.SliceOf(key);
            if (slice != null) SurfaceAssets.Apply(m, slice, Tint(slice));
            else
            {
                m.SetTexture("_BaseMap", null);
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
                m.color = color;
                m.SetFloat("_Smoothness", key == Sokak.World.WorldBuilder.SeaMaterial ? 0.92f : kind == "car" ? 0.8f : kind == "glass" ? 0.9f : 0.3f);
            }
            if (kind == "lamp")
            {
                // lamp heads glow in the evening
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.4f) * 2.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (Sokak.World.WorldBuilder.IsTransparent(kind)) MakeTransparent(m);
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The photo brings the colour; a light tint keeps the web's warm palette.</summary>
        static Color Tint(string slice) => slice switch
        {
            "plaster" => new Color(1f, 0.93f, 0.82f),
            "oak" => new Color(0.95f, 0.85f, 0.75f),
            "asphalt" => new Color(0.9f, 0.9f, 0.9f),
            _ => Color.white,
        };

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
            SurfaceAssets.Build();
            CharacterAssets.Build();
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
