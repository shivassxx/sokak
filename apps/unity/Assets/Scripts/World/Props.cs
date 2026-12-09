using UnityEngine;

namespace Sokak.World
{
    /// <summary>What players hold and catch: hand props for the shop items, fishing texts and the bobber,
    /// the sea's edge. Mirrors FISH and bySea in packages/shared/src/kahve.ts.</summary>
    public static class Props
    {
        public static readonly (string id, string name)[] Fish =
        {
            ("istavrit", "istavrit"), ("cinekop", "çinekop"), ("lufer", "lüfer"), ("palamut", "palamut"), ("ayakkabi", "eski bir ayakkabı"),
        };
        /// <summary>web z of the sea edge, and the water's height (WorldBuilder's sea quad)</summary>
        public const double SeaZ = 34;
        public const float SeaY = -0.6f;

        public static bool BySea(double x, double z) => z > SeaZ - 3.2 && x < 32;

        public static string FishName(string id)
        {
            foreach (var f in Fish) if (f.id == id) return f.name;
            return null;
        }

        /// <summary>The toast for a catch; who is null for me.</summary>
        public static string CatchToast(string fish, string who)
        {
            var name = FishName(fish);
            if (name == null) return null;
            bool shoe = fish == "ayakkabi";
            if (who == null) return shoe ? "Denizden eski bir ayakkabı çıkardın!" : $"Bir {name} tuttun!";
            return shoe ? $"{who} denizden eski bir ayakkabı çıkardı!" : $"{who} bir {name} tuttu!";
        }

        /// <summary>The bubble over the angler: the catch's name, capitalised the Turkish way.</summary>
        public static string CatchBubble(string fish)
        {
            var name = FishName(fish);
            return name == null ? null : TrUpper(name[0]) + name.Substring(1) + "!";
        }

        /// <summary>Turkish capitals without culture data (iOS builds may ship none): i → İ, ı → I.</summary>
        public static string TrUpper(char c) => c switch
        {
            'i' => "İ",
            'ı' => "I",
            _ => char.ToUpperInvariant(c).ToString(),
        };

        /// <summary>KPlayer.fish: 0 idle, 1 line in the water, 2 a bite.</summary>
        public static string FishVerb(byte fish) => fish == 0 ? "Olta at" : "Çek";

        public static string FishHint(byte fish) => fish switch
        {
            1 => "Şamandırayı izle, vurunca çek! (erken çekme, bekle)",
            2 => "Vurdu! Hemen çek!",
            _ => null,
        };

        /// <summary>Where the bobber floats (Unity space): about 7 m ahead, always out over the water.</summary>
        public static Vector3 BobberAt(Vector3 body, Quaternion facing)
        {
            var dir = facing * Vector3.forward;
            dir.y = 0;
            // the sea is Unity −z; an angler facing land still casts over the rail
            if (dir.z > -0.3f) dir = new Vector3(dir.x * 0.5f, 0, -1);
            dir.Normalize();
            var p = body + dir * 7f;
            p.y = SeaY;
            p.z = Mathf.Min(p.z, -(float)SeaZ - 1.5f);
            return p;
        }

        public struct Prop
        {
            public PrimitiveType shape;
            public Vector3 size, offset;
            public Color color;
            public Prop(PrimitiveType shape, Vector3 size, Color color, Vector3 offset = default) { this.shape = shape; this.size = size; this.color = color; this.offset = offset; }
        }

        /// <summary>A small primitive in the right hand for each shop item.</summary>
        public static Prop? PropOf(string item) => item switch
        {
            "cay" => new Prop(PrimitiveType.Cylinder, new Vector3(0.065f, 0.055f, 0.065f), new Color(0.6f, 0.18f, 0.05f)),
            "su" => new Prop(PrimitiveType.Cylinder, new Vector3(0.06f, 0.1f, 0.06f), new Color(0.75f, 0.9f, 1f)),
            "gazoz" => new Prop(PrimitiveType.Cylinder, new Vector3(0.055f, 0.11f, 0.055f), new Color(0.3f, 0.65f, 0.35f)),
            "cekirdek" => new Prop(PrimitiveType.Cube, new Vector3(0.09f, 0.12f, 0.03f), new Color(0.9f, 0.85f, 0.3f)),
            "cikolata" => new Prop(PrimitiveType.Cube, new Vector3(0.14f, 0.06f, 0.015f), new Color(0.35f, 0.18f, 0.1f)),
            "dondurma" => new Prop(PrimitiveType.Sphere, new Vector3(0.07f, 0.07f, 0.07f), new Color(1f, 0.85f, 0.85f), new Vector3(0, 0.06f, 0)),
            "gazete" => new Prop(PrimitiveType.Cube, new Vector3(0.28f, 0.36f, 0.01f), new Color(0.88f, 0.86f, 0.8f)),
            "simit" => new Prop(PrimitiveType.Cylinder, new Vector3(0.16f, 0.015f, 0.16f), new Color(0.7f, 0.42f, 0.2f)),
            "sigara" => new Prop(PrimitiveType.Cube, new Vector3(0.055f, 0.085f, 0.022f), new Color(0.92f, 0.92f, 0.9f)),
            "olta" => new Prop(PrimitiveType.Cylinder, new Vector3(0.02f, 0.9f, 0.02f), new Color(0.3f, 0.22f, 0.15f)),
            _ => null,
        };
    }
}
