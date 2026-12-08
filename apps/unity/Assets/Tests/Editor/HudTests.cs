using NUnit.Framework;
using Sokak.UI;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class HudTests
    {
        [Test]
        public void SafeAreaAnchorsMatchTheSafeRect()
        {
            // iPhone landscape: notch on the left, home indicator at the bottom
            var (min, max) = Hud.SafeAreaAnchors(new Rect(132, 63, 2532 - 264, 1170 - 63), new Vector2(2532, 1170));
            Assert.AreEqual(132f / 2532, min.x, 1e-5);
            Assert.AreEqual(63f / 1170, min.y, 1e-5);
            Assert.AreEqual((2532f - 132) / 2532, max.x, 1e-5);
            Assert.AreEqual(1, max.y, 1e-5);
        }

        [Test]
        public void JoystickInsideSafeArea()
        {
            var go = new GameObject("hud");
            try
            {
                var hud = go.AddComponent<Hud>();
                hud.BuildUi();
                Assert.IsNotNull(hud.Joystick);
                Assert.AreEqual(hud.SafeArea, hud.Joystick.parent.parent, "the stick sits in its base, inside the safe-area panel");
                Assert.AreEqual(hud.SafeArea, hud.SprintButton.parent);
                Assert.That(hud.CountText.text, Does.Contain("kahvede").Or.Empty);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CameraSitsBehindAndAboveTheTarget()
        {
            var (pos, rot) = FollowCamera.Pose(Vector3.zero, yawDeg: 0, pitchDeg: 20, distance: 5);
            Assert.Less(pos.z, 0, "behind (Unity -z) when looking along +z");
            Assert.Greater(pos.y, 1, "above");
            Assert.AreEqual(5, Vector3.Distance(pos, FollowCamera.LookAt(Vector3.zero)), 1e-4);
            Assert.Greater(Vector3.Dot(rot * Vector3.forward, Vector3.forward), 0.8f);
        }

        [Test]
        public void PitchIsClamped()
        {
            var cam = new GameObject("cam").AddComponent<FollowCamera>();
            try
            {
                cam.Orbit(0, 1000);
                Assert.LessOrEqual(cam.Pitch, FollowCamera.MaxPitch);
                cam.Orbit(0, -2000);
                Assert.GreaterOrEqual(cam.Pitch, FollowCamera.MinPitch);
            }
            finally { Object.DestroyImmediate(cam.gameObject); }
        }
    }
}
