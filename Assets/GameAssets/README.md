# GameAssets：游戏用到的所有素材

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
