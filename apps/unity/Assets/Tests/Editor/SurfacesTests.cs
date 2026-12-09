using NUnit.Framework;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class SurfacesTests
    {
        static void FacesOutward(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                Assert.Greater(Vector3.Dot(face, n[t[i]]), 0.99f, $"triangle {i / 3} winds against its normal");
                // outward: the normal points away from the centre
                Assert.Greater(Vector3.Dot(n[t[i]], v[t[i]]), 0, $"triangle {i / 3} faces inward");
            }
        }

        [Test]
        public void BoxFacesOutwardWithMetreUvs()
        {
            var m = Surfaces.Box(4, 2, 1);
            Assert.AreEqual(12, m.triangles.Length / 3);
            FacesOutward(m);
            Assert.AreEqual(new Vector3(4, 2, 1), m.bounds.size);
            float maxU = 0, maxV = 0;
            foreach (var uv in m.uv) { maxU = Mathf.Max(maxU, uv.x); maxV = Mathf.Max(maxV, uv.y); }
            Assert.AreEqual(4, maxU, 1e-5);
            Assert.AreEqual(2, maxV, 1e-5, "the 4 × 2 face spans 4 m × 2 m of texture");
            Assert.AreEqual(24, m.tangents.Length);
        }

        [Test]
        public void QuadFacesUp()
        {
            var m = Surfaces.Quad(10, 3);
            var v = m.vertices; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
                Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0);
        }

        [Test]
        public void KindsUseTheRightPhotos()
        {
            Assert.AreEqual("oak", Surfaces.SliceOf("okeyTable"));
            Assert.AreEqual("brick", Surfaces.SliceOf("wall"));
            Assert.AreEqual("asphalt", Surfaces.SliceOf(WorldBuilder.StreetMaterial));
            Assert.IsNull(Surfaces.SliceOf("glass"));
            Assert.AreEqual(5f, Surfaces.ScaleOf("asphalt"));
        }
    }
}
