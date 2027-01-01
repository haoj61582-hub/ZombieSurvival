# 末日生存 · ZombieSurvival

双人协作开发请先看 [协作指南](CONTRIBUTING.md)。游戏版本由 Unity 的 Player Settings 管理，主菜单右下角会显示当前版本。Git 标签 `v1.1.1` 对应首个共享版本。

## 第一次打开
1. 用 Unity Hub 安装 **Unity 6000.3.29f1**。团队统一使用 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 记录的版本。
2. 在 Unity Hub 的 Projects 中选择 Add → Add project from disk，选择同时含有 `Assets`、`Packages`、`ProjectSettings` 的仓库根目录。首次打开要等待 Unity 导入资源。
3. 双击 `Assets/Scenes/MainMenu.unity`，点 Play，再点「开始游戏」进入 `Prototype`。调试玩法时可以直接打开 `Assets/Scenes/Prototype.unity`。当前「继续游戏」与「设置」仍在开发中。
4. 用 WASD 或方向键移动，按住左 Shift 跑步，左 Ctrl 或 C 潜行，Tab 查看背包，H 查看身体状态。

## 从哪里开始改

| 任务 | 入口 |
| --- | --- |
| 玩家、战斗、丧尸 | `Assets/Scripts/Gameplay/` |
| 地图、建筑、寻路 | `Assets/Scripts/World/` |
| 物品和背包 | `Assets/Scripts/Items/`、`Assets/Scripts/UI/` |
| 角色与美术 | `Assets/Scripts/Character/`、[素材目录说明](Assets/GameAssets/README.md) |
| 游戏策划 | [修订版策划书](Docs/游戏策划_修订版.pptx) |

## 看角色拼装预览
1. 打开 `Assets/Scenes/CharacterPreview.unity`。如果需要重新创建预览，请在空场景使用 `Tools → Character → Create Preview Characters (创建预览角色)`。
2. 场景里会出现 4 个角色：男正侧、男背侧、女正侧、女背侧。
3. 点 Play，正侧面的两个会播放代码驱动的走路动画；在 Inspector 里可以切换 `walk`、`faceLeft`（左右镜像）。

## 文件说明
- `Assets/Art/Characters/Parts/`：角色部件贴图（躯干、大胳膊、小胳膊、大腿、小腿、脚），以及 `parts_pivots.json`（每个部件的轴心和关节位置）。
  - 这个文件夹里的图片会被自动设置为：Sprite、点过滤（Point）、无压缩、每单位 96 像素、轴心按 JSON 设置。
- `Assets/Art/Characters/Reference/`：AI 生成的风格参考图（不进游戏）。
- `Assets/Scripts/Character/CharacterRig.cs`：拼装式角色组件，换装 = 替换对应部件的 Sprite。
- `Assets/Editor/`：导入设置和预览菜单。
- `Tools/generate_parts_hd.ps1`：生成部件图的脚本（`-S 3` 表示人物约 192 像素高）。默认输出到 `Tools/generated/character_parts_hd/`，可通过 `-Out` 指定目录。检查生成结果后再复制到 Parts 文件夹。
- `Docs/`：游戏策划。
