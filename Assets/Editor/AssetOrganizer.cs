using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 整理素材：把游戏里用到的所有素材集中到 Assets/GameAssets/。
    /// - 下载的原件留在 ThirdParty（不改动，包括没用到的），用到的复制一份到 GameAssets
    /// - 代码生成的世界贴图（地面、地板、墙、楼梯、屋顶）导出成 PNG，放进 GameAssets/Objects，运行时优先读取 PNG
    /// - 旧的 2D 拼装人物素材归档到 Assets/_Archive
    /// 项目根目录存在 Organize.request 时自动执行一次，也可以用菜单 Tools/Assets/Organize。
    /// 可以重复执行：已经存在的文件不会被覆盖（替换过的 PNG 不会被改回去）。
    /// </summary>
    [InitializeOnLoad]
    public static class AssetOrganizer
    {
        const string RequestFile = "Organize.request";
        const string G = "Assets/GameAssets";
        const string TP = "Assets/ThirdParty/Quaternius";
        static int _tries;
        static readonly List<string> Log = new List<string>();

        static AssetOrganizer() { EditorApplication.update += Poll; }

        static void Poll()
        {
            if (!File.Exists(RequestFile)) { EditorApplication.update -= Poll; return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (++_tries % 30 != 0) return;
            File.Delete(RequestFile);
            EditorApplication.update -= Poll;
            Run();
        }

        [MenuItem("Tools/Assets/Organize (整理素材)")]
        public static void Run()
        {
            Log.Clear();
            try
            {
                // ---------------------------------------------------------- folders
                foreach (var f in new[]
                {
                    "Characters/Models", "Characters/Hair", "Characters/Textures", "Animations",
                    "Objects/Walls", "Objects/Floors", "Objects/Ground", "Objects/Stairs", "Objects/Roofs",
                    "Objects/Furniture", "Objects/Doors", "Items", "Prefabs", "UI", "Audio", "Resources",
                })
                    EnsureFolder(G + "/" + f);

                // ---------------------------------------------------------- used downloaded assets (copies)
                Copy(TP + "/Characters/Superhero_Male_FullBody.fbx", G + "/Characters/Models/Superhero_Male_FullBody.fbx");
                Copy(TP + "/Characters/Superhero_Female_FullBody.fbx", G + "/Characters/Models/Superhero_Female_FullBody.fbx");
                foreach (var h in new[] { "Hair_SimpleParted", "Hair_Buns", "Hair_Long", "Hair_Buzzed", "Eyebrows_Regular", "Eyebrows_Female" })
                    Copy(TP + "/Hair/" + h + ".fbx", G + "/Characters/Hair/" + h + ".fbx");
                foreach (var t in new[] { "T_Superhero_Male_Ligh", "T_Superhero_Male_Dark", "T_Superhero_Female_Light_BaseColor", "T_Superhero_Female_Dark_BaseColor", "T_Eye_Brown", "T_Hair_1_BaseColor", "T_Hair_2_BaseColor" })
                    Copy(TP + "/Textures/" + t + ".png", G + "/Characters/Textures/" + t + ".png");
                Copy(TP + "/Animations/UAL1_Standard.fbx", G + "/Animations/UAL1_Standard.fbx");
                Copy(TP + "/License_BaseCharacters.txt", G + "/Characters/License_Quaternius_BaseCharacters.txt");
                Copy(TP + "/License_AnimationLibrary.txt", G + "/Animations/License_Quaternius_AnimationLibrary.txt");

                // ---------------------------------------------------------- our own assets
                MoveFolder("Assets/Prefabs", G + "/Prefabs/Characters");
                MoveFolder("Assets/Shaders", G + "/Shaders");

                // ---------------------------------------------------------- archive old 2D character art
                MoveFolder("Assets/Art/Characters/Parts", "Assets/_Archive/Art/Characters/Parts");
                MoveFolder("Assets/Art/Characters/Reference", "Assets/_Archive/Art/Characters/Reference");
                DeleteIfEmpty("Assets/Art/Characters");
                DeleteIfEmpty("Assets/Art");

                // ---------------------------------------------------------- world textures -> PNG
                var exported = new List<string>();
                foreach (var (key, folder, tex) in WorldArt.GenerateAll())
                {
                    string path = G + "/Objects/" + folder + "/" + key + ".png";
                    if (!File.Exists(path))
                    {
                        File.WriteAllBytes(path, tex.EncodeToPNG());
                        Log.Add("exported " + path);
                    }
                    exported.Add(path);
                }
                AssetDatabase.Refresh();
                foreach (var path in exported) SetupTexture(path);

                var lib = ScriptableObject.CreateInstance<WorldArtLibrary>();
                lib.textures = AssetDatabase.FindAssets("t:Texture2D", new[] { G + "/Objects" })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<Texture2D>)
                    .Where(t => t != null).ToArray();
                const string libPath = G + "/Resources/WorldArtLibrary.asset";
                AssetDatabase.DeleteAsset(libPath);
                AssetDatabase.CreateAsset(lib, libPath);
                Log.Add("WorldArtLibrary: " + lib.textures.Length + " textures");

                // ---------------------------------------------------------- character library from the copies
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                bool ok = CharacterLibraryBuilder.Build(true);
                Log.Add("CharacterLibrary rebuilt from GameAssets: " + ok);
                DeleteIfEmpty("Assets/Resources");

                File.WriteAllText(G + "/README.md", Readme);
                AssetDatabase.ImportAsset(G + "/README.md");
                AssetDatabase.SaveAssets();
                Log.Add("DONE");
                Debug.Log("[AssetOrganizer] 素材整理完成");
            }
            catch (Exception e)
            {
                Log.Add("ERROR " + e);
                Debug.LogError("[AssetOrganizer] " + e);
            }
            Directory.CreateDirectory("Captures");
            File.WriteAllLines("Captures/organize.txt", Log);
        }

        // ------------------------------------------------------------------ helpers
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            string parent = path.Substring(0, i), name = path.Substring(i + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void Copy(string src, string dst)
        {
            if (File.Exists(dst)) return;
            if (!File.Exists(src)) { Log.Add("missing " + src); return; }
            Log.Add((AssetDatabase.CopyAsset(src, dst) ? "copied " : "COPY FAILED ") + src + " -> " + dst);
        }

        static void MoveFolder(string src, string dst)
        {
            if (!AssetDatabase.IsValidFolder(src)) return;
            if (AssetDatabase.IsValidFolder(dst))
            {
                // destination exists: move the children one by one
                foreach (var guid in AssetDatabase.FindAssets("", new[] { src }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetDirectoryName(p).Replace('\\', '/') != src) continue;
                    var err = AssetDatabase.MoveAsset(p, dst + "/" + Path.GetFileName(p));
                    Log.Add(string.IsNullOrEmpty(err) ? "moved " + p : "MOVE FAILED " + p + ": " + err);
                }
                DeleteIfEmpty(src);
                return;
            }
            EnsureFolder(dst.Substring(0, dst.LastIndexOf('/')));
            var e = AssetDatabase.MoveAsset(src, dst);
            Log.Add(string.IsNullOrEmpty(e) ? "moved " + src + " -> " + dst : "MOVE FAILED " + src + ": " + e);
        }

        static void DeleteIfEmpty(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            if (Directory.GetFileSystemEntries(folder).Any(f => !f.EndsWith(".meta"))) return;
            AssetDatabase.DeleteAsset(folder);
            Log.Add("removed empty " + folder);
        }

        static void SetupTexture(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 4096;
            ti.SaveAndReimport();
        }

        const string Readme =
@"# GameAssets：游戏用到的所有素材

| 文件夹 | 内容 |
|---|---|
| Characters/Models | 人物模型（男 / 女，Humanoid 骨骼） |
| Characters/Hair | 发型、眉毛（单独的蒙皮网格，可换） |
| Characters/Textures | 人物贴图（肤色、眼睛、头发） |
| Animations | 人物动作库（待机、走、跑、蹲、出拳、举枪、受击、死亡……） |
| Objects/Walls | 墙体贴图集：左 1/3 普通墙面、中 1/3 带窗户（玻璃）的墙面、右 1/3 下半是墙顶 |
| Objects/Floors | 室内地板（木地板、瓷砖、水泥、碎石） |
| Objects/Ground | 室外地面（草地、马路、人行道） |
| Objects/Stairs | 楼梯（上 / 下 × 入口朝向 S/N/W/E） |
| Objects/Roofs | 屋顶底图（白色，游戏里按每栋楼染色） |
| Objects/Furniture, Doors | 以后的家具、门 |
| Items | 以后的物品（武器、食物、材料……） |
| Prefabs | 预制体（丧尸等） |
| Shaders | 着色器（人物、等距世界、视野迷雾） |
| UI, Audio | 界面、声音 |
| Resources | 运行时加载的素材索引（自动生成，不要手动改） |

## 怎么换美术
- 直接用新 PNG 覆盖 Objects 里同名的文件即可（尺寸可以是原来的整数倍，比如 96 → 192，会自动缩放）。
- 新增贴图后执行菜单 Tools/Assets/Organize（整理素材），重新生成索引。
- 下载的原始素材在 Assets/ThirdParty（保持原样，包括没用到的）；这里是用到的那部分的副本。
";
    }
}
