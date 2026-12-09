using System.IO;
using System.Linq;
using Sokak.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sokak.Editor
{
    /// <summary>
    /// Turns the Rocketbox avatars and clips in Assets/Art/Characters (copied there by import-rocketbox.ps1)
    /// into Resources/Characters/&lt;id&gt;.prefab: humanoid rig, URP Lit materials from the photo textures,
    /// and one shared controller (idle/walk/run blend on Speed, Sit, emotes on Emote + Act). Idempotent;
    /// does nothing when the characters are not there.
    /// </summary>
    public static class CharacterAssets
    {
        public const string Dir = "Assets/Art/Characters";
        public const string Out = "Assets/Resources/Characters";
        public const string ControllerPath = Out + "/Character.controller";

        /// <summary>clip file → state name, loop, emote value (0: not an emote)</summary>
        public static readonly (string file, string state, bool loop, int emote)[] Clips =
        {
            ("m_idle_neutral_01", "Idle", true, 0),
            ("m_walk_neutral_01", "Walk", true, 0),
            ("m_run_neutral_01", "Run", true, 0),
            ("m_sit_chair_idle_neutral_01", "Sit", true, 0),
            ("m_wave_01", "Wave", false, 1),
            ("m_gestic_laugh_loud", "Laugh", false, 2),
            ("m_dancing_neutral", "Dance", false, 3),
            ("m_cheer_01", "Point", false, 4),
        };

        public static bool Present => File.Exists($"{Dir}/{Characters.AvatarIds[0]}/{Characters.AvatarIds[0]}.fbx");

        public static void Build()
        {
            if (!Present) { Debug.Log("CharacterAssets: no avatars imported, players stay capsules"); return; }
            Directory.CreateDirectory(Out);
            var clips = Clips.ToDictionary(c => c.state, c => SetupClip(c.file, c.state, c.loop));
            var controller = BuildController(clips);
            foreach (var id in Characters.AvatarIds) BuildPrefab(id, controller);
            AssetDatabase.SaveAssets();
        }

        static AnimationClip SetupClip(string file, string state, bool loop)
        {
            var path = $"{Dir}/Anims/{file}.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importBlendShapes = false;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            var src = imp.defaultClipAnimations;
            if (src.Length == 0) throw new System.InvalidOperationException($"{path} has no animation");
            var c = src[0];
            c.name = state;
            c.loopTime = loop;
            // in place: the server moves the body; keep the authored hip height (sitting goes down)
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            // walk/run travel: leave that to the root (dropped, applyRootMotion is off), or the hips
            // walk off the player's spot and jump back at every loop
            var travels = state == "Walk" || state == "Run";
            c.lockRootPositionXZ = !travels;
            c.keepOriginalPositionXZ = !travels;
            imp.clipAnimations = new[] { c };
            imp.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(a => a.name == state);
        }

        static AnimatorController BuildController(System.Collections.Generic.Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter(Characters.SpeedParam, AnimatorControllerParameterType.Float);
            ac.AddParameter(Characters.SitParam, AnimatorControllerParameterType.Bool);
            ac.AddParameter(Characters.EmoteParam, AnimatorControllerParameterType.Int);
            ac.AddParameter(Characters.ActTrigger, AnimatorControllerParameterType.Trigger);
            var sm = ac.layers[0].stateMachine;
            var move = ac.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendParameter = Characters.SpeedParam;
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["Idle"], 0f);
            tree.AddChild(clips["Walk"], 1.5f);
            tree.AddChild(clips["Run"], Characters.WalkSpeed);
            sm.defaultState = move;
            var sit = sm.AddState("Sit");
            sit.motion = clips["Sit"];
            var toSit = move.AddTransition(sit);
            toSit.hasExitTime = false;
            toSit.duration = 0.25f;
            toSit.AddCondition(AnimatorConditionMode.If, 0, Characters.SitParam);
            var up = sit.AddTransition(move);
            up.hasExitTime = false;
            up.duration = 0.25f;
            up.AddCondition(AnimatorConditionMode.IfNot, 0, Characters.SitParam);
            foreach (var c in Clips.Where(c => c.emote > 0))
            {
                var st = sm.AddState(c.state);
                st.motion = clips[c.state];
                // standing only: a seated player's emote is the speech bubble
                var go = move.AddTransition(st);
                go.hasExitTime = false;
                go.duration = 0.15f;
                go.AddCondition(AnimatorConditionMode.If, 0, Characters.ActTrigger);
                go.AddCondition(AnimatorConditionMode.Equals, c.emote, Characters.EmoteParam);
                var back = st.AddTransition(move);
                back.hasExitTime = true;
                back.exitTime = 0.92f;
                back.duration = 0.25f;
                // walking away cuts the gesture short
                var cut = st.AddTransition(move);
                cut.hasExitTime = false;
                cut.duration = 0.2f;
                cut.AddCondition(AnimatorConditionMode.Greater, 0.8f, Characters.SpeedParam);
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }

        static void BuildPrefab(string id, RuntimeAnimatorController controller)
        {
            var folder = $"{Dir}/{id}";
            var fbx = $"{folder}/{id}.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var go = (GameObject)Object.Instantiate(model);
            go.name = id;
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = MaterialFor(folder, id, mats[i] != null ? mats[i].name : "");
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // Rocketbox sizes are real; make sure (a few are exported in centimetres)
            var h = Height(go);
            if (h > 10) go.transform.localScale *= 0.01f;
            Debug.Log($"CharacterAssets: {id} height {Height(go):0.00} m, materials {string.Join(", ", go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Select(m => m.name))}");
            PrefabUtility.SaveAsPrefabAsset(go, $"{Out}/{id}.prefab");
            Object.DestroyImmediate(go);
        }

        static float Height(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            return b.size.y;
        }

        /// <summary>Which texture set a source material uses: head, body or the cut-out (lashes, hair cards).</summary>
        public static string PartOf(string materialName)
        {
            var n = materialName.ToLowerInvariant();
            if (n.Contains("opacity") || n.Contains("lash") || n.Contains("hair") || n.Contains("transp")) return "opacity";
            if (n.Contains("head") || n.Contains("face")) return "head";
            return "body";
        }

        static Material MaterialFor(string folder, string id, string sourceName)
        {
            var part = PartOf(sourceName);
            var path = $"{folder}/{id}_{part}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var files = Directory.GetFiles(folder);
            string Find(string suffix) => files.FirstOrDefault(f => Path.GetFileName(f).EndsWith(suffix))?.Replace('\\', '/');
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = $"{id}_{part}" };
            if (part == "opacity")
            {
                var tex = Find("_opacity_color.png");
                if (tex != null) m.SetTexture("_BaseMap", Texture(tex, false, 512));
                m.SetFloat("_AlphaClip", 1);
                m.SetFloat("_Cutoff", 0.4f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0); // hair cards are seen from both sides
                m.SetFloat("_Smoothness", 0.25f);
            }
            else
            {
                var col = Find($"_{part}_color.jpg");
                var nrm = Find($"_{part}_normal.jpg");
                if (col != null) m.SetTexture("_BaseMap", Texture(col, false, 1024));
                if (nrm != null)
                {
                    m.SetTexture("_BumpMap", Texture(nrm, true, 1024));
                    m.EnableKeyword("_NORMALMAP");
                }
                m.SetFloat("_Smoothness", part == "head" ? 0.38f : 0.22f);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Texture2D Texture(string path, bool normal, int iosSize)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var ios = imp.GetPlatformTextureSettings("iPhone");
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type || !ios.overridden || ios.maxTextureSize != iosSize)
            {
                imp.textureType = type;
                imp.alphaSource = path.EndsWith(".png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                imp.alphaIsTransparency = path.EndsWith(".png");
                imp.maxTextureSize = 1024;
                ios.overridden = true;
                ios.maxTextureSize = iosSize;
                ios.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(ios);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
