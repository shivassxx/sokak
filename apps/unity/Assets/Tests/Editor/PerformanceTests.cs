using NUnit.Framework;
using Sokak.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Sokak.Tests.Editor
{
    public class PerformanceTests
    {
        [Test]
        public void RunsAt60NotTheIosDefault30()
        {
            var before = Application.targetFrameRate;
            try
            {
                Performance.Apply();
                Assert.AreEqual(60, Application.targetFrameRate);
                Assert.AreEqual(0, QualitySettings.vSyncCount, "targetFrameRate is ignored while vSync is on");
            }
            finally { Application.targetFrameRate = before; }
        }

        [Test]
        public void UrpAssetUsesTheMobileBudget()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/SokakURP.asset");
            Assert.IsNotNull(urp);
            Assert.IsTrue(urp.useSRPBatcher);
            Assert.AreEqual(1, urp.shadowCascadeCount, "one cascade: the shadow distance is short");
            Assert.AreEqual(1024, urp.mainLightShadowmapResolution);
            Assert.AreEqual(LightRenderingMode.Disabled, urp.additionalLightsRenderingMode, "one realtime light; lamps glow by emission");
            Assert.LessOrEqual(urp.shadowDistance, 30f);
        }
    }
}
