using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace Sokak.Tests.Editor
{
    public class ProjectSettingsTests
    {
        [Test]
        public void BundleIdIsSokakOkey() =>
            Assert.AreEqual("com.shivassai.sokakokey", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));

        [Test]
        public void ProductNameIsSokakOkey() => Assert.AreEqual("Sokak Okey", PlayerSettings.productName);

        [Test]
        public void LandscapeOnly()
        {
            Assert.AreEqual(UIOrientation.AutoRotation, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortraitUpsideDown);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeRight);
        }

        [Test]
        public void MinIos15() => Assert.AreEqual("15.0", PlayerSettings.iOS.targetOSVersionString);

        [Test]
        public void IphoneOnly() => Assert.AreEqual(iOSTargetDevice.iPhoneOnly, PlayerSettings.iOS.targetDevice);

        [Test]
        public void Il2cpp() =>
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS));

        [Test]
        public void AppIconIsSet()
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.IsTrue(icons.Length > 0 && icons[0] != null, "default app icon missing");
            Assert.AreEqual(1024, icons[0].width);
        }

        [Test]
        public void InputSystemOnly()
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            Assert.AreEqual(1, new SerializedObject(ps).FindProperty("activeInputHandler").intValue);
        }

        [Test]
        public void ScenesUseInputSystemUiModule()
        {
            foreach (var path in new[] { "Assets/Scenes/Boot.unity", "Assets/Scenes/Kahve.unity" })
            {
                var text = System.IO.File.ReadAllText(path);
                StringAssert.DoesNotContain("StandaloneInputModule", text, path);
            }
            var kahve = System.IO.File.ReadAllText("Assets/Scenes/Kahve.unity");
            StringAssert.Contains("Hud", kahve);
            StringAssert.Contains("FollowCamera", kahve);
            StringAssert.Contains("OkeyTables", kahve);
            StringAssert.Contains("TavlaTables", kahve);
            StringAssert.Contains("VapurIskele", kahve);
            StringAssert.Contains("Activities", kahve);
            StringAssert.Contains("QuickChat", kahve);
            StringAssert.Contains("m_Name: Profile", kahve);
        }

        [Test]
        public void UrpIsActive()
        {
            Assert.IsInstanceOf<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline);
            for (int i = 0; i < UnityEngine.QualitySettings.names.Length; i++)
                Assert.IsNotNull(UnityEngine.QualitySettings.GetRenderPipelineAssetAt(i), UnityEngine.QualitySettings.names[i]);
        }

        [Test]
        public void VersionIs1_0() => Assert.AreEqual("1.0", PlayerSettings.bundleVersion);

        [Test]
        public void ScenesAreBootThenKahve()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            CollectionAssert.AreEqual(new[] { "Assets/Scenes/Boot.unity", "Assets/Scenes/Kahve.unity" }, scenes);
        }

        [Test]
        public void IosExportContainsEveryBuildScene() =>
            CollectionAssert.AreEqual(new[] { "Assets/Scenes/Boot.unity", "Assets/Scenes/Kahve.unity" }, Sokak.Editor.BuildScript.Scenes());

        [Test]
        public void KPlayerHasServerFields()
        {
            var t = typeof(Sokak.Net.State.KPlayer);
            foreach (var f in new[] { "id", "name", "avatar", "money", "table", "seat", "tavla", "aboard" })
                Assert.IsNotNull(t.GetField(f), f);
        }
    }
}
