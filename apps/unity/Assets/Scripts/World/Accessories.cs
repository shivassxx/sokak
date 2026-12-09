using System;
using UnityEngine;

namespace Sokak.World
{
    /// <summary>
    /// Aksesuarlar, as packages/shared/src/accessories.ts (an EditMode test keeps the two equal).
    /// A set travels as a bitmask over All (bit i = All[i]), so the list is append-only.
    /// Each item is drawn as a few primitives on a bone of the avatar.
    /// </summary>
    public static class Accessories
    {
        public readonly struct Def
        {
            public readonly string id, slot, name, ach;
            public readonly int price;
            public Def(string id, string slot, string name, int price, string ach = null)
            {
                this.id = id; this.slot = slot; this.name = name; this.price = price; this.ach = ach;
            }
        }

        public static readonly Def[] All =
        {
            new Def("kasket", "head", "Kasket", 400),
            new Def("fotr", "head", "Fötr şapka", 1500),
            new Def("gunes", "eyes", "Güneş gözlüğü", 600),
            new Def("gozluk", "eyes", "Numaralı gözlük", 300),
            new Def("tespih", "hand", "Kehribar tespih", 0, "win10"),
            new Def("kostek", "neck", "Köstekli saat", 0, "longMatch"),
            new Def("atki", "neck", "Yün atkı", 500),
            new Def("biyik", "face", "Pala bıyık", 200),
        };

        public static readonly (string id, string title)[] Slots =
        {
            ("head", "Baş"), ("eyes", "Göz"), ("face", "Yüz"), ("neck", "Boyun / yelek"), ("hand", "El"),
        };

        public static int Index(string id) => Array.FindIndex(All, a => a.id == id);

        public static bool Has(int mask, string id)
        {
            var i = Index(id);
            return i >= 0 && (mask & (1 << i)) != 0;
        }

        /// <summary>One primitive of an item: on a bone, at an offset (metres, bone-local axes
        /// as the avatar stands: x right, y up, z forward), in a colour.</summary>
        public readonly struct Part
        {
            public readonly HumanBodyBones bone;
            public readonly PrimitiveType shape;
            public readonly Vector3 offset, size, euler;
            public readonly Color color;
            public Part(HumanBodyBones bone, PrimitiveType shape, Vector3 offset, Vector3 size, Color color, Vector3 euler = default)
            {
                this.bone = bone; this.shape = shape; this.offset = offset; this.size = size; this.color = color; this.euler = euler;
            }
        }

        static readonly Color Tweed = new Color(0.32f, 0.27f, 0.2f), Felt = new Color(0.16f, 0.13f, 0.11f),
            Dark = new Color(0.05f, 0.05f, 0.06f), Frame = new Color(0.35f, 0.22f, 0.1f), Amber = new Color(0.85f, 0.45f, 0.08f),
            Gold = new Color(0.9f, 0.72f, 0.3f), Wool = new Color(0.62f, 0.1f, 0.1f), Hair = new Color(0.12f, 0.08f, 0.05f);

        const HumanBodyBones H = HumanBodyBones.Head, N = HumanBodyBones.Neck, C = HumanBodyBones.Chest, R = HumanBodyBones.RightHand;
        const PrimitiveType Cyl = PrimitiveType.Cylinder, Cube = PrimitiveType.Cube, Ball = PrimitiveType.Sphere;

        public static Part[] PartsOf(string id) => id switch
        {
            "kasket" => new[]
            {
                new Part(H, Cyl, new Vector3(0, 0.17f, 0), new Vector3(0.21f, 0.035f, 0.23f), Tweed),
                new Part(H, Cube, new Vector3(0, 0.15f, 0.12f), new Vector3(0.17f, 0.015f, 0.09f), Tweed, new Vector3(-8, 0, 0)),
            },
            "fotr" => new[]
            {
                new Part(H, Cyl, new Vector3(0, 0.14f, 0), new Vector3(0.32f, 0.01f, 0.32f), Felt),
                new Part(H, Cyl, new Vector3(0, 0.2f, 0), new Vector3(0.19f, 0.06f, 0.2f), Felt),
            },
            "gunes" => new[]
            {
                new Part(H, Cube, new Vector3(-0.034f, 0.075f, 0.14f), new Vector3(0.055f, 0.04f, 0.01f), Dark),
                new Part(H, Cube, new Vector3(0.034f, 0.075f, 0.14f), new Vector3(0.055f, 0.04f, 0.01f), Dark),
                new Part(H, Cube, new Vector3(0, 0.085f, 0.14f), new Vector3(0.14f, 0.008f, 0.008f), Dark),
            },
            "gozluk" => new[]
            {
                new Part(H, Cube, new Vector3(-0.034f, 0.075f, 0.14f), new Vector3(0.05f, 0.035f, 0.008f), Frame),
                new Part(H, Cube, new Vector3(0.034f, 0.075f, 0.14f), new Vector3(0.05f, 0.035f, 0.008f), Frame),
            },
            "biyik" => new[] { new Part(H, Cube, new Vector3(0, 0.038f, 0.132f), new Vector3(0.07f, 0.013f, 0.018f), Hair) },
            "atki" => new[]
            {
                new Part(N, Cyl, new Vector3(0, 0.02f, 0), new Vector3(0.17f, 0.035f, 0.16f), Wool),
                new Part(C, Cube, new Vector3(0.05f, 0.08f, 0.11f), new Vector3(0.06f, 0.22f, 0.015f), Wool),
            },
            "kostek" => new[]
            {
                new Part(C, Cyl, new Vector3(-0.08f, 0.0f, 0.12f), new Vector3(0.045f, 0.006f, 0.045f), Gold, new Vector3(90, 0, 0)),
                new Part(C, Cube, new Vector3(-0.03f, 0.02f, 0.12f), new Vector3(0.1f, 0.004f, 0.004f), Gold, new Vector3(0, 0, -20)),
            },
            "tespih" => new[]
            {
                new Part(R, Ball, new Vector3(0, -0.06f, 0.03f), Vector3.one * 0.025f, Amber),
                new Part(R, Ball, new Vector3(0.015f, -0.09f, 0.03f), Vector3.one * 0.025f, Amber),
                new Part(R, Ball, new Vector3(-0.01f, -0.12f, 0.03f), Vector3.one * 0.025f, Amber),
            },
            _ => Array.Empty<Part>(),
        };

        /// <summary>Where a bone sits on the 1.8 m capsule (no avatar).</summary>
        public static Vector3 CapsuleBone(HumanBodyBones b) => b switch
        {
            HumanBodyBones.Head => new Vector3(0, 1.55f, 0),
            HumanBodyBones.Neck => new Vector3(0, 1.4f, 0),
            HumanBodyBones.Chest => new Vector3(0, 1.2f, 0.2f),
            _ => new Vector3(0.35f, 1.0f, 0.3f),
        };

        /// <summary>Play money as the web shows it: 1.500 ₺ (no culture data needed).</summary>
        public static string Money(int n)
        {
            var s = Math.Abs(n).ToString();
            for (int i = s.Length - 3; i > 0; i -= 3) s = s.Insert(i, ".");
            return (n < 0 ? "-" : "") + s + " ₺";
        }
    }
}
