using NUnit.Framework;
using Sokak.Editor;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class CharacterAssetsTests
    {
        [Test]
        public void EveryAvatarHasAnAnimatedPrefab()
        {
            if (!CharacterAssets.Present) Assert.Ignore("Rocketbox avatars not imported");
            foreach (var id in Characters.AvatarIds)
            {
                var p = Resources.Load<GameObject>($"{Characters.ResourceDir}/{id}");
                Assert.IsNotNull(p, id);
                var anim = p.GetComponentInChildren<Animator>();
                Assert.IsNotNull(anim, id);
                Assert.IsNotNull(anim.runtimeAnimatorController, id);
                Assert.IsTrue(anim.avatar != null && anim.avatar.isHuman && anim.avatar.isValid, $"{id}: humanoid avatar");
                var go = Object.Instantiate(p);
                try
                {
                    var b = new Bounds(go.transform.position, Vector3.zero);
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        b.Encapsulate(r.bounds);
                        foreach (var m in r.sharedMaterials)
                        {
                            Assert.IsNotNull(m, id);
                            Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name, $"{id}: {m.name}");
                            Assert.IsNotNull(m.GetTexture("_BaseMap"), $"{id}: {m.name} has its photo");
                        }
                    }
                    Assert.That(b.size.y, Is.InRange(1.5f, 2.0f), $"{id}: adult height in metres");
                    Assert.That(b.min.y, Is.InRange(-0.1f, 0.1f), $"{id}: feet on the ground");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void PlayersWearTheirChosenAvatar()
        {
            if (!CharacterAssets.Present) Assert.Ignore("Rocketbox avatars not imported");
            var v = PlayerView.Create("Ayşe", Color.white, false, 2);
            var c = PlayerView.Create("Eski", Color.red);
            try
            {
                Assert.IsNotNull(v.Anim, "avatar 2 (f01) is animated");
                Assert.IsNotNull(v.Anim.runtimeAnimatorController);
                Assert.IsNotNull(v.transform.Find("Avatar"));
                v.Emote("wave");
                v.Seated = true;
                Assert.IsNull(c.Anim, "no avatar asked: the capsule");
            }
            finally
            {
                Object.DestroyImmediate(v.gameObject);
                Object.DestroyImmediate(c.gameObject);
            }
        }

        [Test]
        public void MaterialNamesMapToTextureSets()
        {
            Assert.AreEqual("head", CharacterAssets.PartOf("m002_head"));
            Assert.AreEqual("body", CharacterAssets.PartOf("m002_body"));
            Assert.AreEqual("opacity", CharacterAssets.PartOf("m002_opacity"));
        }
    }
}
