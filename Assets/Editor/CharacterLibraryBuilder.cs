using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 生成 Assets/Resources/CharacterLibrary.asset（人物模型、发型、贴图、动作的索引）。
    /// 项目根目录存在 CharacterLibrary.request 时，在资源导入完成后自动执行一次。
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterLibraryBuilder
    {
        const string Root = "Assets/GameAssets/";   // 整理后的素材副本（下载原件在 ThirdParty/Quaternius）
        const string RequestFile = "CharacterLibrary.request";
        static int _tries;

        static CharacterLibraryBuilder()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (!File.Exists(RequestFile)) { EditorApplication.update -= Poll; return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _tries++;
            if (_tries % 30 != 0) return;   // check roughly twice a second
            if (Build(false) || _tries > 30 * 120)
            {
                File.Delete(RequestFile);
                EditorApplication.update -= Poll;
            }
        }

        [MenuItem("Tools/Character/Build Character Library (生成人物资源库)")]
        public static void BuildMenu() { Build(true); }

        public static bool Build(bool verbose)
        {
            var lib = ScriptableObject.CreateInstance<CharacterLibrary>();
            lib.maleModel = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Characters/Models/Superhero_Male_FullBody.fbx");
            lib.femaleModel = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Characters/Models/Superhero_Female_FullBody.fbx");
            lib.maleSkinLight = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Superhero_Male_Ligh.png");
            lib.maleSkinDark = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Superhero_Male_Dark.png");
            lib.femaleSkinLight = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Superhero_Female_Light_BaseColor.png");
            lib.femaleSkinDark = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Superhero_Female_Dark_BaseColor.png");
            lib.eyeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Eye_Brown.png");
            lib.hairTexture1 = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Hair_1_BaseColor.png");
            lib.hairTexture2 = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Characters/Textures/T_Hair_2_BaseColor.png");
            lib.hairPrefabs = Directory.Exists(Root + "Characters/Hair")
                ? Directory.GetFiles(Root + "Characters/Hair", "*.fbx").Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'))).Where(g => g != null).ToArray()
                : new GameObject[0];
            lib.clips = AssetDatabase.LoadAllAssetsAtPath(Root + "Animations/UAL1_Standard.fbx")
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();

            bool ok = lib.maleModel != null && lib.femaleModel != null && lib.clips.Length > 10;
            var maleAnim = lib.maleModel != null ? lib.maleModel.GetComponent<Animator>() : null;
            bool humanoid = maleAnim != null && maleAnim.avatar != null && maleAnim.avatar.isHuman && maleAnim.avatar.isValid;
            if (!ok)
            {
                if (verbose) Debug.LogWarning("[CharacterLibrary] 资源还没导入完成或缺失");
                Object.DestroyImmediate(lib);
                return false;
            }

            Directory.CreateDirectory(Root + "Resources");
            string path = Root + "Resources/CharacterLibrary.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(lib, path);
            AssetDatabase.DeleteAsset("Assets/Resources/CharacterLibrary.asset");   // 旧位置
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory("Captures");
            var report = new List<string>
            {
                "male humanoid valid: " + humanoid,
                "female humanoid valid: " + (lib.femaleModel.GetComponent<Animator>()?.avatar?.isValid ?? false),
                "hair prefabs: " + string.Join(", ", lib.hairPrefabs.Select(h => h.name)),
                "clips (" + lib.clips.Length + "): " + string.Join(", ", lib.clips.Select(c => c.name + (c.isLooping ? "(loop)" : "") + $"[{c.length:0.00}s]")),
            };
            foreach (var r in lib.maleModel.GetComponentsInChildren<Renderer>(true))
                report.Add("male renderer " + r.name + " : " + string.Join(", ", r.sharedMaterials.Select(m => m != null ? m.name : "null")));
            foreach (var h in lib.hairPrefabs)
                foreach (var r in h.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    report.Add("hair " + h.name + " : bones=" + string.Join("/", r.bones.Select(b => b != null ? b.name : "null")) + " mats=" + string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "null")));
            File.WriteAllLines("Captures/character_library.txt", report);
            Debug.Log("[CharacterLibrary] 生成完成：" + lib.clips.Length + " 个动作，人形骨骼有效：" + humanoid);
            return true;
        }
    }
}
