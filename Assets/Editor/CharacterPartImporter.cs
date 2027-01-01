using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 自动设置角色部件贴图的导入参数：Sprite、像素点过滤、无压缩、按 JSON 设置轴心（关节点）。
    /// </summary>
    public class CharacterPartImporter : AssetPostprocessor
    {
        public const string PartsFolder = "Assets/Art/Characters/Parts/";
        public const float PixelsPerUnit = 96f;

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(PartsFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;

            var entry = FindEntry(Path.GetFileNameWithoutExtension(assetPath));
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            if (entry != null)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2((entry.pivotX + 0.5f) / entry.w, 1f - (entry.pivotY + 0.5f) / entry.h);
            }
            ti.SetTextureSettings(settings);
        }

        public static PartDatabase LoadDatabase()
        {
            var path = PartsFolder + "parts_pivots.json";
            if (!File.Exists(path)) return null;
            return JsonUtility.FromJson<PartDatabase>(File.ReadAllText(path));
        }

        public static PartEntry FindEntry(string name)
        {
            var db = LoadDatabase();
            if (db == null || db.parts == null) return null;
            foreach (var e in db.parts) if (e.name == name) return e;
            return null;
        }
    }
}
