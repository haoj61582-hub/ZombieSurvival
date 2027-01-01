# 一起开发《末日生存》

## 第一次加入

1. 把自己的 GitHub 用户名发给仓库负责人。负责人在仓库 **Settings → Collaborators → Add people** 发出邀请，你用同一账号接受邀请。[邀请协作者说明](https://docs.github.com/zh/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/inviting-collaborators-to-a-personal-repository)
2. 安装 [GitHub Desktop](https://desktop.github.com/) 和 [Unity Hub](https://unity.com/download)。用受邀账号登录 Desktop，在 Hub 里安装 **6000.3.29f1**。
3. 打开 [项目仓库](https://github.com/haoj61582-hub/ZombieSurvival)，点 **Code → Open with GitHub Desktop → Clone**。建议各自在本地开发目录保存一份，例如 `D:\Dev\ZombieSurvival`。通过 GitHub 同步，避免两人共用同一个网盘目录。[克隆说明](https://docs.github.com/zh/desktop/adding-and-cloning-repositories/cloning-a-repository-from-github-to-github-desktop)
4. 在 Unity Hub 中选 **Projects → Add → Add project from disk**，选择刚克隆的文件夹。等资源导入完成，打开 `Assets/Scenes/MainMenu.unity`，点击 Play 和「开始游戏」。能移动、打开背包、控制台没有红色报错，就可以开始开发。

## 每个任务用一个分支

假设你要改丧尸听觉，队友要做背包。你们可以分别使用 `feature/zombie-hearing` 和 `feature/inventory`。

1. **同步**。保存并关闭 Unity，确认 GitHub Desktop 没有未处理的改动。切到 `main`，点 **Fetch origin**，有更新就点 **Pull origin**。
2. **新建分支**。在 **Current Branch → New Branch** 从 `main` 创建自己的分支，再打开 Unity 开发。[分支操作说明](https://docs.github.com/zh/desktop/making-changes-in-a-branch/managing-branches-in-github-desktop)
3. **自测和提交**。从主菜单进入游戏，测一遍新功能，保存场景和项目。在 Desktop 的 Changes 中逐项核对文件，填写简短说明，点 **Commit to 当前分支**。第一次点 **Publish branch**，以后用 **Push origin** 上传。
4. **合并**。在 GitHub 创建 Pull Request，目标选 `main`，写清改了什么、怎么测试，界面改动可附截图。另一人检查后合并。若有冲突，先商量如何保留双方的改动，在功能分支处理后重新测试。
5. **开始下一个任务**。两人各自切回 `main`，同步更新，再从最新的 `main` 开新分支。需要查看最初的协作版本时，可以在 GitHub 切换到标签 `v1.1.1`。

## 怎样避免 Unity 冲突

- 同一时间尽量只让一人编辑同一个场景、Prefab、模型或策划书。两人都要碰 `Prototype.unity` 时，可以先各自做独立 Prefab，再由一人放进场景。
- 在 Unity 的 Project 面板里移动、重命名或删除资源，并让对应的 `.meta` 文件一起提交。保留 Visible Meta Files 和 Force Text 设置。
- 保留 `Assets/`、`Packages/`、`ProjectSettings/` 的相关修改。缓存、日志、个人配置和本地构建由 `.gitignore` 排除。提交前检查有没有误带账号密钥或无关文件。
- Unity 提示升级编辑器时，先核对 `ProjectSettings/ProjectVersion.txt`。需要升级时两人约好一起升级。

## 习惯用命令行时

首次克隆，在开发目录运行一次。

```sh
git clone https://github.com/haoj61582-hub/ZombieSurvival.git
cd ZombieSurvival
```

每次从已同步的主分支开始。把示例分支名改成这次任务的名称。

```sh
git switch main
git pull --ff-only
git switch -c feature/zombie-hearing
```

开发和自测完成后，下面的例子只提交丧尸脚本。按实际改动选择文件，新增资源时记得带上对应的 `.meta`。

```sh
git status
git add Assets/Scripts/Gameplay/Zombie.cs
git diff --cached
git commit -m "调整丧尸听觉范围"
git push -u origin HEAD
```

然后在 GitHub 上向 `main` 发起 Pull Request。
