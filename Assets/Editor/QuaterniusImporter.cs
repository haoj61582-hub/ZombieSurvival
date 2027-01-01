using System.IO;
using UnityEditor;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 人物模型 / 发型 / 动作库的导入设置（下载原件 ThirdParty/Quaternius 和整理后的 GameAssets 副本都适用）：
    /// - 人物模型、动作库：Humanoid 骨骼（动作可以在不同模型之间通用）
    /// - 发型：Generic（蒙皮绑在全身骨架上，运行时按骨骼名字接到身体上）
    /// - 名字带 Loop 的动作设为循环播放；高度、朝向烘焙进姿势
    /// </summary>
    public class QuaterniusImporter : AssetPostprocessor
    {
        const string ThirdParty = "Assets/ThirdParty/Quaternius/";
        const string GameChars = "Assets/GameAssets/Characters/";
        const string GameAnims = "Assets/GameAssets/Animations/";

        static bool IsOurs(string p) => p.StartsWith(ThirdParty) || p.StartsWith(GameChars) || p.StartsWith(GameAnims);
        static bool IsAnimLib(string p) => p.Contains("/Animations/");

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            string p = assetPath.Replace('\\', '/');
            if (!IsOurs(p)) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.isReadable = true;   // 衣服要从身体网格自动生成，需要读取顶点数据
            if (p.Contains("/Hair/"))
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = IsAnimLib(p);
            }
        }

        void OnPreprocessAnimation()
        {
            string p = assetPath.Replace('\\', '/');
            if (!IsOurs(p) || !IsAnimLib(p)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                bool loop = c.name.Contains("Loop");
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;   // 高度烘焙进姿势：否则躺在地上的死亡动作会悬在半空
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }
    }
}
