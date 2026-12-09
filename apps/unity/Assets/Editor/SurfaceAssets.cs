using System.IO;
using Sokak.World;
using UnityEditor;
using UnityEngine;

namespace Sokak.Editor
{
    /// <summary>
    /// Turns the web's surface photos (apps/unity/ArtSource/&lt;slice&gt;_albedo.jpg and _nrm.jpg, 1024² slices cut
    /// from public/textures/surf_*.jpg; the nrm image holds normal XY in RG and roughness in B) into one
    /// albedo (RGB + smoothness in A) and one normal map per slice at 512², with mobile import settings. Idempotent.
    /// </summary>
    public static class SurfaceAssets
    {
        /// <summary>project-relative, outside Assets</summary>
        const string Source = "ArtSource";
        public const string Dir = "Assets/Art/Surfaces";
        /// <summary>texture size written to Assets (the phone's size; the photos are 1024²)</summary>
        public const int MobileSize = 512;

        public static string AlbedoPath(string slice) => $"{Dir}/{slice}_albedo.png";
        public static string NormalPath(string slice) => $"{Dir}/{slice}_normal.png";

        /// <summary>Reads a strip straight from disk (outside Assets, so Unity never imports the 9216 px JPGs).</summary>
        static Texture2D ReadSource(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!t.LoadImage(File.ReadAllBytes($"{Source}/{file}"))) throw new IOException($"cannot decode {Source}/{file}");
            return t;
        }

        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            foreach (var slice in Surfaces.Slices)
            {
                if (!File.Exists(AlbedoPath(slice)) || !File.Exists(NormalPath(slice)))
                {
                    var a = Shrink(ReadSource($"{slice}_albedo.jpg"));
                    var nr = Shrink(ReadSource($"{slice}_nrm.jpg"));
                    var ca = a.GetPixels32();
                    var cn = nr.GetPixels32();
                    var outA = new Color32[ca.Length];
                    var outN = new Color32[cn.Length];
                    for (int i = 0; i < ca.Length; i++)
                    {
                        var pn = cn[i];
                        float nx = pn.r / 255f * 2 - 1, ny = pn.g / 255f * 2 - 1;
                        float nz = Mathf.Sqrt(Mathf.Max(0, 1 - nx * nx - ny * ny));
                        outN[i] = new Color32(pn.r, pn.g, (byte)Mathf.RoundToInt((nz * 0.5f + 0.5f) * 255), 255);
                        outA[i] = new Color32(ca[i].r, ca[i].g, ca[i].b, (byte)(255 - pn.b)); // smoothness = 1 − roughness
                    }
                    Save(AlbedoPath(slice), outA, MobileSize);
                    Save(NormalPath(slice), outN, MobileSize);
                    Object.DestroyImmediate(a);
                    Object.DestroyImmediate(nr);
                }
            }
            AssetDatabase.Refresh();
            foreach (var s in Surfaces.Slices)
            {
                Import(AlbedoPath(s), false);
                Import(NormalPath(s), true);
            }
        }

        /// <summary>Box-filters a 1024² slice down to MobileSize² (the phone's size; smaller repo).</summary>
        static Texture2D Shrink(Texture2D src)
        {
            int k = src.width / MobileSize;
            if (k <= 1) return src;
            var px = src.GetPixels32();
            var o = new Color32[MobileSize * MobileSize];
            for (int y = 0; y < MobileSize; y++)
                for (int x = 0; x < MobileSize; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int j = 0; j < k; j++)
                        for (int i = 0; i < k; i++)
                        {
                            var c = px[(y * k + j) * src.width + x * k + i];
                            r += c.r; g += c.g; b += c.b;
                        }
                    int n = k * k;
                    o[y * MobileSize + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            var t = new Texture2D(MobileSize, MobileSize, TextureFormat.RGBA32, false, true);
            t.SetPixels32(o);
            t.Apply();
            Object.DestroyImmediate(src);
            return t;
        }

        static void Save(string path, Color32[] px, int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void Import(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var ios = imp.GetPlatformTextureSettings("iPhone");
            bool ok = imp.textureType == type && imp.wrapMode == TextureWrapMode.Repeat && imp.anisoLevel == 4 &&
                      ios.overridden && ios.maxTextureSize == MobileSize && ios.format == TextureImporterFormat.ASTC_6x6;
            if (ok) return;
            imp.textureType = type;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            imp.maxTextureSize = 1024;
            ios.overridden = true;
            ios.maxTextureSize = MobileSize;
            ios.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(ios);
            imp.SaveAndReimport();
        }

        /// <summary>URP Lit with the slice's photo: albedo (smoothness in its alpha) and normal map,
        /// tiled 1 / Scale per metre (the world's UVs are metres).</summary>
        public static void Apply(Material m, string slice, Color tint)
        {
            var scale = 1 / Surfaces.ScaleOf(slice);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath(slice)));
            m.SetTextureScale("_BaseMap", new Vector2(scale, scale));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath(slice)));
            m.SetFloat("_BumpScale", 1);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_SmoothnessTextureChannel", 1); // albedo alpha
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", 0.6f);
            m.SetColor("_BaseColor", tint);
        }
    }
}
